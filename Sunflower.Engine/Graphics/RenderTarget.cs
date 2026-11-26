using Silk.NET.OpenGL;

namespace Sunflower.Engine.Graphics;

public sealed class RenderTarget : IDisposable
{
    private readonly GL _gl;
    private uint _framebuffer;
    private uint _color;
    private uint _depth;

    internal RenderTarget(GL gl, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        _gl = gl;
        Width = width;
        Height = height;

        try
        {
            _framebuffer = gl.GenFramebuffer();
            Bind();

            _color = gl.GenRenderbuffer();
            AttachRenderbuffer(_color, InternalFormat.Rgba8, FramebufferAttachment.ColorAttachment0);
            _depth = gl.GenRenderbuffer();
            AttachRenderbuffer(_depth, InternalFormat.DepthComponent24, FramebufferAttachment.DepthAttachment);

            var status = gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
            if (status != GLEnum.FramebufferComplete)
            {
                throw new InvalidOperationException($"Could not create a {width}×{height} render target ({status}).");
            }
        }
        catch
        {
            Dispose();
            throw;
        }
        finally
        {
            gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, 0);
            gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        }
    }

    public int Width { get; }
    public int Height { get; }

    internal void Bind()
    {
        ObjectDisposedException.ThrowIf(_framebuffer == 0, this);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _framebuffer);
    }

    internal void BlitToWindow(int width, int height)
    {
        _gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, 0);
        _gl.BlitFramebuffer(0, 0, Width, Height, 0, 0, width, height,
            ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Linear);
        _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, 0);
    }

    private void AttachRenderbuffer(uint buffer, InternalFormat format, FramebufferAttachment attachment)
    {
        _gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, buffer);
        _gl.RenderbufferStorage(RenderbufferTarget.Renderbuffer, format, (uint)Width, (uint)Height);
        _gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, attachment, RenderbufferTarget.Renderbuffer, buffer);
    }

    public void Dispose()
    {
        if (_framebuffer != 0)
        {
            _gl.DeleteFramebuffer(_framebuffer);
            _framebuffer = 0;
        }

        if (_color != 0)
        {
            _gl.DeleteRenderbuffer(_color);
            _color = 0;
        }

        if (_depth != 0)
        {
            _gl.DeleteRenderbuffer(_depth);
            _depth = 0;
        }
    }
}
