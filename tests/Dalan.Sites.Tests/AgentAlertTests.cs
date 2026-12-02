using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Dalan.Notification.Contracts;
using Dalan.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>NTF-18: the agent's security alerts: the server writes the text and the console's revoke link.</summary>
public class AgentAlertTests(PostgresServer postgres)
{
    private const string Token = "AbCdEfGhIjKlMnOpQrStUvWxYz0123456789-_abcde";

    private sealed class FakeAlerts : ISecurityAlerts
    {
        public ConcurrentQueue<(long UserId, SecurityAlert Alert)> Sent { get; } = new();

        /// <summary>Dalan's own alerts (the admin's second factor, "/revoke#...") are not the agent's.</summary>
        public void Send(long userId, SecurityAlert alert)
        {
            if (!alert.Link.StartsWith('/')) Sent.Enqueue((userId, alert));
        }
    }

    private async Task<(DalanApp App, FakeAlerts Alerts)> StartAsync(int perDay = 20)
    {
        var alerts = new FakeAlerts();
        var app = new DalanApp(await postgres.NewDatabaseAsync(), new Dictionary<string, string>
        {
            ["Sites:Domain"] = Domain,
            ["Sites:Scheme"] = "https",
            ["Sites:TunnelUrl"] = "https://tunnel.test",
            ["Sites:AgentAlertsPerDay"] = perDay.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["Identity:AdminPhones"] = AdminPhone,
        }, web => web.ConfigureServices(services => services.Replace(ServiceDescriptor.Singleton<ISecurityAlerts>(alerts))));
        await app.ReadyAsync();
        return (app, alerts);
    }

    private static Task<HttpResponseMessage> AlertAsync(HttpClient agent, string kind, string site, string token = Token) =>
        agent.PostAsJsonAsync("/api/agent/alerts", new { kind, site, token }, Cancel);

    [Fact]
    [Trait("Rule", "NTF-18")]
    public async Task NTF18_an_alert_for_an_own_site_links_to_its_console_revoke_page()
    {
        var (app, alerts) = await StartAsync();
        await using var _ = app;
        var (_, userId, key) = await app.BuilderAsync();
        var agent = app.Agent(key);
        await agent.SessionAsync("homepc");

        Assert.Equal(HttpStatusCode.NoContent, (await AlertAsync(agent, "new_pc", "homepc")).StatusCode);

        var (to, alert) = Assert.Single(alerts.Sent);
        Assert.Equal(userId, to);
        Assert.Equal($"https://homepc.{Domain}/.console/revoke#{Token}", alert.Link);
        Assert.Contains("homepc", alert.Text, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Rule", "NTF-18")]
    [InlineData("hello", "homepc", Token)]
    [InlineData("new_pc", "other", Token)]
    [InlineData("new_pc", "homepc", "short")]
    [InlineData("new_pc", "homepc", "AbCdEfGhIjKlMnOpQrStUvWxYz0123456789-_abc<>")]
    public async Task NTF18_a_bad_kind_token_or_a_site_of_another_user_is_refused(string kind, string site, string token)
    {
        var (app, alerts) = await StartAsync();
        await using var _ = app;
        var (_, _, otherKey) = await app.BuilderAsync("Other");
        await app.Agent(otherKey).SessionAsync("other");
        var (_, _, key) = await app.BuilderAsync();
        var agent = app.Agent(key);
        await agent.SessionAsync("homepc");

        var answer = await AlertAsync(agent, kind, site, token);

        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
        Assert.Equal("bad_alert", await answer.ErrorCodeAsync());
        Assert.Empty(alerts.Sent);
    }

    [Fact]
    [Trait("Rule", "NTF-18")]
    public async Task NTF18_alerts_over_the_daily_limit_are_refused()
    {
        var (app, alerts) = await StartAsync(perDay: 2);
        await using var _ = app;
        var (_, _, key) = await app.BuilderAsync();
        var agent = app.Agent(key);
        await agent.SessionAsync("homepc");
        (await AlertAsync(agent, "new_pc", "homepc")).EnsureSuccessStatusCode();
        (await AlertAsync(agent, "console_passkey", "homepc")).EnsureSuccessStatusCode();

        var third = await AlertAsync(agent, "console_passkey", "homepc");

        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
        Assert.Equal("too_many_alerts", await third.ErrorCodeAsync());
        Assert.Equal(2, alerts.Sent.Count);

        app.Time.Advance(TimeSpan.FromDays(1));
        Assert.Equal(HttpStatusCode.NoContent, (await AlertAsync(agent, "new_pc", "homepc")).StatusCode);
    }
}
