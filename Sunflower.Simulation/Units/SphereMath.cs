using System.Numerics;

namespace Sunflower.Simulation.Units;

internal static class SphereMath
{
    public static Vector3 AnyPerpendicular(Vector3 direction) =>
        Vector3.Normalize(Vector3.Cross(MathF.Abs(direction.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX, direction));

    /// <summary>Moves along the shortest arc between two normalized directions. Returns true on arrival.</summary>
    /// <param name="angle">Largest step in radians.</param>
    /// <param name="heading">Normalized direction of travel. Unchanged on arrival.</param>
    public static bool Step(ref Vector3 direction, Vector3 destination, float angle, ref Vector3 heading)
    {
        float cosine = Vector3.Dot(direction, destination);
        Vector3 across = destination - direction * cosine;
        float sine = across.Length();
        if (MathF.Atan2(sine, cosine) <= angle)
        {
            direction = destination;
            return true;
        }

        // Every direction is equally short from the opposite side of the planet.
        Vector3 tangent = sine > 1e-5f ? across / sine : AnyPerpendicular(direction);
        var (stepSine, stepCosine) = MathF.SinCos(angle);
        heading = tangent * stepCosine - direction * stepSine;
        direction = Vector3.Normalize(direction * stepCosine + tangent * stepSine);
        return false;
    }
}
