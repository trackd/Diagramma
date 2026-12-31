using Xunit.Abstractions;

namespace Diagramma.Tests.Mermaid.Diagrams.Cynefin;

[Collection(SerialAllocations.Name)]
public sealed class CynefinWidthAllocationTests {
    private readonly ITestOutputHelper _output;

    public CynefinWidthAllocationTests(ITestOutputHelper output) {
        _output = output;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AlreadyFittingHints_KeepNaturalAllocationCost(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("cynefin-beta\ntitle Work\ncomplex \"Discovery\"\ncomplicated \"Tuning\"\ncomplex --> complicated: \"Learn\"");
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelLayoutOptions hinted = options with { Width = 1200 };
        long baseline = Allocations.Measure(() => CynefinLayout.Arrange(document, options, null, out _, out _), warmup: 256);
        long wide = Allocations.Measure(() => CynefinLayout.Arrange(document, hinted, null, out _, out _), warmup: 256);
        _output.WriteLine($"Natural: {baseline / 32} bytes/render; hinted: {wide / 32} bytes/render.");
        Assert.Equal(baseline, wide);
        Assert.True(baseline > 0);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
