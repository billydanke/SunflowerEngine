using System.Numerics;
using Sunflower.Simulation;

namespace Sunflower.Planets;

/// <param name="Position">Relative to the planet's center.</param>
/// <param name="Normal">Points away from the ground.</param>
public readonly record struct SurfacePoint(Vector3 Position, Vector3 Normal)
{
    /// <summary>Angle between the ground and the horizontal, in radians.</summary>
    public float Slope => MathF.Acos(Math.Clamp(Vector3.Dot(Normal, Vector3.Normalize(Position)), -1, 1));
}

/// <summary>
/// Terrain heights on a sphere, stored as a grid on each face of a cube. Lookups return exactly the surface
/// that is drawn, because both use the same triangles. Immutable, so any thread can use it.
/// </summary>
public sealed class PlanetTerrain
{
    public const int FaceCount = 6;
    private static readonly Face[] Faces =
    [
        new(Vector3.UnitX, -Vector3.UnitZ), new(-Vector3.UnitX, Vector3.UnitZ),
        new(Vector3.UnitY, Vector3.UnitX), new(-Vector3.UnitY, Vector3.UnitX),
        new(Vector3.UnitZ, Vector3.UnitX), new(-Vector3.UnitZ, -Vector3.UnitX)
    ];

    private readonly int _cellsPerFace;

    // Distance from the center to each grid point.
    private readonly float[] _radii;
    private readonly (Vector3 Center, float Radius)[] _chunkBounds;

    /// <param name="source">Describes the shape. Only used while building.</param>
    /// <param name="chunksPerEdge">Chunks along each edge of a cube face.</param>
    /// <param name="cellsPerChunk">Grid cells along each edge of a chunk.</param>
    public PlanetTerrain(IHeightSource source, float radius, int chunksPerEdge = 8, int cellsPerChunk = 32, CancellationToken cancellationToken = default)
    {
        if (!float.IsFinite(radius) || radius <= 0) throw new ArgumentOutOfRangeException(nameof(radius));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(chunksPerEdge);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cellsPerChunk);

        Radius = radius;
        ChunksPerEdge = chunksPerEdge;
        CellsPerChunk = cellsPerChunk;
        _cellsPerFace = chunksPerEdge * cellsPerChunk;
        int stride = _cellsPerFace + 1;
        _radii = new float[FaceCount * stride * stride];
        for (int face = 0; face < FaceCount; face++)
        {
            for (int y = 0; y < stride; y++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                for (int x = 0; x < stride; x++)
                {
                    float distance = radius + source.GetHeight(GetDirection(face, x, y));
                    if (!(distance > 0) || !float.IsFinite(distance)) throw new ArgumentException("Terrain heights must be finite and stay above the planet's center.", nameof(source));

                    _radii[GetIndex(face, x, y)] = distance;
                }
            }
        }

        _chunkBounds = new (Vector3, float)[FaceCount * chunksPerEdge * chunksPerEdge];
        for (int chunk = 0; chunk < _chunkBounds.Length; chunk++)
        {
            _chunkBounds[chunk] = MeasureChunk(chunk);
        }

        var hash = new StateHash();
        hash.Add<float>(_radii);
        hash.Add((ulong)chunksPerEdge << 32 | (uint)cellsPerChunk);
        hash.Add<float>([radius]);
        Checksum = hash.Value;
    }

    /// <summary>Distance from the center to a height of zero.</summary>
    public float Radius { get; }
    public int ChunksPerEdge { get; }
    public int CellsPerChunk { get; }
    public int ChunkCount => _chunkBounds.Length;
    public int TriangleCount => ChunkCount * CellsPerChunk * CellsPerChunk * 2;
    public ulong Checksum { get; }

    /// <summary>Returns the ground in a direction from the planet's center. Takes the same time for any direction or grid size.</summary>
    /// <param name="direction">Doesn't have to be normalized.</param>
    public SurfacePoint GetSurface(Vector3 direction)
    {
        int face = FindFace(direction);
        ref readonly Face axes = ref Faces[face];
        float scale = 0.5f * _cellsPerFace / Vector3.Dot(direction, axes.Normal);
        float u = Vector3.Dot(direction, axes.Right) * scale + 0.5f * _cellsPerFace;
        float v = Vector3.Dot(direction, axes.Up) * scale + 0.5f * _cellsPerFace;
        int x = Math.Clamp((int)u, 0, _cellsPerFace - 1);
        int y = Math.Clamp((int)v, 0, _cellsPerFace - 1);

        // Lines through the center project straight edges onto straight edges, so the cell's diagonal
        // on the cube separates the same two triangles that the mesh uses.
        Vector3 a = GetPoint(face, x, y);
        Vector3 c = GetPoint(face, x + 1, y + 1);
        Vector3 cross = u - x >= v - y
            ? Vector3.Cross(GetPoint(face, x + 1, y) - a, c - a)
            : Vector3.Cross(c - a, GetPoint(face, x, y + 1) - a);
        return new SurfacePoint(direction * (Vector3.Dot(a, cross) / Vector3.Dot(direction, cross)), Vector3.Normalize(cross));
    }

    /// <summary>Finds where a ray first meets the terrain. Slower than <see cref="GetSurface"/>, so use it for things like mouse picking.</summary>
    /// <param name="direction">A normalized direction.</param>
    public bool TryPick(Vector3 origin, Vector3 direction, out SurfacePoint hit)
    {
        hit = default;
        float nearest = float.PositiveInfinity;
        for (int chunk = 0; chunk < _chunkBounds.Length; chunk++)
        {
            var (center, radius) = _chunkBounds[chunk];
            Vector3 toCenter = center - origin;
            float alongRay = Math.Clamp(Vector3.Dot(toCenter, direction), 0, nearest);
            if (Vector3.DistanceSquared(toCenter, direction * alongRay) > radius * radius + 0.001f) continue;

            var (face, column, row) = GetChunkOrigin(chunk);
            for (int y = row; y < row + CellsPerChunk; y++)
            {
                Vector3 a = GetPoint(face, column, y);
                Vector3 d = GetPoint(face, column, y + 1);
                for (int x = column; x < column + CellsPerChunk; x++)
                {
                    Vector3 b = GetPoint(face, x + 1, y);
                    Vector3 c = GetPoint(face, x + 1, y + 1);
                    Test(a, b, c, ref hit);
                    Test(a, c, d, ref hit);
                    a = b;
                    d = c;
                }
            }
        }

        return float.IsFinite(nearest);

        void Test(Vector3 a, Vector3 b, Vector3 c, ref SurfacePoint hit)
        {
            if (!IntersectTriangle(origin, direction, a, b, c, out float distance) || distance >= nearest) return;

            nearest = distance;
            hit = new SurfacePoint(origin + direction * distance, Vector3.Normalize(Vector3.Cross(b - a, c - a)));
        }
    }

    /// <summary>Returns the face and first grid point of a chunk.</summary>
    internal (int Face, int Column, int Row) GetChunkOrigin(int chunk)
    {
        var (faceAndRow, column) = Math.DivRem(chunk, ChunksPerEdge);
        var (face, row) = Math.DivRem(faceAndRow, ChunksPerEdge);
        return (face, column * CellsPerChunk, row * CellsPerChunk);
    }

    /// <summary>Returns the normalized direction to a grid point. Faces that share an edge agree exactly along it.</summary>
    internal Vector3 GetDirection(int face, int x, int y)
    {
        ref readonly Face axes = ref Faces[face];
        return Vector3.Normalize(axes.Normal * _cellsPerFace + axes.Right * (2 * x - _cellsPerFace) + axes.Up * (2 * y - _cellsPerFace));
    }

    internal float GetHeight(int face, int x, int y) => _radii[GetIndex(face, x, y)] - Radius;

    internal Vector3 GetPoint(int face, int x, int y) => GetDirection(face, x, y) * _radii[GetIndex(face, x, y)];

    private int GetIndex(int face, int x, int y)
    {
        int stride = _cellsPerFace + 1;
        return (face * stride + y) * stride + x;
    }

    private static int FindFace(Vector3 direction)
    {
        Vector3 size = Vector3.Abs(direction);
        if (size.X >= size.Y && size.X >= size.Z) return direction.X >= 0 ? 0 : 1;
        if (size.Y >= size.Z) return direction.Y >= 0 ? 2 : 3;
        return direction.Z >= 0 ? 4 : 5;
    }

    private (Vector3 Center, float Radius) MeasureChunk(int chunk)
    {
        var (face, column, row) = GetChunkOrigin(chunk);
        var minimum = new Vector3(float.PositiveInfinity);
        var maximum = new Vector3(float.NegativeInfinity);
        for (int y = row; y <= row + CellsPerChunk; y++)
        {
            for (int x = column; x <= column + CellsPerChunk; x++)
            {
                Vector3 point = GetPoint(face, x, y);
                minimum = Vector3.Min(minimum, point);
                maximum = Vector3.Max(maximum, point);
            }
        }

        Vector3 center = (minimum + maximum) * 0.5f;
        return (center, Vector3.Distance(center, maximum));
    }

    private static bool IntersectTriangle(Vector3 origin, Vector3 ray, Vector3 a, Vector3 b, Vector3 c, out float distance)
    {
        const float edgeTolerance = 1e-5f;
        distance = 0;
        Vector3 ab = b - a;
        Vector3 ac = c - a;
        Vector3 p = Vector3.Cross(ray, ac);
        float determinant = Vector3.Dot(ab, p);
        if (MathF.Abs(determinant) < 1e-6f) return false;

        float inverse = 1 / determinant;
        Vector3 fromA = origin - a;
        float u = Vector3.Dot(fromA, p) * inverse;
        Vector3 q = Vector3.Cross(fromA, ab);
        float v = Vector3.Dot(ray, q) * inverse;
        distance = Vector3.Dot(ac, q) * inverse;
        return distance >= 0 && u >= -edgeTolerance && v >= -edgeTolerance && u + v <= 1 + edgeTolerance;
    }

    private readonly struct Face(Vector3 normal, Vector3 right)
    {
        public readonly Vector3 Normal = normal;
        public readonly Vector3 Right = right;
        public readonly Vector3 Up = Vector3.Cross(normal, right);
    }
}
