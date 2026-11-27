using System.Numerics;
using ImGuiNET;
using Sunflower.Engine.Graphics;
using Sunflower.Sandbox.Planet;

namespace Sunflower.Sandbox.Solar;

internal sealed class SolarSystemOverview : IDisposable
{
    private static readonly Vector3 Background = new(0.035f, 0.054f, 0.085f);
    private static readonly Vector3 RingColor = new(0.26f, 0.37f, 0.52f);
    private static readonly Vector3 SelectedColor = new(0.37f, 0.83f, 0.98f);
    private static readonly Vector3 StarColor = new(1f, 0.72f, 0.26f);
    private static readonly Vector3 PreviewBrightness = new(1.38f);

    private readonly SolarCamera _camera;
    private SolarSystemLayout _layout;
    private int _draftSeed;
    private int _selectedIndex;
    private bool _framingSystem = true;
    private readonly Dictionary<int, (PlanetSettings Settings, Mesh Mesh)> _previews = [];
    private Mesh? _star;
    private Mesh? _ring;
    private Mesh? _selectionRing;
    private SystemAtmospheres? _atmospheres;

    public SolarSystemOverview(int seed)
    {
        _layout = SolarSystemLayout.Generate(seed);
        _draftSeed = seed;
        _camera = new SolarCamera(_layout.Extent);
    }

    public void Update(float deltaTime, Vector2 orbit) => _camera.Update(deltaTime, orbit);

    public void Zoom(float steps)
    {
        if (_framingSystem && steps > 0)
        {
            SelectPlanet(_selectedIndex);
        }

        _camera.Zoom(steps, _layout.Planets[_selectedIndex].PreviewRadius);
    }

    public void FrameSystem()
    {
        _framingSystem = true;
        _camera.FrameSystem(_layout.Extent);
    }

    private void SelectPlanet(int index)
    {
        _selectedIndex = index;
        _framingSystem = false;
        _camera.Focus(_layout.Planets[index].Position);
    }

    public OrbitingPlanet? DrawPanel()
    {
        ImGui.TextUnformatted("System seed");
        ImGui.SetNextItemWidth(-1);
        bool generate = ImGui.InputInt("##SystemSeed", ref _draftSeed, 0, 0, ImGuiInputTextFlags.EnterReturnsTrue);
        generate |= ImGui.Button("Generate System");
        ImGui.SameLine();
        if (ImGui.Button("Randomize"))
        {
            _draftSeed = Random.Shared.Next();
            generate = true;
        }

        if (generate)
        {
            Generate();
        }

        ImGui.Separator();
        ImGui.TextUnformatted($"{_layout.Planets.Count} planets  |  Seed {_layout.Seed}");
        for (int i = 0; i < _layout.Planets.Count; i++)
        {
            OrbitingPlanet planet = _layout.Planets[i];
            if (ImGui.Selectable($"{planet.Name}  |  Orbit {planet.OrbitRadius:F1}", i == _selectedIndex))
            {
                SelectPlanet(i);
            }
        }

        ImGui.Separator();
        bool edit = ImGui.Button("Edit Planet");
        ImGui.SameLine();
        if (ImGui.Button("Frame System"))
        {
            FrameSystem();
        }

        return edit ? _layout.Planets[_selectedIndex] : null;
    }

    public void Render(Renderer renderer, int clientWidth, int width, int height, Vector2? pick)
    {
        _star ??= SystemGeometry.CreateSphere(renderer);
        _ring ??= SystemGeometry.CreateOrbitRing(renderer);
        _selectionRing ??= SystemGeometry.CreateOrbitRing(renderer, innerRadius: 0.86f);

        float sidebarFraction = Math.Min(0.6f, (EditorOverlay.SystemPanelWidth(clientWidth) + 32f) / Math.Max(clientWidth, 1));
        SolarView view = _camera.CreateView(renderer.AspectRatio, clientWidth, sidebarFraction);

        if (pick is Vector2 ndc)
        {
            Vector3 origin = Vector3.Transform(new Vector3(ndc, 0), view.InverseViewProjection);
            PickPlanet(origin, view);
        }

        bool showAtmospheres = _layout.Planets.Any(static planet => planet.Definition.Atmosphere.IsVisible);
        if (showAtmospheres)
        {
            _atmospheres ??= new SystemAtmospheres(renderer);
            _atmospheres.BeginScene(renderer, width, height);
        }

        renderer.Clear(Background);
        renderer.Draw(_star, Matrix4x4.CreateScale(SolarSystemLayout.StarRadius),
            view.ViewProjection, StarColor, view.Outward);
        float focusedPixels = _layout.Planets[_selectedIndex].PreviewRadius / view.UnitsPerPixel;
        float guideOpacity = Math.Clamp((60f - focusedPixels) / 38f, 0, 1);
        for (int i = 0; i < _layout.Planets.Count; i++)
        {
            OrbitingPlanet planet = _layout.Planets[i];
            bool selected = i == _selectedIndex;
            float radius = view.DisplayRadius(planet.PreviewRadius);
            Matrix4x4 world = Matrix4x4.CreateScale(radius) * Matrix4x4.CreateTranslation(planet.Position);
            Vector3 light = Vector3.Normalize(Vector3.Normalize(-planet.Position) + view.Outward * 0.72f);
            renderer.Draw(Preview(renderer, planet), world, view.ViewProjection, PreviewBrightness, light);

            // Orbit guides are useful at system scale and would otherwise obscure a close-up.
            if (guideOpacity <= 0)
            {
                continue;
            }

            Vector3 guideColor = Vector3.Lerp(Background, selected ? SelectedColor : RingColor, guideOpacity);
            renderer.Draw(_ring, Matrix4x4.CreateScale(planet.OrbitRadius), view.ViewProjection,
                guideColor, Vector3.UnitY);
            if (selected)
            {
                Matrix4x4 target = Matrix4x4.CreateScale(radius * 1.6f) * Matrix4x4.CreateTranslation(planet.Position);
                renderer.Draw(_selectionRing, target, view.ViewProjection, guideColor, Vector3.UnitY);
            }
        }

        if (showAtmospheres)
        {
            _atmospheres!.Composite(renderer, view, _layout.Planets);
        }
    }

    private void PickPlanet(Vector3 origin, SolarView view)
    {
        Vector3 direction = -view.Outward;
        float nearest = RayDistance(origin, direction, Vector3.Zero, SolarSystemLayout.StarRadius);
        int selected = -1;
        for (int i = 0; i < _layout.Planets.Count; i++)
        {
            OrbitingPlanet planet = _layout.Planets[i];
            float hit = RayDistance(origin, direction, planet.Position, view.DisplayRadius(planet.PreviewRadius) * 1.10f);
            if (hit < nearest)
            {
                selected = i;
                nearest = hit;
            }
        }

        if (selected >= 0)
        {
            SelectPlanet(selected);
        }
    }

    private static float RayDistance(Vector3 origin, Vector3 direction, Vector3 center, float radius)
    {
        Vector3 toCenter = center - origin;
        float projection = Vector3.Dot(toCenter, direction);
        float discriminant = radius * radius - Vector3.DistanceSquared(toCenter, direction * projection);
        if (discriminant < 0)
        {
            return float.PositiveInfinity;
        }

        float distance = projection - MathF.Sqrt(discriminant);
        return distance >= 0 ? distance : float.PositiveInfinity;
    }

    private Mesh Preview(Renderer renderer, OrbitingPlanet planet)
    {
        if (_previews.TryGetValue(planet.Number, out var preview) && preview.Settings == planet.Definition.Terrain)
        {
            return preview.Mesh;
        }

        var (vertices, indices) = PlanetTerrain.CreatePreview(planet.Definition.Terrain);
        Mesh mesh = renderer.CreateMesh(vertices, indices);
        preview.Mesh?.Dispose();
        _previews[planet.Number] = (planet.Definition.Terrain, mesh);
        return mesh;
    }

    private void Generate()
    {
        DisposePreviews();
        _layout = SolarSystemLayout.Generate(_draftSeed);
        _selectedIndex = 0;
        _framingSystem = true;
        _camera.FrameSystem(_layout.Extent, immediately: true);
    }

    private void DisposePreviews()
    {
        foreach (var (_, mesh) in _previews.Values)
        {
            mesh.Dispose();
        }
        _previews.Clear();
    }

    public void Dispose()
    {
        DisposePreviews();
        _selectionRing?.Dispose();
        _ring?.Dispose();
        _star?.Dispose();
        _atmospheres?.Dispose();
    }
}
