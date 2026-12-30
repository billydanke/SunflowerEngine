using System.Numerics;
using Sunflower.Planets.Rendering;

namespace Sunflower.Sandbox.Planet;

internal sealed class PlanetDefinition(PlanetSettings terrain, AtmosphereSettings atmosphere)
{
    public PlanetSettings Terrain { get; set; } = terrain;
    public AtmosphereSettings Atmosphere { get; set; } = atmosphere;
    public Vector3? MarkerDirection { get; set; }
}
