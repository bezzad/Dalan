using System.Text.Json.Nodes;

namespace Dalan.WebConsole;

sealed partial class Chat
{
    string lease = "";
    Candidate? planning;

    internal bool Dispatch(string id, JsonObject task, string text)
    {
        var token = task.Str("lease");
        lock (Gate)
        {
            if (ThreadId != id || Closed || Busy || !Threads.Current(id, token)) return false;
            var engine = task.Str("engine");
            var model = task.Str("model");
            var effort = task.Str("effort");
            var account = task.Str("account");
            var latest = Cfg.Load();
            if (Accounts.IsOff(latest, model) || !(engine == "codex" ? CodexAccounts.Exists(account) : Accounts.Exists(account))) return false;
            SetSetup(model, effort);
            if (engine == "codex" && CodexAccount != account) SwitchCodexAccount(account, "thread_start");
            if (engine == "claude" && Account != account) SwitchAccount(account, "thread_start");
            if (Engine != engine || Model != model || Effort != effort || !Threads.Current(id, token)) return false;
            lease = token;
            return Send(text, [], "console");
        }
    }

    // CON-416. Keep CLI arguments separate from the setup persisted by Adopt, Configure and the session picker.
    void PlanTurn(string text, string? from)
    {
        if (ThreadId != null || Project == null) return;
        Candidate? next = null;
        if (Model == "default" && Effort == "default" && from == null && Threads.MayLead(cfg, Project, Sid ?? parent))
        {
            var latest = Cfg.Load();
            if (latest.Raw.Bool("route_auto") && !text.StartsWith('/'))
            {
                var spec = Routing.Planning(text) with { Engine = Engine };
                var catalog = Routing.Catalog(latest, localModels: false);
                var offered = Engine == "codex" ? CodexAccounts.Offered(account: CodexAccount) : [];
                next = Routing.Decide(spec, catalog, Routing.RulesFor(latest, Project)).Candidates
                    .FirstOrDefault(c => offered.Count == 0 || offered.Contains(c.Model));
            }
        }
        if (planning == next) return;
        if (Running) Stop();
        planning = next;
    }
}
