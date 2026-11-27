using System.Numerics;
using Sunflower.Engine.Graphics;

namespace Sunflower.Sandbox.Planet;

internal sealed class PlanetSurface(PlanetSettings settings)
{
    public const float Radius = 64f;
    public static readonly Vector3 Landmark = Vector3.Normalize(new Vector3(0.14f, 0.28f, 1));

    private static readonly Vector3 Lowlands = new Vector3(0.14f, 0.36f, 0.31f);
    private static readonly Vector3 Grass = new Vector3(0.34f, 0.52f, 0.26f);
    private static readonly Vector3 Rock = new Vector3(0.60f, 0.46f, 0.31f);
    private static readonly Vector3 Snow = new Vector3(0.91f, 0.93f, 0.88f);

    public float MaximumRadius => Radius + 1f + 7f * settings.MountainHeight + 0.65f * settings.Roughness;

    public Vertex Sample(Vector3 direction)
    {
        float height = Height(direction);

        Vector3 reference = MathF.Abs(direction.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
        Vector3 tangent = Vector3.Normalize(Vector3.Cross(reference, direction));
        Vector3 bitangent = Vector3.Cross(direction, tangent);

        const float step = 0.002f;
        
        Vector3 alongTangent = Position(direction + tangent * step) - Position(direction - tangent * step);
        Vector3 alongBitangent = Position(direction + bitangent * step) - Position(direction - bitangent * step);
        Vector3 normal = Vector3.Normalize(Vector3.Cross(alongTangent, alongBitangent));

        Vector3 color = Vector3.Lerp(Lowlands, Grass, SmoothStep(0.7f, 1.8f, height));
        color = Vector3.Lerp(color, Rock, SmoothStep(2f, 3.7f, height));
        color = Vector3.Lerp(color, Snow, SmoothStep(settings.SnowLine, settings.SnowLine + 1.5f, height));

        return new Vertex(direction * (Radius + height), normal, color);
    }

    private Vector3 Position(Vector3 direction)
    {
        direction = Vector3.Normalize(direction);
        return direction * (Radius + Height(direction));
    }

    private float Height(Vector3 direction)
    {
        float continent = Noise(direction * 2.7f);
        float hills = Noise(direction * 9f + new Vector3(7, 11, 19));
        float detail = Noise(direction * 24f);
        float highlands = SmoothStep(0.35f, 0.72f, continent);
        float summit = MathF.Exp(-32f * Vector3.DistanceSquared(direction, Landmark));

        float relief = highlands * (0.65f + 2.35f * hills) + 4f * summit;
        return 0.20f + relief * settings.MountainHeight + 0.65f * detail * settings.Roughness;
    }

    private float Noise(Vector3 point)
    {
        int x = (int)MathF.Floor(point.X);
        int y = (int)MathF.Floor(point.Y);
        int z = (int)MathF.Floor(point.Z);
        float tx = SmoothStep(0, 1, point.X - x);
        float ty = SmoothStep(0, 1, point.Y - y);
        float tz = SmoothStep(0, 1, point.Z - z);

        float lower = float.Lerp(float.Lerp(Hash(x, y, z), Hash(x + 1, y, z), tx), float.Lerp(Hash(x, y + 1, z), Hash(x + 1, y + 1, z), tx), ty);
        float upper = float.Lerp(float.Lerp(Hash(x, y, z + 1), Hash(x + 1, y, z + 1), tx), float.Lerp(Hash(x, y + 1, z + 1), Hash(x + 1, y + 1, z + 1), tx), ty);
        return float.Lerp(lower, upper, tz);
    }

    private float Hash(int x, int y, int z)
    {
        unchecked
        {
            uint bits = (uint)x * 0x8DA6B343u ^ (uint)y * 0xD8163841u ^ (uint)z * 0xCB1AB31Fu ^ (uint)settings.Seed * 0x9E3779B9u;
            bits ^= bits >> 16;
            bits *= 0x7FEB352Du;
            bits ^= bits >> 15;
            return (bits & 0x00FFFFFFu) / 16777215f;
        }
    }

    private static float SmoothStep(float start, float end, float value)
    {
        float t = Math.Clamp((value - start) / (end - start), 0, 1);
        return t * t * (3 - 2 * t);
    }
}
