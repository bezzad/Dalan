using System.Text.Json.Nodes;

namespace Dalan.WebConsole;

/// <summary>CON-400: what the main session says about a task: its kind, the capabilities it needs, how hard and risky it is,
/// how much it changes, how it is accepted, whether it is test-first and which paths it changes. "" when not said.</summary>
public sealed record TaskSpec(string Category, IReadOnlyList<string> Needs, string Complexity, string Risk, string Scope,
    string Accept, bool Tdd, IReadOnlyList<string> Touches, string Why)
{
    public string Key { get; init; } = "";
    public string Deliverables { get; init; } = "";
    public string Workload { get; init; } = "";
    public string Engine { get; init; } = "";
    public string PreferredModel { get; init; } = "";
    public string PreferredEffort { get; init; } = "";
    public IReadOnlyList<string> Preferred { get; init; } = [];
    public static readonly TaskSpec None = new("", [], "", "", "", "", false, [], "");

    /// <summary>CON-400: no kind and no size: the task runs on the fixed policy `route_missing`.</summary>
    public bool Missing => Category.Length == 0 && Complexity.Length == 0 && Risk.Length == 0;

    /// <summary>CON-400: the spec of a hand, and each bad field (dropped, named once to the main session).</summary>
    public static (TaskSpec Spec, List<string> Bad) Of(JsonNode? o)
    {
        var bad = new List<string>();
        string One(string key, string[] allowed)
        {
            var v = o.Str(key).Trim().ToLowerInvariant();
            if (v.Length == 0 || allowed.Contains(v)) return v;
            bad.Add($"{key} \"{Routing.Cut(v, 30)}\" (use {string.Join(", ", allowed)})");
            return "";
        }
        List<string> ListOf(string key)
        {
            if (o is JsonObject obj && obj.ContainsKey(key) && (obj[key] is not JsonArray a || a.Any(x => x.Text().Trim().Length == 0)))
                bad.Add(key);
            return o.Strings(key).Select(x => x.Trim()).Distinct().ToList();
        }
        var needs = ListOf("needs");
        var prefer = ListOf("preferred");
        if (needs.Concat(prefer).Any(n => !Routing.Caps.Contains(n))) bad.Add("capability");
        var touches = ListOf("touches").Select(Routing.CleanPath).Distinct().ToList();
        if (touches.Any(x => x.Length == 0)) bad.Add("touches");
        _ = ListOf("after");
        if (o is JsonObject raw)
        {
            foreach (var key in new[] { "id", "category", "engine", "account", "effort", "model", "risk", "scope", "workload", "priority",
                         "accept", "complexity", "deliverables", "why", "preferred_model", "preferred_effort" })
                if (raw.ContainsKey(key) && raw.Str(key).Trim().Length == 0) bad.Add(key);
            if (raw.ContainsKey("tdd") && !(raw["tdd"] is JsonValue b && b.TryGetValue(out bool _))) bad.Add("tdd");
        }
        if (o.Str("id").Length > 80 || o.Str("id").Any(ch => !(char.IsLetterOrDigit(ch) || ch is '-' or '_'))) bad.Add("id");
        _ = One("priority", ["low", "normal", "high"]);
        return (new TaskSpec(One("category", Routing.Categories), needs, One("complexity", Routing.Levels), One("risk", Routing.Levels),
            One("scope", Routing.Scopes), o.Str("accept").Trim(), o.Bool("tdd"), touches, Routing.Cut(o.Str("why").Trim(), 200))
        {
            Key = o.Str("id"), Deliverables = o.Str("deliverables"), Workload = One("workload", Routing.Scopes),
            Engine = One("engine", ["claude", "codex"]), Preferred = prefer, PreferredModel = o.Str("preferred_model"),
            PreferredEffort = One("preferred_effort", Routing.Efforts)
        }, bad);
    }

    public JsonObject ToJson()
    {
        var o = new JsonObject();
        if (Category.Length > 0) o["category"] = Category;
        if (Needs.Count > 0) o["needs"] = J.Arr(Needs);
        if (Complexity.Length > 0) o["complexity"] = Complexity;
        if (Risk.Length > 0) o["risk"] = Risk;
        if (Scope.Length > 0) o["scope"] = Scope;
        if (Accept.Length > 0) o["accept"] = Accept;
        if (Tdd) o["tdd"] = true;
        if (Touches.Count > 0) o["touches"] = J.Arr(Touches);
        if (Why.Length > 0) o["why"] = Why;
        if (Key.Length > 0) o["id"] = Key;
        if (Engine.Length > 0) o["engine"] = Engine;
        if (Deliverables.Length > 0) o["deliverables"] = Deliverables;
        if (Workload.Length > 0) o["workload"] = Workload;
        if (Preferred.Count > 0) o["preferred"] = J.Arr(Preferred);
        if (PreferredModel.Length > 0) o["preferred_model"] = PreferredModel;
        if (PreferredEffort.Length > 0) o["preferred_effort"] = PreferredEffort;
        return o;
    }

    /// <summary>A kept spec (an old task has none: <see cref="None"/>).</summary>
    public static TaskSpec FromJson(JsonNode? o) => o is JsonObject ? Of(o).Spec : None;
}

/// <summary>CON-402: one model the router may use: its engine, tier (0 unrated, 1 cheap, 2 standard, 3 strong), capabilities,
/// efforts (none for a free or local model), its order in its engine's own list, and whether it waits for no usage limit.</summary>
public sealed record ModelInfo(string Id, string Engine, int Tier, IReadOnlyList<string> Caps, IReadOnlyList<string> Efforts, int Order, bool Free = false);

/// <summary>CON-403: one owner's rule: for a category (or "*"), an engine, a tier, a model or a capability, preferred or required.</summary>
public sealed record RouteRule(string Category, string Engine, int Tier, string Model, string Need, bool Required);

/// <summary>A fitting model and the effort to run it with.</summary>
public sealed record Candidate(string Model, string Engine, string Effort);

/// <summary>CON-403: the router's answer: the fitting models in order, the reason, or why none fits.</summary>
public sealed record RoutePlan(IReadOnlyList<Candidate> Candidates, string Reason, string Refused = "")
{
    public bool Ok => Refused.Length == 0 && Candidates.Count > 0;
}

/// <summary>CON-401..CON-403, CON-411: the model, effort and engine of each task, by deterministic code. Never a guess: only
/// the models that are on, their own efforts, and the tiers and capabilities the owner's settings give.</summary>
public static class Routing
{
    public static readonly string[] Categories = ["edit", "bug", "feature", "frontend", "backend", "architecture", "tests", "docs", "copy", "image", "review", "research"];
    public static readonly string[] Caps = ["code", "reasoning", "frontend", "image", "docs", "persian", "tests"];
    /// <summary>CON-402: what every coding model can do; anything else only from `model_caps`.</summary>
    public static readonly string[] BaseCaps = ["code", "reasoning", "frontend", "docs", "tests"];
    public static readonly string[] Levels = ["low", "medium", "high"];
    public static readonly string[] Scopes = ["small", "medium", "large"];
    public static readonly string[] Tiers = ["", "cheap", "standard", "strong"];
    /// <summary>The effort ladder; each engine keeps the ones it knows.</summary>
    public static readonly string[] Efforts = ["low", "medium", "high", "xhigh", "max"];

    internal static string Cut(string s, int n) => s.Length > n ? s[..n] + "…" : s;

    /// <summary>A path prefix as the hand wrote it, without "./" and a leading "/"; "" for nothing or "..".</summary>
    public static string CleanPath(string p)
    {
        p = p.Trim().Replace('\\', '/');
        while (p.StartsWith("./", StringComparison.Ordinal)) p = p[2..];
        if (p.StartsWith('/') || p.Contains(':') || p.Split('/').Contains("..")) return "";
        p = string.Join("/", p.Split('/', StringSplitOptions.RemoveEmptyEntries).Where(part => part != "."));
        return p.Length == 0 || p.Length > 200 || p.Split('/').Contains("..") ? "" : p;
    }

    /// <summary>CON-408: two path sets overlap when one path is a prefix of another (an empty set overlaps nothing).</summary>
    public static bool Overlap(IReadOnlyList<string> a, IReadOnlyList<string> b) =>
        a.Any(x => b.Any(y => Under(x, y) || Under(y, x)));

    static bool Under(string path, string prefix) =>
        prefix == "*" || path.Equals(prefix, StringComparison.OrdinalIgnoreCase) || (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && (prefix.EndsWith('/') || path[prefix.Length] == '/'));

    public static int TierOf(string name) => Math.Max(0, Array.IndexOf(Tiers, name));

    /// <summary>CON-402: the tier a pattern map gives a model (the first matching pattern; exact names first), 0 when none.</summary>
    public static int TierOf(string model, IReadOnlyList<(string Pattern, string Tier)> tiers)
    {
        foreach (var (p, t) in tiers.OrderBy(x => x.Pattern.Contains('*') ? 1 : 0))
            if (Glob(p, model)) return TierOf(t);
        return 0;
    }

    /// <summary>CON-402: the capabilities of a model: the base ones and every matching pattern's.</summary>
    public static List<string> CapsOf(string model, IReadOnlyList<(string Pattern, IReadOnlyList<string> Caps)> caps) =>
        BaseCaps.Concat(caps.Where(x => Glob(x.Pattern, model)).SelectMany(x => x.Caps)).Where(Caps.Contains).Distinct().ToList();

    /// <summary>A name pattern where * matches any text, without case.</summary>
    public static bool Glob(string pattern, string text)
    {
        var parts = pattern.Split('*');
        if (parts.Length == 1) return string.Equals(pattern, text, StringComparison.OrdinalIgnoreCase);
        if (text.Length < parts[0].Length + parts[^1].Length || !text.StartsWith(parts[0], StringComparison.OrdinalIgnoreCase)
            || !text.EndsWith(parts[^1], StringComparison.OrdinalIgnoreCase)) return false;
        var at = parts[0].Length;
        var end = text.Length - parts[^1].Length;
        foreach (var mid in parts[1..^1])
        {
            if (mid.Length == 0) continue;
            var i = end > at ? text.IndexOf(mid, at, end - at, StringComparison.OrdinalIgnoreCase) : -1;
            if (i < 0) return false;
            at = i + mid.Length;
        }
        return true;
    }

    /// <summary>CON-403: the lowest tier and the effort a task's size asks for: the larger of complexity and risk (a large
    /// scope one tier more); high complexity with high risk asks xhigh.</summary>
    public static (int Tier, string Effort) Size(TaskSpec s)
    {
        var level = Math.Max(Array.IndexOf(Levels, s.Complexity), Array.IndexOf(Levels, s.Risk)) + 1;
        if (level == 0) level = s.Category is "edit" or "docs" ? 1 : 2;
        if (s.Category == "architecture") level = 3;
        var tier = Math.Min(3, level + (s.Scope == "large" ? 1 : 0));
        return (tier, s.Complexity == "high" && s.Risk == "high" ? "xhigh" : Levels[tier - 1]);
    }

    public static TaskSpec Planning(string text)
    {
        bool Has(params string[] words) => words.Any(w => text.Contains(w, StringComparison.OrdinalIgnoreCase));
        if (Has("architecture", "scheduler", "concurrency", "critical", "security", "migration", "معماری", "زمان‌بند", "هم‌زمانی", "امنیت", "حیاتی"))
            return TaskSpec.None with { Category = "architecture", Complexity = "high", Risk = "high" };
        if (Has("api", "fix", "bug", "implement", "باگ", "پیاده", "اصلاح")) return TaskSpec.None with { Complexity = "medium" };
        return TaskSpec.None with { Complexity = text.Length < 80 ? "low" : text.Length > 1200 ? "high" : "medium" };
    }

    /// <summary>The effort a model runs: the asked one when it knows it, else the nearest higher one, else its highest; "default"
    /// for a model with no efforts (free or local).</summary>
    public static string EffortFor(ModelInfo m, string effort)
    {
        if (m.Efforts.Count == 0) return "default";
        if (m.Efforts.Contains(effort)) return effort;
        var want = Array.IndexOf(Efforts, effort);
        var higher = m.Efforts.Where(e => Array.IndexOf(Efforts, e) > want).OrderBy(e => Array.IndexOf(Efforts, e)).FirstOrDefault();
        return higher ?? m.Efforts.OrderBy(e => Array.IndexOf(Efforts, e)).Last();
    }

    /// <summary>CON-401..CON-403, CON-411: the fitting models of a task, the cheapest that is enough first. `pinModel` and
    /// `pinEffort` come from the hand; `steps` is how many times it was escalated. `auto` off, or no spec: `missing`'s tier
    /// (cheap, standard or strong) with medium effort.</summary>
    public static RoutePlan Decide(TaskSpec spec, IReadOnlyList<ModelInfo> catalog, IReadOnlyList<RouteRule> rules,
        string pinModel = "", string pinEffort = "", int steps = 0, bool auto = true, string missing = "standard",
        Func<ModelInfo, string, double>? penalty = null)
    {
        var mine = rules.Where(r => r.Category == "*" || r.Category == spec.Category).ToList();
        var hard = mine.Where(r => r.Required).ToList();
        var needs = spec.Needs.Concat(hard.Select(r => r.Need)).Where(n => n != "").ToHashSet();
        if (spec.Category == "image") needs.Add("image");
        if (spec.Tdd) needs.Add("tests");
        var (tier, effort) = Size(spec);
        var pinned = pinModel is not ("" or "default");
        if (spec.Missing) tier = pinned && spec.Scope != "large" ? 0 : Math.Max(tier, TierOf(missing));
        if (!auto && !pinned) tier = Math.Max(tier, TierOf(missing));
        tier = Math.Max(tier, hard.Select(r => r.Tier).DefaultIfEmpty().Max());
        if (Array.IndexOf(Efforts, spec.PreferredEffort) > Array.IndexOf(Efforts, effort)) effort = spec.PreferredEffort;
        for (var i = 0; i < steps; i++)
        {
            var e = Array.IndexOf(Efforts, effort);
            if (e < 2) effort = Efforts[e + 1];
            else if (tier < 3 && !pinned) tier++;
            else if (e < Efforts.Length - 1) effort = Efforts[e + 1];
        }
        bool Match(RouteRule r, ModelInfo m) => (r.Engine == "" || m.Engine == r.Engine) && (r.Model == "" || Glob(r.Model, m.Id))
            && (r.Tier == 0 || m.Tier >= r.Tier) && (r.Need == "" || m.Caps.Contains(r.Need));
        int Prefer(ModelInfo m) => mine.FindIndex(r => !r.Required && Match(r, m)) is var i && i >= 0 ? i : int.MaxValue;
        var lockedEffort = pinEffort is not ("" or "default");
        var list = catalog.Where(m => (!pinned || m.Id == pinModel) && (spec.Engine == "" || spec.Engine == m.Engine)
            && m.Tier >= tier && hard.All(r => Match(r, m)) && needs.All(m.Caps.Contains)
            && (!lockedEffort || m.Efforts.Contains(pinEffort)))
            .Select(m => (Info: m, Effort: lockedEffort ? pinEffort : EffortFor(m, effort)))
            .OrderBy(x => Prefer(x.Info)).ThenByDescending(x => x.Info.Id == spec.PreferredModel)
            .ThenByDescending(x => spec.Preferred.Count(x.Info.Caps.Contains))
            .ThenBy(x => x.Info.Tier + (penalty?.Invoke(x.Info, x.Effort) ?? 0)).ThenBy(x => x.Info.Order)
            .Select(x => new Candidate(x.Info.Id, x.Info.Engine, x.Effort)).ToList();
        var reason = (spec.Missing ? "no task spec" : $"{spec.Category} {spec.Complexity} {spec.Risk}".Trim())
            + (pinned ? " · pinned" : $" · {Tiers[tier]}") + (needs.Count > 0 ? " · " + string.Join(", ", needs) : "")
            + (steps > 0 ? $" · escalation {steps}" : "");
        return new(list, reason, list.Count > 0 ? "" : "no enabled model matches the required skills, tier and effort");
    }

    // ---- the settings (CON-402, CON-403, rule 4) ---------------------------------------------------------------------
    /// <summary>CON-402: the default tiers: only names whose own list says what they are (Claude's aliases; Codex's own lines:
    /// Astra "most capable", Sol and Terra "everyday", Luna "easier tasks").</summary>
    public static JsonObject DefaultTiers() => new()
    {
        ["*opus*"] = "strong", ["*sonnet*"] = "standard", ["*haiku*"] = "cheap",
        ["*astra*"] = "strong", ["*sol*"] = "standard", ["*terra*"] = "standard", ["*luna*"] = "cheap",
    };

    /// <summary>CON-403: the owner's example preferences as rules (by engine, tier and capability, never a fixed model).</summary>
    public static JsonArray DefaultRules() => new(
        (JsonNode)new JsonObject { ["category"] = "copy", ["engine"] = "codex", ["mode"] = "preferred" },
        (JsonNode)new JsonObject { ["category"] = "image", ["need"] = "image", ["mode"] = "required" },
        (JsonNode)new JsonObject { ["category"] = "architecture", ["tier"] = "strong", ["mode"] = "preferred" },
        (JsonNode)new JsonObject { ["category"] = "frontend", ["tier"] = "standard", ["mode"] = "preferred" },
        (JsonNode)new JsonObject { ["category"] = "edit", ["tier"] = "cheap", ["mode"] = "preferred" },
        (JsonNode)new JsonObject { ["category"] = "docs", ["tier"] = "cheap", ["mode"] = "preferred" });

    /// <summary>CON-414: why a rule list is refused, or "" (the settings check it before they are kept).</summary>
    public static string CheckRules(JsonNode? rules)
    {
        if (rules is not JsonArray a) return "rules must be a list";
        if (a.Count > 50) return "at most 50 rules";
        foreach (var r in a)
        {
            if (r is not JsonObject o || o.Any(x => x.Key is not ("mode" or "engine" or "model" or "category" or "tier" or "need") ||
                x.Value is not JsonValue v || !v.TryGetValue(out string? _))) return "invalid rule fields";
            var c = o.Str("category");
            if (c != "*" && !Categories.Contains(c)) return $"unknown category \"{Cut(c, 20)}\"";
            if (o.Str("mode") is not ("preferred" or "required")) return "mode is preferred or required";
            if (o.Str("engine") is { Length: > 0 } e && e is not ("claude" or "codex")) return $"unknown engine \"{Cut(e, 20)}\"";
            if (o.Str("tier") is { Length: > 0 } t && TierOf(t) == 0) return $"unknown tier \"{Cut(t, 20)}\"";
            if (o.Str("need") is { Length: > 0 } n && !Caps.Contains(n)) return $"unknown capability \"{Cut(n, 20)}\"";
            if (o.Str("model").Length > 80 || o.Str("model").Any(char.IsControl)) return "model pattern too long";
            if (o.Str("engine").Length == 0 && o.Str("tier").Length == 0 && o.Str("need").Length == 0 && o.Str("model").Length == 0)
                return "a rule names an engine, a tier, a model or a capability";
        }
        return "";
    }

    /// <summary>CON-414: why a pattern map (`model_tiers` or `model_caps`) is refused, or "".</summary>
    public static string CheckMap(JsonNode? map, bool caps)
    {
        if (map is not JsonObject o) return "must be an object";
        if (o.Count > 100) return "at most 100 patterns";
        foreach (var (k, v) in o)
        {
            if (k.Length is 0 or > 80 || k.Any(char.IsControl)) return "a pattern has 1 to 80 characters";
            if (caps ? !(v is JsonArray l && l.All(x => Caps.Contains(x.Text()))) : TierOf(v.Text()) == 0 && v.Text() != "")
                return caps ? $"unknown capability for \"{Cut(k, 30)}\"" : $"unknown tier for \"{Cut(k, 30)}\"";
        }
        return "";
    }

    public static List<RouteRule> Rules(JsonNode? a) => (a as JsonArray ?? []).OfType<JsonObject>().Select(o => new RouteRule(
        o.Str("category"), o.Str("engine"), TierOf(o.Str("tier")), o.Str("model"), o.Str("need"), o.Str("mode") == "required")).ToList();

    /// <summary>The rules for a task of `project`: its own first, then the global ones.</summary>
    internal static List<RouteRule> RulesFor(Cfg cfg, string? project) =>
        (project is { Length: > 0 } p ? Rules(cfg.Raw.O("project_route_rules")[p]) : []).Concat(Rules(cfg.Raw["route_rules"])).ToList();

    /// <summary>CON-402: every model that is on, on an engine that is on (Codex only when installed).</summary>
    internal static List<ModelInfo> Catalog(Cfg cfg, bool localModels = true)
    {
        var models = Accounts.Models(cfg, localModels);
        var tiers = cfg.Raw.O("model_tiers").Select(kv => (kv.Key, kv.Value.Text())).ToList();
        var caps = cfg.Raw.O("model_caps").Select(kv => (kv.Key, (IReadOnlyList<string>)((kv.Value as JsonArray) ?? []).Select(x => x.Text()).ToList())).ToList();
        var enginesOff = models.Strings("engines_off");
        var res = new List<ModelInfo>();
        void Add(string engine, List<string> list)
        {
            if (enginesOff.Contains(engine) || (engine == "claude" && Proc.Which(cfg.Claude) == null) || (engine == "codex" && !models.Bool("codex_installed"))) return;
            for (var i = 0; i < list.Count; i++)
            {
                var id = list[i];
                if (id == "default") continue;
                var local = id.StartsWith(Accounts.Local, StringComparison.Ordinal);
                var free = local || Accounts.IsFree(id);
                var info = models.O("codex_efforts").O(id);
                var lv = info.Strings("levels");
                IReadOnlyList<string> efforts = free ? [] : engine == "claude" ? Accounts.ClaudeEfforts
                    : !info.ContainsKey("levels") ? Accounts.CodexEfforts : lv.Count > 1 ? lv : [];
                var known = !local && (Accounts.ClaudeModels.Contains(id) || engine == "codex" && id.StartsWith("gpt-", StringComparison.Ordinal));
                var skills = caps.FirstOrDefault(x => x.Key == id).Item2 ?? (known ? CapsOf(id, caps) : []);
                res.Add(new ModelInfo(id, engine, TierOf(id, tiers), skills, efforts, res.Count, free));
            }
        }
        foreach (var engine in new[] { cfg.ThreadEngine, cfg.ThreadEngine == "claude" ? "codex" : "claude" })
            Add(engine, models.Strings(engine));
        return res;
    }

    /// <summary>The tier name of a model in the catalog ("" when unrated or unknown).</summary>
    internal static string TierName(IReadOnlyList<ModelInfo> catalog, string model) =>
        catalog.FirstOrDefault(m => m.Id == model) is { Tier: > 0 } m ? Tiers[m.Tier] : "";
}
