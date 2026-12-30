using Sunflower.Engine.Diagnostics;
using Sunflower.Engine;
namespace Sunflower.Tests;

public class TimingTests
{
    [Fact]
    public void LeftoverTimeCarriesIntoTheNextFrame()
    {
        var timestep = new FixedTimestep(tickRate: 10, maximumFrameTime: 1);

        timestep.Advance(0.25);
        Assert.Equal(2, CountSteps(timestep));
        Assert.Equal(0.5f, timestep.Interpolation, 0.001f);

        timestep.Advance(0.06);
        Assert.Equal(1, CountSteps(timestep));
        Assert.Equal(0, timestep.DroppedTime);
    }

    [Fact]
    public void LongFramesAreShortenedAndCounted()
    {
        var timestep = new FixedTimestep(tickRate: 60, maximumFrameTime: 0.1);

        Assert.Equal(0.1, timestep.Advance(0.35));
        Assert.Equal(0.25, timestep.DroppedTime, 6);
        timestep.Advance(0.2);
        Assert.Equal(0.35, timestep.DroppedTime, 6);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    public void TickRateMustBePositive(double tickRate) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new FixedTimestep(tickRate));

    [Fact]
    public void ProfilerAddsUpScopesPerFrame()
    {
        var clock = new ManualClock();
        var profiler = new CpuProfiler(clock);
        for (int i = 0; i < 2; i++)
        {
            using var scope = profiler.Measure("Work");
            clock.Advance(3);
        }

        profiler.CompleteFrame();
        Assert.Equal(new CpuTiming("Work", 6, 6), Assert.Single(profiler.GetTimings()));

        profiler.CompleteFrame();
        CpuTiming idle = Assert.Single(profiler.GetTimings());
        Assert.Equal(0, idle.Milliseconds);
        Assert.InRange(idle.AverageMilliseconds, 0.1, 5.9);
    }

    private static int CountSteps(FixedTimestep timestep)
    {
        int steps = 0;
        while (timestep.TryStep())
        {
            steps++;
        }

        return steps;
    }

    private sealed class ManualClock : TimeProvider
    {
        private long _milliseconds;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => _milliseconds;
        public void Advance(long milliseconds) => _milliseconds += milliseconds;
    }
}
