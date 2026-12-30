namespace Sunflower.Simulation.Tests;

internal sealed class ActionJob(Action<int, int> action) : IRangeJob
{
    public void Execute(int start, int end) => action(start, end);
}
