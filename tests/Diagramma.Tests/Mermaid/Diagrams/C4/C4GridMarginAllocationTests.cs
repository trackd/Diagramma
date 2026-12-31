
namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialAllocations.Name)]
public sealed class C4GridMarginAllocationTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WidthHint_DoesNotAllocatePolicyState(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{'c4':{'diagramMarginY':10}}}%%\nC4Context\nSystem(a,\"Alpha\")");
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelLayoutOptions hinted = options with { Width = 100 };
        string? title = null;
        PixelGraph natural = C4Layout.Arrange(document, options, ref title)!;
        PixelGraph compact = C4Layout.Arrange(document, hinted, ref title)!;
        Assert.Equal(natural.Graph.Width, compact.Graph.Width);
        long baseline = Allocations.Measure(() => Draw(options), warmup: 256);
        long actual = Allocations.Measure(() => Draw(hinted), warmup: 256);
        Assert.Equal(baseline, actual);
        Assert.Empty(document.Diagnostics.ToArray());

        void Draw(PixelLayoutOptions layout) {
            string? title = null;
            Assert.NotNull(C4Layout.Arrange(document, layout, ref title));
        }
    }
}
