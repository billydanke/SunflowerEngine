using System.Numerics;
using Silk.NET.OpenGL;
using StbImageSharp;

namespace Sunflower.Engine.Graphics;

public readonly record struct TextureOptions
{
    /// <summary>Extends the edge pixels instead of repeating the image.</summary>
    public bool Clamp { get; init; }

    /// <summary>Keeps hard pixel edges when magnified.</summary>
    public bool Nearest { get; init; }
}

/// <summary>An RGBA texture with mipmaps. The first row of pixels is at V = 0.</summary>
public sealed class Texture : IDisposable
{
    private readonly GL _gl;
    private uint _handle;

    internal Texture(GL gl, int width, int height, ReadOnlySpan<byte> pixels, TextureOptions options)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (pixels.Length != (long)width * height * 4) throw new ArgumentException($"A {width}×{height} texture needs four bytes per pixel.", nameof(pixels));

        _gl = gl;
        Width = width;
        Height = height;
        uint levels = (uint)BitOperations.Log2((uint)Math.Max(width, height)) + 1;
        var wrap = options.Clamp ? GLEnum.ClampToEdge : GLEnum.Repeat;

        gl.CreateTextures(TextureTarget.Texture2D, 1, out _handle);
        gl.TextureStorage2D(_handle, levels, SizedInternalFormat.Rgba8, (uint)width, (uint)height);
        gl.TextureSubImage2D(_handle, 0, 0, 0, (uint)width, (uint)height, PixelFormat.Rgba, PixelType.UnsignedByte, pixels);
        gl.GenerateTextureMipmap(_handle);
        gl.TextureParameter(_handle, TextureParameterName.TextureMinFilter, (int)GLEnum.LinearMipmapLinear);
        gl.TextureParameter(_handle, TextureParameterName.TextureMagFilter, (int)(options.Nearest ? GLEnum.Nearest : GLEnum.Linear));
        gl.TextureParameter(_handle, TextureParameterName.TextureWrapS, (int)wrap);
        gl.TextureParameter(_handle, TextureParameterName.TextureWrapT, (int)wrap);
    }

    public int Width { get; }
    public int Height { get; }

    /// <summary>Decodes a PNG, JPEG, BMP or TGA image.</summary>
    internal static Texture Load(GL gl, Stream stream, TextureOptions options)
    {
        var image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        return new Texture(gl, image.Width, image.Height, image.Data, options);
    }

    internal void Bind(uint unit)
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);
        _gl.BindTextureUnit(unit, _handle);
    }

    public void Dispose()
    {
        if (_handle != 0)
        {
            _gl.DeleteTexture(_handle);
            _handle = 0;
        }
    }
}
