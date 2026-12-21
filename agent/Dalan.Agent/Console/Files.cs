using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Dalan.WebConsole;

/// <summary>CON-380..CON-386: the console's own copy of every file of a chat (uploaded from the page, or attached by an agent
/// with <see cref="Marker"/>), kept under <see cref="Paths.Files"/>/&lt;id&gt;/, its index in the console folder. The page only ever sees an id and
/// a link (`api/file?id=…`), never the real path.</summary>
static partial class Files
{
    public const string Marker = "[[console:attachment]]";
    const string Link = "api/file?id=";

    [GeneratedRegex(@"^[ \t]*\[\[console:attachment\]\][ \t]*(.*)$", RegexOptions.Multiline)]
    private static partial Regex Line();

    [GeneratedRegex(@"[^\w.\-]+")]
    private static partial Regex Unsafe();

    [GeneratedRegex(@"^[a-f0-9]{16}$")]
    private static partial Regex Id();

    /// <summary>What every engine is told (CON-381): a file the owner asks for is given with the attachment line.</summary>
    public const string Rule = "The owner reads this chat on a phone, with no access to this computer. When the owner asks for a file, image, " +
        "report, document or archive, give the file itself: make it, then put a line " + Marker + " {\"path\": \"/absolute/path/report.pdf\", " +
        "\"name\": \"report.pdf\"} on its own line in your answer (one line per file). A local path alone is not enough. The console " +
        "checks the file and tells you in its next message if it was registered or refused and why; say a file was given only after " +
        "it confirms, and answer that message with one short line and no marker. Only files inside the project folders can be " +
        "attached, never keys, secrets or files of other programs. A file the owner sends comes as a line \"Attached file: <path>\": read it from that path.";

    static readonly object Gate = new();
    static Dictionary<string, JsonObject>? index;
    public static string Root => Policy.Real(Paths.Dir(Paths.Files));

    /// <summary>The index lives in the console's own folder, which no agent may read or write: an agent can reach the copies
    /// (they are its inputs) but never change what the page serves for them.</summary>
    static string MetaDir => Paths.Dir(Path.Combine(Paths.Home, "files"));
    static string MetaOf(string id) => Path.Combine(MetaDir, id + ".json");

    // ---- the index -------------------------------------------------------------------------------------------------
    static Dictionary<string, JsonObject> Index()
    {
        if (index != null) return index;
        index = new();
        foreach (var f in Directory.EnumerateFiles(MetaDir, "*.json"))
            if (Id().IsMatch(Path.GetFileNameWithoutExtension(f)) && J.Obj(SafeRead(f)) is { } m && m.Str("id") == Path.GetFileNameWithoutExtension(f)) index[m.Str("id")] = m;
        return index;
    }

    static string? SafeRead(string p) { try { return File.ReadAllText(p); } catch (IOException) { return null; } }

    public static void Forget() { lock (Gate) index = null; }  // a test or a restart reads the folder again

    static void Write(JsonObject m) => Paths.WriteAtomic(MetaOf(m.Str("id")), Encoding.UTF8.GetBytes(J.Dump(m)));

    public static JsonObject? Get(string? id)
    {
        if (id == null || !Id().IsMatch(id)) return null;
        lock (Gate) return Index().TryGetValue(id, out var m) ? m : null;
    }

    /// <summary>The copy's real path (only the console uses it).</summary>
    public static string PathOf(JsonObject m) => Path.Combine(Root, m.Str("id"), Path.GetFileName(m.Str("file")));

    public static bool IsLink(string? l) => l != null && l.StartsWith(Link, StringComparison.Ordinal);
    public static string IdOf(string l) => l[Link.Length..].Split('&')[0];

    // ---- type from the first bytes ----------------------------------------------------------------------------------
    /// <summary>The type the first bytes show (png, jpeg, gif, webp, pdf, zip), else null.</summary>
    public static string? Sniff(ReadOnlySpan<byte> b) =>
        Images.Sniff(b) ?? (b.StartsWith("%PDF-"u8) ? "application/pdf"
            : b.StartsWith((byte[])[0x50, 0x4B, 0x03, 0x04]) || b.StartsWith((byte[])[0x50, 0x4B, 0x05, 0x06]) ? "application/zip" : null);

    static readonly Dictionary<string, string> ClaimedType = new(StringComparer.OrdinalIgnoreCase)
    {
        ["png"] = "image/png", ["jpg"] = "image/jpeg", ["jpeg"] = "image/jpeg", ["gif"] = "image/gif", ["webp"] = "image/webp",
        ["pdf"] = "application/pdf", ["zip"] = "application/zip", ["docx"] = "application/zip", ["xlsx"] = "application/zip",
        ["pptx"] = "application/zip", ["odt"] = "application/zip", ["ods"] = "application/zip", ["odp"] = "application/zip", ["epub"] = "application/zip",
    };

    static readonly HashSet<string> TextExt = new(StringComparer.OrdinalIgnoreCase)
    {
        "txt", "md", "csv", "tsv", "json", "xml", "yaml", "yml", "log", "html", "htm", "css", "js", "mjs", "ts", "tsx", "jsx", "py", "cs",
        "java", "go", "rs", "c", "h", "cpp", "sh", "sql", "ini", "toml", "svg",
    };

    /// <summary>"" when the name's type matches the first bytes, else why not (CON-382, CON-383).</summary>
    public static string TypeProblem(string name, ReadOnlySpan<byte> head)
    {
        var ext = Path.GetExtension(name).TrimStart('.');
        if (ClaimedType.TryGetValue(ext, out var want))
            return Sniff(head) == want ? "" : $"the content does not match its type (.{ext.ToLowerInvariant()})";
        if (TextExt.Contains(ext) && head.Contains((byte)0)) return $"the content does not match its type (.{ext.ToLowerInvariant()})";
        return "";
    }

    public static bool InlineType(string? mime) => mime is "image/png" or "image/jpeg" or "image/gif" or "image/webp" or "application/pdf";

    // ---- saving -----------------------------------------------------------------------------------------------------
    /// <summary>A display name: no folder, no control characters, at most 120 characters.</summary>
    public static string CleanName(string? name)
    {
        var n = new string((name ?? "").Where(c => !char.IsControl(c)).ToArray()).Replace('\\', '/');
        n = n[(n.LastIndexOf('/') + 1)..].Trim().TrimStart('.');
        if (n.Length > 120) n = n[^120..];
        return n.Length == 0 ? "file" : n;
    }

    /// <summary>A new, empty copy to write into; then <see cref="Commit"/>.</summary>
    public static (string Id, string Path, FileStream File) Create(string name)
    {
        var id = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8));
        var stored = Unsafe().Replace(CleanName(name), "_").TrimStart('.');
        if (stored.Length == 0) stored = "file";
        var dir = Paths.Dir(Path.Combine(Root, id));
        var path = Path.Combine(dir, stored);
        var opts = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) opts.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        return (id, path, new FileStream(path, opts));
    }

    /// <summary>The written copy becomes a file of the store. A bad type is removed and refused (ArgumentException).</summary>
    public static JsonObject Commit(Cfg cfg, string id, string path, string name, string dir, string? sid = null, string? src = null, string? from = null)
    {
        var info = new FileInfo(path);
        var head = new byte[Math.Min(8192, info.Length)];
        using (var f = File.OpenRead(path)) f.ReadExactly(head);
        var why = TypeProblem(name, head);
        if (why.Length > 0) { Drop(id); throw new ArgumentException(why); }
        var mime = Sniff(head) ?? "application/octet-stream";
        var m = new JsonObject
        {
            ["id"] = id, ["file"] = Path.GetFileName(path), ["name"] = CleanName(name), ["mime"] = mime, ["size"] = info.Length, ["dir"] = dir,
            ["at"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), ["sids"] = new JsonArray(), ["src"] = src ?? "", ["origin"] = sid ?? "", ["from"] = from ?? "",
        };
        if (sid != null) ((JsonArray)m["sids"]!).Add((JsonNode)sid);
        lock (Gate) { Index()[id] = m; Write(m); }
        Prune(cfg, id);
        return m;
    }

    /// <summary>Make the file part of a chat's list (once).</summary>
    public static void Bind(string id, string sid)
    {
        lock (Gate)
        {
            if (!Index().TryGetValue(id, out var m)) return;
            var sids = m["sids"] as JsonArray ?? (JsonArray)(m["sids"] = new JsonArray())!;
            if (sids.Any(s => s?.ToString() == sid)) return;
            sids.Add((JsonNode)sid);
            if (m.Str("origin").Length == 0) m["origin"] = sid;
            Write(m);
        }
    }

    static void Drop(string id)
    {
        lock (Gate) Index().Remove(id);
        try { Directory.Delete(Path.Combine(Root, id), true); File.Delete(MetaOf(id)); } catch (IOException) { }
    }

    /// <summary>CON-380: files older than files_keep_days go, then the oldest while the store is over files_total_mb. `keep` stays.</summary>
    public static void Prune(Cfg cfg, string? keep = null)
    {
        List<string> gone;
        lock (Gate)
        {
            var all = Index().Values.OrderBy(m => m.Long("at")).ToList();
            var cutoff = cfg.FilesKeepDays > 0 ? DateTimeOffset.UtcNow.AddDays(-cfg.FilesKeepDays).ToUnixTimeSeconds() : 0;
            gone = all.Where(m => cutoff > 0 && m.Long("at") < cutoff && m.Str("id") != keep).Select(m => m.Str("id")).ToList();
            var total = all.Where(m => !gone.Contains(m.Str("id"))).Sum(m => m.Long("size"));
            foreach (var m in all.Where(m => !gone.Contains(m.Str("id")) && m.Str("id") != keep))
            {
                if (total <= cfg.FilesTotalMb * 1024 * 1024) break;
                gone.Add(m.Str("id"));
                total -= m.Long("size");
            }
        }
        foreach (var id in gone) Drop(id);
    }

    // ---- what the page sees -------------------------------------------------------------------------------------------
    public static string Kind(string mime) => mime.StartsWith("image/") ? "image" : mime == "application/pdf" ? "pdf" : "file";

    public static JsonObject View(JsonObject m, string? from = null) => new()
    {
        ["id"] = m.Str("id"), ["name"] = m.Str("name"), ["mime"] = m.Str("mime"), ["kind"] = Kind(m.Str("mime")), ["size"] = m.Long("size"),
        ["dir"] = m.Str("dir"), ["at"] = m.Long("at"), ["from"] = from ?? (m.Str("from").Length > 0 ? m.Str("from") : null), ["link"] = Link + m.Str("id"),
    };

    /// <summary>A chat's files, newest first.</summary>
    public static JsonArray List(string sid)
    {
        lock (Gate)
            return new JsonArray(Index().Values.Where(m => m["sids"] is JsonArray a && a.Any(s => s?.ToString() == sid))
                .OrderByDescending(m => m.Long("at")).Select(m => (JsonNode?)View(m)).ToArray());
    }

    // ---- the agent's attachment line ----------------------------------------------------------------------------------
    /// <summary>The text without its attachment lines, and the files they name (an unreadable line is kept as a refused one).</summary>
    public static (string Text, List<(string Path, string Name)> Asked) Take(string text)
    {
        var asked = new List<(string, string)>();
        if (!text.Contains(Marker)) return (text, asked);
        foreach (Match m in Line().Matches(text))
        {
            var o = J.Obj(m.Groups[1].Value.Trim());
            asked.Add((o.Str("path"), o.Str("name")));
        }
        return (Line().Replace(text, "").Trim(), asked);
    }

    static readonly string[] SecretDirs = [".ssh", ".gnupg", ".aws", ".kube"];
    static readonly string[] SecretNames = [".env", "auth.json", "credentials", "id_rsa", "id_ed25519", "id_ecdsa", "id_dsa", ".netrc", ".npmrc", ".pypirc"];  // by prefix
    static readonly string[] SecretExt = [".pem", ".key", ".kdbx", ".p12", ".pfx"];

    /// <summary>True when a real path may never be attached (a secret, the console's or an agent's own folder).</summary>
    static bool Secret(string real)
    {
        var win = OperatingSystem.IsWindows();
        var parts = real.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Any(p => SecretDirs.Contains(p, StringComparer.OrdinalIgnoreCase))) return true;
        for (var i = 0; i + 1 < parts.Length; i++)
            if (parts[i].Equals(".config", StringComparison.OrdinalIgnoreCase) && parts[i + 1].Equals("dalan", StringComparison.OrdinalIgnoreCase)) return true;
        var name = parts.Length > 0 ? parts[^1] : "";
        if (SecretNames.Any(n => name.StartsWith(n, StringComparison.OrdinalIgnoreCase))) return true;
        if (SecretExt.Any(e => name.EndsWith(e, StringComparison.OrdinalIgnoreCase))) return true;
        foreach (var own in new[] { Paths.Home, Paths.Claude, Path.Combine(Paths.User, ".codex") })
            if (Programs.Under(real, Policy.Real(own), win)) return true;
        return false;
    }

    /// <summary>CON-382: a file an agent asked for: its real path, or why not.</summary>
    public static (string? Real, string Why) Allow(Cfg cfg, string cwd, string? project, string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path.Trim())) return (null, "the path must be absolute");
        string real;
        try { real = Policy.Real(path.Trim()); } catch (Exception e) when (e is ArgumentException or IOException or NotSupportedException) { return (null, "bad path"); }
        var win = OperatingSystem.IsWindows();
        var inStore = Programs.Under(real, Root, win);
        if (!inStore && Secret(real)) return (null, "not allowed: a secret or a program's own file");
        var allowed = cfg.ProjectRoots(cwd, project).Append(Policy.Real(cwd)).Append(Root).Concat(cfg.AttachDirs.Select(Policy.Real)).ToList();
        if (!allowed.Any(a => Programs.Under(real, a, win))) return (null, "outside the allowed folders (the project folders and attach_dirs)");
        FileInfo info;
        try { info = new FileInfo(real); } catch (Exception e) when (e is ArgumentException or IOException or NotSupportedException) { return (null, "cannot read it"); }
        if (!info.Exists) return (null, "no such file");
        if (info.Length == 0) return (null, "the file is empty");
        if (info.Length > cfg.AttachMb * 1024 * 1024) return (null, $"bigger than {cfg.AttachMb} MB (attach_mb)");
        return (real, "");
    }

    /// <summary>Copy an allowed file into the store for a chat; (its entry, "") or (null, why).</summary>
    public static (JsonObject? Entry, string Why) Attach(Cfg cfg, string cwd, string? project, string sid, string? path, string? name, string? from)
    {
        var (real, why) = Allow(cfg, cwd, project, path);
        if (real == null) return (null, why);
        var shown = CleanName(name is { Length: > 0 } ? name : Path.GetFileName(real));
        var (id, copy, f) = Create(shown);
        try
        {
            using (f) { using var src = new FileStream(real, FileMode.Open, FileAccess.Read, FileShare.ReadWrite); src.CopyTo(f); }
            return (Commit(cfg, id, copy, shown, "out", sid, path!.Trim(), from), "");
        }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException)
        {
            Drop(id);
            return (null, e is ArgumentException ? e.Message : "cannot read it");
        }
    }

    // ---- upload checks ---------------------------------------------------------------------------------------------------
    /// <summary>"" when the page may upload this name (CON-383), else why not.</summary>
    public static string UploadProblem(Cfg cfg, string name) =>
        cfg.UploadDenyExt.Any(e => Path.GetExtension(name).TrimStart('.').Equals(e.TrimStart('.'), StringComparison.OrdinalIgnoreCase))
            ? $"{Path.GetExtension(name)} files are not accepted (upload_deny_ext)" : "";

    // ---- the agent reads the owner's file ----------------------------------------------------------------------------------
    public static string AttachedLine(JsonObject m) => "Attached file: " + PathOf(m);

    [GeneratedRegex(@"^Attached file: (.+)$", RegexOptions.Multiline)]
    private static partial Regex AttachedRe();

    /// <summary>History: a user message's "Attached file:" lines that point into the store become file entries; the text without them.</summary>
    public static (string Text, JsonArray? Files) TakeAttached(string text)
    {
        if (!text.Contains("Attached file: ")) return (text, null);
        var found = new JsonArray();
        var root = Root;
        var rest = AttachedRe().Replace(text, m =>
        {
            var p = m.Groups[1].Value.Trim();
            if (!p.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal)) return m.Value;
            var id = p[(root.Length + 1)..].Split(Path.DirectorySeparatorChar)[0];
            if (Get(id) is not { } e) { found.Add((JsonNode)new JsonObject { ["gone"] = true, ["name"] = CleanName(Path.GetFileName(p)), ["dir"] = "in" }); return ""; }
            found.Add((JsonNode)View(e));
            return "";
        }).Trim();
        return (rest, found.Count > 0 ? found : null);
    }

    /// <summary>History: an assistant message's attachment lines become the files they registered (by the path the agent wrote, each
    /// registration once, in order).</summary>
    public static (string Text, JsonArray? Files) TakeSent(string sid, string text, HashSet<string> used)
    {
        var (rest, asked) = Take(text);
        if (asked.Count == 0) return (text.Contains(Marker) ? rest : text, null);
        var found = new JsonArray();
        lock (Gate)
            foreach (var (path, _) in asked)
            {
                var e = Index().Values.Where(m => m.Str("dir") == "out" && m.Str("origin") == sid && m.Str("src") == path.Trim() && !used.Contains(m.Str("id")))
                    .OrderBy(m => m.Long("at")).FirstOrDefault();
                if (e == null) continue;
                used.Add(e.Str("id"));
                found.Add((JsonNode)View(e));
            }
        return (rest, found.Count > 0 ? found : null);
    }

    /// <summary>History of a chat: the files a thread gave the main chat (not in its transcript), as `files` items by time.</summary>
    public static List<JsonObject> Forwarded(string sid)
    {
        lock (Gate)
            return Index().Values.Where(m => m.Str("dir") == "out" && m.Str("origin") != sid && m.Str("origin").Length > 0 && m["sids"] is JsonArray a && a.Any(s => s?.ToString() == sid))
                .OrderBy(m => m.Long("at")).Select(m => new JsonObject { ["kind"] = "files", ["files"] = new JsonArray((JsonNode)View(m)), ["at"] = m.Long("at") }).ToList();
    }

    /// <summary>CON-381: the history of a chat shows its files and no raw line: the owner's "Attached file:" lines and the agent's
    /// attachment lines become `files` of their message, and the files a thread gave this chat are items of their own.</summary>
    public static void Annotate(string sid, JsonArray items)
    {
        var used = new HashSet<string>();
        foreach (var it in items.OfType<JsonObject>())
        {
            var text = it.Str("text");
            if (it.Str("kind") == "user" && !text.StartsWith("[Console thread]"))
            {
                var (rest, files) = TakeAttached(text);
                if (files != null) { it["text"] = rest; it["files"] = files; }
            }
            else if (it.Str("kind") == "assistant" && text.Contains(Marker))
            {
                var (rest, files) = TakeSent(sid, text, used);
                it["text"] = rest;
                if (files != null) it["files"] = files;
            }
        }
        foreach (var f in Forwarded(sid))
        {
            var at = f.Long("at");
            var i = items.ToList().FindIndex(x => x is JsonObject o && o.Long("at") > at);
            if (i < 0) items.Add((JsonNode)f); else items.Insert(i, (JsonNode)f);
        }
    }

    // ---- serving -------------------------------------------------------------------------------------------------------
    static bool MayOpen(Cfg cfg, JsonObject m)
    {
        var sids = (m["sids"] as JsonArray)?.Select(s => s?.ToString() ?? "").Where(s => s.Length > 0).ToList() ?? [];
        if (sids.Count == 0) return true;  // not sent yet: only the one who uploaded it knows the id
        return sids.Any(s => Sessions.Find(cfg, s) is not { } se || se.Bool("allowed"));
    }

    /// <summary>A copy's bytes, only when it is a plain file of its own folder: neither the folder nor the file is a link, and after it
    /// is opened the real path is still inside that folder (an agent may write there, so a swapped link is never followed).</summary>
    static byte[]? ReadPlain(JsonObject m)
    {
        var dir = Path.Combine(Root, m.Str("id"));
        var path = PathOf(m);
        try
        {
            if (new DirectoryInfo(dir).LinkTarget != null || new FileInfo(path).LinkTarget != null) return null;
            using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (new FileInfo(path).LinkTarget != null || !Programs.Under(Policy.Real(path), dir, OperatingSystem.IsWindows())) return null;
            var data = new byte[f.Length];
            f.ReadExactly(data);
            return data;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>GET /api/file?id=…[&amp;inline=1] (CON-384).</summary>
    public static void Serve(Request r)
    {
        var m = Get(r.Q1("id"));
        if (m == null) { r.Error(404, "no such file"); return; }
        if (!MayOpen(r.Cfg, m)) { r.Error(403, "this file is of a chat outside the allowed workspace folders"); return; }
        var data = ReadPlain(m);
        if (data == null) { r.Error(404, "no such file"); return; }
        var mime = m.Str("mime");
        var inline = r.Q1("inline") == "1" && InlineType(mime);
        var name = m.Str("name");
        var ascii = Regex.Replace(name, @"[^\x20-\x7E]|[""\\;]", "_");
        var disp = $"{(inline ? "inline" : "attachment")}; filename=\"{ascii}\"; filename*=UTF-8''{Uri.EscapeDataString(name)}";
        var headers = new List<(string, string)> { ("Content-Disposition", disp), ("Cache-Control", "private, max-age=3600") };
        if (!inline) headers.Add(("Content-Security-Policy", "sandbox; default-src 'none'"));
        r.Reply(200, data, inline ? mime : "application/octet-stream", headers.ToArray());
    }

    /// <summary>GET /api/files?sid=… (CON-386).</summary>
    public static void ServeList(Request r)
    {
        var s = Sessions.Find(r.Cfg, r.Q1("sid"));
        if (s == null || !s.Bool("allowed")) { r.Error(403, "session outside the allowed workspace folders"); return; }
        r.Reply(200, new JsonObject { ["files"] = List(s.Str("id")) });
    }
}
