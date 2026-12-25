using System.Globalization;

namespace Dalan.Agent;

/// <summary>
/// AGT-43, AGT-44: the bridge's notes in <c>console-bridge</c>, next to the versions folders: which console was ready last
/// (<c>runs</c>), the version that did not hold (<c>failed</c>), the slim <c>dalan</c> that was tried (<c>slim</c>) and the last
/// thing it said (<c>note</c>).
/// </summary>
public sealed class BridgeNotes(string folder)
{
    public static string DefaultFolder => Path.Combine(Path.GetDirectoryName(Launcher.DefaultFolder)!, "console-bridge");

    public TimeProvider Time { get; init; } = TimeProvider.System;

    public bool Any => Directory.Exists(folder);

    public string Read(string name)
    {
        var path = Path.Combine(folder, name);
        return File.Exists(path) ? File.ReadAllText(path).Trim() : "";
    }

    public void Write(string name, string text)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, name);
            File.WriteAllText(path + ".tmp", text + "\n");
            File.Move(path + ".tmp", path, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A note that cannot be written never stops a console.
        }
    }

    public void Forget(string name)
    {
        if (Any) File.Delete(Path.Combine(folder, name));
    }

    /// <summary>This version was tried now.</summary>
    public void Tried(string name, string version) =>
        Write(name, string.Create(CultureInfo.InvariantCulture, $"{version} {Time.GetUtcNow().ToUnixTimeSeconds()}"));

    /// <summary>True when this very version was tried less than <paramref name="wait"/> ago.</summary>
    public bool Lately(string name, string version, TimeSpan wait) => Read(name).Split(' ') is [var tried, var at] && tried == version
        && long.TryParse(at, CultureInfo.InvariantCulture, out var seconds) && Time.GetUtcNow() - DateTimeOffset.FromUnixTimeSeconds(seconds) < wait;
}

/// <summary>
/// AGT-43 to AGT-45: the bridge from the console inside this file to the console of its own repository. One of the two runs at a time, on
/// the same port and settings, each start with a proof of its own (<see cref="ConsoleProgram"/>). With the switch off it only
/// keeps the inside one running, as before.
/// </summary>
/// <param name="make">A console to run: the inside one (null) or the file of an outside one. Null: there is no console site.</param>
/// <param name="on">The switch <c>console_outside</c>, read again each time.</param>
/// <param name="notes">What the next start must know.</param>
/// <param name="options">Its times.</param>
/// <param name="versions">The console's versions folder.</param>
/// <param name="output">The log.</param>
public sealed class ConsoleBridge(
    Func<string?, ConsoleProgram>? make, Func<bool> on, BridgeNotes notes, OutsideOptions options, string versions, TextWriter output)
{
    /// <summary>AGT-45: the switch of a config file that does not name it. The next release turns it on for everyone.</summary>
    public const bool OnByDefault = false;

    private volatile ConsoleProgram? _runs;
    private volatile string? _version; // of the outside console that runs; null: the inside one
    private Task _slimming = Task.CompletedTask; // it may wait long for an idle console: the looking goes on

    /// <summary>AGT-42: gets a console newer than this version; null when there is none.</summary>
    public required Func<string, CancellationToken, Task<string?>> Fetch { get; init; }

    /// <summary>AGT-44: looks for the slim <c>dalan</c>, and changes to it when it may. It says its own errors.</summary>
    public required Func<CancellationToken, Task> Slim { get; init; }

    /// <summary>AGT-43: a local copy of the console's settings, made while no console runs.</summary>
    public required Action Backup { get; init; }

    public string Dalan { get; init; } = AgentVersion.Current;

    public TimeProvider Time { get; init; } = TimeProvider.System;

    public Func<TimeSpan, CancellationToken, Task> Delay { get; init; } = Task.Delay;

    /// <summary>The running console's door (AGT-38).</summary>
    public ConsoleProgram.Door? Open => _runs?.Open;

    /// <summary>CON-67: must a change wait?</summary>
    public async Task<bool> BusyAsync(CancellationToken cancellationToken) => _runs is { } console && await console.BusyAsync(cancellationToken);

    /// <summary>AGT-44: this computer does not need the console inside <c>dalan</c> any more.</summary>
    public bool Outgrown => on() && (make is null || (_version is not null && Open is not null));

    /// <summary>AGT-45: the switch as the config file has it now; <paramref name="last"/> while the file cannot be read.</summary>
    public static bool IsOn(ConfigFile file, bool last)
    {
        try
        {
            return file.Load().ConsoleOutside ?? OnByDefault;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or AgentStopException)
        {
            return last;
        }
    }

    /// <summary>Keeps one console running until <paramref name="stop"/>, and looks for the outside one meanwhile.</summary>
    public async Task RunAsync(Task<string> host, CancellationToken stop)
    {
        using var over = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var looking = LookAsync(over.Token);
        if (make is not null)
        {
            await KeepAsync(make, host, stop);
            await over.CancelAsync();
        }

        await looking;
    }

    private async Task KeepAsync(Func<string?, ConsoleProgram> start, Task<string> host, CancellationToken stop)
    {
        while (true)
        {
            var version = Wanted();
            if (version is not null && !CopySettings(version)) version = null;
            var console = start(version is null ? null : ConsoleReleases.FileOf(versions, version));
            console.OnReady = ready =>
            {
                if (version is not null) Say($"The console from outside, version {ready}, runs.");
                if (version is not null || on() || notes.Any) notes.Write("runs", version is null ? "inside" : $"outside {ready}");
            };
            using var change = CancellationTokenSource.CreateLinkedTokenSource(stop);
            (_version, _runs) = (version, console);
            var watching = WatchAsync(version, console, change);
            var held = await console.RunAsync(host, change.Token);
            var changed = change.IsCancellationRequested;
            await change.CancelAsync();
            await watching;
            if (stop.IsCancellationRequested) return;
            if (!held && version is not null)
            {
                notes.Tried("failed", version);
                Say($"The console from outside, version {version}, did not hold. Going back to the console inside dalan; trying it again in {Hours(options.FailedWait)}.");
            }
            else if (!changed) return; // a wanted end, or a console that cannot start: as before
        }
    }

    /// <summary>The outside version to run now; null: the inside console.</summary>
    private string? Wanted() =>
        on() && ConsoleReleases.Installed(versions) is { } version && !notes.Lately("failed", version, Seconds(options.FailedWait)) ? version : null;

    /// <summary>From the inside console to the outside one: first a copy of what both read. No copy, no change.</summary>
    private bool CopySettings(string version)
    {
        if (notes.Read("runs").StartsWith("outside", StringComparison.Ordinal)) return true; // the copy of that change is there
        try
        {
            Backup();
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            notes.Tried("failed", version);
            Say($"The console's settings could not be copied ({exception.Message}). The console inside dalan stays.");
            return false;
        }
    }

    /// <summary>Ends the running console when the other one should run and this one is idle.</summary>
    private async Task WatchAsync(string? version, ConsoleProgram console, CancellationTokenSource change)
    {
        try
        {
            while (true)
            {
                await Delay(Seconds(options.CheckWait), change.Token);
                if (Wanted() is null == version is null || await console.BusyAsync(change.Token)) continue;
                Say(version is null ? "Changing to the console from outside." : "Going back to the console inside dalan.");
                await change.CancelAsync();
                return;
            }
        }
        catch (OperationCanceledException)
        {
            // This console's run is over.
        }
    }

    /// <summary>AGT-42, AGT-44: with the switch on, at once and then every <c>retry_wait</c>: the outside console while it does not
    /// run, else the slim <c>dalan</c>.</summary>
    private async Task LookAsync(CancellationToken stop)
    {
        var next = Time.GetUtcNow();
        try
        {
            while (true)
            {
                if (on() && Time.GetUtcNow() >= next && await LookOnceAsync(stop)) next = Time.GetUtcNow() + Seconds(options.RetryWait);
                await Delay(Seconds(options.CheckWait), stop);
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // dalan stops.
        }

        await _slimming;
    }

    /// <summary>False: nothing to do yet, look again soon.</summary>
    private async Task<bool> LookOnceAsync(CancellationToken stop)
    {
        var fetching = make is not null && Wanted() is null;
        if (!fetching && !Outgrown) return false;
        if (!fetching)
        {
            if (_slimming.IsCompleted) _slimming = Slim(stop);
            return true;
        }

        try
        {
            if (await Fetch(AgentVersion.Newest(Dalan, ConsoleReleases.Installed(versions) ?? "0.0"), stop) is { } version)
                Say($"The console from outside, version {version}, is downloaded and checked. It starts when the console is idle.");
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or UnauthorizedAccessException or AgentStopException
            || (exception is OperationCanceledException && !stop.IsCancellationRequested))
        {
            Say($"The console from outside could not be downloaded ({exception.Message}). Trying again in {Hours(options.RetryWait)}.");
        }

        return true;
    }

    /// <summary>To the log, and for <c>dalan console outside</c>.</summary>
    public void Say(string line)
    {
        output.WriteLine(line);
        notes.Write("note", string.Create(CultureInfo.InvariantCulture, $"{Time.GetUtcNow():yyyy-MM-dd HH:mm} UTC: {line}"));
    }

    private static string Hours(int seconds) => seconds >= 7200
        ? string.Create(CultureInfo.InvariantCulture, $"{seconds / 3600} hours") : string.Create(CultureInfo.InvariantCulture, $"{Math.Max(1, seconds / 60)} min");

    private static TimeSpan Seconds(int seconds) => TimeSpan.FromSeconds(Math.Max(1, seconds));
}

/// <summary>AGT-44: from the bridge to the slim <c>dalan</c>: only 3.x of the second download door (AGT-40), with the launcher's own
/// switch and way back (AGT-26, AGT-30). A version that came back is left alone for <c>failed_wait</c>.</summary>
public sealed class SlimUpdate
{
    private readonly AutoUpdate _update;

    public SlimUpdate(HttpClient server, string folder, string fileName, string current, BridgeNotes notes, OutsideOptions options,
        Func<DateTimeOffset> lastRequest, Func<Task<bool>> mayChange, Action restart, TextWriter output, string publicKey = ReleaseManifest.PublicKey)
    {
        var updater = new Updater(server, folder, fileName, output)
        {
            PublicKey = publicKey,
            Door = "/downloads/v3/",
            Wanted = version => !AgentVersion.IsOlder(version, "3.0") && !notes.Lately("slim", version, TimeSpan.FromSeconds(options.FailedWait)),
        };
        _update = new AutoUpdate(updater, folder, current, lastRequest, () =>
        {
            if (Launcher.ReadPending(folder) is { } pending) notes.Tried("slim", pending.Version);
            restart();
        }, output) { MayRestart = mayChange };
    }

    /// <summary>It waits for the launcher: <c>dalan</c> ends with <see cref="Launcher.UpdateExitCode"/>.</summary>
    public bool Ready => _update.Ready;

    public Task CheckAsync(CancellationToken cancellationToken) => _update.OnUpdateAsync(new AgentUpdate("", null), cancellationToken);
}

/// <summary>AGT-45: <c>dalan console outside [on|off]</c>: the switch for this computer, and what runs now.</summary>
public static class OutsideCommand
{
    public static int Run(string[] args, ConfigFile file, BridgeNotes notes, TextWriter output)
    {
        switch (args)
        {
            case ["on"]:
                file.Save(file.Load() with { ConsoleOutside = true });
                notes.Forget("failed");
                output.WriteLine("On. The running dalan downloads the console from its own repository and changes to it when the console is idle.");
                output.WriteLine("See what runs: dalan console outside");
                return 0;
            case ["off"]:
                file.Save(file.Load() with { ConsoleOutside = false });
                output.WriteLine("Off. The running dalan goes back to the console inside it when the console is idle; \"dalan service restart\" does it at once.");
                return 0;
            case []:
                var runs = notes.Read("runs");
                var note = notes.Read("note");
                output.WriteLine($"The console from outside: {(ConsoleBridge.IsOn(file, false) ? "on" : "off")}");
                output.WriteLine($"The last console that was ready: {(runs.Length > 0 ? runs : "inside")}");
                if (note.Length > 0) output.WriteLine(note);
                return 0;
            default:
                throw new AgentStopException("Use: dalan console outside [on|off]");
        }
    }
}
