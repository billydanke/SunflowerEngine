using Silk.NET.OpenGL;

namespace Sunflower.Engine.Graphics;

/// <summary>Triangle indices that several meshes can share. Dispose it after the meshes that use it.</summary>
public sealed class IndexBuffer : IDisposable
{
    private readonly GL _gl;
    private uint _handle;

    internal IndexBuffer(GL gl, ReadOnlySpan<uint> indices)
    {
        if (indices.IsEmpty || indices.Length % 3 != 0) throw new ArgumentException("An index buffer needs complete triangles.", nameof(indices));

        foreach (uint index in indices)
        {
            MaximumIndex = Math.Max(MaximumIndex, index);
        }

        _gl = gl;
        Count = indices.Length;
        gl.CreateBuffers(1, out _handle);
        gl.NamedBufferData(_handle, (nuint)(indices.Length * sizeof(uint)), indices, GLEnum.StaticDraw);
    }

    public int Count { get; }
    internal uint MaximumIndex { get; }

    internal void Bind()
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);
        _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, _handle);
    }

    public void Dispose()
    {
        if (_handle != 0)
        {
            _gl.DeleteBuffer(_handle);
            _handle = 0;
        }
    }
}
