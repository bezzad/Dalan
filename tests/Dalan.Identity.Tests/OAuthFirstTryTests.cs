using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using static Dalan.Identity.Tests.Http;
using static Dalan.Identity.Tests.OAuth;

namespace Dalan.Identity.Tests;

/// <summary>
/// m332: Login with Dalan works the first time for a generic OpenID Connect library. AUTH-73: RS256 ID tokens, chosen per
/// client, both kinds of key in the JWKS. AUTH-74: a refused callback URL names itself and the rule.
/// </summary>
public class OAuthFirstTryTests(PostgresServer postgres)
{
    private const string Callback = "https://levelwise.example/auth/callback";
    private static readonly string[] Callbacks = [Callback];
    private static readonly string[] EmailScopes = ["openid", "email", "profile"];

    private sealed class TestServerRetriever(HttpClient server) : IDocumentRetriever
    {
        public Task<string> GetDocumentAsync(string address, CancellationToken cancel) =>
            server.GetStringAsync(new Uri(address).PathAndQuery, cancel);
    }

    [Fact]
    [Trait("Rule", "AUTH-73")]
    public async Task AUTH73_a_new_app_gets_rs256_and_a_generic_library_checks_it_from_the_discovery_alone()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await OwnerAsync(app);
        var made = await JsonAsync(await owner.PostAsJsonAsync("/api/oauth/apps", new
        {
            name = "Levelwise", client_type = "confidential", redirect_uris = Callbacks, scopes = EmailScopes,
        }, Cancel));
        var clientId = made.GetProperty("client_id").GetString()!;
        var secret = made.GetProperty("secret").GetString()!;
        var (browser, _) = await app.LoginAsync("Sara");
        var manager = new ConfigurationManager<OpenIdConnectConfiguration>(
            $"{Issuer}/.well-known/openid-configuration", new OpenIdConnectConfigurationRetriever(), new TestServerRetriever(NoJar(app)));

        var config = await manager.GetConfigurationAsync(Cancel);
        var code = await CodeAsync(browser, Query(clientId, Callback, nonce: "n-73"));
        var tokens = await TokensAsync(app, code, secret, clientId, Callback);
        var idToken = tokens.GetProperty("id_token").GetString()!;
        var principal = new JwtSecurityTokenHandler { MapInboundClaims = false }.ValidateToken(idToken, new TokenValidationParameters
        {
            ValidIssuer = config.Issuer,
            ValidAudience = clientId,
            IssuerSigningKeys = config.SigningKeys,
            // What PocketBase and many older libraries accept: RS256 only.
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ValidateLifetime = false,
        }, out var token);

        Assert.Equal("RS256", made.GetProperty("id_token_alg").GetString());
        Assert.Equal("RS256", ((JwtSecurityToken)token).Header.Alg);
        Assert.Contains(config.SigningKeys, key => key.KeyId == ((JwtSecurityToken)token).Header.Kid && key is RsaSecurityKey);
        Assert.Equal(["RS256", "ES256"], config.IdTokenSigningAlgValuesSupported);
        Assert.Equal("n-73", principal.FindFirst("nonce")?.Value);
    }

    [Fact]
    [Trait("Rule", "AUTH-73")]
    public async Task AUTH73_the_jwks_has_an_rsa_and_an_ec_key_and_no_private_part()
    {
        await using var app = await StartSitesAsync(postgres);

        var raw = await NoJar(app).GetStringAsync("/oauth/jwks", Cancel);
        var keys = JsonElement.Parse(raw).GetProperty("keys").EnumerateArray().ToList();

        var rsa = Assert.Single(keys, key => key.GetProperty("kty").GetString() == "RSA");
        var ec = Assert.Single(keys, key => key.GetProperty("kty").GetString() == "EC");
        Assert.Equal("RS256", rsa.GetProperty("alg").GetString());
        Assert.Equal("sig", rsa.GetProperty("use").GetString());
        Assert.Equal("AQAB", rsa.GetProperty("e").GetString());
        Assert.True(rsa.GetProperty("n").GetString()!.Length >= 342, "a 2048 bit modulus");
        Assert.False(rsa.TryGetProperty("crv", out _));
        Assert.Equal("ES256", ec.GetProperty("alg").GetString());
        Assert.False(ec.TryGetProperty("n", out _));
        foreach (var part in new[] { "\"d\"", "\"p\"", "\"q\"", "\"dp\"", "\"dq\"", "\"qi\"" })
            Assert.DoesNotContain(part, raw, StringComparison.Ordinal);
        // The kid is the RFC 7638 thumbprint, as the library computes it.
        var jwk = new JsonWebKey(rsa.GetRawText());
        Assert.Equal(Base64UrlEncoder.Encode(jwk.ComputeJwkThumbprint()), jwk.Kid);
        // The RSA private key is sealed in the database, never plain PKCS#8.
        var sealedKey = await PostgresServer.ScalarAsync<byte[]>(app.ConnectionString,
            $"SELECT private_key FROM identity.oauth_keys WHERE alg = 'RS256'");
        using var probe = System.Security.Cryptography.RSA.Create();
        Assert.ThrowsAny<System.Security.Cryptography.CryptographicException>(() => probe.ImportPkcs8PrivateKey(sealedKey, out _));
    }

    [Fact]
    [Trait("Rule", "AUTH-73")]
    public async Task AUTH73_an_old_client_keeps_es256_and_the_owner_picks_the_algorithm()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, secret) = await ClientAsync(app);
        // As the migration leaves a client made before this rule.
        await UseEs256Async(app);
        var (browser, _) = await app.LoginAsync("Sara");
        const string path = "/api/oauth/clients/shop/rules";
        object Rules(string? alg) => new
        {
            account_policy = "ANY_DALAN_ACCOUNT", method_policy = "ANY_SUPPORTED_METHOD", max_auth_age = (int?)null, phone_allowed = false,
            id_token_alg = alg,
        };
        async Task<string> AlgAsync() =>
            new JsonWebToken((await TokensAsync(app, await CodeAsync(browser, Query()), secret)).GetProperty("id_token").GetString()).Alg;

        var old = await AlgAsync();
        var listed = (await JsonAsync(await owner.GetAsync("/api/oauth/clients", Cancel))).GetProperty("clients")[0];
        var toRs = await owner.PutAsJsonAsync(path, Rules("RS256"), Cancel);
        var afterRs = await AlgAsync();
        var keep = await owner.PutAsJsonAsync(path, Rules(null), Cancel);
        var afterKeep = await AlgAsync();
        var wrong = await owner.PutAsJsonAsync(path, Rules("PS256"), Cancel);
        var none = await owner.PutAsJsonAsync(path, Rules("none"), Cancel);
        var toEs = await owner.PutAsJsonAsync(path, Rules("ES256"), Cancel);
        var afterEs = await AlgAsync();

        Assert.Equal("ES256", old);
        Assert.Equal("ES256", listed.GetProperty("id_token_alg").GetString());
        Assert.Equal(HttpStatusCode.OK, toRs.StatusCode);
        Assert.Equal("RS256", (await JsonAsync(toRs)).GetProperty("id_token_alg").GetString());
        Assert.Equal("RS256", afterRs);
        // Leaving it out keeps it.
        Assert.Equal(HttpStatusCode.OK, keep.StatusCode);
        Assert.Equal("RS256", afterKeep);
        Assert.Equal("invalid_id_token_alg", await ErrorCodeAsync(wrong));
        Assert.Equal("invalid_id_token_alg", await ErrorCodeAsync(none));
        Assert.Equal("ES256", afterEs);
    }

    [Fact]
    [Trait("Rule", "AUTH-73")]
    public async Task AUTH73_a_logout_hint_signed_with_rs256_is_read()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, secret) = await ClientAsync(app);
        var (browser, _) = await app.LoginAsync("Sara");
        var idToken = (await TokensAsync(app, await CodeAsync(browser, Query()), secret)).GetProperty("id_token").GetString()!;
        var keys = new JsonWebKeySet(await NoJar(app).GetStringAsync("/oauth/jwks", Cancel)).GetSigningKeys();

        var check = await new JsonWebTokenHandler().ValidateTokenAsync(idToken, new TokenValidationParameters
        {
            ValidIssuer = Issuer, ValidAudience = "shop", IssuerSigningKeys = keys, ValidateLifetime = false,
        });

        Assert.True(check.IsValid, check.Exception?.Message);
        Assert.Equal("RS256", ((JsonWebToken)check.SecurityToken).Alg);
    }

    [Theory]
    [Trait("Rule", "AUTH-74")]
    [InlineData("https://levelwise.example/cb#x", "#")]
    [InlineData("http://levelwise.example/cb", "https")]
    [InlineData("levelwise.example/cb", "full")]
    public async Task AUTH74_a_refused_callback_url_names_itself_and_the_rule(string address, string rule)
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await OwnerAsync(app);

        var response = await owner.PostAsJsonAsync("/api/oauth/apps", new
        {
            name = "Levelwise", client_type = "confidential", redirect_uris = new[] { Callback, address },
        }, Cancel);
        var body = await JsonAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_redirect_uri", body.GetProperty("error").GetString());
        Assert.Contains(address, body.GetProperty("message").GetString(), StringComparison.Ordinal);
        Assert.Contains(rule, body.GetProperty("message").GetString(), StringComparison.Ordinal);
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(app.ConnectionString, "SELECT count(*) FROM identity.oauth_clients"));
    }

    [Fact]
    [Trait("Rule", "AUTH-74")]
    public async Task AUTH74_a_site_client_lists_its_return_origins_for_the_dashboard()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await ClientAsync(app);

        var client = (await JsonAsync(await owner.GetAsync("/api/oauth/clients", Cancel))).GetProperty("clients")[0];
        var discovery = await NoJar(app).GetFromJsonAsync<JsonElement>("/.well-known/openid-configuration", Cancel);

        Assert.Equal([$"https://shop.{Domain}"], client.GetProperty("return_origins").EnumerateArray().Select(v => v.GetString()));
        // The dashboard's issuer (Admin:SiteUrl) is the discovery's.
        Assert.Equal(Issuer, discovery.GetProperty("issuer").GetString());
    }

    // ---- AUTH-76 recent sign-ins and Test login ----

    [Fact]
    [Trait("Rule", "AUTH-76")]
    public async Task AUTH76_recent_sign_ins_show_what_failed_and_never_a_secret_or_a_code()
    {
        await using var app = await StartSitesAsync(postgres, ("Identity:OAuthSignInLog", "4"));
        var (owner, clientId, secret) = await AppAsync(app);
        var (other, _) = await app.LoginAsync("Other");
        var (browser, _) = await app.LoginAsync("Sara");

        var code = await CodeAsync(browser, Query(clientId, Callback, state: "st-a") + "&dalan_account=ANY_DALAN_ACCOUNT&prompt=consent");
        var wrong = await TokenAsync(app, code, "not-the-secret", clientId, Callback);
        var raw = await (await owner.GetAsync($"/api/oauth/clients/{clientId}/sign-ins", Cancel)).Content.ReadAsStringAsync(Cancel);
        var rows = JsonElement.Parse(raw).GetProperty("sign_ins").EnumerateArray().ToList();
        var forOther = await other.GetAsync($"/api/oauth/clients/{clientId}/sign-ins", Cancel);
        for (var i = 0; i < 5; i++) await TokenAsync(app, "x", "y", clientId, Callback);
        var capped = (await JsonAsync(await owner.GetAsync($"/api/oauth/clients/{clientId}/sign-ins", Cancel))).GetProperty("sign_ins");

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        var newest = rows[0];
        Assert.Equal("token", newest.GetProperty("step").GetString());
        Assert.Equal("invalid_client", newest.GetProperty("result").GetString());
        Assert.Equal(Callback, newest.GetProperty("redirect_uri").GetString());
        var ok = Assert.Single(rows, row => row.GetProperty("step").GetString() == "authorize" && row.GetProperty("result").GetString() == "ok");
        Assert.Equal("openid profile", ok.GetProperty("scopes").GetString());
        Assert.Contains("dalan_account=ANY_DALAN_ACCOUNT", ok.GetProperty("asked").GetString(), StringComparison.Ordinal);
        Assert.Contains("prompt=consent", ok.GetProperty("asked").GetString(), StringComparison.Ordinal);
        Assert.Contains(rows, row => row.GetProperty("result").GetString() == "consent");
        Assert.DoesNotContain(code, raw, StringComparison.Ordinal);
        Assert.DoesNotContain(secret, raw, StringComparison.Ordinal);
        Assert.DoesNotContain("not-the-secret", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("st-a", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("n-1", raw, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, forOther.StatusCode);
        Assert.Equal(4, capped.GetArrayLength());
        var unsafeAddress = Callback + "?code=private-code&state=private-state";
        var bad = await AuthorizeAsync(browser, Query(clientId, unsafeAddress, scope: "openid private-scope") + "&prompt=private-prompt");
        var problem = await bad.Content.ReadAsStringAsync(Cancel);
        var after = await owner.GetStringAsync($"/api/oauth/clients/{clientId}/sign-ins", Cancel);
        Assert.DoesNotContain("private-", problem, StringComparison.Ordinal);
        Assert.DoesNotContain("private-", after, StringComparison.Ordinal);
        Assert.Contains("invalid_redirect_uri", after, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "AUTH-76")]
    public async Task AUTH76_test_login_shows_the_decoded_claims_or_the_missing_step_and_never_a_token()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, clientId, _) = await AppAsync(app);
        object Rules(string account) => new
        {
            account_policy = account, method_policy = "ANY_SUPPORTED_METHOD", max_auth_age = (int?)null, phone_allowed = false,
        };

        (await owner.PutAsJsonAsync($"/api/oauth/clients/{clientId}/rules", Rules("VERIFIED_EMAIL"), Cancel)).EnsureSuccessStatusCode();
        var missing = await JsonAsync(await owner.PostAsync($"/api/oauth/clients/{clientId}/test", null, Cancel));
        (await owner.PutAsJsonAsync($"/api/oauth/clients/{clientId}/rules", Rules("ANY_DALAN_ACCOUNT"), Cancel)).EnsureSuccessStatusCode();
        var response = await owner.PostAsync($"/api/oauth/clients/{clientId}/test", null, Cancel);
        var raw = await response.Content.ReadAsStringAsync(Cancel);
        var passed = JsonElement.Parse(raw);
        var (other, _) = await app.LoginAsync("Other");

        Assert.Equal("step", missing.GetProperty("result").GetString());
        Assert.Equal("account", missing.GetProperty("step").GetProperty("reason").GetString());
        Assert.Equal("VERIFIED_EMAIL", missing.GetProperty("claims").GetProperty($"{Issuer}/policy").GetProperty("account_requirement").GetString());
        Assert.False(missing.GetProperty("claims").GetProperty($"{Issuer}/policy").GetProperty("account_satisfied").GetBoolean());
        Assert.Equal("ok", passed.GetProperty("result").GetString());
        var claims = passed.GetProperty("claims");
        Assert.Equal(Issuer, claims.GetProperty("iss").GetString());
        Assert.Equal(clientId, claims.GetProperty("aud").GetString());
        Assert.Matches("^[A-Za-z0-9_-]{43}$", claims.GetProperty("sub").GetString());
        Assert.Equal("Builder", claims.GetProperty("name").GetString());
        Assert.Equal("RS256", passed.GetProperty("alg").GetString());
        Assert.DoesNotMatch(@"eyJ[\w-]+\.[\w-]+\.[\w-]+", raw);
        Assert.False(passed.TryGetProperty("access_token", out _));
        Assert.False(claims.TryGetProperty("phone_number", out _));
        Assert.Empty((await JsonAsync(await owner.GetAsync("/api/account/allowed-sites", Cancel))).GetProperty("sites").EnumerateArray());
        Assert.False(passed.TryGetProperty("id_token", out _));
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/oauth/clients/{clientId}/test", null, Cancel)).StatusCode);
    }

    [Fact]
    [Trait("Rule", "AUTH-76")]
    public async Task AUTH76_preview_needs_an_explicit_email_choice_and_respects_the_phone_switch()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, userId) = await OwnerAsync(app, "shop");
        await TurnOnAsync(owner, "shop");
        await PostgresServer.ExecuteAsync(app.ConnectionString,
            $"UPDATE identity.users SET email = 'builder@example.com', email_verified_at = now() WHERE id = {userId}");
        const string path = "/api/oauth/clients/shop/test";

        var initial = (await JsonAsync(await owner.PostAsync(path, null, Cancel))).GetProperty("claims");
        var asked = (await JsonAsync(await owner.PostAsync(path + "?email=true&phone=true", null, Cancel))).GetProperty("claims");

        Assert.False(initial.TryGetProperty("email", out _));
        Assert.False(initial.TryGetProperty("phone_number", out _));
        Assert.Equal("builder@example.com", asked.GetProperty("email").GetString());
        Assert.True(asked.GetProperty("email_verified").GetBoolean());
        Assert.False(asked.TryGetProperty("phone_number", out _));
    }

    // ---- AUTH-77 clear errors ----

    [Fact]
    [Trait("Rule", "AUTH-77")]
    public async Task AUTH77_an_unregistered_callback_url_shows_what_was_sent_and_what_is_registered()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, clientId, _) = await AppAsync(app);
        var (browser, _) = await app.LoginAsync("Sara");

        var response = await AuthorizeAsync(browser, Query(clientId, Callback + "/"));
        var body = await JsonAsync(response);
        var unknown = await JsonAsync(await AuthorizeAsync(browser, Query("dln_AAAAAAAAAAAAAAAAAAAAAA", Callback)));
        var siteOff = await JsonAsync(await AuthorizeAsync(browser, Query("nosuchsite")));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_redirect_uri", body.GetProperty("error").GetString());
        Assert.Equal(Callback + "/", body.GetProperty("redirect_uri").GetString());
        Assert.Equal([Callback], body.GetProperty("accepted").EnumerateArray().Select(v => v.GetString()));
        Assert.Contains("slash", body.GetProperty("message").GetString(), StringComparison.Ordinal);
        Assert.Equal("invalid_client", unknown.GetProperty("error").GetString());
        Assert.Equal("dln_AAAAAAAAAAAAAAAAAAAAAA", unknown.GetProperty("client_id").GetString());
        Assert.Contains("client_id", unknown.GetProperty("message").GetString(), StringComparison.Ordinal);
        Assert.Equal("invalid_client", siteOff.GetProperty("error").GetString());
    }

    [Fact]
    [Trait("Rule", "AUTH-77")]
    public async Task AUTH77_a_site_client_refusal_names_the_accepted_forms()
    {
        await using var app = await StartSitesAsync(postgres);
        await ClientAsync(app);
        var (browser, _) = await app.LoginAsync("Sara");

        var body = await JsonAsync(await AuthorizeAsync(browser, Query(redirect: "https://evil.example/cb")));

        Assert.Equal("invalid_redirect_uri", body.GetProperty("error").GetString());
        Assert.Equal(["https://shop." + Domain + "/…", "http://localhost:<port>/…"],
            body.GetProperty("accepted").EnumerateArray().Select(v => v.GetString()));
    }

    [Fact]
    [Trait("Rule", "AUTH-77")]
    public async Task AUTH77_no_pkce_goes_back_with_what_to_add()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, clientId, _) = await AppAsync(app);
        var (browser, _) = await app.LoginAsync("Sara");

        var back = Params(await RedirectAsync(await AuthorizeAsync(browser, Query(clientId, Callback, challenge: null, method: null))));
        var plain = Params(await RedirectAsync(await AuthorizeAsync(browser, Query(clientId, Callback, method: "plain"))));

        Assert.Equal("invalid_request", back["error"]);
        Assert.Contains("code_challenge", back["error_description"], StringComparison.Ordinal);
        Assert.Contains("S256", plain["error_description"], StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "AUTH-77")]
    public async Task AUTH77_the_token_step_names_the_part_that_failed()
    {
        await using var app = await StartSitesAsync(postgres);
        var (_, clientId, secret) = await AppAsync(app);
        var (browser, _) = await app.LoginAsync("Sara");
        async Task<string> DescriptionAsync(HttpResponseMessage response) =>
            (await JsonAsync(response)).GetProperty("error_description").GetString()!;
        Task<string> CodeNowAsync(string state) => CodeAsync(browser, Query(clientId, Callback, state: state));

        var noAuth = await DescriptionAsync(await DalanApp.From(NoJar(app), "80.1.2.3:44000").PostAsync("/oauth/token",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["grant_type"] = "authorization_code", ["code"] = "x" }), Cancel));
        var unknown = await DescriptionAsync(await TokenAsync(app, "x", secret, "dln_AAAAAAAAAAAAAAAAAAAAAA", Callback));
        var wrongSecret = await DescriptionAsync(await TokenAsync(app, "x", "wrong", clientId, Callback));
        var verifier = await DescriptionAsync(await TokenAsync(app, await CodeNowAsync("s1"), secret, clientId, Callback, verifier: NewVerifier()));
        var redirect = await DescriptionAsync(await TokenAsync(app, await CodeNowAsync("s2"), secret, clientId, Callback + "/"));
        var used = await CodeNowAsync("s3");
        await TokenAsync(app, used, secret, clientId, Callback);
        var again = await DescriptionAsync(await TokenAsync(app, used, secret, clientId, Callback));

        Assert.Contains("client authentication", noAuth, StringComparison.Ordinal);
        Assert.Contains("client_id", unknown, StringComparison.Ordinal);
        // AUTH-71: a wrong secret and an unknown client get the same answer, which names both causes.
        Assert.Contains("client_secret is wrong", wrongSecret, StringComparison.Ordinal);
        Assert.Equal(unknown, wrongSecret);
        Assert.Contains("code_verifier", verifier, StringComparison.Ordinal);
        Assert.Contains("redirect_uri", redirect, StringComparison.Ordinal);
        Assert.Contains("used", again, StringComparison.Ordinal);
        foreach (var text in new[] { noAuth, unknown, wrongSecret, verifier, redirect, again })
            Assert.DoesNotContain(secret, text, StringComparison.Ordinal);
    }

    /// <summary>A confidential app of a new builder: the builder's browser, its id and its secret.</summary>
    private static async Task<(HttpClient Owner, string ClientId, string Secret)> AppAsync(DalanApp app)
    {
        var (owner, _) = await OwnerAsync(app);
        var made = await JsonAsync(await owner.PostAsJsonAsync("/api/oauth/apps", new
        {
            name = "Levelwise", client_type = "confidential", redirect_uris = Callbacks, scopes = EmailScopes,
        }, Cancel));
        return (owner, made.GetProperty("client_id").GetString()!, made.GetProperty("secret").GetString()!);
    }
}
