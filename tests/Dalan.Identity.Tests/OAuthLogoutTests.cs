using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Testing;
using static Dalan.Identity.Tests.Http;
using static Dalan.Identity.Tests.OAuth;

namespace Dalan.Identity.Tests;

/// <summary>AUTH-64: RP-Initiated Logout 1.0: Dalan's session ends only on Yes; the way back is only the app's own address.</summary>
public class OAuthLogoutTests(PostgresServer postgres)
{
    private const string Back = "https://shop." + Domain + "/bye";

    [Fact]
    [Trait("Rule", "AUTH-64")]
    public async Task AUTH64_logout_asks_and_ends_the_session_only_on_yes_then_returns_with_state()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var browser = await app.LoginBySmsAsync("09121230064");
        var idToken = (await TokensAsync(app, await CodeAsync(browser, Query()), secret)).GetProperty("id_token").GetString()!;
        var query = LogoutQuery(idToken, Back, "s-64");

        var question = await JsonAsync(await LogoutAsync(browser, query, null));
        var stayed = await RedirectAsync(await LogoutAsync(browser, query, "no"));
        var stillIn = (await browser.GetAsync("/api/me", Cancel)).StatusCode;
        var left = await RedirectAsync(await LogoutAsync(browser, query, "yes"));
        var after = (await browser.GetAsync("/api/me", Cancel)).StatusCode;
        var discovery = await NoJar(app).GetFromJsonAsync<JsonElement>("/.well-known/openid-configuration", Cancel);

        Assert.Equal("shop", question.GetProperty("logout").GetProperty("client_id").GetString());
        Assert.Equal($"https://shop.{Domain}", question.GetProperty("logout").GetProperty("url").GetString());
        Assert.Equal($"{Back}?state=s-64", stayed.ToString());
        Assert.Equal(HttpStatusCode.OK, stillIn);
        Assert.Equal($"{Back}?state=s-64", left.ToString());
        Assert.Equal(HttpStatusCode.Unauthorized, after);
        Assert.Equal($"{Issuer}/oauth/logout", discovery.GetProperty("end_session_endpoint").GetString());
    }

    [Fact]
    [Trait("Rule", "AUTH-64")]
    public async Task AUTH64_a_foreign_address_a_bad_hint_or_another_origin_is_never_followed()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var browser = await app.LoginBySmsAsync("09121230164");
        var idToken = (await TokensAsync(app, await CodeAsync(browser, Query()), secret)).GetProperty("id_token").GetString()!;
        var parts = idToken.Split('.');
        var forged = $"{parts[0]}.{parts[1]}.{parts[2][..^4]}AAAA";

        var foreign = await LogoutAsync(browser, LogoutQuery(idToken, "https://evil.example/bye", "s"), "yes");
        var noClient = await LogoutAsync(browser, $"post_logout_redirect_uri={Uri.EscapeDataString(Back)}", "yes");
        var badHint = await LogoutAsync(browser, LogoutQuery(forged, Back, "s"), "yes");
        var otherClient = await LogoutAsync(browser, LogoutQuery(idToken, Back, "s") + "&client_id=blog", "yes");
        var otherOrigin = await LogoutAsync(browser, LogoutQuery(idToken, Back, "s"), "yes", "https://evil.example");

        Assert.Equal("invalid_post_logout_redirect_uri", await ErrorCodeAsync(foreign));
        Assert.Equal("invalid_post_logout_redirect_uri", await ErrorCodeAsync(noClient));
        Assert.Equal("invalid_id_token_hint", await ErrorCodeAsync(badHint));
        Assert.Equal("invalid_id_token_hint", await ErrorCodeAsync(otherClient));
        Assert.Equal(HttpStatusCode.Forbidden, otherOrigin.StatusCode);
        // None of them ended the session.
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/api/me", Cancel)).StatusCode);
    }

    [Fact]
    [Trait("Rule", "AUTH-64")]
    public async Task AUTH64_a_hint_of_another_person_or_no_session_ends_nothing_and_asks_nothing()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var sara = await app.LoginBySmsAsync("09121230264");
        var reza = await app.LoginBySmsAsync("09121230364");
        var rezaToken = (await TokensAsync(app, await CodeAsync(reza, Query()), secret)).GetProperty("id_token").GetString()!;

        var other = await RedirectAsync(await LogoutAsync(sara, LogoutQuery(rezaToken, Back, "s"), null));
        var visitor = await JsonAsync(await LogoutAsync(NoJar(app), "client_id=shop", null));

        Assert.Equal($"{Back}?state=s", other.ToString());
        Assert.Equal(HttpStatusCode.OK, (await sara.GetAsync("/api/me", Cancel)).StatusCode);
        Assert.True(visitor.GetProperty("logged_out").GetBoolean());
    }

    private static string LogoutQuery(string idToken, string back, string state) =>
        $"id_token_hint={Uri.EscapeDataString(idToken)}&post_logout_redirect_uri={Uri.EscapeDataString(back)}&state={state}";

    private static async Task<HttpResponseMessage> LogoutAsync(HttpClient browser, string query, string? answer, string origin = "https://localhost")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/oauth/logout") { Content = JsonContent.Create(new { query, answer }) };
        request.Headers.Add("Origin", origin);
        return await browser.SendAsync(request, Cancel);
    }
}
