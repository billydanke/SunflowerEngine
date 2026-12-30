using ImGuiNET;
using Sunflower.Planets.Rendering;

namespace Sunflower.Sandbox.Planet;

internal static class PlanetEditorPanel
{
    public static void Draw(PlanetScene scene)
    {
        ImGui.TextUnformatted($"Altitude  {scene.Altitude:F1}");
        float rate = ImGui.GetIO().Framerate;
        float milliseconds = rate > 0 ? 1000f / rate : 0;
        ImGui.TextUnformatted($"Frame  {milliseconds:F1} ms");
        ImGui.TextUnformatted($"Terrain  {scene.TriangleCount:N0} triangles");
        ImGui.Separator();

        PlanetSettings requested = DrawSettings(scene.Definition.Terrain);
        ImGui.Separator();
        if (scene.Error is string error)
        {
            ImGui.TextWrapped($"Terrain update failed. {error}");
        }
        else
        {
            ImGui.TextUnformatted(requested == scene.Applied ? "Terrain up to date" : "Building terrain...");
        }

        ImGui.Separator();
        AtmosphereSettings atmosphere = scene.Definition.Atmosphere;
        if (ImGui.CollapsingHeader("Atmosphere", ImGuiTreeNodeFlags.DefaultOpen))
        {
            atmosphere = DrawAtmosphereSettings(atmosphere);
        }

        scene.Edit(requested, atmosphere);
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
}
