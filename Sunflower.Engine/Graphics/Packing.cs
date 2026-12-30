using System.Numerics;

namespace Sunflower.Engine.Graphics;

/// <summary>Converts values to the normalized integer formats that shaders unpack.</summary>
internal static class Packing
{
    public static short ToSigned16(float value) => (short)MathF.Round(Math.Clamp(value, -1, 1) * short.MaxValue);

    /// <summary>Packs an opaque color with red in the lowest byte.</summary>
    public static uint ToColor(Vector3 color) =>
        ToUnsigned8(color.X) | ToUnsigned8(color.Y) << 8 | ToUnsigned8(color.Z) << 16 | 0xFF000000u;

    private static uint ToUnsigned8(float value) => (uint)MathF.Round(Math.Clamp(value, 0, 1) * byte.MaxValue);
}
