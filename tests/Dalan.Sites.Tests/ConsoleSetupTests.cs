using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Agent;
using Dalan.Testing;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>CON-28, CON-29: "dalan console setup", its Dalan half and its config half.</summary>
public class ConsoleSetupTests(PostgresServer postgres)
{
    [Fact]
    [Trait("Rule", "CON-28")]
    public async Task CON28_setup_keeps_the_site_turns_the_passkey_on_and_links_a_first_passkey()
    {
        await using var app = await StartAsync(postgres);
        var (builder, _, key) = await app.BuilderAsync();
        var server = app.CreateClient();

        var first = await ConsoleSetup.ReserveAsync(server, key, "mypc");
        var again = await ConsoleSetup.ReserveAsync(server, key, "mypc");

        Assert.Equal("mypc", first.Site.Name);
        Assert.Equal($"https://mypc.{Domain}", first.Site.Url);
        Assert.StartsWith($"https://mypc.{Domain}/.dalan/passkey/register#", first.PasskeyLink!.Url);
        Assert.Equal(first.Site.Id, again.Site.Id);
        var sites = (await builder.GetFromJsonAsync<JsonElement>("/api/sites", Cancel)).GetProperty("sites");
        Assert.Equal(1, sites.GetArrayLength());
        Assert.Equal("passkey", sites[0].GetProperty("login_mode").GetString());
        var (_, _, otherKey) = await app.BuilderAsync("Other");
        await Assert.ThrowsAnyAsync<AgentStopException>(() => ConsoleSetup.ReserveAsync(server, otherKey, "mypc"));
    }

    [Fact]
    [Trait("Rule", "CON-28")]
    public void CON28_the_site_becomes_the_one_console_site_and_a_second_run_keeps_it()
    {
        var headers = new Dictionary<string, string> { ["X-App-Key"] = "@/k" };
        var config = new AgentConfig(null, "dalan_k", [new("shop", 3000), new("old", 8792), new("mypc", 4000, headers), new("prev", 9000, null, true)]);

        var set = ConsoleSetup.WithConsole(config, "mypc", 8792);

        Assert.Equal(["shop", "mypc"], set.Sites.Select(s => s.Name));
        var console = set.Sites.Single(s => s.Console == true);
        Assert.Equal(("mypc", 8792), (console.Name, console.Port));
        Assert.Same(headers, console.Headers);
        Assert.Equal("mypc", ConsoleSetup.SavedName(set));
        Assert.Null(ConsoleSetup.SavedName(config with { Sites = [new("shop", 3000)] }));
        // "dalan http 8792 --name mypc" later keeps it the console site; on another port it is a plain site.
        Assert.True(CommandLine.Resolve([(8792, "mypc")], set).Sites.Single().Console);
        Assert.Null(CommandLine.Resolve([(5000, "mypc")], set).Sites.Single().Console);
    }
}
