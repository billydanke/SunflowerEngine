using System.Diagnostics;
using System.Globalization;
using Sunflower.Simulation;
using Sunflower.Simulation.Units;

const int warmupTicks = 200;
const int measuredTicks = 600;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

#if DEBUG
Console.WriteLine("This is a Debug build. Use -c Release for meaningful times.");
#endif

int processors = Environment.ProcessorCount;
int[] threadCounts = [.. new[] { 1, 2, 4, 8, Math.Max(1, processors - 1) }.Where(count => count <= processors).Distinct().Order()];
Console.WriteLine($"{processors} logical processors | 4 planets | {measuredTicks} ticks per case");
Console.WriteLine($"{"Units",8} {"Threads",8} {"Median ms",10} {"P95 ms",8} {"Max ms",8} {"Bytes/tick",11}  Checksum");

bool matching = true;
foreach (int units in new[] { 10_000, 50_000, 100_000 })
{
    ulong? expected = null;
    foreach (int threads in threadCounts)
    {
        ulong checksum = Measure(units, threads);
        expected ??= checksum;
        matching &= checksum == expected;
    }
}

Console.WriteLine(matching ? "Checksums match for every thread count." : "Checksums differ between thread counts.");
return matching ? 0 : 1;

static ulong Measure(int units, int threads)
{
    using var jobs = new JobPool(threads);
    PlanetBody body = new(200);
    World world = UnitWorld.Create(body, body, body, body);
    var simulation = new GameSimulation(world, jobs, UnitWorld.CreateSystems());
    var scenario = new WanderScenario(world, units, seed: 1);
    var publisher = new UnitSnapshotPublisher();

    // Every unit gets a destination up front. Afterwards 1% of the groups change course each tick.
    int groups = units / WanderScenario.GroupSize;
    scenario.IssueOrders(simulation, groups);
    for (int i = 0; i < warmupTicks; i++)
    {
        RunTick();
    }

    var times = new double[measuredTicks];
    long allocated = GC.GetTotalAllocatedBytes(precise: true);
    for (int i = 0; i < measuredTicks; i++)
    {
        long started = Stopwatch.GetTimestamp();
        RunTick();
        times[i] = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
    }

    allocated = GC.GetTotalAllocatedBytes(precise: true) - allocated;
    Array.Sort(times);
    ulong checksum = simulation.ComputeChecksum();
    Console.WriteLine($"{units,8:N0} {threads,8} {times[measuredTicks / 2],10:F3} {times[measuredTicks * 95 / 100],8:F3} {times[^1],8:F3} {allocated / (double)measuredTicks,11:F1}  {checksum:X16}");
    return checksum;

    void RunTick()
    {
        scenario.IssueOrders(simulation, groups / 100);
        simulation.Advance();
        publisher.Publish(simulation);
    }
}
