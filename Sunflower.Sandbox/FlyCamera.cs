using System.Numerics;
using Silk.NET.Input;

namespace Sunflower.Sandbox;

internal sealed class FlyCamera(IKeyboard keyboard, IMouse mouse)
{
    private const float LookSensitivity = 0.003f;
    private const float MaximumPitch = MathF.PI / 2 - 0.01f;
    private const float MoveSpeed = 3.0f;

    private Vector3 _position = new(0, 0.65f, 4);
    private float _yaw;
    private float _pitch = -0.16f;
    private Vector2 _lastMousePosition;
    private bool _looking;

    private Vector3 Forward => new(
        MathF.Cos(_pitch) * MathF.Sin(_yaw),
        MathF.Sin(_pitch),
        -MathF.Cos(_pitch) * MathF.Cos(_yaw));

    public void Update(float deltaTime)
    {
        UpdateLook();

        Vector3 forward = Forward;
        Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
        Vector3 movement = forward * Axis(Key.W, Key.S)
            + right * Axis(Key.D, Key.A)
            + Vector3.UnitY * Axis(Key.Space, Key.ControlLeft);

        if (movement != Vector3.Zero)
        {
            _position += Vector3.Normalize(movement) * (MoveSpeed * deltaTime);
        }
    }

    public Matrix4x4 GetViewProjection(float aspectRatio)
    {
        var view = Matrix4x4.CreateLookAt(_position, _position + Forward, Vector3.UnitY);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI / 3, aspectRatio, 0.05f, 250f);
        return view * projection;
    }

    private void UpdateLook()
    {
        bool looking = mouse.IsButtonPressed(MouseButton.Right);
        if (looking != _looking)
        {
            mouse.Cursor.CursorMode = looking ? CursorMode.Disabled : CursorMode.Normal;
            _looking = looking;
            _lastMousePosition = mouse.Position;
        }

        if (_looking)
        {
            Vector2 position = mouse.Position;
            Vector2 delta = position - _lastMousePosition;
            _lastMousePosition = position;
            _yaw = MathF.IEEERemainder(_yaw + delta.X * LookSensitivity, MathF.Tau);
            _pitch = Math.Clamp(_pitch - delta.Y * LookSensitivity, -MaximumPitch, MaximumPitch);
        }
    }

    private float Axis(Key positive, Key negative) =>
        (keyboard.IsKeyPressed(positive) ? 1f : 0f) - (keyboard.IsKeyPressed(negative) ? 1f : 0f);
}
