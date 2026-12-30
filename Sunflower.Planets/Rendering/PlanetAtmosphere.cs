using System.Numerics;
using Sunflower.Engine.Graphics;

namespace Sunflower.Planets.Rendering;

/// <param name="Height">Thickness above the planet's base radius.</param>
public readonly record struct AtmosphereSettings(bool Enabled, float Height, float Density)
{
    public static AtmosphereSettings Default { get; } = new AtmosphereSettings(true, 9f, 1f);

    public bool IsVisible => Enabled && Density > 0;
}

/// <summary>Adds air to a planet at the origin, seen from anywhere around or inside it.</summary>
public sealed class PlanetAtmosphere : IDisposable
{
    private readonly FullscreenPass _pass;
    private readonly int _inverseViewProjection;
    private readonly int _camera;
    private readonly int _sun;
    private readonly int _radius;
    private readonly int _height;
    private readonly int _density;

    public PlanetAtmosphere(Renderer renderer)
    {
        _pass = renderer.CreateFullscreenPass(EmbeddedShader.Load(typeof(PlanetAtmosphere).Assembly, "Sunflower.Planets.Rendering.Atmosphere.frag"));
        _inverseViewProjection = _pass.Shader.GetUniformLocation("uInverseViewProjection");
        _camera = _pass.Shader.GetUniformLocation("uCamera");
        _sun = _pass.Shader.GetUniformLocation("uSun");
        _radius = _pass.Shader.GetUniformLocation("uRadius");
        _height = _pass.Shader.GetUniformLocation("uHeight");
        _density = _pass.Shader.GetUniformLocation("uDensity");
    }

    public void BeginScene(int width, int height) => _pass.BeginScene(width, height);

    public void Composite(Camera view, float radius, Vector3 sun, AtmosphereSettings settings)
    {
        ShaderProgram shader = _pass.Shader;
        shader.SetMatrix(_inverseViewProjection, view.InverseViewProjection);
        shader.SetVector(_camera, view.Position);
        shader.SetVector(_sun, sun);
        shader.SetFloat(_radius, radius);
        shader.SetFloat(_height, settings.Height);
        shader.SetFloat(_density, settings.Density);
        _pass.DrawToWindow();
    }

    public void Dispose() => _pass.Dispose();
}
