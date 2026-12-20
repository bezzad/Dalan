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

    // Rules of the next parts of m332; each becomes a real failing test first in its own PR (rule 9).

    [Fact]
    [Trait("Rule", "CLI-193")]
    public async Task CLI193_a_new_app_that_asks_for_email_starts_with_verified_email()
    {
        await using var app = await StartSitesAsync(postgres);
        var (owner, _) = await OwnerAsync(app);

        var withEmail = await JsonAsync(await owner.PostAsJsonAsync("/api/oauth/apps", new
        {
            name = "Levelwise", client_type = "confidential", redirect_uris = Callbacks, scopes = EmailScopes,
        }, Cancel));
        var without = await JsonAsync(await owner.PostAsJsonAsync("/api/oauth/apps", new
        {
            name = "Forum", client_type = "confidential", redirect_uris = Callbacks,
        }, Cancel));

        Assert.Equal("VERIFIED_EMAIL", withEmail.GetProperty("account_policy").GetString());
        Assert.Equal("ANY_DALAN_ACCOUNT", without.GetProperty("account_policy").GetString());
    }

    [Fact(Skip = "m332 part 3")]
    [Trait("Rule", "AUTH-76")]
    public void AUTH76_recent_sign_ins_of_a_client() { }

    [Fact(Skip = "m332 part 3")]
    [Trait("Rule", "AUTH-77")]
    public void AUTH77_clear_errors_for_a_wrong_setup() { }
}
