using System.Globalization;
using Sunflower.Engine;
using Sunflower.Sandbox;
using Sunflower.Sandbox.Planet;
using Sunflower.Sandbox.Units;

try
{
    if (args is ["--benchmark"])
    {
        foreach (bool moving in new[] { false, true })
        {
            string label = FormattableString.Invariant($"{(moving ? "Moving" : "Static")} | {CubeSandbox.BenchmarkWidth}x{CubeSandbox.BenchmarkHeight} | {InstanceField.MaximumCount:N0} instances");
            var capture = new BenchmarkCapture(label);
            new CubeSandbox(capture, moving).Run(new ApplicationOptions("Sunflower Sandbox Benchmark") { VSync = false });
            if (!capture.Completed)
            {
                Console.Error.WriteLine("Benchmark stopped before sampling finished.");
                return 1;
            }
        }
    }
    else if (args is ["--benchmark-planet"])
    {
        foreach (bool surface in new[] { false, true })
        {
            string label = FormattableString.Invariant(
                $"{(surface ? "Surface" : "Orbit")} | {PlanetBenchmark.Width}x{PlanetBenchmark.Height}");
            var capture = new BenchmarkCapture(label);
            new PlanetBenchmark(capture, surface).Run(new ApplicationOptions("Sunflower Planet Benchmark")
            {
                Width = PlanetBenchmark.Width,
                Height = PlanetBenchmark.Height,
                VSync = false
            });
            if (!capture.Completed)
            {
                Console.Error.WriteLine("Benchmark stopped before sampling finished.");
                return 1;
            }
        }
    }
    else if (args is ["--benchmark-simulation"])
    {
        return SimulationBenchmark.Run();
    }
    else if (args is ["--simulation"])
    {
        new SimulationSandbox().Run(DemoOptions("Sunflower Sandbox | Simulation"));
    }
    else if (args is ["--planet"])
    {
        new PlanetSandbox().Run(DemoOptions("Sunflower Sandbox | Planet"));
    }
    else if (args is ["--system"])
    {
        new PlanetSandbox(Random.Shared.Next()).Run(DemoOptions("Sunflower Sandbox | Solar System"));
    }
    else if (args is ["--system", var seedText] &&
        int.TryParse(seedText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed))
    {
        new PlanetSandbox(seed).Run(DemoOptions("Sunflower Sandbox | Solar System"));
    }
    else if (args.Length == 0)
    {
        new CubeSandbox().Run(DemoOptions("Sunflower Sandbox"));
    }
    else
    {
        Console.Error.WriteLine("Usage: Sunflower.Sandbox [--planet | --system [seed] | --simulation | --benchmark | --benchmark-planet | --benchmark-simulation]");
        return 2;
    }
    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine(exception);
    return 1;
}

static ApplicationOptions DemoOptions(string title) => new(title)
{
#if DEBUG
    GraphicsDebugging = true
#endif
};
