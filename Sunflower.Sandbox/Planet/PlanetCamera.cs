using System.Numerics;

namespace Sunflower.Sandbox.Planet;

internal readonly record struct PlanetView(Vector3 Position, Vector3 Forward, Vector3 Right, Vector3 Up, float Aspect, Matrix4x4 ViewProjection)
{
    private const float FieldOfView = 55f * MathF.PI / 180f;
    private static readonly float HalfViewHeight = MathF.Tan(FieldOfView / 2);

    public static PlanetView Create(Vector3 position, Vector3 target, Vector3 up, float aspect, float nearPlane)
    {
        Vector3 forward = Vector3.Normalize(target - position);
        Vector3 right = Vector3.Normalize(Vector3.Cross(forward, up));
        up = Vector3.Cross(right, forward);
        Matrix4x4 view = Matrix4x4.CreateLookAt(position, target, up);
        Matrix4x4 projection = Matrix4x4.CreatePerspectiveFieldOfView(FieldOfView, aspect, nearPlane, 600f);
        return new PlanetView(position, forward, right, up, aspect, view * projection);
    }

    public Vector3 RayDirection(Vector2 ndc) => Vector3.Normalize(Forward + Right * (ndc.X * HalfViewHeight * Aspect) + Up * (ndc.Y * HalfViewHeight));
}

internal sealed class PlanetCamera
{
    private const float MinimumDistance = 2.2f;
    private const float MaximumDistance = 200f;
    private const float OrbitDistance = 140f;
    private const float SurfaceClearance = 0.50f;
    private PlanetTerrain _terrain;
    private readonly Vector3 _initialRadial;
    private Vector3 _radial;
    private Vector3 _north;
    private Vector3 _target;
    private float _desiredDistance;

    public PlanetCamera(PlanetTerrain terrain, Vector3 initialRadial)
    {
        _terrain = terrain;
        _initialRadial = initialRadial;
        Reset();
    }

    public float Distance { get; private set; }
    public float Altitude { get; private set; }

    public void SetTerrain(PlanetTerrain terrain)
    {
        _target = terrain.GetSurface(_radial).Position;
        _terrain = terrain;
    }

    public void Reset()
    {
        _radial = _initialRadial;
        _north = Vector3.Normalize(Vector3.UnitY - _radial * _radial.Y);
        _target = _terrain.GetSurface(_radial).Position;
        Distance = _desiredDistance = OrbitDistance;
    }

    public void Zoom(float steps)
    {
        _desiredDistance = Math.Clamp(_desiredDistance * MathF.Pow(0.80f, steps), MinimumDistance, MaximumDistance);
    }

    public void Update(float deltaTime)
    {
        Distance = float.Lerp(Distance, _desiredDistance, 1 - MathF.Exp(-12 * deltaTime));

        if (MathF.Abs(Distance - _desiredDistance) < 0.001f)
        {
            Distance = _desiredDistance;
        }
    }

    public void Orbit(float yaw, float pitch)
    {
        _radial = Vector3.Transform(_radial, Quaternion.CreateFromAxisAngle(_north, yaw));
        Vector3 east = Vector3.Normalize(Vector3.Cross(_north, _radial));
        var vertical = Quaternion.CreateFromAxisAngle(-east, pitch);
        _radial = Vector3.Normalize(Vector3.Transform(_radial, vertical));

        // Carry the local up direction along with the camera across faces and poles.
        _north = Vector3.Normalize(Vector3.Cross(_radial, east));
        _target = _terrain.GetSurface(_radial).Position;
    }

    public void Focus(Vector3 point)
    {
        Vector3 radial = Vector3.Normalize(point);
        Vector3 axis = Vector3.Cross(_radial, radial);
        float sine = axis.Length();
        float cosine = Vector3.Dot(_radial, radial);
        if (sine > 1e-6f)
        {
            var rotation = Quaternion.CreateFromAxisAngle(axis / sine, MathF.Atan2(sine, cosine));
            _north = Vector3.Transform(_north, rotation);
        }

        // At the antipode the previous north is also perpendicular to the new radial.
        _north = Vector3.Normalize(_north - radial * Vector3.Dot(_north, radial));
        _radial = radial;
        _target = point;
    }

    public PlanetView CreateView(float aspect)
    {
        float blend = Math.Clamp(MathF.Log(34f / Distance) / MathF.Log(34f / MinimumDistance), 0, 1);
        float tilt = (66f * MathF.PI / 180f) * blend * blend * (3 - 2 * blend);
        var (sine, cosine) = MathF.SinCos(tilt);
        Vector3 position = _target + (_radial * cosine - _north * sine) * Distance;
        Vector3 up = _north * cosine + _radial * sine;

        float radius = position.Length();
        float surfaceRadius = tilt == 0 ? _target.Length() : _terrain.GetSurface(position / radius).Position.Length();
        float minimumRadius = surfaceRadius + SurfaceClearance;
        if (radius < minimumRadius)
        {
            position *= minimumRadius / radius;
            radius = minimumRadius;
        }

        Altitude = radius - surfaceRadius;
        float near = Math.Clamp(Distance * 0.02f, 0.04f, 2f);
        return PlanetView.Create(position, _target, up, aspect, near);
    }
}
