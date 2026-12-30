namespace Sunflower.Simulation;

/// <summary>One step of the simulation's behavior. Systems run one after another, in the order they were given.</summary>
public interface ISystem
{
    void Update(TickContext context);
}

public sealed class TickContext
{
    internal TickContext(World world, JobPool jobs, float deltaTime)
    {
        World = world;
        Jobs = jobs;
        DeltaTime = deltaTime;
    }

    public World World { get; }
    public JobPool Jobs { get; }

    /// <summary>Seconds of game time per tick.</summary>
    public float DeltaTime { get; }

    /// <summary>The tick being simulated. The first is 1.</summary>
    public long Tick { get; internal set; }
}

/// <summary>
/// A request to change the world. Commands must be immutable, since they arrive from other threads and
/// may be replayed. They must also expect stale input, such as units that have died since the request.
/// </summary>
public interface ICommand
{
    void Execute(World world, int player);
}

public readonly record struct RecordedCommand(long Tick, int Player, ICommand Command);

/// <summary>Advances a world in fixed ticks. Apart from <see cref="Enqueue"/>, use it from one thread at a time.</summary>
public sealed class GameSimulation
{
    private readonly ISystem[] _systems;
    private readonly TickContext _context;
    private readonly List<RecordedCommand>? _history;
    private readonly Lock _commandLock = new();
    private List<(int Player, ICommand Command)> _incoming = [];
    private List<(int Player, ICommand Command)> _executing = [];

    /// <param name="recordCommands">Keeps every command so that the game can be replayed.</param>
    public GameSimulation(World world, JobPool jobs, IEnumerable<ISystem> systems, double tickRate = 10, bool recordCommands = false)
    {
        if (!double.IsFinite(tickRate) || tickRate <= 0) throw new ArgumentOutOfRangeException(nameof(tickRate));

        _systems = [.. systems];
        _context = new TickContext(world, jobs, (float)(1 / tickRate));
        _history = recordCommands ? [] : null;
        TickInterval = TimeSpan.FromSeconds(1 / tickRate);
    }

    public World World => _context.World;
    public long Tick => _context.Tick;
    public TimeSpan TickInterval { get; }

    /// <summary>Commands in the order they ran, or empty when recording is off.</summary>
    public IReadOnlyList<RecordedCommand> History => _history ?? [];

    /// <summary>Queues a command for the start of the next tick. Commands run in arrival order. Safe to call from any thread.</summary>
    public void Enqueue(int player, ICommand command)
    {
        lock (_commandLock)
        {
            _incoming.Add((player, command));
        }
    }

    public void Advance()
    {
        _context.Tick++;
        lock (_commandLock)
        {
            (_incoming, _executing) = (_executing, _incoming);
        }

        foreach (var (player, command) in _executing)
        {
            _history?.Add(new RecordedCommand(Tick, player, command));
            command.Execute(World, player);
        }

        _executing.Clear();
        foreach (var system in _systems)
        {
            system.Update(_context);
        }
    }

    /// <summary>Runs recorded commands on their original ticks. Start from a simulation set up the same way as the original.</summary>
    public void Replay(IReadOnlyList<RecordedCommand> commands, long untilTick)
    {
        int next = 0;
        while (Tick < untilTick)
        {
            for (; next < commands.Count && commands[next].Tick <= Tick + 1; next++)
            {
                Enqueue(commands[next].Player, commands[next].Command);
            }

            Advance();
        }
    }

    /// <summary>
    /// Summarizes the whole state. Simulations that started the same and ran the same commands match,
    /// as long as they use the same build on the same kind of machine.
    /// </summary>
    public ulong ComputeChecksum()
    {
        var hash = new StateHash();
        hash.Add((ulong)Tick);
        World.AddTo(ref hash);
        return hash.Value;
    }
}
