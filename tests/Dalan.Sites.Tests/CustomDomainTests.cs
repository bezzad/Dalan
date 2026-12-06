using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Sites.Domains;
using Dalan.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using static Dalan.Sites.Tests.SitesApp;

namespace Dalan.Sites.Tests;

/// <summary>SITE-48: DNS in the test: what each name has; <see cref="Down"/> plays a resolver that does not answer.</summary>
internal sealed class FakeDns : IDomainLookup
{
    public ConcurrentDictionary<string, string[]> Txt { get; } = new(StringComparer.Ordinal);
    public ConcurrentDictionary<string, HostRecords> Hosts { get; } = new(StringComparer.Ordinal);
    public ConcurrentDictionary<string, string> Zones { get; } = new(StringComparer.Ordinal);
    public bool Down { get; set; }

    public Task<IReadOnlyList<string>?> TxtAsync(string name, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>?>(Down ? null : Txt.GetValueOrDefault(name) ?? []);

    public Task<HostRecords?> AddressAsync(string host, CancellationToken cancellationToken) =>
        Task.FromResult(Down ? null : Hosts.GetValueOrDefault(host) ?? new HostRecords([], []));

    public Task<string?> ZoneAsync(string host, CancellationToken cancellationToken) =>
        Task.FromResult(Down ? null : Zones.GetValueOrDefault(host));

    /// <summary>The records a builder adds for <paramref name="host"/> of <paramref name="site"/>.</summary>
    public void Point(string host, string site, string token)
    {
        Txt["_dalan." + host] = [token];
        Hosts[host] = new HostRecords([$"{site}.{Domain}."], [IPAddress.Parse("10.0.0.1")]);
    }
}

internal sealed class FakeProbe : ICertificateProbe
{
    public bool Ready { get; set; } = true;

    public Task<bool> ReadyAsync(string host, CancellationToken cancellationToken) => Task.FromResult(Ready);
}

/// <summary>SITE-46 to SITE-52, AUTH-55, ADM-33: a site on the builder's own domain.</summary>
public class CustomDomainTests(PostgresServer postgres)
{
    private const string Issuer = "https://dalanet.ir";
    private const string Host = "www.example.ir";

    private sealed record World(DalanApp App, FakeDns Dns, FakeProbe Probe, HttpClient Builder, long BuilderId, HttpClient Agent, string Session, long SiteId)
        : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    /// <summary>A builder with the online site "shop", and fakes for DNS and the certificate.</summary>
    private static async Task<World> StartWorldAsync(PostgresServer postgres, params (string Key, string Value)[] settings)
    {
        var dns = new FakeDns();
        var probe = new FakeProbe();
        var app = await StartAsync(postgres, services =>
        {
            services.AddSingleton<IDomainLookup>(dns);
            services.AddSingleton<ICertificateProbe>(probe);
        }, [("Admin:SiteUrl", Issuer), ("Admin:BotApiUrl", "https://api.dalanet.ir"), .. settings]);
        var (builder, builderId, key) = await app.BuilderAsync();
        var agent = app.Agent(key);
        var session = await agent.SessionAsync("shop");
        var siteId = (await builder.GetFromJsonAsync<JsonElement>("/api/sites", Cancel)).GetProperty("sites")[0].GetProperty("id").GetInt64();
        return new World(app, dns, probe, builder, builderId, agent, session, siteId);
    }

    private static Task<HttpResponseMessage> AddAsync(HttpClient builder, long siteId, string host) =>
        builder.PostAsJsonAsync($"/api/sites/{siteId}/domains", new { host }, Cancel);

    private static async Task<JsonElement> AddedAsync(World world, string host = Host)
    {
        var response = await AddAsync(world.Builder, world.SiteId, host);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    private static async Task<JsonElement> CheckAsync(World world, long domainId)
    {
        var response = await world.Builder.PostAsync($"/api/sites/{world.SiteId}/domains/{domainId}/check", null, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    private static string Token(JsonElement domain) =>
        domain.GetProperty("records").EnumerateArray().Single(r => r.GetProperty("type").GetString() == "TXT").GetProperty("value").GetString()!;

    /// <summary>Adds <see cref="Host"/>, sets its records in DNS and checks it: it is active.</summary>
    private static async Task<JsonElement> ActiveAsync(World world)
    {
        var domain = await AddedAsync(world);
        world.Dns.Point(Host, "shop", Token(domain));
        var check = await CheckAsync(world, domain.GetProperty("id").GetInt64());
        Assert.Equal("active", check.GetProperty("domain").GetProperty("state").GetString());
        return check.GetProperty("domain");
    }

    /// <summary>With the access key (it lives a year), so a test may move the clock by days.</summary>
    private static async Task<JsonElement[]> ListAsync(World world) =>
        [.. (await world.Agent.GetFromJsonAsync<JsonElement>($"/api/sites/{world.SiteId}/domains", Cancel)).GetProperty("domains").EnumerateArray()];

    private static Task<long> AuditAsync(DalanApp app, string action) =>
        PostgresServer.ScalarAsync<long>(app.ConnectionString, $"SELECT count(*) FROM admin.audit_log WHERE action = '{action}'");

    /// <summary>The agent answers the next request with "hello from shop" and returns the path it got.</summary>
    private static async Task<string> AnswerOneAsync(World world)
    {
        var request = Assert.Single(await world.Agent.PollAsync(world.Session));
        (await world.Agent.AnswerAsync(world.Session, request.GetProperty("id").GetInt64(), 200, "hello from shop")).EnsureSuccessStatusCode();
        return request.GetProperty("path").GetString()!;
    }

    private static HttpClient Server(DalanApp app) => DalanApp.From(app.CreateClient(), "127.0.0.1:40000");

    [Theory]
    [Trait("Rule", "SITE-47")]
    [InlineData("WWW.Example.IR.", "www.example.ir")]
    [InlineData("  shop.example.co.ir ", "shop.example.co.ir")]
    [InlineData("فروشگاه.ir", "xn--mgbtj4c7ad63e.ir")]
    public void SITE47_a_good_host_is_kept_in_lower_case(string text, string kept)
    {
        var (host, error) = DomainHost.Normalize(text, ["dalanet.ir", "dalans.ir"]);
        Assert.Equal(kept, host);
        Assert.Null(error);
    }

    [Theory]
    [Trait("Rule", "SITE-47")]
    [InlineData("1.2.3.4", "bad_domain")]
    [InlineData("[::1]", "bad_domain")]
    [InlineData("localhost", "bad_domain")]
    [InlineData("a.localhost", "bad_domain")]
    [InlineData("example", "bad_domain")]
    [InlineData("-a.ir", "bad_domain")]
    [InlineData("a_b.ir", "bad_domain")]
    [InlineData("https://example.ir/x", "bad_domain")]
    [InlineData("example.123", "bad_domain")]
    [InlineData("", "bad_domain")]
    [InlineData("dalanet.ir", "dalan_domain")]
    [InlineData("api.dalanet.ir", "dalan_domain")]
    [InlineData("x.dalans.ir", "dalan_domain")]
    [InlineData("DALANS.IR", "dalan_domain")]
    public void SITE47_bad_and_dalan_hosts_are_refused(string text, string error)
    {
        var (host, refused) = DomainHost.Normalize(text, ["dalanet.ir", "dalans.ir", ""]);
        Assert.Null(host);
        Assert.Equal(error, refused);
    }

    [Fact]
    [Trait("Rule", "SITE-47")]
    public async Task SITE47_the_server_refuses_its_own_hosts_and_the_sites_domain()
    {
        await using var world = await StartWorldAsync(postgres, ("Sites:DemoHost", "demo.test"));
        foreach (var host in (string[])["dalanet.ir", "api.dalanet.ir", "tunnel.test", $"shop.{Domain}", $"a.b.{Domain}", "demo.test"])
            Assert.Equal("dalan_domain", await (await AddAsync(world.Builder, world.SiteId, host)).ErrorCodeAsync());
        Assert.Equal("bad_domain", await (await AddAsync(world.Builder, world.SiteId, "1.2.3.4")).ErrorCodeAsync());
        Assert.Empty(await ListAsync(world));
    }

    [Fact]
    [Trait("Rule", "SITE-46")]
    [Trait("Rule", "SITE-48")]
    public async Task SITE48_adding_a_subdomain_shows_the_cname_and_txt_records()
    {
        await using var world = await StartWorldAsync(postgres);
        world.Dns.Zones[Host] = "example.ir";

        var domain = await AddedAsync(world, "WWW.example.ir");

        Assert.Equal(Host, domain.GetProperty("host").GetString());
        Assert.Equal("waiting", domain.GetProperty("state").GetString());
        Assert.Equal($"https://{Host}", domain.GetProperty("url").GetString());
        var records = domain.GetProperty("records").EnumerateArray().ToArray();
        Assert.Equal(("CNAME", "www", Host, $"shop.{Domain}"),
            (records[0].GetProperty("type").GetString(), records[0].GetProperty("name").GetString(), records[0].GetProperty("full_name").GetString(),
                records[0].GetProperty("value").GetString()));
        Assert.Equal(("TXT", "_dalan.www", "_dalan." + Host),
            (records[1].GetProperty("type").GetString(), records[1].GetProperty("name").GetString(), records[1].GetProperty("full_name").GetString()));
        Assert.StartsWith("dalan-", Token(domain));
        Assert.Equal(1, await AuditAsync(world.App, "site.domain.add"));
        // The same host again is the same row, not a second one.
        Assert.Equal(HttpStatusCode.OK, (await AddAsync(world.Builder, world.SiteId, Host)).StatusCode);
        Assert.Single(await ListAsync(world));
    }

    [Fact]
    [Trait("Rule", "SITE-48")]
    public async Task SITE48_a_main_domain_is_a_cname_never_an_ip()
    {
        await using var world = await StartWorldAsync(postgres);
        world.Dns.Zones["example.ir"] = "example.ir";
        var domain = await AddedAsync(world, "example.ir");
        var records = domain.GetProperty("records").EnumerateArray().ToArray();
        Assert.Equal(("CNAME", "@", $"shop.{Domain}"),
            (records[0].GetProperty("type").GetString(), records[0].GetProperty("name").GetString(), records[0].GetProperty("value").GetString()));
        Assert.Equal("_dalan", records[1].GetProperty("name").GetString());
        Assert.DoesNotContain(records, record => IPAddress.TryParse(record.GetProperty("value").GetString(), out _));

        // CNAME flattening: no CNAME is seen, only the addresses the app's own name has now.
        var id = domain.GetProperty("id").GetInt64();
        world.Dns.Txt["_dalan.example.ir"] = [Token(domain)];
        world.Dns.Hosts[$"shop.{Domain}"] = new HostRecords([], [IPAddress.Parse("95.38.185.233")]);
        world.Dns.Hosts["example.ir"] = new HostRecords([], [IPAddress.Parse("95.38.185.233"), IPAddress.Parse("10.9.9.9")]);
        Assert.Equal("points_elsewhere", (await CheckAsync(world, id)).GetProperty("points_error").GetString());
        world.Dns.Hosts["example.ir"] = new HostRecords([], [IPAddress.Parse("95.38.185.233")]);
        var check = await CheckAsync(world, id);
        Assert.True(check.GetProperty("points").GetBoolean());
        Assert.Equal("active", check.GetProperty("domain").GetProperty("state").GetString());
    }

    [Fact]
    [Trait("Rule", "SITE-46")]
    public async Task SITE46_a_host_belongs_to_one_site_and_a_site_has_a_limit()
    {
        await using var world = await StartWorldAsync(postgres, ("Sites:CustomDomainsPerSite", "2"));
        await AddedAsync(world, "a.example.ir");
        await AddedAsync(world, "b.example.ir");
        Assert.Equal("domain_limit", await (await AddAsync(world.Builder, world.SiteId, "c.example.ir")).ErrorCodeAsync());

        var (other, _, otherKey) = await world.App.BuilderAsync("Other");
        await world.App.Agent(otherKey).SessionAsync("beta");
        var betaId = (await other.GetFromJsonAsync<JsonElement>("/api/sites", Cancel)).GetProperty("sites")[0].GetProperty("id").GetInt64();
        var taken = await AddAsync(other, betaId, "a.example.ir");
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal("domain_taken", await taken.ErrorCodeAsync());
        // Another builder's site is not theirs to change.
        Assert.Equal("site_not_found", await (await AddAsync(other, world.SiteId, "d.example.ir")).ErrorCodeAsync());
    }

    [Fact]
    [Trait("Rule", "SITE-46")]
    public async Task SITE46_turned_off_no_add_and_no_routing()
    {
        await using var world = await StartWorldAsync(postgres);
        await ActiveAsync(world);
        var admin = await world.App.AdminAsync();
        (await admin.PutAsJsonAsync("/api/admin/settings/Sites:CustomDomainsEnabled", new { value = "false" }, Cancel)).EnsureSuccessStatusCode();

        var add = await AddAsync(world.Builder, world.SiteId, "shop.example.ir");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, add.StatusCode);
        Assert.Equal("domains_off", await add.ErrorCodeAsync());
        Assert.Null((await world.App.VisitorOf(Host).GetAsync("/hello", Cancel)).SiteError());
        Assert.Equal(HttpStatusCode.NotFound, (await Server(world.App).GetAsync($"/api/sites/tls?domain={Host}", Cancel)).StatusCode);
    }

    [Fact]
    [Trait("Rule", "SITE-48")]
    public async Task SITE48_both_records_right_make_it_active_and_audited()
    {
        await using var world = await StartWorldAsync(postgres);
        var domain = await AddedAsync(world);
        world.Dns.Point(Host, "shop", Token(domain));

        var check = await CheckAsync(world, domain.GetProperty("id").GetInt64());

        Assert.True(check.GetProperty("txt").GetBoolean());
        Assert.True(check.GetProperty("points").GetBoolean());
        Assert.True(check.GetProperty("certificate").GetBoolean());
        Assert.Equal("active", check.GetProperty("domain").GetProperty("state").GetString());
        Assert.Equal(1, await AuditAsync(world.App, "site.domain.verify"));
        // A second check of an active host is no new verify.
        await CheckAsync(world, domain.GetProperty("id").GetInt64());
        Assert.Equal(1, await AuditAsync(world.App, "site.domain.verify"));
    }

    [Fact]
    [Trait("Rule", "SITE-48")]
    public async Task SITE48_each_part_says_what_is_missing()
    {
        await using var world = await StartWorldAsync(postgres);
        world.Probe.Ready = false;
        var domain = await AddedAsync(world);
        var id = domain.GetProperty("id").GetInt64();

        var nothing = await CheckAsync(world, id);
        Assert.Equal(("txt_missing", "points_missing"), (nothing.GetProperty("txt_error").GetString(), nothing.GetProperty("points_error").GetString()));
        Assert.Equal("waiting", nothing.GetProperty("domain").GetProperty("state").GetString());
        Assert.Equal("txt_missing", nothing.GetProperty("domain").GetProperty("error").GetString());

        world.Dns.Txt["_dalan." + Host] = ["something else"];
        world.Dns.Hosts[Host] = new HostRecords([], [IPAddress.Parse("104.16.1.1")]);
        var wrong = await CheckAsync(world, id);
        Assert.Equal(("txt_wrong", "points_elsewhere"), (wrong.GetProperty("txt_error").GetString(), wrong.GetProperty("points_error").GetString()));

        world.Dns.Txt["_dalan." + Host] = ["v=spf1 -all", Token(domain)];
        world.Dns.Hosts[Host] = new HostRecords([$"beta.{Domain}"], [IPAddress.Parse("10.0.0.1")]);
        var otherSite = await CheckAsync(world, id);
        Assert.True(otherSite.GetProperty("txt").GetBoolean());
        Assert.False(otherSite.GetProperty("points").GetBoolean());
        Assert.Equal("points_other_site", otherSite.GetProperty("points_error").GetString());
        Assert.Equal("waiting", otherSite.GetProperty("domain").GetProperty("state").GetString());

        world.Dns.Point(Host, "shop", Token(domain));
        var noCertificate = await CheckAsync(world, id);
        Assert.Equal("active", noCertificate.GetProperty("domain").GetProperty("state").GetString());
        Assert.False(noCertificate.GetProperty("certificate").GetBoolean());

        world.Dns.Down = true;
        var down = await CheckAsync(world, id);
        Assert.Equal("dns_error", down.GetProperty("txt_error").GetString());
        Assert.Equal("active", down.GetProperty("domain").GetProperty("state").GetString());
    }

    [Fact]
    [Trait("Rule", "SITE-48")]
    public async Task SITE48_checks_are_limited_per_user()
    {
        await using var world = await StartWorldAsync(postgres, ("Sites:CustomDomainChecksPerMinute", "2"));
        var id = (await AddedAsync(world)).GetProperty("id").GetInt64();
        await CheckAsync(world, id);
        await CheckAsync(world, id);

        var third = await world.Builder.PostAsync($"/api/sites/{world.SiteId}/domains/{id}/check", null, Cancel);

        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
        Assert.Equal("too_many_checks", await third.ErrorCodeAsync());
        world.App.Time.Advance(TimeSpan.FromMinutes(1));
        await CheckAsync(world, id);
    }

    [Fact]
    [Trait("Rule", "SITE-49")]
    public async Task SITE49_an_active_host_reaches_its_site_like_its_dalan_address()
    {
        await using var world = await StartWorldAsync(postgres);
        await ActiveAsync(world);
        var visitor = world.App.VisitorOf(Host);

        var call = visitor.GetAsync("/hello?x=1", Cancel);
        Assert.Equal("/hello?x=1", await AnswerOneAsync(world));
        var response = await call;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("hello from shop", await response.Content.ReadAsStringAsync(Cancel));
        var requests = (await world.Builder.GetFromJsonAsync<JsonElement>($"/api/sites/{world.SiteId}/requests", Cancel)).GetProperty("requests");
        Assert.Contains(requests.EnumerateArray(), r => r.GetProperty("path").GetString() == "/hello");
    }

    [Fact]
    [Trait("Rule", "SITE-49")]
    public async Task SITE49_a_waiting_or_removed_host_reaches_no_site()
    {
        await using var world = await StartWorldAsync(postgres);
        var domain = await AddedAsync(world);
        var waiting = await world.App.VisitorOf(Host).GetAsync("/hello", Cancel);
        Assert.Null(waiting.SiteError());
        Assert.NotEqual(HttpStatusCode.OK, waiting.StatusCode);

        world.Dns.Point(Host, "shop", Token(domain));
        await CheckAsync(world, domain.GetProperty("id").GetInt64());
        var removed = await world.Builder.DeleteAsync($"/api/sites/{world.SiteId}/domains/{domain.GetProperty("id").GetInt64()}", Cancel);
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal(1, await AuditAsync(world.App, "site.domain.remove"));
        Assert.Null((await world.App.VisitorOf(Host).GetAsync("/hello", Cancel)).SiteError());
        Assert.Empty(await ListAsync(world));
    }

    [Fact]
    [Trait("Rule", "SITE-50")]
    [Trait("Rule", "SITE-17")]
    public async Task SITE50_certificate_for_an_active_host_only_and_only_for_the_server()
    {
        await using var world = await StartWorldAsync(postgres);
        await ActiveAsync(world);
        await AddedAsync(world, "shop.example.ir");
        var server = Server(world.App);

        Assert.Equal(HttpStatusCode.OK, (await server.GetAsync($"/api/sites/tls?domain={Host}", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await server.GetAsync("/api/sites/tls?domain=shop.example.ir", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await server.GetAsync("/api/sites/tls?domain=nobody.example.ir", Cancel)).StatusCode);
        var outside = DalanApp.From(world.App.CreateClient(), "5.6.7.8:1234");
        Assert.Equal(HttpStatusCode.NotFound, (await outside.GetAsync($"/api/sites/tls?domain={Host}", Cancel)).StatusCode);
    }

    /// <summary>Moves the clock a round of the recheck at a time until the host is in <paramref name="state"/>.</summary>
    private static async Task WaitStateAsync(World world, string state)
    {
        for (var i = 0; i < 200; i++)
        {
            if ((await ListAsync(world)).Single().GetProperty("state").GetString() == state) return;
            world.App.Time.Advance(TimeSpan.FromMinutes(11));
            await Task.Delay(20, Cancel);
        }

        Assert.Fail($"the host did not become {state}");
    }

    [Fact]
    [Trait("Rule", "SITE-51")]
    public async Task SITE51_the_recheck_stops_a_host_whose_txt_is_gone_and_tells_the_owner()
    {
        await using var world = await StartWorldAsync(postgres);
        await ActiveAsync(world);
        world.Dns.Txt.Clear();

        // Not due yet: nothing changes.
        world.App.Time.Advance(TimeSpan.FromHours(1));
        await Task.Delay(200, Cancel);
        Assert.Equal("active", (await ListAsync(world)).Single().GetProperty("state").GetString());

        world.App.Time.Advance(TimeSpan.FromHours(24));
        await WaitStateAsync(world, "failed");

        Assert.Equal("txt_missing", (await ListAsync(world)).Single().GetProperty("error").GetString());
        Assert.Null((await world.App.VisitorOf(Host).GetAsync("/hello", Cancel)).SiteError());
        Assert.Equal(1, await PostgresServer.ScalarAsync<long>(world.App.ConnectionString,
            $"SELECT count(*) FROM notification.inbox WHERE user_id = {world.BuilderId} AND title LIKE '%{Host}%' AND link = '/dashboard/apps/shop'"));
        Assert.Equal(1, await AuditAsync(world.App, "site.domain.stop"));

        // The records back and a check make it active again.
        world.Dns.Point(Host, "shop", Token((await ListAsync(world)).Single()));
        var check = await world.Agent.PostAsync($"/api/sites/{world.SiteId}/domains/{(await ListAsync(world)).Single().GetProperty("id").GetInt64()}/check", null, Cancel);
        Assert.Equal("active", (await check.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("domain").GetProperty("state").GetString());
    }

    [Fact]
    [Trait("Rule", "SITE-51")]
    public async Task SITE51_a_dns_error_changes_nothing()
    {
        await using var world = await StartWorldAsync(postgres);
        await ActiveAsync(world);
        world.Dns.Down = true;

        for (var i = 0; i < 10; i++)
        {
            world.App.Time.Advance(TimeSpan.FromHours(3));
            await Task.Delay(30, Cancel);
        }

        Assert.Equal("active", (await ListAsync(world)).Single().GetProperty("state").GetString());
        Assert.Equal(HttpStatusCode.OK, (await Server(world.App).GetAsync($"/api/sites/tls?domain={Host}", Cancel)).StatusCode);
    }

    [Fact]
    [Trait("Rule", "SITE-51")]
    public async Task SITE51_a_deleted_site_takes_its_hosts_with_it()
    {
        await using var world = await StartWorldAsync(postgres);
        await ActiveAsync(world);

        var deleted = await world.Builder.DeleteAsync($"/api/sites/{world.SiteId}", Cancel);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Server(world.App).GetAsync($"/api/sites/tls?domain={Host}", Cancel)).StatusCode);
        Assert.Null((await world.App.VisitorOf(Host).GetAsync("/hello", Cancel)).SiteError());
        Assert.Equal(0, await PostgresServer.ScalarAsync<long>(world.App.ConnectionString, "SELECT count(*) FROM sites.domains"));
    }

    [Fact]
    [Trait("Rule", "SITE-52")]
    [Trait("Rule", "AUTH-55")]
    public async Task SITE52_the_dalan_login_works_on_the_own_domain()
    {
        await using var world = await StartWorldAsync(postgres);
        await ActiveAsync(world);
        (await world.Builder.PutAsJsonAsync($"/api/sites/{world.SiteId}/login", new { mode = "dalan" }, Cancel)).EnsureSuccessStatusCode();
        var (dalan, _) = await world.App.LoginAsync("Sara");
        var visitor = world.App.VisitorOf(Host);

        var first = await visitor.GetAsync("/page?x=1", Cancel);
        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        var authorize = first.Headers.Location!;
        Assert.Equal($"https://{Host}/.dalan/callback", QueryHelpers.ParseQuery(authorize.Query)["redirect_uri"].ToString());

        Uri? back = null;
        foreach (var answer in (string?[])[null, "allow"])
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/oauth/authorize")
            {
                Content = JsonContent.Create(new { query = authorize.Query, answer, email = false }),
            };
            request.Headers.Add("Origin", "https://localhost");
            var response = await dalan.SendAsync(request, Cancel);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
            if (answer is null) Assert.Equal($"https://{Host}", body.GetProperty("consent").GetProperty("url").GetString());
            else back = new Uri(body.GetProperty("redirect").GetString()!);
        }

        Assert.Equal($"https://{Host}/.dalan/callback", back!.GetLeftPart(UriPartial.Path));
        var callback = await visitor.GetAsync(back.PathAndQuery, Cancel);
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.Equal("/page?x=1", callback.Headers.Location!.OriginalString);
        var cookie = Assert.Single(callback.Headers.GetValues("Set-Cookie"), c => c.StartsWith("__Host-dalan_login=", StringComparison.Ordinal));
        visitor.DefaultRequestHeaders.Add("Cookie", cookie.Split(';')[0]);

        var call = visitor.GetAsync("/page?x=1", Cancel);
        Assert.Equal("/page?x=1", await AnswerOneAsync(world));
        Assert.Equal(HttpStatusCode.OK, (await call).StatusCode);
    }

    [Fact]
    [Trait("Rule", "AUTH-55")]
    [Trait("Rule", "AUTH-40")]
    public async Task AUTH55_a_waiting_host_is_no_return_address()
    {
        await using var world = await StartWorldAsync(postgres);
        await AddedAsync(world);
        (await world.Builder.PutAsJsonAsync($"/api/sites/{world.SiteId}/login", new { mode = "dalan" }, Cancel)).EnsureSuccessStatusCode();
        var (dalan, _) = await world.App.LoginAsync("Sara");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/oauth/authorize")
        {
            Content = JsonContent.Create(new
            {
                query = $"?response_type=code&client_id=shop&redirect_uri={Uri.EscapeDataString($"https://{Host}/.dalan/callback")}&scope=openid&state=s&code_challenge=abcdefghijabcdefghijabcdefghijabcdefghij123&code_challenge_method=S256",
                answer = (string?)null,
                email = false,
            }),
        };
        request.Headers.Add("Origin", "https://localhost");
        var response = await dalan.SendAsync(request, Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_redirect_uri", (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("error").GetString());
    }

    [Fact]
    [Trait("Rule", "SITE-52")]
    public async Task SITE52_a_passkey_site_sends_the_own_domain_to_its_dalan_address()
    {
        await using var world = await StartWorldAsync(postgres);
        await ActiveAsync(world);
        (await world.Builder.PutAsJsonAsync($"/api/sites/{world.SiteId}/login", new { mode = "passkey" }, Cancel)).EnsureSuccessStatusCode();

        var response = await world.App.VisitorOf(Host).PostAsync("/admin?x=1", null, Cancel);

        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Equal($"https://shop.{Domain}/admin?x=1", response.Headers.Location!.ToString());
    }

    [Fact]
    [Trait("Rule", "ADM-33")]
    public async Task ADM33_the_admin_sees_and_removes_any_own_domain()
    {
        await using var world = await StartWorldAsync(postgres);
        await ActiveAsync(world);
        var admin = await world.App.AdminAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await world.Builder.GetAsync("/api/admin/domains", Cancel)).StatusCode);
        var list = (await admin.GetFromJsonAsync<JsonElement>("/api/admin/domains", Cancel)).GetProperty("domains").EnumerateArray().ToArray();
        var row = Assert.Single(list);
        Assert.Equal((Host, "shop", world.BuilderId, "active"),
            (row.GetProperty("host").GetString(), row.GetProperty("site").GetString(), row.GetProperty("owner_user_id").GetInt64(), row.GetProperty("state").GetString()));

        Assert.Equal(HttpStatusCode.Forbidden, (await world.Builder.DeleteAsync($"/api/admin/domains/{row.GetProperty("id").GetInt64()}", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/admin/domains/{row.GetProperty("id").GetInt64()}", Cancel)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await Server(world.App).GetAsync($"/api/sites/tls?domain={Host}", Cancel)).StatusCode);
        Assert.Equal(1, await PostgresServer.ScalarAsync<long>(world.App.ConnectionString,
            "SELECT count(*) FROM admin.audit_log WHERE action = 'site.domain.remove' AND detail LIKE '% admin'"));
    }
}
