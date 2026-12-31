using System.Security.Cryptography;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4BetaPaintTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BackwardArrowsAndDynamicSteps_MatchEquivalentAuthoredSvgCpuAndKeepSourceParts(bool modern) {
        const string prefix = "c4-beta dynamic\nlegend off\naccTitle: Dynamic view\nperson a \"A\"\nsoftwareSystem b \"B\"\n";
        const string source = prefix + "2: a <-- b : \"Second\"\n1: a --> b : \"First\"";
        const string equivalent = prefix + "b --> a : \"2. Second\"\na --> b : \"1. First\"";
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(equivalent, options));
        Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
        var actualRaster = new RgbaRaster();
        var expectedRaster = new RgbaRaster();
        var rasterOptions = new RasterOptions { Labels = RasterLabels.Bake };
        actual.Rasterize(actualRaster, rasterOptions);
        expected.Rasterize(expectedRaster, rasterOptions);
        Assert.Equal((expectedRaster.Width, expectedRaster.Height), (actualRaster.Width, actualRaster.Height));
        Assert.Equal(SHA256.HashData(expectedRaster.Pixels.Span), SHA256.HashData(actualRaster.Pixels.Span));
        ScenePart[] edges = actual.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal("b", actual.Parts[edges[0].From].Id);
        Assert.Equal("a", actual.Parts[edges[0].To].Id);
        Assert.Equal("2: a <-- b : \"Second\"", document.Text(edges[0].SourceSpan!.Value).ToString());
        Assert.Equal("Dynamic view", actual.AccessibleTitle);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
