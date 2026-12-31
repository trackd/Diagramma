using Xunit.Abstractions;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialAllocations.Name)]
public sealed class C4BetaWidthAllocationTests(ITestOutputHelper output) {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FittingTitlesAndBoundaries_KeepNaturalAllocationCost(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\nlegend off\ntitle Work\ngroup g \"Delivery\" {\ncontainer a \"API\"\n}");
        var natural = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelLayoutOptions narrow = natural with { Width = 400 }; // The frame is 336 px wide: 50 px each side of the element.
        long baseline = Allocations.Measure(() => C4BetaLayout.Arrange(document, natural, null, out _, out _), warmup: 256);
        long constrained = Allocations.Measure(() => C4BetaLayout.Arrange(document, narrow, null, out _, out _), warmup: 256);
        output.WriteLine($"Fitting title/group: natural {baseline / 32} bytes/render; hinted {constrained / 32}.");
        Assert.Equal(baseline, constrained);
        Assert.True(baseline > 0);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AlreadyFittingCards_KeepTheirNaturalAllocationCost(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\nlegend off\ncontainer a \"API\"");
        var natural = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelLayoutOptions wide = natural with { Width = 1600 };
        PixelLayoutOptions narrow = natural with { Width = 300 };
        long baseline = Allocations.Measure(() => C4BetaLayout.Arrange(document, natural, null, out _, out _), warmup: 256);
        long hinted = Allocations.Measure(() => C4BetaLayout.Arrange(document, wide, null, out _, out _), warmup: 256);
        long constrained = Allocations.Measure(() => C4BetaLayout.Arrange(document, narrow, null, out _, out _), warmup: 256);
        output.WriteLine($"Natural {baseline / 32} bytes/render; wide {hinted / 32}; narrow {constrained / 32}.");
        Assert.Equal(baseline, hinted);
        Assert.Equal(baseline, constrained);
        Assert.True(baseline > 0);
    }
}
