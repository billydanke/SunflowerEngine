using System.Numerics;
using System.Reflection;
using Sunflower.Planets;

namespace Sunflower.Tests;

public class PlanetTests
{
    private readonly PlanetTerrain _hills = TestPlanets.CreateHills(50);

    [Fact]
    public void LookupsMatchTheTriangles()
    {
        var random = new Random(4);
        for (int i = 0; i < 2000; i++)
        {
            Vector3 direction = TestPlanets.RandomDirection(random);
            SurfacePoint surface = _hills.GetSurface(direction);
            Assert.True(_hills.TryPick(direction * 100, -direction, out var hit));
            Assert.True(Vector3.Distance(hit.Position, surface.Position) < 0.001f);

            // Near an edge the ray may report the neighboring triangle.
            Assert.True(Vector3.Dot(hit.Normal, surface.Normal) > 0.98f);
            Assert.True(Vector3.Dot(surface.Normal, direction) > 0.5f);
        }
    }

    [Fact]
    public void TerrainIsContinuousAcrossCubeEdgesAndCorners()
    {
        var random = new Random(5);
        Vector3[] seams = [new(1, 1, 1), new(-1, 1, -1), new(1, -1, 1), .. Enumerable.Range(0, 300).Select(_ =>
        {
            float along = 2 * random.NextSingle() - 1;
            float first = random.Next(2) * 2 - 1;
            float second = random.Next(2) * 2 - 1;
            return random.Next(3) switch
            {
                0 => new Vector3(first, second, along),
                1 => new Vector3(first, along, second),
                _ => new Vector3(along, first, second)
            };
        })];
        foreach (Vector3 seam in seams)
        {
            float height = _hills.GetSurface(seam).Position.Length();
            for (int i = 0; i < 8; i++)
            {
                Vector3 nearby = seam + TestPlanets.RandomDirection(random) * 0.0001f;
                Assert.Equal(height, _hills.GetSurface(nearby).Position.Length(), 0.01f);
            }
        }
    }

    [Fact]
    public void SlopeIsMeasuredFromTheHorizontal()
    {
        // Height rises evenly with the angle from the equator.
        const float rise = 0.5f;
        var cone = new PlanetTerrain(new TestPlanets.Heights(d => 100 * (MathF.Exp(rise * MathF.Asin(d.Y)) - 1)), 100);
        Assert.Equal(MathF.Atan(rise), cone.GetSurface(new Vector3(1, 0.3f, 0.2f)).Slope, 0.01f);
        Assert.Equal(0, TestPlanets.Flat(100).Terrain.GetSurface(new Vector3(1, 0.3f, 0.2f)).Slope, 0.01f);
    }

    [Fact]
    public void InvalidHeightsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new PlanetTerrain(new TestPlanets.Heights(_ => float.NaN), 10));
        Assert.Throws<ArgumentException>(() => new PlanetTerrain(new TestPlanets.Heights(_ => -10), 10));
    }

    [Fact]
    public void OrbitsRepeatWithoutDrifting()
    {
        var orbit = new Orbit(20, 60, 0);
        Assert.True(Vector3.Distance(new Vector3(0, 0, 20), orbit.GetPosition(15)) < 0.0001f);
        Assert.True(Vector3.Distance(orbit.GetPosition(15), orbit.GetPosition(15 + 60.0 * 1_000_000)) < 0.0001f);
        Assert.Equal(new Vector3(20, 0, 0), new Orbit(20, float.PositiveInfinity, 0).GetPosition(1e9));
    }

    /// <summary>A dedicated server uses the planet data without any graphics.</summary>
    [Fact]
    public void PlanetDataDoesNotUseGraphicsTypes()
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        Type[] data = [.. typeof(PlanetTerrain).Assembly.GetTypes().Where(type => type.Namespace == "Sunflower.Planets")];
        Assert.Contains(typeof(PlanetTerrain), data);
        foreach (Type type in data)
        {
            IEnumerable<Type?> used =
            [
                type.BaseType, .. type.GetInterfaces(), .. type.GetFields(all).Select(field => field.FieldType),
                .. type.GetMethods(all).Select(method => method.ReturnType),
                .. type.GetMembers(all).OfType<MethodBase>().SelectMany(method =>
                    method.GetParameters().Select(parameter => parameter.ParameterType)
                        .Concat(method.GetMethodBody()?.LocalVariables.Select(local => local.LocalType) ?? []))
            ];
            Assert.DoesNotContain(used.OfType<Type>(), IsGraphics);
        }

        static bool IsGraphics(Type type) =>
            type.FullName is string name && (name.StartsWith("Sunflower.Engine") || name.StartsWith("Sunflower.Planets.Rendering") || name.StartsWith("Silk")) ||
            type.GetElementType() is Type element && IsGraphics(element) || type.GetGenericArguments().Any(IsGraphics);
    }
}
