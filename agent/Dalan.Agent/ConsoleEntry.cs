using Dalan.WebConsole;

namespace Dalan.Agent;

/// <summary>ARC-07: the one place where <c>dalan</c> names the code of the console inside it. Everything else between the two
/// goes through the contract (docs/CONSOLE-CONTRACT.md).</summary>
public static class ConsoleEntry
{
    /// <summary>CON-01: runs "dalan console ..." in this same file; the console reads its own arguments. Null when this start is
    /// not the console's: the agent runs "setup" (CON-28), "proof" (AGT-35) and "outside" (AGT-45) itself, they need its config and Dalan.</summary>
    public static int? Start(string[] args)
    {
        if (NetworkSsh.AskPass() is { } answered) return answered;
        if (args is not ["console", .. var rest] || rest is ["setup", ..] or ["proof", ..] or ["outside", ..]) return null;
        ConsoleCommand.UpdateFrom = (server, proxy) =>  // CON-53
        {
            var work = ConsoleUpdate.From(server, proxy, Updates.BeforeExit);
            return async report => Step(await work(step => report(Step(step))));
        };
        return ConsoleCommand.Start(rest);
    }

    /// <summary>AGT-43: a copy of the settings both consoles read (<c>store</c>, <c>key</c>, <c>audit.sealed</c>), inside the
    /// console's own folder, which no assistant may read. It takes the place of an older copy only when it is whole.</summary>
    public static void Backup()
    {
        var copy = Path.Combine(Paths.Home, "before-outside");
        var next = copy + ".new";
        if (Directory.Exists(next)) Directory.Delete(next, recursive: true);
        Paths.Dir(next);
        foreach (var file in new[] { Paths.Data, Paths.Key, Paths.AuditLog })
            if (File.Exists(file)) File.Copy(file, Path.Combine(next, Path.GetFileName(file))); // keeps the file's mode, 0600
        if (Directory.Exists(copy)) Directory.Delete(copy, recursive: true);
        Directory.Move(next, copy);
    }

    private static UpdateStep Step(UpdateProgress step) => new(step.State, step.From, step.To, step.Percent, step.Error);
}
