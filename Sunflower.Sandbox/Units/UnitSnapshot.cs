using System.Diagnostics;
using System.Numerics;
using Sunflower.Simulation;

namespace Sunflower.Sandbox.Units;

/// <summary>Where a unit was on the last two ticks. New units have the same values for both.</summary>
internal readonly record struct UnitState(Entity Entity, int Planet, int Player, int Enemies, Vector3 PreviousPosition, Vector3 Position, Vector3 PreviousHeading, Vector3 Heading, Vector3 PreviousUp, Vector3 Up);

/// <summary>A copy of everything needed to draw the units, blended between two ticks.</summary>
internal sealed class UnitSnapshot
{
    private UnitState[] _units = [];
    private int _count;
    private long _published;
    private TimeSpan _interval = TimeSpan.FromSeconds(1);

    public long Tick { get; private set; }
    public ReadOnlySpan<UnitState> Units => _units.AsSpan(0, _count);

    /// <summary>
    /// How far to blend from the previous state to the current one, from 0 to 1. Drawing trails the
    /// simulation by one tick so that there is always a known state to move toward.
    /// </summary>
    public float GetBlend(long timestamp) =>
        (float)Math.Clamp(Stopwatch.GetElapsedTime(_published, timestamp) / _interval, 0, 1);

    internal Span<UnitState> Begin(int count)
    {
        if (_units.Length < count) _units = new UnitState[Math.Max(count, _units.Length * 2)];

        _count = count;
        return _units.AsSpan(0, count);
    }

    internal void Complete(long tick, TimeSpan interval)
    {
        Tick = tick;
        _interval = interval;
        _published = Stopwatch.GetTimestamp();
    }
}

/// <summary>Copies unit state out of the simulation after each tick for one reader on another thread.</summary>
internal sealed class UnitSnapshotPublisher
{
    private readonly SnapshotBuffer<UnitSnapshot> _buffer = new(() => new UnitSnapshot());

    // The last published state of each entity index.
    private UnitState[] _previous = [];

    /// <summary>Call after each tick on the simulation thread.</summary>
    public void Publish(GameSimulation simulation)
    {
        World world = simulation.World;
        var locations = world.Components<Location>();
        var movements = world.Components<Movement>();
        var players = world.Components<Owner>();
        var awareness = world.Components<Awareness>();
        var values = locations.Values;
        var entities = locations.Owners;
        Span<UnitState> units = _buffer.Writable.Begin(locations.Count);
        for (int i = 0; i < units.Length; i++)
        {
            Entity entity = entities[i];
            Location location = values[i];
            movements.TryGet(entity, out var movement);
            players.TryGet(entity, out var owner);
            awareness.TryGet(entity, out var aware);
            if (entity.Index >= _previous.Length) Array.Resize(ref _previous, Math.Max(entity.Index + 1, _previous.Length * 2));

            ref UnitState previous = ref _previous[entity.Index];
            bool known = previous.Entity == entity && previous.Planet == location.Planet;
            units[i] = previous = new UnitState(entity, location.Planet, owner.Player, aware.Enemies,
                known ? previous.Position : location.Position, location.Position,
                known ? previous.Heading : movement.Heading, movement.Heading,
                known ? previous.Up : location.Up, location.Up);
        }

        _buffer.Writable.Complete(simulation.Tick, simulation.TickInterval);
        _buffer.Publish();
    }

    /// <summary>Returns the newest snapshot. It stays unchanged until the next call.</summary>
    public UnitSnapshot Read() => _buffer.Read();
}
