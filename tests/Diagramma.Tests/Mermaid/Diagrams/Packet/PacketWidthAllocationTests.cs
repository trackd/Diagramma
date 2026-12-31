namespace Diagramma.Tests.Mermaid.Diagrams.Packet;

[Collection(SerialAllocations.Name)]
public sealed class PacketWidthAllocationTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AlreadyFittingHints_KeepNaturalAllocationCost(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("packet-beta\n0-7: \"Version\"\n8-15: \"Length\"\n16-31: \"Payload\"");
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelLayoutOptions wide = options with { Width = 8192 };
        long baseline = Allocations.Measure(() => PacketLayout.Arrange(document, options, null, out _, out _), warmup: 256);
        long hinted = Allocations.Measure(() => PacketLayout.Arrange(document, wide, null, out _, out _), warmup: 256);
        Assert.True(baseline > 0);
        Assert.Equal(baseline, hinted);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NarrowHints_MeasureCellsWithoutAdditionalAllocation(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("packet-beta\n0-7: \"Version\"\n8-15: \"Length\"\n16-31: \"Payload\"");
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelLayoutOptions narrow = options with { Width = 300 };
        long baseline = Allocations.Measure(() => PacketLayout.Arrange(document, options, null, out _, out _), warmup: 256);
        long hinted = Allocations.Measure(() => PacketLayout.Arrange(document, narrow, null, out _, out _), warmup: 256);
        Assert.True(baseline > 0);
        Assert.Equal(baseline, hinted);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
