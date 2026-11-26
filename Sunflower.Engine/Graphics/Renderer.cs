using System.Numerics;
using Silk.NET.OpenGL;

namespace Sunflower.Engine.Graphics;

public sealed class Renderer : IDisposable
{
    private const string VertexSource = """
        #version 460 core

        layout(location = 0) in vec3 aPosition;
        layout(location = 1) in vec3 aNormal;

        uniform mat4 uWorld;
        uniform mat4 uViewProjection;
        out vec3 vNormal;

        void main()
        {
            vNormal = transpose(inverse(mat3(uWorld))) * aNormal;
            gl_Position = uViewProjection * uWorld * vec4(aPosition, 1.0);
        }
        """;

    private const string FragmentSource = """
        #version 460 core

        in vec3 vNormal;
        uniform vec3 uColor;
        uniform vec3 uDirectionToLight;
        out vec4 fragColor;

        void main()
        {
            float diffuse = max(dot(normalize(vNormal), normalize(uDirectionToLight)), 0.0);
            fragColor = vec4(uColor * (0.25 + 0.75 * diffuse), 1.0);
        }
        """;

    private readonly GL _gl;
    private readonly ShaderProgram _shader;
    private readonly int _world;
    private readonly int _viewProjection;
    private readonly int _color;
    private readonly int _directionToLight;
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
    }

    public float AspectRatio => (float)_width / _height;

    public Mesh CreateMesh(ReadOnlySpan<Vertex> vertices, ReadOnlySpan<uint> indices) =>
        new(_gl, vertices, indices);

    public void Clear(Vector3 background)
    {
        _gl.ClearColor(background.X, background.Y, background.Z, 1);
        _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
    }

    public void Draw(Mesh mesh, Matrix4x4 world, Matrix4x4 viewProjection, Vector3 color, Vector3 directionToLight)
    {
        _shader.Use();
        _shader.SetMatrix(_world, world);
        _shader.SetMatrix(_viewProjection, viewProjection);
        _shader.SetVector(_color, color);
        _shader.SetVector(_directionToLight, directionToLight);
        mesh.Draw();
    }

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
