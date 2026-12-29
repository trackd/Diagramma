using Diagramma.Mermaid.Diagrams.EventModeling;

namespace Diagramma.Tests.Mermaid;

[Collection(SerialAllocations.Name)]
public sealed class EventModelingWidthAllocationTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompactedHeaders_KeepNaturalArrangementAllocationCost(bool modern) {
        using var context = new MermaidParserContext();
        var document = context.Parse("eventmodeling\ntf 01 ui Shop.Browse\ntf 02 command Shop.PlaceOrder\ntf 03 event Shop.OrderPlaced ->> 02\nrf 04 readmodel Shop.OrderView");
        var options = new PixelLayoutOptions { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic };
        var hinted = options with { AvailableWidth = 300 };
        Assert.True(EventModelingLowering.Lower(document, options, null, out _, out var natural));
        Assert.True(EventModelingLowering.Lower(document, hinted, null, out _, out var compact));
        Assert.True(compact.X < natural.X);
        long baseline = Allocations.Measure(() => Draw(options), warmup: 256);
        long actual = Allocations.Measure(() => Draw(hinted), warmup: 256);
        Assert.Equal(baseline, actual);
        Assert.Empty(document.Diagnostics.ToArray());

        void Draw(PixelLayoutOptions layout) => Assert.True(EventModelingLowering.Lower(document, layout, null, out _, out _));
    }
}
