using System.Numerics;
using Sunflower.Engine.Graphics;

namespace Sunflower.Sandbox;

internal static class CubeGeometry
{
    public static Mesh Create(Renderer renderer)
    {
        var vertices = new Vertex[24];
        var indices = new uint[36];

        AddFace(0, Vector3.UnitX, -Vector3.UnitZ);
        AddFace(1, -Vector3.UnitX, Vector3.UnitZ);
        AddFace(2, Vector3.UnitY, Vector3.UnitX);
        AddFace(3, -Vector3.UnitY, Vector3.UnitX);
        AddFace(4, Vector3.UnitZ, Vector3.UnitX);
        AddFace(5, -Vector3.UnitZ, -Vector3.UnitX);

        return renderer.CreateMesh(vertices, indices);

        void AddFace(int face, Vector3 normal, Vector3 right)
        {
            // Separate vertices give each face a flat normal.
            Vector3 center = normal * 0.5f;
            Vector3 up = Vector3.Cross(normal, right) * 0.5f;
            right *= 0.5f;

            int firstVertex = face * 4;
            vertices[firstVertex] = new Vertex(center - right - up, normal);
            vertices[firstVertex + 1] = new Vertex(center + right - up, normal);
            vertices[firstVertex + 2] = new Vertex(center + right + up, normal);
            vertices[firstVertex + 3] = new Vertex(center - right + up, normal);

            uint start = (uint)firstVertex;
            int firstIndex = face * 6;
            indices[firstIndex] = start;
            indices[firstIndex + 1] = start + 1;
            indices[firstIndex + 2] = start + 2;
            indices[firstIndex + 3] = start;
            indices[firstIndex + 4] = start + 2;
            indices[firstIndex + 5] = start + 3;
        }
    }
}
