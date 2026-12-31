namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

public sealed class FlowchartIdentifierTests {
    [Theory]
    [InlineData("order:api")]
    [InlineData("order::api")]
    [InlineData(":api")]
    [InlineData("::api")]
    [InlineData("api:")]
    [InlineData("api::")]
    public void ColonIdentifiers_PreserveAuthoredIdentityRangesAndLogicalEndpoints(string id) {
        string source = $"flowchart LR\n{id}[Label]\nsink[Sink]\n{id}-->sink";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        int nodes = 0;
        foreach (FlowchartNode node in document.Descendants<FlowchartNode>()) {
            nodes++;
            if (node.Id.SequenceEqual(id)) {
                Assert.Equal(source.IndexOf(id, StringComparison.Ordinal), node.IdSpan.Start);
                Assert.Equal(id, document.Text(node.IdSpan).ToString());
            }
        }
        Assert.Equal(2, nodes);
        int edges = 0;
        foreach (FlowchartEdge edge in document.Descendants<FlowchartEdge>()) {
            edges++;
            Assert.Equal(id, edge.From.Id.ToString());
            Assert.Equal("sink", edge.To.Id.ToString());
        }
        Assert.Equal(1, edges);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Id == id);
    }

    [Theory]
    [InlineData("order:api")]
    [InlineData("order::api")]
    [InlineData("plain")]
    public void TripleColon_RemainsAClassDelimiterAfterTheCompleteIdentifier(string id) {
        string source = $"flowchart LR\n{id}[Label]:::hot\nclassDef hot fill:#123456\n{id}-->sink";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Id == id);
        Assert.DoesNotContain(scene.Parts, part => part.Id.Contains(":::hot", StringComparison.Ordinal));
        int classes = 0;
        foreach (StyleClassReference declaration in document.Descendants<StyleClassReference>()) {
            classes++;
            Assert.Equal(id, declaration.Owner.As<FlowchartNode>().Id.ToString());
        }
        Assert.Equal(1, classes);
    }
}

[Collection(SerialAllocations.Name)]
public sealed class FlowchartIdentifierAllocationTests {
    [Fact]
    public void WarmedColonIdentityParsingAndLookup_DoNotAllocateIdentifierStrings() {
        const string source = "flowchart LR\norder:api[API]:::hot\nclassDef hot fill:#123456\norder:api-->sink";
        using var context = new MermaidParserContext();
        Assert.False(context.ParseReused(source).HasErrors);
        int found = 0;
        void Parse() {
            MermaidDocument document = context.ParseReused(source);
            foreach (FlowchartDiagram diagram in document.Descendants<FlowchartDiagram>()) {
                if (diagram.TryFindNode("order:api", out _))
                    found++;
            }
        }
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
        Assert.True(found > 0);
    }
}
