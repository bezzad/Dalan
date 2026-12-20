using System.Security.Cryptography;
using System.Text.Json.Nodes;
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

    [Fact]
    [Trait("Rule", "CON-345")]
    public void An_earlier_single_connection_becomes_one_profile_of_the_list()
    {
        var old = JsonNode.Parse("""{"mode":"ssh","v2ray":{"type":"trojan","server":"a.example","server_port":443,"password":"p"},"ssh":{"server":"b.example","user":"root","pem":"secret","outbound":{"type":"vless"}}}""")!.AsObject();
        var moved = NetworkProfiles.Migrate(old);
        var list = moved["profiles"]!.AsArray().Select(p => p!.AsObject()).ToList();
        Assert.Equal(["v2ray", "ssh"], list.Select(p => p["type"]!.GetValue<string>()));
        Assert.Equal(list[1]["id"]!.GetValue<string>(), moved["active"]!.GetValue<string>());
        Assert.Equal("secret", list[1]["pem"]!.GetValue<string>());
        Assert.False(moved.ContainsKey("mode") || moved.ContainsKey("ssh") || moved.ContainsKey("v2ray"));
        Assert.Equal("b.example", list[1]["name"]!.GetValue<string>());
        // the browser sees names and types only
        var shown = NetworkProfiles.Public(moved).ToJsonString();
        Assert.DoesNotContain("secret", shown);
        Assert.DoesNotContain("a.example", shown);
        // a system proxy, and off
        var system = NetworkProfiles.Migrate(JsonNode.Parse("""{"mode":"system"}""")!.AsObject());
        Assert.Equal("system", system["profiles"]![0]!["type"]!.GetValue<string>());
        Assert.Equal("", NetworkProfiles.Migrate(JsonNode.Parse("""{"mode":"off","v2ray":{"type":"trojan"}}""")!.AsObject())["active"]!.GetValue<string>());
        // a list is kept as it is
        Assert.Same(moved, NetworkProfiles.Migrate(moved));
    }

    [Fact]
    [Trait("Rule", "CON-345")]
    public void Dalan_hosts_never_take_the_route()
    {
        var direct = NetworkProfiles.NoProxy("dalanet.ir, dalans.ir,bad host");
        Assert.Equal("localhost,127.0.0.1,::1,dalanet.ir,.dalanet.ir,dalans.ir,.dalans.ir", direct);
    }

    [Theory]
    [Trait("Rule", "CON-347")]
    [InlineData("root@h: Permission denied (publickey,password).", true, "password")]
    [InlineData("Permission denied, please try again.\r\nroot@h: Permission denied (password).", true, "password")]
    [InlineData("root@h: Permission denied (publickey).", false, "key")]
    [InlineData("root@h: Permission denied (publickey).", true, "nopassword")]
    [InlineData("Received disconnect from 1.2.3.4 port 22:2: Too many authentication failures", false, "key")]
    [InlineData("ssh: connect to host h port 22: Connection refused", true, "unreachable")]
    [InlineData("ssh: connect to host h port 22: Connection timed out", false, "unreachable")]
    [InlineData("ssh: Could not resolve hostname h: Name or service not known", true, "unreachable")]
    [InlineData("ssh: connect to host h port 22: No route to host", true, "unreachable")]
    [InlineData("@@@ WARNING: REMOTE HOST IDENTIFICATION HAS CHANGED! @@@", true, "hostkey")]
    [InlineData("Host key verification failed.", false, "hostkey")]
    [InlineData("something else", true, "failed")]
    public void Ssh_failures_have_one_clear_reason(string stderr, bool password, string reason)
    {
        Assert.Equal(reason, SshFailure.Reason(stderr.Replace("\\r\\n", "\r\n"), password));
    }

    [Theory]
    [Trait("Rule", "CON-347")]
    [InlineData("ok debian amd64", null)]
    [InlineData("ok ubuntu arm64", null)]
    [InlineData("fail sudo", "sudo")]
    [InlineData("fail os", "os")]
    [InlineData("fail systemd", "systemd")]
    [InlineData("fail python", "python")]
    [InlineData("fail exists", "exists")]
    [InlineData("fail other", "failed")]
    [InlineData("ok centos amd64", "os")]
    [InlineData("ok debian mips", "os")]
    public void The_server_check_names_what_is_missing(string line, string? reason)
    {
        if (reason == null) Assert.Equal(line.Split(' ')[1..], SshFailure.Inspected(line));
        else Assert.Equal(reason, Assert.Throws<NetworkException>(() => SshFailure.Inspected(line)).Code);
    }
}
