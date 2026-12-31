using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

public sealed class FlowchartMetadataConformanceTests {
    [Theory]
    [InlineData("A[\"Alpha\"]@{ row: 1, column: 1 }")]
    [InlineData("A[\"Alpha\"] @{ shape: rounded, label: \"Updated\" }")]
    public void MetadataAfterShape_KeepsPropertySource(string statement) {
        string source = "flowchart TB\n" + statement + "\nA --> B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        int properties = 0;
        foreach (FlowchartNodeProperty property in document.Descendants<FlowchartNodeProperty>()) {
            Assert.Equal(property.Key.ToString(), document.Text(property.KeySpan).ToString());
            Assert.Equal(property.Value.ToString(), document.Text(property.ValueSpan).ToString());
            properties++;
        }
        Assert.Equal(2, properties);
        for (int i = 0; i < 4; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        long allocated = Allocations.Measure(() => context.ParseReused(source));
        MermaidDocument reused = context.ParseReused(source);
        Assert.False(reused.HasErrors);
        Assert.Equal(0, allocated);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void CollapsedGroup_KeepsExternalEndpointsAndHidesInternalEdges(bool modern, bool expanded) {
        string source = "flowchart TD\nStart --> A\nsubgraph one [My Group]\nA --> B\nA --> A\nend\none --> End\none@{ view: collapsed }" +
            (expanded ? "\none@{ view: expanded }" : "");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        foreach (FlowchartSubgraph group in document.Descendants<FlowchartSubgraph>())
            Assert.Equal(!expanded, group.IsCollapsed);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 600,
        }));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Contains(scene.Parts, part => part.Id == "one" && part.Text == "My Group");
        Assert.Equal(expanded, scene.Parts.Any(part => part.Id == "A"));
        var edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(expanded ? 4 : 2, edges.Length);
        Assert.Contains(edges, edge => scene.Parts[edge.From].Id == "Start" && scene.Parts[edge.To].Id == (expanded ? "A" : "one"));
        Assert.Contains(edges, edge => scene.Parts[edge.From].Id == "one" && scene.Parts[edge.To].Id == "End");
        Assert.All(edges, edge => Assert.True(edge.SourceSpan.HasValue));
    }

    [Fact]
    public void Text_DrawsACollapsedSubgraphAsItsTitleMarkedPlus() {
        // Mermaid 13's text (flowDb.spec.ts#6, subgraph.spec.js#24): the subgraph is a box marked + holding its title, its members
        // hidden and their edges ending at the box; the text refused it (UnsupportedAttribute).
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\na --> x\nsubgraph S [Big group]\n  x --> y\nend\ny --> b\nS@{ view: collapsed }");
        string[] lines = Assert.IsType<TextScene>(OrNull.ArrangeText(document)).ToText(CellCharset.Unicode).Split('\n');
        Assert.False(document.HasErrors);
        Assert.Contains(lines, line => line.Contains("┌+──────────┐", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("│ a │─────▶│ Big group │─────▶│ b │", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains(" x ", StringComparison.Ordinal) || line.Contains(" y ", StringComparison.Ordinal));
    }
}
