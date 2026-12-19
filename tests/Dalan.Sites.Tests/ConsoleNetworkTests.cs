using System.Security.Cryptography;
using System.Text;
using Dalan.WebConsole;

namespace Dalan.Sites.Tests;

public class ConsoleNetworkTests
{
    [Fact]
    [Trait("Rule", "CON-338")]
    public void Only_a_supported_outbound_reaches_the_loopback_listener()
    {
        const string id = "12345678-1234-1234-8234-123456789abc";
        var vm = Convert.ToBase64String(Encoding.UTF8.GetBytes($$"""{"add":"example.org","port":"443","id":"{{id}}","net":"ws","tls":"tls"}"""));
        var ss = Convert.ToBase64String("aes-256-gcm:example"u8);
        foreach (var link in new[] { $"vless://{id}@example.org:443?security=tls", "vmess://" + vm,
            "trojan://example@example.org:443", $"ss://{ss}@example.org:443",
            """{"outbounds":[{"protocol":"trojan","settings":{"servers":[{"address":"example.org","port":443,"password":"example"}]}}]}""",
            """{"type":"trojan","server":"example.org","server_port":443,"password":"example","detour":"evil","tls":{"certificate_path":"file"}}""" })
        {
            var config = TunnelProfile.Config(TunnelProfile.Parse(link), 20000);
            Assert.Equal("127.0.0.1", Assert.Single(config["inbounds"]!.AsArray())!["listen"]!.GetValue<string>());
            var outbound = Assert.Single(config["outbounds"]!.AsArray())!;
            Assert.Equal("example.org", outbound["server"]!.GetValue<string>());
            Assert.Equal(443, outbound["server_port"]!.GetValue<int>());
            Assert.DoesNotContain("detour", config.ToJsonString());
            Assert.DoesNotContain("certificate_path", config.ToJsonString());
        }
        Assert.Throws<InvalidDataException>(() => TunnelProfile.Parse($"vless://{id}@example.org:443?security=unknown"));
        Assert.Throws<InvalidDataException>(() => TunnelProfile.Parse("""{"type":"direct"}"""));
    }

    [Theory]
    [Trait("Rule", "CON-339")]
    [InlineData("linux", "x64", "linux-amd64.tar.gz")]
    [InlineData("linux", "arm", "linux-armv7.tar.gz")]
    [InlineData("linux", "arm64", "linux-arm64.tar.gz")]
    [InlineData("darwin", "arm64", "darwin-arm64.tar.gz")]
    [InlineData("windows", "arm64", "windows-arm64.zip")]
    [InlineData("windows", "x64", "windows-amd64.zip")]
    public void Release_requires_the_right_platform_and_digest(string os, string cpu, string suffix)
    {
        Assert.Equal(suffix, SingBoxRelease.Asset(os, cpu));
        var digest = "sha256:" + Convert.ToHexStringLower(SHA256.HashData("archive"u8));
        SingBoxRelease.Verify("archive"u8, digest);
        Assert.Throws<InvalidDataException>(() => SingBoxRelease.Verify("broken"u8, digest));
        Assert.Throws<InvalidDataException>(() => SingBoxRelease.Verify("archive"u8, ""));
    }

    [Fact]
    [Trait("Rule", "CON-341")]
    public void Recovery_waits_longer_until_a_success()
    {
        var failures = new NetworkRecovery();
        Assert.False(failures.Record(false, 0, 3, 10, 300));
        Assert.False(failures.Record(false, 10, 3, 10, 300));
        Assert.True(failures.Record(false, 20, 3, 10, 300));
        Assert.False(failures.Record(false, 25, 3, 10, 300));
        Assert.True(failures.Record(false, 30, 3, 10, 300));
        Assert.False(failures.Record(false, 40, 3, 10, 300));
        Assert.False(failures.Record(true, 50, 3, 10, 300));
        Assert.Equal("green", failures.State);
        Assert.False(failures.Record(false, 60, 3, 10, 300));
        Assert.Equal("orange", failures.State);
    }
}
