using System.Numerics;

namespace Sunflower.Simulation.Units;

/// <summary>Moves units straight to their destinations over a smooth sphere. Terrain, pathfinding and collisions will replace this.</summary>
public sealed class MovementSystem : ISystem, IRangeJob
{
    private World _world = null!;
    private ComponentStore<Movement> _movements = null!;
    private ComponentStore<Location> _locations = null!;
    private float _deltaTime;

    public void Update(TickContext context)
    {
        _world = context.World;
        _movements = _world.Components<Movement>();
        _locations = _world.Components<Location>();
        _deltaTime = context.DeltaTime;
        context.Jobs.Run(this, _movements.Count);
    }

    void IRangeJob.Execute(int start, int end)
    {
        var movements = _movements.Values;
        var owners = _movements.Owners;
        for (int i = start; i < end; i++)
        {
            ref Movement movement = ref movements[i];
            if (movement.Destination == Vector3.Zero) continue;

            ref Location location = ref _locations.Get(owners[i]);
            float radius = _world.Planets[location.Planet].Radius;
            Vector3 direction = Vector3.Normalize(location.Position);
            Vector3 heading = movement.Heading;
            if (SphereMath.Step(ref direction, movement.Destination, movement.Speed * _deltaTime / radius, ref heading))
            {
                movement.Destination = Vector3.Zero;
            }

            movement.Heading = heading;
            location.Position = direction * radius;
        }
    }
}

/// <summary>Removes units that have no health left.</summary>
public sealed class DeathSystem : ISystem
{
    public void Update(TickContext context)
    {
        var health = context.World.Components<Health>();

        // Removal moves the last component into the gap, so go backwards to visit each one once.
        for (int i = health.Count - 1; i >= 0; i--)
        {
            if (health.Values[i].Current <= 0) context.World.Destroy(health.Owners[i]);
        }
    }
}
