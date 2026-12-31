using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.EventModeling;

[Collection(SerialAllocations.Name)]
public sealed class EventModelingWidthAllocationTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompactedHeaders_KeepNaturalArrangementAllocationCost(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling\ntf 01 ui Shop.Browse\ntf 02 command Shop.PlaceOrder\ntf 03 event Shop.OrderPlaced ->> 02\nrf 04 readmodel Shop.OrderView");
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelLayoutOptions hinted = options with { Width = 300 };
        Assert.True(EventModelingLayout.Arrange(document, options, null, out _, out Vector2 natural));
        Assert.True(EventModelingLayout.Arrange(document, hinted, null, out _, out Vector2 compact));
        Assert.True(compact.X < natural.X);
        long baseline = Allocations.Measure(() => Draw(options), warmup: 256);
        long actual = Allocations.Measure(() => Draw(hinted), warmup: 256);
        Assert.Equal(baseline, actual);
        Assert.Empty(document.Diagnostics.ToArray());

        void Draw(PixelLayoutOptions layout) {
            Assert.True(EventModelingLayout.Arrange(document, layout, null, out _, out _));
        }
    }
}
