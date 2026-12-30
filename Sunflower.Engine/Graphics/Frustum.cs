using System.Numerics;

namespace Sunflower.Engine.Graphics;

/// <summary>The six inward-facing planes that enclose a camera's view.</summary>
public readonly struct Frustum
{
    private readonly Plane _left;
    private readonly Plane _right;
    private readonly Plane _bottom;
    private readonly Plane _top;
    private readonly Plane _near;
    private readonly Plane _far;

    /// <param name="viewProjection">A System.Numerics matrix with zero-to-one clip depth.</param>
    public Frustum(in Matrix4x4 viewProjection)
    {
        var m = viewProjection;
        var x = new Vector4(m.M11, m.M21, m.M31, m.M41);
        var y = new Vector4(m.M12, m.M22, m.M32, m.M42);
        var z = new Vector4(m.M13, m.M23, m.M33, m.M43);
        var w = new Vector4(m.M14, m.M24, m.M34, m.M44);

        _left = Plane.Normalize(new Plane(w + x));
        _right = Plane.Normalize(new Plane(w - x));
        _bottom = Plane.Normalize(new Plane(w + y));
        _top = Plane.Normalize(new Plane(w - y));
        _near = Plane.Normalize(new Plane(z));
        _far = Plane.Normalize(new Plane(w - z));
    }

    /// <summary>Returns false only when the sphere is entirely outside. Spheres near a corner may be kept.</summary>
    public bool Intersects(BoundingSphere sphere) =>
        Reaches(_left, sphere) && Reaches(_right, sphere) &&
        Reaches(_bottom, sphere) && Reaches(_top, sphere) &&
        Reaches(_near, sphere) && Reaches(_far, sphere);

    private static bool Reaches(Plane plane, BoundingSphere sphere) =>
        Plane.DotCoordinate(plane, sphere.Center) >= -sphere.Radius;
}
