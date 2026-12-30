using System.Numerics;
using Sunflower.Planets;

namespace Sunflower.Tests;

internal static class TestPlanets
{
    private static readonly Orbit Still = new(0, float.PositiveInfinity, 0);

    public static PlanetBody Flat(float radius) => new(new PlanetTerrain(new Heights(_ => 0), radius), Still);

    public static PlanetBody Hilly(float radius) => new(CreateHills(radius), Still);

    public static PlanetTerrain CreateHills(float radius, int chunksPerEdge = 4, int cellsPerChunk = 16) =>
        new(new Heights(d => radius * 0.03f * (MathF.Sin(d.X * 9) + MathF.Sin(d.Y * 11 + 1) + MathF.Sin(d.Z * 7 + 2))), radius, chunksPerEdge, cellsPerChunk);

    public static Vector3 RandomDirection(Random random)
    {
        while (true)
        {
            var point = 2 * new Vector3(random.NextSingle(), random.NextSingle(), random.NextSingle()) - Vector3.One;
            if (point.LengthSquared() is > 0.01f and <= 1) return Vector3.Normalize(point);
        }
    }

    public sealed class Heights(Func<Vector3, float> height) : IHeightSource
    {
        public float GetHeight(Vector3 direction) => height(direction);
    }
}
