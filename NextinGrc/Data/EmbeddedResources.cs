namespace NextinGrc;

/// <summary>Reads text files that were compiled into the assembly.</summary>
public static class EmbeddedResources
{
    public static string ReadText(string logicalName)
    {
        using var stream = typeof(EmbeddedResources).Assembly.GetManifestResourceStream(logicalName)
            ?? throw new InvalidOperationException($"Embedded resource '{logicalName}' was not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
