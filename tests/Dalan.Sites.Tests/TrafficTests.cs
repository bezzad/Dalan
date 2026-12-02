using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Testing;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>SITE-27: the owner sees the last requests of each of their sites ("Inspect traffic" in the site guide, CLI-111).</summary>
public class TrafficTests(PostgresServer postgres)
{
    private static async Task<JsonElement[]> RequestsAsync(HttpClient browser, long siteId, long after = 0)
    {
        var response = await browser.GetAsync($"/api/sites/{siteId}/requests?after={after}", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return [.. (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("requests").EnumerateArray()];
    }

    private static async Task<long> SiteIdAsync(HttpClient browser, string name)
    {
        var mine = await browser.GetFromJsonAsync<JsonElement>("/api/sites", Cancel);
        return mine.GetProperty("sites").EnumerateArray().Single(s => s.GetProperty("name").GetString() == name).GetProperty("id").GetInt64();
    }

    private static async Task VisitAsync(DalanApp app, HttpClient agent, string session, string path, int status)
    {
        var poll = agent.PollAsync(session);
        var call = app.Visitor("mysite", "5.6.7.8:1234").GetAsync(path, Cancel);
        var request = Assert.Single(await poll);
        await agent.AnswerAsync(session, request.GetProperty("id").GetInt64(), status, "ok");
        await call;
    }

    [Fact]
    [Trait("Rule", "SITE-27")]
    public async Task SITE27_owner_sees_each_request_without_its_query_newest_after_the_last_id()
    {
        await using var app = await StartAsync(postgres);
        var (browser, _, key) = await app.BuilderAsync();
        var agent = app.Agent(key);
        var session = await agent.SessionAsync("mysite");
        var siteId = await SiteIdAsync(browser, "mysite");

        await VisitAsync(app, agent, session, "/hello?token=secret", 200);
        await VisitAsync(app, agent, session, "/missing", 404);

        var all = await RequestsAsync(browser, siteId);
        Assert.Equal(2, all.Length);
        Assert.Equal("/hello", all[0].GetProperty("path").GetString());
        Assert.Equal("GET", all[0].GetProperty("method").GetString());
        Assert.Equal(200, all[0].GetProperty("status").GetInt32());
        Assert.Equal("5.6.7.8", all[0].GetProperty("address").GetString());
        Assert.True(all[0].GetProperty("ms").GetInt32() >= 0);
        Assert.Equal(404, all[1].GetProperty("status").GetInt32());

        var newer = await RequestsAsync(browser, siteId, all[0].GetProperty("id").GetInt64());
        Assert.Equal("/missing", Assert.Single(newer).GetProperty("path").GetString());
    }

    [Fact]
    [Trait("Rule", "SITE-27")]
    public async Task SITE27_only_the_last_requests_are_kept_and_another_builder_sees_none()
    {
        await using var app = await StartAsync(postgres, ("Sites:TrafficRequests", "2"));
        var (browser, _, key) = await app.BuilderAsync();
        var agent = app.Agent(key);
        var session = await agent.SessionAsync("mysite");
        var siteId = await SiteIdAsync(browser, "mysite");

        foreach (var path in new[] { "/a", "/b", "/c" }) await VisitAsync(app, agent, session, path, 200);

        Assert.Equal(["/b", "/c"], (await RequestsAsync(browser, siteId)).Select(r => r.GetProperty("path").GetString()));
        var (other, _, _) = await app.BuilderAsync("Other");
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/sites/{siteId}/requests", Cancel)).StatusCode);
    }

    [Fact]
    [Trait("Rule", "SITE-45")]
    public async Task SITE45_requests_come_one_page_at_a_time_never_more_than_the_page_size()
    {
        await using var app = await StartAsync(postgres, ("Sites:TrafficPageSize", "2"));
        var (browser, _, key) = await app.BuilderAsync();
        var agent = app.Agent(key);
        var session = await agent.SessionAsync("mysite");
        var siteId = await SiteIdAsync(browser, "mysite");

        foreach (var path in new[] { "/a", "/b", "/c", "/d", "/e" }) await VisitAsync(app, agent, session, path, 200);

        async Task<(string?[] Paths, long First, bool Older)> PageAsync(string query)
        {
            var answer = await browser.GetFromJsonAsync<JsonElement>($"/api/sites/{siteId}/requests?{query}", Cancel);
            var requests = answer.GetProperty("requests").EnumerateArray().ToArray();
            return ([.. requests.Select(r => r.GetProperty("path").GetString())],
                requests.Length == 0 ? 0 : requests[0].GetProperty("id").GetInt64(), answer.GetProperty("older").GetBoolean());
        }

        // The first page: the newest two, oldest first, and more behind them; a bigger limit is cut to the page size.
        var first = await PageAsync("limit=50");
        Assert.Equal(["/d", "/e"], first.Paths);
        Assert.True(first.Older);
        var second = await PageAsync($"before={first.First}");
        Assert.Equal(["/b", "/c"], second.Paths);
        Assert.True(second.Older);
        var last = await PageAsync($"before={second.First}");
        Assert.Equal(["/a"], last.Paths);
        Assert.False(last.Older);
        // A smaller limit, as the guide asks.
        Assert.Equal(["/e"], (await PageAsync("limit=1")).Paths);
    }
}
