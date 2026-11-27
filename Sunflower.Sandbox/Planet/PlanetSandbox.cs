using System.Numerics;
using Silk.NET.Input;
using Sunflower.Engine;
using Sunflower.Engine.Graphics;

namespace Sunflower.Sandbox.Planet;

internal sealed class PlanetSandbox : Application
{
    private static readonly Vector3 Background = new Vector3(0.025f, 0.045f, 0.085f);
    private static readonly Vector3 SunDirection = Vector3.Normalize(new Vector3(0.6f, 0.7f, 1));

    private List<Mesh> _terrainMeshes = [];
    private PlanetTerrain _terrain = null!;
    private PlanetCamera _camera = null!;
    private PlanetTerrainBuild? _terrainBuild;
    private PlanetEditorPanel? _editor;
    private PlanetAtmosphere? _atmosphere;
    private AtmosphereSettings _atmosphereSettings = AtmosphereSettings.Default;
    private IKeyboard? _keyboard;
    private IMouse? _mouse;
    private Mesh? _pinMesh;
    private SurfaceHit? _marker;
    private Vector2? _pendingPick;
    private bool _orbitButtonDown;
    private bool _dragging;
    private Vector2 _lastMousePosition;

    protected override void OnInitialize(Renderer renderer, IInputContext input)
    {
        _keyboard = input.Keyboards.FirstOrDefault() ?? throw new InvalidOperationException("The sandbox requires a keyboard.");
        _mouse = input.Mice.FirstOrDefault() ?? throw new InvalidOperationException("The sandbox requires a mouse.");
        _terrain = new PlanetTerrain(PlanetSettings.Default);
        _camera = new PlanetCamera(_terrain);
        _terrainMeshes = UploadTerrain(renderer, _terrain);
        _pinMesh = CubeGeometry.Create(renderer);
        _terrainBuild = new PlanetTerrainBuild();
        _atmosphere = new PlanetAtmosphere(renderer);
        _editor = new PlanetEditorPanel(renderer.OpenGL, View, input);
        _keyboard.KeyDown += OnKeyDown;
        _mouse.MouseDown += OnMouseDown;
        _mouse.Scroll += OnScroll;

        Console.WriteLine("Right-drag or WASD to orbit | Scroll to zoom | Left click to place the marker");
        Console.WriteLine("F: center on marker | R: reset camera | Esc: exit");
    }

    protected override void OnUpdate(float deltaTime)
    {
        var mouse = _mouse!;
        _orbitButtonDown &= mouse.IsButtonPressed(MouseButton.Right);
        bool dragging = _orbitButtonDown;
        if (dragging != _dragging)
        {
            mouse.Cursor.CursorMode = dragging ? CursorMode.Disabled : CursorMode.Normal;
            _lastMousePosition = mouse.Position;
            _dragging = dragging;
        }

        Vector2 orbit = _editor!.CapturesKeyboard ? Vector2.Zero : new Vector2(Axis(Key.D, Key.A), Axis(Key.W, Key.S)) * (deltaTime * 1.6f);
        if (_dragging)
        {
            Vector2 pointer = mouse.Position;
            Vector2 delta = pointer - _lastMousePosition;
            _lastMousePosition = pointer;
            orbit += new Vector2(-delta.X, delta.Y) * 0.004f;
        }

        if (orbit != Vector2.Zero)
        {
            // Scale panning to the visible portion of the planet at the current zoom.
            float sensitivity = Math.Clamp(_camera.Distance / PlanetSurface.Radius, 0.02f, 1f);
            _camera.Orbit(orbit.X * sensitivity, orbit.Y * sensitivity);
        }

        _camera.Update(deltaTime);
    }

    protected override void OnRender(Renderer renderer, float interpolation)
    {
        var terrainBuild = _terrainBuild!;
        if (terrainBuild.Poll(_terrain.Settings) is PlanetTerrain replacement)
        {
            ReplaceTerrain(renderer, replacement);
        }

        PlanetView view = _camera.CreateView(renderer.AspectRatio);
        PlaceMarker(view);

        if (_atmosphereSettings.IsVisible)
        {
            var size = View.FramebufferSize;
            _atmosphere!.BeginScene(renderer, size.X, size.Y);
        }

        renderer.Clear(Background);
        foreach (var mesh in _terrainMeshes)
        {
            renderer.Draw(mesh, Matrix4x4.Identity, view.ViewProjection, Vector3.One, SunDirection);
        }

        if (_marker is SurfaceHit marker)
        {
            DrawMarker(renderer, view, marker);
        }

        if (_atmosphereSettings.IsVisible)
        {
            _atmosphere!.Composite(renderer, view, PlanetSurface.Radius, SunDirection, _atmosphereSettings);
        }

        PlanetSettings requested = _editor!.Draw(terrainBuild.Requested, _terrain.Settings, terrainBuild.Error, _camera.Altitude, _terrain.TriangleCount, ref _atmosphereSettings);
        terrainBuild.Request(requested);
    }

    private void ReplaceTerrain(Renderer renderer, PlanetTerrain replacement)
    {
        List<Mesh>? meshes = null;
        SurfaceHit? marker;
        try
        {
            marker = _marker is SurfaceHit previous ? replacement.GetSurface(Vector3.Normalize(previous.Position)) : null;
            meshes = UploadTerrain(renderer, replacement);
            _camera.SetTerrain(replacement);
        }
        catch (Exception exception)
        {
            if (meshes is not null)
            {
                DisposeMeshes(meshes);
            }
            _terrainBuild!.ReportError(exception);
            return;
        }

        DisposeMeshes(_terrainMeshes);
        _terrain = replacement;
        _terrainMeshes = meshes;
        _marker = marker;
    }

    private static List<Mesh> UploadTerrain(Renderer renderer, PlanetTerrain terrain)
    {
        var meshes = new List<Mesh>(terrain.Chunks.Count);
        try
        {
            foreach (var chunk in terrain.Chunks)
            {
                meshes.Add(renderer.CreateMesh(chunk.Vertices, chunk.Indices));
            }
            renderer.CheckGraphicsErrors();
            return meshes;
        }
        catch
        {
            DisposeMeshes(meshes);
            throw;
        }
    }

    private static void DisposeMeshes(List<Mesh> meshes)
    {
        foreach (var mesh in meshes)
        {
            mesh.Dispose();
        }
        meshes.Clear();
    }

    private void PlaceMarker(PlanetView view)
    {
        if (_pendingPick is not Vector2 pointer)
        {
            return;
        }

        _pendingPick = null;
        var size = ClientSize;
        if (size.X <= 0 || size.Y <= 0 || pointer.X < 0 || pointer.Y < 0 || pointer.X >= size.X || pointer.Y >= size.Y)
        {
            return;
        }

        var ndc = new Vector2(2 * pointer.X / size.X - 1, 1 - 2 * pointer.Y / size.Y);
        if (_terrain.TryPick(view.Position, view.RayDirection(ndc), out var hit))
        {
            _marker = hit;
        }
    }

    private void DrawMarker(Renderer renderer, PlanetView view, SurfaceHit marker)
    {
        float size = Math.Clamp(Vector3.Distance(marker.Position, view.Position) * 0.024f, 0.18f, 3.4f);
        Vector3 reference = MathF.Abs(marker.Normal.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
        Vector3 forward = Vector3.Normalize(Vector3.Cross(reference, marker.Normal));

        Matrix4x4 post = Matrix4x4.CreateScale(size * 0.13f, size, size * 0.13f) * Matrix4x4.CreateWorld(marker.Position + marker.Normal * (size * 0.5f), forward, marker.Normal);
        Matrix4x4 cap = Matrix4x4.CreateScale(size * 0.45f) * Matrix4x4.CreateWorld(marker.Position + marker.Normal * size, forward, marker.Normal);

        renderer.Draw(_pinMesh!, post, view.ViewProjection, new Vector3(1, 0.67f, 0.19f), SunDirection);
        renderer.Draw(_pinMesh!, cap, view.ViewProjection, new Vector3(1, 0.36f, 0.10f), SunDirection);
    }

    private float Axis(Key positive, Key negative) => (_keyboard!.IsKeyPressed(positive) ? 1f : 0f) - (_keyboard.IsKeyPressed(negative) ? 1f : 0f);

    private void OnScroll(IMouse mouse, ScrollWheel wheel)
    {
        if (_dragging || !_editor!.CapturesMouse(mouse.Position))
        {
            _camera.Zoom(wheel.Y);
        }
    }

    private void OnMouseDown(IMouse mouse, MouseButton button)
    {
        Vector2 pointer = mouse.Position;
        if (_editor!.CapturesMouse(pointer))
        {
            return;
        }

        if (button == MouseButton.Right)
        {
            _orbitButtonDown = true;
        }
        else if (button == MouseButton.Left && !_orbitButtonDown)
        {
            _pendingPick = pointer;
        }
    }

    private void OnKeyDown(IKeyboard keyboard, Key key, int scanCode)
    {
        if (_editor!.CapturesKeyboard)
        {
            return;
        }

        switch (key)
        {
            case Key.Escape:
                RequestExit();
                break;
            case Key.R:
                _camera.Reset();
                break;
            case Key.F when _marker is SurfaceHit marker:
                _camera.Focus(marker.Position);
                break;
        }
    }

    protected override void OnShutdown()
    {
        if (_keyboard is not null)
        {
            _keyboard.KeyDown -= OnKeyDown;
        }

        if (_mouse is not null)
        {
            _mouse.MouseDown -= OnMouseDown;
            _mouse.Scroll -= OnScroll;
        }

        _terrainBuild?.Dispose();
        _editor?.Dispose();
        _atmosphere?.Dispose();
        _pinMesh?.Dispose();
        DisposeMeshes(_terrainMeshes);
    }
}
