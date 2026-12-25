using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Dalan.WebConsole;

/// <summary>CON-478..CON-482: a task is done only on its real end. A turn that ends while something outside is open (CI, a
/// merge, a release, a background task) leaves the thread `outside` ("Waiting"); one that says nothing clear is asked once and
/// is then `look` ("Needs a look"). In both the task stays `running` in the store, as with a limit, so no `after` is freed.</summary>
static partial class Threads
{
    public const string DoneMarker = "[[console:done]]";
    public const string WaitingMarker = "[[console:waiting]]";

    /// <summary>CON-478, CON-479: how a thread ends a turn (in every dispatch).</summary>
    public const string EndRule = "Your task is done only when you say so: end your last reply with " + DoneMarker + " on its own line when nothing of it " +
        "is left, also no open pull request, check, merge or release of it. While something outside is still open, end your turn with one line " +
        WaitingMarker + " and a few words for what you wait for, and set no timer: the console watches the pull requests you open and the runs after their " +
        "merge, and wakes you when they change. Close a pull request you no longer need. With neither line your task is not done.";

    /// <summary>What a thread's last reply said about its end: done, or what it waits for ("" when it said neither).</summary>
    public readonly record struct End(bool Done, string? For)
    {
        public string Waits => For ?? "";
        public bool Said => Done || Waits.Length > 0;
    }

    [GeneratedRegex(@"^[ \t]*\[\[console:done\]\][ \t]*", RegexOptions.Multiline)]
    private static partial Regex DoneRe();

    [GeneratedRegex(@"^[ \t]*\[\[console:waiting\]\][ \t]*(?:for[ \t]+)?(.*?)[ \t.]*\r?$\n?", RegexOptions.Multiline)]
    private static partial Regex WaitingRe();

    /// <summary>The reply without its end line, and what it said (waiting wins: one of the two is not over).</summary>
    public static (string Text, End End) TakeEnd(string text)
    {
        var waits = WaitingRe().Matches(text).LastOrDefault() is { } m ? m.Groups[1].Value is { Length: > 0 } what ? Cut(what, 200) : "work outside" : null;
        var done = DoneRe().IsMatch(text);
        if (waits == null && !done) return (text, default);
        return (DoneRe().Replace(WaitingRe().Replace(text, ""), "").Trim(), new End(done && waits == null, waits));
    }

    static readonly string[] WaitFields = ["waits", "wait_told", "background"], DoubtFields = ["wait_told", "unclear", "look"];
    static readonly HashSet<string> Judging = [];  // threads whose ended turn is being judged: still at work for the page

    /// <summary>The thread waits for work outside or needs a look: it holds its task, not a place.</summary>
    static bool Resting(JsonObject? t) => t?.Str("state") is "outside" or "look";

    /// <summary>CON-479, CON-408: a waiting thread keeps its paths until `thread_wait_max` passed.</summary>
    static bool KeepsPaths(JsonObject? t, JsonObject task) => Occupied(t) || (t?.Str("state") == "outside" && !task.Bool("wait_told"));

    /// <summary>CON-481: the tasks that are not over: their own pull requests are followed to the end.</summary>
    internal static HashSet<string> OpenTasks()
    {
        lock (Gate) return AllTasks().Where(x => x.Task.Str("state") is "running" or "queued").Select(x => x.Task.Str("id")).ToHashSet();
    }

    /// <summary>The id of the task a thread runs now, or null.</summary>
    internal static string? RunningTask(string? id)
    {
        if (id == null) return null;
        lock (Gate) return TasksOf(Get(id)).FirstOrDefault(k => k.Str("state") == "running")?.Str("id");
    }

    /// <summary>CON-482: may the PR watch tell this session of a link it has since `added`? True: now. False: later (its turn
    /// runs, it waits for an answer or for its place). Null: never, its task was over when the link was already known.</summary>
    internal static bool? MayTell(string sid, double added)
    {
        if (OfSid(Sessions.Latest(sid)) is not { } id) return true;
        lock (Gate)
        {
            if (Get(id) is not { } t) return true;
            var tasks = TasksOf(t).ToList();
            if (tasks.Any(k => k.Str("state") == "running")) return !Judging.Contains(id) && (Resting(t) || t.Str("state") == "limited");
            if (tasks.Any(k => k.Str("state") == "queued")) return false;
            return EndedAt(t) is { } ended && added <= ended ? null : true;
        }
    }

    /// <summary>When a thread's last task was over by a done, a cancel or a stop by hand; null when it was not.</summary>
    static double? EndedAt(JsonObject t) => TasksOf(t).LastOrDefault() is { } k
        && (k.Str("state") is "done" or "cancelled" || t.Bool("closed") || (k.Str("state") == "stopped" && k.Str("by").Length > 0)) ? k.Num("ended") : null;

    /// <summary>CON-482: a link known before the task was over that a later turn shows again counts as new.</summary>
    internal static bool Over(string sid, double added)
    {
        if (OfSid(Sessions.Latest(sid)) is not { } id) return false;
        lock (Gate) return Get(id) is { } t && EndedAt(t) is { } ended && added <= ended;
    }

    /// <summary>CON-479: a background task ended and Claude goes on by itself: a waiting thread works again. The lease of its
    /// task ("" when it runs none).</summary>
    public static string WokeUp(string id)
    {
        string lease;
        lock (Gate)
        {
            lease = LeaseOf(id);
            if (lease.Length == 0 || !Resting(Get(id))) return lease;
            Note(id, "working", publish: false);
        }
        Changed(id);
        return lease;
    }

    /// <summary>Is the end of a turn Claude started by itself the end of the task's turn too? Not while the owner is asked.</summary>
    public static bool Judged(string id, string lease)
    {
        lock (Gate) return Current(id, lease) && (Resting(Get(id)) || Get(id)?.Str("state") == "working");
    }

    /// <summary>CON-478, CON-479: what is known to be open of a task: what will end by itself (Waits), and what will not
    /// (Trouble). `background` are the live background tasks of its session.</summary>
    static (string Waits, string Trouble, bool OnlyBackground) StillOpen(string task, bool saidDone, IReadOnlyList<string> background)
    {
        var (waits, trouble) = PrWatch.OpenOf(task);
        var live = background.Count == 0 ? "" : "a background task of its session" + (background[0].Length > 0 ? $" ({Cut(background[0], 80)})" : "");
        if (live.Length > 0 && saidDone && waits.Count == 0) trouble.Add(live + " still runs: stop it, or wait for its end");
        else if (live.Length > 0) waits.Add(live);
        return (string.Join(", ", waits), string.Join("; ", trouble), live.Length > 0 && waits.Count == 1 && waits[0] == live);
    }

    /// <summary>The words of the one question after an unclear end (CON-480).</summary>
    static string Question(string why) => $"{Tag} Your turn ended, but your task is not done: {why}. If work is left, go on with it now. Else answer with one of these " +
        $"lines at the end: {DoneMarker} when nothing of it is left, or {WaitingMarker} and what you wait for.";

    /// <summary>CON-479: once per wait, a thread that waits longer than `thread_wait_max` is told to its main session; its paths
    /// are free then.</summary>
    public static void WatchWaits(Cfg cfg)
    {
        if (ShuttingDown) return;
        var late = new List<(string Id, string Parent, string Text)>();
        lock (Gate)
            foreach (var (id, k) in AllTasks().Where(x => x.Task.Str("state") == "running" && Get(x.Id)?.Str("state") == "outside"
                && !x.Task.Bool("wait_told") && Sessions.Now - x.Task.Num("waiting_since") >= cfg.ThreadWaitMax).ToList())
            {
                SaveTask(id, k.Str("id"), x => x["wait_told"] = true);
                late.Add((id, Get(id).Str("parent"), $"The thread \"{Get(id).Str("title")}\" still waits for {k.Str("waits")}, for " +
                    $"{Math.Max(1, (long)(Sessions.Now - k.Num("waiting_since")) / 60)} minutes now. It is not done. Look at what it waits for; continue wakes it, cancel drops its task."));
            }
        foreach (var (id, parent, text) in late)
        {
            Audit.Write("thread_wait_long", ("id", id));
            Changed(id);
            Report(cfg, parent, text);
        }
    }

    /// <summary>CON-479: this thread's wait ends with its process: a background task it started runs in it.</summary>
    public static bool NeedsProcess(string? id)
    {
        if (id == null) return false;
        lock (Gate) return Get(id) is { } t && t.Str("state") == "outside" && TasksOf(t).Any(k => k.Str("state") == "running" && k.Bool("background") && !k.Bool("wait_told"));
    }

    /// <summary>CON-481: a run of the merge commit of a thread's pull request failed: its main session hears of the problem.</summary>
    internal static void RunFailed(Cfg cfg, string sid, string what)
    {
        if (OfSid(Sessions.Latest(sid)) is { } id && Get(id) is { } t)
            Report(cfg, t.Str("parent"), $"A problem in the thread \"{t.Str("title")}\": {what}. The thread was told and is not done.");
    }
}
