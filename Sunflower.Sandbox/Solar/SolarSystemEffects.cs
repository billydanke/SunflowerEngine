using System.Numerics;
using Sunflower.Engine.Graphics;
using Sunflower.Planets.Rendering;
using Sunflower.Sandbox.Planet;

namespace Sunflower.Sandbox.Solar;

internal sealed class SolarSystemEffects : IDisposable
{
    private readonly record struct AtmosphereBody(Vector3 Position, Vector3 Layer, float Depth);

    private readonly FullscreenPass _pass;
    private readonly int _inverseProjection;
    private readonly int _ray;
    private readonly int _depthSpan;
    private readonly int _starRadius;
    private readonly int _count;
    private readonly int[] _centers = new int[SolarSystemLayout.MaximumPlanets];
    private readonly int[] _layers = new int[SolarSystemLayout.MaximumPlanets];

    public SolarSystemEffects(Renderer renderer)
    {
        _pass = renderer.CreateFullscreenPass(EmbeddedShader.Load(typeof(SolarSystemEffects).Assembly, "Sunflower.Sandbox.Solar.SolarSystemEffects.frag"));
        _inverseProjection = _pass.Shader.GetUniformLocation("uInverseViewProjection");
        _ray = _pass.Shader.GetUniformLocation("uRay");
        _depthSpan = _pass.Shader.GetUniformLocation("uDepthSpan");
        _starRadius = _pass.Shader.GetUniformLocation("uStarRadius");
        _count = _pass.Shader.GetUniformLocation("uBodyCount");
        for (int i = 0; i < _centers.Length; i++)
        {
            _centers[i] = _pass.Shader.GetUniformLocation($"uCenters[{i}]");
            _layers[i] = _pass.Shader.GetUniformLocation($"uLayers[{i}]");
        }
    }

    public void BeginScene(int width, int height) => _pass.BeginScene(width, height);

    public void Composite(SolarView view, IReadOnlyList<OrbitingPlanet> planets, double time)
    {
        Span<AtmosphereBody> bodies = stackalloc AtmosphereBody[SolarSystemLayout.MaximumPlanets];
        int count = 0;
        foreach (var planet in planets)
        {
            AtmosphereSettings settings = planet.Definition.Atmosphere;
            if (!settings.IsVisible)
            {
                continue;
            }

            float radius = view.DisplayRadius(planet.PreviewRadius);
            float height = Math.Max(settings.Height * radius / PlanetSurface.Radius, view.UnitsPerPixel);
            var layer = new Vector3(radius, height, settings.Density);
            Vector3 position = planet.Orbit.GetPosition(time);
            bodies[count++] = new AtmosphereBody(position, layer, Vector3.Dot(position, view.Outward));
        }

        // Composite overlapping halos in back-to-front order.
        bodies[..count].Sort(static (a, b) => a.Depth.CompareTo(b.Depth));
        ShaderProgram shader = _pass.Shader;
        shader.SetMatrix(_inverseProjection, view.Camera.InverseViewProjection);
        shader.SetVector(_ray, -view.Outward);
        shader.SetFloat(_depthSpan, view.DepthSpan);
        shader.SetFloat(_starRadius, SolarSystemLayout.StarRadius);
        shader.SetFloat(_count, count);
        for (int i = 0; i < count; i++)
        {
            shader.SetVector(_centers[i], bodies[i].Position);
            shader.SetVector(_layers[i], bodies[i].Layer);
        }

        _pass.DrawToWindow();
    }

    public void Dispose() => _pass.Dispose();
}
