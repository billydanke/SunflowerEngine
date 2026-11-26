using System.Numerics;
using System.Runtime.InteropServices;

namespace Sunflower.Engine.Graphics;

[StructLayout(LayoutKind.Sequential)]
public readonly struct Vertex(Vector3 position, Vector3 normal)
{
    public readonly Vector3 Position = position;
    public readonly Vector3 Normal = normal;
}
