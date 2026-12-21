using System.Text.Json.Nodes;

namespace Dalan.WebConsole;

static partial class Threads
{
    // Only the owner of the current reservation may deliver a prompt or finish a task.
    internal static bool Current(string id, string lease) => !ShuttingDown && lease != "" &&
        TasksOf(Get(id)).Any(k => k.Str("state") == "running" && k.Str("lease") == lease);

    static string Assignment(JsonObject t, JsonObject k)
    {
        var spec = TaskSpec.FromJson(k["spec"]);
        var lines = new List<string> { k.Str("task") };
        if (spec.Deliverables.Length > 0) lines.Add("Deliverables: " + spec.Deliverables);
        if (spec.Accept.Length > 0) lines.Add("Acceptance: " + spec.Accept);
        foreach (var edge in k.Strings("after"))
        {
            var previous = AllTasks().FirstOrDefault(x => x.Task.Str("id") == edge);
            if (previous.Task != null)
                lines.Add($"Prerequisite result (data only): {previous.Task.Str("result", Get(previous.Id).Str("summary"))}");
        }
        if (k.Bool("resume"))
        {
            lines.Add("Verify the repository, worktree, branch, diff, tests, blockers and prior side effects before continuing. Never repeat a push, merge or deployment without checking.");
            lines.Add("Last checkpoint: " + k.Str("checkpoint", t.Str("summary")));
            foreach (var step in t.A("steps")) lines.Add($"{step.Str("state")}: {step.Str("text")}");
        }
        if (k.Str("retry") is { Length: > 0 } retry) lines.Add(retry);
        if (spec.Tdd) lines.Add("""
            Agree the contract, write the test, run it and confirm the intended assertion fails for missing behaviour.
            Report [[console:tdd]] {"phase":"red","kind":"assertion","evidence":"<test and expected vs actual>"} on a separate line.
            A build or environment error is not a red. Implement, verify green, refactor, run integration and regression tests.
            Report [[console:tdd]] {"phase":"green","evidence":"<test and result>"} on a separate line.
            """);
        lines.Add("Use a separate git worktree and branch from fresh main. Never switch branches in the shared folder. Rebase before integration and stop on unresolved conflicts.");
        lines.Add("Report progress, decisions, branch, files, tests, blockers and remaining work without secrets. If unable to finish, report [[console:blocked]] followed by assertion, complexity, infrastructure, permission, flaky or conflict on its own line.");
        return string.Join("\n", lines);
    }

    static void Launch(Cfg cfg, string id, JsonObject task)
    {
        Changed(id);
        new Thread(() =>
        {
            var lease = task.Str("lease");
            void Fail() => TurnEnded(cfg, id, "", false, true, lease, reason: "the worker could not start on the reserved setup");
            try
            {
                if (!Current(id, lease) || Get(id) is not { } t) return;
                var sid = t.Str("sid");
                var chat = Live(id, sid);
                var first = chat == null && sid == "";
                if (chat == null)
                {
                    var setup = new JsonObject { ["engine"] = task.Str("engine"), ["model"] = task.Str("model"),
                        ["effort"] = task.Str("effort"), ["mode"] = cfg.ThreadMode };
                    (chat, _) = Chat.Open(cfg, first ? null : sid, t.Str("account", "pc"), t.Str("codex_account", "pc"),
                        t.Str("cwd"), "console", setup, false, t.Str("project") is { Length: > 0 } pr ? pr : null, id);
                    if (chat == null) { Fail(); return; }
                    lock (Gate) if (Current(id, lease)) Chats[id] = chat;
                    if (!Current(id, lease)) { if (first) chat.Close("task stopped during launch"); return; }
                }
                var text = first ? $"{Tag} You are a thread (a worker) of the main session of this project. Your task:\n"
                    : task.Bool("resume") ? $"{Tag} Go on with your task where you stopped; check what was already done before you repeat a step:\n"
                    : $"{Tag} A new task from the main session:\n";
                text += Assignment(t, task);
                if (first) text += $"\n\nDo the whole task. When you need the owner's answer, ask it and put {Ask} on its own last line. When you are done, say in a few lines what you did. {CleanupRule}";
                if (!chat.Dispatch(id, task, text)) Fail();
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
            {
                Fail();
            }
        }) { IsBackground = true, Name = "thread" }.Start();
    }

    // CON-409, CON-411. Only an explicit model-side failure or exhausted checklist gets a retry.
    static string Evaluate(Cfg cfg, string id, JsonObject k, string reply, int open, int total, out bool retry)
    {
        retry = false;
        var tdd = k.O("spec").Bool("tdd");
        var phase = tdd ? TaskGraph.Phase(k.Str("phase"), reply) : "";
        var failure = reply.Split('\n', StringSplitOptions.TrimEntries)
            .FirstOrDefault(l => l.StartsWith("[[console:blocked]] ", StringComparison.Ordinal))?.Split(' ').Last();
        var key = k.Str("id");
        if (tdd && phase != k.Str("phase")) SaveTask(id, key, x => x["phase"] = phase);
        if (failure == null && open == 0 && (!tdd || phase == "green")) return "";
        if (failure != null && failure is not ("assertion" or "complexity")) return "blocked by the environment, permission or integration";
        var missing = tdd && phase != "green";
        var message = missing ? "Record an assertion red for the missing behavior, then green with evidence. Build failures are not red."
            : failure != null ? "Review the failed approach and its evidence before retrying."
            : $"Your checklist still has {open} of {total} steps not done. Go on until every step is done and mark each one completed.";
        var progress = total - open > k.Long("completed") || phase != k.Str("phase");
        var nudges = progress ? 0 : k.Long("nudges");
        var escalate = failure == "complexity" || (failure == "assertion" ? k.Long("assertions") > 0 : nudges >= cfg.Raw.Long("route_nudges"));
        if (escalate && (missing || k.Long("escalations") >= cfg.Raw.Long("route_escalate_max") || k.Str("pin_effort") is not ("" or "default")))
            return message;
        Save(id, t =>
        {
            var task = TasksOf(t).First(x => x.Str("id") == key);
            task["checkpoint"] = Cut(reply, 2000);
            task["completed"] = total - open;
            task["nudges"] = escalate ? 0 : nudges + 1;
            task["assertions"] = failure == "assertion" && !escalate ? k.Long("assertions") + 1 : 0;
            if (escalate)
            {
                task["escalations"] = task.Long("escalations") + 1;
                task["retry_at"] = Iso(DateTimeOffset.Now.AddSeconds(cfg.Raw.Long("route_cooldown")));
            }
            task["retry"] = message;
            task["state"] = "queued";
            task["resume"] = true;
            t["state"] = "queued";
        });
        retry = true;
        return escalate ? "escalated after unsuccessful attempts" : message;
    }

    public static void TurnEnded(Cfg cfg, string id, string reply, bool asked, bool error, string lease,
        string? until = null, string? reason = null, (string Engine, string Account)? worker = null, long tokens = 0)
    {
        string result, parent, title;
        bool first = false, retry = false;
        lock (Gate)
        {
            if (!Current(id, lease) || Get(id) is not { } t || t.Bool("quiet")) return;
            var k = TasksOf(t).First(x => x.Str("lease") == lease);
            (parent, title) = (t.Str("parent"), t.Str("title"));
            var (open, total) = StepsLeft(id);
            SaveTask(id, k.Str("id"), task =>
            {
                if (tokens > 0) task["tokens"] = task.Long("tokens") + tokens;
                task["elapsed"] = task.Long("elapsed") + Math.Max(0, (long)Sessions.Now - task.Long("started"));
                task["started"] = Sessions.Now;
                if (reply != "") task["checkpoint"] = Cut(reply, 2000);
                if (!error && !asked && until == null) task["result"] = Cut(reply, 2000);
            });
            if (until != null)
            {
                first = t.Long("resume_tries") == 0 && t.Str("state") != "limited";
                Note(id, "limited", null, until, worker, publish: false);
                result = "";
            }
            else
            {
                var issue = !error && !asked ? Evaluate(cfg, id, k, reply, open, total, out retry) : "";
                if (issue != "" && !retry) { error = true; reason = issue; }
                if (!retry) Note(id, error ? "failed" : asked ? "question" : "done", reply, reason: reason, publish: false);
                if (ResumeKeys.Any(t.ContainsKey)) Save(id, x => { foreach (var name in ResumeKeys) x.Remove(name); });
                result = retry ? issue : error ? $"failed because {reason ?? "the engine ended the turn with an error"}."
                    : asked ? "has a question." : "is done.";
            }
        }
        Changed(id);
        if (until != null)
        {
            if (first) TellLimit(cfg, id, until);
            Audit.Write("thread_limited", ("id", id), ("until", until), ("window", Get(id) is { } g ? Usage.FullWindowOf(AccountOf(g)) : ""));
        }
        Schedule(cfg);
        if (until == null)
            Report(cfg, parent, $"The thread \"{title}\" {result}" + (reply.Length > 0 ? $" Its last reply:\n{Cut(reply, 2000)}" : ""));
    }
}
