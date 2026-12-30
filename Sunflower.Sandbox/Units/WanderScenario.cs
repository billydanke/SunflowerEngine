using System.Collections.Immutable;
using System.Numerics;
using Sunflower.Planets;
using Sunflower.Simulation;

namespace Sunflower.Sandbox.Units;

/// <summary>Groups of units that keep crossing their planets, for benchmarks and demos.</summary>
internal sealed class WanderScenario
{
    public const int GroupSize = 100;
    private const int OrdersPerGroup = 4;
    private readonly MoveUnits[] _orders;
    private readonly int[] _players;
    private int _next;

    /// <summary>Spawns the units into the world. The same arguments always give the same units and orders.</summary>
    public WanderScenario(World world, int unitCount, int seed, int players = 4, float speed = 4, float spacing = 0.9f)
    {
        var planets = world.Resource<PlanetSystem>().Planets;
        var random = new Random(seed);
        int groups = (unitCount + GroupSize - 1) / GroupSize;
        _orders = new MoveUnits[groups * OrdersPerGroup];
        _players = new int[groups];
        for (int group = 0; group < groups; group++)
        {
            int planet = group % planets.Length;
            int player = _players[group] = group / planets.Length % players;
            Vector3 center = RandomDirection(random);
            float spread = spacing * MathF.Sqrt(GroupSize) / planets[planet].Terrain.Radius;
            var units = ImmutableArray.CreateBuilder<Entity>();
            for (int i = 0; i < Math.Min(GroupSize, unitCount - group * GroupSize); i++)
            {
                units.Add(UnitWorld.Spawn(world, player, planet, center + RandomDirection(random) * spread, speed));
            }

            var members = units.ToImmutable();
            for (int i = 0; i < OrdersPerGroup; i++)
            {
                _orders[i * groups + group] = new MoveUnits(members, planet, RandomDirection(random), spacing);
            }
        }
    }

    /// <summary>Queues new destinations for the next few groups. The orders are made in advance, so this doesn't allocate.</summary>
    public void IssueOrders(GameSimulation simulation, int count)
    {
        for (int i = 0; i < count; i++)
        {
            simulation.Enqueue(_players[_next % _players.Length], _orders[_next]);
            _next = (_next + 1) % _orders.Length;
        }
    }

    private static Vector3 RandomDirection(Random random)
    {
        float y = 2 * random.NextSingle() - 1;
        var (sine, cosine) = MathF.SinCos(random.NextSingle() * MathF.Tau);
        float radius = MathF.Sqrt(1 - y * y);
        return new Vector3(radius * cosine, y, radius * sine);
    }
}
