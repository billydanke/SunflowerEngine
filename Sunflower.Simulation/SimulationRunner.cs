using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Sunflower.Simulation;

/// <param name="Tick">The last completed tick.</param>
/// <param name="TickTime">How long that tick took to compute and publish.</param>
/// <param name="LostTime">Total time the game clock has fallen behind real time because ticks took too long.</param>
public readonly record struct RunnerStatus(long Tick, TimeSpan TickTime, TimeSpan LostTime);

/// <summary>
/// Runs a simulation in real time on its own thread. While it is running, other threads may only queue
/// commands and read published data. When ticks take too long the game slows down instead of
/// running several at once to catch up.
/// </summary>
public sealed partial class SimulationRunner : IDisposable
{
    private readonly GameSimulation _simulation;
    private readonly Action<GameSimulation> _publish;
    private readonly ManualResetEventSlim _stop = new();
    private readonly Thread _thread;
    private readonly Lock _statusLock = new();
    private RunnerStatus _status;
    private Exception? _error;
    private bool _disposed;

    /// <param name="publish">Called on the simulation thread once at the start and then after each tick.</param>
    public SimulationRunner(GameSimulation simulation, Action<GameSimulation> publish)
    {
        _simulation = simulation;
        _publish = publish;
        _publish(simulation);
        _thread = new Thread(Run) { IsBackground = true, Name = "Simulation" };
        _thread.Start();
    }

    public RunnerStatus Status
    {
        get
        {
            lock (_statusLock)
            {
                return _status;
            }
        }
    }

    /// <summary>Reports an exception that stopped the simulation thread.</summary>
    public void ThrowIfFailed()
    {
        if (Volatile.Read(ref _error) is Exception error) throw new InvalidOperationException("The simulation stopped because of an error.", error);
    }

    private void Run()
    {
        // Windows wakes threads up to 16 ms late by default, enough to make blended movement uneven.
        bool preciseTimer = OperatingSystem.IsWindows() && BeginTimerPeriod(1) == 0;
        try
        {
            long interval = (long)(_simulation.TickInterval.TotalSeconds * Stopwatch.Frequency);
            long due = Stopwatch.GetTimestamp() + interval;
            var lost = TimeSpan.Zero;
            while (!WaitUntil(due))
            {
                long started = Stopwatch.GetTimestamp();
                _simulation.Advance();
                _publish(_simulation);
                long finished = Stopwatch.GetTimestamp();

                due += interval;
                if (finished > due)
                {
                    lost += Stopwatch.GetElapsedTime(due, finished);
                    due = finished;
                }

                lock (_statusLock)
                {
                    _status = new RunnerStatus(_simulation.Tick, Stopwatch.GetElapsedTime(started, finished), lost);
                }
            }
        }
        catch (Exception exception)
        {
            Volatile.Write(ref _error, exception);
        }
        finally
        {
            if (preciseTimer) _ = EndTimerPeriod(1);
        }
    }

    [LibraryImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
    private static partial uint BeginTimerPeriod(uint milliseconds);

    [LibraryImport("winmm.dll", EntryPoint = "timeEndPeriod")]
    private static partial uint EndTimerPeriod(uint milliseconds);

    /// <summary>Returns true if the runner was asked to stop.</summary>
    private bool WaitUntil(long timestamp)
    {
        while (true)
        {
            double remaining = Stopwatch.GetElapsedTime(Stopwatch.GetTimestamp(), timestamp).TotalMilliseconds;
            if (remaining <= 0) return _stop.IsSet;
            if (_stop.Wait((int)Math.Ceiling(remaining))) return true;
        }
    }

    /// <summary>Stops after the current tick. The simulation can be used from the calling thread afterwards.</summary>
    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;
        _stop.Set();
        _thread.Join();
        _stop.Dispose();
    }
}
