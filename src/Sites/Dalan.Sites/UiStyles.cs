namespace Dalan.Sites;

/// <summary>CLI-175: styles available on a standalone site host without an external stylesheet request.</summary>
internal static class UiStyles
{
    internal static readonly string Tokens = Read("tokens.css");
    internal static readonly string Controls = Read("controls.css");
    internal static readonly string NotFound = Read("not-found.css");

    private static string Read(string name)
    {
        using var stream = typeof(UiStyles).Assembly.GetManifestResourceStream("Dalan.Sites.Ui." + name)
            ?? throw new InvalidOperationException($"Missing UI resource {name}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
