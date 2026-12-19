using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Dalan.Testing;
using static Dalan.Identity.Tests.Http;
using static Dalan.Identity.Tests.OAuth;

namespace Dalan.Identity.Tests;

/// <summary>
/// AUTH-66 protocol hardening (client authentication, <c>iss</c> in the answer, CSRF, a new session per login) and AUTH-71
/// limits, enumeration and logs of the provider. The code's one use, expiry and binding to client, return address and PKCE
/// are in <c>OAuthFlowTests</c> (AUTH-41, AUTH-42); refresh replay in <c>OAuthTokenTests</c> (AUTH-62).
/// </summary>
public class OAuthHardeningTests(PostgresServer postgres)
{
    // ---- AUTH-66 ----

    [Theory]
    [Trait("Rule", "AUTH-66")]
    [InlineData("basic_wrong_secret", true)]
    [InlineData("basic_unknown_client", true)]
    [InlineData("form_wrong_secret", false)]
    [InlineData("no_client", false)]
    public async Task AUTH66_bad_client_authentication_is_401_invalid_client_and_keeps_the_code(string kind, bool basic)
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var (browser, _) = await app.LoginAsync();
        var code = await CodeAsync(browser, Query());

        var response = kind switch
        {
            "basic_wrong_secret" => await TokenAsync(app, code, "wrong"),
            "basic_unknown_client" => await TokenAsync(app, code, secret, client: "nobody", redirect: "https://shop.sites.test/cb"),
            "form_wrong_secret" => await TokenAsync(app, code, "wrong", basic: false),
            _ => await Server(app).PostAsync("/oauth/token", Form(("grant_type", "authorization_code"), ("code", code),
                ("redirect_uri", "https://shop.sites.test/cb"), ("code_verifier", Verifier)), Cancel),
        };
        var after = await TokenAsync(app, code, secret);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("invalid_client", await ErrorCodeAsync(response));
        Assert.Equal(basic, response.Headers.WwwAuthenticate.Any(value => value.Scheme == "Basic"));
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        // A client that could not prove itself never touched the code: its real owner still swaps it.
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
    }

    [Fact]
    [Trait("Rule", "AUTH-66")]
    [Trait("Rule", "AUTH-56")]
    public async Task AUTH66_a_public_app_with_a_secret_and_a_confidential_app_without_one_are_invalid_client()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await OwnerAsync(app);
        var publicId = await AppAsync(owner, "public");
        var confidentialId = await AppAsync(owner, "confidential");
        var (browser, _) = await app.LoginAsync();

        var withSecret = await AppTokenAsync(app, publicId, await CodeAsync(browser, AppQuery(publicId)), "anything");
        var noSecret = await AppTokenAsync(app, confidentialId, await CodeAsync(browser, AppQuery(confidentialId)), null);

        foreach (var response in new[] { withSecret, noSecret })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("invalid_client", await ErrorCodeAsync(response));
        }
    }

    [Fact]
    [Trait("Rule", "AUTH-66")]
    public async Task AUTH66_iss_is_in_every_answer_that_goes_back_to_the_app()
    {
        await using var app = await StartSitesAsync(postgres);
        await ClientAsync(app);
        var (browser, _) = await app.LoginAsync();

        var discovery = await NoJar(app).GetFromJsonAsync<JsonElement>("/.well-known/openid-configuration", Cancel);
        var issuer = discovery.GetProperty("issuer").GetString();
        var code = Params(await RedirectAsync(await AuthorizeAsync(browser, Query(), "allow")));
        var denied = Params(await RedirectAsync(await AuthorizeAsync(browser, Query(state: "st-2"), "deny")));
        var badScope = Params(await RedirectAsync(await AuthorizeAsync(browser, Query(scope: "profile", state: "st-3"))));
        var badPrompt = Params(await RedirectAsync(await AuthorizeAsync(browser, Query(state: "st-4") + "&prompt=none%20login")));

        Assert.True(discovery.GetProperty("authorization_response_iss_parameter_supported").GetBoolean());
        Assert.Equal(Issuer, issuer);
        Assert.True(code.ContainsKey("code"));
        Assert.Equal("access_denied", denied["error"]);
        Assert.Equal("invalid_scope", badScope["error"]);
        Assert.Equal("invalid_request", badPrompt["error"]);
        foreach (var answer in new[] { code, denied, badScope, badPrompt }) Assert.Equal(issuer, answer["iss"]);
        Assert.Equal(["st-1", "st-2", "st-3", "st-4"], new[] { code, denied, badScope, badPrompt }.Select(answer => answer["state"]));
    }

    [Theory]
    [Trait("Rule", "AUTH-66")]
    [InlineData(null)]
    [InlineData("null")]
    [InlineData("https://shop.sites.test")]
    [InlineData("https://localhost.evil.example")]
    public async Task AUTH66_the_consent_post_needs_dalans_own_origin(string? origin)
    {
        await using var app = await StartSitesAsync(postgres);
        await ClientAsync(app);
        var (browser, _) = await app.LoginAsync();

        using var request = new HttpRequestMessage(HttpMethod.Post, "/oauth/authorize")
        {
            Content = JsonContent.Create(new { query = Query(), answer = "allow", email = false }),
        };
        if (origin is not null) request.Headers.Add("Origin", origin);
        var response = await browser.SendAsync(request, Cancel);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("bad_origin", await ErrorCodeAsync(response));
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(app.ConnectionString, "SELECT count(*) FROM identity.oauth_codes"));
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(app.ConnectionString, "SELECT count(*) FROM identity.oauth_consents"));
    }

    [Fact]
    [Trait("Rule", "AUTH-66")]
    public async Task AUTH66_a_login_starts_a_new_session_never_the_one_the_browser_brought()
    {
        await using var app = await StartSitesAsync(postgres);
        var (brought, _) = await LoginRawAsync(app, "09121230066");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/dev/login")
        {
            Content = JsonContent.Create(new { phone = "09121230067", name = "Reza" }),
        };
        request.Headers.Add("Cookie", $"{SessionCookie}={brought}");
        var login = await NoJar(app).SendAsync(request, Cancel);
        var fresh = CookieValue(login, SessionCookie);
        var broughtMe = await JsonAsync(await SendAsync(app, HttpMethod.Get, "/api/me", session: brought));
        var freshMe = await JsonAsync(await SendAsync(app, HttpMethod.Get, "/api/me", session: fresh));

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.NotEqual(brought, fresh);
        Assert.NotEqual(broughtMe.GetProperty("id").GetInt64(), freshMe.GetProperty("id").GetInt64());
        Assert.Equal("Reza", freshMe.GetProperty("name").GetString());
    }

    // ---- AUTH-71 ----

    [Fact]
    [Trait("Rule", "AUTH-71")]
    public async Task AUTH71_token_calls_over_the_limit_of_one_address_get_429_with_retry_after()
    {
        await using var app = await StartSitesAsync(postgres, ("Identity:OAuthCallsPerMinute", "3"));
        var (_, secret) = await ClientAsync(app);

        var answers = new List<HttpResponseMessage>();
        for (var i = 0; i < 4; i++) answers.Add(await TokenAsync(app, "no-code", secret, endPoint: "80.1.2.3:44000"));
        var otherAddress = await TokenAsync(app, "no-code", secret, endPoint: "80.1.2.4:44000");

        Assert.All(answers.Take(3), answer => Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode));
        Assert.Equal(HttpStatusCode.TooManyRequests, answers[3].StatusCode);
        Assert.Equal("rate_limited", await ErrorCodeAsync(answers[3]));
        var wait = answers[3].Headers.RetryAfter?.Delta;
        Assert.NotNull(wait);
        Assert.InRange(wait.Value.TotalSeconds, 1, 60);
        Assert.Equal(HttpStatusCode.BadRequest, otherAddress.StatusCode);
    }

    [Fact]
    [Trait("Rule", "AUTH-71")]
    public async Task AUTH71_token_calls_of_one_client_are_counted_from_every_address()
    {
        await using var app = await StartSitesAsync(postgres, ("Identity:OAuthTokenCallsPerClient", "2"));
        await ClientAsync(app);

        var first = await TokenAsync(app, "no-code", "wrong", endPoint: "80.1.2.1:1000");
        var second = await TokenAsync(app, "no-code", "wrong", endPoint: "80.1.2.2:1000");
        var third = await TokenAsync(app, "no-code", "wrong", endPoint: "80.1.2.3:1000");
        var otherClient = await TokenAsync(app, "no-code", "wrong", client: "blog", endPoint: "80.1.2.3:1000");

        Assert.Equal(HttpStatusCode.Unauthorized, first.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
        Assert.NotNull(third.Headers.RetryAfter);
        Assert.Equal(HttpStatusCode.Unauthorized, otherClient.StatusCode);
    }

    [Theory]
    [Trait("Rule", "AUTH-71")]
    [InlineData("authorize")]
    [InlineData("userinfo")]
    [InlineData("revoke")]
    [InlineData("logout")]
    public async Task AUTH71_every_door_of_the_provider_has_the_address_limit(string door)
    {
        await using var app = await StartSitesAsync(postgres, ("Identity:OAuthCallsPerMinute", "1"));
        Task<HttpResponseMessage> Call(string endPoint)
        {
            var client = DalanApp.From(NoJar(app), endPoint);
            return door switch
            {
                "authorize" => client.PostAsJsonAsync("/oauth/authorize", new { query = Query() }, Cancel),
                "userinfo" => client.GetAsync("/oauth/userinfo", Cancel),
                "revoke" => client.PostAsync("/oauth/revoke", Form(("token", "x")), Cancel),
                _ => client.PostAsJsonAsync("/oauth/logout", new { query = "" }, Cancel),
            };
        }

        var first = await Call("80.7.7.7:1000");
        var second = await Call("80.7.7.7:1001");
        var otherAddress = await Call("80.7.7.8:1000");

        Assert.NotEqual(HttpStatusCode.TooManyRequests, first.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.NotNull(second.Headers.RetryAfter);
        Assert.Equal(first.StatusCode, otherAddress.StatusCode);
    }

    [Fact]
    [Trait("Rule", "AUTH-71")]
    public async Task AUTH71_a_wrong_secret_and_an_unknown_client_or_token_get_the_same_answer()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var (browser, _) = await app.LoginAsync();
        var tokens = await TokensAsync(app, await CodeAsync(browser, Query()), secret);
        var accessToken = tokens.GetProperty("access_token").GetString()!;
        (await Server(app, "shop", secret).PostAsync("/oauth/revoke", Form(("token", accessToken)), Cancel)).EnsureSuccessStatusCode();

        var wrongSecret = await TokenAsync(app, "no-code", "wrong");
        var unknownClient = await TokenAsync(app, "no-code", "wrong", client: "nobody");
        var revokeWrong = await Server(app, "shop", "wrong").PostAsync("/oauth/revoke", Form(("token", "x")), Cancel);
        var revokeUnknown = await Server(app, "nobody", "wrong").PostAsync("/oauth/revoke", Form(("token", "x")), Cancel);
        var revoked = await UserInfoAsync(app, accessToken);
        var unknown = await UserInfoAsync(app, NewVerifier());

        await SameAsync(wrongSecret, unknownClient);
        await SameAsync(revokeWrong, revokeUnknown);
        await SameAsync(revoked, unknown);
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
    }

    [Fact]
    [Trait("Rule", "AUTH-71")]
    public async Task AUTH71_no_code_token_secret_or_verifier_is_written_to_the_log()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var (browser, _) = await app.LoginAsync();
        var code = await CodeAsync(browser, Query(scope: "openid profile offline_access"));
        var tokens = await TokensAsync(app, code, secret);
        var refreshed = await JsonAsync(await Server(app, "shop", secret).PostAsync("/oauth/token",
            Form(("grant_type", "refresh_token"), ("refresh_token", tokens.GetProperty("refresh_token").GetString()!)), Cancel));
        (await UserInfoAsync(app, refreshed.GetProperty("access_token").GetString()!)).EnsureSuccessStatusCode();
        (await Server(app, "shop", secret).PostAsync("/oauth/revoke",
            Form(("token", refreshed.GetProperty("refresh_token").GetString()!)), Cancel)).EnsureSuccessStatusCode();
        (await TokenAsync(app, code, "wrong")).Dispose();

        string[] secrets =
        [
            code, secret, Verifier,
            tokens.GetProperty("access_token").GetString()!, tokens.GetProperty("id_token").GetString()!,
            tokens.GetProperty("refresh_token").GetString()!, refreshed.GetProperty("access_token").GetString()!,
            refreshed.GetProperty("refresh_token").GetString()!, refreshed.GetProperty("id_token").GetString()!,
        ];
        var log = string.Join('\n', app.Logs.Lines.Select(line => line.Text));

        Assert.NotEmpty(app.Logs.Lines);
        foreach (var value in secrets)
        {
            Assert.DoesNotContain(value, log, StringComparison.Ordinal);
            Assert.DoesNotContain(Uri.EscapeDataString(value), log, StringComparison.Ordinal);
        }
    }

    // ---- helpers ----

    private const string Callback = "https://levelwise.example/auth/callback";
    private static readonly string[] Callbacks = [Callback];
    private static readonly string[] AppScopes = ["openid", "profile"];

    private static HttpClient Server(DalanApp app) => DalanApp.From(NoJar(app), "80.1.2.3:44000");

    private static HttpClient Server(DalanApp app, string client, string secret)
    {
        var server = Server(app);
        server.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Uri.EscapeDataString(client)}:{Uri.EscapeDataString(secret)}")));
        return server;
    }

    private static FormUrlEncodedContent Form(params (string Key, string Value)[] values) =>
        new(values.Select(pair => new KeyValuePair<string, string>(pair.Key, pair.Value)));

    private static async Task SameAsync(HttpResponseMessage one, HttpResponseMessage other)
    {
        Assert.Equal(one.StatusCode, other.StatusCode);
        Assert.Equal(one.Headers.WwwAuthenticate.ToString(), other.Headers.WwwAuthenticate.ToString());
        Assert.Equal(await one.Content.ReadAsStringAsync(Cancel), await other.Content.ReadAsStringAsync(Cancel));
    }

    private static async Task<string> AppAsync(HttpClient owner, string type)
    {
        var response = await owner.PostAsJsonAsync("/api/oauth/apps", new
        {
            name = "Levelwise",
            client_type = type,
            redirect_uris = Callbacks,
            scopes = AppScopes,
        }, Cancel);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await JsonAsync(response)).GetProperty("client_id").GetString()!;
    }

    private static string AppQuery(string clientId) => Query(clientId, Callback);

    private static Task<HttpResponseMessage> AppTokenAsync(DalanApp app, string clientId, string code, string? secret)
    {
        var form = new List<(string, string)>
        {
            ("grant_type", "authorization_code"), ("code", code), ("redirect_uri", Callback), ("code_verifier", Verifier),
            ("client_id", clientId),
        };
        if (secret is not null) form.Add(("client_secret", secret));
        return Server(app).PostAsync("/oauth/token", Form([.. form]), Cancel);
    }
}
