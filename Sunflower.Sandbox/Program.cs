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
    else if (args.Length == 0)
    {
        new CubeSandbox().Run("Sunflower Sandbox");
    }
    else
    {
        Console.Error.WriteLine("Usage: Sunflower.Sandbox [--planet | --benchmark]");
        return 2;
    }
    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine(exception);
    return 1;
}
