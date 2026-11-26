using Sunflower.Sandbox;

try
{
    new CubeSandbox().Run("Sunflower Sandbox");
    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine(exception);
    return 1;
}
