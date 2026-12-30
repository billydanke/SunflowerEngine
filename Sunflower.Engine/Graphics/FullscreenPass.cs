using Silk.NET.OpenGL;

namespace Sunflower.Engine.Graphics;

/// <summary>
/// Captures a scene and redraws it through a fragment shader. The shader receives <c>vUv</c>,
/// with scene color in the sampler at binding 0 and depth at binding 1.
/// </summary>
public sealed class FullscreenPass : IDisposable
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
    private readonly Renderer _renderer;
    private uint _vertexArray;
    private RenderTarget? _scene;

    internal FullscreenPass(GL gl, Renderer renderer, string fragmentSource)
    {
        _gl = gl;
        _renderer = renderer;
        Shader = new ShaderProgram(gl, VertexSource, fragmentSource);
        _vertexArray = gl.GenVertexArray();
    }

    public ShaderProgram Shader { get; }

    /// <summary>Redirects drawing into the captured scene, resizing it if needed.</summary>
    public void BeginScene(int width, int height)
    {
        if (_scene is null || _scene.Width != width || _scene.Height != height)
        {
            var replacement = new RenderTarget(_gl, width, height, sampleable: true);
            _scene?.Dispose();
            _scene = replacement;
        }

        _renderer.SetRenderTarget(_scene);
    }

    /// <summary>Draws the captured scene to the window.</summary>
    public void DrawToWindow()
    {
        if (_scene is null) throw new InvalidOperationException("Capture a scene before drawing the full-screen pass.");

        _renderer.UseWindowFramebuffer();
        _renderer.ApplyState(new RenderState { DoubleSided = true, IgnoreDepth = true });
        Shader.Use();
        _scene.BindTextures(0, 1);
        _gl.BindVertexArray(_vertexArray);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
        _gl.BindVertexArray(0);

        // The next frame renders into these textures, so they can't stay bound for sampling.
        _gl.BindTextureUnit(0, 0);
        _gl.BindTextureUnit(1, 0);
    }

    public void Dispose()
    {
        _scene?.Dispose();
        _scene = null;
        if (_vertexArray != 0)
        {
            _gl.DeleteVertexArray(_vertexArray);
            _vertexArray = 0;
        }

        Shader.Dispose();
    }
}
