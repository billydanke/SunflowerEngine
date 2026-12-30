using System.Diagnostics;
using System.Globalization;
using Sunflower.Planets;
using Sunflower.Sandbox.Planet;
using Sunflower.Simulation;

namespace Sunflower.Sandbox.Units;

/// <summary>Times simulation ticks without opening a window.</summary>
internal static class SimulationBenchmark
{
    private const int WarmupTicks = 50;
    private const int MeasuredTicks = 100;
    private const int PlanetCount = 4;
    private const float PlanetRadius = 200;

    public static int Run()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

#if DEBUG
        Console.WriteLine("This is a Debug build. Use -c Release for meaningful times.");
#endif

        int processors = Environment.ProcessorCount;
        int[] threadCounts = [.. new[] { 1, 2, 4, 8, Math.Max(1, processors - 1) }.Where(count => count <= processors).Distinct().Order()];
        Console.WriteLine($"{processors} logical processors | {PlanetCount} planets | {MeasuredTicks} ticks per case");
        Console.WriteLine($"{"Units",8} {"Threads",8} {"Median ms",10} {"P95 ms",8} {"Max ms",8} {"Bytes/tick",11}  Checksum");

        // Terrain is immutable, so every case can share it.
        PlanetBody[] planets = [.. Enumerable.Range(0, PlanetCount).Select(i => new PlanetBody(
            new PlanetTerrain(new PlanetSurface(PlanetSettings.Default with { Seed = i }), PlanetRadius), new Orbit(500 * (i + 1), 600, 0)))];

        bool matching = true;
        foreach (int units in new[] { 10_000, 50_000, 100_000 })
        {
            ulong? expected = null;
            foreach (int threads in threadCounts)
            {
                ulong checksum = Measure(planets, units, threads);
                expected ??= checksum;
                matching &= checksum == expected;
            }
        }

        Console.WriteLine(matching ? "Checksums match for every thread count." : "Checksums differ between thread counts.");
        return matching ? 0 : 1;
    }

    private static ulong Measure(PlanetBody[] planets, int units, int threads)
    {
        using var jobs = new JobPool(threads);
        World world = UnitWorld.Create(planets);
        var simulation = new GameSimulation(world, jobs, UnitWorld.CreateSystems());
        var scenario = new WanderScenario(world, units, seed: 1);
        var publisher = new UnitSnapshotPublisher();

        // Every unit gets a destination up front. Afterwards 1% of the groups change course each tick.
        int groups = units / WanderScenario.GroupSize;
        scenario.IssueOrders(simulation, groups);
        for (int i = 0; i < WarmupTicks; i++)
        {
            RunTick();
        }

        var times = new double[MeasuredTicks];
        long allocated = GC.GetTotalAllocatedBytes(precise: true);
        for (int i = 0; i < MeasuredTicks; i++)
        {
            long started = Stopwatch.GetTimestamp();
            RunTick();
            times[i] = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        }

        allocated = GC.GetTotalAllocatedBytes(precise: true) - allocated;
        Array.Sort(times);
        ulong checksum = simulation.ComputeChecksum();
        Console.WriteLine($"{units,8:N0} {threads,8} {times[MeasuredTicks / 2],10:F3} {times[MeasuredTicks * 95 / 100],8:F3} {times[^1],8:F3} {allocated / (double)MeasuredTicks,11:F1}  {checksum:X16}");
        return checksum;

        void RunTick()
        {
            scenario.IssueOrders(simulation, groups / 100);
            simulation.Advance();
            publisher.Publish(simulation);
        }
    }
}
