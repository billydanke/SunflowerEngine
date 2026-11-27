namespace Sunflower.Sandbox.Planet;

internal readonly record struct PlanetSettings(int Seed, float MountainHeight, float Roughness, float SnowLine)
{
    public static PlanetSettings Default { get; } = new PlanetSettings(0, 1f, 1f, 3.8f);
}
