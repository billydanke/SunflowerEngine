using System.Numerics;
using Silk.NET.Input;
using Sunflower.Engine;
using Sunflower.Engine.Graphics;

namespace Sunflower.Sandbox;

internal sealed class CubeSandbox : Application
{
    private static readonly Vector3 Background = new Vector3(0.06f, 0.09f, 0.13f);
    private static readonly Vector3 CubeColor = new Vector3(1.0f, 0.72f, 0.23f);
    private static readonly Vector3 DirectionToLight = new Vector3(2, 3, 4);
    private static readonly Vector3 RotationAxis = Vector3.Normalize(new Vector3(1, 2, 0.5f));

    private IKeyboard? _keyboard;
    private FlyCamera _camera = null!;
    private Mesh? _cube;
    private double _previousAngle;
    private double _angle;

    protected override void OnInitialize(Renderer renderer, IInputContext input)
    {
        _keyboard = input.Keyboards.FirstOrDefault() ?? throw new InvalidOperationException("The sandbox requires a keyboard.");
        var mouse = input.Mice.FirstOrDefault() ?? throw new InvalidOperationException("The sandbox requires a mouse.");

        _camera = new FlyCamera(_keyboard, mouse);
        _keyboard.KeyDown += OnKeyDown;
        _cube = CubeGeometry.Create(renderer);
        _previousAngle = _angle = 0;

        Console.WriteLine("WASD to fly | Space / Left Ctrl to rise / descend");
        Console.WriteLine("Hold right mouse to look | Esc to exit");
    }

    protected override void OnUpdate(float deltaTime) => _camera.Update(deltaTime);

    protected override void OnFixedUpdate(float fixedDeltaTime)
    {
        _previousAngle = _angle;
        _angle += 0.85 * fixedDeltaTime;
    }

    protected override void OnRender(Renderer renderer, float interpolation)
    {
        double angle = _previousAngle + (_angle - _previousAngle) * interpolation;
        var world = Matrix4x4.CreateFromAxisAngle(RotationAxis, (float)(angle % Math.Tau));
        var viewProjection = _camera.GetViewProjection(renderer.AspectRatio);

        renderer.Clear(Background);
        renderer.Draw(_cube!, world, viewProjection, CubeColor, DirectionToLight);
    }

    protected override void OnShutdown()
    {
        if (_keyboard is not null)
        {
            _keyboard.KeyDown -= OnKeyDown;
            _keyboard = null;
        }

        _cube?.Dispose();
        _cube = null;
    }

    private void OnKeyDown(IKeyboard keyboard, Key key, int scanCode)
    {
        if (key == Key.Escape)
        {
            RequestExit();
        }
    }
}
