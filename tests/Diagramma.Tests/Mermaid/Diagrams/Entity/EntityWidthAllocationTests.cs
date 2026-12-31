using Xunit.Abstractions;

namespace Diagramma.Tests.Mermaid.Diagrams.Entity;

[Collection(SerialAllocations.Name)]
public sealed class EntityWidthAllocationTests(ITestOutputHelper output) {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FittingHints_KeepNaturalAllocationCost(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("erDiagram\nA ||--o{ B : owns\nB ||--o{ C : contains");
        var natural = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelLayoutOptions narrow = natural with { Width = 300 };
        PixelLayoutOptions wide = natural with { Width = 1600 };
        long baseline = Allocations.Measure(() => EntityLayout.Arrange(document, natural, null, out _, out _), warmup: 256);
        long hinted = Allocations.Measure(() => EntityLayout.Arrange(document, narrow, null, out _, out _), warmup: 256);
        long unconstrained = Allocations.Measure(() => EntityLayout.Arrange(document, wide, null, out _, out _), warmup: 256);
        output.WriteLine($"Entity fitting: natural {baseline / 32} bytes/render; narrow {hinted / 32}; wide {unconstrained / 32}.");
        Assert.Equal(baseline, hinted);
        Assert.Equal(baseline, unconstrained);
        Assert.True(baseline > 0);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
