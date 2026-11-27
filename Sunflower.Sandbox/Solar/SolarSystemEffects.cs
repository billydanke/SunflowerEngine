using System.Numerics;
using Silk.NET.OpenGL;
using Sunflower.Engine.Graphics;
using Sunflower.Sandbox.Planet;

namespace Sunflower.Sandbox.Solar;

internal sealed class SolarSystemEffects : IDisposable
{
    private const string VertexSource = """
        #version 460 core
        out vec2 vUv;

        void main()
        {
            vUv = vec2(gl_VertexID == 1 ? 2.0 : 0.0, gl_VertexID == 2 ? 2.0 : 0.0);
            gl_Position = vec4(vUv * 2.0 - 1.0, 0.0, 1.0);
        }
        """;

    private readonly record struct AtmosphereBody(Vector3 Position, Vector3 Layer, float Depth);

    private readonly GL _gl;
    private readonly ShaderProgram _shader;
    private readonly int _inverseProjection;
    private readonly int _ray;
    private readonly int _depthSpan;
    private readonly int _starRadius;
    private readonly int _count;
    private readonly int[] _centers = new int[SolarSystemLayout.MaximumPlanets];
    private readonly int[] _layers = new int[SolarSystemLayout.MaximumPlanets];
    private uint _vertexArray;
    private RenderTarget? _target;

    public SolarSystemEffects(Renderer renderer)
    {
        _gl = renderer.OpenGL;
        using var stream = typeof(SolarSystemEffects).Assembly.GetManifestResourceStream(
            "Sunflower.Sandbox.Solar.SolarSystemEffects.frag") ??
            throw new InvalidOperationException("The solar system effects shader is missing.");
        using var reader = new StreamReader(stream);
        _shader = renderer.CreateShaderProgram(VertexSource, reader.ReadToEnd());

        try
        {
            _inverseProjection = _shader.GetUniformLocation("uInverseViewProjection");
            _ray = _shader.GetUniformLocation("uRay");
            _depthSpan = _shader.GetUniformLocation("uDepthSpan");
            _starRadius = _shader.GetUniformLocation("uStarRadius");
            _count = _shader.GetUniformLocation("uBodyCount");
            for (int i = 0; i < _centers.Length; i++)
            {
                _centers[i] = _shader.GetUniformLocation($"uCenters[{i}]");
                _layers[i] = _shader.GetUniformLocation($"uLayers[{i}]");
            }

            _vertexArray = _gl.GenVertexArray();
        }
        catch
        {
            _shader.Dispose();
            throw;
        }
    }

    public void BeginScene(Renderer renderer, int width, int height)
    {
        if (_target is null || _target.Width != width || _target.Height != height)
        {
            var replacement = renderer.CreateSampleableRenderTarget(width, height);
            _target?.Dispose();
            _target = replacement;
        }

        renderer.SetRenderTarget(_target);
    }

    public void Composite(Renderer renderer, SolarView view, IReadOnlyList<OrbitingPlanet> planets)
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
            bodies[count++] = new AtmosphereBody(planet.Position, layer, Vector3.Dot(planet.Position, view.Outward));
        }

        // Composite overlapping halos in back-to-front order.
        bodies[..count].Sort(static (a, b) => a.Depth.CompareTo(b.Depth));
        renderer.UseWindowFramebuffer();
        _shader.Use();
        _shader.SetMatrix(_inverseProjection, view.InverseViewProjection);
        _shader.SetVector(_ray, -view.Outward);
        _shader.SetFloat(_depthSpan, view.DepthSpan);
        _shader.SetFloat(_starRadius, SolarSystemLayout.StarRadius);
        _shader.SetFloat(_count, count);
        for (int i = 0; i < count; i++)
        {
            _shader.SetVector(_centers[i], bodies[i].Position);
            _shader.SetVector(_layers[i], bodies[i].Layer);
        }

        _target!.BindTextures(0, 1);
        _gl.Disable(EnableCap.DepthTest);
        try
        {
            _gl.BindVertexArray(_vertexArray);
            _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
        }
        finally
        {
            _gl.BindVertexArray(0);
            _gl.BindTextureUnit(0, 0);
            _gl.BindTextureUnit(1, 0);
            _gl.Enable(EnableCap.DepthTest);
        }
    }

    public void Dispose()
    {
        _target?.Dispose();
        if (_vertexArray != 0)
        {
            _gl.DeleteVertexArray(_vertexArray);
            _vertexArray = 0;
        }

        _shader.Dispose();
    }
}
