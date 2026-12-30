using System.Diagnostics;
using System.Numerics;
using Silk.NET.Input;
using Sunflower.Engine;
using Sunflower.Engine.Graphics;

namespace Sunflower.Sandbox;

internal sealed class CubeSandbox(BenchmarkCapture? benchmark = null, bool moving = false) : Application
{
    public const int BenchmarkWidth = 2560;
    public const int BenchmarkHeight = 1440;
    private static readonly Vector3 Background = new(0.06f, 0.09f, 0.13f);
    private static readonly Vector3 CubeColor = new(1.0f, 0.72f, 0.23f);
    private static readonly Vector3 DirectionToLight = new(2, 3, 4);
    private static readonly Vector3 RotationAxis = Vector3.Normalize(new Vector3(1, 2, 0.5f));

    private IKeyboard? _keyboard;
    private FlyCamera _camera = null!;
    private Mesh? _cube;
    private InstanceBuffer? _instances;
    private GpuTimer? _timer;
    private RenderTarget? _target;
    private InstanceField? _field;
    private bool _moving = moving;
    private bool _uploadPending;
    private int _count;
    private double _previousAngle;
    private double _angle;
    private long _frame;
    private long _started;
    private int _lastDrawCalls;

    private long _statsStart;
    private long _firstStatsFrame;
    private int _statsFrames;
    private double? _latestGpuTime;

    protected override void OnInitialize(Renderer renderer, IInputContext input)
    {
        _keyboard = input.Keyboards.FirstOrDefault() ?? throw new InvalidOperationException("The sandbox requires a keyboard.");
        var mouse = input.Mice.FirstOrDefault() ?? throw new InvalidOperationException("The sandbox requires a mouse.");

        _camera = new FlyCamera(_keyboard, mouse);
        _keyboard.KeyDown += OnKeyDown;
        _cube = CubeGeometry.Create(renderer);
        _instances = renderer.CreateInstanceBuffer();
        _timer = renderer.CreateGpuTimer();
        _started = Stopwatch.GetTimestamp();
        ResetStats();

        if (benchmark is not null)
        {
            SelectScene(InstanceField.MaximumCount);
            _target = renderer.CreateRenderTarget(BenchmarkWidth, BenchmarkHeight);
        }
        else
        {
            Console.WriteLine("WASD to fly | Space / Left Ctrl to rise / descend | Hold right mouse to look");
            Console.WriteLine("0: cube | 1/2/3: 1,000 / 10,000 / 100,000 instances");
            Console.WriteLine("M: toggle motion | V: toggle VSync | R: reset camera | Esc: exit");
        }
    }

    protected override void OnUpdate(float deltaTime)
    {
        if (benchmark is null)
        {
            _camera.Update(deltaTime);
        }
    }

    protected override void OnFixedUpdate(float fixedDeltaTime)
    {
        _previousAngle = _angle;
        _angle += 0.85 * fixedDeltaTime;
    }

    protected override void OnRender(Renderer renderer, float interpolation)
    {
        long now = Stopwatch.GetTimestamp();
        _frame++;
        bool finished = benchmark?.ObserveFrameStart(_frame, now) ?? false;

        while (_timer!.TryRead(out long frame, out double milliseconds))
        {
            benchmark?.ObserveGpuTime(frame, milliseconds);
            if (frame >= _firstStatsFrame)
            {
                _latestGpuTime = milliseconds;
            }
        }

        if (finished)
        {
            renderer.CheckGraphicsErrors();
            if (_lastDrawCalls != 1)
            {
                throw new InvalidOperationException($"Expected one scene draw call, but recorded {_lastDrawCalls}.");
            }

            benchmark!.Report(_lastDrawCalls);
            RequestExit();
            return;
        }

        if (_moving && _count > 0)
        {
            _field!.UpdateMotion(Stopwatch.GetElapsedTime(_started, now).TotalSeconds);
        }

        float aspect = renderer.AspectRatio;
        if (_target is not null)
        {
            renderer.SetRenderTarget(_target);
            aspect = (float)_target.Width / _target.Height;
        }

        Camera view = _camera.CreateView(aspect);
        _timer.Begin(_frame);
        try
        {
            renderer.Clear(Background);
            RenderScene(renderer, view, interpolation);
        }
        finally
        {
            _timer.End();
        }

        if (_target is not null)
        {
            renderer.Present(_target);
        }

        _lastDrawCalls = renderer.DrawCalls;

        if (benchmark is null)
        {
            UpdateTitle(now);
        }
    }

    private void RenderScene(Renderer renderer, Camera view, float interpolation)
    {
        if (_count == 0)
        {
            double angle = _previousAngle + (_angle - _previousAngle) * interpolation;
            var world = Matrix4x4.CreateFromAxisAngle(RotationAxis, (float)(angle % Math.Tau));
            renderer.Draw(_cube!, renderer.DefaultMaterial, world, view, CubeColor, DirectionToLight);
            return;
        }

        if (_uploadPending || _moving)
        {
            _instances!.SetInstances(_field!.Instances, streaming: _moving);
            _uploadPending = false;
        }

        renderer.DrawInstanced(_cube!, renderer.DefaultMaterial, _instances!, view, CubeColor, DirectionToLight);
    }

    private void ResetStats()
    {
        _statsStart = Stopwatch.GetTimestamp();
        _statsFrames = 0;
        _firstStatsFrame = _frame + 1;
        _latestGpuTime = null;
    }

    private void UpdateTitle(long now)
    {
        _statsFrames++;
        double elapsed = Stopwatch.GetElapsedTime(_statsStart, now).TotalMilliseconds;
        if (elapsed < 400)
        {
            return;
        }

        string motion = _moving ? "moving" : "static";
        string scene = _count == 0 ? "1 cube" : $"{_count:N0} {motion} instances";
        string gpu = _latestGpuTime is double ms ? $"{ms:F2} ms" : "pending";
        string sync = VSync ? "on" : "off";
        SetWindowTitle(
            $"Sunflower Sandbox | {scene} | {_lastDrawCalls} draw | {elapsed / _statsFrames:F2} ms/frame | GPU {gpu} | VSync {sync}");
        _statsStart = now;
        _statsFrames = 0;
    }

    private void SelectScene(int count)
    {
        _count = count;
        if (count > 0)
        {
            _field ??= new InstanceField();
            _field.SetCount(count);
            _uploadPending = true;
        }

        ResetCamera();
        ResetStats();
    }

    private void ResetCamera() => _camera.Reset(_count == 0 ? 0 : _field!.Extent);

    protected override void OnShutdown()
    {
        if (_keyboard is not null)
        {
            _keyboard.KeyDown -= OnKeyDown;
            _keyboard = null;
        }

        _target?.Dispose();
        _timer?.Dispose();
        _instances?.Dispose();
        _cube?.Dispose();
    }

    private void OnKeyDown(IKeyboard keyboard, Key key, int scanCode)
    {
        if (key == Key.Escape)
        {
            RequestExit();
            return;
        }

        if (benchmark is not null)
        {
            return;
        }

        switch (key)
        {
            case Key.Number0:
                SelectScene(0);
                break;
            case Key.Number1:
                SelectScene(1_000);
                break;
            case Key.Number2:
                SelectScene(10_000);
                break;
            case Key.Number3:
                SelectScene(InstanceField.MaximumCount);
                break;
            case Key.R:
                ResetCamera();
                break;
            case Key.M when _count > 0:
                _moving = !_moving;
                if (!_moving)
                {
                    _field!.SetCount(_count);
                    _uploadPending = true;
                }
                ResetStats();
                break;
            case Key.V:
                VSync = !VSync;
                ResetStats();
                break;
        }
    }
}
