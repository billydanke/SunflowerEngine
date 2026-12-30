namespace Sunflower.Engine.Graphics;

/// <summary>A shader with its textures and render state. The shader and textures stay owned by whoever created them.</summary>
public sealed class Material
{
    private readonly Dictionary<uint, Texture> _textures = [];

    internal Material(ShaderProgram shader, RenderState state)
    {
        Shader = shader;
        State = state;
        World = shader.GetUniformLocation("uWorld");
        NormalMatrix = shader.GetUniformLocation("uNormalMatrix");
        ViewProjection = shader.GetUniformLocation("uViewProjection");
        Instanced = shader.GetUniformLocation("uInstanced");
        Color = shader.GetUniformLocation("uColor");
        DirectionToLight = shader.GetUniformLocation("uDirectionToLight");
    }

    public ShaderProgram Shader { get; }
    public RenderState State { get; }

    internal int World { get; }
    internal int NormalMatrix { get; }
    internal int ViewProjection { get; }
    internal int Instanced { get; }
    internal int Color { get; }
    internal int DirectionToLight { get; }

    /// <summary>Assigns a texture to a sampler in the shader.</summary>
    public void SetTexture(string sampler, Texture texture) => _textures[Shader.GetTextureUnit(sampler)] = texture;

    internal void Bind()
    {
        Shader.Use();
        foreach (var (unit, texture) in _textures)
        {
            texture.Bind(unit);
        }
    }
}
