using Xunit.Abstractions;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

[Collection(SerialAllocations.Name)]
public sealed class CartesianWidthAllocationTests(ITestOutputHelper output) {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FittingHints_KeepNaturalAllocationCost(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("xychart\ntitle Revenue\nx-axis [Jan,Feb,Mar]\ny-axis 0 --> 100\nbar [20,40,60]");
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelLayoutOptions wide = options with { Width = 1600 };
        long baseline = Allocations.Measure(() => CartesianLayout.Arrange(document, options, null, out _, out _), warmup: 256);
        long hinted = Allocations.Measure(() => CartesianLayout.Arrange(document, wide, null, out _, out _), warmup: 256);
        output.WriteLine($"Natural {baseline / 32} bytes/render; fitting {hinted / 32}.");
        Assert.Equal(baseline, hinted);
        Assert.True(baseline > 0);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
