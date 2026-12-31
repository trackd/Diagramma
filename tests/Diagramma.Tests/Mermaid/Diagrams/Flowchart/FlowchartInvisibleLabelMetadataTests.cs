using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

public sealed class FlowchartInvisibleLabelMetadataTests {
    [Theory]
    [InlineData(false, "\n")]
    [InlineData(true, "\n")]
    [InlineData(false, "\r\n")]
    [InlineData(true, "\r\n")]
    public void VisibleLabelsOnInvisibleLinks_RetainTheirSourceHitAndEndpoints(bool modern, string newline) {
        string source = "flowchart LR\na[Alpha] ~~~|\"Read\"| b[Beta]".Replace("\n", newline, StringComparison.Ordinal);
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
        }));
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("Read", edge.Text);
        Assert.Equal("a", scene.Parts[edge.From].Id);
        Assert.Equal("b", scene.Parts[edge.To].Id);
        Assert.False(edge.Directed);
        foreach (FlowchartEdge syntax in document.Descendants<FlowchartEdge>())
            Assert.Equal(syntax.Node.Span, edge.SourceSpan);
        int index = scene.Parts.ToList().IndexOf(edge);
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(index);
        Assert.True(bounds.Max.X > bounds.Min.X && bounds.Max.Y > bounds.Min.Y);
        Assert.Equal(index, scene.HitTest((bounds.Min + bounds.Max) / 2, 0));
        Assert.DoesNotContain(scene.PartAreas.ToArray(), area => area.Part == index && area.Line);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void UnlabeledInvisibleLinks_DoNotInventVisibleHitRegions() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("flowchart LR\na[Alpha] ~~~ b[Beta]", new PixelLayoutOptions {
            DefaultTheme = DiagramTheme.Default,
        }));
        Assert.DoesNotContain(scene.Parts, part => part.Kind == ScenePartKind.Edge);
    }
}
