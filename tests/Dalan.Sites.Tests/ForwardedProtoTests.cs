using Dalan.Testing;
using Microsoft.AspNetCore.Mvc.Testing;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>SITE-38: a site learns the visitor's real scheme from Dalan's front proxy, never from the visitor.</summary>
public class ForwardedProtoTests(PostgresServer postgres)
{
    [Fact]
    [Trait("Rule", "SITE-38")]
    public async Task SITE38_the_site_gets_https_from_the_trusted_proxy_and_never_a_visitors_own()
    {
        await using var app = await StartAsync(postgres, ("Dalan:TrustedProxies", "10.0.0.5"));
        var (_, _, key) = await app.BuilderAsync();
        var agent = app.Agent(key);
        var session = await agent.SessionAsync("shop");

        async Task<string?> ProtoAsync(string endPoint)
        {
            // The front proxy (Caddy) ends TLS and talks plain http to Dalan.
            var client = DalanApp.From(app.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri($"http://shop.{Domain}"),
                AllowAutoRedirect = false,
            }), endPoint);
            using var request = new HttpRequestMessage(HttpMethod.Get, "/");
            request.Headers.Add("X-Forwarded-For", "5.6.7.8");
            request.Headers.Add("X-Forwarded-Proto", "https");
            var page = client.SendAsync(request, Cancel);
            var seen = Assert.Single(await agent.PollAsync(session));
            await agent.AnswerAsync(session, seen.GetProperty("id").GetInt64(), 200, "ok");
            (await page).EnsureSuccessStatusCode();
            return Assert.Single(seen.GetProperty("headers").GetProperty("X-Forwarded-Proto").EnumerateArray()).GetString();
        }

        Assert.Equal("https", await ProtoAsync("10.0.0.5:4000"));
        Assert.Equal("http", await ProtoAsync("5.6.7.9:4000"));
    }
}
