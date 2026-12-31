namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

public sealed class ArchitectureHyphenatedIdTests {
    [Theory]
    [InlineData("", "")]
    [InlineData("<", "")]
    [InlineData(">", "")]
    [InlineData("", "<")]
    [InlineData("", ">")]
    [InlineData("<", "<")]
    [InlineData("<", ">")]
    [InlineData(">", "<")]
    [InlineData(">", ">")]
    public void RepeatedHyphensInIds_DoNotBecomeTheEdgeOperator(string left, string right) {
        string operation = left + "--" + right;
        string statement = "a--b:R " + operation + " L:c--d";
        string source = "architecture-beta\nservice a--b[API]\nservice c--d[Data]\n" + statement;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        var edges = new List<ArchitectureEdge>();
        foreach (ArchitectureEdge edge in document.Descendants<ArchitectureEdge>())
            edges.Add(edge);
        ArchitectureEdge relation = Assert.Single(edges);
        Assert.Equal("a--b", relation.From.ToString());
        Assert.Equal("c--d", relation.To.ToString());
        Assert.Equal(operation, relation.Operator.ToString());
        Assert.Equal(left.Length != 0, relation.FromEnd == FlowchartArrowHead.Arrow);
        Assert.Equal(right.Length != 0, relation.ToEnd == FlowchartArrowHead.Arrow);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            ScenePart part = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
            bool reverse = left.Length != 0 && right.Length == 0;
            Assert.Equal(reverse ? "c--d" : "a--b", scene.Parts[part.From].Id);
            Assert.Equal(reverse ? "a--b" : "c--d", scene.Parts[part.To].Id);
            Assert.Equal(left.Length != 0 != (right.Length != 0), part.Directed);
            Assert.Equal(statement, document.Text(part.SourceSpan!.Value).ToString());
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("a--b", "-[read -- query]-", false)]
    [InlineData("a---b", "-->", false)]
    [InlineData("a--b", "-->", true)]
    public void LabeledAndGroupEdges_KeepCompleteIdsAndAuthoredDelimiters(string id, string operation, bool group) {
        string statement = id + (group ? "{group}" : "") + ":R " + operation + " L:c--d";
        string source = "architecture-beta\ngroup g\nservice " + id + "[API]" + (group ? " in g" : "") + "\nservice c--d[Data]\n" + statement;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        var edges = new List<ArchitectureEdge>();
        foreach (ArchitectureEdge edge in document.Descendants<ArchitectureEdge>())
            edges.Add(edge);
        ArchitectureEdge relation = Assert.Single(edges);
        Assert.Equal(id, relation.From.ToString());
        Assert.Equal("c--d", relation.To.ToString());
        Assert.Equal(group, relation.IsFromGroup);
        Assert.Equal(operation, relation.Operator.ToString());
        if (operation.Contains("query", StringComparison.Ordinal))
            Assert.Equal("read -- query", relation.Title.ToString());
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void WarmedHyphenatedEdges_KeepSourceSpansWithoutAllocatingOperatorText() {
        const string source = "architecture-beta\nservice a--b[API]\nservice c--d[Data]\na--b:R <--> L:c--d";
        using var context = new MermaidParserContext();
        for (int index = 0; index < 5; index++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
    }
}
