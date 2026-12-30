using Silk.NET.OpenGL;

namespace Sunflower.Engine.Graphics;

public sealed class Mesh : IDisposable
{
    private readonly GL _gl;
    private readonly IndexBuffer _indices;
    private readonly bool _ownsIndices;
    private uint _vertexArray;
    private uint _vertexBuffer;

    internal unsafe Mesh(GL gl, ReadOnlySpan<Vertex> vertices, IndexBuffer indices, bool ownsIndices = false)
    {
        _gl = gl;
        _indices = indices;
        _ownsIndices = ownsIndices;

        try
        {
            if (indices.MaximumIndex >= (uint)vertices.Length) throw new ArgumentOutOfRangeException(nameof(indices), "An index references a missing vertex.");

            Bounds = BoundingSphere.FromVertices(vertices);
            VertexBytes = (long)vertices.Length * sizeof(Vertex);
            _vertexArray = gl.GenVertexArray();
            _vertexBuffer = gl.GenBuffer();

            gl.BindVertexArray(_vertexArray);
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vertexBuffer);
            gl.BufferData(BufferTargetARB.ArrayBuffer, vertices, BufferUsageARB.StaticDraw);
            indices.Bind();

            // The byte offsets match the packed fields in Vertex.
            gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, (uint)sizeof(Vertex), null);
            gl.EnableVertexAttribArray(0);
            gl.VertexAttribPointer(1, 3, VertexAttribPointerType.Short, true, (uint)sizeof(Vertex), (void*)12);
            gl.EnableVertexAttribArray(1);
            gl.VertexAttribPointer(2, 3, VertexAttribPointerType.UnsignedByte, true, (uint)sizeof(Vertex), (void*)20);
            gl.EnableVertexAttribArray(2);
            gl.VertexAttribPointer(3, 2, VertexAttribPointerType.Float, false, (uint)sizeof(Vertex), (void*)24);
            gl.EnableVertexAttribArray(3);
            gl.BindVertexArray(0);
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, 0);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Encloses the mesh in its own coordinates.</summary>
    public BoundingSphere Bounds { get; }

    internal long VertexBytes { get; }

    internal unsafe void Draw()
    {
        ObjectDisposedException.ThrowIf(_vertexArray == 0, this);
        _gl.BindVertexArray(_vertexArray);
        _gl.DrawElements(PrimitiveType.Triangles, (uint)_indices.Count, DrawElementsType.UnsignedInt, null);
    }

    internal unsafe void DrawInstanced(uint count)
    {
        ObjectDisposedException.ThrowIf(_vertexArray == 0, this);
        _gl.BindVertexArray(_vertexArray);
        _gl.DrawElementsInstanced(PrimitiveType.Triangles, (uint)_indices.Count, DrawElementsType.UnsignedInt, null, count);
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

        if (_ownsIndices) _indices.Dispose();
    }
}
