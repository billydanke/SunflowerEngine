using System.Numerics;
using Silk.NET.OpenGL;

namespace Sunflower.Engine.Graphics;

public sealed class Mesh : IDisposable
{
    private readonly GL _gl;
    private readonly uint _indexCount;
    private uint _vertexArray;
    private uint _vertexBuffer;
    private uint _indexBuffer;

    internal unsafe Mesh(GL gl, ReadOnlySpan<Vertex> vertices, ReadOnlySpan<uint> indices)
    {
        if (vertices.IsEmpty || indices.IsEmpty || indices.Length % 3 != 0)
        {
            throw new ArgumentException("A mesh needs vertices and complete indexed triangles.");
        }

        foreach (uint index in indices)
        {
            if (index >= (uint)vertices.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(indices), "An index references a missing vertex.");
            }
        }

        _gl = gl;
        _indexCount = (uint)indices.Length;

        try
        {
            _vertexArray = gl.GenVertexArray();
            _vertexBuffer = gl.GenBuffer();
            _indexBuffer = gl.GenBuffer();

            gl.BindVertexArray(_vertexArray);
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vertexBuffer);
            gl.BufferData<Vertex>(BufferTargetARB.ArrayBuffer, vertices, BufferUsageARB.StaticDraw);
            gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, _indexBuffer);
            gl.BufferData<uint>(BufferTargetARB.ElementArrayBuffer, indices, BufferUsageARB.StaticDraw);

            gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, (uint)sizeof(Vertex), null);
            gl.EnableVertexAttribArray(0);
            gl.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, (uint)sizeof(Vertex), (void*)sizeof(Vector3));
            gl.EnableVertexAttribArray(1);
            gl.VertexAttribPointer(2, 3, VertexAttribPointerType.Float, false, (uint)sizeof(Vertex), (void*)(2 * sizeof(Vector3)));
            gl.EnableVertexAttribArray(2);
            gl.BindVertexArray(0);
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, 0);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal unsafe void Draw()
    {
        ObjectDisposedException.ThrowIf(_vertexArray == 0, this);
        _gl.BindVertexArray(_vertexArray);
        _gl.DrawElements(PrimitiveType.Triangles, _indexCount, DrawElementsType.UnsignedInt, null);
    }

    internal unsafe void DrawInstanced(uint count)
    {
        ObjectDisposedException.ThrowIf(_vertexArray == 0, this);
        _gl.BindVertexArray(_vertexArray);
        _gl.DrawElementsInstanced(PrimitiveType.Triangles, _indexCount, DrawElementsType.UnsignedInt, null, count);
    }

    public void Dispose()
    {
        if (_vertexArray != 0)
        {
            _gl.DeleteVertexArray(_vertexArray);
            _vertexArray = 0;
        }

        if (_vertexBuffer != 0)
        {
            _gl.DeleteBuffer(_vertexBuffer);
            _vertexBuffer = 0;
        }

        if (_indexBuffer != 0)
        {
            _gl.DeleteBuffer(_indexBuffer);
            _indexBuffer = 0;
        }
    }
}
