using System.Numerics;
using Silk.NET.OpenGL;

namespace Sunflower.Engine.Graphics;

public sealed class Renderer : IDisposable
{
    private const string MeshVertexSource = """
        #version 460 core

        struct Instance
        {
            vec4 positionScale;
            uvec4 rotationColor;
        };

        layout(location = 0) in vec3 aPosition;
        layout(location = 1) in vec3 aNormal;
        layout(location = 2) in vec3 aColor;
        layout(location = 3) in vec2 aTexCoord;

        uniform mat4 uWorld;
        uniform mat3 uNormalMatrix;
        uniform mat4 uViewProjection;
        uniform bool uInstanced;
        layout(std430, binding = 0) readonly buffer Instances
        {
            Instance instances[];
        };

        out vec3 vNormal;
        out vec3 vColor;
        out vec2 vTexCoord;

        vec3 rotate(vec4 rotation, vec3 value)
        {
            return value + 2.0 * cross(rotation.xyz, cross(rotation.xyz, value) + rotation.w * value);
        }

        void main()
        {
            vec3 position;
            vColor = aColor;
            vTexCoord = aTexCoord;

            if (uInstanced)
            {
                Instance instance = instances[gl_InstanceID];
                vec4 rotation = normalize(vec4(unpackSnorm2x16(instance.rotationColor.x), unpackSnorm2x16(instance.rotationColor.y)));
                position = instance.positionScale.xyz + rotate(rotation, aPosition * instance.positionScale.w);
                vNormal = rotate(rotation, aNormal);
                vColor *= unpackUnorm4x8(instance.rotationColor.z).rgb;
            }
            else
            {
                position = (uWorld * vec4(aPosition, 1.0)).xyz;
                vNormal = uNormalMatrix * aNormal;
            }

            gl_Position = uViewProjection * vec4(position, 1.0);
        }
        """;

    private const string LitFragmentSource = """
        #version 460 core

        in vec3 vNormal;
        in vec3 vColor;
        in vec2 vTexCoord;
        uniform vec3 uColor;
        uniform vec3 uDirectionToLight;
        uniform sampler2D uTexture;
        out vec4 fragColor;

        void main()
        {
            vec4 surface = texture(uTexture, vTexCoord);
            vec3 normal = normalize(vNormal);
            float diffuse = max(dot(normal, normalize(uDirectionToLight)), 0.0);
            fragColor = vec4(uColor * vColor * surface.rgb * (0.25 + 0.75 * diffuse), surface.a);
        }
        """;

    private readonly GL _gl;
    private readonly ShaderProgram _litShader;
    private readonly Texture _white;
    private readonly UploadQueue _uploads = new();
    private RenderState _state;
    private int _width;
    private int _height;

    internal Renderer(GL gl)
    {
        _gl = gl;
        _gl.Enable(EnableCap.DepthTest);
        _gl.Enable(EnableCap.CullFace);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

        // System.Numerics perspective matrices use a zero-to-one depth range.
        _gl.ClipControl(ClipControlOrigin.LowerLeft, ClipControlDepth.ZeroToOne);

        _litShader = CreateMeshShader(LitFragmentSource);
        _white = CreateTexture(1, 1, [255, 255, 255, 255]);
        DefaultMaterial = CreateMaterial();
    }

    public float AspectRatio => _height > 0 ? (float)_width / _height : 1f;

    /// <summary>The renderer-owned API for integrations that render on the application thread. Restore any state you change.</summary>
    public GL OpenGL => _gl;

    /// <summary>Lit, opaque, single sided and untextured.</summary>
    public Material DefaultMaterial { get; }

    public int DrawCalls { get; private set; }

    /// <summary>Draws skipped this frame because the mesh was outside the view.</summary>
    public int CulledDraws { get; private set; }

    /// <summary>Approximate number of bytes that queued mesh uploads may send per frame.</summary>
    public long UploadBudget
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = 2 * 1024 * 1024;

    public Mesh CreateMesh(ReadOnlySpan<Vertex> vertices, ReadOnlySpan<uint> indices) => new Mesh(_gl, vertices, new IndexBuffer(_gl, indices), ownsIndices: true);

    /// <summary>Uploads a mesh for each vertex array over the coming frames. They all share the index buffer.</summary>
    public MeshUpload UploadMeshes(IReadOnlyList<Vertex[]> vertices, IndexBuffer indices)
    {
        var upload = new MeshUpload(_gl, vertices, indices);
        _uploads.Enqueue(upload);
        return upload;
    }

    public IndexBuffer CreateIndexBuffer(ReadOnlySpan<uint> indices) => new IndexBuffer(_gl, indices);

    public InstanceBuffer CreateInstanceBuffer() => new InstanceBuffer(_gl);

    public GpuTimer CreateGpuTimer() => new GpuTimer(_gl);

    public RenderTarget CreateRenderTarget(int width, int height) => new RenderTarget(_gl, width, height);

    /// <param name="pixels">Rows of 8-bit RGBA pixels.</param>
    public Texture CreateTexture(int width, int height, ReadOnlySpan<byte> pixels, TextureOptions options = default) => new Texture(_gl, width, height, pixels, options);

    /// <summary>Loads a PNG, JPEG, BMP or TGA image.</summary>
    public Texture LoadTexture(Stream stream, TextureOptions options = default) => Texture.Load(_gl, stream, options);

    /// <summary>Creates a lit material.</summary>
    public Material CreateMaterial(Texture? texture = null, RenderState state = default)
    {
        var material = new Material(_litShader, state);
        material.SetTexture("uTexture", texture ?? _white);
        return material;
    }

    /// <summary>Creates a material from a shader made with <see cref="CreateMeshShader"/>.</summary>
    public Material CreateMaterial(ShaderProgram shader, RenderState state = default) => new Material(shader, state);

    /// <summary>
    /// Combines a fragment shader with the engine's mesh vertex shader, which supplies <c>vNormal</c>,
    /// <c>vColor</c> and <c>vTexCoord</c>. Draws set <c>uColor</c> and <c>uDirectionToLight</c> if they are declared.
    /// </summary>
    public ShaderProgram CreateMeshShader(string fragmentSource) => new ShaderProgram(_gl, MeshVertexSource, fragmentSource);

    public FullscreenPass CreateFullscreenPass(string fragmentSource) => new FullscreenPass(_gl, this, fragmentSource);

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
        if (error != GLEnum.NoError) throw new InvalidOperationException($"OpenGL reported {error}.");
    }

    public void Clear(Vector3 background)
    {
        // Clearing depth requires depth writes, which transparent materials turn off.
        ApplyState(default);
        _gl.ClearColor(background.X, background.Y, background.Z, 1);
        _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
    }

    /// <summary>Draws a mesh unless it is outside the camera's view.</summary>
    public void Draw(Mesh mesh, Material material, in Matrix4x4 world, Camera camera, Vector3 color, Vector3 directionToLight)
    {
        if (!camera.Frustum.Intersects(mesh.Bounds.Transform(world)))
        {
            CulledDraws++;
            return;
        }

        Prepare(material, camera, color, directionToLight, instanced: false);
        material.Shader.SetMatrix(material.World, world);
        material.Shader.SetMatrix3(material.NormalMatrix, GetNormalMatrix(world));
        mesh.Draw();
        DrawCalls++;
    }

    /// <summary>Draws every instance, including those outside the camera's view.</summary>
    public void DrawInstanced(Mesh mesh, Material material, InstanceBuffer instances, Camera camera, Vector3 color, Vector3 directionToLight)
    {
        if (instances.Count == 0) return;

        Prepare(material, camera, color, directionToLight, instanced: true);
        instances.Bind();
        mesh.DrawInstanced((uint)instances.Count);
        DrawCalls++;
    }

    internal void ApplyState(RenderState state)
    {
        if (state == _state) return;

        SetCapability(EnableCap.CullFace, !state.DoubleSided);
        SetCapability(EnableCap.Blend, state.Transparent);
        SetCapability(EnableCap.DepthTest, !state.IgnoreDepth);
        _gl.DepthMask(!state.Transparent);
        _state = state;
    }

    private void SetCapability(EnableCap capability, bool enabled)
    {
        if (enabled)
        {
            _gl.Enable(capability);
        }
        else
        {
            _gl.Disable(capability);
        }
    }

    private void Prepare(Material material, Camera camera, Vector3 color, Vector3 directionToLight, bool instanced)
    {
        ApplyState(material.State);
        material.Bind();
        material.Shader.SetBoolean(material.Instanced, instanced);
        material.Shader.SetMatrix(material.ViewProjection, camera.ViewProjection);
        material.Shader.SetVector(material.Color, color);
        material.Shader.SetVector(material.DirectionToLight, directionToLight);
    }

    private static Matrix4x4 GetNormalMatrix(in Matrix4x4 world)
    {
        if (world.IsIdentity) return world;

        // A flattened world matrix has no inverse. Its own axes are the closest usable answer.
        return Matrix4x4.Invert(world, out var inverse) ? Matrix4x4.Transpose(inverse) : world;
    }

    internal void BeginFrame()
    {
        DrawCalls = 0;
        CulledDraws = 0;
        _uploads.Process(UploadBudget);
    }

    internal void Resize(int width, int height)
    {
        if (width == _width && height == _height) return;

        _gl.Viewport(0, 0, (uint)width, (uint)height);
        _width = width;
        _height = height;
    }

    public void Dispose()
    {
        _gl.UseProgram(0);
        _white.Dispose();
        _litShader.Dispose();
    }
}
