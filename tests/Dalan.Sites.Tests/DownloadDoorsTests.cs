using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dalan.Agent;
using Dalan.Testing;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>AGT-40, AGT-41, SITE-77: the old download door never changes; the v3 door is a second one, and an empty one means "up to date".</summary>
public sealed class DownloadDoorsTests(PostgresServer postgres) : IDisposable
{
    private const string Linux = "dalan-linux-x64";
    private readonly string _root = Directory.CreateTempSubdirectory("dalan-doors").FullName;
    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly StringWriter _printed = new(System.Globalization.CultureInfo.InvariantCulture);

    private string Old => Path.Combine(_root, "agent");

    private string V3 => Path.Combine(_root, "agent-v3");

    private string Versions => Path.Combine(_root, "versions");

    public void Dispose()
    {
        _key.Dispose();
        _printed.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    /// <summary>A signed release in a door's folder, as the release run writes it (DEL-11).</summary>
    private async Task ReleaseAsync(string folder, string version)
    {
        Directory.CreateDirectory(folder);
        var content = "agent " + version;
        await File.WriteAllTextAsync(Path.Combine(folder, Linux), content, Cancel);
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
        var manifest = Encoding.UTF8.GetBytes($$$"""{"version":"{{{version}}}","files":{"{{{Linux}}}":"{{{hash}}}"}}""");
        await File.WriteAllBytesAsync(Path.Combine(folder, "manifest.json"), manifest, Cancel);
        await File.WriteAllBytesAsync(Path.Combine(folder, "manifest.sig"),
            _key.SignData(manifest, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence), Cancel);
    }

    private Task<DalanApp> StartAsync() => SitesApp.StartAsync(postgres, ("Sites:AgentFolder", Old), ("Sites:DemoHost", Domain),
        ("Admin:SiteUrl", "https://dalan.test/"));

    private static HttpClient SitesRoot(DalanApp app) => app.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri($"https://{Domain}"),
        AllowAutoRedirect = false,
    });

    /// <summary>Today's updater, with its strict check, asking the v3 door in place of the old one.</summary>
    private sealed class AsksV3 : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            request.RequestUri = new Uri(request.RequestUri!.AbsoluteUri.Replace("/downloads/", "/downloads/v3/", StringComparison.Ordinal));
            return base.SendAsync(request, cancellationToken);
        }
    }

    private Updater Updater(HttpClient server) =>
        new(server, Versions, "dalan", _printed) { PublicKey = _key.ExportSubjectPublicKeyInfoPem(), FileName = Linux };

    [Theory]
    [Trait("Rule", "AGT-40")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AGT40_the_old_door_is_the_same_with_the_v3_door_empty_or_open(bool open)
    {
        await ReleaseAsync(Old, "2.230.0");
        if (open) await ReleaseAsync(V3, "3.0.0");
        await using var app = await StartAsync();

        foreach (var client in new[] { app.CreateClient(), SitesRoot(app) })
            foreach (var file in new[] { "manifest.json", "manifest.sig", Linux })
                Assert.Equal(await File.ReadAllBytesAsync(Path.Combine(Old, file), Cancel), await client.GetByteArrayAsync("/downloads/" + file, Cancel));

        Assert.Equal("2.230.0", await Updater(app.CreateClient()).DownloadAsync("2.224.0", Cancel));
    }

    [Theory]
    [Trait("Rule", "AGT-40")]
    [InlineData("2.230.0")]
    [InlineData("3.0.0")]
    public async Task AGT40_an_empty_v3_door_says_up_to_date(string current)
    {
        await ReleaseAsync(Old, "2.230.0");
        await using var app = await StartAsync();

        var asked = await app.CreateClient().GetAsync("/downloads/v3/manifest.json", Cancel);
        Assert.Equal(HttpStatusCode.OK, asked.StatusCode);
        var updater = Updater(app.CreateDefaultClient(new AsksV3()));

        Assert.Null(await updater.DownloadAsync(current, Cancel));

        Assert.False(updater.Failed, _printed.ToString());
        Assert.Contains("Already up to date", _printed.ToString(), StringComparison.Ordinal);
        Assert.False(Directory.Exists(Versions));
    }

    [Fact]
    [Trait("Rule", "AGT-40")]
    public async Task AGT40_an_open_v3_door_serves_only_its_own_files_on_both_hosts()
    {
        await ReleaseAsync(Old, "2.230.0");
        await File.WriteAllTextAsync(Path.Combine(Old, "dalan-macos-x64"), "old mac", Cancel);
        await ReleaseAsync(V3, "3.0.0");
        await File.WriteAllTextAsync(Path.Combine(V3, "secret.txt"), "not for download", Cancel);
        await using var app = await StartAsync();

        foreach (var client in new[] { app.CreateClient(), SitesRoot(app) })
        {
            Assert.Equal("agent 3.0.0", await client.GetStringAsync("/downloads/v3/" + Linux, Cancel));
            Assert.Equal("agent 3.0.0", await client.GetStringAsync("/downloads/v3/dalan-linux-amd64", Cancel));
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/downloads/v3/dalan-macos-x64", Cancel)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/downloads/v3/secret.txt", Cancel)).StatusCode);
        }

        Assert.Equal("3.0.0", await Updater(app.CreateDefaultClient(new AsksV3())).DownloadAsync("2.230.0", Cancel));
    }

    [Theory]
    [Trait("Rule", "SITE-77")]
    [InlineData(true, "2.224.0", "2.230.0")]
    [InlineData(true, "2.230.0", null)]
    [InlineData(true, "3.0.0", "3.1.0")]
    [InlineData(false, "3.0.0", null)]
    public async Task SITE77_an_agent_is_offered_the_release_of_its_own_door(bool open, string agent, string? offered)
    {
        await ReleaseAsync(Old, "2.230.0");
        if (open) await ReleaseAsync(V3, "3.1.0");
        await using var app = await StartAsync();
        var (browser, _, key) = await app.BuilderAsync();
        await browser.BetaAsync();
        string[] sites = ["mysite"];

        var answer = await (await app.Agent(key).PostAsJsonAsync("/api/tunnel/sessions", new { sites, version = agent }, Cancel))
            .Content.ReadFromJsonAsync<JsonElement>(Cancel);

        Assert.Equal(offered, answer.TryGetProperty("update", out var update) ? update.GetProperty("version").GetString() : null);
    }

    [Theory]
    [Trait("Rule", "AGT-41")]
    [InlineData("/install.sh", "v3=\"", "\"")]
    [InlineData("/install.ps1", "$v3 = '", "'")]
    public async Task AGT41_the_install_scripts_name_the_v3_door_only_when_it_is_open(string script, string before, string after)
    {
        await ReleaseAsync(Old, "2.230.0");
        await using var app = await StartAsync();

        Assert.Contains(before + after, await app.CreateClient().GetStringAsync(script, Cancel), StringComparison.Ordinal);

        await ReleaseAsync(V3, "3.0.0");
        var site = await app.CreateClient().GetStringAsync(script, Cancel);
        var root = await SitesRoot(app).GetStringAsync(script, Cancel);
        Assert.Contains($"{before}https://dalan.test/downloads/v3{after}", site, StringComparison.Ordinal);
        Assert.Contains($"{before}https://{Domain}/downloads/v3{after}", root, StringComparison.Ordinal);
        Assert.DoesNotContain("__DALAN", site + root, StringComparison.Ordinal);
    }
}
