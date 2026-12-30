using System.Numerics;
using System.Runtime.InteropServices;

namespace Sunflower.Engine.Graphics;

/// <summary>A mesh vertex packed into 32 bytes. Vertex size has a large effect on draw time.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct Vertex
{
    public readonly Vector3 Position;
    private readonly short _normalX;
    private readonly short _normalY;
    private readonly short _normalZ;
    private readonly short _padding;
    private readonly uint _color;
    public readonly Vector2 TextureCoordinate;

    /// <param name="normal">A normalized direction.</param>
    /// <param name="color">Components range from 0 to 1 and are stored with 8 bits each.</param>
    public Vertex(Vector3 position, Vector3 normal, Vector3 color, Vector2 textureCoordinate = default)
    {
        Position = position;
        _normalX = Packing.ToSigned16(normal.X);
        _normalY = Packing.ToSigned16(normal.Y);
        _normalZ = Packing.ToSigned16(normal.Z);
        _color = Packing.ToColor(color);
        TextureCoordinate = textureCoordinate;
    }

    public Vertex(Vector3 position, Vector3 normal) : this(position, normal, Vector3.One) { }

    public Vector3 Normal => new Vector3(_normalX, _normalY, _normalZ) / short.MaxValue;
    public Vector3 Color => new Vector3(_color & 0xFF, _color >> 8 & 0xFF, _color >> 16 & 0xFF) / byte.MaxValue;
}
