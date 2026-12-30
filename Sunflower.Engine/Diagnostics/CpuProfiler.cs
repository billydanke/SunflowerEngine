namespace Sunflower.Engine.Diagnostics;

/// <param name="Milliseconds">Time spent during the last completed frame.</param>
/// <param name="AverageMilliseconds">Moving average that favors recent frames.</param>
public readonly record struct CpuTiming(string Name, double Milliseconds, double AverageMilliseconds);

/// <summary>Adds up named CPU timings per frame. Use one instance per thread.</summary>
public sealed class CpuProfiler(TimeProvider? timeProvider = null)
{
    private const double AverageWeight = 0.05;
    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    private readonly Dictionary<string, Entry> _entries = [];

    /// <summary>Times the enclosing scope. Nested scopes also count toward the outer one.</summary>
    public Scope Measure(string name)
    {
        if (!_entries.TryGetValue(name, out var entry))
        {
            entry = new Entry();
            _entries.Add(name, entry);
        }

        return new Scope(_time, entry);
    }

    public IReadOnlyList<CpuTiming> GetTimings() =>
        [.. _entries.Select(pair => new CpuTiming(pair.Key, pair.Value.Last, pair.Value.Average))];

    public void CompleteFrame()
    {
        foreach (var entry in _entries.Values)
        {
            entry.Average = entry.HasAverage ? double.Lerp(entry.Average, entry.Current, AverageWeight) : entry.Current;
            entry.HasAverage = true;
            entry.Last = entry.Current;
            entry.Current = 0;
        }
    }

    internal sealed class Entry
    {
        public double Current;
        public double Last;
        public double Average;
        public bool HasAverage;
    }

    public readonly ref struct Scope
    {
        private readonly TimeProvider _time;
        private readonly Entry _entry;
        private readonly long _started;

        internal Scope(TimeProvider time, Entry entry)
        {
            _time = time;
            _entry = entry;
            _started = time.GetTimestamp();
        }

        public void Dispose() => _entry.Current += _time.GetElapsedTime(_started).TotalMilliseconds;
    }
}
