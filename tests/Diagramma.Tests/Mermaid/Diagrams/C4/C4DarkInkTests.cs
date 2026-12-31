using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

/// <summary>
/// C4 relations, their labels and boundaries read on the page, as Mermaid 13's C4 theme table draws them: relations the page's
/// text colour in every theme, boundaries v12's grey on a light page and the node border on a dark one, a label's text whichever
/// reads on its tag.
/// </summary>
public sealed class C4DarkInkTests {
    private const string Source = "C4Context\nSystem(a, \"A\")\nBoundary(g, \"Group\") {\nSystem(b, \"B\")\n}\nRel(a, b, \"Uses\")";

    [Fact]
    public void DarkTheme_RelationsLabelsAndBoundariesReadOnThePage() {
        DiagramTheme theme = DiagramTheme.Dark;
        var drawing = Draw(theme, out PixelGraph graph);
        var line = Assert.Single(graph.Lines);
        Assert.Equal(theme.Text, line.Stroke);
        GeometryLabel label = Assert.Single(drawing.Labels, item => item.Value == "Uses");
        Assert.True(Contrast(label.Color.Rgb, (theme.EdgeLabelBackground ?? theme.Background).Rgb) >= 4.5, $"{label.Color:x6} on {theme.EdgeLabelBackground ?? theme.Background:x6}");
        PixelCommand boundary = Assert.Single(drawing.Commands, command => command.Kind == PixelCommandKind.StrokeRectangle && command.Pattern == (7f, 7f));
        // Mermaid 13 dark is the indigo family: its boundaries take the muted #b9bbd0 (theme/table.ts INDIGO_DARK).
        Assert.Equal(0xb9bbd0, boundary.Ink.Rgb);
        Assert.Equal(0xb9bbd0, Assert.Single(drawing.Labels, item => item.Value == "Group").Color);
        Assert.True(Contrast(0xb9bbd0, theme.Background.Rgb) >= 3, $"b9bbd0 on {theme.Background}");
    }

    [Fact]
    public void LightTheme_RelationsTakeThePageTextAndBoundariesTheFamilyInk() {
        DiagramTheme theme = DiagramTheme.Default;
        var drawing = Draw(theme, out PixelGraph graph);
        Assert.Equal(theme.Text, Assert.Single(graph.Lines).Stroke);
        Assert.Equal(theme.Text, Assert.Single(drawing.Labels, item => item.Value == "Uses").Color);
        // The indigo family's boundaries are #5b5e78; the classic family keeps v12's grey (theme/table.ts).
        Assert.Equal(0x5b5e78, Assert.Single(drawing.Commands, command => command.Kind == PixelCommandKind.StrokeRectangle && command.Pattern == (7f, 7f)).Ink.Rgb);
        Assert.Equal(0x444444, Assert.Single(Draw(DiagramTheme.Classic, out _).Commands, command => command.Kind == PixelCommandKind.StrokeRectangle && command.Pattern == (7f, 7f)).Ink.Rgb);
    }

    private static PixelSceneBuilder Draw(DiagramTheme theme, out PixelGraph graph) {
        using var context = new MermaidParserContext();
        var document = context.ParseReused(Source);
        string? caption = null;
        graph = Assert.IsType<PixelGraph>(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }, ref caption));
        var drawing = new PixelSceneBuilder();
        graph.Draw(drawing, null);
        return drawing;
    }

    private static double Contrast(int first, int second) {
        double a = PixelChart.Luminance(first), b = PixelChart.Luminance(second);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }
}
