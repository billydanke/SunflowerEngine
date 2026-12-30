using System.Numerics;
using Sunflower.Engine.Graphics;
using Sunflower.Planets;
using Sunflower.Planets.Rendering;

namespace Sunflower.Sandbox.Planet;

internal sealed class PlanetScene(PlanetDefinition definition, Vector3 sunDirection, Vector3 initialRadial) : IDisposable
{
    private static readonly Vector3 Background = new(0.025f, 0.045f, 0.085f);
    private readonly PlanetTerrainBuild _build = new(definition.Terrain);

    private PlanetRenderer? _planet;
    private PlanetSettings? _uploading;
    private PlanetOrbitCamera? _camera;
    private SurfacePoint? _marker;
    private Mesh? _pin;

    public PlanetDefinition Definition => definition;
    public PlanetSettings? Applied { get; private set; }
    public string? Error => _build.Error;
    public float Altitude => _camera?.Altitude ?? 0;
    public int TriangleCount => _planet?.Terrain?.TriangleCount ?? 0;

    public void Edit(PlanetSettings settings, AtmosphereSettings atmosphere)
    {
        definition.Terrain = settings;
        definition.Atmosphere = atmosphere;
        _build.Request(settings);
    }

    public void Update(float deltaTime, Vector2 orbit)
    {
        if (_camera is not PlanetOrbitCamera camera)
        {
            return;
        }

        if (orbit != Vector2.Zero)
        {
            float sensitivity = Math.Clamp(camera.Distance / PlanetSurface.Radius, 0.02f, 1f);
            camera.Orbit(orbit.X * sensitivity, orbit.Y * sensitivity);
        }

        camera.Update(deltaTime);
    }

    public void Zoom(float steps) => _camera?.Zoom(steps);
    public void ResetCamera() => _camera?.Reset();

    public void FocusMarker()
    {
        if (_marker is SurfacePoint marker)
        {
            _camera?.Focus(marker.Position);
        }
    }

    public void Render(Renderer renderer, PlanetAtmosphere atmosphere, int width, int height, Vector2? pick)
    {
        ShowReplacement(renderer);

        // Terrain that is still uploading counts as applied, otherwise it would be built again.
        if (_build.Poll(_uploading ?? Applied) is BuiltPlanet replacement)
        {
            _planet!.SetPlanet(replacement.Mesh);
            _uploading = replacement.Settings;
        }

        if (_camera is not PlanetOrbitCamera camera || _planet?.Terrain is not PlanetTerrain terrain)
        {
            renderer.Clear(Background);
            return;
        }

        Camera view = camera.CreateView(renderer.AspectRatio);
        if (pick is Vector2 ndc && terrain.TryPick(view.Position, view.GetRay(ndc).Direction, out var hit))
        {
            definition.MarkerDirection = Vector3.Normalize(hit.Position);
            _marker = hit;
        }

        AtmosphereSettings settings = definition.Atmosphere;
        if (settings.IsVisible)
        {
            atmosphere.BeginScene(width, height);
        }

        renderer.Clear(Background);
        _planet.Draw(renderer.DefaultMaterial, Matrix4x4.Identity, view, sunDirection);

        if (_marker is SurfacePoint marker)
        {
            _pin ??= CubeGeometry.Create(renderer);
            DrawMarker(renderer, view, marker);
        }

        if (settings.IsVisible)
        {
            atmosphere.Composite(view, PlanetSurface.Radius, sunDirection, settings);
        }
    }

    private void ShowReplacement(Renderer renderer)
    {
        _planet ??= new PlanetRenderer(renderer);
        try
        {
            if (!_planet.Update()) return;
        }
        catch (Exception exception)
        {
            _uploading = null;
            _build.ReportError(exception);
            return;
        }

        PlanetTerrain terrain = _planet.Terrain!;
        Applied = _uploading;
        _uploading = null;
        _marker = definition.MarkerDirection is Vector3 radial ? terrain.GetSurface(radial) : null;
        if (_camera is null)
        {
            _camera = new PlanetOrbitCamera(terrain, initialRadial);
        }
        else
        {
            _camera.SetTerrain(terrain);
        }
    }

    private void DrawMarker(Renderer renderer, Camera view, SurfacePoint marker)
    {
        float size = Math.Clamp(Vector3.Distance(marker.Position, view.Position) * 0.024f, 0.18f, 3.4f);
        Vector3 reference = MathF.Abs(marker.Normal.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
        Vector3 forward = Vector3.Normalize(Vector3.Cross(reference, marker.Normal));

        Matrix4x4 post = Matrix4x4.CreateScale(size * 0.13f, size, size * 0.13f) *
            Matrix4x4.CreateWorld(marker.Position + marker.Normal * (size * 0.5f), forward, marker.Normal);
        Matrix4x4 cap = Matrix4x4.CreateScale(size * 0.45f) *
            Matrix4x4.CreateWorld(marker.Position + marker.Normal * size, forward, marker.Normal);

        renderer.Draw(_pin!, renderer.DefaultMaterial, post, view, new Vector3(1, 0.67f, 0.19f), sunDirection);
        renderer.Draw(_pin!, renderer.DefaultMaterial, cap, view, new Vector3(1, 0.36f, 0.10f), sunDirection);
    }

    public void Dispose()
    {
        _build.Dispose();
        _pin?.Dispose();
        _planet?.Dispose();
    }
}
