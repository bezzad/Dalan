using System.Net;
using System.Security.Cryptography;
using System.Text;
using Dalan.Agent;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>AGT-42: the console from the releases of its own repository, signed here with a test key. A real release is taken in
/// tests/contract/bridge.sh.</summary>
public sealed class ConsoleReleasesTests : IDisposable
{
    private const string Asset = "console-linux-x64";
    private readonly string _folder = Directory.CreateTempSubdirectory("dalan-console-versions").FullName;
    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256), _spare = ECDsa.Create(ECCurve.NamedCurves.nistP256), _other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly GitHub _gitHub = new();
    private readonly List<string> _said = [];

    public void Dispose()
    {
        _key.Dispose();
        _spare.Dispose();
        _other.Dispose();
        _gitHub.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private sealed class GitHub : HttpMessageHandler
    {
        public Dictionary<string, byte[]> Files { get; } = [];

        public List<string> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Empty(request.Headers); // no token, no cookie, no name
            Assert.Equal("", request.RequestUri!.Query);
            Asked.Add(request.RequestUri.AbsolutePath);
            return Task.FromResult(Files.TryGetValue(request.RequestUri.AbsolutePath, out var file)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(file) }
                : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }
    }

    private void Release(string version, ECDsa? signer = null, int contract = 1, string asset = Asset, bool changed = false)
    {
        var file = Encoding.UTF8.GetBytes("console " + version);
        var manifest = Encoding.UTF8.GetBytes($$$"""{"version":"{{{version}}}","contract":{{{contract}}},"files":{"{{{asset}}}":"{{{Convert.ToHexStringLower(SHA256.HashData(file))}}}"}}""");
        if (changed) file[^1] ^= 1;
        _gitHub.Files["/releases/latest/download/manifest.json"] = manifest;
        _gitHub.Files["/releases/latest/download/manifest.sig"] = (signer ?? _key).SignData(manifest, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        _gitHub.Files[$"/releases/download/v{version}/{asset}"] = file;
    }

    /// <summary>It "runs" a file by reading it.</summary>
    private async Task<string?> FetchAsync(string than = "2.229.0", Func<string, CancellationToken, Task<string>>? versionOf = null)
    {
        using var web = new HttpClient(_gitHub, disposeHandler: false) { BaseAddress = new Uri("https://github.test/releases/") };
        return await new ConsoleReleases(web, _folder, new OutsideOptions(VersionWait: 1), _said.Add)
        {
            Keys = [_key.ExportSubjectPublicKeyInfoPem(), _spare.ExportSubjectPublicKeyInfoPem()],
            Asset = Asset,
            VersionOf = versionOf ?? ((file, _) => File.ReadAllTextAsync(file, Cancel)),
        }.FetchAsync(than, Cancel);
    }

    private void NothingIsKept()
    {
        Assert.Null(ConsoleReleases.Installed(_folder));
        Assert.Empty(Directory.EnumerateFileSystemEntries(_folder));
    }

    [Theory]
    [Trait("Rule", "AGT-42")]
    [InlineData(false)]
    [InlineData(true)] // the spare key
    public async Task AGT42_a_newer_signed_release_is_kept_and_named(bool spare)
    {
        Release("2.240.0", spare ? _spare : _key);

        Assert.Equal("2.240.0", await FetchAsync("2.239.9+abc"));

        Assert.Equal("2.240.0", ConsoleReleases.Installed(_folder));
        var file = ConsoleReleases.FileOf(_folder, "2.240.0");
        Assert.Equal("console 2.240.0", await File.ReadAllTextAsync(file, Cancel));
        if (!OperatingSystem.IsWindows()) Assert.True(File.GetUnixFileMode(file).HasFlag(UnixFileMode.UserExecute));
        Assert.Equal([file], Directory.EnumerateFiles(Path.GetDirectoryName(file)!));
        Assert.Empty(_said);
    }

    [Fact]
    [Trait("Rule", "AGT-42")]
    public async Task AGT42_a_wrong_signature_or_a_changed_file_leaves_nothing()
    {
        Release("2.240.0", _other);
        Assert.Null(await FetchAsync());
        NothingIsKept();
        Assert.Equal(2, _gitHub.Asked.Count); // the file was not even asked for

        Release("2.240.0", changed: true);
        Assert.Null(await FetchAsync());
        NothingIsKept();

        Assert.Equal(["No console from outside: the signature of its release is wrong.", "No console from outside: the file of 2.240.0 is not the signed one."], _said);
    }

    [Theory]
    [Trait("Rule", "AGT-42")]
    [InlineData("2.240.0", "is not newer than 2.240.0")]        // equal
    [InlineData("2.239.9", "is not newer than 2.240.0")]        // lower
    [InlineData("2.240.1-rc.1", "is not a full release")]
    [InlineData("2.241", "is not a full release")]
    [InlineData("../2.241.0", "is not a full release")]
    public async Task AGT42_only_a_higher_full_version_is_downloaded(string version, string why)
    {
        Release(version);

        Assert.Null(await FetchAsync("2.240.0"));

        NothingIsKept();
        Assert.Equal(2, _gitHub.Asked.Count);
        Assert.Contains(why, Assert.Single(_said), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "AGT-42")]
    public async Task AGT42_another_contract_or_no_file_for_this_system_is_not_taken()
    {
        Release("2.240.0", contract: 2);
        Assert.Null(await FetchAsync());
        Release("2.240.0", asset: "console-other");
        Assert.Null(await FetchAsync());

        NothingIsKept();
        Assert.Contains("speaks contract 2", _said[0], StringComparison.Ordinal);
        Assert.Contains("has no console-linux-x64", _said[1], StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "AGT-42")]
    public async Task AGT42_a_file_that_does_not_say_its_version_here_is_deleted()
    {
        Release("2.240.0");
        Assert.Null(await FetchAsync(versionOf: (_, _) => Task.FromResult("console 2.239.0\n")));
        NothingIsKept();
        Assert.Null(await FetchAsync(versionOf: (_, _) => throw new System.ComponentModel.Win32Exception("Exec format error")));
        NothingIsKept();
        Assert.Null(await FetchAsync(versionOf: async (_, limit) => // it hangs
        {
            await Task.Delay(Timeout.Infinite, limit);
            return "";
        }));
        NothingIsKept();

        Assert.All(_said, line => Assert.Contains("does not run here", line, StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Rule", "AGT-42")]
    public async Task AGT42_a_download_that_breaks_leaves_nothing()
    {
        await Assert.ThrowsAsync<HttpRequestException>(() => FetchAsync());
        Release("2.240.0");
        _gitHub.Files.Remove("/releases/download/v2.240.0/" + Asset);
        await Assert.ThrowsAsync<HttpRequestException>(() => FetchAsync());

        NothingIsKept();
    }

    [Theory]
    [Trait("Rule", "AGT-42")]
    [InlineData("https://github.com/bezzad/console/releases/", true)]
    [InlineData("http://127.0.0.1:4000/releases", true)] // a test's own server
    [InlineData("http://github.com/bezzad/console/releases/", false)]
    [InlineData("http://localhost.evil.example/", false)]
    [InlineData("file:///tmp/", false)]
    [InlineData("releases", false)]
    public void AGT42_the_releases_are_read_only_over_https(string address, bool allowed)
    {
        if (!allowed)
        {
            Assert.Throws<AgentStopException>(() => ConsoleReleases.Client(new OutsideOptions(address), AgentConfig.Empty));
            return;
        }

        using var web = ConsoleReleases.Client(new OutsideOptions(address), AgentConfig.Empty);
        Assert.Equal(address.TrimEnd('/') + "/", web.BaseAddress!.AbsoluteUri);
        Assert.Empty(web.DefaultRequestHeaders);
    }

    [Fact]
    [Trait("Rule", "AGT-42")]
    public void AGT42_the_two_keys_and_the_settings()
    {
        Assert.Equal(2, ConsoleReleases.PublicKeys.Distinct().Count());
        foreach (var pem in ConsoleReleases.PublicKeys)
        {
            Assert.NotEqual(ReleaseManifest.PublicKey, pem);
            using var key = ECDsa.Create();
            key.ImportFromPem(pem);
            Assert.Equal(256, key.KeySize);
        }

        Assert.Equal(new OutsideOptions("https://github.com/bezzad/console/releases/", 3600, 600, 30, 60, 3, 86400, 30), new OutsideOptions());
        var file = new ConfigFile(Path.Combine(_folder, "dalan.json"));
        File.WriteAllText(file.Path, """{"key":"k","sites":[],"console_outside":true,"console_outside_options":{"ready_wait":5}}""");
        Assert.Equal((true, new OutsideOptions(ReadyWait: 5)), (file.Load().ConsoleOutside, file.Load().ConsoleOutsideOptions));
        file.Save(AgentConfig.Empty);
        Assert.DoesNotContain("outside", File.ReadAllText(file.Path), StringComparison.Ordinal);
    }
}
