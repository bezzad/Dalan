using System.Text.Json;
using Dalan.Sites.Downloads;

namespace Dalan.Sites.Tunnel;

/// <summary>
/// SITE-43: the agent's version against the signed release on this server (DEL-11) and <see cref="SitesOptions.AgentMinVersion"/>.
/// The agent shares no code with the server, so it has its own copy of the comparison.
/// </summary>
internal static class AgentReleases
{
    /// <summary>The first version with a download door of its own (AGT-40).</summary>
    private static readonly Version V3 = new(3, 0);

    /// <summary>The version the manifest of the agent's own door names (SITE-77), or null when there is no signed release.</summary>
    public static string? Latest(SitesOptions options, string agentVersion)
    {
        var path = Path.Combine(Parse(agentVersion) >= V3 ? AgentDoors.V3(options) : AgentDoors.Old(options), "manifest.json");
        try
        {
            using var manifest = JsonDocument.Parse(File.ReadAllBytes(path));
            return manifest.RootElement.TryGetProperty("version", out var version) ? version.GetString() : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>A build of no release ("0.1.0+abc") is never offered an update nor refused.</summary>
    public static bool IsBuild(string? version) => version?.Contains('+', StringComparison.Ordinal) == true;

    /// <summary>True when <paramref name="version"/> is older than <paramref name="other"/>; a version that is not x.y.z counts as oldest.</summary>
    public static bool IsOlder(string? version, string other) =>
        Parse(other) is { } b && (Parse(version) is not { } a || a < b);

    private static Version? Parse(string? text) => Version.TryParse(text, out var version) ? version : null;
}
