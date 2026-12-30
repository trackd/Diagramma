using System.Security.Cryptography;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

[Collection(SerialImaging.Name)]
public sealed class CartesianAxisHistoryPaintTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HistoricalBars_MatchAnExplicitFinalCategoryMappingInCpu(bool modern) {
        const string prefix = "xychart\naccTitle: Recorded values\n";
        const string source = prefix + "x-axis [A,B,C]\nbar [2,5,8]\nx-axis [C,A,B]";
        const string equivalent = prefix + "x-axis [C,A,B]\nbar [8,2,5]";
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var actual = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options));
        var expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(equivalent, options));
        var actualRaster = new RgbaRaster();
        var expectedRaster = new RgbaRaster();
        var rasterOptions = new RasterOptions { Labels = RasterLabels.Bake };
        actual.Rasterize(actualRaster, rasterOptions);
        expected.Rasterize(expectedRaster, rasterOptions);
        Assert.Equal((expectedRaster.Width, expectedRaster.Height), (actualRaster.Width, actualRaster.Height));
        Assert.Equal(SHA256.HashData(expectedRaster.Pixels.Span), SHA256.HashData(actualRaster.Pixels.Span));
        Assert.Equal("Recorded values", actual.AccessibleTitle);
        Assert.Equal(source, document.SourceText);
        Assert.Equal(DiagnosticCode.PlotBeforeAxis, Assert.Single(document.Diagnostics.ToArray()).Code);
    }
}
