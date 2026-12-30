using System.Numerics;
using Sunflower.Engine.Graphics;

namespace Sunflower.Planets.Rendering;

/// <summary>The look of a planet's ground, supplied by the game. May be called from several threads at once.</summary>
public interface IPlanetPalette
{
    /// <param name="direction">Normalized direction from the planet's center.</param>
    /// <param name="height">Height above the planet's base radius.</param>
    Vector3 GetColor(Vector3 direction, float height);
}

/// <summary>Terrain with the vertices to draw it. Creating one takes a while, so do it on a background thread.</summary>
public sealed class PlanetMesh
{
    private PlanetMesh(PlanetTerrain terrain, Vertex[][] chunks)
    {
        Terrain = terrain;
        Chunks = chunks;
    }

    public PlanetTerrain Terrain { get; }
    internal Vertex[][] Chunks { get; }

    /// <param name="heights">The source the terrain was built from. Used for smooth normals.</param>
    public static PlanetMesh Create(PlanetTerrain terrain, IHeightSource heights, IPlanetPalette palette, CancellationToken cancellationToken = default)
    {
        var chunks = new Vertex[terrain.ChunkCount][];
        for (int chunk = 0; chunk < chunks.Length; chunk++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            chunks[chunk] = CreateChunk(terrain, heights, palette, chunk);
        }

        return new PlanetMesh(terrain, chunks);
    }

    /// <summary>Joins all chunks into one mesh, which suits small planets seen from far away.</summary>
    public Mesh CreateSingleMesh(Renderer renderer)
    {
        uint[] chunkIndices = CreateChunkIndices(Terrain.CellsPerChunk);
        var vertices = new List<Vertex>();
        var indices = new List<uint>();
        foreach (var chunk in Chunks)
        {
            uint first = (uint)vertices.Count;
            vertices.AddRange(chunk);
            indices.AddRange(chunkIndices.Select(index => first + index));
        }

        return renderer.CreateMesh(vertices.ToArray(), indices.ToArray());
    }

    internal static uint[] CreateChunkIndices(int cells)
    {
        uint stride = (uint)(cells + 1);
        var indices = new uint[cells * cells * 6];
        int index = 0;
        for (uint y = 0; y < cells; y++)
        {
            for (uint x = 0; x < cells; x++)
            {
                // PlanetTerrain.GetSurface relies on the diagonal running from the lower left to the upper right.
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

    private static Vertex[] CreateChunk(PlanetTerrain terrain, IHeightSource heights, IPlanetPalette palette, int chunk)
    {
        var (face, column, row) = terrain.GetChunkOrigin(chunk);
        int stride = terrain.CellsPerChunk + 1;
        var vertices = new Vertex[stride * stride];
        for (int y = 0; y < stride; y++)
        {
            for (int x = 0; x < stride; x++)
            {
                Vector3 direction = terrain.GetDirection(face, column + x, row + y);
                vertices[y * stride + x] = new Vertex(
                    terrain.GetPoint(face, column + x, row + y),
                    GetSmoothNormal(heights, terrain.Radius, direction),
                    palette.GetColor(direction, terrain.GetHeight(face, column + x, row + y)));
            }
        }

        return vertices;
    }

    private static Vector3 GetSmoothNormal(IHeightSource heights, float radius, Vector3 direction)
    {
        const float step = 0.002f;
        Vector3 tangent = SphereMath.AnyPerpendicular(direction);
        Vector3 bitangent = Vector3.Cross(direction, tangent);
        Vector3 alongTangent = GetPoint(direction + tangent * step) - GetPoint(direction - tangent * step);
        Vector3 alongBitangent = GetPoint(direction + bitangent * step) - GetPoint(direction - bitangent * step);
        return Vector3.Normalize(Vector3.Cross(alongTangent, alongBitangent));

        Vector3 GetPoint(Vector3 toward)
        {
            toward = Vector3.Normalize(toward);
            return toward * (radius + heights.GetHeight(toward));
        }
    }
}
