using Sunflower.Simulation;

namespace Sunflower.Tests;

public class WorldTests
{
    [Fact]
    public void OldHandlesDoNotReachAReusedIndex()
    {
        var world = new World();
        var numbers = world.Register<int>();
        Entity old = world.Create();
        numbers.Set(old, 1);
        Assert.True(world.Destroy(old));
        Entity replacement = world.Create();
        numbers.Set(replacement, 2);

        Assert.Equal(old.Index, replacement.Index);
        Assert.False(world.IsAlive(old));
        Assert.False(world.Destroy(old));
        Assert.False(numbers.TryGet(old, out _));
        Assert.Throws<ArgumentException>(() => numbers.Get(old));
        Assert.Throws<ArgumentException>(() => numbers.Set(old, 3));
        Assert.Equal(2, numbers.Get(replacement));
        Assert.False(world.IsAlive(default));
    }

    [Fact]
    public void ComponentsStayWithTheirEntityAsOthersComeAndGo()
    {
        var world = new World();
        var numbers = world.Register<int>();
        var expected = new Dictionary<Entity, int>();
        var random = new Random(3);
        for (int i = 0; i < 5000; i++)
        {
            if (expected.Count > 0 && random.Next(5) < 2)
            {
                Entity removed = expected.Keys.ElementAt(random.Next(expected.Count));
                expected.Remove(removed);
                world.Destroy(removed);
            }
            else
            {
                Entity added = world.Create();
                numbers.Set(added, i);
                expected.Add(added, i);
            }
        }

        Assert.Equal(expected.Count, world.EntityCount);
        Assert.Equal(expected.Count, numbers.Count);
        Assert.All(expected, pair => Assert.Equal(pair.Value, numbers.Get(pair.Key)));
        for (int i = 0; i < numbers.Count; i++)
        {
            Assert.Equal(expected[numbers.Owners[i]], numbers.Values[i]);
        }
    }

    [Fact]
    public void ComponentsWithPaddingAreRejected() =>
        Assert.Throws<ArgumentException>(() => new World().Register<Padded>());

    [Fact]
    public void JobsCannotAddOrRemoveEntities()
    {
        using var jobs = new JobPool(2);
        var world = new World();
        Entity entity = world.Create();

        Assert.Throws<InvalidOperationException>(() => jobs.Run(new ActionJob((_, _) => world.Create()), 1));
        Assert.Throws<InvalidOperationException>(() => jobs.Run(new ActionJob((_, _) => world.Destroy(entity)), 1));
        Assert.True(world.IsAlive(entity));
    }

    private record struct Padded(byte Small, int Large);
}
