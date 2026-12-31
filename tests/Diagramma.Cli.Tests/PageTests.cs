using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Diagramma.Cli.Tests;

/// <summary>docs/guide/command-line.md, whose commands run, and the package's other texts.</summary>
public sealed partial class PageTests {
    private static readonly string s_root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Here())!, "..", ".."));

    private static string Here([CallerFilePath] string path = "") => path;

    private static string Read(string path) => File.ReadAllText(Path.Combine(s_root, path)).ReplaceLineEndings("\n");

    [GeneratedRegex(@"^```sh\n(?<code>.*?)^```\n(?:\n```text\n(?<output>.*?)^```\n)?", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex Commands();

    [GeneratedRegex(@"^````markdown\n(?<text>.*?)^````\n", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex Document();

    [Fact]
    public void EveryCommand_RunsAndPrintsWhatThePageShows() {
        string page = Read("docs/guide/command-line.md"), back = Directory.GetCurrentDirectory();
        const string Flow = "flowchart LR\nCart --> Paid\n";
        Assert.Contains("```text\n" + Flow + "```\n", page, StringComparison.Ordinal);
        using Folder folder = new();
        folder.Write("flow.mmd", Flow);
        folder.Write("readme.md", Document().Match(page).Groups["text"].Value);
        folder.Write("old.mmd", Flow);
        folder.Write("new.mmd", "flowchart LR\nCart --> Sent\n");
        folder.Write("docs/a.md", "text\n");
        folder.Write("src/App.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />");
        folder.Write("My.slnx", "<Solution><Project Path=\"src/App.csproj\" /></Solution>");
        int count = 0;
        Directory.SetCurrentDirectory(folder.Root);
        try {
            foreach (Match block in Commands().Matches(page)) {
                foreach (string line in block.Groups["code"].Value.Split('\n', StringSplitOptions.RemoveEmptyEntries)) {
                    string[] sides = line.Split(" | "), words = sides[^1].Split(' ');
                    Assert.Equal("diagramma", words[0]);
                    Result run = Folder.RunWith(sides.Length > 1 ? sides[0]["echo '".Length..^1] : null, false, words[1..]);
                    Assert.True(run.Code == 0 && run.Error.Length == 0, $"{line}: {run.Code} {run.Error}");
                    if (block.Groups["output"].Success)
                        Assert.Equal(block.Groups["output"].Value.TrimEnd(), run.Output.ReplaceLineEndings("\n").TrimEnd());
                    count++;
                }
            }
        }
        finally {
            Directory.SetCurrentDirectory(back);
        }
        Assert.True(count > 10);
        Assert.All(["flow.svg", "flow.png", "out.md", "images/out-1.svg", "images/order-flow.svg", "projects.svg", "projects.mmd", "changes.svg"], name => Assert.True(folder.Has(name), name));
    }

    [Fact]
    public void TheServersEntry_HasTheVersionOfThePackage() {
        string version = Read("Directory.Build.props").Split("<Version>")[1].Split("</Version>")[0];
        using var entry = JsonDocument.Parse(Read("src/Diagramma.Cli/.mcp/server.json"));
        Assert.Equal(version, entry.RootElement.GetProperty("version").GetString());
        Assert.Equal(version, entry.RootElement.GetProperty("packages")[0].GetProperty("version").GetString());
    }

    [Fact]
    public void ThePage_NamesTheServersTools() => Assert.All(Shared.Mcp.McpTools.Names, static name => Assert.Contains($"| `{name}` |", Read("docs/guide/command-line.md"), StringComparison.Ordinal));
}
