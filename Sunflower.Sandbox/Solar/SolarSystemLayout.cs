using System.Numerics;
using Sunflower.Sandbox.Planet;

namespace Sunflower.Sandbox.Solar;

internal sealed record OrbitingPlanet(int Number, float OrbitRadius, float StartingAngle, float PreviewRadius,
    PlanetDefinition Definition)
{
    public string Name => $"Planet {Number}";
    public Vector3 Position { get; } = new(
        OrbitRadius * MathF.Cos(StartingAngle), 0, OrbitRadius * MathF.Sin(StartingAngle));
}

internal sealed class SolarSystemLayout(int seed, IReadOnlyList<OrbitingPlanet> planets)
{
    public const float StarRadius = 8.5f;
    public const int MaximumPlanets = 8;

    public int Seed { get; } = seed;
    public IReadOnlyList<OrbitingPlanet> Planets { get; } = planets;
    public float Extent => Planets[^1].OrbitRadius + 9f;

    public static SolarSystemLayout Generate(int seed)
    {
        var random = new Random(seed);
        var bodies = new OrbitingPlanet[random.Next(3, MaximumPlanets + 1)];
        float orbit = 25f + 8f * random.NextSingle();
        for (int i = 0; i < bodies.Length; i++)
        {
            // Each subsequent orbit has room for both neighboring preview spheres.
            if (i > 0)
            {
                orbit += 15f + 9f * random.NextSingle();
            }

            int terrainSeed = unchecked((int)((uint)seed * 16777619u + (uint)i * 0x9E3779B9u));
            var terrain = new PlanetSettings(terrainSeed,
                0.55f + 0.95f * random.NextSingle(),
                0.55f + 0.95f * random.NextSingle(),
                2.3f + 4.5f * random.NextSingle());
            // Reserve the former atmosphere toggle draw to keep existing seeded orbits.
            _ = random.Next(5);
            var atmosphere = new AtmosphereSettings(true,
                7f + 5.5f * random.NextSingle(),
                0.85f + 0.55f * random.NextSingle());
            bodies[i] = new OrbitingPlanet(i + 1, orbit, MathF.Tau * random.NextSingle(),
                2.2f + 2.4f * random.NextSingle(), new PlanetDefinition(terrain, atmosphere));
        }

        return new SolarSystemLayout(seed, bodies);
    }
}
