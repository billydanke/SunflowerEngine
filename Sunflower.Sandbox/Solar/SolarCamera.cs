using System.Numerics;

namespace Sunflower.Sandbox.Solar;

internal readonly record struct SolarView(
    Matrix4x4 ViewProjection, Matrix4x4 InverseViewProjection, Vector3 Outward, float DepthSpan, float UnitsPerPixel)
{
    public float DisplayRadius(float previewRadius) => Math.Max(previewRadius, 5.8f * UnitsPerPixel);
}

internal sealed class SolarCamera
{
    private static readonly Quaternion SystemOrientation = Quaternion.CreateFromYawPitchRoll(0.28f, -1.03f, 0);
    private Quaternion _orientation = SystemOrientation;
    private Quaternion _desiredOrientation = SystemOrientation;
    private Vector3 _target;
    private Vector3 _desiredTarget;
    private float _logHeight;
    private float _desiredLogHeight;
    private float _extent;

    public SolarCamera(float extent) => FrameSystem(extent, immediately: true);

    public void Focus(Vector3 position) => _desiredTarget = position;

    public void FrameSystem(float extent, bool immediately = false)
    {
        _extent = extent;
        _desiredTarget = Vector3.Zero;
        _desiredOrientation = SystemOrientation;
        _desiredLogHeight = MathF.Log(extent * 1.06f);
        if (immediately)
        {
            _target = _desiredTarget;
            _logHeight = _desiredLogHeight;
            _orientation = SystemOrientation;
        }
    }

    public void Zoom(float steps, float focusRadius)
    {
        float minimumHeight = focusRadius * 1.42f;
        _desiredLogHeight = Math.Clamp(_desiredLogHeight - steps * 0.16f,
            MathF.Log(minimumHeight), MathF.Log(_extent * 2.12f));
    }

    public void Update(float deltaTime, Vector2 orbit)
    {
        float blend = 1 - MathF.Exp(-11 * deltaTime);
        if (orbit != Vector2.Zero)
        {
            // Rotate in the camera's own frame, carrying its up vector through either pole.
            var rotation = Quaternion.CreateFromYawPitchRoll(orbit.X, orbit.Y, 0);
            _orientation = Quaternion.Normalize(_orientation * rotation);
            _desiredOrientation = _orientation;
        }
        else
        {
            _orientation = Quaternion.Slerp(_orientation, _desiredOrientation, blend);
        }

        _target = Vector3.Lerp(_target, _desiredTarget, blend);
        _logHeight = float.Lerp(_logHeight, _desiredLogHeight, blend);
    }

    public SolarView CreateView(float aspect, int clientWidth, float sidebarFraction)
    {
        Vector3 outward = Vector3.Transform(Vector3.UnitZ, _orientation);
        Vector3 up = Vector3.Transform(Vector3.UnitY, _orientation);
        float distance = _extent * 3;
        const float near = 1;
        float far = distance * 2;
        var view = Matrix4x4.CreateLookAt(_target + outward * distance, _target, up);

        float halfHeight = MathF.Exp(_logHeight) / Math.Min(1, aspect * (1 - sidebarFraction));
        float halfWidth = halfHeight * aspect;
        Matrix4x4 projection = Matrix4x4.CreateOrthographic(2 * halfWidth, 2 * halfHeight, near, far) *
            Matrix4x4.CreateTranslation(sidebarFraction, 0, 0);
        Matrix4x4 viewProjection = view * projection;
        if (!Matrix4x4.Invert(viewProjection, out var inverse))
        {
            throw new InvalidOperationException("The solar system camera requires an invertible projection.");
        }

        return new SolarView(viewProjection, inverse, outward, far - near, 2 * halfWidth / Math.Max(clientWidth, 1));
    }
}
