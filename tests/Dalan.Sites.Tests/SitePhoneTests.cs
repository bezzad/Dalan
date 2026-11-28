using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Testing;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>SITE-28: bots need no phone, a site needs a proven one.</summary>
public class SitePhoneTests(PostgresServer postgres)
{
    private static readonly string[] Shop = ["shop"];

    [Fact]
    [Trait("Rule", "SITE-28")]
    public async Task SITE28_an_email_user_may_not_claim_a_site_and_a_phone_user_may()
    {
        // AUTH-39: with the auto builder an email user is a builder, so only the phone is missing.
        await using var app = await StartAsync(postgres, ("Identity:AutoBuilder", "true"));
        var email = await app.LoginByEmailAsync("sara@example.com");
        var (phone, _, _) = await app.BuilderAsync();

        var refused = await email.PostAsJsonAsync("/api/sites", new { name = "shop" }, Cancel);
        var tunnel = await email.PostAsJsonAsync("/api/tunnel/sessions", new { sites = Shop }, Cancel);
        var claimed = await phone.PostAsJsonAsync("/api/sites", new { name = "shop" }, Cancel);

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal("phone_required", (await refused.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("error").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, tunnel.StatusCode);
        Assert.Equal(HttpStatusCode.Created, claimed.StatusCode);
    }
}
