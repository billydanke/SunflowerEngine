using System.Numerics;
using Silk.NET.OpenGL;

namespace Sunflower.Engine.Graphics;

public sealed class InstanceBuffer : IDisposable
{
    private readonly GL _gl;
    private uint _handle;

    internal InstanceBuffer(GL gl)
    {
        _gl = gl;
        _handle = gl.GenBuffer();
    }

    public int Count { get; private set; }

    public void SetTransforms(ReadOnlySpan<Matrix4x4> transforms, bool streaming = false)
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);
        _gl.BindBuffer(BufferTargetARB.ShaderStorageBuffer, _handle);
        // Replacing the store lets the driver keep in-flight frames on their previous storage.
        _gl.BufferData(BufferTargetARB.ShaderStorageBuffer, transforms,
            streaming ? BufferUsageARB.StreamDraw : BufferUsageARB.StaticDraw);
        Count = transforms.Length;
    }

    internal void Bind() => _gl.BindBufferBase(BufferTargetARB.ShaderStorageBuffer, 0, _handle);

    public void Dispose()
    {
        if (_handle != 0)
        {
            _gl.DeleteBuffer(_handle);
            _handle = 0;
            Count = 0;
        }
    }
}
