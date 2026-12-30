using System.Numerics;
using Sunflower.Engine.Graphics;

namespace Sunflower.Sandbox.Planet;

internal sealed class PlanetTerrain
{
    private const int ChunksPerEdge = 8;
    private const int CellsPerChunk = 32;
    private const int CellsPerFace = ChunksPerEdge * CellsPerChunk;
    private static readonly (Vector3 Normal, Vector3 Right)[] Faces =
    [
        (Vector3.UnitX, -Vector3.UnitZ), (-Vector3.UnitX, Vector3.UnitZ),
        (Vector3.UnitY, Vector3.UnitX), (-Vector3.UnitY, Vector3.UnitX),
        (Vector3.UnitZ, Vector3.UnitX), (-Vector3.UnitZ, -Vector3.UnitX)
    ];

    /// <summary>Every chunk of every planet has the same triangle layout.</summary>
    public static uint[] ChunkIndices { get; } = CreateIndices(CellsPerChunk);

    public PlanetTerrain(PlanetSettings settings, CancellationToken cancellationToken = default)
    {
        var surface = new PlanetSurface(settings);
        Settings = settings;
        MaximumRadius = surface.MaximumRadius;
        var chunks = new List<TerrainChunk>(Faces.Length * ChunksPerEdge * ChunksPerEdge);
        foreach (var face in Faces)
        {
            for (int row = 0; row < ChunksPerEdge; row++)
            {
                for (int column = 0; column < ChunksPerEdge; column++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    const int stride = CellsPerChunk + 1;
                    var vertices = new Vertex[stride * stride];
                    FillVertices(vertices, surface, face, CellsPerChunk, CellsPerFace, column, row);
                    chunks.Add(new TerrainChunk(vertices, ChunkIndices));
                }
            }
        }

        Chunks = chunks;
        TriangleCount = chunks.Count * (ChunkIndices.Length / 3);
    }

    public IReadOnlyList<TerrainChunk> Chunks { get; }
    public PlanetSettings Settings { get; }
    public float MaximumRadius { get; }
    public int TriangleCount { get; }

    public static (Vertex[] Vertices, uint[] Indices) CreatePreview(PlanetSettings settings)
    {
        const int cells = 40;
        const int verticesPerFace = (cells + 1) * (cells + 1);
        var surface = new PlanetSurface(settings);
        var vertices = new Vertex[Faces.Length * verticesPerFace];
        uint[] faceIndices = CreateIndices(cells);
        var indices = new uint[Faces.Length * faceIndices.Length];
        for (int face = 0; face < Faces.Length; face++)
        {
            int vertexStart = face * verticesPerFace;
            FillVertices(vertices.AsSpan(vertexStart, verticesPerFace), surface, Faces[face],
                cells, cells, scale: 1f / PlanetSurface.Radius);
            int indexStart = face * faceIndices.Length;
            for (int i = 0; i < faceIndices.Length; i++)
            {
                indices[indexStart + i] = (uint)vertexStart + faceIndices[i];
            }
        }

        return (vertices, indices);
    }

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

    private static void FillVertices(Span<Vertex> vertices, PlanetSurface surface, (Vector3 Normal, Vector3 Right) face,
        int chunkCells, int faceCells, int column = 0, int row = 0, float scale = 1)
    {
        var (normal, right) = face;
        Vector3 up = Vector3.Cross(normal, right);
        int stride = chunkCells + 1;
        for (int y = 0; y < stride; y++)
        {
            int v = 2 * (row * chunkCells + y) - faceCells;
            for (int x = 0; x < stride; x++)
            {
                int u = 2 * (column * chunkCells + x) - faceCells;
                // Shared edges use identical integer cube coordinates on both faces.
                Vector3 cubePoint = normal * faceCells + right * u + up * v;
                Vertex sample = surface.Sample(Vector3.Normalize(cubePoint));
                vertices[y * stride + x] = new Vertex(sample.Position * scale, sample.Normal, sample.Color);
            }
        }
    }

    private static uint[] CreateIndices(int cells)
    {
        uint stride = (uint)(cells + 1);
        var indices = new uint[cells * cells * 6];
        int index = 0;
        for (uint y = 0; y < cells; y++)
        {
            for (uint x = 0; x < cells; x++)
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
