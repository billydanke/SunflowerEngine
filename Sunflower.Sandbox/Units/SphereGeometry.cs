using System.Numerics;
using Sunflower.Engine.Graphics;

namespace Sunflower.Sandbox.Units;

internal static class SphereGeometry
{
    /// <summary>Creates a smooth sphere with a radius of one.</summary>
    public static Mesh Create(Renderer renderer)
    {
        const int rows = 128;
        const int columns = 256;
        const int stride = columns + 1;
        var vertices = new Vertex[(rows + 1) * stride];
        var indices = new List<uint>(rows * columns * 6);
        for (int row = 0; row <= rows; row++)
        {
            var (ring, y) = MathF.SinCos(row * MathF.PI / rows);
            for (int column = 0; column <= columns; column++)
            {
                var (x, z) = MathF.SinCos(column * MathF.Tau / columns);
                var direction = new Vector3(x * ring, y, z * ring);
                vertices[row * stride + column] = new Vertex(direction, direction);
                if (row == rows || column == columns) continue;

                uint upperLeft = (uint)(row * stride + column);
                uint lowerLeft = upperLeft + stride;
                indices.AddRange([upperLeft, lowerLeft, lowerLeft + 1, upperLeft, lowerLeft + 1, upperLeft + 1]);
            }
        }

        return renderer.CreateMesh(vertices, indices.ToArray());
    }
}
