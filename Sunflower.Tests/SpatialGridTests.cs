using System.Numerics;
using Sunflower.Simulation;

namespace Sunflower.Tests;

public class SpatialGridTests
{
    [Theory]
    [InlineData(0.5f)]
    [InlineData(4)]
    [InlineData(500)]
    public void QueriesMatchCheckingEveryItem(float radius)
    {
        using var jobs = new JobPool(4);
        var random = new Random(6);
        var grid = new SpatialGrid(cellSize: 3);
        foreach (int count in new[] { 5000, 1, 0, 3000 })
        {
            GridItem[] items = [.. Enumerable.Range(0, count).Select(i => new GridItem(new Entity(i, 1), i % 2, TestPlanets.RandomDirection(random) * 40))];
            items.CopyTo(grid.Begin(count));
            grid.Build(jobs);

            var results = new GridItem[5000];
            for (int i = 0; i < 100; i++)
            {
                Vector3 center = TestPlanets.RandomDirection(random) * 40;
                int found = grid.Query(1, center, radius, results);
                var expected = items.Where(item => item.Space == 1 && Vector3.DistanceSquared(item.Position, center) <= radius * radius);
                Assert.Equal(expected.Select(item => item.Entity.Index), results.Take(found).Select(item => item.Entity.Index).Order());
            }
        }
    }

    [Fact]
    public void FullResultsStopTheSearch()
    {
        using var jobs = new JobPool(1);
        var grid = new SpatialGrid(1);
        grid.Begin(10).Span.Fill(new GridItem(new Entity(0, 1), 0, Vector3.Zero));
        grid.Build(jobs);
        Assert.Equal(4, grid.Query(0, Vector3.Zero, 1, new GridItem[4]));
        Assert.Equal(0, grid.Query(0, Vector3.Zero, 1, []));
    }
}
