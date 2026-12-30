using System.Numerics;

namespace Sunflower.Engine.Graphics;

public readonly record struct Ray(Vector3 Origin, Vector3 Direction);

/// <summary>An immutable view of the scene. Controllers create a new one whenever the view changes.</summary>
public sealed class Camera
{
    private readonly Vector2 _halfSize;
    private readonly Vector2 _offset;
    private readonly float _nearPlane;
    private readonly bool _orthographic;

    private Camera(Vector3 position, Vector3 target, Vector3 up, Matrix4x4 projection, Vector2 halfSize, Vector2 offset, float nearPlane, bool orthographic)
    {
        Position = position;
        Forward = Vector3.Normalize(target - position);
        Right = Vector3.Normalize(Vector3.Cross(Forward, up));
        Up = Vector3.Cross(Right, Forward);
        View = Matrix4x4.CreateLookAt(position, target, up);
        Projection = projection;
        ViewProjection = View * projection;
        if (!Matrix4x4.Invert(ViewProjection, out var inverse)) throw new ArgumentException("The camera needs an invertible view and projection.");

        InverseViewProjection = inverse;
        Frustum = new Frustum(ViewProjection);
        _halfSize = halfSize;
        _offset = offset;
        _nearPlane = nearPlane;
        _orthographic = orthographic;
    }

    public Vector3 Position { get; }
    public Vector3 Forward { get; }
    public Vector3 Right { get; }
    public Vector3 Up { get; }
    public Matrix4x4 View { get; }
    public Matrix4x4 Projection { get; }
    public Matrix4x4 ViewProjection { get; }
    public Matrix4x4 InverseViewProjection { get; }
    public Frustum Frustum { get; }

    /// <param name="fieldOfView">Vertical field of view in radians.</param>
    public static Camera CreatePerspective(Vector3 position, Vector3 target, Vector3 up, float fieldOfView, float aspect, float nearPlane, float farPlane)
    {
        float halfHeight = MathF.Tan(fieldOfView / 2);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(fieldOfView, aspect, nearPlane, farPlane);
        return new Camera(position, target, up, projection, new Vector2(halfHeight * aspect, halfHeight), Vector2.Zero, nearPlane, orthographic: false);
    }

    /// <param name="offset">Moves the image across the viewport, in normalized device coordinates.</param>
    public static Camera CreateOrthographic(Vector3 position, Vector3 target, Vector3 up, float width, float height, float nearPlane, float farPlane, Vector2 offset = default)
    {
        var projection = Matrix4x4.CreateOrthographic(width, height, nearPlane, farPlane) * Matrix4x4.CreateTranslation(offset.X, offset.Y, 0);
        return new Camera(position, target, up, projection, new Vector2(width, height) / 2, offset, nearPlane, orthographic: true);
    }

    /// <summary>Returns the world-space ray through a point in normalized device coordinates, from -1 to 1 with Y up.</summary>
    public Ray GetRay(Vector2 point)
    {
        Vector2 lateral = (point - _offset) * _halfSize;
        Vector3 across = Right * lateral.X + Up * lateral.Y;
        return _orthographic
            ? new Ray(Position + Forward * _nearPlane + across, Forward)
            : new Ray(Position, Vector3.Normalize(Forward + across));
    }
}
