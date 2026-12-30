using System.Diagnostics;
using Sunflower.Simulation;
namespace Sunflower.Tests;

/// <summary>These measure real time, so they don't run alongside other tests.</summary>
[CollectionDefinition("Timing", DisableParallelization = true)]
public class TimingCollection;

[Collection("Timing")]
public class RunnerTests
{
    [Fact]
    public void TicksFollowRealTime()
    {
        using var jobs = new JobPool(1);
        var simulation = new GameSimulation(new World(), jobs, [], tickRate: 50);
        int published = 0;
        var clock = Stopwatch.StartNew();
        using (var runner = new SimulationRunner(simulation, _ => published++))
        {
            Assert.True(SpinWait.SpinUntil(() => runner.Status.Tick >= 25, 10_000));
            Assert.InRange(clock.ElapsedMilliseconds, 490, 5_000);
        }

        Assert.Equal(simulation.Tick + 1, published);
    }

    [Fact]
    public void SlowTicksLoseTimeWithoutBlockingOtherThreads()
    {
        using var jobs = new JobPool(1);
        var simulation = new GameSimulation(new World(), jobs, [new CallbackSystem(() => Thread.Sleep(60))], tickRate: 50);
        using var runner = new SimulationRunner(simulation, _ => { });
        Assert.True(SpinWait.SpinUntil(() => runner.Status.Tick >= 1, 10_000));

        var clock = Stopwatch.StartNew();
        RunnerStatus status = runner.Status;
        simulation.Enqueue(0, new Nothing());
        Assert.True(clock.ElapsedMilliseconds < 40);
        Assert.True(status.TickTime.TotalMilliseconds >= 50);
        Assert.True(status.LostTime.TotalMilliseconds >= 30);
    }

    [Fact]
    public void ErrorsStopTheRunnerAndAreReported()
    {
        using var jobs = new JobPool(1);
        var simulation = new GameSimulation(new World(), jobs, [new CallbackSystem(() => throw new FormatException())], tickRate: 100);
        using var runner = new SimulationRunner(simulation, _ => { });
        Exception? error = null;
        SpinWait.SpinUntil(() => (error = Record.Exception(runner.ThrowIfFailed)) is not null, 10_000);
        Assert.IsType<FormatException>(error?.InnerException);
    }

    [Fact]
    public void ReadersOnlySeeCompleteSnapshotsInOrder()
    {
        const int last = 200_000;
        var buffer = new SnapshotBuffer<long[]>(() => new long[16]);
        var writer = new Thread(() =>
        {
            for (long i = 1; i <= last; i++)
            {
                Array.Fill(buffer.Writable, i);
                buffer.Publish();
            }
        });
        writer.Start();

        long previous = 0;
        while (previous < last)
        {
            long[] values = buffer.Read();
            long value = values[0];
            Assert.True(value >= previous);
            Assert.All(values, item => Assert.Equal(value, item));
            previous = value;
        }

        writer.Join();
    }

    private sealed class CallbackSystem(Action action) : ISystem
    {
        public void Update(TickContext context) => action();
    }

    private sealed record Nothing : ICommand
    {
        public void Execute(World world, int player) { }
    }
}
