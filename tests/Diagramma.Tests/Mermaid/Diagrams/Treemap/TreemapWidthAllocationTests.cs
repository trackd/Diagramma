using Xunit.Abstractions;

namespace Diagramma.Tests.Mermaid.Diagrams.Treemap;

[Collection(SerialAllocations.Name)]
public sealed class TreemapWidthAllocationTests(ITestOutputHelper output) {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AlreadyFittingHints_KeepNaturalAllocationCost(bool modern) {
        using var context = new MermaidParserContext();
        var document = context.Parse("treemap-beta\n\"Budget\"\n  \"Build\": 6\n  \"Test\": 3\n  \"Docs\": 1");
        var options = new PixelLayoutOptions { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic };
        var hinted = options with { AvailableWidth = 1600 };
        var constrained = options with { AvailableWidth = 300 };
        long baseline = Allocations.Measure(() => TreemapLowering.Lower(document, options, null, out _, out _), warmup: 256);
        long wide = Allocations.Measure(() => TreemapLowering.Lower(document, hinted, null, out _, out _), warmup: 256);
        long narrow = Allocations.Measure(() => TreemapLowering.Lower(document, constrained, null, out _, out _), warmup: 256);
        output.WriteLine($"Natural: {baseline / 32} bytes/render; hinted: {wide / 32} bytes/render; narrow: {narrow / 32} bytes/render.");
        Assert.Equal(baseline, wide);
        Assert.Equal(baseline, narrow);
        Assert.True(baseline > 0);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
