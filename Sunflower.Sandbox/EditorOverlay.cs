using System.Diagnostics;
using System.Numerics;
using ImGuiNET;
using Silk.NET.Input;
using Silk.NET.OpenGL;
using Silk.NET.OpenGL.Extensions.ImGui;
using Silk.NET.Windowing;

namespace Sunflower.Sandbox;

internal sealed class EditorOverlay(GL gl, IView view, IInputContext input) : IDisposable
{
    private const float Margin = 16;
    private const float MaximumWidth = 328;
    private readonly ImGuiController _controller = new(gl, view, input, ConfigureIo);
    private Vector2 _minimum;
    private Vector2 _maximum;
    private bool _activeItem;
    private long _previousFrame = Stopwatch.GetTimestamp();

    public bool CapturesKeyboard { get; private set; }

    public bool CapturesMouse(Vector2 point) =>
        _activeItem || (point.X >= _minimum.X && point.X < _maximum.X &&
                       point.Y >= _minimum.Y && point.Y < _maximum.Y);

    public static float SystemPanelWidth(int windowWidth) => Math.Max(1, Math.Min(MaximumWidth, windowWidth * 0.40f - Margin));

    public bool Begin(string title, bool system = false)
    {
        long now = Stopwatch.GetTimestamp();
        float deltaTime = (float)Stopwatch.GetElapsedTime(_previousFrame, now).TotalSeconds;
        _previousFrame = now;
        _controller.Update(Math.Max(deltaTime, 0.001f));

        var size = view.Size;
        if (size.X > 0 && size.Y > 0)
        {
            // The Silk.NET backend divides integer sizes. Use the actual scale for fractional DPI.
            ImGui.GetIO().DisplayFramebufferScale = new Vector2(
                (float)view.FramebufferSize.X / size.X, (float)view.FramebufferSize.Y / size.Y);
        }

        float width = system ? SystemPanelWidth(size.X) : Math.Clamp(size.X - 2 * Margin, 1, MaximumWidth);
        ImGui.SetNextWindowPos(new Vector2(Margin, Margin));
        ImGui.SetNextWindowSize(new Vector2(width, 0));
        return ImGui.Begin(title, ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoMove |
            ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoSavedSettings);
    }

    public void End()
    {
        _minimum = ImGui.GetWindowPos();
        _maximum = _minimum + ImGui.GetWindowSize();
        _activeItem = ImGui.IsAnyItemActive();
        var io = ImGui.GetIO();
        CapturesKeyboard = io.WantCaptureKeyboard || io.WantTextInput || _activeItem;
        ImGui.End();
        _controller.Render();
    }

    private static unsafe void ConfigureIo()
    {
        var io = ImGui.GetIO();
        io.FontGlobalScale = 1.1f;
        io.NativePtr->IniFilename = null;
    }

    public void Dispose() => _controller.Dispose();
}
