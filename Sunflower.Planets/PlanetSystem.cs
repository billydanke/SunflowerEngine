using System.Numerics;
using Sunflower.Simulation;

namespace Sunflower.Planets;

/// <summary>A circular orbit in the XZ plane. Positions depend only on the time, so they never drift.</summary>
/// <param name="Period">Seconds per revolution, or infinity to stay in place.</param>
/// <param name="StartingAngle">Position at time zero, in radians.</param>
public readonly record struct Orbit(float Radius, float Period, float StartingAngle)
{
    public Vector3 GetPosition(double seconds)
    {
        double turns = seconds / Period;
        var (sine, cosine) = MathF.SinCos(StartingAngle + (float)((turns - Math.Floor(turns)) * Math.Tau));
        return new Vector3(Radius * cosine, 0, Radius * sine);
    }
}

public sealed record PlanetBody(PlanetTerrain Terrain, Orbit Orbit);

/// <summary>The planets of a game. Add it to a world as a resource so that systems can use it.</summary>
public sealed class PlanetSystem(params PlanetBody[] planets) : IHashedState
{
    private readonly PlanetBody[] _planets = [.. planets];

    public ReadOnlySpan<PlanetBody> Planets => _planets;

    void IHashedState.AddTo(ref StateHash hash)
    {
        foreach (var planet in _planets)
        {
            hash.Add(planet.Terrain.Checksum);
            hash.Add<Orbit>([planet.Orbit]);
        }
    }
}
