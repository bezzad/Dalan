using System.Text.Json.Nodes;

namespace Dalan.WebConsole;

public sealed record QuotaBand(string Band, double Room, DateTimeOffset? Reset = null);

/// <summary>CON-404..406. Only an actual read can release an exhausted account.</summary>
public sealed record QuotaPolicy(int Fresh = 600, int Low = 20, int High = 50, int Margin = 5, int Unknown = 2,
    int Many = 4, int Two = 2, int OneHigh = 2)
{
    internal static QuotaPolicy Of(Cfg cfg)
    {
        int Value(string key) => (int)cfg.Raw.Long(key);
        return new(Value("quota_fresh"), Value("quota_low"), Value("quota_high"), Value("quota_hysteresis"),
            Value("quota_unknown_slots"), Value("slots_many"), Value("slots_two"), Value("slots_one_high"));
    }

    public QuotaBand Read(JsonObject data, DateTimeOffset now, string previous = "")
    {
        var unknown = new QuotaBand(previous == "full" ? "full" : "unknown", 0);
        if (data.ContainsKey("error") || data.Bool("stale")) return unknown;
        var room = 100d;
        var known = 0;
        DateTimeOffset? reset = null, full = null;
        foreach (var key in new[] { "five_hour", "seven_day" })
        {
            var w = data.O(key);
            var used = w.Num("used", -1);
            if (used is < 0 or > 100 || !DateTimeOffset.TryParse(w.Str("resets_at"), out var end) || end <= now) continue;
            if (used >= 100 && (full == null || end > full)) full = end;
            if (!DateTimeOffset.TryParse(w.Str("at", data.Str("at")), out var at) || at > now || now - at > TimeSpan.FromSeconds(Fresh)) continue;
            known++;
            if (100 - used <= room) (room, reset) = (100 - used, end);
        }
        if (full != null) return new("full", 0, full);
        if (known != 2) return unknown;
        var low = Low + (previous == "low" ? Margin : 0);
        var high = High + (previous is "low" or "mid" ? Margin : 0);
        return new(room < low ? "low" : room <= high ? "mid" : "high", room, reset);
    }

    public int Limit(IReadOnlyList<string> bands, int ceiling)
    {
        var count = bands.Count(b => b is "mid" or "high");
        int places = count switch
        {
            >= 3 => Many, 2 => Two, 1 => bands.Contains("high") ? OneHigh : 1,
            _ => bands.Contains("low") ? 1 : bands.Contains("unknown") ? Unknown : 0
        };
        return Math.Min(ceiling, places);
    }
}

sealed record Resource(string Engine, string Name, JsonObject Data, List<string> Models, JsonObject Efforts)
{
    internal string Key => Engine + "/" + Name;
    internal QuotaBand Quota = new("unknown", 0);
    internal int Active;

    internal bool Offers(Candidate c) => Engine == c.Engine && (Models.Count == 0 || Models.Contains(c.Model))
        && (c.Effort == "default" || !Efforts.O(c.Model).ContainsKey("levels") || Efforts.O(c.Model).Strings("levels").Contains(c.Effort));
}

/// <summary>One pass. Fetches launch outside Threads.Gate. The reservation ledger is the running tasks in the store.</summary>
sealed class Capacity(QuotaPolicy policy, List<Resource> accounts)
{
    static readonly Dictionary<string, string> Bands = [];
    internal int Limit { get; private set; }
    internal List<Resource> AccountsNow => accounts;

    internal static Capacity Snapshot(Cfg cfg, List<ModelInfo> models)
    {
        var accounts = new List<Resource>();
        if (models.Any(m => m.Engine == "claude"))
            foreach (var a in Usage.All(cfg, waitSec: 0).OfType<JsonObject>())
                accounts.Add(new("claude", a.Str("name"), a, [], new()));
        if (models.Any(m => m.Engine == "codex"))
            foreach (var a in CodexUsage.All(cfg, waitSec: 0).OfType<JsonObject>())
            {
                if (a.Str("error") == "not_ready") continue;
                var info = new JsonObject();
                var offered = CodexAccounts.Offered(info, a.Str("name"));
                accounts.Add(new("codex", a.Str("name"), a, offered, info));
            }
        return new(QuotaPolicy.Of(cfg), accounts);
    }

    internal void Begin(DateTimeOffset now, int ceiling, IEnumerable<string> running)
    {
        var counts = running.CountBy(x => x).ToDictionary();
        foreach (var key in Bands.Keys.Except(accounts.Select(a => a.Key)).ToArray()) Bands.Remove(key);
        foreach (var a in accounts)
        {
            a.Quota = policy.Read(a.Data, now, Bands.GetValueOrDefault(a.Key, ""));
            Bands[a.Key] = a.Quota.Band;
            a.Active = counts.GetValueOrDefault(a.Key);
        }
        Limit = policy.Limit(accounts.Select(x => x.Quota.Band).ToArray(), ceiling);
    }

    internal IEnumerable<Resource> Eligible(Candidate c, string pin, string preferred, bool confirmed, bool heavy, bool free)
    {
        return accounts.Where(a => a.Offers(c) && (pin == "" || a.Name == pin)
            && (free || (a.Quota.Band != "full" && (!confirmed || a.Quota.Band != "unknown")
            && a.Active < (a.Quota.Band switch { "high" when !heavy => policy.OneHigh, "unknown" => Math.Min(policy.Unknown, heavy ? 1 : policy.Unknown), _ => 1 }))))
            .OrderByDescending(a => a.Name == preferred).ThenByDescending(a => a.Quota.Room / (1 + a.Active))
            .ThenBy(a => a.Active).ThenBy(a => a.Quota.Reset);
    }
}
