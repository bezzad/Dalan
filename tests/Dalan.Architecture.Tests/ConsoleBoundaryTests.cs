using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Dalan.Architecture.Tests;

/// <summary>ARC-07: the agent and the console share no code. The agent names the console in one file, its entry.</summary>
public sealed partial class ConsoleBoundaryTests
{
    private const string Entry = "ConsoleEntry.cs";

    private static readonly string Agent = Path.Combine(ProjectGraph.RepoRoot(), "agent", "Dalan.Agent");
    private static readonly string Code = Path.Combine(Agent, "Console");
    private static readonly string Own = Path.Combine(ProjectGraph.RepoRoot(), "agent", "Dalan.Console");

    /// <summary>The console's namespace, also written short from inside Dalan.Agent.</summary>
    [GeneratedRegex(@"\bWebConsole\b")]
    private static partial Regex NamesConsole();

    /// <summary>The agent's namespace; its folder's name only where it leads to the console's own code.</summary>
    [GeneratedRegex(@"\bDalan\.Agent\b(?![/\\]Console\b)|\busing\s+(static\s+)?Dalan\.(?!WebConsole\b)")]
    private static partial Regex NamesAgent();

    private static IEnumerable<string> Files(string folder) => !Directory.Exists(folder) ? [] :
        Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Where(f => Path.GetExtension(f) is ".cs" or ".csproj" or ".props")
            .Where(f => !Path.GetRelativePath(folder, f).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"));

    private static IEnumerable<string> Bad(IEnumerable<string> files, Regex named) =>
        files.Where(f => named.IsMatch(File.ReadAllText(f))).Select(f => Path.GetRelativePath(ProjectGraph.RepoRoot(), f)).Order();

    [Fact]
    [Trait("Rule", "ARC-07")]
    public void ARC07_the_agent_names_the_console_in_its_entry_file_only()
    {
        var files = Files(Agent).Where(f => !f.StartsWith(Code + Path.DirectorySeparatorChar, StringComparison.Ordinal)).ToList();

        Assert.Equal([Path.Combine("agent", "Dalan.Agent", Entry)], Bad(files, NamesConsole()));
    }

    [Fact]
    [Trait("Rule", "ARC-07")]
    public void ARC07_the_console_names_nothing_of_the_agent()
    {
        Assert.Empty(Bad([.. Files(Code), .. Files(Own)], NamesAgent()));
    }

    [Fact]
    [Trait("Rule", "ARC-07")]
    public void ARC07_the_console_is_a_project_of_its_own_that_takes_only_its_own_files()
    {
        var project = Path.Combine(Own, "Dalan.Console.csproj");
        Assert.True(File.Exists(project), "agent/Dalan.Console/Dalan.Console.csproj is missing");
        foreach (var file in new[] { project, Path.Combine(Code, "Console.props") })
        {
            var xml = XDocument.Load(file);
            Assert.Empty(xml.Descendants("ProjectReference"));
            Assert.Empty(xml.Descendants("PackageReference"));
            var folder = Path.GetDirectoryName(file)! + Path.DirectorySeparatorChar;
            var taken = xml.Descendants().Attributes().Where(a => a.Name.LocalName is "Include" or "Project")
                .SelectMany(a => a.Value.Split(';')).Select(path => Path.GetFullPath(path.Replace("$(MSBuildThisFileDirectory)", folder, StringComparison.Ordinal), folder));
            Assert.All(taken, path => Assert.True(path.StartsWith(Code + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                || path.StartsWith(Own + Path.DirectorySeparatorChar, StringComparison.Ordinal), path));
        }
    }

    [Fact]
    [Trait("Rule", "ARC-07")]
    public void ARC07_no_server_project_references_the_console() =>
        Assert.DoesNotContain(ProjectGraph.Load(), p => p.References.Contains("Dalan.Console"));
}
