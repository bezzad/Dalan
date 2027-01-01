using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Dalan.Testing;

namespace Dalan.Relay.Tests;

/// <summary>The button icons of a bot: the builder's calls, the limits, the chat's list and the picture (REL-77, REL-78, REL-80, REL-81, REL-33).</summary>
public class ButtonIconTests(PostgresServer postgres)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static string Url(JsonElement icon) => icon.GetProperty("url").GetString()!;

    private static async Task<JsonElement> ChatListAsync(HttpClient user, long botId) => await user.JsonAsync($"/api/bots/{botId}/button-icons");

    private static async Task<int> StatusVersionAsync(HttpClient user, long botId) =>
        (await user.JsonAsync($"/api/bots/{botId}/status")).TryGetProperty("button_icons_version", out var version) ? version.GetInt32() : -1;

    [Fact]
    [Trait("Rule", "OPS-30")]
    [Trait("Rule", "ADM-06")]
    [Trait("Rule", "REL-83")]
    [Trait("Rule", "REL-86")]
    public async Task OPS30_the_icon_limits_are_in_settings()
    {
        await using var world = await IconWorld.StartAsync(postgres, null);
        var settings = (await world.Admin.JsonAsync("/api/admin/settings")).GetProperty("settings")
            .EnumerateArray().ToDictionary(item => item.GetProperty("key").GetString()!, StringComparer.Ordinal);
        Assert.False(settings.ContainsKey("Relay:IconConverterSocket"));
        foreach (var (name, start, min, max) in (List<(string, string, int, int)>)
        [
            ("MaxButtonIcons", "50", 1, 500), ("MaxButtonIconKb", "50", 1, 500), ("ButtonIconMaxSide", "1024", 64, 4096),
            ("ButtonIconPixels", "128", 64, 256), ("ButtonIconUploadsPerHour", "200", 10, 5000),
            ("ButtonIconConversions", "2", 1, 4), ("ButtonIconConvertSeconds", "8", 2, 30),
            ("MaxIconSvgKb", "64", 1, 1024), ("MaxMessageIconsKb", "256", 1, 4096), ("MaxSyncPageKb", "2048", 256, 16384),
        ])
        {
            var key = "Relay:" + name;
            Assert.True(settings.TryGetValue(key, out var item), $"Missing {key}");
            Assert.Equal((start, min, max), (item.GetProperty("value").GetString(), item.GetProperty("min").GetInt32(), item.GetProperty("max").GetInt32()));
            foreach (var language in (string[])["en", "fa"])
            {
                Assert.NotEqual(key, item.GetProperty("name").GetProperty(language).GetString());
                Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("help").GetProperty(language).GetString()));
            }
        }
    }

    // ---- REL-77 ----

    [Fact]
    [Trait("Rule", "REL-77")]
    public async Task REL77_add_and_list()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake());

        var made = await world.AddedAsync("github");
        await world.AddedAsync("a_logo?tint=false");

        Assert.Equal("github", made.GetProperty("name").GetString());
        Assert.True(made.GetProperty("tint").GetBoolean());
        Assert.Matches($"^/button-icons/{world.BotId}/[A-Za-z0-9_-]{{22}}\\.png$", Url(made));
        var list = await world.ListAsync();
        Assert.Equal((2, 50, 50), (list.GetProperty("version").GetInt32(), list.GetProperty("max").GetInt32(), list.GetProperty("max_kb").GetInt32()));
        var icons = list.GetProperty("icons");
        Assert.Equal(["a_logo", "github"], icons.EnumerateArray().Select(i => i.GetProperty("name").GetString()));
        Assert.False(icons[0].GetProperty("tint").GetBoolean());
        Assert.Equal(made.GetRawText(), icons[1].GetRawText());
        Assert.Equal(world.App.Time.GetUtcNow(), icons[1].GetProperty("updated_at").GetDateTimeOffset());
    }

    [Fact]
    [Trait("Rule", "REL-77")]
    public async Task REL77_a_name_is_unique_in_its_bot_only()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake());
        var made = await world.AddedAsync("github");
        var (second, _) = await IconWorld.NewBotAsync(world.Builder, "second_bot");

        await world.RefusedAsync(HttpStatusCode.Conflict, "icon_name_taken", world.PutAsync("github"));

        Assert.Equal(made.GetRawText(), (await world.ListAsync()).GetProperty("icons")[0].GetRawText());
        Assert.Equal(1, await world.VersionAsync());
        await (world with { BotId = second }).AddedAsync("github");
    }

    [Fact]
    [Trait("Rule", "REL-77")]
    public async Task REL77_replace_gives_a_new_address_and_keeps_the_look()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake());
        var made = await world.AddedAsync("github?tint=false");

        var replaced = await world.IsAsync(HttpStatusCode.OK, world.PutAsync("github?replace=true", TestPng.Solid(9, 9, (1, 2, 3, 255))));
        var tinted = await world.IsAsync(HttpStatusCode.OK, world.PutAsync("github?replace=true&tint=true"));

        Assert.False(replaced.GetProperty("tint").GetBoolean());
        Assert.True(tinted.GetProperty("tint").GetBoolean());
        Assert.Equal(3, ((string[])[Url(made), Url(replaced), Url(tinted)]).Distinct().Count());
        Assert.Equal(HttpStatusCode.NotFound, (await world.PictureAsync(Url(made))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await world.PictureAsync(Url(tinted))).StatusCode);
        await world.RefusedAsync(HttpStatusCode.NotFound, "icon_not_found", world.PutAsync("missing?replace=true"));
        Assert.Equal(["github"], await world.NamesAsync());
    }

    [Fact]
    [Trait("Rule", "REL-77")]
    public async Task REL77_rename_and_look()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake());
        var made = await world.AddedAsync("github");
        await world.AddedAsync("gitlab");

        var renamed = await world.IsAsync(HttpStatusCode.OK, world.PatchAsync("github", new { name = "gh", tint = false }));

        Assert.Equal(("gh", false, Url(made)), (renamed.GetProperty("name").GetString(), renamed.GetProperty("tint").GetBoolean(), Url(renamed)));
        await world.RefusedAsync(HttpStatusCode.Conflict, "icon_name_taken", world.PatchAsync("gh", new { name = "gitlab" }));
        await world.RefusedAsync(HttpStatusCode.NotFound, "icon_not_found", world.PatchAsync("github", new { tint = true }));
        await world.RefusedAsync(HttpStatusCode.BadRequest, "bad_icon_name", world.PatchAsync("gh", new { name = "G H" }));
        await world.RefusedAsync(HttpStatusCode.BadRequest, "bad_request", world.PatchAsync("gh", new { }));
        Assert.Equal(["gh", "gitlab"], await world.NamesAsync());
        Assert.True((await world.IsAsync(HttpStatusCode.OK, world.PatchAsync("gh", new { tint = true }))).GetProperty("tint").GetBoolean());
        // The same values again change nothing.
        var version = await world.VersionAsync();
        await world.IsAsync(HttpStatusCode.OK, world.PatchAsync("gh", new { name = "gh", tint = true }));
        Assert.Equal(version, await world.VersionAsync());
    }

    [Fact]
    [Trait("Rule", "REL-77")]
    public async Task REL77_a_bad_name_or_flag_changes_nothing()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake());

        foreach (var name in (string[])["GitHub", "-a", "a.b", "a%20b", "a%0A", "%D8%A2", new string('a', 33)])
            await world.RefusedAsync(HttpStatusCode.BadRequest, "bad_icon_name", world.PutAsync(name), name);
        await world.RefusedAsync(HttpStatusCode.BadRequest, "bad_request", world.PutAsync("a?tint=maybe"));
        await world.RefusedAsync(HttpStatusCode.BadRequest, "bad_request", world.PutAsync("a?replace=1"));

        Assert.Equal(0, world.Converter!.Calls);
        Assert.Equal(0, await world.VersionAsync());
        await world.AddedAsync(new string('a', 32));
    }

    [Fact]
    [Trait("Rule", "REL-77")]
    public async Task REL77_only_the_owner_or_an_admin()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake());
        var made = await world.AddedAsync("github");
        var (other, _) = await world.NewBuilderAsync("Other");

        foreach (var call in (Func<Task<HttpResponseMessage>>[])
            [() => other.GetAsync(world.Address(), Cancel), () => world.PutAsync("mine", client: other), () => world.PutAsync("github?replace=true", client: other),
             () => world.PatchAsync("github", new { tint = false }, other), () => world.RemoveAsync("github", other)])
        {
            await world.RefusedAsync(HttpStatusCode.NotFound, "bot_not_found", call());
        }

        Assert.Equal(made.GetRawText(), Assert.Single((await world.ListAsync()).GetProperty("icons").EnumerateArray()).GetRawText());
        await world.IsAsync(HttpStatusCode.Created, world.PutAsync("by-admin", client: world.Admin));
        Assert.Equal(HttpStatusCode.Unauthorized, (await world.PutAsync("nobody", client: world.App.Browser())).StatusCode);
    }

    [Fact]
    [Trait("Rule", "REL-77")]
    public async Task REL77_an_access_key_may_add_and_another_site_may_not()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake());
        var key = (await (await world.Builder.PostAsJsonAsync("/api/account/keys", new { name = "ci" }, Cancel)).Content.ReadFromJsonAsync<JsonElement>(Cancel))
            .GetProperty("key").GetString()!;
        var program = world.App.CreateClient();
        program.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);

        await world.IsAsync(HttpStatusCode.Created, world.PutAsync("from-key", client: program));

        // SEC-05: a browser asks before a PUT from another site, and gets no leave.
        using var ask = new HttpRequestMessage(HttpMethod.Options, world.Address("/foreign"));
        ask.Headers.Add("Origin", "https://evil.example");
        ask.Headers.Add("Access-Control-Request-Method", "PUT");
        Assert.False((await world.Builder.SendAsync(ask, Cancel)).Headers.Contains("Access-Control-Allow-Origin"));
        using var form = new FormUrlEncodedContent([new("name", "foreign")]);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await world.Builder.PostAsync(world.Address("/foreign"), form, Cancel)).StatusCode);
        Assert.Equal(["from-key"], await world.NamesAsync());
    }

    [Fact]
    [Trait("Rule", "REL-77")]
    public async Task REL77_every_change_is_in_the_audit_log()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake());

        await world.AddedAsync("github");
        await world.IsAsync(HttpStatusCode.OK, world.PutAsync("github?replace=true"));
        await world.IsAsync(HttpStatusCode.OK, world.PatchAsync("github", new { name = "gh" }));
        var removed = await world.IsAsync(HttpStatusCode.OK, world.RemoveAsync("gh"));

        Assert.True(removed.GetProperty("deleted").GetBoolean());
        Assert.Equal(["set github", "replaced github", "renamed github to gh", "removed gh"], await world.AuditAsync());
        await world.RefusedAsync(HttpStatusCode.NotFound, "icon_not_found", world.RemoveAsync("gh"));
        await world.AddedAsync("github");
        await world.IsAsync(HttpStatusCode.OK, world.PatchAsync("github", new { tint = false }));
        Assert.Equal("look github", (await world.AuditAsync())[^1]);
        Assert.DoesNotContain(world.App.Logs.Lines, line => line.Text.Contains("M12 0h12v24", StringComparison.Ordinal));
    }

    // ---- REL-78 ----

    [Fact]
    [Trait("Rule", "REL-78")]
    public async Task REL78_two_new_names_at_the_last_place()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake());
        await world.FillAsync(49);

        var answers = await Task.WhenAll(world.PutAsync("one"), world.PutAsync("two"));

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], answers.Select(a => a.StatusCode).Order());
        Assert.Equal("icon_limit", await answers.Single(a => a.StatusCode == HttpStatusCode.Conflict).ErrorCodeAsync());
        Assert.Equal(50, await world.RowsAsync());
        // Full: refused before the converter.
        var calls = world.Converter!.Calls;
        await world.RefusedAsync(HttpStatusCode.Conflict, "icon_limit", world.PutAsync("three"));
        Assert.Equal(calls, world.Converter.Calls);
    }

    [Fact]
    [Trait("Rule", "REL-78")]
    public async Task REL78_the_same_new_name_twice_at_the_same_time()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake());

        var answers = await Task.WhenAll(world.PutAsync("github"), world.PutAsync("github"));

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], answers.Select(a => a.StatusCode).Order());
        Assert.Equal("icon_name_taken", await answers.Single(a => a.StatusCode == HttpStatusCode.Conflict).ErrorCodeAsync());
        Assert.Equal(1, await world.RowsAsync());
    }

    [Fact]
    [Trait("Rule", "REL-78")]
    public async Task REL78_two_replaces_and_a_remove_during_a_replace()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake(async (_, socket, cancel) =>
        {
            await gate.Task;
            await socket.WriteAsync(TestPng.Solid(128, 128, (0, 0, 0, 255)), cancel);
        }));
        await world.FillAsync(2);

        var replaces = new[] { world.PutAsync("old-1?replace=true"), world.PutAsync("old-1?replace=true") };
        await world.Converter!.FileCameAsync();
        await world.Converter.FileCameAsync();
        var late = world.PutAsync("old-2?replace=true");
        await world.IsAsync(HttpStatusCode.OK, world.RemoveAsync("old-2"));
        gate.SetResult();

        var urls = new List<string>();
        foreach (var replace in replaces) urls.Add(Url(await world.IsAsync(HttpStatusCode.OK, replace)));
        await world.RefusedAsync(HttpStatusCode.NotFound, "icon_not_found", late);
        var kept = Url(Assert.Single((await world.ListAsync()).GetProperty("icons").EnumerateArray()));
        Assert.Contains(kept, urls);
        Assert.Equal(HttpStatusCode.NotFound, (await world.PictureAsync(urls.Single(url => url != kept))).StatusCode);
    }

    [Fact]
    [Trait("Rule", "REL-78")]
    public async Task REL78_the_size_limit_is_exact()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake());
        // A comment is dropped from the file, so the size is the only thing that matters.
        var exact = IconWorld.Svg + "<!--" + new string('x', (50 * 1024) - IconWorld.Svg.Length - 7) + "-->";

        await world.AddedAsync("exact", exact);

        await world.RefusedAsync(HttpStatusCode.BadRequest, "icon_too_big", world.PutAsync("bigger", exact + " "));
        await world.RefusedAsync(HttpStatusCode.BadRequest, "icon_too_big", world.PutAsync("exact?replace=true", new byte[5 * 1024 * 1024]));
        Assert.Equal(1, await world.VersionAsync());
    }

    [Fact]
    [Trait("Rule", "REL-78")]
    public async Task REL78_a_lower_limit_keeps_the_icons_that_exist()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake());
        await world.FillAsync(3);
        (await world.Admin.PutAsJsonAsync("/api/admin/settings/Relay:MaxButtonIcons", new { value = "2" }, Cancel)).EnsureSuccessStatusCode();

        await world.IsAsync(HttpStatusCode.OK, world.PutAsync("old-1?replace=true"));
        await world.RefusedAsync(HttpStatusCode.Conflict, "icon_limit", world.PutAsync("new"));
        await world.IsAsync(HttpStatusCode.OK, world.PatchAsync("old-2", new { name = "renamed" }));

        Assert.Equal(3, await world.RowsAsync());
        Assert.Equal(2, (await world.ListAsync()).GetProperty("max").GetInt32());
    }

    [Fact]
    [Trait("Rule", "REL-78")]
    [Trait("Rule", "REL-49")]
    public async Task REL78_a_bot_deleted_during_an_upload_keeps_no_icon()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake(async (_, socket, cancel) =>
        {
            await gate.Task;
            await socket.WriteAsync(TestPng.Solid(128, 128, (0, 0, 0, 255)), cancel);
        }));
        await world.FillAsync(2);

        var upload = world.PutAsync("late");
        await world.Converter!.FileCameAsync();
        (await world.Builder.DeleteAsync($"/api/builder/bots/{world.BotId}", Cancel)).EnsureSuccessStatusCode();
        Assert.Equal(0, await world.RowsAsync());
        gate.SetResult();

        await world.RefusedAsync(HttpStatusCode.NotFound, "bot_not_found", upload);
        Assert.Equal(0, await world.RowsAsync());
    }

    // ---- REL-80 ----

    [Fact]
    [Trait("Rule", "REL-80")]
    public async Task REL80_a_change_of_an_icon_changes_no_message_and_no_press()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake());
        var bot = world.App.BotClient(world.Token);
        var (browser, userId) = await world.App.LoginAsync("Reader");
        var chat = new Chat(world.App, bot, world.BotId, browser, userId);
        (await browser.SayAsync(world.BotId, "/start")).EnsureSuccessStatusCode();
        var buttons = new[] { new[] { new { text = "PRs", icon = "github", callback_data = "prs" } } };
        var id = await chat.BotSaysAsync("pick", buttons);
        var before = (await chat.MessageAsync(id)).GetRawText();

        await world.AddedAsync("github");
        Assert.Equal("github", (await ChatListAsync(browser, world.BotId)).GetProperty("icons")[0].GetProperty("name").GetString());
        await world.IsAsync(HttpStatusCode.OK, world.PutAsync("github?replace=true"));
        await world.IsAsync(HttpStatusCode.OK, world.RemoveAsync("github"));

        Assert.Equal(before, (await chat.MessageAsync(id)).GetRawText());
        var start = await bot.UpdatesAsync();
        await bot.UpdatesAsync($"timeout=0&offset={start[^1].Id() + 1}");
        (await chat.PressAsync(id, "prs")).EnsureSuccessStatusCode();
        Assert.Equal("prs", Assert.Single(await bot.UpdatesAsync()).GetProperty("callback").GetProperty("data").GetString());
        await chat.BotSaysAsync("again", buttons);
    }

    // ---- REL-81, REL-33 ----

    [Fact]
    [Trait("Rule", "REL-81")]
    public async Task REL81_a_user_reads_the_list_and_anyone_the_picture()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Real());
        var made = await world.AddedAsync("github");
        var (user, _) = await world.App.LoginAsync("Reader");
        var logged = await world.App.AccessLogAsync();

        var response = await world.PictureAsync(Url(made));

        Assert.Equal("image/png", response.Content.Headers.ContentType?.ToString());
        Assert.Equal("private, max-age=31536000, immutable", response.Headers.NonValidated["Cache-Control"].ToString());
        Assert.Equal("default-src 'none'; sandbox", response.Headers.NonValidated["Content-Security-Policy"].ToString());
        Assert.Equal("nosniff", response.Headers.NonValidated["X-Content-Type-Options"].ToString());
        var picture = TestPng.Read(await response.Content.ReadAsByteArrayAsync(Cancel));
        Assert.Equal((128, 128), (picture.Width, picture.Height));
        Assert.Equal(logged, await world.App.AccessLogAsync());
        var list = await ChatListAsync(user, world.BotId);
        Assert.Equal($$"""{"version":1,"icons":[{"name":"github","tint":true,"url":"{{Url(made)}}"}]}""", list.GetRawText());
        Assert.Equal(HttpStatusCode.Unauthorized, (await world.App.Browser().GetAsync($"/api/bots/{world.BotId}/button-icons", Cancel)).StatusCode);
    }

    [Fact]
    [Trait("Rule", "REL-81")]
    [Trait("Rule", "REL-33")]
    public async Task REL81_the_version_grows_with_every_change()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake());
        var (user, _) = await world.App.LoginAsync("Reader");
        Assert.Equal(0, await StatusVersionAsync(user, world.BotId));
        Assert.Equal("""{"version":0,"icons":[]}""", (await ChatListAsync(user, world.BotId)).GetRawText());

        var last = 0;
        foreach (var change in (Func<Task<HttpResponseMessage>>[])
            [() => world.PutAsync("github"), () => world.PutAsync("github?replace=true"), () => world.PatchAsync("github", new { name = "gh" }),
             () => world.PatchAsync("gh", new { tint = false }), () => world.RemoveAsync("gh")])
        {
            (await change()).EnsureSuccessStatusCode();
            var version = await StatusVersionAsync(user, world.BotId);
            Assert.True(version > last, $"{version} after {last}");
            Assert.Equal(version, (await ChatListAsync(user, world.BotId)).GetProperty("version").GetInt32());
            last = version;
        }
    }

    [Fact]
    [Trait("Rule", "REL-81")]
    [Trait("Rule", "REL-64")]
    public async Task REL81_a_private_bot_has_no_list_for_others()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake());
        await world.AddedAsync("github");
        (await world.Builder.PutAsJsonAsync($"/api/builder/bots/{world.BotId}/visibility", new { @private = true }, Cancel)).EnsureSuccessStatusCode();
        var (other, _) = await world.App.LoginAsync("Reader");

        await world.RefusedAsync(HttpStatusCode.NotFound, "bot_not_found", other.GetAsync($"/api/bots/{world.BotId}/button-icons", Cancel));

        Assert.Single((await ChatListAsync(world.Builder, world.BotId)).GetProperty("icons").EnumerateArray());
        await world.RefusedAsync(HttpStatusCode.NotFound, "bot_not_found", other.GetAsync("/api/bots/999/button-icons", Cancel));
    }

    [Fact]
    [Trait("Rule", "REL-81")]
    [Trait("Rule", "REL-33")]
    public async Task REL81_a_suspended_bot_shows_no_icon_until_it_is_back()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake());
        var made = await world.AddedAsync("github");
        var (user, _) = await world.App.LoginAsync("Reader");
        async Task SuspendAsync(bool suspended) =>
            (await world.Admin.PostAsJsonAsync($"/api/admin/bots/{world.BotId}/suspend", new { suspended }, Cancel)).EnsureSuccessStatusCode();

        await SuspendAsync(true);

        Assert.Equal(0, await StatusVersionAsync(user, world.BotId));
        Assert.Equal("""{"version":0,"icons":[]}""", (await ChatListAsync(user, world.BotId)).GetRawText());
        Assert.Equal(HttpStatusCode.NotFound, (await world.PictureAsync(Url(made))).StatusCode);
        await SuspendAsync(false);
        Assert.Equal(1, await StatusVersionAsync(user, world.BotId));
        Assert.Single((await ChatListAsync(user, world.BotId)).GetProperty("icons").EnumerateArray());
        Assert.Equal(HttpStatusCode.OK, (await world.PictureAsync(Url(made))).StatusCode);
    }

    [Fact]
    [Trait("Rule", "REL-81")]
    public async Task REL81_a_guessed_address_is_404_and_not_kept()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake());
        var url = Url(await world.AddedAsync("github"));
        var (second, _) = await IconWorld.NewBotAsync(world.Builder, "second_bot");

        foreach (var guess in (string[])[
            url.Replace($"/{world.BotId}/", $"/{second}/", StringComparison.Ordinal), $"/button-icons/{world.BotId}/AAAAAAAAAAAAAAAAAAAAAA.png",
            $"/button-icons/{world.BotId}/github.png", "/button-icons/999/x.png"])
        {
            var response = await world.PictureAsync(guess);
            Assert.True(response.StatusCode == HttpStatusCode.NotFound, $"{guess}: {(int)response.StatusCode}");
            Assert.True(response.Headers.CacheControl is { NoStore: true }, $"{guess}: {response.Headers.CacheControl}");
        }
    }
}
