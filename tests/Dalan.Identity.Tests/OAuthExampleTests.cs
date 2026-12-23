extern alias LoginExample;

using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using Dalan.Testing;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using static Dalan.Identity.Tests.Http;
using static Dalan.Identity.Tests.OAuth;

namespace Dalan.Identity.Tests;

/// <summary>
/// CLI-191: every example of the public docs (client/examples/sign-in-with-dalan) logs a person in against a real Dalan server
/// on a real port: the TypeScript server and the browser app run in Node, the cURL script in bash, the ASP.NET Core app with
/// Microsoft's OpenIdConnect handler. Only the person's part (Dalan's login and consent page) is played by the test.
/// AUTH-72: the CORS answers a browser app needs, and no more.
/// </summary>
public class OAuthExampleTests(PostgresServer postgres)
{
    private static readonly string Examples = Path.Combine(AppContext.BaseDirectory, "Examples");
    private const string Spa = "https://spa.example";

    [Fact]
    [Trait("Rule", "CLI-191")]
    public async Task CLI191_the_typescript_server_example_logs_a_person_in()
    {
        await using var dalan = await RealDalan.StartAsync(postgres);
        var (clientId, secret) = await dalan.AppAsync("confidential", ["http://127.0.0.1/callback"], []);
        var person = await dalan.PersonAsync();
        var port = FreePort();
        var site = $"http://127.0.0.1:{port}";

        using var server = Node(Path.Combine(Examples, "node", "server.ts"), [], new()
        {
            ["DALAN_ISSUER"] = dalan.Issuer, ["DALAN_CLIENT_ID"] = clientId, ["DALAN_CLIENT_SECRET"] = secret!,
            ["PORT"] = $"{port}", ["CALLBACK_URL"] = $"{site}/callback",
        });
        Assert.StartsWith("Listening on", await server.LineAsync(), StringComparison.Ordinal);
        using var browser = Browser(site);
        var start = await browser.GetAsync("/login", Cancel);
        var back = await dalan.AllowAsync(person, start.Headers.Location!);
        var answer = await browser.GetAsync(back.PathAndQuery, Cancel);
        var body = await answer.Content.ReadAsStringAsync(Cancel);
        var again = await browser.GetAsync(back.PathAndQuery, Cancel);

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        var claims = JsonElement.Parse(body);
        Assert.Equal(await dalan.SubAsync(person, clientId, secret, $"{site}/callback"), claims.GetProperty("sub").GetString());
        Assert.Equal("Sara", claims.GetProperty("name").GetString());
        // The login is spent: the same answer again is refused, never a second login.
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
    }

    [Fact]
    [Trait("Rule", "CLI-191")]
    [Trait("Rule", "AUTH-72")]
    public async Task CLI191_the_browser_example_logs_a_person_in_with_no_secret()
    {
        await using var dalan = await RealDalan.StartAsync(postgres);
        var (clientId, _) = await dalan.AppAsync("public", [$"{Spa}/callback"], []);
        var person = await dalan.PersonAsync();
        var config = JsonSerializer.Serialize(new { issuer = dalan.Issuer, clientId, redirectUri = $"{Spa}/callback" });
        var app = Path.Combine(Examples, "browser", "app.js");

        using var page = Node(Path.Combine(Examples, "browser-harness.mjs"), [app, config], []);
        var authorize = await page.LineAsync();
        Assert.StartsWith("AUTHORIZE ", authorize, StringComparison.Ordinal);
        var back = await dalan.AllowAsync(person, new Uri(authorize["AUTHORIZE ".Length..]));
        await page.WriteLineAsync(back.ToString());
        var result = await page.LineAsync();

        Assert.StartsWith("CLAIMS ", result, StringComparison.Ordinal);
        var claims = JsonElement.Parse(result["CLAIMS ".Length..]);
        Assert.Equal(await dalan.SubAsync(person, clientId, null, $"{Spa}/callback"), claims.GetProperty("sub").GetString());
        Assert.Equal(clientId, claims.GetProperty("aud").GetString());
        // No secret anywhere in the browser code: a page can keep none.
        Assert.DoesNotContain("client_secret", await File.ReadAllTextAsync(app, Cancel), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Rule", "CLI-191")]
    public async Task CLI191_the_curl_example_logs_a_person_in()
    {
        await using var dalan = await RealDalan.StartAsync(postgres);
        var (clientId, _) = await dalan.AppAsync("public", [$"{Spa}/callback"], []);
        var person = await dalan.PersonAsync();

        using var script = Run("bash", [Path.Combine(Examples, "curl", "login.sh")], new()
        {
            ["DALAN"] = dalan.Issuer, ["CLIENT_ID"] = clientId, ["REDIRECT_URI"] = $"{Spa}/callback",
        });
        Assert.Equal("Open this address in a browser:", await script.LineAsync());
        var back = await dalan.AllowAsync(person, new Uri(await script.LineAsync()));
        await script.WriteLineAsync(back.ToString());
        var userInfo = JsonElement.Parse(await script.LineAsync());

        Assert.Equal(await dalan.SubAsync(person, clientId, null, $"{Spa}/callback"), userInfo.GetProperty("sub").GetString());
        Assert.Equal("Sara", userInfo.GetProperty("name").GetString());
    }

    [Fact]
    [Trait("Rule", "CLI-191")]
    public async Task CLI191_the_aspnet_core_example_logs_a_person_in_and_out()
    {
        await using var dalan = await RealDalan.StartAsync(postgres);
        var (clientId, secret) = await dalan.AppAsync("confidential", ["https://localhost/signin-oidc"], ["https://localhost/signout-callback-oidc"]);
        var person = await dalan.PersonAsync();
        await using var site = new WebApplicationFactory<LoginExample::Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Dalan:Issuer", dalan.Issuer);
            builder.UseSetting("Dalan:ClientId", clientId);
            builder.UseSetting("Dalan:ClientSecret", secret);
            // The test server of Dalan has no TLS; the example itself keeps the handler's https rule.
            builder.ConfigureTestServices(services => services.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme,
                options => options.RequireHttpsMetadata = false));
        });
        using var browser = site.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });

        var start = await browser.GetAsync("/", Cancel);
        var back = await dalan.AllowAsync(person, start.Headers.Location!);
        var signedIn = await browser.GetAsync(back.PathAndQuery, Cancel);
        var home = await browser.GetAsync("/", Cancel);
        var logout = await browser.GetAsync("/logout", Cancel);

        Assert.Equal(HttpStatusCode.Redirect, signedIn.StatusCode);
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        var claims = await JsonAsync(home);
        Assert.Equal(await dalan.SubAsync(person, clientId, secret, "https://localhost/signin-oidc"), claims.GetProperty("sub").GetString());
        Assert.Equal("Sara", claims.GetProperty("name").GetString());
        var end = logout.Headers.Location!;
        Assert.Equal($"{dalan.Issuer}/oauth/logout", end.GetLeftPart(UriPartial.Path));
        var query = Params(end);
        Assert.Equal("https://localhost/signout-callback-oidc", query["post_logout_redirect_uri"]);
        Assert.Equal(clientId, Claims(query["id_token_hint"]).GetProperty("aud").GetString());
    }

    [Fact]
    [Trait("Rule", "AUTH-72")]
    public async Task AUTH72_only_a_public_app_on_its_own_origin_reads_the_token_answer()
    {
        await using var dalan = await RealDalan.StartAsync(postgres);
        var (publicApp, _) = await dalan.AppAsync("public", [$"{Spa}/callback", "http://127.0.0.1/cb"], []);
        var (confidential, secret) = await dalan.AppAsync("confidential", [$"{Spa}/callback"], []);
        using var http = Browser(dalan.Issuer);

        async Task<HttpResponseMessage> PostAsync(string path, string origin, Dictionary<string, string> form)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new FormUrlEncodedContent(form) };
            request.Headers.Add("Origin", origin);
            return await http.SendAsync(request, Cancel);
        }

        var token = new Dictionary<string, string> { ["grant_type"] = "authorization_code", ["code"] = "nope", ["client_id"] = publicApp };
        var mine = await PostAsync("/oauth/token", Spa, token);
        var unsupported = await PostAsync("/oauth/token", Spa, new() { ["grant_type"] = "unknown", ["client_id"] = publicApp });
        var loopback = await PostAsync("/oauth/token", "http://127.0.0.1:5173", token);
        var evil = await PostAsync("/oauth/token", "https://evil.example", token);
        var fragment = await PostAsync("/oauth/token", Spa + "#fragment", token);
        var path = await PostAsync("/oauth/token", Spa + "/callback", token);
        var otherPort = await PostAsync("/oauth/token", "https://spa.example:8443", token);
        var plain = await PostAsync("/oauth/token", "http://spa.example", token);
        var revoke = await PostAsync("/oauth/revoke", Spa, new() { ["token"] = "nope", ["client_id"] = publicApp });
        var withSecret = await PostAsync("/oauth/token", Spa,
            new() { ["grant_type"] = "authorization_code", ["code"] = "nope", ["client_id"] = confidential, ["client_secret"] = secret! });
        using var discovery = new HttpRequestMessage(HttpMethod.Get, "/.well-known/openid-configuration");
        discovery.Headers.Add("Origin", Spa);
        var open = await http.SendAsync(discovery, Cancel);
        var keys = await http.GetAsync("/oauth/jwks", Cancel);

        // The error itself is readable by the app, so it can show it.
        Assert.Equal(HttpStatusCode.BadRequest, mine.StatusCode);
        Assert.Equal(Spa, Origin(mine));
        Assert.Equal("unsupported_grant_type", await ErrorCodeAsync(unsupported));
        Assert.Equal(Spa, Origin(unsupported));
        Assert.Contains("Origin", mine.Headers.Vary);
        Assert.False(mine.Headers.Contains("Access-Control-Allow-Credentials"));
        Assert.Equal("http://127.0.0.1:5173", Origin(loopback));
        Assert.Null(Origin(evil));
        Assert.Null(Origin(fragment));
        Assert.Null(Origin(path));
        Assert.Null(Origin(otherPort));
        Assert.Null(Origin(plain));
        Assert.Equal(HttpStatusCode.OK, revoke.StatusCode);
        Assert.Equal(Spa, Origin(revoke));
        Assert.Equal(HttpStatusCode.BadRequest, withSecret.StatusCode);
        Assert.Null(Origin(withSecret));
        Assert.Null(Origin(await PostAsync("/oauth/revoke", "https://evil.example", new() { ["token"] = "nope", ["client_id"] = publicApp })));
        Assert.Equal("*", Origin(open));
        Assert.Equal("*", Origin(keys));

        static string? Origin(HttpResponseMessage response) =>
            response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values) ? values.Single() : null;
    }

    /// <summary>Dalan on a real port, with the clock set to the machine's, because the examples check <c>exp</c> with it.</summary>
    private sealed class RealDalan(DalanApp app, string issuer) : IAsyncDisposable
    {
        private static readonly string[] AppScopes = ["openid", "profile"];

        private HttpClient? _builder;

        public string Issuer => issuer;

        public static async Task<RealDalan> StartAsync(PostgresServer postgres)
        {
            var port = FreePort();
            var issuer = $"http://127.0.0.1:{port}";
            var app = new DalanApp(await postgres.NewDatabaseAsync(), new Dictionary<string, string>
            {
                ["Admin:SiteUrl"] = issuer, ["Identity:AdminPhones"] = AdminPhone, ["Sites:Domain"] = Domain, ["Sites:Scheme"] = "https",
            });
            app.Time.SetUtcNow(DateTimeOffset.UtcNow);
            app.UseKestrel(port);
            app.StartServer();
            await app.ReadyAsync();
            return new RealDalan(app, issuer);
        }

        public ValueTask DisposeAsync() => app.DisposeAsync();

        /// <summary>A builder registers an app (the owner API of AUTH-56). Returns its id and, when confidential, its secret.</summary>
        public async Task<(string ClientId, string? Secret)> AppAsync(string type, string[] redirects, string[] logouts)
        {
            if (_builder is null)
            {
                var (admin, _) = await LoginAsync("Owner", AdminPhone);
                var (builder, builderId) = await LoginAsync("Builder", "09121110001");
                (await admin.PostAsJsonAsync($"/api/admin/users/{builderId}/builder", new { approve = true }, Cancel)).EnsureSuccessStatusCode();
                _builder = builder;
            }

            var made = await _builder.PostAsJsonAsync("/api/oauth/apps", new
            {
                name = "Shop", description = "A test app", client_type = type, redirect_uris = redirects, post_logout_redirect_uris = logouts,
                scopes = AppScopes,
            }, Cancel);
            Assert.Equal(HttpStatusCode.Created, made.StatusCode);
            var body = await JsonAsync(made);
            return (body.GetProperty("client_id").GetString()!, body.TryGetProperty("secret", out var secret) ? secret.GetString() : null);
        }

        /// <summary>Sara, logged in to Dalan in her browser.</summary>
        public async Task<HttpClient> PersonAsync() => (await LoginAsync("Sara", "09121110002")).Browser;

        private async Task<(HttpClient Browser, long Id)> LoginAsync(string name, string phone)
        {
            var browser = Browser(issuer);
            var response = await browser.PostAsJsonAsync("/api/dev/login", new { phone, name }, Cancel);
            response.EnsureSuccessStatusCode();
            var user = await JsonAsync(response);
            if (user.GetProperty("admin").GetBoolean() && !user.GetProperty("totp").GetBoolean()) await app.TurnOnTotpAsync(browser);
            return (browser, user.GetProperty("id").GetInt64());
        }

        /// <summary>
        /// Dalan's login page: it posts the query of /oauth/authorize as the app sent it, and the person allows the app. Returns the
        /// address Dalan sends the browser back to.
        /// </summary>
        public async Task<Uri> AllowAsync(HttpClient person, Uri authorize)
        {
            Assert.Equal($"{issuer}/oauth/authorize", authorize.GetLeftPart(UriPartial.Path));
            var query = authorize.Query.TrimStart('?');
            var first = await PostAsync(null);
            var body = await JsonAsync(first);
            if (body.TryGetProperty("consent", out _)) body = await JsonAsync(await PostAsync("allow"));
            Assert.True(body.TryGetProperty("redirect", out var redirect), body.ToString());
            return new Uri(redirect.GetString()!);

            Task<HttpResponseMessage> PostAsync(string? answer)
            {
                var request = new HttpRequestMessage(HttpMethod.Post, "/oauth/authorize") { Content = JsonContent.Create(new { query, answer, email = false }) };
                request.Headers.Add("Origin", issuer);
                return person.SendAsync(request, Cancel);
            }
        }

        /// <summary>The person's <c>sub</c> for this app, by a login of the test's own (the consent is there already).</summary>
        public async Task<string> SubAsync(HttpClient person, string clientId, string? secret, string redirect)
        {
            var verifier = NewVerifier();
            var authorize = QueryHelpers.AddQueryString($"{issuer}/oauth/authorize", new Dictionary<string, string?>
            {
                ["response_type"] = "code", ["client_id"] = clientId, ["redirect_uri"] = redirect, ["scope"] = "openid", ["state"] = "s",
                ["code_challenge"] = Challenge(verifier), ["code_challenge_method"] = "S256",
            });
            var code = Params(await AllowAsync(person, new Uri(authorize)))["code"];
            var form = new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code", ["code"] = code, ["redirect_uri"] = redirect, ["code_verifier"] = verifier, ["client_id"] = clientId,
            };
            if (secret is not null) form["client_secret"] = secret;
            using var server = Browser(issuer);
            var tokens = await server.PostAsync("/oauth/token", new FormUrlEncodedContent(form), Cancel);
            Assert.Equal(HttpStatusCode.OK, tokens.StatusCode);
            return Claims((await JsonAsync(tokens)).GetProperty("id_token").GetString()!).GetProperty("sub").GetString()!;
        }
    }

    /// <summary>A browser for plain http: it keeps cookies (also Secure ones, as the test servers have no TLS) and never follows a redirect.</summary>
    private sealed class Jar() : DelegatingHandler(new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false })
    {
        private readonly Dictionary<string, string> _cookies = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (_cookies.Count > 0) request.Headers.Add("Cookie", string.Join("; ", _cookies.Select(cookie => $"{cookie.Key}={cookie.Value}")));
            var response = await base.SendAsync(request, cancellationToken);
            if (response.Headers.TryGetValues("Set-Cookie", out var lines))
            {
                foreach (var pair in lines.Select(line => line.Split(';')[0]))
                    _cookies[pair[..pair.IndexOf('=', StringComparison.Ordinal)]] = pair[(pair.IndexOf('=', StringComparison.Ordinal) + 1)..];
            }

            return response;
        }
    }

    private static HttpClient Browser(string address) => new(new Jar()) { BaseAddress = new Uri(address) };

    /// <summary>A free port below the range the system gives out by itself (32768 and up on Linux), so no other test takes it
    /// before the example listens on it.</summary>
    private static int FreePort()
    {
        while (true)
        {
            using var listener = new TcpListener(IPAddress.Loopback, Random.Shared.Next(20000, 32000));
            try
            {
                listener.Start();
                return ((IPEndPoint)listener.LocalEndpoint).Port;
            }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.AddressAlreadyInUse)
            {
                // Try another one.
            }
        }
    }

    /// <summary>An example as its reader runs it: Node.js for .ts, .js and .mjs (Node 24 or newer runs TypeScript as it is).</summary>
    private static Running Node(string file, string[] arguments, Dictionary<string, string> environment) =>
        Run("node", [file, .. arguments], environment);

    private static Running Run(string program, string[] arguments, Dictionary<string, string> environment)
    {
        var start = new ProcessStartInfo(program)
        {
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false,
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        foreach (var (key, value) in environment) start.Environment[key] = value;
        return new Running(Process.Start(start)!);
    }

    /// <summary>A running example: its stderr is kept for a failure message; it is stopped at the end of the test.</summary>
    private sealed class Running : IDisposable
    {
        private readonly Process _process;
        private readonly List<string> _errors = [];

        public Running(Process process)
        {
            _process = process;
            process.ErrorDataReceived += (_, line) =>
            {
                if (line.Data is null) return;
                lock (_errors) _errors.Add(line.Data);
            };
            process.BeginErrorReadLine();
        }

        public Task WriteLineAsync(string line) => _process.StandardInput.WriteLineAsync(line);

        /// <summary>The next line the example writes.</summary>
        public async Task<string> LineAsync()
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            var line = await _process.StandardOutput.ReadLineAsync(timeout.Token);
            if (line is null)
            {
                await _process.WaitForExitAsync(Cancel);
                lock (_errors) Assert.Fail($"The example ended with {_process.ExitCode}: {string.Join('\n', _errors)}");
            }

            return line ?? "";
        }

        public void Dispose()
        {
            if (!_process.HasExited) _process.Kill(entireProcessTree: true);
            _process.Dispose();
        }
    }
}
