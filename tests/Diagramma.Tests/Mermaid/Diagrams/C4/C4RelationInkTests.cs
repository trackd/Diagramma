namespace Diagramma.Tests.Mermaid.Diagrams.C4;

/// <summary>
/// Mermaid 13 paints a C4 relation from its theme table (diagram-c4 theme/table.ts:139-147), in legacy C4 as in c4-beta: the
/// line <c>c4RelationColor</c> (the page's text), the tag <c>c4EdgeLabelBackground</c> with an ink picked by contrast, and the
/// arrowheads the page's text whatever the line's colour (render/paint.ts:286-296, beta/paint.ts:211-218).
/// </summary>
public sealed class C4RelationInkTests {
    private const string Legacy = "C4Context\nSystem(a, \"A\")\nSystem(b, \"B\")\nRel(a, b, \"Uses\")";
    private const string Beta = "c4-beta\nlegend off\ncontainer a \"A\"\ncontainer b \"B\"\na --> b : \"Uses\"";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Legacy_ArrowheadsTakeThePageText(bool dark) {
        DiagramTheme theme = dark ? DiagramTheme.Dark : DiagramTheme.Default;
        PixelSceneBuilder drawing = Draw(Legacy, theme, out PixelGraph graph);
        Assert.Equal(theme.Text, Assert.Single(graph.Lines).Stroke);
        Assert.All(Heads(drawing), head => Assert.Equal(theme.Text, head.Ink.Rgb));
    }

    [Fact]
    public void Legacy_AuthoredLineColorLeavesTheArrowheadsThePageText() {
        DiagramTheme theme = DiagramTheme.Default;
        PixelSceneBuilder drawing = Draw(Legacy + "\nUpdateRelStyle(a, b, $lineColor=\"#abcdef\")", theme, out PixelGraph graph);
        Assert.Equal(0xabcdef, Assert.Single(graph.Lines).Stroke);
        Assert.Contains(drawing.Commands, command => command.Kind == PixelCommandKind.StrokeBezier && command.Ink.Rgb == 0xabcdef);
        Assert.All(Heads(drawing), head => Assert.Equal(theme.Text, head.Ink.Rgb));
    }

    [Fact]
    public void Legacy_ThemeVariablesPaintTheLineAndTheTag() {
        DiagramTheme theme = DiagramTheme.Default;
        const string init = "%%{init: {'themeVariables': {'c4RelationColor': '#aa2200', 'c4EdgeLabelBackground': '#102030'}}}%%\n";
        PixelSceneBuilder drawing = Draw(init + Legacy, theme, out PixelGraph graph);
        Assert.Equal(0xaa2200, Assert.Single(graph.Lines).Stroke);
        Assert.All(Heads(drawing), head => Assert.Equal(theme.Text, head.Ink.Rgb));
        Assert.Contains(drawing.Commands, command => command.Kind == PixelCommandKind.FillRectangle && command.Radius == 6 && command.Ink.Rgb == 0x102030);
        // The page's dark text does not read on the dark tag, so the label is inked white.
        Assert.Equal(0xffffff, Assert.Single(drawing.Labels, label => label.Value == "Uses").Color);
    }

    [Fact]
    public void Beta_RelationColorPaintsOnlyTheLine() {
        DiagramTheme theme = DiagramTheme.Default;
        PixelSceneBuilder drawing = Draw("%%{init: {'themeVariables': {'c4RelationColor': '#aa2200'}}}%%\n" + Beta, theme, out PixelGraph graph);
        Assert.Equal(0xaa2200, Assert.Single(graph.Lines).Stroke);
        Assert.All(Heads(drawing), head => Assert.Equal(theme.Text, head.Ink.Rgb));
    }

    [Fact]
    public void Beta_StyleStrokePaintsTheLineAndTheArrowheads() {
        PixelSceneBuilder drawing = Draw(Beta + " :::wire\nstyle wire stroke:#aa2200", DiagramTheme.Default, out PixelGraph graph);
        Assert.Equal(0xaa2200, Assert.Single(graph.Lines).Stroke);
        Assert.All(Heads(drawing), head => Assert.Equal(0xaa2200, head.Ink.Rgb));
    }

    private static PixelCommand[] Heads(PixelSceneBuilder drawing) {
        PixelCommand[] heads = drawing.Commands.Where(command => command.Kind == PixelCommandKind.FillPolygon).ToArray();
        Assert.NotEmpty(heads);
        return heads;
    }

    private static PixelSceneBuilder Draw(string source, DiagramTheme theme, out PixelGraph graph) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        var options = new PixelLayoutOptions { DefaultTheme = theme };
        graph = Assert.IsType<PixelGraph>(source.Contains("c4-beta", StringComparison.Ordinal)
            ? C4BetaLayout.Arrange(document, options, ref caption)
            : C4Layout.Arrange(document, options, ref caption));
        Assert.False(document.HasErrors);
        var drawing = new PixelSceneBuilder();
        graph.Draw(drawing, null, useEdgeLabelFill: true);
        return drawing;
    }
}
