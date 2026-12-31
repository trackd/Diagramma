using System.Globalization;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Themes;

public sealed class ScopedDiagramThemeTests {
    public static TheoryData<string, bool> Families() {
        var data = new TheoryData<string, bool>();
        foreach (string family in new[] { "class", "er", "swimlane", "requirement", "usecase" }) {
            foreach (bool modern in new[] { false, true })
                data.Add(family, modern);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Families))]
    public void ScopedTheme_OverridesTheRootAndHonorsTheHostOptOut(string family, bool modern) {
        string source = "%%{init:{\"theme\":\"forest\",\"" + family + "\":{\"theme\":\"dark\"}}}%%\n" + Body(family);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Arrange(document, modern);
        Assert.Equal(modern ? DiagramTheme.Dark.Background : DiagramTheme.ClassicDark.Background, scene.Theme!.Background);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
        DiagramTheme host = modern ? DiagramTheme.Default : DiagramTheme.Classic;
        PixelScene ignored = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { Theme = host }));
        Assert.Equal(host.Background, ignored.Theme!.Background);
        Assert.Equal(scene.Parts.Select(part => (part.Kind, part.Id, part.Text)), ignored.Parts.Select(part => (part.Kind, part.Id, part.Text)));
    }

    [Fact]
    public void SwimlaneTheme_OverridesSharedFlowchartThemeWithoutLeakingToOrdinaryFlowcharts() {
        const string prefix = "%%{init:{\"theme\":\"neutral\",\"flowchart\":{\"theme\":\"forest\"},\"swimlane\":{\"theme\":\"dark\"}}}%%\n";
        using var context = new MermaidParserContext();
        Assert.Equal(DiagramTheme.Dark.Background, Arrange(context.ParseReused(prefix + Body("swimlane")), true).Theme!.Background);
        Assert.Equal(DiagramTheme.Forest.Background, Arrange(context.ParseReused(prefix + "flowchart LR\nA --> B"), true).Theme!.Background);
        Assert.Equal(DiagramTheme.Neutral.Background, Arrange(context.ParseReused(prefix + Body("class")), true).Theme!.Background);
    }

    [Fact]
    public void NullScopedTheme_PreservesTheEarlierFrontMatterValue() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("---\nconfig:\n  class:\n    theme: dark\n---\n%%{init:{\"theme\":\"forest\",\"class\":{\"theme\":null}}}%%\nclassDiagram\nclass A");
        Assert.Equal(DiagramTheme.Dark.Background, Arrange(document, true).Theme!.Background);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void UnknownScopedTheme_WarnsOnceAtItsValueAndKeepsTheDiagramDrawable() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"class\":{\"theme\":\"unknown-theme\"}}}%%\nclassDiagram\nclass A");
        for (int retry = 0; retry < 2; retry++) {
            Arrange(document, true);
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            Assert.Contains("unknown-theme", document.Text(warning.Span).ToString(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void DarkUsecaseTheme_UsesDarkSurfacesAndReadableNodeText() {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context.ParseReused("%%{init:{\"usecase\":{\"theme\":\"dark\"}}}%%\n" + Body("usecase")), true);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        string fill = "#" + scene.Theme!.NodeFill.Rgb.ToString("x6", CultureInfo.InvariantCulture);
        string text = "#" + scene.Theme.NodeText.Rgb.ToString("x6", CultureInfo.InvariantCulture);
        string slotFill = "#" + scene.Theme.SlotStyle(1).Fill.Rgb.ToString("x6", CultureInfo.InvariantCulture);
        Assert.Contains(svg.Descendants(), element => (string?)element.Attribute("fill") == fill || (string?)element.Attribute("fill") == slotFill);
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Read" && (string?)element.Attribute("fill") == text);
        Assert.DoesNotContain(svg.Descendants(), element => (string?)element.Attribute("fill") == "#f0fdfa");
    }

    // Mermaid 13's resolveAppearance (core/src/config/resolve.ts) lifts a section's string `theme` onto the top level for
    // every diagram type, so `pie: {theme: dark}` draws as `theme: dark` does (each renders differently in 13.0.0).
    public static TheoryData<string, string> SectionBodies() => new() {
        { "gantt", "gantt\ndateFormat YYYY-MM-DD\nsection S\nA :a1, 2024-01-01, 3d" },
        { "journey", "journey\nsection S\nA: 5: Me" },
        { "timeline", "timeline\nsection S\n2020 : a" },
        { "pie", "pie\n\"a\": 1\n\"b\": 2" },
        { "quadrantChart", "quadrantChart\nx-axis L --> H\ny-axis L --> H\nP: [0.3, 0.6]" },
        { "architecture", "architecture-beta\nservice a(server)[A]\nservice b(database)[B]\na:R --> L:b" },
        { "mindmap", "mindmap\nroot\n  a" },
        { "ishikawa", "ishikawa\nProblem\n  Cause" },
        { "treemap", "treemap-beta\n\"A\"\n  \"a1\": 10\n\"B\": 5" },
        { "kanban", "kanban\ncol\n  a[Task]" },
        { "gitGraph", "gitGraph\ncommit\nbranch dev\ncommit" },
        { "c4", "C4Context\nPerson(p, \"P\")\nSystem(s, \"S\")\nRel(p, s, \"uses\")" },
        { "c4beta", "c4-beta\nperson p \"Read\"\nsoftwareSystem s \"Save\"\np --> s : \"Use\"" },
        { "packet", "packet\n0-7: \"a\"\n8-15: \"b\"" },
        { "block", "block\ncolumns 2\na b" },
        { "eventmodeling", "eventmodeling\ntf 01 cmd Start\ntf 02 evt Started ->> 01" },
        { "radar", "radar-beta\naxis a, b, c\ncurve x{1, 2, 3}" },
        { "wardley-beta", "wardley-beta\ncomponent A [0.5, 0.5]\ncomponent B [0.3, 0.7]\nA -> B" },
        { "cynefin", "cynefin-beta\nclear \"Routine\"" },
        { "railroad", "railroad-beta\nlist = sequence(terminal(\"[\"), nonterminal(\"item\"));" },
    };

    [Theory]
    [MemberData(nameof(SectionBodies))]
    public void SectionTheme_DrawsAsTheTopLevelTheme(string section, string body) {
        string scoped = Svg("%%{init:{\"theme\":\"forest\",\"" + section + "\":{\"theme\":\"dark\"}}}%%\n" + body, out Diagnostic[] diagnostics);
        Assert.Empty(diagnostics);
        Assert.Equal(Svg("%%{init:{\"theme\":\"dark\"}}%%\n" + body, out _), scoped);
        Assert.NotEqual(Svg(body, out _), scoped);
        // Only a string counts: a number leaves the top-level theme.
        Assert.Equal(Svg("%%{init:{\"theme\":\"forest\"}}%%\n" + body, out _), Svg("---\nconfig:\n  theme: forest\n  " + section + ":\n    theme: null\n---\n" + body, out _));
    }

    [Fact]
    public void C4BetaTheme_ChainsThroughTheC4Section() {
        const string body = "c4-beta\nperson p \"Read\"\nsoftwareSystem s \"Save\"\np --> s : \"Use\"";
        string dark = Svg("%%{init:{\"theme\":\"dark\"}}%%\n" + body, out _);
        Assert.Equal(dark, Svg("%%{init:{\"c4\":{\"theme\":\"dark\"}}}%%\n" + body, out _));
        Assert.Equal(dark, Svg("%%{init:{\"c4\":{\"theme\":\"forest\"},\"c4beta\":{\"theme\":\"dark\"}}}%%\n" + body, out _));
        const string context = "C4Context\nPerson(p, \"P\")";
        Assert.Equal(Svg(context, out _), Svg("%%{init:{\"c4beta\":{\"theme\":\"dark\"}}}%%\n" + context, out _));
    }

    private static string Svg(string source, out Diagnostic[] diagnostics) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string svg = FlatSvg.EncodeToString(Arrange(document, true), new RasterOptions());
        diagnostics = document.GetDiagnostics();
        return svg;
    }

    private static string Body(string family) => family switch {
        "class" => "classDiagram\nA --> B",
        "er" => "erDiagram\nA ||--|| B : Contains",
        "swimlane" => "swimlane-beta LR\nsubgraph Work\nA --> B\nend",
        "usecase" => "usecase-beta\nactor Reader\nA(\"Read\")\nReader --> A",
        _ => "requirementDiagram\nrequirement reliable {\nid: 1\ntext: Reliable output\nrisk: high\nverifymethod: test\n}",
    };
    private static PixelScene Arrange(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(
        OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
}
