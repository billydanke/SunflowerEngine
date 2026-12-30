using System.Numerics;
using Sunflower.Planets;
using Sunflower.Simulation;

namespace Sunflower.Sandbox.Units;

/// <summary>Moves units over the terrain, straight to their destinations. Pathfinding and collisions will replace this.</summary>
internal sealed class MovementSystem : ISystem, IRangeJob
{
    private PlanetSystem _planets = null!;
    private ComponentStore<Movement> _movements = null!;
    private ComponentStore<Location> _locations = null!;
    private float _deltaTime;

    public void Update(TickContext context)
    {
        _planets = context.World.Resource<PlanetSystem>();
        _movements = context.World.Components<Movement>();
        _locations = context.World.Components<Location>();
        _deltaTime = context.DeltaTime;
        context.Jobs.Run(this, _movements.Count);
    }

    void IRangeJob.Execute(int start, int end)
    {
        var movements = _movements.Values;
        var owners = _movements.Owners;
        for (int i = start; i < end; i++)
        {
            ref Movement movement = ref movements[i];
            if (movement.Destination == Vector3.Zero) continue;

            ref Location location = ref _locations.Get(owners[i]);
            float radius = location.Position.Length();
            Vector3 direction = location.Position / radius;
            Vector3 heading = movement.Heading;
            if (SphereMath.Step(ref direction, movement.Destination, movement.Speed * _deltaTime / radius, ref heading))
            {
                movement.Destination = Vector3.Zero;
            }

            movement.Heading = heading;
            SurfacePoint ground = _planets.Planets[location.Planet].Terrain.GetSurface(direction);
            location.Position = ground.Position;
            location.Up = ground.Normal;
        }
    }
}

/// <summary>Removes units that have no health left.</summary>
internal sealed class DeathSystem : ISystem
{
    public void Update(TickContext context)
    {
        var health = context.World.Components<Health>();

        // Removal moves the last component into the gap, so go backwards to visit each one once.
        for (int i = health.Count - 1; i >= 0; i--)
        {
            if (health.Values[i].Current <= 0) context.World.Destroy(health.Owners[i]);
        }
    }
}

/// <summary>Counts nearby enemies. Stands in for targeting, which needs the same search.</summary>
internal sealed class AwarenessSystem : ISystem
{
    private const int MaximumNeighbors = 64;
    private readonly FillJob _fill = new();
    private readonly CountJob _count = new();

    public void Update(TickContext context)
    {
        World world = context.World;
        var grid = world.Resource<SpatialGrid>();
        _fill.Locations = world.Components<Location>();
        _fill.Items = grid.Begin(_fill.Locations.Count);
        context.Jobs.Run(_fill, _fill.Items.Length, batchSize: 1024);
        grid.Build(context.Jobs);

        _count.Grid = grid;
        _count.Locations = _fill.Locations;
        _count.Owners = world.Components<Owner>();
        _count.Awareness = world.Components<Awareness>();
        context.Jobs.Run(_count, _count.Awareness.Count, batchSize: 128);
    }

    private sealed class FillJob : IRangeJob
    {
        public ComponentStore<Location> Locations = null!;
        public Memory<GridItem> Items;

        public void Execute(int start, int end)
        {
            var items = Items.Span;
            var entities = Locations.Owners;
            var locations = Locations.Values;
            for (int i = start; i < end; i++)
            {
                items[i] = new GridItem(entities[i], locations[i].Planet, locations[i].Position);
            }
        }
    }

    private sealed class CountJob : IRangeJob
    {
        public SpatialGrid Grid = null!;
        public ComponentStore<Location> Locations = null!;
        public ComponentStore<Owner> Owners = null!;
        public ComponentStore<Awareness> Awareness = null!;

        public void Execute(int start, int end)
        {
            Span<GridItem> neighbors = stackalloc GridItem[MaximumNeighbors];
            var entities = Awareness.Owners;
            var values = Awareness.Values;
            for (int i = start; i < end; i++)
            {
                Location location = Locations.Get(entities[i]);
                int player = Owners.Get(entities[i]).Player;
                int found = Grid.Query(location.Planet, location.Position, UnitWorld.SightRange, neighbors);
                int enemies = 0;
                foreach (ref readonly var neighbor in neighbors[..found])
                {
                    if (Owners.Get(neighbor.Entity).Player != player) enemies++;
                }

                values[i].Enemies = enemies;
            }
        }
    }
}
