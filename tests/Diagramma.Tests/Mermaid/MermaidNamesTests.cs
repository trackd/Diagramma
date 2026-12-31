namespace Diagramma.Tests.Mermaid;

/// <summary>The words that <see cref="MermaidNames"/> gives stand by hand beside the parsers. Here each parser is asked.</summary>
public sealed class MermaidNamesTests {
    // A source for each list, with the word at `¦`. A wrong word there gives a remark, or has no effect.
    private static readonly (DiagramType Type, string Word, string Source)[] s_places = [
        (DiagramType.Flowchart, "flowchart", "flowchart ¦\nA --> B"),
        (DiagramType.Flowchart, "graph", "graph ¦\nA --> B"),
        (DiagramType.Flowchart, "swimlane", "swimlane ¦\nA --> B"),
        (DiagramType.Flowchart, "swimlane-beta", "swimlane-beta ¦\nA --> B"),
        (DiagramType.Flowchart, "flowchart-elk", "flowchart-elk ¦\nA --> B"),
        (DiagramType.Flowchart, "direction", "flowchart LR\nsubgraph s\ndirection ¦\nA --> B\nend"),
        (DiagramType.Flowchart, "shape", "flowchart LR\nA@{ shape: ¦ }"),
        (DiagramType.Flowchart, "form", "flowchart LR\nA@{ icon: \"fa:fa-book\", form: ¦ }"),
        (DiagramType.Flowchart, "pos", "flowchart LR\nA@{ icon: \"fa:fa-book\", label: \"x\", pos: ¦ }"),
        (DiagramType.Flowchart, "constraint", "flowchart LR\nA@{ img: \"https://a.test/x.png\", w: 60, h: 90, constraint: ¦ }"),
        (DiagramType.Flowchart, "animate", "flowchart LR\nA e1@--> B\ne1@{ animate: ¦ }"),
        (DiagramType.Flowchart, "animation", "flowchart LR\nA e1@--> B\ne1@{ animation: ¦ }"),
        (DiagramType.Flowchart, "curve", "flowchart LR\nA e1@--> B\nA --> C --> B\ne1@{ curve: ¦ }"),
        (DiagramType.Agentflow, "agentflow", "agentflow ¦\nA --> B"),
        (DiagramType.Agentflow, "agentflow-beta", "agentflow-beta ¦\nA --> B"),
        (DiagramType.Agentflow, "direction", "agentflow-beta\nflow s\ndirection ¦\nA --> B\nend"),
        (DiagramType.Agentflow, "shape", "agentflow-beta\nA@{ shape: ¦ }"),
        (DiagramType.Architecture, "icon", "architecture-beta\nservice a(¦)[A]"),
        (DiagramType.ClassDiagram, "direction", "classDiagram\ndirection ¦\nA --> B"),
        (DiagramType.EntityDiagram, "direction", "erDiagram\ndirection ¦\nA ||--o{ B : has"),
        (DiagramType.Requirements, "direction", "requirementDiagram\ndirection ¦\nrequirement a {\nid: 1\n}\nelement b {\ntype: x\n}\nb - satisfies -> a"),
        (DiagramType.Requirements, "risk", "requirementDiagram\nrequirement a {\nrisk: ¦\n}"),
        (DiagramType.Requirements, "verifyMethod", "requirementDiagram\nrequirement a {\nverifymethod: ¦\n}"),
        (DiagramType.StateDiagram, "direction", "stateDiagram-v2\ndirection ¦\nA --> B"),
        (DiagramType.UseCase, "direction", "usecase\ndirection ¦\nactor A\nusecase B\nA --> B"),
        (DiagramType.Timeline, "timeline", "timeline ¦\n2020 : a\n2021 : b"),
        (DiagramType.XyChart, "xychart", "xychart ¦\nbar [1, 2]"),
        (DiagramType.XyChart, "xychart-beta", "xychart-beta ¦\nbar [1, 2]"),
        (DiagramType.Gantt, "weekday", "gantt\ndateFormat YYYY-MM-DD\ntickInterval 1week\nweekday ¦\nA : 2026-01-01, 40d"),
        (DiagramType.Gantt, "weekend", "gantt\ndateFormat YYYY-MM-DD\nexcludes weekends\nweekend ¦\nA : 2026-01-01, 10d"),
        (DiagramType.Gantt, "excludes", "gantt\ndateFormat YYYY-MM-DD\nexcludes ¦\nA : 2026-01-01, 10d"),
        (DiagramType.Gantt, "todayMarker", "gantt\ndateFormat YYYY-MM-DD\ntodayMarker ¦\nA : 2026-01-01, 10d"),
        (DiagramType.GitGraph, "gitGraph", "gitGraph ¦\ncommit\nbranch b\ncommit"),
        (DiagramType.GitGraph, "type", "gitGraph\ncommit type: ¦"),
        (DiagramType.Kanban, "priority", "kanban\nA\n  b@{ priority: ¦ }"),
        (DiagramType.PieChart, "pie", "pie ¦\n\"a\" : 1"),
        (DiagramType.Radar, "graticule", "radar-beta\naxis a, b, c\ncurve x{1, 2, 3}\ngraticule ¦"),
        (DiagramType.Radar, "showLegend", "radar-beta\naxis a, b, c\ncurve x{1, 2, 3}\nshowLegend ¦"),
    ];

    /// <summary>The remarks on a source, and its drawing when there are none.</summary>
    private static (int Remarks, string Svg) Read(MermaidParserContext reader, string source, string value) {
        source = source.Replace("¦", value, StringComparison.Ordinal);
        MermaidDocument read = reader.ParseReused(source);
        _ = OrNull.Arrange(read);
        return read.Diagnostics.Length > 0 ? (read.Diagnostics.Length, "") : (0, MermaidDiagram.ToSvg(source, layout: new() { IdPrefix = "x", IncludeSource = false }));
    }

    /// <summary>Whether the parser takes a word better than one that is surely wrong.</summary>
    private static bool Takes((int Remarks, string Svg) read, (int Remarks, string Svg) wrong) => read.Remarks < wrong.Remarks || (wrong.Remarks == 0 && read != wrong);

    [Fact]
    public void GetValues_EachIsReadByItsParser() {
        var wrong = new List<string>();
        using var reader = new MermaidParserContext();
        foreach ((DiagramType type, string word, string source) in s_places) {
            (int, string) other = Read(reader, source, "zzz");
            Assert.NotEmpty(MermaidNames.GetValues(type, word));
            foreach (string value in MermaidNames.GetValues(type, word)) {
                // A timeline goes from left to right whatever stands there, so that word cannot be told from a wrong one.
                if ((word, value) is not ("timeline", "LR") && !Takes(Read(reader, source, value), other))
                    wrong.Add($"{type}: {word} {value}");
            }
        }
        Assert.Equal("", string.Join('\n', wrong));
    }

    /// <summary>The words of all lists are tried in each place where a wrong one gives a remark.</summary>
    [Fact]
    public void GetValues_NoneThatItsParserReadsIsMissing() {
        var missing = new List<string>();
        using var reader = new MermaidParserContext();
        string[] all = [.. s_places.SelectMany(place => MermaidNames.GetValues(place.Type, place.Word)).Distinct()];
        foreach ((DiagramType type, string word, string source) in s_places) {
            (int Remarks, string) other = Read(reader, source, "zzz");
            if (other.Remarks == 0)
                continue;
            foreach (string value in all.Except(MermaidNames.GetValues(type, word), StringComparer.OrdinalIgnoreCase)) {
                // Those that are read there and that nobody should be offered: a statement behind the header, the colon of a Git graph, and `false`, which unsets.
                if (value != "false" && (word, value) is not ("gitGraph", "title") && !(word == "direction" && value.EndsWith(':')) && Takes(Read(reader, source, value), other))
                    missing.Add($"{type}: {word} {value}");
            }
        }
        Assert.True(missing.Count == 0, string.Join('\n', missing));
    }

    /// <summary>A new list in a parser gets a place above, and a header whose parser reads a direction gets a list.</summary>
    [Fact]
    public void GetValues_EveryListIsTried() {
        var places = s_places.Select(place => (place.Type, place.Word)).ToHashSet();
        foreach (IDiagramParser parser in MermaidPipeline.Default.Parsers) {
            foreach ((string word, _) in parser.Values)
                Assert.True(places.Contains((parser.Type, word)), $"{parser.Type}: {word}");
        }
        using var reader = new MermaidParserContext();
        foreach (string header in MermaidNames.Headers) {
            DiagramType type = reader.ParseReused(header).Type!.Value;
            if (MermaidNames.GetValues(type, header).Count == 0 && Read(reader, header + " ¦", "zzz") is { Remarks: > 0 } other)
                Assert.False(Takes(Read(reader, header + " ¦", "LR"), other), header);
        }
    }

    /// <summary>Each name of <c>@{ … }</c> changes the drawing where it belongs, which an unknown one does nowhere.</summary>
    [Theory]
    [InlineData(DiagramType.Flowchart, "flowchart LR\nclassDef zz fill:red\nA e1@--> B\nA --> C --> B\n", "A@{ ¦ }", "e1@{ ¦ }", "A@{ icon: \"fa:fa-book\", label: \"x\", ¦ }", "A@{ img: \"https://a.test/x.png\", w: 60, h: 90, label: \"x\", ¦ }")]
    [InlineData(DiagramType.Agentflow, "agentflow-beta\nA --> B\n", "A@{ ¦ }")]
    [InlineData(DiagramType.Kanban, "kanban\nc\n  ", "t@{ ¦ }")]
    public void GetProperties_EachChangesTheDrawing(DiagramType type, string start, params string[] places) {
        var wrong = new List<string>();
        foreach (string property in MermaidNames.GetProperties(type)) {
            string value = property switch {
                "shape" => "hex",
                "form" => "circle",
                "pos" => "t",
                "w" or "h" => "150",
                "constraint" => "on",
                "animate" => "true",
                "animation" => "fast",
                "curve" => "step",
                "icon" => "\"fa:fa-book\"",
                "img" => "\"https://a.test/x.png\"",
                "priority" => "High",
                "style" => "\"fill:red\"",
                _ => "zz",
            };
            string Draw(string place, string name) {
                return MermaidDiagram.ToSvg(start + place.Replace("¦", $"{name}: {value}", StringComparison.Ordinal), layout: new() { IdPrefix = "x", IncludeSource = false });
            }

            if (Array.TrueForAll(places, place => Draw(place, property) == Draw(place, "zzz")))
                wrong.Add(property);
        }
        Assert.Equal("", string.Join(' ', wrong));
    }

    /// <summary>No layout is offered that a drawing would only warn of, and the default is the type's own.</summary>
    [Theory]
    [InlineData(DiagramType.Flowchart, "layered", "layered tidy-tree grid compass swimlane dagre")]
    [InlineData(DiagramType.Mindmap, "tree", "layered tidy-tree grid compass swimlane tree dagre")]
    [InlineData(DiagramType.Architecture, "compass", "layered tidy-tree grid compass swimlane dagre")]
    [InlineData(DiagramType.EventModeling, null, "swimlane")]
    [InlineData(DiagramType.PieChart, null, "")]
    public void GetSettings_HasTheLayoutsOfTheType(DiagramType type, string? usual, string layouts) {
        IReadOnlyList<MermaidSetting> settings = MermaidNames.GetSettings(type);
        MermaidSetting? layout = settings.FirstOrDefault(static setting => setting.Key == "layout");
        Assert.Equal((usual, layouts), (layout?.Default, string.Join(' ', layout?.Values ?? [])));
        Assert.DoesNotContain(settings, static setting => setting.Key == "look");
    }
}
