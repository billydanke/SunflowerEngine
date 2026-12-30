using System.Runtime.ExceptionServices;

namespace Sunflower.Simulation;

/// <summary>
/// Work that can be split into ranges. A range may only write to its own items, and may not read items
/// that other ranges write, so the result doesn't depend on how the work is divided.
/// </summary>
public interface IRangeJob
{
    void Execute(int start, int end);
}

/// <summary>Splits work across a fixed set of threads. One thread at a time may run jobs on a pool.</summary>
public sealed class JobPool : IDisposable
{
    [ThreadStatic]
    private static bool _insideJob;

    private readonly Thread[] _workers;
    private readonly SemaphoreSlim _start = new(0);
    private readonly ManualResetEventSlim _finished = new();
    private IRangeJob? _job;
    private int _count;
    private int _batchSize;
    private int _nextBatch;
    private int _batches;
    private int _activeWorkers;
    private Exception? _error;
    private volatile bool _stopping;

    /// <param name="threadCount">Threads that share the work, including the caller. By default, one core is left free for rendering.</param>
    public JobPool(int? threadCount = null)
    {
        ThreadCount = threadCount ?? Math.Max(1, Environment.ProcessorCount - 1);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ThreadCount, nameof(threadCount));

        _workers = new Thread[ThreadCount - 1];
        for (int i = 0; i < _workers.Length; i++)
        {
            _workers[i] = new Thread(RunWorker) { IsBackground = true, Name = $"Simulation worker {i + 1}" };
            _workers[i].Start();
        }
    }

    public int ThreadCount { get; }

    internal static bool IsInsideJob => _insideJob;

    /// <summary>Runs a job over every index from zero to <paramref name="count"/> and waits for it to finish.</summary>
    /// <param name="batchSize">Items handed to a thread at a time. Small counts stay on the calling thread.</param>
    public void Run(IRangeJob job, int count, int batchSize = 256)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_insideJob) throw new InvalidOperationException("A parallel job can't start another one.");
        if (count == 0) return;

        _job = job;
        _count = count;
        _batchSize = batchSize;
        _batches = (int)(((long)count + batchSize - 1) / batchSize);
        _nextBatch = 0;

        int helpers = Math.Min(_workers.Length, _batches - 1);
        if (helpers > 0)
        {
            _activeWorkers = helpers;
            _finished.Reset();
            _start.Release(helpers);
        }

        RunBatches();
        if (helpers > 0) _finished.Wait();

        _job = null;
        if (_error is Exception error)
        {
            _error = null;
            ExceptionDispatchInfo.Throw(error);
        }
    }

    private void RunWorker()
    {
        while (true)
        {
            _start.Wait();
            if (_stopping) return;

            RunBatches();
            if (Interlocked.Decrement(ref _activeWorkers) == 0) _finished.Set();
        }
    }

    private void RunBatches()
    {
        _insideJob = true;
        try
        {
            int batch;
            while ((batch = Interlocked.Increment(ref _nextBatch) - 1) < _batches)
            {
                int start = batch * _batchSize;
                _job!.Execute(start, start + Math.Min(_batchSize, _count - start));
            }
        }
        catch (Exception exception)
        {
            Interlocked.CompareExchange(ref _error, exception, null);

            // Skip the remaining batches. The tick has already failed.
            Interlocked.Exchange(ref _nextBatch, _batches);
        }
        finally
        {
            _insideJob = false;
        }
    }

    public void Dispose()
    {
        if (_stopping) return;

        _stopping = true;
        if (_workers.Length > 0) _start.Release(_workers.Length);
        foreach (var worker in _workers)
        {
            worker.Join();
        }

        _start.Dispose();
        _finished.Dispose();
    }
}
