using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Mermaid.Diagrams.Packet;

[Collection(SerialAllocations.Name)]
public sealed class PacketWidthAllocationTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AlreadyFittingHints_KeepNaturalAllocationCost(bool modern) {
        using var context = new MermaidParserContext();
        var document = context.Parse("packet-beta\n0-7: \"Version\"\n8-15: \"Length\"\n16-31: \"Payload\"");
        var options = new PixelLayoutOptions { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic };
        var wide = options with { AvailableWidth = 8192 };
        long baseline = Allocations.Measure(() => PacketLowering.Lower(document, options, null, out _, out _), warmup: 256);
        long hinted = Allocations.Measure(() => PacketLowering.Lower(document, wide, null, out _, out _), warmup: 256);
        Assert.True(baseline > 0);
        Assert.Equal(baseline, hinted);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NarrowHints_MeasureCellsWithoutAdditionalAllocation(bool modern) {
        using var context = new MermaidParserContext();
        var document = context.Parse("packet-beta\n0-7: \"Version\"\n8-15: \"Length\"\n16-31: \"Payload\"");
        var options = new PixelLayoutOptions { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic };
        var narrow = options with { AvailableWidth = 300 };
        long baseline = Allocations.Measure(() => PacketLowering.Lower(document, options, null, out _, out _), warmup: 256);
        long hinted = Allocations.Measure(() => PacketLowering.Lower(document, narrow, null, out _, out _), warmup: 256);
        Assert.True(baseline > 0);
        Assert.Equal(baseline, hinted);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
