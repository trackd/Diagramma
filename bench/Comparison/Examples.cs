using System.Text.RegularExpressions;

namespace Comparison;

/// <summary>A diagram: where it is from, its type and its text.</summary>
internal sealed record Example(string Name, string Type, string Source);

/// <summary>The examples of Mermaid's own documentation, so that no library's own tests are measured.</summary>
internal static partial class Examples {
    [GeneratedRegex(@"^```mermaid(?:-example)?[ \t]*\r?\n(.*?)^```", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex Block { get; }

    /// <summary>All blocks of the syntax pages, each text once, named by page and place.</summary>
    public static List<Example> Read(string mermaid) {
        string folder = Path.Combine(mermaid, "packages", "docs", "syntax");
        if (!Directory.Exists(folder))
            throw new DirectoryNotFoundException($"'{folder}' is not there. Name a checkout of Mermaid, as the readme says.");
        var examples = new List<Example>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string page in Directory.EnumerateFiles(folder, "*.md").Order(StringComparer.Ordinal)) {
            int number = 0;
            foreach (Match block in Block.Matches(File.ReadAllText(page))) {
                string source = block.Groups[1].Value.ReplaceLineEndings("\n");
                number++;
                if (seen.Add(source))
                    examples.Add(new($"{Path.GetFileNameWithoutExtension(page)}-{number}", TypeOf(source), source));
            }
        }
        return examples;
    }

    /// <summary>
    /// What is timed: of each type that every library draws, the example of middle length among those that all of them draw; then
    /// flowcharts of 50 and 200 boxes in a chain, to see how the time grows.
    /// </summary>
    public static List<Example> Timed(IEnumerable<Example> drawnByAll) => [
        .. drawnByAll.GroupBy(static example => example.Type).OrderBy(static group => group.Key, StringComparer.Ordinal)
            .Select(static group => group.OrderBy(static example => example.Source.Length).ThenBy(static example => example.Name, StringComparer.Ordinal).ElementAt(group.Count() / 2)),
        Chain(50), Chain(200),
    ];

    private static Example Chain(int boxes) => new($"chain-{boxes}", "flowchart",
        "flowchart TD\n" + string.Join('\n', Enumerable.Range(1, boxes - 1).Select(static i => $"N{i}[Node {i}] --> N{i + 1}[Node {i + 1}]")));

    /// <summary>The first word after front matter, directives and comments, without a version or "-beta".</summary>
    private static string TypeOf(string source) {
        bool isFrontMatter = false;
        foreach (string text in source.Split('\n')) {
            string line = text.Trim();
            if (line == "---") {
                isFrontMatter = !isFrontMatter;
            }
            else if (!isFrontMatter && line.Length > 0 && !line.StartsWith("%%", StringComparison.Ordinal)) {
                string word = line.Split(' ', ';', ':', '\t')[0];
                return word switch {
                    "graph" or "flowchart-elk" => "flowchart",
                    "stateDiagram" or "classDiagram" or "sequenceDiagram" or "erDiagram" or "requirementDiagram" => word[..^7],
                    _ when word.StartsWith("C4", StringComparison.Ordinal) || word.StartsWith("c4", StringComparison.Ordinal) => "c4",
                    _ => word.Replace("-beta", "", StringComparison.Ordinal).Replace("Diagram-v2", "", StringComparison.Ordinal),
                };
            }
        }
        return "none";
    }
}
