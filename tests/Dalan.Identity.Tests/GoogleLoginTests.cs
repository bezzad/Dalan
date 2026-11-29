using System.Net;
using System.Text;
using Dalan.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using static Dalan.Identity.Tests.Http;

namespace Dalan.Identity.Tests;

/// <summary>AUTH-54: login with Google, against a fake Google.</summary>
public class GoogleLoginTests(PostgresServer postgres)
{
    private const string StateCookie = "__Host-dalan_google";
    private const string Callback = "https://dalan.test/api/auth/google/callback";

    /// <summary>Plays accounts.google.com, oauth2.googleapis.com and the user info address.</summary>
    private sealed class FakeGoogle : HttpMessageHandler
    {
        public string User { get; set; } = """{"sub":"g-42","name":"Sara Rad","email":"Sara@Example.com","email_verified":true}""";
        public Exception? Down { get; set; }
        public string TokenRequest { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Down is not null) throw Down;
            string body;
            switch (request.RequestUri!.AbsolutePath)
            {
                case "/token":
                    TokenRequest = await request.Content!.ReadAsStringAsync(cancellationToken);
                    body = """{"access_token":"ya29.test","token_type":"Bearer"}""";
                    break;
                case "/userinfo":
                    Assert.Equal("Bearer ya29.test", request.Headers.Authorization?.ToString());
                    body = User;
                    break;
                default:
                    return new HttpResponseMessage(HttpStatusCode.NotFound);
            }

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private async Task<(DalanApp App, FakeGoogle Google)> StartAsync(bool on = true)
    {
        var google = new FakeGoogle();
        var app = new DalanApp(
            await postgres.NewDatabaseAsync(),
            new Dictionary<string, string>
            {
                ["Identity:Google:ClientId"] = on ? "google-client" : "",
                ["Identity:Google:ClientSecret"] = on ? "google-secret" : "",
                ["Identity:Google:CallbackUrl"] = Callback,
                ["Identity:Google:AuthUrl"] = "https://accounts.google.test/o/oauth2/v2/auth",
                ["Identity:Google:TokenUrl"] = "https://oauth2.google.test/token",
                ["Identity:Google:UserInfoUrl"] = "https://openidconnect.google.test/userinfo",
            },
            web => web.ConfigureServices(services =>
                services.ConfigureHttpClientDefaults(client => client.ConfigurePrimaryHttpMessageHandler(() => google))));
        await app.ReadyAsync();
        return (app, google);
    }

    private static HttpClient Browser(DalanApp app) => app.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
    });

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient browser, string extra = "code=abc")
    {
        var start = await browser.GetAsync("/api/auth/google", Cancel);
        var state = QueryHelpers.ParseQuery(start.Headers.Location!.Query)["state"].ToString();
        return await browser.GetAsync($"/api/auth/google/callback?{extra}&state={Uri.EscapeDataString(state)}", Cancel);
    }

    private static string? Location(HttpResponseMessage response) => response.Headers.Location?.OriginalString;

    [Theory]
    [Trait("Rule", "AUTH-54")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AUTH54_settings_say_if_google_login_is_on_and_off_is_404(bool on)
    {
        var (app, _) = await StartAsync(on);
        await using var _app = app;

        var json = await JsonAsync(await Browser(app).GetAsync("/api/auth/settings", Cancel));

        Assert.Equal(on, json.GetProperty("google_login").GetBoolean());
        if (!on)
        {
            Assert.Equal(HttpStatusCode.NotFound, (await Browser(app).GetAsync("/api/auth/google", Cancel)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Browser(app).GetAsync("/api/auth/google/callback?code=a&state=b", Cancel)).StatusCode);
        }
    }

    [Fact]
    [Trait("Rule", "AUTH-54")]
    public async Task AUTH54_start_goes_to_google_with_a_state_cookie()
    {
        var (app, _) = await StartAsync();
        await using var _app = app;

        var response = await Browser(app).GetAsync("/api/auth/google", Cancel);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        Assert.Equal("https://accounts.google.test/o/oauth2/v2/auth", location.GetLeftPart(UriPartial.Path));
        var query = QueryHelpers.ParseQuery(location.Query);
        Assert.Equal("google-client", query["client_id"]);
        Assert.Equal(Callback, query["redirect_uri"]);
        Assert.Equal("code", query["response_type"]);
        Assert.Equal("openid email profile", query["scope"]);
        Assert.Equal(query["state"], CookieValue(response, StateCookie));
        foreach (var flag in (string[])["httponly", "secure", "samesite=lax", "path=/", "max-age=600"])
            Assert.Contains(flag, SetCookie(response, StateCookie)!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Rule", "AUTH-54")]
    [Trait("Rule", "AUTH-53")]
    public async Task AUTH54_new_user_is_made_with_a_proven_email_and_goes_to_sign_up()
    {
        var (app, google) = await StartAsync();
        await using var _app = app;
        var browser = Browser(app);

        var response = await LoginAsync(browser);

        Assert.Equal("/dashboard/profile?signup=1", Location(response));
        Assert.NotNull(SetCookie(response, SessionCookie));
        Assert.Contains("client_secret=google-secret", google.TokenRequest, StringComparison.Ordinal);
        Assert.Contains("grant_type=authorization_code", google.TokenRequest, StringComparison.Ordinal);
        var me = await JsonAsync(await browser.GetAsync("/api/me", Cancel));
        Assert.Equal("Sara Rad", me.GetProperty("name").GetString());
        Assert.Equal("sara@example.com", me.GetProperty("email").GetString());
        Assert.Equal("g-42", await PostgresServer.ScalarAsync<string>(app.ConnectionString, "SELECT google_sub FROM identity.users"));
        Assert.True(await PostgresServer.ScalarAsync<bool>(app.ConnectionString, "SELECT email_verified_at IS NOT NULL FROM identity.users"));

        // The second time is the same account, and not new.
        var again = await LoginAsync(Browser(app));
        Assert.Equal("/", Location(again));
        Assert.Equal(1, await PostgresServer.ScalarAsync<long>(app.ConnectionString, "SELECT count(*) FROM identity.users"));
    }

    [Fact]
    [Trait("Rule", "AUTH-54")]
    public async Task AUTH54_a_known_email_is_the_same_account_and_keeps_its_name()
    {
        var (app, _) = await StartAsync();
        await using var _app = app;
        var id = await PostgresServer.ScalarAsync<long>(app.ConnectionString,
            "INSERT INTO identity.users (email, email_verified_at, display_name, created_at) VALUES ('sara@example.com', now(), 'Sara', now()) RETURNING id");

        var response = await LoginAsync(Browser(app));

        Assert.Equal("/", Location(response));
        Assert.Equal("g-42", await PostgresServer.ScalarAsync<string>(app.ConnectionString, $"SELECT google_sub FROM identity.users WHERE id = {id}"));
        Assert.Equal("Sara", await PostgresServer.ScalarAsync<string>(app.ConnectionString, $"SELECT display_name FROM identity.users WHERE id = {id}"));
    }

    [Fact]
    [Trait("Rule", "AUTH-54")]
    public async Task AUTH54_failures_go_back_to_the_login_page_with_a_code()
    {
        var (app, google) = await StartAsync();
        await using var _app = app;

        var forged = await Browser(app).GetAsync("/api/auth/google/callback?code=abc&state=forged", Cancel);
        Assert.Equal("/?login_error=google_state", Location(forged));

        Assert.Equal("/?login_error=google_denied", Location(await LoginAsync(Browser(app), "error=access_denied")));

        google.User = """{"sub":"g-43","name":"X","email":"x@example.com","email_verified":false}""";
        Assert.Equal("/?login_error=google_no_email", Location(await LoginAsync(Browser(app))));

        google.Down = new HttpRequestException("blocked");
        Assert.Equal("/?login_error=google_unavailable", Location(await LoginAsync(Browser(app))));
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(app.ConnectionString, "SELECT count(*) FROM identity.users"));
    }
}
