using System.Numerics;
using Silk.NET.OpenGL;

namespace Sunflower.Engine.Graphics;

public sealed class Renderer : IDisposable
{
    private const string VertexSource = """
        #version 460 core

        layout(location = 0) in vec3 aPosition;
        layout(location = 1) in vec3 aNormal;
        layout(location = 2) in vec3 aColor;

        uniform mat4 uWorld;
        uniform mat4 uViewProjection;
        uniform bool uInstanced;
        layout(std430, binding = 0) readonly buffer InstanceTransforms
        {
            mat4 transforms[];
        };

        out vec3 vNormal;
        out vec3 vColor;

        void main()
        {
            mat4 world = uInstanced ? transforms[gl_InstanceID] : uWorld;
            vNormal = transpose(inverse(mat3(world))) * aNormal;
            vColor = aColor;
            gl_Position = uViewProjection * world * vec4(aPosition, 1.0);
        }
        """;

    private const string FragmentSource = """
        #version 460 core

        in vec3 vNormal;
        in vec3 vColor;
        uniform vec3 uColor;
        uniform vec3 uDirectionToLight;
        out vec4 fragColor;

        void main()
        {
            float diffuse = max(dot(normalize(vNormal), normalize(uDirectionToLight)), 0.0);
            fragColor = vec4(uColor * vColor * (0.25 + 0.75 * diffuse), 1.0);
        }
        """;

    private readonly GL _gl;
    private readonly ShaderProgram _shader;
    private readonly int _world;
    private readonly int _viewProjection;
    private readonly int _color;
    private readonly int _directionToLight;
    private readonly int _instanced;
    private int _width;
    private int _height;

    internal Renderer(GL gl)
    {
        _gl = gl;
        _gl.Enable(EnableCap.DepthTest);
        // System.Numerics perspective matrices use a zero-to-one depth range.
        _gl.ClipControl(ClipControlOrigin.LowerLeft, ClipControlDepth.ZeroToOne);

        _shader = new ShaderProgram(gl, VertexSource, FragmentSource);
        _world = _shader.GetUniformLocation("uWorld");
        _viewProjection = _shader.GetUniformLocation("uViewProjection");
        _color = _shader.GetUniformLocation("uColor");
        _directionToLight = _shader.GetUniformLocation("uDirectionToLight");
        _instanced = _shader.GetUniformLocation("uInstanced");
    }

    public float AspectRatio => _height > 0 ? (float)_width / _height : 1f;

    /// <summary>The renderer-owned API for integrations that render on the application thread.</summary>
    public GL OpenGL => _gl;

    public int DrawCalls { get; private set; }

    public Mesh CreateMesh(ReadOnlySpan<Vertex> vertices, ReadOnlySpan<uint> indices) =>
        new(_gl, vertices, indices);

    public InstanceBuffer CreateInstanceBuffer() => new(_gl);

    public GpuTimer CreateGpuTimer() => new(_gl);

    public RenderTarget CreateRenderTarget(int width, int height) => new(_gl, width, height);

    public RenderTarget CreateSampleableRenderTarget(int width, int height) => new(_gl, width, height, sampleable: true);

    public ShaderProgram CreateShaderProgram(string vertexSource, string fragmentSource) => new ShaderProgram(_gl, vertexSource, fragmentSource);

    public void SetRenderTarget(RenderTarget target)
    {
        target.Bind();
        _gl.Viewport(0, 0, (uint)target.Width, (uint)target.Height);
    }

    public void Present(RenderTarget target)
    {
        target.BlitToWindow(_width, _height);
        _gl.Viewport(0, 0, (uint)_width, (uint)_height);
    }

    public void UseWindowFramebuffer()
    {
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        _gl.Viewport(0, 0, (uint)_width, (uint)_height);
    }

    public void CheckGraphicsErrors()
    {
        var error = _gl.GetError();
        if (error != GLEnum.NoError)
        {
            throw new InvalidOperationException($"OpenGL reported {error}.");
        }
    }

    public void Clear(Vector3 background)
    {
        _gl.ClearColor(background.X, background.Y, background.Z, 1);
        _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
    }

    public void Draw(Mesh mesh, Matrix4x4 world, Matrix4x4 viewProjection, Vector3 color, Vector3 directionToLight)
    {
        SetLightingUniforms(viewProjection, color, directionToLight, instanced: false);
        _shader.SetMatrix(_world, world);
        mesh.Draw();
        DrawCalls++;
    }

    public void DrawInstanced(Mesh mesh, InstanceBuffer instances, Matrix4x4 viewProjection, Vector3 color,
        Vector3 directionToLight)
    {
        if (instances.Count == 0)
        {
            return;
        }

        SetLightingUniforms(viewProjection, color, directionToLight, instanced: true);
        instances.Bind();
        mesh.DrawInstanced((uint)instances.Count);
        DrawCalls++;
    }

    private void SetLightingUniforms(Matrix4x4 viewProjection, Vector3 color, Vector3 directionToLight, bool instanced)
    {
        _shader.Use();
        _shader.SetBoolean(_instanced, instanced);
        _shader.SetMatrix(_viewProjection, viewProjection);
        _shader.SetVector(_color, color);
        _shader.SetVector(_directionToLight, directionToLight);
    }

    internal void BeginFrame() => DrawCalls = 0;

    internal void Resize(int width, int height)
    {
        if (width == _width && height == _height)
        {
            return;
        }

        _gl.Viewport(0, 0, (uint)width, (uint)height);
        _width = width;
        _height = height;
    }

    public void Dispose()
    {
        _gl.UseProgram(0);
        _shader.Dispose();
    }
}
