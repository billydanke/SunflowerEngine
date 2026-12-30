using System.Numerics;
using System.Runtime.InteropServices;

namespace Sunflower.Engine.Graphics;

/// <summary>Position, uniform scale, rotation and color for one instance, packed into 32 bytes to match the mesh shader.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct MeshInstance
{
    public Vector3 Position;
    public float Scale;
    private uint _rotationXY;
    private uint _rotationZW;
    private uint _color;
    private readonly uint _padding;

    public MeshInstance(Vector3 position, Quaternion rotation, float scale, Vector3 color)
    {
        Position = position;
        Scale = scale;
        SetRotation(rotation);
        SetColor(color);
    }

    public MeshInstance(Vector3 position) : this(position, Quaternion.Identity, 1, Vector3.One) { }

    /// <param name="rotation">A normalized rotation.</param>
    public void SetRotation(Quaternion rotation)
    {
        _rotationXY = PackSigned(rotation.X) | PackSigned(rotation.Y) << 16;
        _rotationZW = PackSigned(rotation.Z) | PackSigned(rotation.W) << 16;
    }

    /// <summary>Sets a color that multiplies the draw color. Components range from 0 to 1.</summary>
    public void SetColor(Vector3 color) => _color = Packing.ToColor(color);

    private static uint PackSigned(float value) => (ushort)Packing.ToSigned16(value);
}
