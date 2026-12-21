using System.Text.Json.Nodes;

namespace Dalan.WebConsole;

public static class TaskGraph
{
    public static bool Ready(JsonObject k, IReadOnlyDictionary<string, string> states) =>
        (!k.ContainsKey("after") || k["after"] is JsonArray) &&
        k.A("after").All(a => a.Text() is { Length: > 0 } id && states.TryGetValue(id, out var state) && state == "done");

    public static long Rank(string priority, long age, long period) =>
        (priority switch { "high" => 0, "low" => 2, _ => 1 }) - Math.Max(0, age) / Math.Max(1, period);

    // Include implicit FIFO edges. A cycle through two tasks on the same thread is still a cycle.
    internal static HashSet<string> Invalid(Dictionary<string, List<string>> edges, HashSet<string> refused)
    {
        var pending = edges.ToDictionary(x => x.Key, x => x.Value.Where(id => edges.ContainsKey(id) || refused.Contains(id)).ToHashSet());
        while (pending.Count != 0)
        {
            var ready = pending.Where(x => x.Value.Count == 0).Select(x => x.Key).ToArray();
            if (ready.Length == 0) break;
            foreach (var key in ready) pending.Remove(key);
            foreach (var deps in pending.Values) deps.ExceptWith(ready);
        }
        return pending.Keys.ToHashSet();
    }

    public static string Phase(string current, string reply)
    {
        const string marker = "[[console:tdd]]";
        foreach (var line in reply.Split('\n', StringSplitOptions.TrimEntries))
        {
            if (!line.StartsWith(marker, StringComparison.Ordinal) || J.Obj(line[marker.Length..]) is not { } ev ||
                string.IsNullOrWhiteSpace(ev.Str("evidence"))) continue;
            if (ev.Str("phase") == "red" && ev.Str("kind") == "assertion") current = "red";
            else if (ev.Str("phase") == "green" && current == "red") current = "green";
        }
        return current;
    }
}
