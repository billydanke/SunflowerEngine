namespace Sunflower.Engine;

public sealed record ApplicationOptions(string Title)
{
    public int Width { get; init; } = 1280;
    public int Height { get; init; } = 720;
    public bool VSync { get; init; } = true;

    /// <summary>Fixed updates per second.</summary>
    public double TickRate { get; init; } = 60;

    /// <summary>Logs driver messages through a debug context, which slows down rendering.</summary>
    public bool GraphicsDebugging { get; init; }
}
