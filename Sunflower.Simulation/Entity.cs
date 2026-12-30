namespace Sunflower.Simulation;

/// <summary>
/// Identifies an entity for its whole life. An index is reused after its entity is destroyed, but with
/// a new generation, so an old handle never refers to the new entity. The default value is never alive.
/// </summary>
public readonly record struct Entity(int Index, int Generation);
