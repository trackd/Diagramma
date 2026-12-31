namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialAllocations.Name)]
public sealed class C4DirectionAllocationTests {
    [Fact]
    public void CachedDirectionPresence_ReadsWithoutAllocations() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\ndirection LR\nSystem(a,\"Alpha\")");
        bool value = false;
        void Read() {
            value = document.Table<C4DiagramData>().Items[0].HasDirections;
        }

        Assert.Equal(0, Allocations.Measure(Read));
        Assert.True(value);
    }
}
