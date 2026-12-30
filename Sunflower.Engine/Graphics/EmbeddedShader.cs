using System.Reflection;

namespace Sunflower.Engine.Graphics;

public static class EmbeddedShader
{
    /// <summary>Reads shader source that was embedded in an assembly.</summary>
    /// <param name="name">The full resource name.</param>
    public static string Load(Assembly assembly, string name)
    {
        using var stream = assembly.GetManifestResourceStream(name) ??
            throw new InvalidOperationException($"{assembly.GetName().Name} has no embedded shader named {name}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
