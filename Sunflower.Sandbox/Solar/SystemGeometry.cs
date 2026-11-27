using System.Numerics;
using Sunflower.Engine.Graphics;
using Sunflower.Sandbox.Planet;

namespace Sunflower.Sandbox.Solar;

internal static class SystemGeometry
{
    public static Mesh CreateSphere(Renderer renderer, PlanetSettings? settings = null)
    {
        const int sides = 32;
        const int bands = 16;
        const int stride = sides + 1;
        var surface = settings is PlanetSettings terrain ? new PlanetSurface(terrain) : null;
        var vertices = new Vertex[(bands + 1) * stride];
        for (int band = 0; band <= bands; band++)
        {
            var (y, horizontal) = MathF.SinCos(-MathF.PI / 2 + band * MathF.PI / bands);
            for (int side = 0; side <= sides; side++)
            {
                var (z, x) = MathF.SinCos(side % sides * MathF.Tau / sides);
                var radial = new Vector3(horizontal * x, y, horizontal * z);
                if (surface is null)
                {
                    vertices[band * stride + side] = new Vertex(radial, radial);
                }
                else
                {
                    Vertex vertex = surface.Sample(radial);
                    vertices[band * stride + side] = new Vertex(
                        vertex.Position / PlanetSurface.Radius, vertex.Normal, vertex.Color);
                }
            }
        }

        var indices = new uint[bands * sides * 6];
        int index = 0;
        for (uint band = 0; band < bands; band++)
        {
            for (uint side = 0; side < sides; side++)
            {
                uint lower = band * stride + side;
                indices[index++] = lower;
                indices[index++] = lower + stride;
                indices[index++] = lower + stride + 1;
                indices[index++] = lower;
                indices[index++] = lower + stride + 1;
                indices[index++] = lower + 1;
            }
        }

        return renderer.CreateMesh(vertices, indices);
    }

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
