using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Dalan.Testing;

namespace Dalan.Admin.Tests;

/// <summary>ADM-36 to ADM-38: the sites and games of the public showcase, in the admin's hands. ADM-39, ADM-40: its bots.</summary>
public class ShowcaseEntriesTests(PostgresServer postgres)
{
    private static CancellationToken Cancel => AdminApp.Cancel;

    /// <summary>The start of a real PNG with this size; the server reads no more than its header.</summary>
    private static byte[] Png(int width = 1088, int height = 600, int extra = 8)
    {
        var bytes = new byte[24 + extra];
        ((byte[])[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13]).CopyTo(bytes, 0);
        "IHDR"u8.CopyTo(bytes.AsSpan(12));
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(16), width);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(20), height);
        return bytes;
    }

    private static object Entry(string address = "https://new.example.ir", string kind = "site", string name = "New site", byte[]? picture = null, bool noPicture = false) => new
    {
        kind,
        address,
        fa = new { name = "سایت نو", line = "یک خط کوتاه", alt = "صفحه‌ی اصلی" },
        en = new { name, line = "One short line", alt = "The home page" },
        picture = noPicture ? null : picture ?? Png(),
    };

    private static Task<HttpResponseMessage> AddAsync(HttpClient admin, object entry) =>
        admin.PostAsJsonAsync("/api/admin/showcase/entries", entry, Cancel);

    private static Task<HttpResponseMessage> MoveAsync(HttpClient admin, string what, long id, bool up) =>
        admin.PostAsJsonAsync($"/api/admin/showcase/{what}/{id}/move", new { up }, Cancel);

    private static async Task<JsonElement[]> PublicAsync(DalanApp app, string kind) =>
        [.. (await app.CreateClient().JsonAsync("/api/public/showcase")).Rows("entries").Where(e => e.GetProperty("kind").GetString() == kind)];

    private static async Task<string> NamesAsync(DalanApp app, string kind = "site") =>
        string.Join(", ", (await PublicAsync(app, kind)).Select(NameOf));

    private static string? NameOf(JsonElement entry) => entry.GetProperty("en").GetProperty("name").GetString();

    private static async Task<long> IdAsync(DalanApp app, string kind, string name) =>
        (await PublicAsync(app, kind)).Single(e => NameOf(e) == name).GetProperty("id").GetInt64();

    private static async Task<string[]> AuditAsync(HttpClient admin) =>
        [.. (await admin.JsonAsync("/api/admin/audit")).Rows().Select(r => r.GetProperty("action").GetString()!)];

    [Fact]
    [Trait("Rule", "ADM-36")]
    public async Task ADM36_the_three_entries_are_moved_in_with_their_texts_pictures_and_order()
    {
        await using var app = await AdminApp.StartAsync(postgres);

        var sites = await PublicAsync(app, "site");
        var games = await PublicAsync(app, "game");

        Assert.Equal(["https://levelwise.dalans.ir", "https://hubertuspilates.ir"], sites.Select(s => s.GetProperty("address").GetString()));
        Assert.Equal(["https://valorians.ir"], games.Select(g => g.GetProperty("address").GetString()));
        Assert.Equal("هوبرتوس پیلاتس", sites[1].GetProperty("fa").GetProperty("name").GetString());
        Assert.Equal("Follow a developer roadmap and practise with real interview questions.", sites[0].GetProperty("en").GetProperty("line").GetString());
        foreach (var entry in sites.Concat(games))
        {
            var picture = await app.CreateClient().GetAsync(entry.GetProperty("picture").GetString(), Cancel);
            Assert.Equal("image/webp", picture.Content.Headers.ContentType?.MediaType);
            Assert.Equal("nosniff", picture.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.True(picture.Headers.CacheControl?.MaxAge <= TimeSpan.FromMinutes(5));
            var bytes = await picture.Content.ReadAsByteArrayAsync(Cancel);
            Assert.Equal("WEBP", Encoding.ASCII.GetString(bytes, 8, 4));
            Assert.True(bytes.Length > 10_000);
        }
    }

    [Fact]
    [Trait("Rule", "ADM-36")]
    public async Task ADM36_a_removed_entry_does_not_come_back_after_a_restart()
    {
        var database = await postgres.NewDatabaseAsync();
        var settings = new Dictionary<string, string> { ["Identity:AdminPhones"] = AdminApp.AdminPhone };
        await using (var first = new DalanApp(database, settings))
        {
            await first.ReadyAsync();
            var (admin, _) = await first.AdminAsync();
            var id = await IdAsync(first, "game", "Valorians Legend");
            (await admin.DeleteAsync($"/api/admin/showcase/entries/{id}", Cancel)).EnsureSuccessStatusCode();
            Assert.Contains("showcase.remove", await AuditAsync(admin));
            Assert.Equal(HttpStatusCode.NotFound, (await first.CreateClient().GetAsync($"/api/public/showcase/{id}/picture", Cancel)).StatusCode);
        }

        await using var second = new DalanApp(database, settings);
        await second.ReadyAsync();

        Assert.Empty(await PublicAsync(second, "game"));
        Assert.Equal("Levelwise, Hubertus Pilates", await NamesAsync(second));
    }

    [Fact]
    [Trait("Rule", "ADM-37")]
    public async Task ADM37_add_and_edit_show_on_the_public_page_at_once()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, _) = await app.AdminAsync();

        var list = await (await AddAsync(admin, Entry())).JsonAsync();
        Assert.Equal("Levelwise, Hubertus Pilates, New site", await NamesAsync(app));
        Assert.Equal(4, list.Rows("entries").Length);
        var before = (await PublicAsync(app, "site"))[^1];
        Assert.Equal(Png(), await app.CreateClient().GetByteArrayAsync(before.GetProperty("picture").GetString(), Cancel));

        var id = before.GetProperty("id").GetInt64();
        (await admin.PutAsJsonAsync($"/api/admin/showcase/entries/{id}", Entry(name: "Better name", noPicture: true), Cancel)).EnsureSuccessStatusCode();
        var after = (await PublicAsync(app, "site"))[^1];
        Assert.Equal("Better name", NameOf(after));
        Assert.Equal(before.GetProperty("picture").GetString(), after.GetProperty("picture").GetString());

        // A new picture has a new address, so no visitor keeps the old one.
        (await admin.PutAsJsonAsync($"/api/admin/showcase/entries/{id}", Entry(kind: "game", picture: Png(800, 400)), Cancel)).EnsureSuccessStatusCode();
        Assert.Equal("Levelwise, Hubertus Pilates", await NamesAsync(app));
        Assert.Equal("Valorians Legend, New site", await NamesAsync(app, "game"));
        Assert.NotEqual(before.GetProperty("picture").GetString(), (await PublicAsync(app, "game"))[^1].GetProperty("picture").GetString());
        var actions = await AuditAsync(admin);
        Assert.Equal(1, actions.Count(a => a == "showcase.add"));
        Assert.Equal(2, actions.Count(a => a == "showcase.edit"));
    }

    [Fact]
    [Trait("Rule", "ADM-37")]
    public async Task ADM37_move_changes_places_in_its_own_group()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, _) = await app.AdminAsync();
        (await AddAsync(admin, Entry(kind: "game", name: "Second game", address: "https://game.example.ir"))).EnsureSuccessStatusCode();
        (await AddAsync(admin, Entry())).EnsureSuccessStatusCode();
        var id = await IdAsync(app, "site", "New site");

        var list = await (await MoveAsync(admin, "entries", id, up: true)).JsonAsync();
        Assert.Equal("Levelwise, New site, Hubertus Pilates", await NamesAsync(app));
        Assert.Equal("Levelwise, New site, Hubertus Pilates",
            string.Join(", ", list.Rows("entries").Where(e => e.GetProperty("kind").GetString() == "site").Select(NameOf)));

        (await MoveAsync(admin, "entries", id, up: true)).EnsureSuccessStatusCode();
        (await MoveAsync(admin, "entries", id, up: true)).EnsureSuccessStatusCode();
        Assert.Equal("New site, Levelwise, Hubertus Pilates", await NamesAsync(app));
        (await MoveAsync(admin, "entries", id, up: false)).EnsureSuccessStatusCode();
        Assert.Equal("Levelwise, New site, Hubertus Pilates", await NamesAsync(app));
        Assert.Equal("Valorians Legend, Second game", await NamesAsync(app, "game"));
        Assert.Contains("showcase.move", await AuditAsync(admin));
    }

    [Fact]
    [Trait("Rule", "ADM-37")]
    public async Task ADM37_two_admins_at_once_lose_and_duplicate_nothing()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, _) = await app.AdminAsync();
        for (var i = 1; i <= 4; i++) (await AddAsync(admin, Entry(name: $"Site {i}", address: $"https://s{i}.example.ir"))).EnsureSuccessStatusCode();
        var sites = await PublicAsync(app, "site");
        var gone = sites[2].GetProperty("id").GetInt64();

        var ids = sites.Select(s => s.GetProperty("id").GetInt64()).ToList();
        var moves = ids.Select(id => MoveAsync(admin, "entries", id, up: true)).Concat(ids.Select(id => MoveAsync(admin, "entries", id, up: false))).ToList();
        (await admin.DeleteAsync($"/api/admin/showcase/entries/{gone}", Cancel)).EnsureSuccessStatusCode();
        foreach (var answer in await Task.WhenAll(moves)) Assert.True(answer.StatusCode is HttpStatusCode.OK or HttpStatusCode.NotFound);

        var left = (await PublicAsync(app, "site")).Select(s => s.GetProperty("id").GetInt64()).ToList();
        Assert.Equal(ids.Where(id => id != gone).Order(), left.Order());
        var late = await MoveAsync(admin, "entries", gone, up: true);
        Assert.Equal(HttpStatusCode.NotFound, late.StatusCode);
        Assert.Equal("showcase_not_found", await late.ErrorCodeAsync());
    }

    [Theory]
    [Trait("Rule", "ADM-38")]
    [InlineData("http://new.example.ir")]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,hi")]
    [InlineData("https://user:word@new.example.ir")]
    [InlineData("https://localhost")]
    [InlineData("//new.example.ir")]
    [InlineData("")]
    public async Task ADM38_only_an_https_address_is_taken(string address)
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, _) = await app.AdminAsync();

        var response = await AddAsync(admin, Entry(address));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("bad_site_address", await response.ErrorCodeAsync());
        Assert.Equal("Levelwise, Hubertus Pilates", await NamesAsync(app));
    }

    [Fact]
    [Trait("Rule", "ADM-38")]
    public async Task ADM38_an_address_is_once_in_the_list()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, _) = await app.AdminAsync();

        var response = await AddAsync(admin, Entry("https://HubertusPilates.ir/"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("showcase_exists", await response.ErrorCodeAsync());
    }

    [Fact]
    [Trait("Rule", "ADM-38")]
    public async Task ADM38_only_a_real_picture_within_the_limits_is_taken()
    {
        await using var app = await AdminApp.StartAsync(postgres, ("Admin:ShowcasePictureMaxKb", "10"), ("Admin:ShowcasePictureMaxSide", "1200"));
        var (admin, _) = await app.AdminAsync();
        byte[][] bad =
        [
            Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>"),
            Encoding.UTF8.GetBytes("just a text that says it is a picture"),
            Png()[..12],
            Png(1201, 600),
            Png(600, 1201),
            Png(0, 600),
            Png(extra: 11 * 1024),
            [],
        ];

        foreach (var picture in bad)
        {
            var response = await AddAsync(admin, Entry(picture: picture));
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("bad_picture", await response.ErrorCodeAsync());
        }

        Assert.Equal("bad_picture", await (await AddAsync(admin, Entry(noPicture: true))).ErrorCodeAsync());
        Assert.Equal("Levelwise, Hubertus Pilates", await NamesAsync(app));
    }

    [Fact]
    [Trait("Rule", "ADM-38")]
    public async Task ADM38_texts_have_limits_the_admin_can_change()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, _) = await app.AdminAsync();
        (await admin.SetAsync("Admin:ShowcaseNameMaxLength", "12")).EnsureSuccessStatusCode();

        Assert.Equal("bad_showcase_text", await (await AddAsync(admin, Entry(name: "Thirteen char"))).ErrorCodeAsync());
        Assert.Equal("bad_showcase_text", await (await AddAsync(admin, Entry(name: " "))).ErrorCodeAsync());
        Assert.Equal("bad_showcase_text", await (await AddAsync(admin, Entry(kind: "bot"))).ErrorCodeAsync());
        (await AddAsync(admin, Entry(name: "Twelve chars"))).EnsureSuccessStatusCode();
    }

    [Fact]
    [Trait("Rule", "ADM-37")]
    public async Task ADM37_only_an_admin_changes_the_list()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (browser, _) = await app.LoginAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync("/api/admin/showcase/listed", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await AddAsync(browser, Entry())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.DeleteAsync("/api/admin/showcase/entries/1", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await AddAsync(app.CreateClient(), Entry())).StatusCode);
    }

    // ---- bots (ADM-39, ADM-40) ----

    private static Task<HttpResponseMessage> AddBotToListAsync(HttpClient admin, long botId, string category = "games") =>
        admin.PostAsJsonAsync("/api/admin/showcase/bots", new { bot_id = botId, description = "A game", category }, Cancel);

    private static async Task<string> BotsAsync(HttpClient client, string path, string name = "bots") =>
        string.Join(", ", (await client.JsonAsync(path)).Rows(name).Select(b => b.GetProperty("username").GetString()));

    [Fact]
    [Trait("Rule", "ADM-39")]
    public async Task ADM39_the_admin_adds_moves_and_removes_own_bots()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, adminId) = await app.AdminAsync();
        var ids = new List<long>();
        foreach (var name in new[] { "a_bot", "b_bot", "c_bot" }) ids.Add((await app.AddBotAsync(name, adminId)).BotId);
        Assert.Equal("a_bot, b_bot, c_bot", await BotsAsync(admin, "/api/admin/showcase/listed", "own_bots"));

        foreach (var id in ids) (await AddBotToListAsync(admin, id)).EnsureSuccessStatusCode();
        Assert.Equal("a_bot, b_bot, c_bot", await BotsAsync(app.CreateClient(), "/api/showcase"));
        Assert.Equal("", await BotsAsync(admin, "/api/admin/showcase/listed", "own_bots"));
        Assert.Empty((await admin.JsonAsync("/api/admin/showcase")).Rows("entries"));

        for (var i = 0; i < 3; i++) (await MoveAsync(admin, "bots", ids[2], up: true)).EnsureSuccessStatusCode();
        Assert.Equal("c_bot, a_bot, b_bot", await BotsAsync(app.CreateClient(), "/api/showcase"));
        Assert.Equal("c_bot, a_bot, b_bot", await BotsAsync(admin, "/api/admin/showcase/listed"));

        (await admin.PostAsJsonAsync($"/api/admin/showcase/{ids[0]}", new { approve = false }, Cancel)).EnsureSuccessStatusCode();
        Assert.Equal("c_bot, b_bot", await BotsAsync(app.CreateClient(), "/api/showcase"));
        var late = await MoveAsync(admin, "bots", ids[0], up: true);
        Assert.Equal(HttpStatusCode.NotFound, late.StatusCode);
        Assert.Equal("showcase_not_found", await late.ErrorCodeAsync());

        // Added again it is a new one: at the end.
        (await AddBotToListAsync(admin, ids[0])).EnsureSuccessStatusCode();
        Assert.Equal("c_bot, b_bot, a_bot", await BotsAsync(app.CreateClient(), "/api/showcase"));
        var actions = await AuditAsync(admin);
        Assert.Equal(4, actions.Count(a => a == "showcase.add"));
        Assert.Contains("showcase.move", actions);
        Assert.Contains("showcase.refuse", actions);
    }

    [Fact]
    [Trait("Rule", "ADM-40")]
    public async Task ADM40_only_an_own_public_live_bot_is_added()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, adminId) = await app.AdminAsync();
        var (_, otherId) = await app.LoginAsync("Other");
        var (others, _) = await app.AddBotAsync("others_bot", otherId);
        var (suspended, _) = await app.AddBotAsync("suspended_bot", adminId);
        var (listed, _) = await app.AddBotAsync("listed_bot", adminId);
        (await admin.PostAsJsonAsync($"/api/admin/bots/{suspended}/suspend", new { suspended = true }, Cancel)).EnsureSuccessStatusCode();
        (await AddBotToListAsync(admin, listed)).EnsureSuccessStatusCode();

        foreach (var id in new[] { others, suspended, listed, 999_999 })
        {
            var response = await AddBotToListAsync(admin, id);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("bot_not_found", await response.ErrorCodeAsync());
        }

        Assert.Equal("", await BotsAsync(admin, "/api/admin/showcase/listed", "own_bots"));
        Assert.Equal("listed_bot", await BotsAsync(app.CreateClient(), "/api/showcase"));
        var (free, _) = await app.AddBotAsync("free_bot", adminId);
        Assert.Equal("bad_showcase_text", await (await AddBotToListAsync(admin, free, "casino")).ErrorCodeAsync());
    }

    [Fact]
    [Trait("Rule", "ADM-39")]
    public async Task ADM39_a_suspended_bot_stays_in_the_admins_list_with_its_mark()
    {
        await using var app = await AdminApp.StartAsync(postgres);
        var (admin, adminId) = await app.AdminAsync();
        var (botId, _) = await app.AddBotAsync("game_bot", adminId);
        (await AddBotToListAsync(admin, botId)).EnsureSuccessStatusCode();
        (await admin.PostAsJsonAsync($"/api/admin/bots/{botId}/suspend", new { suspended = true }, Cancel)).EnsureSuccessStatusCode();

        Assert.True((await admin.JsonAsync("/api/admin/showcase/listed")).Rows("bots").Single().GetProperty("suspended").GetBoolean());
        Assert.Equal("", await BotsAsync(app.CreateClient(), "/api/showcase"));
    }
}
