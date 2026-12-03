using System.Net;
using System.Net.Http.Json;
using Dalan.Testing;

namespace Dalan.Sites.Tests;

public class FreeNamesTests(PostgresServer postgres)
{
    private static CancellationToken Cancel => SitesApp.Cancel;

    [Fact]
    [Trait("Rule", "SITE-53")]
    public async Task SITE53_free_names_leave_out_taken_and_reserved_ones_and_claim_nothing()
    {
        await using var app = await SitesApp.StartAsync(postgres, ("Sites:ReservedNames", "www"), ("Sites:MaxFreeNameChecks", "4"));
        var (_, _, other) = await app.BuilderAsync("A");
        var (browser, _, mine) = await app.BuilderAsync("B");
        await app.Agent(other).SessionAsync("console");
        await app.Agent(mine).SessionAsync("terminal");

        var answer = await browser.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/sites/free?names=console,shell,www,terminal", Cancel);

        // `console` is another builder's, `www` is reserved; `terminal` is already theirs, so it is free for them.
        Assert.Equal(new[] { "shell", "terminal" }, answer.GetProperty("free").EnumerateArray().Select(name => name.GetString()!).ToArray());
        Assert.Equal(2, await PostgresServer.ScalarAsync<long>(app.ConnectionString, "SELECT count(*) FROM sites.sites"));

        var many = await browser.GetAsync("/api/sites/free?names=aaa,bbb,ccc,ddd,eee", Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, many.StatusCode);
        Assert.Equal("too_many_names", await many.ErrorCodeAsync());
    }
}
