namespace Dalan.Sites.Downloads;

/// <summary>
/// AGT-40: the folders of the two download doors. The old one (<see cref="SitesOptions.AgentFolder"/>) is what every
/// installed 2.x reads; the one next to it, "-v3", is for dalan 3 and newer. deploy/agent-deploy.sh fills them (DEL-25).
/// </summary>
internal static class AgentDoors
{
    public static string Old(SitesOptions options) => Path.Combine(AppContext.BaseDirectory, options.AgentFolder);

    /// <summary>
    /// The v3 folder, or the old one while v3 is empty: the program's strict check (AGT-26) then reads a signed release that is
    /// not newer, "up to date". A 404 or an empty answer would be an error for it, and the server cannot sign.
    /// </summary>
    public static string V3(SitesOptions options) => IsV3Open(options) ? V3Folder(options) : Old(options);

    public static bool IsV3Open(SitesOptions options) => File.Exists(Path.Combine(V3Folder(options), "manifest.json"));

    private static string V3Folder(SitesOptions options) => Path.TrimEndingDirectorySeparator(Old(options)) + "-v3";
}
