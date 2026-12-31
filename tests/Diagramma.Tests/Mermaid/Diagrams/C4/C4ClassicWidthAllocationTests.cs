namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialAllocations.Name)]
public sealed class C4ClassicWidthAllocationTests {
    [Fact]
    public void FittingClassicHint_DoesNotAllocatePolicyState() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\nSystem(a,\"Alpha\")\nSystem(b,\"Beta\")\nRel(a,b,\"Calls\")");
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic };
        PixelLayoutOptions hinted = options with { Width = 2000 };
        long baseline = Allocations.Measure(() => OrNull.Arrange(document, options), warmup: 256);
        long actual = Allocations.Measure(() => OrNull.Arrange(document, hinted), warmup: 256);
        Assert.Equal(baseline, actual);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
