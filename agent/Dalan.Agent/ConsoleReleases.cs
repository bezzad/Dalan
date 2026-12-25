using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Text.RegularExpressions;

namespace Dalan.Agent;

/// <summary>AGT-42 to AGT-44: <c>console_outside_options</c> of the config file; the times are seconds. Where the console's releases are,
/// the pause between two looks there, the time for one download, for <c>console version</c> and for its <c>ready</c>, the crashes
/// in short runs that are too many, the pause before a version that failed is tried again, and how often the setting and an idle
/// console are looked at.</summary>
public sealed record OutsideOptions(
    string Address = "https://github.com/bezzad/console/releases/", int RetryWait = 3600, int DownloadWait = 600, int VersionWait = 30,
    int ReadyWait = 60, int Crashes = 3, int FailedWait = 86400, int CheckWait = 30);

/// <summary>
/// AGT-42: the console from the releases of its own repository: a manifest signed with one of the console's two keys, then the file of
/// that very release with the manifest's SHA-256, which must say its version when it runs. Nothing unchecked stays. A request
/// names nobody: no token, no user, no computer.
/// </summary>
public sealed partial class ConsoleReleases(HttpClient web, string folder, OutsideOptions options, Action<string> say)
{
    private const int MaxManifest = 1024 * 1024;

    /// <summary>The console's public keys (ECDSA P-256), as in its own code and README: the one in use, and a spare whose private
    /// key is only offline.</summary>
    public static readonly IReadOnlyList<string> PublicKeys =
    [
        """
        -----BEGIN PUBLIC KEY-----
        MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEuNtHdeBHUM6DORZpW1b+EqKLQdto
        u3ZiJu1IFaTjQbkXYF682PXVbFX4MI+EHVoHKKwKvAzUoG3Rte7W+g522A==
        -----END PUBLIC KEY-----
        """,
        """
        -----BEGIN PUBLIC KEY-----
        MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEfax3WU7/gKJhInxOaXvSXLjNiKWa
        iUkjmMpPUSWxmGUZZ47w1D+C/rfLEVNOZYf1T1U5T/bLdby7PpTewbLHww==
        -----END PUBLIC KEY-----
        """,
    ];

    /// <summary>The console's own folder of versions, the one its launcher runs from (<c>current</c> names the version).</summary>
    public static string DefaultFolder => Path.Combine(Path.GetDirectoryName(Launcher.DefaultFolder)!, "console-versions");

    public static string FileName => OperatingSystem.IsWindows() ? "console.exe" : "console";

    public IReadOnlyList<string> Keys { get; init; } = PublicKeys;

    /// <summary>The name of this system's file in a release.</summary>
    public string Asset { get; init; } = "console" + Updater.FileFor(
        UpdateReports.Os, System.Runtime.InteropServices.RuntimeInformation.OSArchitecture)["dalan".Length..];

    /// <summary>What <c>&lt;file&gt; version</c> prints.</summary>
    public Func<string, CancellationToken, Task<string>> VersionOf { get; init; } = AskVersionAsync;

    /// <summary>A client for the releases, through the config file's proxy when it has one. Only https, or this computer.</summary>
    public static HttpClient Client(OutsideOptions options, AgentConfig config)
    {
        if (!Uri.TryCreate(options.Address, UriKind.Absolute, out var address)
            || !(address.Scheme == Uri.UriSchemeHttps || (address.Scheme == Uri.UriSchemeHttp && IPAddress.TryParse(address.Host, out var ip) && IPAddress.IsLoopback(ip))))
            throw new AgentStopException($"\"address\" of \"console_outside_options\" in the config file is not an https address: {options.Address}");
        var web = AgentProxy.Client(options.Address.TrimEnd('/') + "/", Timeout.InfiniteTimeSpan, config);
        web.MaxResponseContentBufferSize = MaxManifest;
        return web;
    }

    /// <summary>The version named by <c>current</c> whose file is there, or null.</summary>
    public static string? Installed(string folder)
    {
        var path = Path.Combine(folder, "current");
        var named = File.Exists(path) ? File.ReadAllText(path).Trim() : "";
        return named.Length > 0 && named == Launcher.Safe(named) && File.Exists(FileOf(folder, named)) ? named : null;
    }

    public static string FileOf(string folder, string version) => Path.Combine(folder, version, FileName);

    /// <summary>The version that is now checked, in the folder and named by <c>current</c>; null when the newest release is not
    /// newer than <paramref name="than"/>, or a check failed.</summary>
    public async Task<string?> FetchAsync(string than, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(options.DownloadWait));
        var manifest = await web.GetByteArrayAsync("latest/download/manifest.json", limit.Token);
        var signature = await web.GetByteArrayAsync("latest/download/manifest.sig", limit.Token);
        if (Keys.Select(key => ReleaseManifest.Verify(manifest, signature, key)).FirstOrDefault(found => found is not null) is not { Files: not null, Version: not null } release)
            return Refuse("the signature of its release is wrong");
        var version = release.Version;
        if (!Number().IsMatch(version)) return Refuse($"{version} is not a full release");
        if (!AgentVersion.IsOlder(than, version)) return Refuse($"the newest release, {version}, is not newer than {AgentVersion.Of(than)}");
        if (release.Contract != ConsoleProgram.Contract) return Refuse($"{version} speaks contract {release.Contract}, this dalan speaks {ConsoleProgram.Contract}");
        if (!release.Files.ContainsKey(Asset)) return Refuse($"release {version} has no {Asset}");

        var file = FileOf(folder, version);
        var part = file + ".download";
        var good = false;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        try
        {
            using (var response = await web.GetAsync($"download/v{version}/{Asset}", HttpCompletionOption.ResponseHeadersRead, limit.Token))
            {
                response.EnsureSuccessStatusCode();
                await using var to = File.Create(part);
                await response.Content.CopyToAsync(to, limit.Token);
            }

            if (!ReleaseManifest.Matches(release, Asset, part)) return Refuse($"the file of {version} is not the signed one");
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(part, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                    | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            File.Move(part, file, overwrite: true);
            var said = await SayVersionAsync(file, cancellationToken);
            if (said != $"console {version}") return Refuse($"the file of {version} does not run here (it said \"{said}\")");
            Launcher.MakeCurrent(folder, version);
            good = true;
            return version;
        }
        finally
        {
            if (!good) Delete(Path.GetDirectoryName(file)!);
        }
    }

    private string? Refuse(string why)
    {
        say($"No console from outside: {why}.");
        return null;
    }

    private async Task<string> SayVersionAsync(string file, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(options.VersionWait));
        try
        {
            return (await VersionOf(file, limit.Token)).Trim();
        }
        catch (Exception exception) when (exception is Win32Exception or IOException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return exception is OperationCanceledException ? "" : exception.Message;
        }
    }

    private static async Task<string> AskVersionAsync(string file, CancellationToken limit)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(file, ["version"])
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
            },
        };
        process.Start();
        process.StandardInput.Close();
        try
        {
            var said = await process.StandardOutput.ReadToEndAsync(limit);
            await process.WaitForExitAsync(limit);
            return said;
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }
    }

    private static void Delete(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A Windows file still in use: it is not current, so nothing runs it.
        }
    }

    [GeneratedRegex(@"\A\d{1,9}\.\d{1,9}\.\d{1,9}\z")]
    private static partial Regex Number();
}
