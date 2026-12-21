using System.Text.Json.Nodes;

namespace Dalan.WebConsole;

/// <summary>CON-380..CON-383: the files of a chat: the owner's (bound to the chat when sent) and the agent's (its attachment lines).</summary>
sealed partial class Chat
{
    readonly List<string> unbound = new();  // files sent before the chat had its session id

    /// <summary>The files of a message as the page shows them: photos as inline links of their store copy (they stay after the
    /// memory copy expires), any other file as a card.</summary>
    static (JsonArray Images, JsonArray Files) ShowLinks(List<string> links)
    {
        var images = new JsonArray();
        var files = new JsonArray();
        foreach (var l in links)
        {
            var fid = Files.IsLink(l) ? Files.IdOf(l) : Images.FileOf(l);
            if (Files.Get(fid) is not { } m) { if (!Files.IsLink(l)) images.Add((JsonNode)JsonValue.Create(l)!); continue; }
            if (m.Str("mime").StartsWith("image/")) images.Add((JsonNode)JsonValue.Create("api/file?id=" + m.Str("id") + "&inline=1")!);
            else files.Add((JsonNode)Files.View(m));
        }
        return (images, files);
    }

    /// <summary>The files of a sent message belong to this chat's list (at once, or when it gets its id).</summary>
    void BindFiles(IEnumerable<string> ids)
    {
        foreach (var id in ids)
        {
            if (Sid != null) Files.Bind(id, Sid);
            else unbound.Add(id);
        }
    }

    void BindPending()
    {
        if (Sid == null) return;
        foreach (var id in unbound) Files.Bind(id, Sid);
        unbound.Clear();
    }

    /// <summary>CON-381: the attachment lines of an answer are taken out; each file is checked and copied into the store, and the agent
    /// is told the result of each in its next message. The files (views) that were taken, or null.</summary>
    (string Text, JsonArray? Files, string Note) TakeAttachments(string text)
    {
        var (rest, asked) = Files.Take(text);
        if (asked.Count == 0 && !text.Contains(Files.Marker)) return (text, null, "");
        var sid = Sid;
        var made = new JsonArray();
        var report = new List<string>();
        var failed = false;
        if (sid == null)
        {
            report.Add("The console could not attach the files: the chat has no session yet. Try again in your next answer.");
            failed = true;
        }
        else
        {
            var title = ThreadId != null ? Threads.TitleOf(sid) : null;
            var main = ThreadId != null ? Threads.ParentOf(sid) : null;
            var n = 0;
            foreach (var (path, name) in asked)
            {
                var shown = Files.CleanName(name is { Length: > 0 } ? name : Path.GetFileName(path ?? ""));
                if (++n > cfg.AttachMax)
                {
                    report.Add($"NOT delivered: {shown}: at most {cfg.AttachMax} files in one answer (attach_max).");
                    failed = true;
                    continue;
                }
                var (entry, why) = Files.Attach(cfg, Cwd, Project, sid, path, name, title);
                if (entry == null)
                {
                    Audit.Write("attachment_refused", ("sid", sid), ("name", shown), ("why", why));
                    report.Add($"NOT delivered: {shown}: {why}. Do not tell the owner it was given.");
                    failed = true;
                    continue;
                }
                Audit.Write("attachment", ("sid", sid), ("name", shown), ("size", entry.Long("size")), ("id", entry.Str("id")));
                made.Add((JsonNode)Files.View(entry));
                report.Add($"Delivered: {entry.Str("name")} ({entry.Long("size")} bytes). The owner can open, download and share it in the chat.");
                if (main != null)  // CON-381: a thread's file shows in its main chat too
                {
                    Files.Bind(entry.Str("id"), main);
                    Notice(main, new JsonObject { ["t"] = "assistant", ["text"] = "", ["files"] = new JsonArray((JsonNode)Files.View(entry, title)) });
                }
            }
        }
        // a thread has ended its turn by now: a follow-up turn would report it done again, so only a failure goes back to it;
        // what was delivered is added to its summary for the main session (CON-381)
        var note = "";
        if (ThreadId != null && !failed && report.Count > 0) note = "\n(Console: " + string.Join(" ", report) + ")";
        else if (report.Count > 0)
        {
            var tell = "[Console] Attachments:\n" + string.Join("\n", report);
            var (c, s) = (cfg, sid);
            if (s != null) ThreadPool.QueueUserWorkItem(_ => Tell(c, s, tell));  // never under this chat's lock
        }
        return (rest, made.Count > 0 ? made : null, note);
    }
}
