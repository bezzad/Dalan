using System.Text.Json.Nodes;

namespace Dalan.WebConsole;

static partial class Threads
{
    static readonly string[] DispatchClears = ["reason", "wait", "reset", "retry_at", "confirm_room"];

    static RoutePlan Plan(Cfg cfg, string? project, TaskSpec spec, List<ModelInfo> models, Pick pin, int steps)
    {
        var history = RouteStats.Estimates(cfg).Where(h => h.Category == (spec.Category == "" ? "legacy" : spec.Category)
            && h.Size == (spec.Complexity == "" ? "medium" : spec.Complexity)).ToList();
        double Cost(ModelInfo m, string effort)
        {
            var h = history.FirstOrDefault(x => x.Model == m.Id && x.Effort == effort);
            return RouteStats.Penalty(h.Runs, h.Failures, (int)cfg.Raw.Long("route_min_samples"))
                + (h.Runs > 0 ? (double)h.Seconds / Math.Max(1, h.Seconds + cfg.Raw.Long("queue_aging")) : 0);
        }
        return Routing.Decide(spec, models, Routing.RulesFor(cfg, project), pin.Model ?? "", pin.Effort ?? "", steps,
            cfg.Raw.Bool("route_auto"), cfg.Raw.Str("route_missing"), Cost);
    }

    static bool Occupied(JsonObject t) => t.Str("state") is not ("limited" or "question");

    static IEnumerable<string> AccountsInUse(IEnumerable<(string Id, JsonObject Task)> active)
    {
        foreach (var (id, k) in active)
            if (Get(id) is { } t && Occupied(t) && !k.Bool("free"))
                yield return k.Str("engine", t.Str("engine")) + "/" + k.Str("account", OwnAccount(t));
        foreach (var c in Chat.Open().Where(c => c.ThreadId == null && c.Busy && !Accounts.IsFree(c.Model)))
            yield return c.Engine + "/" + (c.Engine == "codex" ? c.CodexAccount : c.Account);
    }

    static string[] PathsOf(JsonObject task)
    {
        var spec = TaskSpec.FromJson(task["spec"]);
        return spec.Touches.Count != 0 ? [.. spec.Touches] : spec.Category is "backend" or "frontend" or "edit" or "bug"
            or "feature" or "tests" or "docs" || spec.Tdd ? ["*"] : [];
    }

    static bool Conflict(JsonObject t, JsonObject k, List<(string Id, JsonObject Task)> active)
    {
        var paths = PathsOf(k);
        return paths.Length > 0 && active.Any(x => Get(x.Id) is { } other &&
            (other.Str("cwd") == t.Str("cwd") || (t.Str("project") != "" && other.Str("project") == t.Str("project")))
            && Routing.Overlap(paths, PathsOf(x.Task)));
    }

    static void Wait(string id, JsonObject k, string why, DateTimeOffset? reset = null)
    {
        if (k.Str("wait") == why && k.Str("reset") == (Iso(reset) ?? "")) return;
        SaveTask(id, k.Str("id"), task => { task["wait"] = why; task["reset"] = Iso(reset); });
    }

    static bool CandidateFor(Cfg cfg, JsonObject t, JsonObject k, Capacity pool, List<ModelInfo> models, bool paused,
        out (Candidate Choice, Resource Account, ModelInfo Model, string Reason) result)
    {
        result = default;
        var spec = TaskSpec.FromJson(k["spec"]);
        var existing = !k.ContainsKey("spec");
        var pin = new Pick(k.Str("pin_account"), k.Str("pin_model", existing ? t.Str("model") : ""),
            k.Str("pin_effort", existing ? t.Str("effort") : ""));
        var engine = k.Str("pin_engine");
        if (pin.Account == "" && t.Bool("account_hand"))
        {
            pin = pin with { Account = OwnAccount(t) };
            engine = EngineOf(t);
        }
        var plan = Plan(cfg, t.Str("project"), spec, models, pin, (int)k.Long("escalations"));
        IEnumerable<Candidate> candidates = plan.Candidates;
        if (k.Bool("resume") || paused)
            candidates = candidates.OrderByDescending(c => c.Model == k.Str("model")).ThenByDescending(c => c.Engine == k.Str("engine"));
        foreach (var c in candidates)
        {
            if (engine.Length > 0 && engine != c.Engine) continue;
            var model = models.First(m => m.Id == c.Model && m.Engine == c.Engine);
            var preferred = Target(t) is { } target && target.Engine == c.Engine ? target.Account :
                c.Engine == "codex" ? t.Str("codex_account", CodexAccounts.Default(cfg)) : t.Str("account", Accounts.Default(cfg));
            bool heavy = spec.Workload == "large" || model.Tier == 3 && spec.Scope == "large";
            var a = pool.Eligible(c, pin.Account, preferred, paused || k.Bool("confirm_room"), heavy, model.Free)
                .FirstOrDefault(a => !paused || Usable(a.Engine, a.Name) != Usable(t.Str("limit_engine"), t.Str("limit_account")));
            if (a == null) continue;
            result = (c, a, model, plan.Reason);
            return true;
        }
        return false;
    }

    /// <summary>CON-143, CON-404. Select and reserve across every project, start and notify outside the lock.</summary>
    public static void Schedule(Cfg cfg)
    {
        if (ShuttingDown || !AllTasks().Any(x => x.Task.Str("state") == "queued" ||
            x.Task.Str("state") == "running" && Get(x.Id).Str("state") == "limited")) return;
        cfg = Cfg.Load();
        var models = Routing.Catalog(cfg);
        var pool = Capacity.Snapshot(cfg, models);
        var launch = new List<(string Id, JsonObject Task)>();
        var reports = new List<(string Parent, string Message)>();
        var changes = new HashSet<string>();
        lock (Gate)
        {
            if (ShuttingDown) return;
            var now = DateTimeOffset.Now;
            var all = AllTasks().ToList();
            var states = all.GroupBy(x => x.Task.Str("id")).ToDictionary(g => g.Key, g => g.Count() == 1 ? g.First().Task.Str("state") : "invalid");
            var active = all.Where(x => x.Task.Str("state") == "running").ToList();
            var busy = active.Select(x => x.Id).ToHashSet();
            var count = active.Count(x => Occupied(Get(x.Id)!));
            pool.Begin(now, cfg.ThreadSlots, AccountsInUse(active));
            var blockers = all.Where(x => x.Task.Str("state") == "queued").SelectMany(x => x.Task.Strings("after")).CountBy(x => x).ToDictionary();
            var next = all.Where(x => x.Task.Str("state") == "queued" && !busy.Contains(x.Id))
                .GroupBy(x => x.Id).Select(g => g.MinBy(x => x.Task.Long("seq")))
                .Concat(active.Where(x => Get(x.Id).Str("state") == "limited"))
                .OrderBy(x => TaskGraph.Rank(x.Task.Str("priority"), now.ToUnixTimeSeconds() - x.Task.Long("created"), cfg.Raw.Long("queue_aging")))
                .ThenByDescending(x => x.Task.Bool("resume") || busy.Contains(x.Id))
                .ThenByDescending(x => blockers.GetValueOrDefault(x.Task.Str("id")))
                .ThenByDescending(x => Get(x.Id).A("steps").Count(s => s.Str("state") == "done"))
                .ThenBy(x => TaskSpec.FromJson(x.Task["spec"]).Workload == "large")
                .ThenBy(x => x.Task.Long("seq")).ToArray();
            foreach (var (id, k) in next)
            {
                if (Get(id) is not { } t) continue;
                var paused = busy.Contains(id);
                var key = k.Str("id");
                var title = t.Str("title");
                if (paused && (t.Bool("account_hand") || t.Bool("resume_held") || t.Long("resume_tries") >= cfg.ResumeTries ||
                    Time(t.Str("resume_next")) > now || cfg.Projects().Any(p => p.Name == t.Str("project") && !p.AutoResume))) continue;
                if (!TaskGraph.Ready(k, states))
                {
                    if (k.Str("wait") != "dependency" && (k.A("after").Any(a => states.GetValueOrDefault(a.Text()) is not ("done" or "queued" or "running"))
                        || k["after"] is not JsonArray))
                    {
                        Wait(id, k, "dependency");
                        reports.Add((t.Str("parent"), $"\"{title}\" is blocked by a failed, stopped, cancelled or missing task. Replan before using " +
                            ControlMarker + " " + J.Dump(new JsonObject { ["title"] = title, ["action"] = "unblock" })));
                        changes.Add(id);
                    }
                    continue;
                }
                if (Time(k.Str("retry_at")) > now) continue;
                if (count >= cfg.ThreadSlots) { if (!paused) Wait(id, k, "slots"); continue; }
                if (Conflict(t, k, active.Where(x => x.Id != id).ToList())) { if (!paused) Wait(id, k, "conflict"); continue; }
                if (Live(id, t.Str("sid")) is { Busy: true }) continue;
                if (!CandidateFor(cfg, t, k, pool, models, paused, out var match) || (!match.Model.Free && count >= pool.Limit))
                {
                    if (!paused)
                    {
                        var reset = pool.AccountsNow.Where(a => a.Quota.Band == "full").Min(a => a.Quota.Reset);
                        Wait(id, k, "capacity", reset);
                        if (k.Str("wait") != "capacity") changes.Add(id);
                    }
                    continue;
                }
                var (c, a, model, reason) = match;
                var moved = paused || k.Bool("resume") && k.Str("engine") != "" && k.Str("engine") != c.Engine;
                Save(id, x =>
                {
                    var task = TasksOf(x).First(task => task.Str("id") == key);
                    if (paused)
                    {
                        task["resume"] = true;
                        x["resume_tries"] = x.Long("resume_tries") + 1;
                        x["resume_next"] = Iso(now.AddSeconds(cfg.ResumeBackoff));
                        x.Remove("until");
                    }
                    if (moved) task["transfer"] = k.Str("engine") + " → " + c.Engine;
                    task["account"] = a.Name;
                    task["engine"] = c.Engine; x["engine"] = c.Engine;
                    task["model"] = c.Model; x["model"] = c.Model;
                    task["effort"] = c.Effort; x["effort"] = c.Effort;
                    x[c.Engine == "codex" ? "codex_account" : "account"] = a.Name;
                    if (task.Str("pin_account") != "") x["account_hand"] = true;
                    task["tier"] = model.Tier;
                    task["free"] = model.Free;
                    task["route"] = reason;
                    task["state"] = "running";
                    task["dispatch"] = task.Long("dispatch") + 1;
                    task["lease"] = Guid.NewGuid().ToString("N");
                    task["started"] = Sessions.Now;
                    foreach (var field in DispatchClears) task.Remove(field);
                    x["state"] = "starting";
                    x.Remove("quiet");
                    if (!task.Bool("resume")) x.Remove("steps");
                });
                var reserved = TasksOf(Get(id)).First(task => task.Str("id") == key);
                launch.Add((id, reserved));
                active.Add((id, reserved));
                count++;
                if (!model.Free) a.Active++;
                if (moved) reports.Add((t.Str("parent"), $"\"{title}\" continues on {c.Engine} {c.Model} after a handoff."));
            }
        }
        foreach (var (id, task) in launch)
        {
            Audit.Write("thread_task_started", ("id", id), ("task_id", task.Str("id")), ("priority", task.Str("priority")),
                ("engine", task.Str("engine")), ("model", task.Str("model")), ("effort", task.Str("effort")), ("attempt", task.Long("dispatch")));
            Launch(cfg, id, task);
        }
        foreach (var id in changes) Changed(id);
        foreach (var (parent, message) in reports) Report(cfg, parent, message);
    }
}
