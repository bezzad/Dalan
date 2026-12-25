using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Dalan.Sites.Downloads;

/// <summary>
/// AGT-10: the one-line install. The agent files come from Dalan itself (from the folder <see cref="SitesOptions.AgentFolder"/>,
/// which the deploy fills), so a user with no international internet can install it.
/// </summary>
internal static class AgentDownloads
{
    /// <summary>
    /// The only files served. Each build makes the Linux x64 one; a CI run by hand makes the others (DEL-08), ARM64 Linux
    /// (Raspberry Pi, AGT-18) and Windows on ARM (DEL-12) too. SITE-44: the signed manifest (DEL-11), for the update (AGT-26).
    /// </summary>
    internal static readonly string[] Files = ["dalan-linux-x64", "dalan-linux-arm64", "dalan-macos-arm64", "dalan-macos-x64", "dalan-windows-x64.exe",
        "dalan-windows-arm64.exe", "manifest.json", "manifest.sig"];

    /// <summary>AGT-18: Docker names the CPU "amd64"; the agent in a container takes the same file.</summary>
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.Ordinal) { ["dalan-linux-amd64"] = "dalan-linux-x64" };

    /// <summary>The scripts by path, with their content types.</summary>
    private static readonly Dictionary<string, (string Name, string ContentType)> Scripts = new(StringComparer.Ordinal)
    {
        ["/install.sh"] = ("install.sh", "text/x-shellscript"),
        ["/install.ps1"] = ("install.ps1", "text/plain"),
        // AGT-18: the agent in a container: docker build -t dalan <site>/agent.Dockerfile
        ["/agent.Dockerfile"] = ("agent.Dockerfile", "text/plain"),
    };

    /// <summary>AGT-40: the second door, for dalan 3 and newer.</summary>
    private const string V3Path = "/downloads/v3";

    public static void MapAgentDownloads(this IEndpointRouteBuilder endpoints)
    {
        foreach (var (path, (name, contentType)) in Scripts)
            endpoints.MapGet(path, (IConfiguration configuration, IOptionsMonitor<SitesOptions> options) =>
                Script(name, configuration["Admin:SiteUrl"] ?? "", options.CurrentValue, contentType));
        endpoints.MapGet("/downloads/{file}", (string file, IOptionsMonitor<SitesOptions> options) => Download(file, AgentDoors.Old(options.CurrentValue)));
        endpoints.MapGet(V3Path + "/{file}", (string file, IOptionsMonitor<SitesOptions> options) => Download(file, AgentDoors.V3(options.CurrentValue)));
    }

    /// <summary>
    /// AGT-29: the same files on the root host of the sites domain (the demo host), with its own address in the scripts,
    /// so the first install needs only the sites domain. Null when the path is not one of them.
    /// </summary>
    internal static IResult? OnSitesRoot(PathString path, SitesOptions options)
    {
        if (path.Value is { } value && Scripts.TryGetValue(value, out var script))
            return Script(script.Name, $"{options.Scheme}://{options.DemoHost}", options, script.ContentType);
        if (FileIn(path, V3Path) is { } slim) return Download(slim, AgentDoors.V3(options));
        return FileIn(path, "/downloads") is { } file ? Download(file, AgentDoors.Old(options)) : null;
    }

    /// <summary>The file name of a path directly under a door's address; else null.</summary>
    private static string? FileIn(PathString path, string door) =>
        path.StartsWithSegments(door, out var rest) && rest.Value is ['/', .. var file] && !file.Contains('/', StringComparison.Ordinal) ? file : null;

    private static IResult Download(string file, string folder)
    {
        file = Aliases.GetValueOrDefault(file, file);
        var path = Path.Combine(folder, file);
        return Files.Contains(file) && File.Exists(path)
            ? Results.File(path, "application/octet-stream", file)
            : SitesJson.Error(StatusCodes.Status404NotFound, "file_not_found", "There is no such agent file on this server.");
    }

    /// <summary>The script with the address it downloads from, and the v3 door's when that is open (AGT-41; empty when not).</summary>
    private static IResult Script(string name, string url, SitesOptions options, string contentType)
    {
        using var stream = typeof(AgentDownloads).Assembly.GetManifestResourceStream($"Dalan.Sites.Downloads.{name}")
            ?? throw new InvalidOperationException($"{name} is not embedded");
        using var reader = new StreamReader(stream);
        url = url.TrimEnd('/');
        return Results.Text(reader.ReadToEnd()
            .Replace("__DALAN_V3__", AgentDoors.IsV3Open(options) ? url + V3Path : "", StringComparison.Ordinal)
            .Replace("__DALAN_URL__", url, StringComparison.Ordinal), contentType + "; charset=utf-8");
    }
}
