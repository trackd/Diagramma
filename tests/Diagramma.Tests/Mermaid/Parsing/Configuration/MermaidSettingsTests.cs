using System.Globalization;

namespace Diagramma.Tests.Mermaid.Parsing.Configuration;

/// <summary>Which settings of <see cref="MermaidNames.GetSettings"/> our own reader uses: each is tried on examples of its type until a drawing changes.</summary>
public sealed class MermaidSettingsTests {
    private static readonly double[] s_numbers = [0, 0.3, 1, 7, 37, 90, 160, 400];

    private const string Long = "a label of many words that is wider than a narrow screen is and so has to be cut or broken";

    // What the examples lack: several settings need a certain layout, a title, crossing links or a certain word.
    private static string[] More(DiagramType type) => type switch {
        DiagramType.Flowchart => ["flowchart TB\nsubgraph P\ndirection LR\nsubgraph C\na --> b\nend\nend", "flowchart LR\nA e1@--> B\nB e2@--> C\ne1@{ step: 1 }\ne2@{ step: 2 }\nsubgraph s [Title]\nD --> E\nend", "---\nconfig: {layout: grid, grid: {placements: {A: {row: 1, column: 1}, B: {row: 1, column: 1}, C: {row: 2, column: 1}, D: {row: 1, column: 2}}}}\n---\nflowchart LR\nA --> C[a wide box of its own]\nB --> D[high<br>high<br>high<br>high<br>high]", "flowchart LR\nsubgraph s [Title]\nD --> E\nend\nsubgraph wide [Another title]\nF[a wide box of its own]\nend", Crossing("flowchart TB"), $"flowchart LR\nA[\"`{Long}`\"] --> B"],
        DiagramType.Swimlane => [Crossing("swimlane TB"), "swimlane LR\nsubgraph a\nA[**b**]\nend\nsubgraph b\nB\nend\nsubgraph c\nC\nend\nA e1@--> C\nC --> B\nB --> A\ne1@{ step: 1 }", "swimlane TB\nsubgraph L1\nA\nend\nsubgraph L2\nB\nend\nsubgraph L3\nC\nend\nsubgraph L4\nD\nend\nsubgraph L5\nE\nend\nA --> E\nE --> B\nD --> A\nC --> B", $"swimlane LR\nsubgraph a\nA[\"`{Long}`\"]\nend\nsubgraph b\nB\nend\nA --> B"],
        DiagramType.Agentflow => [Crossing("agentflow-beta")],
        DiagramType.ClassDiagram => [Crossing("classDiagram"), $"classDiagram\nnamespace N {{\nclass A[\"{Long}\"]\n}}\nA --> B"],
        DiagramType.StateDiagram => [Crossing("stateDiagram-v2"), $"stateDiagram-v2\nA : {Long}\nA --> B\nstate G {{\nC --> D\n}}"],
        DiagramType.EntityDiagram => ["erDiagram\nA ||--o{ X : a\nA ||--o{ Y : b\nA ||--o{ Z : c\nB ||--o{ X : d\nB ||--o{ Y : e\nB ||--o{ Z : f\nC ||--o{ X : g\nC ||--o{ Y : h\nC ||--o{ Z : i", $"erDiagram\nA ||--o{{ B : \"{Long}\""],
        DiagramType.Requirements => [$"requirementDiagram\nrequirement a {{\nid: 1\ntext: \"{Long}\"\n}}\nelement b {{\ntype: x\n}}\nb - satisfies -> a", "requirementDiagram\n" + string.Concat("abcxyz".Select(static id => $"requirement {id} {{\nid: 1\n}}\n")) + "a - traces -> x\na - traces -> y\na - traces -> z\nb - traces -> x\nb - traces -> y\nb - traces -> z\nc - traces -> x\nc - traces -> y\nc - traces -> z"],
        DiagramType.UseCase => ["usecase\nactor A\nactor B\nactor C\nA --> X\nA --> Y\nA --> Z\nB --> X\nB --> Y\nB --> Z\nC --> X\nC --> Y\nC --> Z"],
        DiagramType.Architecture => [$"architecture-beta\ngroup g(cloud)[G]\nservice a(server)[{Long}] in g\nservice b(disk)[B] in g\na:R -- L:b"],
        DiagramType.C4 => [$"c4-beta\nlegend off\nperson user \"{Long}\"\ncontainer app \"App\" \"Description\" \"C#\"\nuser --> app : \"Uses\"", "C4Component\n" + string.Concat(new[] { "Person", "Person_Ext", "System", "System_Ext", "SystemDb", "SystemDb_Ext", "SystemQueue", "SystemQueue_Ext" }.Select(static (name, i) => $"{name}(a{i}, \"A\", \"d\")\n"))
            + string.Concat(new[] { "Container", "Container_Ext", "ContainerDb", "ContainerDb_Ext", "ContainerQueue", "ContainerQueue_Ext", "Component", "Component_Ext", "ComponentDb", "ComponentDb_Ext", "ComponentQueue", "ComponentQueue_Ext" }.Select(static (name, i) => $"{name}(b{i}, \"B\", \"t\", \"d\")\n")) + "Rel(a0, b0, \"uses\", \"http\")"],
        DiagramType.GitGraph => [$"---\ntitle: T\n---\ngitGraph\ncommit id: \"**one**\"\nbranch b\ncommit id: \"two\"\ncommit id: \"{Long}\"\ncheckout main\ncommit\ncommit\nmerge b"],
        DiagramType.Gantt => ["gantt\ndateFormat YYYY-MM-DD\ntickInterval 1week\nA : 2026-01-01, 40d"],
        DiagramType.Quadrant => ["quadrantChart\nx-axis a --> b\ny-axis c --> d\nquadrant-1 q", "quadrantChart\nx-axis a --> b\ny-axis c --> d\nquadrant-1 q\np: [0.2, 0.7]"],
        DiagramType.Sankey => [$"sankey-beta\nA,B,1\nA,C,1\nC,D,1\nE,D,1\nE,{Long},1"],
        DiagramType.XyChart => ["%%{init: {'xyChart': {'showDataLabel': true}}}%%\nxychart-beta\nx-axis [one, two]\ny-axis \"y\" 0 --> 20\nbar [3, 9]", "xychart-beta horizontal\nx-axis [one, two]\ny-axis \"y\" 0 --> 90000\nbar [30000, 90000]"],
        DiagramType.PieChart => ["pie\n\"zz\" : 3\n\"b\" : 4"],
        DiagramType.EventModeling => [$"eventmodeling\ntf 1 ui {Long.Replace(' ', '_')}\ntf 2 cmd B"],
        DiagramType.Ishikawa => [$"ishikawa-beta\n{Long}\n  a\n    {Long}\n  b"],
        DiagramType.Railroad => [$"railroad-ebnf-beta\na = \"{Long}\" , \"{Long}\" ;"],
        DiagramType.TreeView => [$"treeView-beta\n\"{Long}\"\n  \"b\""],
        DiagramType.Venn => [$"venn-beta\nset A[\"{Long}\"]\nset B\nunion A,B[\"**b**\"]"],
        _ => [],
    };

    private static string Crossing(string header) => header + "\nA --> X\nA --> Y\nA --> Z\nB --> X\nB --> Y\nB --> Z\nC --> X\nC --> Y\nC --> Z\nA --> C\nX --> Z";

    private static IEnumerable<string> Probes(MermaidSetting setting) {
        foreach (string value in setting.Values)
            yield return $"\"{value}\"";
        if (setting.Type is MermaidSettingType.Boolean or MermaidSettingType.Any) {
            yield return "true";
            yield return "false";
        }
        if (setting.Type is MermaidSettingType.Number or MermaidSettingType.Any) {
            foreach (double number in s_numbers) {
                if (number >= setting.Minimum && number <= setting.Maximum)
                    yield return number.ToString(CultureInfo.InvariantCulture);
            }
        }
        if (setting.Type is MermaidSettingType.Text or MermaidSettingType.Any) {
            foreach (string text in (string[])["#ff0000", "Courier New", "31px", "bold", "1week", "%d/%m", "$0,0", "zz"])
                yield return $"\"{text}\"";
        }
    }

    private static string With(string source, string key, string value) {
        string[] path = key.Split('.');
        string json = string.Concat(path.Select(static part => $"{{\"{part}\": ")) + value + new string('}', path.Length);
        if (!source.StartsWith("---\n", StringComparison.Ordinal))
            return $"---\nconfig: {json}\n---\n{source}";
        int end = source.IndexOf("\n---\n", 3, StringComparison.Ordinal) + 5;
        return $"{source[..end]}%%{{init: {json}}}%%\n{source[end..]}";
    }

    private static string? Draw(string source, bool text) {
        try {
            return text ? MermaidDiagram.ToText(source) : MermaidDiagram.ToSvg(source, layout: new() { IdPrefix = "x", IncludeSource = false });
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            return null;
        }
    }

    private static readonly Lazy<Dictionary<DiagramType, List<string>>> s_sources = new(static () => {
        var sources = new Dictionary<DiagramType, List<string>>();
        using var reader = new MermaidParserContext();
        foreach (string file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Fixtures"), "*.mmd", SearchOption.AllDirectories).Order(StringComparer.Ordinal)) {
            string source = File.ReadAllText(file).ReplaceLineEndings("\n");
            MermaidDocument read = reader.ParseReused(source);
            if (source.Length < 4000 && read.Type is { } type && !read.HasErrors) {
                if (!sources.TryGetValue(type, out List<string>? own))
                    sources[type] = own = [];
                if (own.Count < 24)
                    own.Add(source);
            }
        }
        foreach ((DiagramType type, List<string> own) in sources) {
            string plain = own.Find(static source => !source.StartsWith("---", StringComparison.Ordinal)) ?? "";
            string[] more = More(type);
            own.InsertRange(0, more);
            own.Add($"---\ntitle: T\n---\n{plain}");
            foreach (string layout in (string[])["{layout: grid, grid: {columns: 1}}", "{layout: grid}", "{layout: tidy-tree}"]) {
                foreach (string source in more.Append(plain)) {
                    if (!source.StartsWith("---", StringComparison.Ordinal))
                        own.Add($"---\nconfig: {layout}\n---\n{source}");
                }
            }
        }
        return sources;
    });

    public static TheoryData<DiagramType> Types => [.. Enum.GetValues<DiagramType>()];

    [Theory]
    [MemberData(nameof(Types))]
    public void GetSettings_AreThoseThatChangeADrawing(DiagramType type) {
        string[] sources = [.. s_sources.Value[type]];
        string?[] svg = Array.ConvertAll(sources, static source => Draw(source, false)), text = Array.ConvertAll(sources, static source => Draw(source, true));
        Assert.All(svg, Assert.NotNull);
        var offered = MermaidNames.GetSettings(type).Select(static setting => setting.Key).ToHashSet();
        var wrong = new List<string>();
        foreach (MermaidSetting setting in MermaidNames.Settings(type, true)) {
            // Lists and maps are not drawn with here; `defaultIconPack` is what a host's icons are asked for (ConfigGapKeyTests).
            if (setting.Type == MermaidSettingType.List || setting.Key == "treeView.defaultIconPack")
                continue;
            bool isUsed = Changes(setting);
            // The grid is one engine: what it reads for one type, it reads for all.
            if (isUsed != offered.Contains(setting.Key) && (isUsed || !setting.Key.StartsWith("grid.", StringComparison.Ordinal) || type == DiagramType.Flowchart))
                wrong.Add($"{setting.Key} {(isUsed ? "is missing" : "has no effect")}");
        }
        Assert.Equal("", string.Join('\n', wrong));

        bool Changes(MermaidSetting setting) {
            bool isText = setting.Key.StartsWith("ascii.", StringComparison.Ordinal);
            foreach (string probe in Probes(setting)) {
                for (int i = 0; i < sources.Length; i++) {
                    string changed = With(sources[i], setting.Key, probe);
                    if (Draw(changed, isText) is { } drawn && drawn != (isText ? text : svg)[i])
                        return true;
                }
            }
            return false;
        }
    }
}
