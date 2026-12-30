using System.Numerics;
using Sunflower.Engine.Graphics;

namespace Sunflower.Planets.Rendering;

/// <summary>Draws one planet's terrain. A replacement uploads over several frames while the current one stays visible.</summary>
public sealed class PlanetRenderer(Renderer renderer) : IDisposable
{
    private TerrainMeshes? _current;
    private PlanetMesh? _pending;
    private IndexBuffer? _pendingIndices;
    private MeshUpload? _upload;

    /// <summary>The terrain being drawn, or null until the first one is ready.</summary>
    public PlanetTerrain? Terrain => _current?.Terrain;

    /// <summary>Starts uploading a planet. Replaces any upload that hasn't finished.</summary>
    public void SetPlanet(PlanetMesh planet)
    {
        CancelUpload();
        _pendingIndices = renderer.CreateIndexBuffer(PlanetMesh.CreateChunkIndices(planet.Terrain.CellsPerChunk));
        _upload = renderer.UploadMeshes(planet.Chunks, _pendingIndices);
        _pending = planet;
    }

    /// <summary>Call once per frame. Returns true when a new planet becomes visible, and throws if its upload failed.</summary>
    public bool Update()
    {
        if (_upload is not { IsCompleted: true }) return false;

        try
        {
            renderer.CheckGraphicsErrors();
            var replacement = new TerrainMeshes(_pending!.Terrain, _upload.TakeMeshes(), _pendingIndices!);
            _pendingIndices = null;
            _current?.Dispose();
            _current = replacement;
            return true;
        }
        finally
        {
            CancelUpload();
        }
    }

    public void Draw(Material material, in Matrix4x4 world, Camera camera, Vector3 directionToLight)
    {
        if (_current is null) return;

        foreach (var mesh in _current.Meshes)
        {
            renderer.Draw(mesh, material, world, camera, Vector3.One, directionToLight);
        }
    }

    public void Dispose()
    {
        CancelUpload();
        _current?.Dispose();
        _current = null;
    }

    private void CancelUpload()
    {
        _upload?.Dispose();
        _pendingIndices?.Dispose();
        _upload = null;
        _pendingIndices = null;
        _pending = null;
    }

    private sealed record TerrainMeshes(PlanetTerrain Terrain, List<Mesh> Meshes, IndexBuffer Indices) : IDisposable
    {
        public void Dispose()
        {
            foreach (var mesh in Meshes)
            {
                mesh.Dispose();
            }

            Indices.Dispose();
        }
    }
}
