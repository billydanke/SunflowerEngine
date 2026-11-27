using System.Numerics;
using Sunflower.Engine.Graphics;

namespace Sunflower.Sandbox.Solar;

internal static class SystemGeometry
{
    public static Mesh CreateOrbitRing(Renderer renderer, float innerRadius = 0.988f)
    {
        const int segments = 192;
        var vertices = new Vertex[segments * 2];
        var indices = new uint[segments * 6];
        for (uint i = 0; i < segments; i++)
        {
            var (z, x) = MathF.SinCos(i * MathF.Tau / segments);
            var radial = new Vector3(x, 0, z);
            uint current = 2 * i;
            uint next = 2 * ((i + 1) % segments);
            vertices[current] = new Vertex(radial * innerRadius, Vector3.UnitY);
            vertices[current + 1] = new Vertex(radial, Vector3.UnitY);

            uint start = i * 6;
            indices[start] = current;
            indices[start + 1] = next;
            indices[start + 2] = next + 1;
            indices[start + 3] = current;
            indices[start + 4] = next + 1;
            indices[start + 5] = current + 1;
        }

        return renderer.CreateMesh(vertices, indices);
    }
}
