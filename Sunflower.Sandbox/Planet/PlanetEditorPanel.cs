using System.Diagnostics;
using System.Numerics;
using ImGuiNET;
using Silk.NET.Input;
using Silk.NET.OpenGL;
using Silk.NET.OpenGL.Extensions.ImGui;
using Silk.NET.Windowing;

namespace Sunflower.Sandbox.Planet;

internal sealed class PlanetEditorPanel(GL gl, IView view, IInputContext input) : IDisposable
{
    private const float Margin = 16;
    private const float MaximumWidth = 328;
    private readonly ImGuiController _controller = new ImGuiController(gl, view, input, ConfigureIo);
    private Vector2 _minimum;
    private Vector2 _maximum;
    private bool _activeItem;
    private bool _captureKeyboard;
    private long _previousFrame = Stopwatch.GetTimestamp();

    public bool CapturesKeyboard => _captureKeyboard;

    public bool CapturesMouse(Vector2 point) => _activeItem || (point.X >= _minimum.X && point.X < _maximum.X && point.Y >= _minimum.Y && point.Y < _maximum.Y);

    public PlanetSettings Draw(PlanetSettings requested, PlanetSettings applied, string? error, float altitude, int triangles, ref AtmosphereSettings atmosphere)
    {
        long now = Stopwatch.GetTimestamp();
        float deltaTime = (float)Stopwatch.GetElapsedTime(_previousFrame, now).TotalSeconds;
        _previousFrame = now;
        _controller.Update(Math.Max(deltaTime, 0.001f));

        var io = ImGui.GetIO();
        var size = view.Size;
        
        if (size.X > 0 && size.Y > 0)
        {
            // The Silk.NET backend divides integer sizes. Use the actual scale for fractional DPI.
            io.DisplayFramebufferScale = new Vector2(
                (float)view.FramebufferSize.X / size.X, (float)view.FramebufferSize.Y / size.Y);
        }

        ImGui.SetNextWindowPos(new Vector2(Margin, Margin));
        ImGui.SetNextWindowSize(new Vector2(Math.Clamp(size.X - 2 * Margin, 1, MaximumWidth), 0));
        const ImGuiWindowFlags flags = ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoSavedSettings;

        if (ImGui.Begin("Planet Editor", flags))
        {
            ImGui.TextUnformatted($"Altitude  {altitude:F1}");
            float milliseconds = io.Framerate > 0 ? 1000f / io.Framerate : 0;
            ImGui.TextUnformatted($"Frame  {milliseconds:F1} ms");
            ImGui.TextUnformatted($"Terrain  {triangles:N0} triangles");
            ImGui.Separator();
            requested = DrawSettings(requested);
            ImGui.Separator();

            if (error is not null)
            {
                ImGui.TextWrapped($"Terrain update failed. {error}");
            }
            else
            {
                ImGui.TextUnformatted(requested == applied ? "Terrain up to date" : "Updating terrain...");
            }

            ImGui.Separator();
            if (ImGui.CollapsingHeader("Atmosphere", ImGuiTreeNodeFlags.DefaultOpen))
            {
                atmosphere = DrawAtmosphereSettings(atmosphere);
            }
        }

        _minimum = ImGui.GetWindowPos();
        _maximum = _minimum + ImGui.GetWindowSize();
        _activeItem = ImGui.IsAnyItemActive();
        _captureKeyboard = io.WantCaptureKeyboard || io.WantTextInput || _activeItem;
        ImGui.End();
        _controller.Render();
        return requested;
    }

    private static PlanetSettings DrawSettings(PlanetSettings settings)
    {
        int seed = settings.Seed;
        float mountainHeight = settings.MountainHeight;
        float roughness = settings.Roughness;
        float snowLine = settings.SnowLine;

        ImGui.PushItemWidth(-1);
        ImGui.TextUnformatted("Seed");
        ImGui.InputInt("##Seed", ref seed, 0, 0, ImGuiInputTextFlags.EnterReturnsTrue);
        ImGui.TextUnformatted("Mountain height");
        ImGui.SliderFloat("##MountainHeight", ref mountainHeight, 0, 2, "%.2fx", ImGuiSliderFlags.AlwaysClamp);
        ImGui.TextUnformatted("Terrain roughness");
        ImGui.SliderFloat("##Roughness", ref roughness, 0, 2, "%.2fx", ImGuiSliderFlags.AlwaysClamp);
        ImGui.TextUnformatted("Snow line");
        ImGui.SliderFloat("##SnowLine", ref snowLine, 0, 16, "%.1f", ImGuiSliderFlags.AlwaysClamp);
        ImGui.PopItemWidth();

        if (ImGui.Button("Randomize Seed"))
        {
            seed = Random.Shared.Next();
        }

        ImGui.SameLine();
        if (ImGui.Button("Reset Defaults"))
        {
            return PlanetSettings.Default;
        }

        return new PlanetSettings(seed, mountainHeight, roughness, snowLine);
    }

    private static AtmosphereSettings DrawAtmosphereSettings(AtmosphereSettings settings)
    {
        bool enabled = settings.Enabled;
        float height = settings.Height;
        float density = settings.Density;

        ImGui.Checkbox("Show atmosphere", ref enabled);
        ImGui.PushItemWidth(-1);
        ImGui.TextUnformatted("Atmosphere height");
        ImGui.SliderFloat("##AtmosphereHeight", ref height, 1, 18, "%.1f", ImGuiSliderFlags.AlwaysClamp);
        ImGui.TextUnformatted("Density");
        ImGui.SliderFloat("##AtmosphereDensity", ref density, 0, 2.5f, "%.2fx", ImGuiSliderFlags.AlwaysClamp);
        ImGui.PopItemWidth();

        return new AtmosphereSettings(enabled, height, density);
    }

    private static unsafe void ConfigureIo()
    {
        var io = ImGui.GetIO();
        io.FontGlobalScale = 1.1f;
        io.NativePtr->IniFilename = null;
    }

    public void Dispose() => _controller.Dispose();
}
