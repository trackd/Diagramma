using System.Security.Cryptography;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4BetaThemePaintTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RolePaint_MatchesEquivalentExplicitStylesInSvgAndCpu(bool modern) {
        const string body = "c4-beta\nlegend off\nperson a \"A\"\ncontainer b \"B\"\na --> b : \"Uses\"";
        const string themed = "%%{init: {'theme': 'base', 'themeVariables': {'c4PersonColor': '#b02060', 'c4PersonBorder': '#207040', 'c4EdgeLabelColor': '#654321'}}}%%\n";
        const string styled = "%%{init: {'theme': 'base'}}%%\n";
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        using var context = new MermaidParserContext();
        var actual = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(themed + body), options));
        var expected = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(styled + body + " :::wire\nstyle person color:#b02060, stroke:#207040\nstyle wire color:#654321"), options));
        Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
        var actualRaster = new RgbaRaster();
        var expectedRaster = new RgbaRaster();
        var rasterOptions = new RasterOptions { Labels = RasterLabels.Bake };
        actual.Rasterize(actualRaster, rasterOptions);
        expected.Rasterize(expectedRaster, rasterOptions);
        Assert.Equal((expectedRaster.Width, expectedRaster.Height), (actualRaster.Width, actualRaster.Height));
        Assert.Equal(SHA256.HashData(expectedRaster.Pixels.Span), SHA256.HashData(actualRaster.Pixels.Span));
    }
}
