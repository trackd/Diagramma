using System.Text.RegularExpressions;
using Diagramma.Imaging;

namespace Diagramma.Tests.Guide;

/// <summary>The table of docs/guide/diagram-types.md, against the library's parsers and the support matrix.</summary>
public sealed partial class DiagramTypesPageTests {
    /// <summary>Each type's row in the support matrix, and what stands below its first line in a small diagram.</summary>
    private static readonly Dictionary<string, (string Matrix, string Body)> s_types = new() {
        ["Flowchart"] = ("flowchart", "A --> B"),
        ["Sequence"] = ("sequence", "A->>B: hi"),
        ["Class"] = ("class", "class A"),
        ["State"] = ("state", "a --> b"),
        ["Entity relationship"] = ("er", "A ||--o{ B : has"),
        ["Gantt"] = ("gantt", "dateFormat YYYY-MM-DD\nTask : a, 2026-01-05, 3d"),
        ["Pie"] = ("pie", "\"a\" : 1\n\"b\" : 2"),
        ["XY chart"] = ("xychart", "x-axis [a, b]\nbar [1, 2]"),
        ["Quadrant chart"] = ("quadrant", "A: [0.3, 0.6]"),
        ["Radar chart"] = ("radar", "axis a, b, c\ncurve x{1, 2, 3}"),
        ["Sankey"] = ("sankey", "a,b,10"),
        ["Treemap"] = ("treemap", "\"a\"\n  \"b\": 5"),
        ["Timeline"] = ("timeline", "2025 : a\n2026 : b"),
        ["User journey"] = ("journey", "section s\nEat: 5: Me"),
        ["Kanban"] = ("kanban", "  todo[Todo]\n    a[Write]"),
        ["Mindmap"] = ("mindmap", "  root\n    a"),
        ["Git graph"] = ("gitgraph", "commit\ncommit"),
        ["Requirement"] = ("requirement", "requirement a {\nid: 1\n}"),
        ["Architecture"] = ("architecture", "service a(server)[A]"),
        ["Block"] = ("block", "a b"),
        ["C4"] = ("c4", "Person(a, \"A\")"),
        ["Packet"] = ("packet", "0-7: \"a\""),
        ["Info"] = ("info", ""),
        ["Agent flow"] = ("agentflow", "a --> b"),
        ["Cynefin"] = ("cynefin", "clear\n  \"a\""),
        ["Event modeling"] = ("eventmodeling", "tf 01 ui Cart"),
        ["Ishikawa (fishbone)"] = ("ishikawa", "  late\n    people"),
        ["JSON and YAML"] = ("json", "{\"a\": 1}"),
        ["Railroad"] = ("railroad", ""),
        ["Swimlane"] = ("flowchart-lanes", "subgraph a\nA --> B\nend"),
        ["Tree view"] = ("treeview", "  \"a\"\n    \"b\""),
        ["Use case"] = ("usecase", "actor A\nA --> b"),
        ["Venn"] = ("venn", "set a\nset b"),
        ["Wardley map"] = ("wardley", "component a [0.5, 0.5]"),
        ["ZenUML"] = ("zenuml", "A->B: hi"),
    };

    /// <summary>What stands below a first line whose type has another grammar for it.</summary>
    private static readonly Dictionary<string, string> s_bodies = new() {
        ["c4-beta"] = "person a \"A\"",
        ["yaml"] = "a: 1",
        ["yaml-beta"] = "a: 1",
        ["railroad-beta"] = "a = terminal(\"b\") ;",
        ["railroad-ebnf-beta"] = "a = \"b\" ;",
        ["railroad-abnf-beta"] = "a = \"b\" ;",
        ["railroad-peg-beta"] = "a <- \"b\" ;",
    };

    [GeneratedRegex(@"^\| (?<type>[^|]+?) \| (?<lines>`[^|]+`) \| (?<state>[^|]+?) \|$", RegexOptions.Multiline)]
    private static partial Regex Row();

    [GeneratedRegex(@"^\| (?<id>[a-z0-9-]+) \| (?<tier>[AB]) \| \d+ \| \d+ / (?<parser>\d+) / (?<unparsed>\d+) / \d+ \| \d+ / (?<pixels>\d+) / (?<undrawn>\d+) / ", RegexOptions.Multiline)]
    private static partial Regex MatrixRow();

    private static List<(string Type, string[] Lines, string State)> Rows() => [.. Row().Matches(GuidePageTests.Page("diagram-types.md"))
        .Select(static row => (row.Groups["type"].Value, row.Groups["lines"].Value.Split(", ").Select(static line => line.Trim('`')).ToArray(), row.Groups["state"].Value))];

    [Fact]
    public void EveryTypeOfTheLibrary_IsInTheTable() {
        List<string> lines = [.. Rows().SelectMany(static row => row.Lines)];
        Assert.Equal(s_types.Keys.Order(), Rows().Select(static row => row.Type).Order());
        foreach (IDiagramParser parser in MermaidPipeline.Default.Parsers)
            Assert.True(lines.Exists(line => parser.CanParse(line)), $"No first line on the page is one of {parser.GetType().Name}'s");
    }

    [Fact]
    public void EveryFirstLine_IsDrawnAsAPictureAndAsText() {
        foreach ((string type, string[] lines, _) in Rows()) {
            foreach (string line in lines) {
                string source = $"{line}\n{s_bodies.GetValueOrDefault(line, s_types[type].Body)}\n";
                Assert.True(MermaidDiagram.TryArrangeText(source, out TextScene? scene), $"{line}: no text");
                Assert.NotEmpty(scene!.ToText(CellCharset.Unicode));
                PixelScene? picture = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
                Assert.True(picture is not null, $"{line}: no picture");
                Assert.StartsWith("<svg", new ImageRenderer().RenderSvg(picture));
            }
        }
    }

    /// <summary>Preview is the matrix's tier B, and a type with a feature that is partly there or missing has gaps, explained below the table.</summary>
    [Fact]
    public void EveryState_IsTheSupportMatrixs() {
        string page = GuidePageTests.Page("diagram-types.md");
        var matrix = MatrixRow().Matches(GuidePageTests.Read(Path.Combine(GuidePageTests.Folder, "..", "internal", "support-matrix.md"))).ToDictionary(static row => row.Groups["id"].Value);
        foreach ((string type, _, string state) in Rows()) {
            Match row = matrix[s_types[type].Matrix];
            bool gaps = new[] { "parser", "unparsed", "pixels", "undrawn" }.Any(stage => row.Groups[stage].Value != "0");
            bool preview = row.Groups["tier"].Value == "B";
            Assert.Equal((type, (preview, gaps) switch { (true, true) => "preview, small gaps", (true, false) => "preview", (false, true) => "small gaps", _ => "complete" }), (type, state));
            Assert.Equal(gaps, page.Contains($"- **{type}:** ", StringComparison.Ordinal) && page.IndexOf($"- **{type}:** ", StringComparison.Ordinal) < page.IndexOf("## What differs", StringComparison.Ordinal));
        }
    }

    /// <summary>What the page says of math and the hand-drawn look: drawn, with a warning.</summary>
    [Theory]
    [InlineData("flowchart LR\nA[\"$$x^2$$\"]", DiagnosticCode.MathNotRendered)]
    [InlineData("---\nconfig:\n  look: handDrawn\n---\nflowchart LR\nA --> B", DiagnosticCode.LookRemoved)]
    public void WhatIsNotSupported_IsDrawnWithAWarning(string source, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.Contains(document.Diagnostics.ToArray(), found => found.Code == code && found.Severity == DiagnosticSeverity.Warning);
    }
}
