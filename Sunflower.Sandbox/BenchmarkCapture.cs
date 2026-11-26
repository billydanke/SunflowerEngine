using System.Diagnostics;
using System.Globalization;

namespace Sunflower.Sandbox;

internal sealed class BenchmarkCapture(bool moving)
{
    public const int Width = 2560;
    public const int Height = 1440;
    private static readonly TimeSpan Warmup = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan Sampling = TimeSpan.FromSeconds(4);

    private readonly List<double> _frameTimes = new(2048);
    private readonly List<double> _gpuTimes = new(2048);
    private long? _started;
    private long _previousFrameStart;
    private long _firstMeasuredFrame = long.MaxValue;

    public bool Moving { get; } = moving;
    public bool Completed { get; private set; }

    public bool ObserveFrameStart(long frame, long timestamp)
    {
        _started ??= timestamp;
        if (Stopwatch.GetElapsedTime(_started.Value, timestamp) < Warmup)
        {
            return false;
        }

        if (_firstMeasuredFrame == long.MaxValue)
        {
            _firstMeasuredFrame = frame;
        }
        else
        {
            _frameTimes.Add(Stopwatch.GetElapsedTime(_previousFrameStart, timestamp).TotalMilliseconds);
        }

        _previousFrameStart = timestamp;
        return Stopwatch.GetElapsedTime(_started.Value, timestamp) >= Warmup + Sampling;
    }

    public void ObserveGpuTime(long frame, double milliseconds)
    {
        if (frame >= _firstMeasuredFrame)
        {
            _gpuTimes.Add(milliseconds);
        }
    }

    public void Report(int drawCalls)
    {
        if (_frameTimes.Count == 0 || _gpuTimes.Count == 0)
        {
            throw new InvalidOperationException("The benchmark finished without enough timing samples.");
        }

        if (drawCalls != 1)
        {
            throw new InvalidOperationException($"Expected one scene draw call, but recorded {drawCalls}.");
        }

        string mode = Moving ? "Moving" : "Static";
        Console.WriteLine(FormattableString.Invariant(
            $"{mode} | {Width}x{Height} | {InstanceField.MaximumCount:N0} instances | {drawCalls} draw call | VSync off"));
        PrintTimes("Frame", _frameTimes);
        PrintTimes("GPU scene", _gpuTimes);
        Completed = true;
    }

    private static void PrintTimes(string label, List<double> samples)
    {
        samples.Sort();
        double median = (samples[(samples.Count - 1) / 2] + samples[samples.Count / 2]) * 0.5;
        double p95 = samples[(int)Math.Ceiling(samples.Count * 0.95) - 1];
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  {label}: median {median:F2} ms, p95 {p95:F2} ms ({samples.Count} samples)"));
    }
}
