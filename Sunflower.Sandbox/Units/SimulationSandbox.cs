using System.Diagnostics;
using System.Numerics;
using Silk.NET.Input;
using Sunflower.Engine;
using Sunflower.Engine.Graphics;
using Sunflower.Planets;
using Sunflower.Planets.Rendering;
using Sunflower.Sandbox.Planet;
using Sunflower.Simulation;

namespace Sunflower.Sandbox.Units;

/// <summary>Draws units that a simulation moves on its own thread at 10 ticks per second.</summary>
internal sealed class SimulationSandbox : Application
{
    private const int UnitCount = 10_000;
    private const float UnitSize = 0.5f;
    private static readonly Vector3 Background = new(0.025f, 0.045f, 0.085f);
    private static readonly Vector3 DirectionToLight = Vector3.Normalize(new Vector3(0.6f, 0.7f, 1));
    private static readonly Vector3[] PlayerColors = [new(1, 0.72f, 0.23f), new(0.30f, 0.72f, 1), new(0.93f, 0.33f, 0.30f), new(0.45f, 0.85f, 0.42f)];

    private readonly UnitSnapshotPublisher _snapshots = new();
    private readonly OverloadSystem _overload = new();
    private MeshInstance[] _instances = new MeshInstance[UnitCount];
    private JobPool? _jobs;
    private SimulationRunner? _runner;
    private IKeyboard? _keyboard;
    private IMouse? _mouse;
    private PlanetRenderer? _planet;
    private PlanetAtmosphere? _atmosphere;
    private PlanetOrbitCamera _camera = null!;
    private Mesh? _cube;
    private InstanceBuffer? _instanceBuffer;
    private bool _dragging;
    private Vector2 _lastMousePosition;
    private long _statsStart = Stopwatch.GetTimestamp();
    private int _statsFrames;

    protected override void OnInitialize(Renderer renderer, IInputContext input)
    {
        _keyboard = input.Keyboards.FirstOrDefault() ?? throw new InvalidOperationException("The sandbox requires a keyboard.");
        _mouse = input.Mice.FirstOrDefault() ?? throw new InvalidOperationException("The sandbox requires a mouse.");
        _keyboard.KeyDown += OnKeyDown;
        _mouse.Scroll += OnScroll;

        _cube = CubeGeometry.Create(renderer);
        _atmosphere = new PlanetAtmosphere(renderer);
        _instanceBuffer = renderer.CreateInstanceBuffer();

        PlanetMesh planet = PlanetSurface.Build(PlanetSettings.Default);
        _planet = new PlanetRenderer(renderer);
        _planet.SetPlanet(planet);
        _camera = new PlanetOrbitCamera(planet.Terrain, PlanetSurface.Landmark);

        World world = UnitWorld.Create(new PlanetBody(planet.Terrain, new Orbit(0, float.PositiveInfinity, 0)));
        var scenario = new WanderScenario(world, UnitCount, seed: 1);
        _jobs = new JobPool();
        var simulation = new GameSimulation(world, _jobs, [.. UnitWorld.CreateSystems(), _overload]);
        scenario.IssueOrders(simulation, UnitCount / WanderScenario.GroupSize);
        _runner = new SimulationRunner(simulation, current =>
        {
            _snapshots.Publish(current);
            scenario.IssueOrders(current, 1);
        });

        Console.WriteLine("Right-drag or WASD to orbit | Scroll to zoom | L: toggle slow ticks | V: toggle VSync | Esc: exit");
    }

    protected override void OnUpdate(float deltaTime)
    {
        _runner!.ThrowIfFailed();

        bool dragging = _mouse!.IsButtonPressed(MouseButton.Right);
        if (dragging != _dragging)
        {
            _dragging = dragging;
            _mouse.Cursor.CursorMode = dragging ? CursorMode.Disabled : CursorMode.Normal;
            _lastMousePosition = _mouse.Position;
        }

        Vector2 orbit = new Vector2(Axis(Key.D, Key.A), Axis(Key.W, Key.S)) * (deltaTime * 1.6f);
        if (dragging)
        {
            Vector2 delta = _mouse.Position - _lastMousePosition;
            orbit += new Vector2(-delta.X, delta.Y) * 0.004f;
            _lastMousePosition = _mouse.Position;
        }

        // Slow down near the surface so that units stay easy to follow.
        orbit *= Math.Clamp(_camera.Distance / PlanetSurface.Radius, 0.02f, 1);
        if (orbit != Vector2.Zero) _camera.Orbit(orbit.X, orbit.Y);
        _camera.Update(deltaTime);
    }

    protected override void OnRender(Renderer renderer, float interpolation)
    {
        long now = Stopwatch.GetTimestamp();
        var size = View.FramebufferSize;
        Camera camera = _camera.CreateView(renderer.AspectRatio);

        _planet!.Update();
        _atmosphere!.BeginScene(size.X, size.Y);
        renderer.Clear(Background);
        _planet.Draw(renderer.DefaultMaterial, Matrix4x4.Identity, camera, DirectionToLight);
        _instanceBuffer!.SetInstances(CreateInstances(_snapshots.Read(), now), streaming: true);
        renderer.DrawInstanced(_cube!, renderer.DefaultMaterial, _instanceBuffer, camera, Vector3.One, DirectionToLight);
        _atmosphere.Composite(camera, PlanetSurface.Radius, DirectionToLight, AtmosphereSettings.Default);
        UpdateTitle(now);
    }

    private ReadOnlySpan<MeshInstance> CreateInstances(UnitSnapshot snapshot, long now)
    {
        var units = snapshot.Units;
        if (_instances.Length < units.Length) _instances = new MeshInstance[units.Length];

        float blend = snapshot.GetBlend(now);
        for (int i = 0; i < units.Length; i++)
        {
            ref readonly UnitState unit = ref units[i];
            Vector3 position = Vector3.Lerp(unit.PreviousPosition, unit.Position, blend);
            Vector3 up = Vector3.Normalize(Vector3.Lerp(unit.PreviousUp, unit.Up, blend));
            Vector3 forward = Vector3.Lerp(unit.PreviousHeading, unit.Heading, blend);
            forward -= up * Vector3.Dot(forward, up);

            // Opposite headings cancel out halfway through a U-turn.
            if (forward.LengthSquared() < 1e-6f) forward = unit.Heading;

            // Units brighten while enemies are in sight.
            Vector3 color = Vector3.Lerp(PlayerColors[unit.Player % PlayerColors.Length], Vector3.One, unit.Enemies > 0 ? 0.55f : 0);
            var rotation = Quaternion.CreateFromRotationMatrix(Matrix4x4.CreateWorld(Vector3.Zero, forward, up));
            _instances[i] = new MeshInstance(position + up * (UnitSize / 2), rotation, UnitSize, color);
        }

        return _instances.AsSpan(0, units.Length);
    }

    private void UpdateTitle(long now)
    {
        _statsFrames++;
        double elapsed = Stopwatch.GetElapsedTime(_statsStart, now).TotalMilliseconds;
        if (elapsed < 400) return;

        RunnerStatus status = _runner!.Status;
        SetWindowTitle($"Sunflower Sandbox | {UnitCount:N0} units | tick {status.Tick:N0} in {status.TickTime.TotalMilliseconds:F2} ms" +
            $"{(_overload.Enabled ? " (overloaded)" : "")} | {status.LostTime.TotalSeconds:F1} s lost | {elapsed / _statsFrames:F2} ms/frame");
        _statsStart = now;
        _statsFrames = 0;
    }

    private float Axis(Key positive, Key negative) =>
        (_keyboard!.IsKeyPressed(positive) ? 1f : 0f) - (_keyboard.IsKeyPressed(negative) ? 1f : 0f);

    private void OnScroll(IMouse mouse, ScrollWheel wheel) => _camera.Zoom(wheel.Y);

    private void OnKeyDown(IKeyboard keyboard, Key key, int scanCode)
    {
        switch (key)
        {
            case Key.Escape:
                RequestExit();
                break;
            case Key.L:
                _overload.Enabled = !_overload.Enabled;
                break;
            case Key.V:
                VSync = !VSync;
                break;
        }
    }

    protected override void OnShutdown()
    {
        if (_keyboard is not null) _keyboard.KeyDown -= OnKeyDown;
        if (_mouse is not null) _mouse.Scroll -= OnScroll;

        // The runner uses the pool, so it has to stop first.
        _runner?.Dispose();
        _jobs?.Dispose();
        _instanceBuffer?.Dispose();
        _planet?.Dispose();
        _atmosphere?.Dispose();
        _cube?.Dispose();
    }

    /// <summary>Stands in for a simulation that can't keep up.</summary>
    private sealed class OverloadSystem : ISystem
    {
        private volatile bool _enabled;

        public bool Enabled { get => _enabled; set => _enabled = value; }

        public void Update(TickContext context)
        {
            if (_enabled) Thread.Sleep(150);
        }
    }
}
