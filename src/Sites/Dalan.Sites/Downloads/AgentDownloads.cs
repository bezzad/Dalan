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
    /// (Raspberry Pi, AGT-18) too.
    /// </summary>
    internal static readonly string[] Files = ["dalan-linux-x64", "dalan-linux-arm64", "dalan-macos-arm64", "dalan-macos-x64", "dalan-windows-x64.exe"];

    /// <summary>AGT-18: Docker names the CPU "amd64"; the agent in a container takes the same file.</summary>
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.Ordinal) { ["dalan-linux-amd64"] = "dalan-linux-x64" };

    public static void MapAgentDownloads(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/install.sh", (IConfiguration configuration) => Script("install.sh", configuration, "text/x-shellscript"));
        endpoints.MapGet("/install.ps1", (IConfiguration configuration) => Script("install.ps1", configuration, "text/plain"));
        // AGT-18: the agent in a container: docker build -t dalan <site>/agent.Dockerfile
        endpoints.MapGet("/agent.Dockerfile", (IConfiguration configuration) => Script("agent.Dockerfile", configuration, "text/plain"));

        endpoints.MapGet("/downloads/{file}", (string file, IOptionsMonitor<SitesOptions> options) =>
        {
            file = Aliases.GetValueOrDefault(file, file);
            var path = Path.Combine(AppContext.BaseDirectory, options.CurrentValue.AgentFolder, file);
            return Files.Contains(file) && File.Exists(path)
                ? Results.File(path, "application/octet-stream", file)
                : SitesJson.Error(StatusCodes.Status404NotFound, "file_not_found", "There is no such agent file on this server.");
        });
    }

    /// <summary>The script with this server's own address in it.</summary>
    private static IResult Script(string name, IConfiguration configuration, string contentType)
    {
        using var stream = typeof(AgentDownloads).Assembly.GetManifestResourceStream($"Dalan.Sites.Downloads.{name}")
            ?? throw new InvalidOperationException($"{name} is not embedded");
        using var reader = new StreamReader(stream);
        var siteUrl = (configuration["Admin:SiteUrl"] ?? "").TrimEnd('/');
        return Results.Text(reader.ReadToEnd().Replace("__DALAN_URL__", siteUrl, StringComparison.Ordinal), contentType + "; charset=utf-8");
    }
}
