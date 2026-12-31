namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

public sealed class ArchitectureEdgeDirectionTests {
    [Theory]
    [InlineData("-[Flow]-", false, false, "a", "b", "Alpha – Beta: Flow")]
    [InlineData("<-[Flow]-", true, false, "b", "a", "Beta → Alpha: Flow")]
    [InlineData("-[Flow]->", false, true, "a", "b", "Alpha → Beta: Flow")]
    [InlineData("<-[Flow]->", true, true, "a", "b", "Alpha – Beta: Flow")]
    public void NavigationDirection_FollowsTheArrowWhileSyntaxRetainsAuthoredEndpointOrder(string arrow, bool fromArrow, bool toArrow,
        string from, string to, string description) {
        string edgeSource = "a:R " + arrow + " L:b";
        string source = "architecture-beta\nservice a(server)[Alpha]\nservice b(database)[Beta]\n" + edgeSource;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        foreach (ArchitectureEdge edge in document.Descendants<ArchitectureEdge>()) {
            Assert.Equal("a", edge.From.ToString());
            Assert.Equal("b", edge.To.ToString());
            Assert.Equal(fromArrow, edge.FromEnd == FlowchartArrowHead.Arrow);
            Assert.Equal(toArrow, edge.ToEnd == FlowchartArrowHead.Arrow);
            Assert.Equal(edgeSource, edge.Node.Text.ToString());
        }
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            (ScenePart Part, int Index) item = Assert.Single(scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Kind == ScenePartKind.Edge);
            Assert.Equal(from, scene.Parts[item.Part.From].Id);
            Assert.Equal(to, scene.Parts[item.Part.To].Id);
            Assert.Equal(fromArrow != toArrow, item.Part.Directed);
            Assert.Equal(edgeSource, document.Text(item.Part.SourceSpan!.Value).ToString());
            Assert.Equal(description, scene.Describe(item.Index));
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
