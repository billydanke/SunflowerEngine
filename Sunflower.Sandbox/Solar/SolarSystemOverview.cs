using System.Numerics;
using ImGuiNET;
using Sunflower.Engine.Graphics;
using Sunflower.Sandbox.Planet;

namespace Sunflower.Sandbox.Solar;

internal sealed class SolarSystemOverview(int seed) : IDisposable
{
    private static readonly Vector3 Background = new(0.035f, 0.054f, 0.085f);
    private static readonly Vector3 RingColor = new(0.26f, 0.37f, 0.52f);
    private static readonly Vector3 SelectedColor = new(0.37f, 0.83f, 0.98f);
    private static readonly Vector3 StarColor = new(1f, 0.72f, 0.26f);
    private static readonly Vector3 PreviewBrightness = new(1.38f);

    private SolarSystemLayout _layout = SolarSystemLayout.Generate(seed);
    private int _draftSeed = seed;
    private int _selectedIndex;
    private readonly Dictionary<int, (PlanetSettings Settings, Mesh Mesh)> _previews = [];
    private Mesh? _star;
    private Mesh? _ring;
    private Mesh? _selectionRing;
    private float _yaw = 0.28f;
    private float _pitch = 1.03f;
    private float _zoom = 1;

    public void Orbit(Vector2 delta)
    {
        _yaw = MathF.IEEERemainder(_yaw + delta.X, MathF.Tau);
        _pitch = Math.Clamp(_pitch - delta.Y, 0.40f, 1.48f);
    }

    public void Zoom(float steps) => _zoom = Math.Clamp(_zoom * MathF.Pow(0.87f, steps), 0.48f, 2f);

    public void ResetCamera()
    {
        _yaw = 0.28f;
        _pitch = 1.03f;
        _zoom = 1f;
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
                _selectedIndex = i;
            }
        }

        ImGui.Separator();
        return ImGui.Button("Edit Planet") ? _layout.Planets[_selectedIndex] : null;
    }

    public void Render(Renderer renderer, int clientWidth, Vector2? pick)
    {
        _star ??= SystemGeometry.CreateSphere(renderer);
        _ring ??= SystemGeometry.CreateOrbitRing(renderer);
        _selectionRing ??= SystemGeometry.CreateOrbitRing(renderer, innerRadius: 0.86f);

        var (sinYaw, cosYaw) = MathF.SinCos(_yaw);
        var (sinPitch, cosPitch) = MathF.SinCos(_pitch);
        var outward = new Vector3(sinYaw * cosPitch, sinPitch, cosYaw * cosPitch);
        float distance = _layout.Extent * 3;
        Matrix4x4 view = Matrix4x4.CreateLookAt(outward * distance, Vector3.Zero, Vector3.UnitY);

        float sidebarFraction = Math.Min(0.6f, (EditorOverlay.SystemPanelWidth(clientWidth) + 32f) / Math.Max(clientWidth, 1));
        float aspect = renderer.AspectRatio;
        float visibleAspect = aspect * (1 - sidebarFraction);
        float halfHeight = _layout.Extent * 1.06f * _zoom / Math.Min(1, visibleAspect);
        float halfWidth = halfHeight * aspect;
        float unitsPerPixel = 2 * halfWidth / Math.Max(clientWidth, 1);
        Matrix4x4 projection = Matrix4x4.CreateOrthographic(2 * halfWidth, 2 * halfHeight, 1, distance * 2) *
            Matrix4x4.CreateTranslation(sidebarFraction, 0, 0);
        Matrix4x4 viewProjection = view * projection;

        if (pick is Vector2 ndc && Matrix4x4.Invert(viewProjection, out var inverse))
        {
            Vector3 origin = Vector3.Transform(new Vector3(ndc, 0), inverse);
            PickPlanet(origin, -outward, unitsPerPixel);
        }

        renderer.Clear(Background);
        renderer.Draw(_star, Matrix4x4.CreateScale(SolarSystemLayout.StarRadius), viewProjection, StarColor, outward);
        for (int i = 0; i < _layout.Planets.Count; i++)
        {
            OrbitingPlanet planet = _layout.Planets[i];
            bool selected = i == _selectedIndex;
            float radius = DisplayRadius(planet, unitsPerPixel);
            Matrix4x4 world = Matrix4x4.CreateScale(radius) * Matrix4x4.CreateTranslation(planet.Position);
            Vector3 light = Vector3.Normalize(Vector3.Normalize(-planet.Position) + outward * 0.72f);
            renderer.Draw(Preview(renderer, planet), world, viewProjection, PreviewBrightness, light);
            renderer.Draw(_ring, Matrix4x4.CreateScale(planet.OrbitRadius), viewProjection,
                selected ? SelectedColor : RingColor, Vector3.UnitY);
            if (selected)
            {
                Matrix4x4 target = Matrix4x4.CreateScale(radius * 1.6f) * Matrix4x4.CreateTranslation(planet.Position);
                renderer.Draw(_selectionRing, target, viewProjection, SelectedColor, Vector3.UnitY);
            }
        }
    }

    private static float DisplayRadius(OrbitingPlanet planet, float unitsPerPixel) =>
        Math.Max(planet.PreviewRadius, 5.8f * unitsPerPixel);

    private void PickPlanet(Vector3 origin, Vector3 direction, float unitsPerPixel)
    {
        float nearest = RayDistance(origin, direction, Vector3.Zero, SolarSystemLayout.StarRadius);
        for (int i = 0; i < _layout.Planets.Count; i++)
        {
            OrbitingPlanet planet = _layout.Planets[i];
            float hit = RayDistance(origin, direction, planet.Position, DisplayRadius(planet, unitsPerPixel) * 1.10f);
            if (hit < nearest)
            {
                _selectedIndex = i;
                nearest = hit;
            }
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

        Mesh mesh = SystemGeometry.CreateSphere(renderer, planet.Definition.Terrain);
        preview.Mesh?.Dispose();
        _previews[planet.Number] = (planet.Definition.Terrain, mesh);
        return mesh;
    }

    private void Generate()
    {
        DisposePreviews();
        _layout = SolarSystemLayout.Generate(_draftSeed);
        _selectedIndex = 0;
        ResetCamera();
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
    }
}
