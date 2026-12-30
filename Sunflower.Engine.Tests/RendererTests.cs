using System.Numerics;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using Sunflower.Engine.Diagnostics;
using Sunflower.Engine.Graphics;
using Texture = Sunflower.Engine.Graphics.Texture;

namespace Sunflower.Engine.Tests;

/// <summary>Draws to a small off-screen target. These tests need an OpenGL 4.6 driver.</summary>
public sealed class RendererTests : IDisposable
{
    private const int Size = 32;
    private static readonly uint[] QuadIndices = [0, 1, 2, 0, 2, 3];
    private static readonly Camera View = Camera.CreateOrthographic(new Vector3(0, 0, 5), Vector3.Zero, Vector3.UnitY, 2, 2, 1, 10);

    private readonly List<string> _messages = [];
    private readonly Action<LogLevel, string> _previousSink = Log.Sink;
    private readonly IWindow _window;
    private readonly GL _gl;
    private readonly GraphicsDebug _debug;
    private readonly Renderer _renderer;
    private readonly RenderTarget _target;

    public RendererTests()
    {
        Log.Sink = (_, message) => _messages.Add(message);
        var options = WindowOptions.Default;
        options.IsVisible = false;
        options.Size = new Vector2D<int>(64, 64);
        options.API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.ForwardCompatible | ContextFlags.Debug, new APIVersion(4, 6));
        _window = Window.Create(options);
        _window.Initialize();
        _gl = GL.GetApi(_window);
        _debug = new GraphicsDebug(_gl);
        _renderer = new Renderer(_gl);
        _target = _renderer.CreateRenderTarget(Size, Size);
        _renderer.SetRenderTarget(_target);
        _renderer.Clear(Vector3.Zero);
    }

    [Fact]
    public void BackFacesNeedADoubleSidedMaterial()
    {
        using Mesh quad = CreateQuad();
        var flipped = Matrix4x4.CreateRotationY(MathF.PI);

        Draw(quad, _renderer.DefaultMaterial, flipped);
        Assert.Equal((0, 0, 0), ReadPixel(16, 16));

        Draw(quad, _renderer.CreateMaterial(state: new RenderState { DoubleSided = true }), flipped);
        Assert.NotEqual((0, 0, 0), ReadPixel(16, 16));
        AssertNoErrors();
    }

    [Fact]
    public void DrawsOutsideTheViewAreSkipped()
    {
        using Mesh quad = CreateQuad();
        Draw(quad, _renderer.DefaultMaterial, Matrix4x4.CreateTranslation(50, 0, 0));
        Draw(quad, _renderer.DefaultMaterial, Matrix4x4.Identity);
        Assert.Equal((1, 1), (_renderer.DrawCalls, _renderer.CulledDraws));
    }

    [Fact]
    public void TexturesKeepTheirFirstRowAtTheTop()
    {
        // A 2×2 bitmap file: red and green on top, blue and white below.
        byte[] bitmap =
        [
            0x42, 0x4D, 70, 0, 0, 0, 0, 0, 0, 0, 54, 0, 0, 0, 40, 0, 0, 0, 2, 0, 0, 0, 2, 0, 0, 0, 1, 0, 24, 0,
            0, 0, 0, 0, 16, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            255, 0, 0, 255, 255, 255, 0, 0, 0, 0, 255, 0, 255, 0, 0, 0
        ];
        using Texture texture = _renderer.LoadTexture(new MemoryStream(bitmap), new TextureOptions { Nearest = true });
        using Mesh quad = CreateQuad();

        Draw(quad, _renderer.CreateMaterial(texture), Matrix4x4.Identity);

        Assert.Equal((255, 0, 0), ReadPixel(8, 24));
        Assert.Equal((0, 255, 0), ReadPixel(24, 24));
        Assert.Equal((0, 0, 255), ReadPixel(8, 8));
        Assert.Equal((255, 255, 255), ReadPixel(24, 8));
        AssertNoErrors();
    }

    [Fact]
    public void TransparentMaterialsBlendWithoutWritingDepth()
    {
        using Mesh quad = CreateQuad();
        using Texture half = _renderer.CreateTexture(1, 1, [255, 0, 0, 128]);
        Material glass = _renderer.CreateMaterial(half, new RenderState { Transparent = true });

        Draw(quad, glass, Matrix4x4.CreateTranslation(0, 0, 1));
        Assert.InRange(ReadPixel(16, 16).Red, 126, 130);

        // The opaque quad is behind the transparent one and still has to appear.
        Draw(quad, _renderer.DefaultMaterial, Matrix4x4.Identity);
        Assert.Equal((255, 255, 255), ReadPixel(16, 16));
        AssertNoErrors();
    }

    [Fact]
    public void InstancesMatchEquivalentMatrices()
    {
        using Mesh quad = CreateQuad();
        using InstanceBuffer instances = _renderer.CreateInstanceBuffer();
        var rotation = Quaternion.Normalize(Quaternion.CreateFromYawPitchRoll(0.5f, -0.4f, 0.7f));
        var position = new Vector3(0.2f, -0.1f, 0.3f);
        var color = new Vector3(1, 0.4f, 0);
        var world = Matrix4x4.CreateScale(0.6f) * Matrix4x4.CreateFromQuaternion(rotation) * Matrix4x4.CreateTranslation(position);

        _renderer.Draw(quad, _renderer.DefaultMaterial, world, View, color, Vector3.UnitZ);
        byte[] expected = ReadPixels();
        _renderer.Clear(Vector3.Zero);
        instances.SetInstances([new MeshInstance(position, rotation, 0.6f, color)]);
        _renderer.DrawInstanced(quad, _renderer.DefaultMaterial, instances, View, Vector3.One, Vector3.UnitZ);
        byte[] actual = ReadPixels();

        Assert.Contains(expected, value => value > 100);

        // Packing the rotation may move an edge across a pixel center.
        int different = expected.Zip(actual).Count(pair => Math.Abs(pair.First - pair.Second) > 2);
        Assert.InRange(different, 0, 6);
        AssertNoErrors();
    }

    [Fact]
    public void MeshUploadsSpreadOverFrames()
    {
        using IndexBuffer indices = _renderer.CreateIndexBuffer(QuadIndices);
        Vertex[][] vertices = [.. Enumerable.Repeat(QuadVertices(), 5)];
        _renderer.UploadBudget = 1;
        using MeshUpload upload = _renderer.UploadMeshes(vertices, indices);

        for (int i = 0; i < 5; i++)
        {
            Assert.False(upload.IsCompleted);
            Assert.Throws<InvalidOperationException>(() => upload.TakeMeshes());
            _renderer.BeginFrame();
        }

        List<Mesh> meshes = upload.TakeMeshes();
        Assert.Equal(5, meshes.Count);
        Draw(meshes[4], _renderer.DefaultMaterial, Matrix4x4.Identity);
        Assert.Equal((255, 255, 255), ReadPixel(16, 16));
        meshes.ForEach(mesh => mesh.Dispose());
        AssertNoErrors();
    }

    [Fact]
    public void InvalidMeshesReportAnUploadError()
    {
        using IndexBuffer indices = _renderer.CreateIndexBuffer(QuadIndices);
        using MeshUpload upload = _renderer.UploadMeshes([QuadVertices(), QuadVertices()[..2]], indices);
        _renderer.BeginFrame();

        Assert.True(upload.IsCompleted);
        Assert.IsType<ArgumentOutOfRangeException>(upload.Error);
    }

    [Fact]
    public void DriverErrorsReachTheLog()
    {
        _gl.Enable((EnableCap)0x1234);
        Assert.Contains(_messages, message => message.StartsWith("OpenGL"));
        _gl.GetError();
    }

    public void Dispose()
    {
        _target.Dispose();
        _renderer.Dispose();
        _debug.Dispose();
        _gl.Dispose();
        _window.Dispose();
        Log.Sink = _previousSink;
    }

    private void Draw(Mesh mesh, Material material, Matrix4x4 world) =>
        _renderer.Draw(mesh, material, world, View, Vector3.One, Vector3.UnitZ);

    private Mesh CreateQuad() => _renderer.CreateMesh(QuadVertices(), QuadIndices);

    private static Vertex[] QuadVertices() =>
    [
        new(new Vector3(-1, -1, 0), Vector3.UnitZ, Vector3.One, new Vector2(0, 1)),
        new(new Vector3(1, -1, 0), Vector3.UnitZ, Vector3.One, new Vector2(1, 1)),
        new(new Vector3(1, 1, 0), Vector3.UnitZ, Vector3.One, new Vector2(1, 0)),
        new(new Vector3(-1, 1, 0), Vector3.UnitZ, Vector3.One, new Vector2(0, 0))
    ];

    private byte[] ReadPixels()
    {
        var pixels = new byte[Size * Size * 4];
        _gl.ReadPixels<byte>(0, 0, Size, Size, PixelFormat.Rgba, PixelType.UnsignedByte, pixels.AsSpan());
        return pixels;
    }

    private (int Red, int Green, int Blue) ReadPixel(int x, int y)
    {
        int start = (y * Size + x) * 4;
        byte[] pixels = ReadPixels();
        return (pixels[start], pixels[start + 1], pixels[start + 2]);
    }

    private void AssertNoErrors()
    {
        Assert.Equal(GLEnum.NoError, _gl.GetError());
        Assert.Empty(_messages);
    }
}
