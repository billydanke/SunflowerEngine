using System.Numerics;
using Sunflower.Engine.Graphics;

namespace Sunflower.Engine.Tests;

public class CameraTests
{
    private static readonly Camera Perspective = Camera.CreatePerspective(
        new Vector3(3, 4, 5), new Vector3(-2, 1, 0), Vector3.UnitY, MathF.PI / 3, 16f / 9, 0.5f, 100);

    private static readonly Camera Orthographic = Camera.CreateOrthographic(
        new Vector3(3, 4, 5), new Vector3(-2, 1, 0), Vector3.UnitY, 20, 10, 0.5f, 100, offset: new Vector2(0.3f, -0.1f));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-0.9, 0.7)]
    [InlineData(0.4, -1)]
    public void RaysPassThroughTheirScreenPoint(float x, float y)
    {
        foreach (Camera camera in new[] { Perspective, Orthographic })
        {
            Ray ray = camera.GetRay(new Vector2(x, y));
            Vector4 clip = Vector4.Transform(ray.Origin + ray.Direction * 20, camera.ViewProjection);
            Assert.Equal(x, clip.X / clip.W, 0.0005f);
            Assert.Equal(y, clip.Y / clip.W, 0.0005f);
            Assert.Equal(1, ray.Direction.Length(), 0.0001f);
        }
    }

    [Fact]
    public void FrustumMatchesTheProjectionForPoints()
    {
        var random = new Random(1);
        foreach (Camera camera in new[] { Perspective, Orthographic })
        {
            int visible = 0;
            for (int i = 0; i < 20_000; i++)
            {
                Vector3 point = 60 * new Vector3(random.NextSingle() - 0.5f, random.NextSingle() - 0.5f, random.NextSingle() - 0.5f);
                Vector4 clip = Vector4.Transform(point, camera.ViewProjection);
                float margin = MathF.Min(clip.W - MathF.Max(MathF.Abs(clip.X), MathF.Abs(clip.Y)), MathF.Min(clip.Z, clip.W - clip.Z));

                // Points on a plane can round either way.
                if (MathF.Abs(margin) < 0.001f) continue;

                Assert.Equal(margin > 0, camera.Frustum.Intersects(new BoundingSphere(point, 0)));
                if (margin > 0) visible++;
            }

            Assert.InRange(visible, 100, 19_900);
        }
    }

    [Fact]
    public void SpheresAreKeptUntilTheyFullyLeaveTheView()
    {
        var camera = Camera.CreateOrthographic(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY, 10, 10, 1, 50);

        Assert.True(camera.Frustum.Intersects(new BoundingSphere(new Vector3(6.9f, 0, -10), 2)));
        Assert.False(camera.Frustum.Intersects(new BoundingSphere(new Vector3(7.1f, 0, -10), 2)));
        Assert.True(camera.Frustum.Intersects(new BoundingSphere(new Vector3(0, 0, 0.9f), 2)));
        Assert.False(camera.Frustum.Intersects(new BoundingSphere(new Vector3(0, 0, 1.1f), 2)));
        Assert.False(camera.Frustum.Intersects(new BoundingSphere(new Vector3(0, 0, -52.1f), 2)));
    }

    [Fact]
    public void TransformedBoundsStillEncloseTheMesh()
    {
        Vertex[] vertices = [.. Enumerable.Range(0, 8).Select(i => new Vertex(new Vector3(i & 1, i >> 1 & 1, i >> 2) * 2 - Vector3.One, Vector3.UnitY))];
        var world = Matrix4x4.CreateScale(1, 5, 0.2f) * Matrix4x4.CreateFromYawPitchRoll(0.4f, 1.1f, 2) *
            Matrix4x4.CreateScale(3, 1, 1) * Matrix4x4.CreateTranslation(7, -3, 2);

        BoundingSphere bounds = BoundingSphere.FromVertices(vertices).Transform(world);

        Assert.All(vertices, vertex => Assert.True(
            Vector3.Distance(Vector3.Transform(vertex.Position, world), bounds.Center) <= bounds.Radius + 0.001f));
    }
}
