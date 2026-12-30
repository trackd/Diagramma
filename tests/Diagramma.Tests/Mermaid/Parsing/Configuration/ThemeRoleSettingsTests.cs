using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Parsing.Configuration;

/// <summary>Theme variables and themes whose colours or sizes reach one part of a type, as Mermaid 13.0.0 draws them.</summary>
public sealed class ThemeRoleSettingsTests {
    private const string Flow = "flowchart LR\nA --> B\nB --> C\nlinkStyle 1 stroke:#00ff00\n";
    private const string Gantt = "gantt\ndateFormat YYYY-MM-DD\nsection One\nDesign :done, a, 2024-01-01, 5d\nCode :active, b, after a, 10d\n";

    private static string Svg(string body, string config) => Draw($"---\nconfig: {config}\n---\n{body}");

    private static string Draw(string source) =>
        SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions());

    private static int Count(string svg, string part) => svg.AsSpan().Count(part);

    /// <summary>A head takes arrowheadColor, but not where its line has a stroke of its own (diagram-flowchart render/render.ts).</summary>
    [Fact]
    public void ArrowheadColor_FillsTheHeadsOfPlainFlowchartLines() {
        string svg = Svg(Flow, """{"themeVariables":{"arrowheadColor":"#ff9966"}}""");
        Assert.Equal(1, Count(svg, "fill=\"#ff9966\""));
        Assert.Equal(0, Count(svg, "stroke=\"#ff9966\""));
        Assert.Equal(1, Count(svg, "fill=\"#00ff00\""));
    }

    [Theory]
    [InlineData("swimlane-beta LR\nsubgraph L1\n  A\nend\nsubgraph L2\n  B\nend\nA --> B\n")]
    [InlineData("block\ncolumns 3\na space b\na --> b\n")]
    [InlineData("stateDiagram-v2\nIdle --> Work\n")]
    public void ArrowheadColor_FillsTheHead(string body) {
        string svg = Svg(body, """{"themeVariables":{"arrowheadColor":"#ff9966"}}""");
        Assert.Equal(1, Count(svg, "fill=\"#ff9966\""));
        Assert.Equal(0, Count(svg, "stroke=\"#ff9966\""));
    }

    /// <summary>transitionColor draws the line and arrowheadColor the head, each its own.</summary>
    [Fact]
    public void ArrowheadColor_BesideTransitionColor() {
        string svg = Svg("stateDiagram-v2\nIdle --> Work\n", """{"themeVariables":{"arrowheadColor":"#ff9966","transitionColor":"#00ff00"}}""");
        Assert.Equal(1, Count(svg, "fill=\"#ff9966\""));
        Assert.Contains("stroke=\"#00ff00\"", svg);
    }

    /// <summary>The first and third bands are the page with half of the box border mixed in (diagram-gantt theme/table.ts, indigo).</summary>
    [Fact]
    public void PrimaryBorderColor_TintsTheGanttBands() =>
        Assert.Contains("fill=\"#ffccb2\" fill-opacity=\"0.2\"", Svg(Gantt, """{"themeVariables":{"primaryBorderColor":"#ff9966"}}"""));

    [Fact]
    public void SectionBkgColor_WinsOverPrimaryBorderColor() =>
        Assert.Contains("fill=\"#00ff00\" fill-opacity=\"0.2\"", Svg(Gantt, """{"themeVariables":{"primaryBorderColor":"#ff9966","sectionBkgColor":"#00ff00"}}"""));

    [Fact]
    public void NeutralTheme_FillsADoneBarLightGrey() => Assert.Contains("fill=\"#d3d3d3\"", Svg(Gantt, """{"theme":"neutral"}"""));

    [Fact]
    public void DarkTheme_OutlinesAnActiveBarInThePrimaryColour() => Assert.Contains("stroke=\"#1f2020\"", Svg(Gantt, """{"theme":"dark"}"""));

    /// <summary>A composite's title band is the theme's own box fill, whatever mainBkg the author sets (diagram-state theme/table.ts).</summary>
    [Fact]
    public void MainBkg_LeavesACompositesTitleBand() {
        string svg = Svg("stateDiagram-v2\nstate Work {\n  Run\n}\n", """{"themeVariables":{"mainBkg":"#ff9966"}}""");
        Assert.Contains("fill=\"#f0f1fe\"", svg);
        Assert.Contains("fill=\"#ff9966\"", svg);
    }

    /// <summary>A palette with an entry that is no colour is dropped whole, with a warning; an empty one without.</summary>
    [Theory]
    [InlineData("[\"nope\",\"#0a0\"]", 1)]
    [InlineData("\"nope\"", 1)]
    [InlineData("[]", 0)]
    [InlineData("\"\"", 0)]
    public void XyPalette_WithoutColours_LeavesTheThemesOwn(string palette, int warnings) {
        const string Body = "xychart\nx-axis [a, b]\nbar [1, 2]\nline [2, 1]\n";
        string config = $$$"""{"themeVariables":{"xyChartPlotColorPalette":{{{palette}}}}}""";
        Assert.Equal(Draw(Body), Svg(Body, config));
        using var context = new MermaidParserContext();
        int dropped = 0;
        MermaidDocument document = context.Parse($"---\nconfig: {config}\n---\n{Body}");
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        foreach (Diagnostic item in document.Diagnostics)
            dropped += item.Code == DiagnosticCode.ThemeVariableDropped ? 1 : 0;
        Assert.Equal(warnings, dropped);
    }

    /// <summary>Untinted nodes are filled in the scale and labelled in the text colour.</summary>
    [Fact]
    public void UntintedMindmap_KeepsTheThemesInk() =>
        Assert.DoesNotContain("fill=\"#000000\"", Svg("mindmap\nroot\n  One\n  Two\n", """{"themeVariables":{"mindmapTintedNodes":false}}"""));

    /// <summary>A row is the face's ascent and descent and the padding: 19.2 and 10 px in Recursive, the redux themes' face.</summary>
    [Fact]
    public void ReduxTreeView_RowsAreAsHighAsItsFace() =>
        Assert.Contains(" y=\"43.8\"", Svg("treeView-beta\n\"root\"\n  \"src\"\n", """{"theme":"redux"}"""));

    /// <summary>Courier New's lines are 1.133 em apart (core/src/text/table.ts).</summary>
    [Fact]
    public void MonospaceLines_AreAsHighAsCourierNews() =>
        Assert.Equal(18.128f, new Diagramma.Text.LabelFont { Size = 16, Kind = Diagramma.Text.LabelFontKind.Monospace }.LineHeight, 3);
}
