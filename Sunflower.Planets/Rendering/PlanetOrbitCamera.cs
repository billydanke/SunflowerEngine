using System.Numerics;
using Sunflower.Engine.Graphics;

namespace Sunflower.Planets.Rendering;

/// <summary>Distances are in world units. The defaults suit a planet with a radius of 64.</summary>
public sealed record PlanetCameraSettings
{
    public float MinimumDistance { get; init; } = 2.2f;
    public float MaximumDistance { get; init; } = 200;
    public float StartingDistance { get; init; } = 140;

    /// <summary>The view starts tilting toward the horizon when it gets closer than this.</summary>
    public float TiltDistance { get; init; } = 34;

    public float SurfaceClearance { get; init; } = 0.5f;
    public float FarPlane { get; init; } = 600;
    public float FieldOfView { get; init; } = 55 * MathF.PI / 180;
}

/// <summary>Orbits a planet at the origin and stays above its terrain. The game decides which input moves it.</summary>
public sealed class PlanetOrbitCamera
{
    private readonly PlanetCameraSettings _settings;
    private PlanetTerrain _terrain;
    private readonly Vector3 _initialRadial;
    private Vector3 _radial;
    private Vector3 _north;
    private Vector3 _target;
    private float _desiredDistance;

    /// <param name="initialRadial">Normalized direction from the planet's center to the starting view.</param>
    public PlanetOrbitCamera(PlanetTerrain terrain, Vector3 initialRadial, PlanetCameraSettings? settings = null)
    {
        _settings = settings ?? new PlanetCameraSettings();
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
        Distance = _desiredDistance = _settings.StartingDistance;
    }

    public void Zoom(float steps)
    {
        _desiredDistance = Math.Clamp(_desiredDistance * MathF.Pow(0.80f, steps), _settings.MinimumDistance, _settings.MaximumDistance);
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

    public Camera CreateView(float aspect)
    {
        float blend = Math.Clamp(MathF.Log(_settings.TiltDistance / Distance) / MathF.Log(_settings.TiltDistance / _settings.MinimumDistance), 0, 1);
        float tilt = (66f * MathF.PI / 180f) * blend * blend * (3 - 2 * blend);
        var (sine, cosine) = MathF.SinCos(tilt);
        Vector3 position = _target + (_radial * cosine - _north * sine) * Distance;
        Vector3 up = _north * cosine + _radial * sine;

        float radius = position.Length();
        float surfaceRadius = _terrain.GetSurface(position / radius).Position.Length();
        float minimumRadius = surfaceRadius + _settings.SurfaceClearance;
        if (radius < minimumRadius)
        {
            position *= minimumRadius / radius;
            radius = minimumRadius;
        }

        Altitude = radius - surfaceRadius;
        float near = Math.Clamp(Distance * 0.02f, 0.04f, 2f);
        return Camera.CreatePerspective(position, _target, up, _settings.FieldOfView, aspect, near, _settings.FarPlane);
    }
}
