using Sunflower.Simulation;

namespace Sunflower.Tests;

public class JobPoolTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(8)]
    public void EveryIndexRunsOnce(int threads)
    {
        using var jobs = new JobPool(threads);
        for (int count = 0; count < 700; count++)
        {
            var visits = new int[count];
            jobs.Run(new ActionJob((start, end) =>
            {
                for (int i = start; i < end; i++)
                {
                    Interlocked.Increment(ref visits[i]);
                }
            }), count, batchSize: 7);
            Assert.All(visits, visit => Assert.Equal(1, visit));
        }
    }

    [Fact]
    public void ErrorsReachTheCallerAndThePoolStaysUsable()
    {
        using var jobs = new JobPool(4);
        for (int i = 0; i < 100; i++)
        {
            Assert.Throws<FormatException>(() => jobs.Run(new ActionJob((start, _) =>
            {
                if (start == 50) throw new FormatException();
            }), 100, batchSize: 1));

            int total = 0;
            jobs.Run(new ActionJob((start, end) => Interlocked.Add(ref total, end - start)), 100, batchSize: 1);
            Assert.Equal(100, total);
        }
    }

    [Fact]
    public void NestedJobsAreRejected()
    {
        using var jobs = new JobPool(2);
        var inner = new ActionJob((_, _) => { });
        Assert.Throws<InvalidOperationException>(() => jobs.Run(new ActionJob((_, _) => jobs.Run(inner, 1)), 1));
    }
}
