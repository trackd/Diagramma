using Xunit.Abstractions;

namespace Diagramma.Tests.Mermaid.Diagrams.Timeline;

[Collection(SerialAllocations.Name)]
public sealed class TimelinePreparationAllocationTests(ITestOutputHelper output) {
    [Theory]
    [InlineData(false, 2)]
    [InlineData(false, 24)]
    [InlineData(true, 2)]
    [InlineData(true, 24)]
    public void AlreadyFittingHints_KeepPixelPreparationAllocationCost(bool modern, int events) {
        string source = "timeline\ntitle Release\n2025 : Design\n2026" + string.Concat(Enumerable.Range(0, events).Select(i => " : Task " + i));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelLayoutOptions hinted = options with { Width = 4096 };
        PixelLayoutOptions constrained = options with { Width = 300 };
        long baseline = Allocations.Measure(() => TimelineLayout.Arrange(document, options, null, out _, out _), warmup: 256);
        long wide = Allocations.Measure(() => TimelineLayout.Arrange(document, hinted, null, out _, out _), warmup: 256);
        long narrow = Allocations.Measure(() => TimelineLayout.Arrange(document, constrained, null, out _, out _), warmup: 256);
        output.WriteLine($"Natural: {baseline / 32} bytes/render; hinted: {wide / 32} bytes/render; narrow: {narrow / 32} bytes/render.");
        Assert.Equal(baseline, wide);
        Assert.Equal(baseline, narrow);
        Assert.True(baseline > 0);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
