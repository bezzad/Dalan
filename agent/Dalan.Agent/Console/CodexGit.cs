namespace Dalan.WebConsole;

/// <summary>CON-422: a Codex thread works with git and GitHub as a Claude thread does. Codex's own workspace-write sandbox
/// has no network and keeps every `.git` read-only, also when it is added with --add-dir, so a thread runs with a permission
/// profile made for its launch: that sandbox, plus the network and the git folders of its project, minus the console's and
/// the engines' secrets.</summary>
static class CodexGit
{
    const string Profile = "dalan-thread";
    static readonly Version Oldest = new(0, 179, 0);  // the first Codex this profile was checked with

    /// <summary>Can this Codex run the profile? An older one, Windows, or another codex_sandbox keeps the plain sandbox.</summary>
    public static bool Fits(Cfg cfg) => !OperatingSystem.IsWindows() && cfg.CodexSandbox == "workspace-write"
        && Version.TryParse(Installers.Version(cfg.Codex), out var v) && v >= Oldest;

    /// <summary>The arguments in place of `-s`: the profile, and no approval questions (`codex exec` can only refuse them).</summary>
    public static List<string> Args(IEnumerable<string> folders, string codexHome)
    {
        var rules = new Dictionary<string, string>();
        foreach (var (dir, common) in folders.Select(GitDirs.Of).OfType<(string, string)>())
        {
            rules[common] = "write";
            rules[dir] = "write";  // a worktree's own folder: Codex protects it by its full path
            foreach (var hooks in new[] { Path.Combine(common, "hooks"), Path.Combine(dir, "hooks") })
                if (Directory.Exists(hooks)) rules[hooks] = "read";  // a hook runs outside the sandbox
        }
        // only what exists: a rule for a missing path can stop every command of the turn
        foreach (var path in Private(codexHome).Where(Path.Exists)) rules[path] = "deny";
        var files = string.Join(",", rules.Select(r => $"{Toml(r.Key)}={Toml(r.Value)}"));
        return ["-c", $"default_permissions={Toml(Profile)}",
            "-c", $"permissions.{Profile}={{extends=\":workspace\",filesystem={{{files}}},network={{enabled=true}}}}",
            "-c", "approval_policy=\"never\""];
    }

    /// <summary>What a thread with the network may not even read: the console's folder and the sign-ins of the engines. A named
    /// account's Codex home is inside the console's folder and Codex needs it, so its neighbours are named one by one.</summary>
    static IEnumerable<string> Private(string codexHome)
    {
        var (console, home) = (Policy.Real(Paths.Home), Policy.Real(codexHome));
        yield return Policy.Real(Path.Combine(home, "auth.json"));
        yield return Policy.Real(Path.Combine(CodexAccounts.PcHome, "auth.json"));
        yield return Policy.Real(Path.Combine(Paths.Claude, ".credentials.json"));
        if (!Programs.Under(home, console, false)) { yield return console; yield break; }
        for (var at = home; at != console; at = Path.GetDirectoryName(at)!)
            foreach (var other in Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(at)!).Where(e => e != at && !e.EndsWith(".tmp", StringComparison.Ordinal))) yield return other;
    }

    /// <summary>ssh refuses the system's config files inside the sandbox (their owner, root, is unknown there: "Bad owner or
    /// permissions"), so git's ssh reads only the user's own. A command the user chose stays.</summary>
    public static void Ssh(IDictionary<string, string?> env, string cwd)
    {
        if (!OperatingSystem.IsLinux() || (env.TryGetValue("GIT_SSH_COMMAND", out var set) && !string.IsNullOrEmpty(set))) return;
        if (!string.IsNullOrWhiteSpace(Proc.Run(["git", "config", "core.sshCommand"], 5000, cwd: cwd))) return;
        var own = Path.Combine(Paths.User, ".ssh", "config");
        env["GIT_SSH_COMMAND"] = File.Exists(own) ? $"ssh -F '{own.Replace("'", "'\\''")}'" : "ssh -F none";
    }

    static string Toml(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
}
