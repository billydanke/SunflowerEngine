using System.Collections.Immutable;
using System.Numerics;

namespace Sunflower.Simulation.Units;

/// <summary>Sends a player's units to an area, spread out so that they don't share one point.</summary>
/// <param name="Direction">Normalized direction from the planet's center to the middle of the area.</param>
public sealed record MoveUnits(ImmutableArray<Entity> Units, int Planet, Vector3 Direction, float Spacing) : ICommand
{
    private const float GoldenAngle = 2.39996323f;

    public void Execute(World world, int player)
    {
        if ((uint)Planet >= (uint)world.Planets.Length || !float.IsFinite(Spacing) || !(MathF.Abs(Direction.LengthSquared() - 1) < 0.01f)) return;

        var owners = world.Components<Owner>();
        var locations = world.Components<Location>();
        var movements = world.Components<Movement>();
        Vector3 east = SphereMath.AnyPerpendicular(Direction);
        Vector3 north = Vector3.Cross(Direction, east);
        float spacing = Spacing / world.Planets[Planet].Radius;
        for (int i = 0; i < Units.Length; i++)
        {
            Entity unit = Units[i];
            if (!owners.TryGet(unit, out var owner) || owner.Player != player) continue;
            if (!locations.TryGet(unit, out var location) || location.Planet != Planet || !movements.Has(unit)) continue;

            // Steps of the golden angle fill a disc evenly.
            var (sine, cosine) = MathF.SinCos(i * GoldenAngle);
            Vector3 offset = (east * cosine + north * sine) * (spacing * MathF.Sqrt(i));
            movements.Get(unit).Destination = Vector3.Normalize(Direction + offset);
        }
    }
}

public sealed record SelfDestruct(ImmutableArray<Entity> Units) : ICommand
{
    public void Execute(World world, int player)
    {
        var owners = world.Components<Owner>();
        var health = world.Components<Health>();
        foreach (var unit in Units)
        {
            if (owners.TryGet(unit, out var owner) && owner.Player == player && health.Has(unit)) health.Get(unit).Current = 0;
        }
    }
}
