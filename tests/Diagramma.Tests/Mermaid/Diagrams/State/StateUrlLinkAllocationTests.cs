using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.State;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

[Collection(SerialAllocations.Name)]
public sealed class StateUrlLinkAllocationTests {
    [Fact]
    public void RepeatedDeclarations_OnlyCopyTheRetainedUrl() {
        const string prefix = "stateDiagram-v2\nA --> B\n";
        const string url = "https://example.test/999";
        var source = new System.Text.StringBuilder(prefix);
        for (int i = 0; i < 1000; i++)
            source.Append("click A href \"https://example.test/").Append(i).Append("\"\n");
        using var first = new MermaidParserContext();
        using var second = new MermaidParserContext();
        var shortDocument = first.ParseReused(prefix + "click A href \"" + url + "\"");
        var longDocument = second.ParseReused(source.ToString());
        var options = new PixelLayoutOptions();
        var shortGraph = Assert.IsType<Diagramma.Layout.Pixels.Drawing.PixelGraph>(StateLayout.Arrange(shortDocument, options));
        var longGraph = Assert.IsType<Diagramma.Layout.Pixels.Drawing.PixelGraph>(StateLayout.Arrange(longDocument, options));
        var shortBuilder = new PixelSceneBuilder();
        var longBuilder = new PixelSceneBuilder();
        shortGraph.Draw(shortBuilder, null);
        longGraph.Draw(longBuilder, null);
        long baseline = Allocations.Measure(() => StateInteractions.Attach(shortDocument, shortGraph, shortBuilder), warmup: 256);
        long repeated = Allocations.Measure(() => StateInteractions.Attach(longDocument, longGraph, longBuilder), warmup: 256);
        Assert.Equal(baseline, repeated);
        Assert.InRange(repeated / 32, 1, 512);
        Assert.Empty(shortDocument.Diagnostics.ToArray());
        Assert.Empty(longDocument.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NoActiveLink_AttachmentDoesNotAllocateRegistryOrStrings(bool reset) {
        using var context = new MermaidParserContext();
        var document = context.ParseReused("stateDiagram-v2\nA --> B" + (reset ? "\nclick A \"\" \"Details\"" : ""));
        var graph = Assert.IsType<Diagramma.Layout.Pixels.Drawing.PixelGraph>(StateLayout.Arrange(document, new PixelLayoutOptions()));
        var builder = new PixelSceneBuilder();
        graph.Draw(builder, null);
        Assert.Equal(0, Allocations.Measure(() => StateInteractions.Attach(document, graph, builder), warmup: 256));
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
