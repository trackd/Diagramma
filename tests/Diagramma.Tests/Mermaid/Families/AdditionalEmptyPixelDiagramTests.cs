using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Families;

public sealed class AdditionalEmptyPixelDiagramTests {
    [Theory]
    [InlineData("gantt", false)]
    [InlineData("gantt", true)]
    [InlineData("packet", false)]
    [InlineData("packet", true)]
    [InlineData("radar-beta", false)]
    [InlineData("radar-beta", true)]
    [InlineData("treemap-beta", false)]
    [InlineData("treemap-beta", true)]
    public void EmptySupportedFamily_RendersWithoutInventingData(string header, bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(header);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Empty(scene.Parts);
        (int Width, int Height) size = scene.GetSize();
        Assert.True(size.Width > 0 && size.Height > 0);
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        XNamespace ns = "http://www.w3.org/2000/svg";
        Assert.Empty(svg.Descendants(ns + "text"));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.True(raster.Width > 0 && raster.Height > 0);
        Assert.Equal(header, document.SourceText);
    }

    [Theory]
    [InlineData("gantt", false)]
    [InlineData("gantt", true)]
    [InlineData("packet", false)]
    [InlineData("packet", true)]
    [InlineData("radar-beta", false)]
    [InlineData("radar-beta", true)]
    [InlineData("treemap-beta", false)]
    [InlineData("treemap-beta", true)]
    public void EmptySupportedFamily_PreservesCaptionAndAccessibility(string header, bool modern) {
        const string caption = "A readable empty diagram title";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("---\ntitle: " + caption + "\n---\n" + header + "\naccTitle: Empty sample\naccDescr: No data yet");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document,
            new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("Empty sample", scene.AccessibleTitle);
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        XNamespace ns = "http://www.w3.org/2000/svg";
        Assert.Equal(caption, Assert.Single(svg.Descendants(ns + "text")).Value);
        Assert.Empty(scene.Parts);
    }
}
