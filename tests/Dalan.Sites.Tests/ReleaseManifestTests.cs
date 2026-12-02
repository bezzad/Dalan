using System.Diagnostics;
using System.Security.Cryptography;
using Dalan.Agent;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>DEL-11: the agent checks what scripts/sign-agent.sh signed in the release run.</summary>
public sealed class ReleaseManifestTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("dalan-manifest").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>A test key (never the owner's), the files, and the real script, as the release run calls it.</summary>
    private async Task<string> SignAsync()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        await File.WriteAllTextAsync(Path.Combine(_folder, "dalan-linux-x64"), "linux agent", Cancel);
        await File.WriteAllTextAsync(Path.Combine(_folder, "dalan-windows-x64.exe"), "windows agent", Cancel);
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var start = new ProcessStartInfo("bash", [Path.Combine(root, "scripts", "sign-agent.sh"), _folder, "1.2.3+abc"])
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        };
        start.Environment["AGENT_SIGNING_KEY"] = key.ExportPkcs8PrivateKeyPem();
        using var process = Process.Start(start)!;
        var error = await process.StandardError.ReadToEndAsync(Cancel);
        await process.WaitForExitAsync(Cancel);
        Assert.True(process.ExitCode == 0, error);
        return key.ExportSubjectPublicKeyInfoPem();
    }

    private byte[] Read(string name) => File.ReadAllBytes(Path.Combine(_folder, name));

    [Fact]
    [Trait("Rule", "DEL-11")]
    public async Task DEL11_the_agent_verifies_the_release_manifest_and_each_file()
    {
        var publicKey = await SignAsync();

        var manifest = ReleaseManifest.Verify(Read("manifest.json"), Read("manifest.sig"), publicKey);

        Assert.NotNull(manifest);
        Assert.Equal("1.2.3+abc", manifest.Version);
        Assert.True(ReleaseManifest.Matches(manifest, "dalan-linux-x64", Path.Combine(_folder, "dalan-linux-x64")));
        Assert.True(ReleaseManifest.Matches(manifest, "dalan-windows-x64.exe", Path.Combine(_folder, "dalan-windows-x64.exe")));
        await File.AppendAllTextAsync(Path.Combine(_folder, "dalan-linux-x64"), "!", Cancel);
        Assert.False(ReleaseManifest.Matches(manifest, "dalan-linux-x64", Path.Combine(_folder, "dalan-linux-x64")));
        Assert.False(ReleaseManifest.Matches(manifest, "dalan-macos-arm64", Path.Combine(_folder, "dalan-linux-x64")));
    }

    [Fact]
    [Trait("Rule", "DEL-11")]
    public async Task DEL11_a_changed_byte_or_another_key_is_never_accepted()
    {
        var publicKey = await SignAsync();
        var manifest = Read("manifest.json");
        var changed = (byte[])manifest.Clone();
        changed[^3] ^= 1;

        Assert.Null(ReleaseManifest.Verify(changed, Read("manifest.sig"), publicKey));
        Assert.Null(ReleaseManifest.Verify(manifest, [1, 2, 3], publicKey));
        // The agent's own key (the owner's) did not sign this test manifest.
        Assert.Null(ReleaseManifest.Verify(manifest, Read("manifest.sig")));
    }

    [Fact]
    [Trait("Rule", "DEL-11")]
    public void DEL11_the_agent_holds_a_P256_public_key()
    {
        using var key = ECDsa.Create();
        key.ImportFromPem(ReleaseManifest.PublicKey);

        Assert.Equal(256, key.KeySize);
        Assert.Throws<CryptographicException>(() => key.ExportParameters(includePrivateParameters: true));
    }
}
