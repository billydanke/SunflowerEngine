using Sunflower.Engine.Graphics;

namespace Sunflower.Engine.Tests;

public class UploadQueueTests
{
    [Fact]
    public void UploadsInOrderWithinTheBudget()
    {
        var first = new Job(items: 3, size: 40);
        var second = new Job(items: 1, size: 40);
        var queue = new UploadQueue();
        queue.Enqueue(first);
        queue.Enqueue(second);

        queue.Process(80);
        Assert.Equal((1, 1), (first.Remaining, second.Remaining));

        queue.Process(80);
        Assert.Equal((0, 0), (first.Remaining, second.Remaining));
    }

    [Fact]
    public void ItemsLargerThanTheBudgetStillUpload()
    {
        var job = new Job(items: 2, size: 1000);
        var queue = new UploadQueue();
        queue.Enqueue(job);

        queue.Process(1);
        Assert.Equal(1, job.Remaining);
    }

    private sealed class Job(int items, long size) : IUploadJob
    {
        public int Remaining { get; private set; } = items;
        public bool IsCompleted => Remaining == 0;

        public long UploadNext()
        {
            Remaining--;
            return size;
        }
    }
}
