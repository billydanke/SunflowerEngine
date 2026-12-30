using System.Collections.Immutable;
using System.Numerics;
using Sunflower.Planets;
using Sunflower.Sandbox.Units;
using Sunflower.Simulation;
namespace Sunflower.Tests;

public class DeterminismTests
{
    private const int Ticks = 150;

    [Fact]
    public void ThreadCountDoesNotAffectTheResult()
    {
        ulong expected = Play(threads: 1).ComputeChecksum();
        Assert.Equal(expected, Play(threads: 2).ComputeChecksum());
        Assert.Equal(expected, Play(threads: 8).ComputeChecksum());
    }

    [Fact]
    public void ReplayReachesTheSameState()
    {
        GameSimulation original = Play(threads: 4);
        Assert.True(original.World.EntityCount < 3000);

        using var jobs = new JobPool(2);
        var (replay, _) = Create(jobs, record: false);
        replay.Replay(original.History, original.Tick);
        Assert.Equal(original.ComputeChecksum(), replay.ComputeChecksum());

        // Leaving out one command has to be noticed.
        var (incomplete, _) = Create(jobs, record: false);
        RecordedCommand loss = original.History.First(command => command.Command is SelfDestruct);
        incomplete.Replay([.. original.History.Where(command => command != loss)], original.Tick);
        Assert.NotEqual(original.ComputeChecksum(), incomplete.ComputeChecksum());
    }

    [Fact]
    public void ChecksumsCoverComponentsAndReusableIndices()
    {
        World first = UnitWorld.Create(TestPlanets.Flat(50));
        World second = UnitWorld.Create(TestPlanets.Flat(50));
        using var jobs = new JobPool(1);
        var a = new GameSimulation(first, jobs, []);
        var b = new GameSimulation(second, jobs, []);
        Entity unit = UnitWorld.Spawn(first, 0, 0, Vector3.UnitX, 1);
        UnitWorld.Spawn(second, 0, 0, Vector3.UnitX, 1);
        Assert.Equal(a.ComputeChecksum(), b.ComputeChecksum());

        first.Components<Health>().Get(unit).Current -= 0.001f;
        Assert.NotEqual(a.ComputeChecksum(), b.ComputeChecksum());
        first.Components<Health>().Get(unit).Current = 100;
        Assert.Equal(a.ComputeChecksum(), b.ComputeChecksum());

        first.Destroy(first.Create());
        Assert.NotEqual(a.ComputeChecksum(), b.ComputeChecksum());
    }

    [Fact]
    public void ChecksumsCoverPlanets()
    {
        using var jobs = new JobPool(1);
        ulong[] checksums = [.. new[]
        {
            TestPlanets.Flat(50), TestPlanets.Flat(51), TestPlanets.Hilly(50), TestPlanets.Flat(50) with { Orbit = new Orbit(10, 5, 0) }
        }.Select(planet => new GameSimulation(UnitWorld.Create(planet), jobs, []).ComputeChecksum())];
        Assert.Distinct(checksums);
    }

    [Fact]
    public void CommandsRunInArrivalOrderAtTheNextTick()
    {
        using var jobs = new JobPool(1);
        var simulation = new GameSimulation(new World(), jobs, [], recordCommands: true);
        var executed = new List<int>();
        simulation.Enqueue(2, new Note(executed, 1));
        simulation.Enqueue(0, new Note(executed, 2));
        simulation.Enqueue(1, new Note(executed, 3));
        Assert.Empty(executed);

        simulation.Advance();
        simulation.Advance();
        Assert.Equal([1, 2, 3], executed);
        Assert.Equal([(1L, 2), (1L, 0), (1L, 1)], simulation.History.Select(command => (command.Tick, command.Player)));
    }

    private static GameSimulation Play(int threads)
    {
        using var jobs = new JobPool(threads);
        var (simulation, scenario) = Create(jobs, record: true);
        scenario.IssueOrders(simulation, 30);
        for (int i = 0; i < Ticks; i++)
        {
            scenario.IssueOrders(simulation, 1);
            if (i % 10 == 0)
            {
                var owners = simulation.World.Components<Owner>().Owners;
                simulation.Enqueue(i / 10 % 4, new SelfDestruct([.. owners[(i * 7)..(i * 7 + 200)]]));
                simulation.Enqueue(0, new Reinforce(i));
            }

            simulation.Advance();
        }

        return simulation;
    }

    private static (GameSimulation, WanderScenario) Create(JobPool jobs, bool record)
    {
        World world = UnitWorld.Create(TestPlanets.Hilly(60), TestPlanets.Hilly(90));
        var simulation = new GameSimulation(world, jobs, UnitWorld.CreateSystems(), recordCommands: record);
        return (simulation, new WanderScenario(world, 3000, seed: 5));
    }

    /// <summary>Adds units so that destroyed indices are reused.</summary>
    private sealed record Reinforce(int Seed) : ICommand
    {
        public void Execute(World world, int player)
        {
            for (int i = 0; i < 5; i++)
            {
                UnitWorld.Spawn(world, player, 0, new Vector3(1, Seed, i), 3);
            }
        }
    }

    private sealed record Note(List<int> Executed, int Value) : ICommand
    {
        public void Execute(World world, int player) => Executed.Add(Value);
    }
}
