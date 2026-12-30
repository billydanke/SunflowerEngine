using System.Numerics;

namespace Sunflower.Planets;

/// <summary>The shape of a planet, supplied by the game. May be called from several threads at once.</summary>
public interface IHeightSource
{
    /// <summary>Returns the height above the planet's base radius in a normalized direction from its center.</summary>
    float GetHeight(Vector3 direction);
}
