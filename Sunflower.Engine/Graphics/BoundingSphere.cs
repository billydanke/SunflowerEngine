using System.Numerics;

namespace Sunflower.Engine.Graphics;

public readonly record struct BoundingSphere(Vector3 Center, float Radius)
{
    public static BoundingSphere FromVertices(ReadOnlySpan<Vertex> vertices)
    {
        if (vertices.IsEmpty) throw new ArgumentException("Bounds need at least one vertex.", nameof(vertices));

        Vector3 minimum = vertices[0].Position;
        Vector3 maximum = minimum;
        foreach (ref readonly var vertex in vertices)
        {
            minimum = Vector3.Min(minimum, vertex.Position);
            maximum = Vector3.Max(maximum, vertex.Position);
        }

        Vector3 center = (minimum + maximum) * 0.5f;
        return new BoundingSphere(center, Vector3.Distance(center, maximum));
    }

    /// <summary>Returns a sphere that encloses this one after a transform, including non-uniform scale and shear.</summary>
    public BoundingSphere Transform(in Matrix4x4 matrix)
    {
        if (matrix.IsIdentity) return this;

        // The root of the summed squares is never less than the largest stretch in any direction.
        float x = new Vector3(matrix.M11, matrix.M12, matrix.M13).LengthSquared();
        float y = new Vector3(matrix.M21, matrix.M22, matrix.M23).LengthSquared();
        float z = new Vector3(matrix.M31, matrix.M32, matrix.M33).LengthSquared();
        return new BoundingSphere(Vector3.Transform(Center, matrix), Radius * MathF.Sqrt(x + y + z));
    }
}
