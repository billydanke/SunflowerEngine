namespace Sunflower.Sandbox;

internal static class EmbeddedShader
{
    public static string Load(string name)
    {
        using var stream = typeof(EmbeddedShader).Assembly.GetManifestResourceStream($"Sunflower.Sandbox.{name}") ?? throw new InvalidOperationException($"The embedded shader {name} is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
