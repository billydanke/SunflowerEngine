using System.Numerics;

namespace Sunflower.Sandbox.Planet;

internal sealed class PlanetDefinition(PlanetSettings terrain, AtmosphereSettings atmosphere)
{
    public PlanetSettings Terrain { get; set; } = terrain;
    public AtmosphereSettings Atmosphere { get; set; } = atmosphere;
    public Vector3? MarkerDirection { get; set; }
}
