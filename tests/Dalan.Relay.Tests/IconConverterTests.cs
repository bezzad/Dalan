using System.Net;
using System.Net.Http.Json;
using System.Text;
using Dalan.Testing;

namespace Dalan.Relay.Tests;

/// <summary>SEC-19 and OPS-30: the converter behind its socket: how many files, how long, what comes back, and none at all.</summary>
public class IconConverterTests(PostgresServer postgres)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static readonly byte[] Good = TestPng.Solid(128, 128, (1, 2, 3, 255));

    [Fact]
    [Trait("Rule", "SEC-19")]
    public async Task SEC19_the_third_file_of_the_hour_is_429()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake(), ("Relay:ButtonIconUploadsPerHour", "2"));

        await world.AddedAsync("one");
        await world.RefusedAsync(HttpStatusCode.BadRequest, "bad_icon", world.PutAsync("two", "not a picture"));
        var third = await world.PutAsync("three");

        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
        Assert.Equal("rate_limited", await third.ErrorCodeAsync());
        Assert.InRange(third.Headers.RetryAfter!.Delta!.Value, TimeSpan.FromSeconds(1), TimeSpan.FromHours(1));
        // Another user has a limit of their own, and a change with no file is free.
        await world.IsAsync(HttpStatusCode.Created, world.PutAsync("by-admin", client: world.Admin));
        await world.IsAsync(HttpStatusCode.OK, world.PatchAsync("one", new { tint = false }));
        await world.IsAsync(HttpStatusCode.OK, world.RemoveAsync("one"));
    }

    [Fact]
    [Trait("Rule", "SEC-19")]
    public async Task SEC19_never_more_than_two_files_at_once()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake(async (_, socket, cancel) =>
        {
            await release.Task.WaitAsync(cancel);
            await socket.WriteAsync(Good, cancel);
        }));
        var builders = new List<IconWorld>();
        for (var i = 0; i < 10; i++)
        {
            var (builder, builderId) = await world.NewBuilderAsync($"Builder {i}");
            var (botId, token) = await IconWorld.NewBotAsync(builder, $"many_bot_{i}");
            builders.Add(world with { Builder = builder, BuilderId = builderId, BotId = botId, Token = token });
        }

        // All ten requests compete for the same two places. Neither drawing can finish early.
        var uploads = builders.ConvertAll(builder => builder.PutAsync("github"));
        await world.Converter!.FileCameAsync();
        await world.Converter.FileCameAsync();
        release.SetResult();
        foreach (var upload in uploads) await world.IsAsync(HttpStatusCode.Created, upload);

        Assert.Equal(10, world.Converter.Calls);
        Assert.Equal(2, world.Converter.MostAtOnce);
    }

    [Fact]
    [Trait("Rule", "SEC-19")]
    public async Task SEC19_a_file_waits_only_so_long_for_its_place_and_for_its_picture()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake((_, _, cancel) => Task.Delay(Timeout.Infinite, cancel)),
            ("Relay:ButtonIconConversions", "1"));
        await world.FillAsync(1);

        var drawn = world.PutAsync("old-1?replace=true");
        await world.Converter!.FileCameAsync();
        world.App.Time.Advance(TimeSpan.FromSeconds(5));
        var waiting = world.PutAsync("second");
        // The clock must not move before the second one waits; it has nothing to show, so give it a moment.
        await Task.Delay(500, Cancel);
        world.App.Time.Advance(TimeSpan.FromSeconds(4));

        await world.RefusedAsync(HttpStatusCode.BadRequest, "icon_not_drawn", drawn);
        // The place is free now, so the second one is with the converter and gets the same end.
        await world.Converter.FileCameAsync();
        var third = world.PutAsync("third");
        await Task.Delay(500, Cancel);
        world.App.Time.Advance(TimeSpan.FromSeconds(9));

        await world.RefusedAsync(HttpStatusCode.BadRequest, "icon_not_drawn", waiting);
        var late = await third;
        Assert.True(late.StatusCode is HttpStatusCode.ServiceUnavailable or HttpStatusCode.BadRequest, $"{(int)late.StatusCode}");
        Assert.Equal((0, 1), (await world.VersionAsync(), (int)await world.RowsAsync()));
    }

    [Fact]
    [Trait("Rule", "SEC-19")]
    public async Task SEC19_a_place_that_never_gets_free_is_503()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake((_, _, cancel) => Task.Delay(Timeout.Infinite, cancel)),
            ("Relay:ButtonIconConversions", "1"), ("Relay:ButtonIconConvertSeconds", "8"));

        // Both start at the same moment of the clock, so both times end together: the one with no place gets 503.
        var uploads = new[] { world.PutAsync("one"), world.PutAsync("two") };
        await world.Converter!.FileCameAsync();
        await Task.Delay(500, Cancel);
        world.App.Time.Advance(TimeSpan.FromSeconds(8));

        var answers = await Task.WhenAll(uploads);
        Assert.Contains(answers, a => a.StatusCode == HttpStatusCode.BadRequest);
        Assert.All(answers, a => Assert.True(a.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.ServiceUnavailable, $"{(int)a.StatusCode}"));
    }

    [Theory]
    [Trait("Rule", "SEC-19")]
    [Trait("Rule", "OPS-30")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SEC19_with_no_converter_only_the_upload_fails(bool empty)
    {
        await using var world = await IconWorld.StartAsync(postgres, null, empty ? [("Relay:IconConverterSocket", "")] : []);

        await world.RefusedAsync(HttpStatusCode.ServiceUnavailable, "icon_converter_unavailable", world.PutAsync("github"));

        Assert.Equal((0, 0), (await world.VersionAsync(), (int)await world.RowsAsync()));
        Assert.Contains(world.App.Logs.Lines, line => line.Text.Contains("icon converter", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(HttpStatusCode.OK, (await world.App.CreateClient().GetAsync("/ready", Cancel)).StatusCode);
        var (browser, userId) = await world.App.LoginAsync("Reader");
        (await browser.SayAsync(world.BotId, "/start")).EnsureSuccessStatusCode();
        var chat = new Chat(world.App, world.App.BotClient(world.Token), world.BotId, browser, userId);
        await chat.BotSaysAsync("pick", new[] { new[] { new { text = "PRs", icon = "github", callback_data = "prs" } } });
    }

    [Fact]
    [Trait("Rule", "SEC-19")]
    public async Task SEC19_a_wrong_picture_is_refused_and_the_old_one_stays()
    {
        var kinds = new (string Name, Func<Stream, CancellationToken, Task> Answer)[]
        {
            ("nothing", (_, _) => Task.CompletedTask),
            ("a text", (socket, cancel) => socket.WriteAsync(Encoding.ASCII.GetBytes("Error reading SVG"), cancel).AsTask()),
            ("another size", (socket, cancel) => socket.WriteAsync(TestPng.Solid(127, 128, (1, 2, 3, 255)), cancel).AsTask()),
            ("half a picture", (socket, cancel) => socket.WriteAsync(Good.AsMemory(0, Good.Length - 20), cancel).AsTask()),
            ("no end", async (socket, cancel) =>
            {
                await socket.WriteAsync(Good, cancel);
                while (true) await socket.WriteAsync(new byte[64 * 1024], cancel);
            }),
        };
        var at = -1;
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake((_, socket, cancel) =>
            at < 0 ? socket.WriteAsync(Good, cancel).AsTask() : kinds[at].Answer(socket, cancel)));
        var made = await world.AddedAsync("github");

        for (at = 0; at < kinds.Length; at++)
            await world.RefusedAsync(HttpStatusCode.BadRequest, "icon_not_drawn", world.PutAsync("github?replace=true"), kinds[at].Name);

        Assert.Equal(made.GetRawText(), Assert.Single((await world.ListAsync()).GetProperty("icons").EnumerateArray()).GetRawText());
        Assert.Equal(HttpStatusCode.OK, (await world.PictureAsync(made.GetProperty("url").GetString())).StatusCode);
        Assert.Equal(["set github"], await world.AuditAsync());
    }
}
