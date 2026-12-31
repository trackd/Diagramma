using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Parsing;

[Collection(SerialImaging.Name)]
public sealed class CurrentHeaderAliasTests {
    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var result = new List<T>();
        foreach (T node in document.Descendants<T>())
            result.Add(node);
        return result;
    }

    [Theory]
    [InlineData("architecture")]
    [InlineData("architecture-beta")]
    public void ArchitectureHeaders_PreserveSourceGroupsServicesAndPorts(string header) {
        using var context = new MermaidParserContext();
        string source = header + "\r\ngroup g(cloud)[Cloud]\r\nservice a(server)[API] in g\r\nservice b(database)[Data] in g\r\na:R --> L:b";
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        ArchitectureDiagram diagram = Assert.Single(All<ArchitectureDiagram>(document));
        Assert.Equal(header, document.Text(diagram.KeywordSpan).ToString());
        Assert.Equal(source, document.SourceText);
        Assert.Equal("g", Assert.Single(All<ArchitectureGroup>(document)).Id.ToString());
        Assert.Equal(new[] { "a", "b" }, All<ArchitectureService>(document).Select(node => node.Id.ToString()));
        ArchitectureEdge edge = Assert.Single(All<ArchitectureEdge>(document));
        Assert.Equal("a", edge.From.ToString());
        Assert.Equal("b", edge.To.ToString());
        Assert.Equal(ArchitecturePort.Right, edge.FromPort);
        Assert.Equal(ArchitecturePort.Left, edge.ToPort);
        Assert.False(edge.FromEnd == FlowchartArrowHead.Arrow);
        Assert.True(edge.ToEnd == FlowchartArrowHead.Arrow);
        PixelScene? scene = OrNull.Arrange(document);
        Assert.NotNull(scene);
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains(">API</text>", svg);
        Assert.Contains(">Data</text>", svg);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("", DiagramDirection.TopToBottom)]
    [InlineData(" TB", DiagramDirection.TopToBottom)]
    [InlineData(" TD", DiagramDirection.TopToBottom)]
    [InlineData(" BT", DiagramDirection.BottomToTop)]
    [InlineData(" LR", DiagramDirection.LeftToRight)]
    [InlineData("\tRL", DiagramDirection.RightToLeft)]
    public void AgentflowHeaders_KeepDirectionAndResolvedEndpoints(string suffix, DiagramDirection expected) {
        foreach (string header in new[] { "agentflow", "agentflow-beta" }) {
            using var context = new MermaidParserContext();
            string source = header + suffix + "\na[\"First\"] --> b[\"Second\"]";
            MermaidDocument document = context.ParseReused(source);
            Assert.Empty(document.Diagnostics.ToArray());
            AgentflowDiagram diagram = Assert.Single(All<AgentflowDiagram>(document));
            Assert.Equal(header, document.Text(diagram.KeywordSpan).ToString());
            Assert.Equal(expected, diagram.Direction);
            Assert.Equal(source, document.SourceText);
            AgentflowEdge edge = Assert.Single(All<AgentflowEdge>(document));
            Assert.Equal("a", edge.From.Id.ToString());
            Assert.Equal("b", edge.To.Id.ToString());
            PixelScene? scene = OrNull.Arrange(document);
            Assert.NotNull(scene);
            string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
            Assert.Contains(">First</text>", svg);
            Assert.Contains(">Second</text>", svg);
        }
    }

    [Theory]
    [InlineData("architecture-extra")]
    [InlineData("architecture_beta")]
    [InlineData("architecture2")]
    [InlineData("agentflow-extra")]
    [InlineData("agentflow_beta")]
    [InlineData("agentflow2")]
    [InlineData("agentflow-beta2")]
    [InlineData("architecture-beta2")]
    public void HeaderPrefixes_DoNotAcceptDifferentKeywords(string header) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(header + "\na --> b");
        Assert.True(document.HasErrors);
        Assert.Null(OrNull.Arrange(document));
    }

    [Fact]
    public void ReusedContext_DoesNotLeakHeaderFamilyOrDirection() {
        using var context = new MermaidParserContext();
        foreach (string header in new[] { "agentflow LR", "architecture", "agentflow", "architecture-beta", "agentflow-beta BT" }) {
            bool architecture = header.StartsWith("architecture", StringComparison.Ordinal);
            MermaidDocument document = context.ParseReused(header + (architecture ? "\nservice a(server)[API]" : "\na[Agent]"));
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Equal(architecture ? 1 : 0, All<ArchitectureDiagram>(document).Count);
            Assert.Equal(architecture ? 0 : 1, All<AgentflowDiagram>(document).Count);
            Assert.NotNull(MermaidDiagram.Arrange(document));
        }
    }
}
