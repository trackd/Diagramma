using System.Text.Json;
using System.Text.RegularExpressions;

namespace Diagramma.Profiling;

/// <summary>Sources from directories of .mmd files; an index.json beside them (corpus.mjs, gen) names each one's id and type.</summary>
internal static partial class Corpus {
    internal sealed record Item(string Id, string Type, string Source, bool Hostile);

    internal static List<Item> Load(string[] directories, string? filter, string? skip) {
        var items = new List<Item>();
        foreach (string directory in directories) {
            var index = new Dictionary<string, (string Id, string Type)>(StringComparer.Ordinal);
            string indexPath = Path.Combine(directory, "index.json");
            if (File.Exists(indexPath)) {
                foreach (var entry in JsonDocument.Parse(File.ReadAllText(indexPath)).RootElement.EnumerateArray())
                    index[entry.GetProperty("file").GetString()!] = (entry.GetProperty("id").GetString()!, entry.TryGetProperty("type", out var t) ? t.GetString()! : "");
            }

            string[] files = Directory.GetFiles(directory, "*.mmd");
            Array.Sort(files, StringComparer.Ordinal);
            foreach (string file in files) {
                string name = Path.GetFileName(file), source = File.ReadAllText(file);
                var (id, type) = index.TryGetValue(name, out var known) ? known : (Path.GetFileName(directory.TrimEnd('/', '\\')) + "/" + name, "");
                if (type.Length == 0)
                    type = TypeOf(source);
                if (filter is not null && !Regex.IsMatch(id, filter) && !Regex.IsMatch(type, filter))
                    continue;
                if (skip is not null && (Regex.IsMatch(id, skip) || Regex.IsMatch(type, skip)))
                    continue;
                items.Add(new Item(id, type, source, id.StartsWith("gen/", StringComparison.Ordinal)));
            }
        }
        return items;
    }

    /// <summary>The diagram keyword: the first word after front matter, comments and directives, folded to one name per type.</summary>
    internal static string TypeOf(string source) {
        string text = FrontMatter().Replace(source, "", 1);
        foreach (string raw in text.Split('\n')) {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("%%", StringComparison.Ordinal))
                continue;
            string word = Word().Match(line).Value.ToLowerInvariant();
            if (word.EndsWith("-beta", StringComparison.Ordinal) && word is not ("block-beta" or "architecture-beta"))
                word = word[..^5];
            return word switch {
                "graph" or "flowchart" or "flowchart-elk" => "flowchart",
                "swimlane" or "swimlane-beta" => "swimlane",
                "statediagram" or "statediagram-v2" => "state",
                "classdiagram" or "classdiagram-v2" => "class",
                "erdiagram" => "er",
                "sequencediagram" => "sequence",
                "requirementdiagram" or "requirement" => "requirement",
                "architecture" or "architecture-beta" => "architecture",
                "block" or "block-beta" => "block",
                "gitgraph" => "git",
                "quadrantchart" => "quadrant",
                "xychart" or "xychart-beta" => "xychart",
                "sankey" or "sankey-beta" => "sankey",
                "packet" or "packet-beta" => "packet",
                "radar" or "radar-beta" => "radar",
                "treemap" or "treemap-beta" => "treemap",
                "treeview" or "treeview-beta" => "treeview",
                "venn" or "venn-beta" => "venn",
                "wardley" or "wardley-beta" => "wardley",
                "zenuml" => "zenuml",
                _ when word.StartsWith("c4", StringComparison.Ordinal) => "c4",
                _ when word.StartsWith("railroad", StringComparison.Ordinal) => "railroad",
                _ => word.Length == 0 ? "unknown" : word,
            };
        }
        return "unknown";
    }

    [GeneratedRegex(@"\A\s*---\r?\n[\s\S]*?\r?\n---[ \t]*\r?\n")]
    private static partial Regex FrontMatter();
    [GeneratedRegex(@"^[A-Za-z0-9_-]+")]
    private static partial Regex Word();
}
