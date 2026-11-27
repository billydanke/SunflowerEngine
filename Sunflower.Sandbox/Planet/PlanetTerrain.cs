using System.Numerics;
using Sunflower.Engine.Graphics;

namespace Sunflower.Sandbox.Planet;

internal sealed class PlanetTerrain
{
    private const int ChunksPerEdge = 8;
    private const int CellsPerChunk = 32;
    private const int CellsPerFace = ChunksPerEdge * CellsPerChunk;

    public PlanetTerrain(PlanetSettings settings, CancellationToken cancellationToken = default)
    {
        (Vector3 Normal, Vector3 Right)[] faces =
        [
            (Vector3.UnitX, -Vector3.UnitZ), (-Vector3.UnitX, Vector3.UnitZ),
            (Vector3.UnitY, Vector3.UnitX), (-Vector3.UnitY, Vector3.UnitX),
            (Vector3.UnitZ, Vector3.UnitX), (-Vector3.UnitZ, -Vector3.UnitX)
        ];

        var surface = new PlanetSurface(settings);
        Settings = settings;
        MaximumRadius = surface.MaximumRadius;
        uint[] indices = CreateIndices();
        var chunks = new List<TerrainChunk>(faces.Length * ChunksPerEdge * ChunksPerEdge);
        foreach (var (normal, right) in faces)
        {
            Vector3 up = Vector3.Cross(normal, right);
            for (int row = 0; row < ChunksPerEdge; row++)
            {
                for (int column = 0; column < ChunksPerEdge; column++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    chunks.Add(new TerrainChunk(CreateVertices(surface, normal, right, up, column, row), indices));
                }
            }
        }

        Chunks = chunks;
        TriangleCount = chunks.Count * (indices.Length / 3);
    }

    public IReadOnlyList<TerrainChunk> Chunks { get; }
    public PlanetSettings Settings { get; }
    public float MaximumRadius { get; }
    public int TriangleCount { get; }

    public bool TryPick(Vector3 origin, Vector3 direction, out SurfaceHit hit)
    {
        hit = default;
        float nearest = float.PositiveInfinity;
        foreach (var chunk in Chunks)
        {
            if (chunk.TryPick(origin, direction, ref nearest, out var candidate))
            {
                hit = candidate;
            }
        }

        return float.IsFinite(nearest);
    }

    public SurfaceHit GetSurface(Vector3 radial)
    {
        if (TryPick(radial * MaximumRadius, -radial, out var hit))
        {
            return hit;
        }

        throw new InvalidOperationException("A radial ray missed the planet mesh.");
    }

    private static Vertex[] CreateVertices(PlanetSurface surface, Vector3 normal, Vector3 right, Vector3 up, int column, int row)
    {
        const int stride = CellsPerChunk + 1;
        var vertices = new Vertex[stride * stride];
        for (int y = 0; y < stride; y++)
        {
            int v = 2 * (row * CellsPerChunk + y) - CellsPerFace;
            for (int x = 0; x < stride; x++)
            {
                int u = 2 * (column * CellsPerChunk + x) - CellsPerFace;
                // Shared edges use identical integer cube coordinates on both faces.
                Vector3 cubePoint = normal * CellsPerFace + right * u + up * v;
                vertices[y * stride + x] = surface.Sample(Vector3.Normalize(cubePoint));
            }
        }

        return vertices;
    }

    private static uint[] CreateIndices()
    {
        const int stride = CellsPerChunk + 1;
        var indices = new uint[CellsPerChunk * CellsPerChunk * 6];
        int index = 0;
        for (uint y = 0; y < CellsPerChunk; y++)
        {
            for (uint x = 0; x < CellsPerChunk; x++)
            {
                uint lowerLeft = y * stride + x;
                indices[index++] = lowerLeft;
                indices[index++] = lowerLeft + 1;
                indices[index++] = lowerLeft + stride + 1;
                indices[index++] = lowerLeft;
                indices[index++] = lowerLeft + stride + 1;
                indices[index++] = lowerLeft + stride;
            }
        }

        return indices;
    }
}
