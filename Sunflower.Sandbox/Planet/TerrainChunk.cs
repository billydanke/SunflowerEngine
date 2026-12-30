using System.Numerics;
using Sunflower.Engine.Graphics;

namespace Sunflower.Sandbox.Planet;

internal readonly record struct SurfaceHit(Vector3 Position, Vector3 Normal);

internal sealed class TerrainChunk
{
    private readonly BoundingSphere _bounds;

    public TerrainChunk(Vertex[] vertices, uint[] indices)
    {
        Vertices = vertices;
        Indices = indices;
        _bounds = BoundingSphere.FromVertices(vertices);
    }

    public Vertex[] Vertices { get; }
    public uint[] Indices { get; }

    public bool TryPick(Vector3 origin, Vector3 direction, ref float nearest, out SurfaceHit hit)
    {
        hit = default;
        Vector3 toCenter = _bounds.Center - origin;
        float alongRay = Math.Clamp(Vector3.Dot(toCenter, direction), 0, nearest);
        if (Vector3.DistanceSquared(toCenter, direction * alongRay) > _bounds.Radius * _bounds.Radius + 0.001f)
        {
            return false;
        }

        bool found = false;
        for (int i = 0; i < Indices.Length; i += 3)
        {
            var a = Vertices[Indices[i]];
            var b = Vertices[Indices[i + 1]];
            var c = Vertices[Indices[i + 2]];
            if (!IntersectTriangle(origin, direction, a.Position, b.Position, c.Position, out float distance, out float u, out float v) || distance >= nearest)
            {
                continue;
            }

            nearest = distance;
            Vector3 normal = Vector3.Normalize(a.Normal * (1 - u - v) + b.Normal * u + c.Normal * v);
            hit = new SurfaceHit(origin + direction * distance, normal);
            found = true;
        }

        return found;
    }

    private static bool IntersectTriangle(Vector3 origin, Vector3 ray, Vector3 a, Vector3 b, Vector3 c, out float distance, out float u, out float v)
    {
        const float edgeTolerance = 1e-5f;
        distance = u = v = 0;
        Vector3 ab = b - a;
        Vector3 ac = c - a;
        Vector3 p = Vector3.Cross(ray, ac);
        float determinant = Vector3.Dot(ab, p);
        if (MathF.Abs(determinant) < 1e-6f)
        {
            return false;
        }

        float inverse = 1 / determinant;
        Vector3 fromA = origin - a;
        u = Vector3.Dot(fromA, p) * inverse;
        Vector3 q = Vector3.Cross(fromA, ab);
        v = Vector3.Dot(ray, q) * inverse;
        distance = Vector3.Dot(ac, q) * inverse;

        return distance >= 0 && u >= -edgeTolerance && v >= -edgeTolerance && u + v <= 1 + edgeTolerance;
    }
}
