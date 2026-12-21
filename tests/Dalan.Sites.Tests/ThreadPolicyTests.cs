using System.Text.Json.Nodes;
using Dalan.WebConsole;

namespace Dalan.Sites.Tests;

public class ThreadPolicyTests
{
    static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch.AddDays(1);
    static readonly ModelInfo[] Catalog = [
        new("cheap", "claude", 1, ["docs", "code"], ["low", "medium"], 0),
        new("standard", "claude", 2, ["code", "tests"], ["low", "medium", "high"], 1),
        new("strong", "codex", 3, ["code", "reasoning"], ["high", "xhigh"], 2)
    ];

    [Fact, Trait("Rule", "CON-401")]
    public void Legacy_hands_use_standard_and_manual_effort_must_be_supported()
    {
        Assert.Equal(new Candidate("standard", "claude", "medium"), Routing.Decide(TaskSpec.None, Catalog, []).Candidates[0]);
        Assert.False(Routing.Decide(TaskSpec.None, Catalog, [], "strong", "medium").Ok);
        Assert.False(Routing.Decide(TaskSpec.None, Catalog, [], "absent").Ok);
    }

    [Fact, Trait("Rule", "CON-403"), Trait("Rule", "CON-411")]
    public void Size_and_required_rules_survive_pins_and_shortages()
    {
        var edit = TaskSpec.None with { Category = "edit", Complexity = "low" };
        Assert.Equal("cheap", Routing.Decide(edit, Catalog, []).Candidates[0].Model);
        var risky = edit with { Category = "architecture", Risk = "high" };
        Assert.Equal("high", Routing.Decide(risky, Catalog, []).Candidates[0].Effort);
        Assert.False(Routing.Decide(risky, Catalog[..2], []).Ok);
        Assert.False(Routing.Decide(risky, Catalog, [], "cheap").Ok);
        var rule = new RouteRule("*", "codex", 0, "", "", false);
        Assert.True(Routing.Decide(edit, Catalog[..2], [rule]).Ok);
        Assert.False(Routing.Decide(edit, Catalog[..2], [rule with { Required = true }]).Ok);
        Assert.False(Routing.Decide(edit with { Category = "image" }, Catalog, []).Ok);
        Assert.Equal("high", Routing.Decide(TaskSpec.None, Catalog, [], steps: 1).Candidates[0].Effort);
    }

    static JsonObject Usage(int room) => new()
    {
        ["at"] = Now.ToString("O"),
        ["five_hour"] = new JsonObject { ["used"] = 1d, ["resets_at"] = Now.AddHours(2).ToString("O") },
        ["seven_day"] = new JsonObject { ["used"] = 100d-room, ["resets_at"] = Now.AddDays(2).ToString("O") }
    };

    [Theory, Trait("Rule", "CON-404"), Trait("Rule", "CON-405")]
    [InlineData(0, 0)]
    [InlineData(15, 1)]
    [InlineData(20, 1)]
    [InlineData(50, 1)]
    [InlineData(51, 2)]
    public void Both_windows_limit_all_projects(int room, int slots)
    {
        var policy = new QuotaPolicy();
        var bands = new[] { 0, 0, 0, room }.Select(x => policy.Read(Usage(x), Now).Band).ToArray();
        Assert.Equal(slots, policy.Limit(bands, 4));
        Assert.Equal(4, policy.Limit(["high", "high", "high"], 4));
        Assert.Equal(1, policy.Limit(["high", "high", "high"], 1));
        Assert.Equal("unknown", policy.Read(Usage(room), Now.AddHours(3)).Band);
        Assert.Equal("mid", policy.Read(Usage(52), Now, "mid").Band);
        Assert.Equal("unknown", policy.Read(new(), Now).Band);
    }

    [Fact, Trait("Rule", "CON-406"), Trait("Rule", "CON-407"), Trait("Rule", "CON-408")]
    public void Only_success_releases_dependencies_and_aging_prevents_starvation()
    {
        var states = new Dictionary<string, string> { ["a"] = "done" };
        var k = JsonNode.Parse("""{"after":["a","b"]}""")!.AsObject();
        Assert.False(TaskGraph.Ready(k, states));
        foreach (var failed in new[] { "failed", "cancelled", "stopped", "queued" })
        {
            states["b"] = failed;
            Assert.False(TaskGraph.Ready(k, states));
        }
        states["b"] = "done";
        Assert.True(TaskGraph.Ready(k, states));
        k["after"] = new JsonArray(12);
        Assert.False(TaskGraph.Ready(k, states));
        Assert.True(Routing.Overlap(["src/a"], ["src/"]));
        Assert.False(Routing.Overlap(["src/a"], ["src/abc"]));
        Assert.True(TaskGraph.Rank("low", 6000, 1800) < TaskGraph.Rank("high", 0, 1800));
    }

    [Fact, Trait("Rule", "CON-409")]
    public void Red_requires_an_assertion_before_green()
    {
        const string green = """[[console:tdd]] {"phase":"green","evidence":"login test passed"}""";
        Assert.Equal("", TaskGraph.Phase("", green));
        Assert.Equal("", TaskGraph.Phase("", """[[console:tdd]] {"phase":"red","kind":"build","evidence":"missing SDK"}"""));
        var red = TaskGraph.Phase("", """[[console:tdd]] {"phase":"red","kind":"assertion","evidence":"login expected 200 got 401"}""");
        Assert.Equal("red", red);
        Assert.Equal("green", TaskGraph.Phase(red, green));
    }

    [Fact, Trait("Rule", "CON-410"), Trait("Rule", "CON-412"), Trait("Rule", "CON-416")]
    public void Compatible_fallback_and_history_do_not_lower_a_risk_floor()
    {
        Assert.Equal("strong", Routing.Decide(TaskSpec.None, Catalog[2..], []).Candidates[0].Model);
        Assert.Equal("standard", Routing.Decide(TaskSpec.None, Catalog[..2], []).Candidates[0].Model);
        Assert.Equal(0, RouteStats.Penalty(4, 4, 5));
        Assert.True(RouteStats.Penalty(10, 7, 5) > 0);
        Assert.Equal("high", Routing.Planning("Design a critical concurrent scheduler").Risk);
        Assert.Equal("low", Routing.Planning("سلام").Complexity);
    }
}
