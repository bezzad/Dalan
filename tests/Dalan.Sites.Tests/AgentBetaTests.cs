using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Testing;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>ADM-32: a user turns on beta and gets each release first; an admin makes a version public for everyone.</summary>
public sealed class AgentBetaTests(PostgresServer postgres) : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("dalan-agent-files").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private async Task<DalanApp> StartAsync()
    {
        await File.WriteAllTextAsync(Path.Combine(_folder, "manifest.json"), """{"version":"1.130.0","files":{"dalan-linux-x64":"00"}}""", Cancel);
        return await SitesApp.StartAsync(postgres, ("Sites:AgentFolder", _folder));
    }

    private static async Task<JsonElement> OpenAsync(HttpClient agent, string site)
    {
        string[] sites = [site];
        return await (await agent.PostAsJsonAsync("/api/tunnel/sessions", new { sites, version = "1.120.0" }, Cancel))
            .Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    [Fact]
    [Trait("Rule", "ADM-32")]
    public async Task ADM32_a_beta_user_gets_a_release_first_and_everyone_after_it_is_public()
    {
        await using var app = await StartAsync();
        var (sara, _, saraKey) = await app.BuilderAsync("Sara");
        var (_, _, aliKey) = await app.BuilderAsync("Ali");
        var admin = await app.AdminAsync();

        Assert.False((await sara.GetFromJsonAsync<JsonElement>("/api/sites/agent-channel", Cancel)).GetProperty("beta").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await sara.PutAsJsonAsync("/api/sites/agent-channel", new { beta = true }, Cancel)).StatusCode);
        Assert.True((await sara.GetFromJsonAsync<JsonElement>("/api/sites/agent-channel", Cancel)).GetProperty("beta").GetBoolean());

        var saras = await OpenAsync(app.Agent(saraKey), "sarasite");
        var alis = await OpenAsync(app.Agent(aliKey), "alisite");
        Assert.Equal("beta", saras.GetProperty("channel").GetString());
        Assert.True(saras.TryGetProperty("update", out _));
        Assert.Equal("stable", alis.GetProperty("channel").GetString());
        Assert.False(alis.TryGetProperty("update", out _));

        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync("/api/admin/agent-updates/1.130.0/public", null, Cancel)).StatusCode);

        Assert.True((await OpenAsync(app.Agent(aliKey), "alisite")).TryGetProperty("update", out _));
    }

    [Fact]
    [Trait("Rule", "ADM-32")]
    public async Task ADM32_the_overview_says_which_versions_are_public()
    {
        await using var app = await StartAsync();
        var (_, _, key) = await app.BuilderAsync();
        var admin = await app.AdminAsync();
        (await app.Agent(key).PostAsJsonAsync("/api/agent/reports",
            new { agent_version = "1.130.0", from_version = "1.120.0", os = "linux", arch = "x64", channel = "beta", result = "success" }, Cancel))
            .EnsureSuccessStatusCode();

        JsonElement Row(JsonElement body) => Assert.Single(body.GetProperty("versions").EnumerateArray());
        Assert.False(Row(await admin.GetFromJsonAsync<JsonElement>("/api/admin/agent-updates", Cancel)).GetProperty("public").GetBoolean());
        (await admin.PostAsync("/api/admin/agent-updates/1.130.0/public", null, Cancel)).EnsureSuccessStatusCode();

        Assert.True(Row(await admin.GetFromJsonAsync<JsonElement>("/api/admin/agent-updates", Cancel)).GetProperty("public").GetBoolean());
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync("/api/admin/agent-updates/not-a-version/public", null, Cancel)).StatusCode);
    }
}
