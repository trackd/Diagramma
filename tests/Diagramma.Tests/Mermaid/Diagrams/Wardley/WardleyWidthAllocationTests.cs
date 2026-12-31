using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Wardley;
using Xunit.Abstractions;

namespace Diagramma.Tests.Mermaid.Diagrams.Wardley;

[Collection(SerialAllocations.Name)]
public sealed class WardleyWidthAllocationTests {
    private readonly ITestOutputHelper _output;

    public WardleyWidthAllocationTests(ITestOutputHelper output) => _output = output;

    [Theory]
    [InlineData(false, 600)]
    [InlineData(false, 1200)]
    [InlineData(true, 600)]
    [InlineData(true, 1200)]
    public void FittingCaptions_KeepTheNaturalAllocationCost(bool modern, int width) {
        using var context = new MermaidParserContext();
        var document = context.ParseReused("wardley-beta\ntitle Tea\nanchor User [0.95, 0.63]\ncomponent Tea [0.79, 0.61]\ncomponent Kettle [0.43, 0.35]\nUser -> Tea\nTea -> Kettle");
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        var hinted = options with { Width = width };
        long baseline = Allocations.Measure(() => WardleyLayout.Arrange(document, options, null, out _, out _), warmup: 256);
        long withHint = Allocations.Measure(() => WardleyLayout.Arrange(document, hinted, null, out _, out _), warmup: 256);
        _output.WriteLine($"Natural: {baseline / 32} bytes/render; hinted: {withHint / 32} bytes/render.");
        Assert.True(baseline > 0);
        Assert.Equal(baseline, withHint);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
