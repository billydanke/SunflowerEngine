using System.Numerics;

namespace Sunflower.Sandbox.Units;

/// <param name="Position">Relative to the planet's center.</param>
/// <param name="Up">Normal of the ground under the unit.</param>
internal record struct Location(int Planet, Vector3 Position, Vector3 Up);

/// <param name="Destination">Direction from the planet's center to the target, or zero when standing still.</param>
/// <param name="Speed">Distance along the surface per second.</param>
/// <param name="Heading">Direction of travel along the surface.</param>
internal record struct Movement(Vector3 Destination, float Speed, Vector3 Heading);

internal record struct Health(float Current, float Maximum);

internal record struct Owner(int Player);

/// <param name="Enemies">Other players' units within range, up to a limit.</param>
internal record struct Awareness(int Enemies);
