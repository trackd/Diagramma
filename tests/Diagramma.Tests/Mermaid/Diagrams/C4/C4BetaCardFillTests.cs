using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

/// <summary>Mermaid 13's c4-beta cards and frames (packages/diagram-c4/src/beta/paint.ts, render/render.ts).</summary>
public sealed class C4BetaCardFillTests {
    private const string Source = "c4-beta deployment\nlegend off\ndeploymentNode n \"Server\" \"\" \"Linux\" {\n  container api \"API\"\n}\n" +
        "softwareSystem s \"Shop\" {\n  container web \"Web\"\n}\nperson p \"Payer\"\np --> web : \"Uses\"\n";

    private static PixelGraph Arrange(string source, DiagramTheme theme) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        string? title = null;
        return Assert.IsType<PixelGraph>(C4BetaLowering.Arrange(document, new PixelLayoutOptions { Theme = theme }, ref title));
    }

    [Theory]
    [InlineData("default")]
    [InlineData("mermaid13")]
    [InlineData("mermaid13-dark")]
    public void CardsFillThePageAndBoundariesShowWhatLiesUnderThem(string name) {
        DiagramTheme theme = name switch { "default" => DiagramTheme.Classic, "mermaid13" => DiagramTheme.Mermaid13, _ => DiagramTheme.Mermaid13Dark };
        PixelGraph graph = Arrange(Source, theme);
        Assert.All(graph.Boxes, box => Assert.Equal(theme.Background, box.Fill));
        // Every c4-beta boundary is framed in 7 7 dashes, a deployment node's too.
        Assert.Equal(2, graph.Boxes.Count(box => box.IsCluster));
        Assert.All(graph.Boxes.Where(box => box.IsCluster), box => Assert.Equal((7f, 7f), box.Style.StrokeDash));
        Assert.All(graph.Boxes.Where(box => !box.IsCluster), box => Assert.Null(box.Style.StrokeDash));
    }

    [Fact]
    public void AnAuthoredBoundaryFill_ShowsUnderItsUnfilledChildBoundary() {
        PixelGraph graph = Arrange("c4-beta\nlegend off\nsoftwareSystem s \"Shop\" :::outer {\n  group g \"Team\" {\n    container web \"Web\"\n  }\n}\n" +
            "style outer fill:#fef3c7\n", DiagramTheme.Mermaid13);
        PixelGraph.Box outer = graph.Boxes.Single(box => box.Id == "s"), inner = graph.Boxes.Single(box => box.Id == "g");
        Assert.Equal(0xfef3c7, outer.Fill);
        Assert.Equal(0xfef3c7, inner.Fill);
        Assert.Equal(DiagramTheme.Mermaid13.Background, graph.Boxes.Single(box => box.Id == "web").Fill);
    }
}
