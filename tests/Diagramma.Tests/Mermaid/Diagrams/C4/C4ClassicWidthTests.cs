using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4ClassicWidthTests {
    private const string Body = "C4Context\nSystem(a,\"Alpha\")\nSystem(b,\"Beta\")\nSystem(c,\"Gamma\")\nRel(a,b,\"Calls\")\nRel(b,c,\"Uses\")";

    [Theory]
    [InlineData("node")]
    [InlineData("rank")]
    [InlineData("direction")]
    [InlineData("ports")]
    [InlineData("offset")]
    public void AuthoredLayoutConstraints_KeepTheIntrinsicClassicDrawing(string form) {
        string source = form switch {
            "direction" => Body.Replace("C4Context\n", "C4Context\ndirection LR\n", StringComparison.Ordinal),
            "ports" => Body.Replace("Rel(a,b", "Rel_R(a,b", StringComparison.Ordinal),
            "offset" => Body + "\nUpdateRelStyle(a,b,$offsetX=\"20\",$offsetY=\"10\")",
            _ => Body,
        };
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic };
        if (form == "node")
            options = options with { NodeSpacing = 80 };
        if (form == "rank")
            options = options with { RankSpacing = 90 };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene natural = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        PixelScene narrow = Assert.IsType<PixelScene>(OrNull.Arrange(document, options with { Width = 300 }));
        Assert.Equal(Svg(natural), Svg(narrow));
        Assert.False(document.HasErrors);
    }

    [Fact]
    public void AlreadyFittingClassicChain_KeepsItsOriginalDrawing() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic };
        PixelScene natural = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        PixelScene roomy = Assert.IsType<PixelScene>(OrNull.Arrange(document, options with { Width = 2000 }));
        Assert.Equal(Svg(natural), Svg(roomy));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static string Svg(PixelScene scene) => SvgEncoder.EncodeToString(scene, new RasterOptions());
}
