namespace Sunflower.Engine;

/// <summary>Divides variable frame times into fixed steps and tracks the time it had to discard.</summary>
public sealed class FixedTimestep
{
    private readonly double _maximumFrameTime;
    private double _accumulator;

    /// <param name="maximumFrameTime">Longest frame, in seconds, that is simulated in full. Bounds catch-up work after a stall.</param>
    public FixedTimestep(double tickRate, double maximumFrameTime = 0.1)
    {
        if (!double.IsFinite(tickRate) || tickRate <= 0) throw new ArgumentOutOfRangeException(nameof(tickRate));
        if (!double.IsFinite(maximumFrameTime) || maximumFrameTime <= 0) throw new ArgumentOutOfRangeException(nameof(maximumFrameTime));

        Step = 1 / tickRate;
        _maximumFrameTime = maximumFrameTime;
    }

    public double Step { get; }

    /// <summary>Total seconds discarded because frames took longer than the maximum.</summary>
    public double DroppedTime { get; private set; }

    /// <summary>How far the current time is between the last step and the next one, from 0 to 1.</summary>
    public float Interpolation => (float)(_accumulator / Step);

    /// <summary>Adds a frame and returns the part of it that will be simulated.</summary>
    public double Advance(double elapsed)
    {
        double delta = Math.Clamp(elapsed, 0, _maximumFrameTime);
        DroppedTime += Math.Max(elapsed - delta, 0);
        _accumulator += delta;
        return delta;
    }

    /// <summary>Consumes one step if enough time has accumulated.</summary>
    public bool TryStep()
    {
        if (_accumulator < Step) return false;

        _accumulator -= Step;
        return true;
    }
}
