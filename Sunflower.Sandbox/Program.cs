using System.Globalization;
using Sunflower.Sandbox;
using Sunflower.Sandbox.Planet;

try
{
    if (args is ["--benchmark"])
    {
        foreach (bool moving in new[] { false, true })
        {
            var capture = new BenchmarkCapture(moving);
            new CubeSandbox(capture).Run("Sunflower Sandbox Benchmark", vSync: false);
            if (!capture.Completed)
            {
                Console.Error.WriteLine("Benchmark stopped before sampling finished.");
                return 1;
            }
        }
    }
    else if (args is ["--planet"])
    {
        new PlanetSandbox().Run("Sunflower Sandbox | Planet");
    }
    else if (args is ["--system"])
    {
        new PlanetSandbox(Random.Shared.Next()).Run("Sunflower Sandbox | Solar System");
    }
    else if (args is ["--system", var seedText] &&
        int.TryParse(seedText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed))
    {
        new PlanetSandbox(seed).Run("Sunflower Sandbox | Solar System");
    }
    else if (args.Length == 0)
    {
        new CubeSandbox().Run("Sunflower Sandbox");
    }
    else
    {
        Console.Error.WriteLine("Usage: Sunflower.Sandbox [--planet | --system [seed] | --benchmark]");
        return 2;
    }
    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine(exception);
    return 1;
}
