namespace Sunflower.Engine.Graphics;

/// <summary>Fixed-function settings for a draw. The default is opaque, depth tested and single sided.</summary>
public readonly record struct RenderState
{
    /// <summary>Draws back faces too, for flat or mirrored geometry.</summary>
    public bool DoubleSided { get; init; }

    /// <summary>Blends by alpha and leaves the depth buffer unchanged. Draw these after opaque geometry.</summary>
    public bool Transparent { get; init; }

    /// <summary>Neither tests nor writes depth.</summary>
    public bool IgnoreDepth { get; init; }
}
