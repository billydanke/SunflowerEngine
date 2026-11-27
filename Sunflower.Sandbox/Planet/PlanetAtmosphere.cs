using System.Numerics;
using Silk.NET.OpenGL;
using Sunflower.Engine.Graphics;

namespace Sunflower.Sandbox.Planet;

internal readonly record struct AtmosphereSettings(bool Enabled, float Height, float Density)
{
    public static AtmosphereSettings Default { get; } = new AtmosphereSettings(true, 9f, 1f);

    public bool IsVisible => Enabled && Density > 0;
}

internal sealed class PlanetAtmosphere : IDisposable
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

    private readonly GL _gl;
    private readonly ShaderProgram _shader;
    private uint _vertexArray;
    private readonly int _inverseViewProjection;
    private readonly int _camera;
    private readonly int _sun;
    private readonly int _radius;
    private readonly int _height;
    private readonly int _density;
    private RenderTarget? _scene;

    public PlanetAtmosphere(Renderer renderer)
    {
        _gl = renderer.OpenGL;
        using var stream = typeof(PlanetAtmosphere).Assembly.GetManifestResourceStream("Sunflower.Sandbox.Planet.Atmosphere.frag") ?? throw new InvalidOperationException("The atmosphere fragment shader is missing.");
        using var reader = new StreamReader(stream);
        _shader = renderer.CreateShaderProgram(VertexSource, reader.ReadToEnd());
        try
        {
            _inverseViewProjection = _shader.GetUniformLocation("uInverseViewProjection");
            _camera = _shader.GetUniformLocation("uCamera");
            _sun = _shader.GetUniformLocation("uSun");
            _radius = _shader.GetUniformLocation("uRadius");
            _height = _shader.GetUniformLocation("uHeight");
            _density = _shader.GetUniformLocation("uDensity");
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
        if (_scene is null || _scene.Width != width || _scene.Height != height)
        {
            var replacement = renderer.CreateSampleableRenderTarget(width, height);
            _scene?.Dispose();
            _scene = replacement;
        }

        renderer.SetRenderTarget(_scene);
    }

    public void Composite(Renderer renderer, PlanetView view, float radius, Vector3 sun, AtmosphereSettings settings)
    {
        if (!Matrix4x4.Invert(view.ViewProjection, out var inverse))
        {
            throw new InvalidOperationException("The atmosphere requires an invertible view projection.");
        }

        renderer.UseWindowFramebuffer();
        _shader.Use();
        _shader.SetMatrix(_inverseViewProjection, inverse);
        _shader.SetVector(_camera, view.Position);
        _shader.SetVector(_sun, sun);
        _shader.SetFloat(_radius, radius);
        _shader.SetFloat(_height, settings.Height);
        _shader.SetFloat(_density, settings.Density);

        _scene!.BindTextures(0, 1);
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
        _scene?.Dispose();
        if (_vertexArray != 0)
        {
            _gl.DeleteVertexArray(_vertexArray);
            _vertexArray = 0;
        }

        _shader.Dispose();
    }
}
