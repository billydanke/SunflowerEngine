using System.Numerics;
using Sunflower.Engine.Graphics;

namespace Sunflower.Sandbox.Planet;

internal sealed class PlanetScene(PlanetDefinition definition, Vector3 sunDirection, Vector3 initialRadial) : IDisposable
{
    private static readonly Vector3 Background = new(0.025f, 0.045f, 0.085f);
    private readonly PlanetTerrainBuild _build = new(definition.Terrain);

    private List<Mesh> _terrainMeshes = [];
    private PlanetTerrain? _terrain;
    private MeshUpload? _pendingUpload;
    private PlanetTerrain? _pendingTerrain;
    private IndexBuffer? _chunkIndices;
    private PlanetCamera? _camera;
    private SurfaceHit? _marker;
    private Mesh? _pin;

    public PlanetDefinition Definition => definition;
    public PlanetSettings? Applied => _terrain?.Settings;
    public string? Error => _build.Error;
    public float Altitude => _camera?.Altitude ?? 0;
    public int TriangleCount => _terrain?.TriangleCount ?? 0;

    public void Edit(PlanetSettings settings, AtmosphereSettings atmosphere)
    {
        definition.Terrain = settings;
        definition.Atmosphere = atmosphere;
        _build.Request(settings);
    }

    public void Update(float deltaTime, Vector2 orbit)
    {
        if (_camera is not PlanetCamera camera)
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
        if (_marker is SurfaceHit marker)
        {
            _camera?.Focus(marker.Position);
        }
    }

    public void Render(Renderer renderer, PlanetAtmosphere atmosphere, int width, int height, Vector2? pick)
    {
        if (_pendingUpload is { IsCompleted: true } upload)
        {
            FinishUpload(renderer, upload, _pendingTerrain!);
        }

        // Terrain that is still uploading counts as applied, otherwise it would be built again.
        if (_build.Poll(_pendingTerrain?.Settings ?? Applied) is PlanetTerrain replacement)
        {
            StartUpload(renderer, replacement);
        }

        if (_camera is not PlanetCamera camera || _terrain is not PlanetTerrain terrain)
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
        foreach (var mesh in _terrainMeshes)
        {
            renderer.Draw(mesh, renderer.DefaultMaterial, Matrix4x4.Identity, view, Vector3.One, sunDirection);
        }

        if (_marker is SurfaceHit marker)
        {
            _pin ??= CubeGeometry.Create(renderer);
            DrawMarker(renderer, view, marker);
        }

        if (settings.IsVisible)
        {
            atmosphere.Composite(view, PlanetSurface.Radius, sunDirection, settings);
        }
    }

    private void StartUpload(Renderer renderer, PlanetTerrain terrain)
    {
        _chunkIndices ??= renderer.CreateIndexBuffer(PlanetTerrain.ChunkIndices);
        _pendingUpload?.Dispose();
        _pendingUpload = renderer.UploadMeshes([.. terrain.Chunks.Select(chunk => chunk.Vertices)], _chunkIndices);
        _pendingTerrain = terrain;
    }

    private void FinishUpload(Renderer renderer, MeshUpload upload, PlanetTerrain replacement)
    {
        _pendingUpload = null;
        _pendingTerrain = null;
        SurfaceHit? marker;
        List<Mesh> meshes;
        try
        {
            marker = definition.MarkerDirection is Vector3 radial ? replacement.GetSurface(radial) : null;
            renderer.CheckGraphicsErrors();
            meshes = upload.TakeMeshes();
        }
        catch (Exception exception)
        {
            upload.Dispose();
            _build.ReportError(exception);
            return;
        }

        if (_camera is null)
        {
            _camera = new PlanetCamera(replacement, initialRadial);
        }
        else
        {
            _camera.SetTerrain(replacement);
        }

        DisposeTerrainMeshes();
        _terrain = replacement;
        _terrainMeshes = meshes;
        _marker = marker;
    }

    private void DrawMarker(Renderer renderer, Camera view, SurfaceHit marker)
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

    private void DisposeTerrainMeshes()
    {
        foreach (var mesh in _terrainMeshes)
        {
            mesh.Dispose();
        }

        _terrainMeshes = [];
    }

    public void Dispose()
    {
        _build.Dispose();
        _pin?.Dispose();
        _pendingUpload?.Dispose();
        DisposeTerrainMeshes();
        _chunkIndices?.Dispose();
    }
}
