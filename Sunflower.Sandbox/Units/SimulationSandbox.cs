using System.Diagnostics;
using System.Numerics;
using Silk.NET.Input;
using Sunflower.Engine;
using Sunflower.Engine.Graphics;
using Sunflower.Simulation;
using Sunflower.Simulation.Units;

namespace Sunflower.Sandbox.Units;

/// <summary>Draws units that a simulation moves on its own thread at 10 ticks per second.</summary>
internal sealed class SimulationSandbox : Application
{
    private const int UnitCount = 10_000;
    private const float PlanetRadius = 64;
    private const float UnitSize = 0.5f;
    private const float MinimumDistance = PlanetRadius + 6;
    private const float MaximumDistance = 260;
    private static readonly Vector3 Background = new(0.025f, 0.045f, 0.085f);
    private static readonly Vector3 PlanetColor = new(0.20f, 0.27f, 0.31f);
    private static readonly Vector3 DirectionToLight = new(0.6f, 0.7f, 1);
    private static readonly Vector3[] PlayerColors = [new(1, 0.72f, 0.23f), new(0.30f, 0.72f, 1), new(0.93f, 0.33f, 0.30f), new(0.45f, 0.85f, 0.42f)];

    private readonly UnitSnapshotPublisher _snapshots = new();
    private readonly OverloadSystem _overload = new();
    private MeshInstance[] _instances = new MeshInstance[UnitCount];
    private JobPool? _jobs;
    private SimulationRunner? _runner;
    private IKeyboard? _keyboard;
    private IMouse? _mouse;
    private Mesh? _planet;
    private Mesh? _cube;
    private InstanceBuffer? _instanceBuffer;
    private Quaternion _orientation = Quaternion.Identity;
    private float _distance = 170;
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
        _planet = SphereGeometry.Create(renderer);
        _instanceBuffer = renderer.CreateInstanceBuffer();

        World world = UnitWorld.Create(new PlanetBody(PlanetRadius));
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

        Vector2 orbit = new Vector2(Axis(Key.D, Key.A), Axis(Key.S, Key.W)) * (deltaTime * 1.6f);
        if (dragging)
        {
            orbit -= (_mouse.Position - _lastMousePosition) * 0.004f;
            _lastMousePosition = _mouse.Position;
        }

        // Slow down near the surface so that units stay easy to follow.
        orbit *= Math.Clamp((_distance - PlanetRadius) / PlanetRadius, 0.1f, 1);
        _orientation = Quaternion.Normalize(_orientation * Quaternion.CreateFromYawPitchRoll(orbit.X, orbit.Y, 0));
    }

    protected override void OnRender(Renderer renderer, float interpolation)
    {
        long now = Stopwatch.GetTimestamp();
        Vector3 position = Vector3.Transform(Vector3.UnitZ, _orientation) * _distance;
        Vector3 up = Vector3.Transform(Vector3.UnitY, _orientation);
        var camera = Camera.CreatePerspective(position, Vector3.Zero, up, MathF.PI / 3, renderer.AspectRatio, 1, 600);

        renderer.Clear(Background);
        renderer.Draw(_planet!, renderer.DefaultMaterial, Matrix4x4.CreateScale(PlanetRadius), camera, PlanetColor, DirectionToLight);
        _instanceBuffer!.SetInstances(CreateInstances(_snapshots.Read(), now), streaming: true);
        renderer.DrawInstanced(_cube!, renderer.DefaultMaterial, _instanceBuffer, camera, Vector3.One, DirectionToLight);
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
            Vector3 up = Vector3.Normalize(position);
            Vector3 forward = Vector3.Lerp(unit.PreviousHeading, unit.Heading, blend);
            forward -= up * Vector3.Dot(forward, up);

            // Opposite headings cancel out halfway through a U-turn.
            if (forward.LengthSquared() < 1e-6f) forward = unit.Heading;

            var rotation = Quaternion.CreateFromRotationMatrix(Matrix4x4.CreateWorld(Vector3.Zero, forward, up));
            _instances[i] = new MeshInstance(position + up * (UnitSize / 2), rotation, UnitSize, PlayerColors[unit.Player % PlayerColors.Length]);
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

    private void OnScroll(IMouse mouse, ScrollWheel wheel) =>
        _distance = PlanetRadius + Math.Clamp((_distance - PlanetRadius) * MathF.Pow(0.85f, wheel.Y), MinimumDistance - PlanetRadius, MaximumDistance - PlanetRadius);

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
