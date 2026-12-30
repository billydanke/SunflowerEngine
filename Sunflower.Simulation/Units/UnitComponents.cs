using System.Numerics;

namespace Sunflower.Simulation.Units;

/// <param name="Position">Relative to the planet's center.</param>
public record struct Location(int Planet, Vector3 Position);

/// <param name="Destination">Direction from the planet's center to the target, or zero when standing still.</param>
/// <param name="Speed">Distance along the surface per second.</param>
/// <param name="Heading">Direction of travel along the surface.</param>
public record struct Movement(Vector3 Destination, float Speed, Vector3 Heading);

public record struct Health(float Current, float Maximum);

public record struct Owner(int Player);
