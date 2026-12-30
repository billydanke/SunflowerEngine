using System.Numerics;
using Sunflower.Planets;
using Sunflower.Sandbox.Units;
using Sunflower.Simulation;
namespace Sunflower.Tests;

public class UnitTests
{
    private readonly World _world = UnitWorld.Create(TestPlanets.Flat(50), TestPlanets.Flat(80));

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(0.3, -0.5, 0.8)]
    [InlineData(-1, 0, 0)]
    public void UnitsTravelTheShortestArcAndStop(float x, float y, float z)
    {
        Vector3 destination = Vector3.Normalize(new Vector3(x, y, z));
        Entity unit = UnitWorld.Spawn(_world, 0, 0, Vector3.UnitX, speed: 10);
        using var jobs = new JobPool(1);
        var simulation = new GameSimulation(_world, jobs, UnitWorld.CreateSystems());
        simulation.Enqueue(0, new MoveUnits([unit], 0, destination, 1));
        float distance = 50 * MathF.Acos(Math.Clamp(destination.X, -1, 1));
        int expectedTicks = (int)MathF.Ceiling(distance);

        int ticks = 0;
        do
        {
            Vector3 before = _world.Components<Location>().Get(unit).Position;
            simulation.Advance();
            ticks++;
            Vector3 after = _world.Components<Location>().Get(unit).Position;
            Assert.Equal(50, after.Length(), 0.005f);
            Assert.InRange(Vector3.Distance(before, after), 0, 1.001f);
            Assert.Equal(1, _world.Components<Movement>().Get(unit).Heading.Length(), 0.001f);
        }
        while (_world.Components<Movement>().Get(unit).Destination != Vector3.Zero && ticks < 1000);

        Assert.InRange(ticks, expectedTicks - 1, expectedTicks + 1);
        Assert.True(Vector3.Distance(destination * 50, _world.Components<Location>().Get(unit).Position) < 0.005f);
    }

    [Fact]
    public void OrdersIgnoreUnitsThePlayerCannotMove()
    {
        Entity mine = UnitWorld.Spawn(_world, 0, 0, Vector3.UnitX, 1);
        Entity theirs = UnitWorld.Spawn(_world, 1, 0, Vector3.UnitX, 1);
        Entity elsewhere = UnitWorld.Spawn(_world, 0, 1, Vector3.UnitX, 1);
        Entity dead = UnitWorld.Spawn(_world, 0, 0, Vector3.UnitX, 1);
        _world.Destroy(dead);

        new MoveUnits([dead, theirs, elsewhere, mine], 0, Vector3.UnitY, 1).Execute(_world, player: 0);
        new MoveUnits([elsewhere], 9, Vector3.UnitY, 1).Execute(_world, player: 0);
        new MoveUnits([elsewhere], 1, new Vector3(float.NaN), 1).Execute(_world, player: 0);

        var movements = _world.Components<Movement>();
        Assert.NotEqual(Vector3.Zero, movements.Get(mine).Destination);
        Assert.Equal(Vector3.Zero, movements.Get(theirs).Destination);
        Assert.Equal(Vector3.Zero, movements.Get(elsewhere).Destination);
    }

    [Fact]
    public void SnapshotsKeepThePreviousStateOfSurvivingUnits()
    {
        Entity doomed = UnitWorld.Spawn(_world, 0, 0, Vector3.UnitY, 10);
        Entity moving = UnitWorld.Spawn(_world, 0, 0, Vector3.UnitX, 10);
        using var jobs = new JobPool(1);
        var simulation = new GameSimulation(_world, jobs, UnitWorld.CreateSystems());
        var publisher = new UnitSnapshotPublisher();
        publisher.Publish(simulation);
        simulation.Enqueue(0, new MoveUnits([moving], 0, Vector3.UnitZ, 1));
        simulation.Enqueue(0, new SelfDestruct([doomed]));
        simulation.Advance();
        Entity replacement = UnitWorld.Spawn(_world, 0, 0, -Vector3.UnitY, 10);
        publisher.Publish(simulation);

        UnitSnapshot snapshot = publisher.Read();
        Assert.Equal((1, 2), (snapshot.Tick, snapshot.Units.Length));
        UnitState first = snapshot.Units[0];
        Assert.Equal(moving, first.Entity);
        Assert.True(Vector3.Distance(new Vector3(50, 0, 0), first.PreviousPosition) < 0.005f);
        Assert.Equal(1, Vector3.Distance(first.PreviousPosition, first.Position), 0.005f);

        // This unit reuses the index of the destroyed one and must not blend from its position.
        UnitState second = snapshot.Units[1];
        Assert.Equal((replacement, doomed.Index), (second.Entity, second.Entity.Index));
        Assert.Equal(second.Position, second.PreviousPosition);
    }

    [Fact]
    public void UnitsFollowTheTerrain()
    {
        PlanetBody planet = TestPlanets.Hilly(50);
        World world = UnitWorld.Create(planet);
        Entity unit = UnitWorld.Spawn(world, 0, 0, Vector3.UnitX, speed: 10);
        using var jobs = new JobPool(1);
        var simulation = new GameSimulation(world, jobs, UnitWorld.CreateSystems());
        simulation.Enqueue(0, new MoveUnits([unit], 0, Vector3.UnitY, 1));
        var heights = new List<float>();
        for (int i = 0; i < 60; i++)
        {
            simulation.Advance();
            Location location = world.Components<Location>().Get(unit);
            Assert.True(planet.Terrain.TryPick(location.Position * 2, -Vector3.Normalize(location.Position), out var ground));
            Assert.True(Vector3.Distance(ground.Position, location.Position) < 0.001f);
            Assert.True(Vector3.Dot(ground.Normal, location.Up) > 0.99f);
            heights.Add(location.Position.Length());
        }

        Assert.True(heights.Max() - heights.Min() > 1);
    }

    [Fact]
    public void UnitsNoticeNearbyEnemiesOnly()
    {
        Vector3 near = new(1, UnitWorld.SightRange * 0.8f / 50, 0);
        Vector3 far = new(1, UnitWorld.SightRange * 1.3f / 50, 0);
        Entity unit = UnitWorld.Spawn(_world, 0, 0, Vector3.UnitX, 1);
        UnitWorld.Spawn(_world, 0, 0, near, 1);
        UnitWorld.Spawn(_world, 1, 0, far, 1);
        UnitWorld.Spawn(_world, 1, 1, Vector3.UnitX, 1);
        using var jobs = new JobPool(1);
        var simulation = new GameSimulation(_world, jobs, UnitWorld.CreateSystems());
        simulation.Advance();
        Assert.Equal(0, _world.Components<Awareness>().Get(unit).Enemies);

        UnitWorld.Spawn(_world, 1, 0, near, 1);
        simulation.Advance();
        Assert.Equal(1, _world.Components<Awareness>().Get(unit).Enemies);
    }
}
