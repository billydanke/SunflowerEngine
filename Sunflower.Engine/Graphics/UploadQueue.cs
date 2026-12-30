namespace Sunflower.Engine.Graphics;

internal interface IUploadJob
{
    bool IsCompleted { get; }

    /// <summary>Uploads one item and returns its size in bytes.</summary>
    long UploadNext();
}

/// <summary>Spreads uploads over several frames, in the order they were requested.</summary>
internal sealed class UploadQueue
{
    private readonly Queue<IUploadJob> _jobs = new();

    public void Enqueue(IUploadJob job) => _jobs.Enqueue(job);

    /// <summary>Uploads until the budget is spent. The last item may exceed it, so large items still make progress.</summary>
    public void Process(long budget)
    {
        while (_jobs.TryPeek(out var job))
        {
            if (job.IsCompleted)
            {
                _jobs.Dequeue();
                continue;
            }

            if (budget <= 0) return;

            budget -= job.UploadNext();
        }
    }
}
