using System.Numerics;
using Sunflower.Planets;
using Sunflower.Simulation;

namespace Sunflower.Sandbox.Units;

internal static class UnitWorld
{
    public const float SightRange = 2.5f;

    /// <summary>The systems that run units, in order.</summary>
    public static ISystem[] CreateSystems() => [new MovementSystem(), new DeathSystem(), new AwarenessSystem()];

    public static World Create(params PlanetBody[] planets)
    {
        var world = new World();
        world.AddResource(new PlanetSystem(planets));
        world.AddResource(new SpatialGrid(SightRange));
        world.Register<Location>();
        world.Register<Movement>();
        world.Register<Health>();
        world.Register<Owner>();
        world.Register<Awareness>();
        return world;
    }

    /// <param name="direction">Direction from the planet's center to the unit.</param>
    public static Entity Spawn(World world, int player, int planet, Vector3 direction, float speed, float health = 100)
    {
        SurfacePoint ground = world.Resource<PlanetSystem>().Planets[planet].Terrain.GetSurface(direction);
        Entity unit = world.Create();
        world.Components<Location>().Set(unit, new Location(planet, ground.Position, ground.Normal));
        world.Components<Movement>().Set(unit, new Movement(Vector3.Zero, speed, SphereMath.AnyPerpendicular(Vector3.Normalize(direction))));
        world.Components<Health>().Set(unit, new Health(health, health));
        world.Components<Owner>().Set(unit, new Owner(player));
        world.Components<Awareness>().Set(unit, default);
        return unit;
    }
}
