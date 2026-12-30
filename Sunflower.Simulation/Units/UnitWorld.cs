using System.Numerics;

namespace Sunflower.Simulation.Units;

public static class UnitWorld
{
    /// <summary>The systems that run units, in order.</summary>
    public static ISystem[] CreateSystems() => [new MovementSystem(), new DeathSystem()];

    public static World Create(params ReadOnlySpan<PlanetBody> planets)
    {
        var world = new World(planets);
        world.Register<Location>();
        world.Register<Movement>();
        world.Register<Health>();
        world.Register<Owner>();
        return world;
    }

    /// <param name="direction">Direction from the planet's center to the unit.</param>
    public static Entity Spawn(World world, int player, int planet, Vector3 direction, float speed, float health = 100)
    {
        direction = Vector3.Normalize(direction);
        Entity unit = world.Create();
        world.Components<Location>().Set(unit, new Location(planet, direction * world.Planets[planet].Radius));
        world.Components<Movement>().Set(unit, new Movement(Vector3.Zero, speed, SphereMath.AnyPerpendicular(direction)));
        world.Components<Health>().Set(unit, new Health(health, health));
        world.Components<Owner>().Set(unit, new Owner(player));
        return unit;
    }
}
