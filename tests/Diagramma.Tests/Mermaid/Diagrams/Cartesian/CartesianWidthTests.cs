using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.Cartesian;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

public sealed class CartesianWidthTests {
    private const string Body = "xychart\ntitle Revenue\nx-axis Months [Jan, Feb, Mar]\ny-axis Sales 0 --> 100\nbar Orders [20, 40, 60]\nline Trend [30, 50, 70]";

    [Theory]
    [InlineData("1", 1, true)]
    [InlineData("1.01", 2, true)]
    [InlineData("16384", 16384, true)]
    [InlineData("16383.5", 16384, true)]
    [InlineData("0.99", 700, false)]
    [InlineData("16384.1", 700, false)]
    public void WidthValidity_UsesInclusiveSourceBoundsAndOriginalWarnings(string value, int expected, bool valid) {
        using var context = new MermaidParserContext();
        var document = context.Parse("%%{init:{\"xyChart\":{\"width\":" + value + "}}}%%\n" + Body);
        var size = CartesianConfiguration.CartesianSize(document, out bool authored);
        Assert.Equal(expected, size.Width);
        Assert.Equal(valid, authored);
        if (valid)
            Assert.Empty(document.Diagnostics.ToArray());
        else {
            var warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Contains(value, document.Text(warning.Span).ToString());
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TightTitleAndReservedAxes_KeepTheNaturalVisibleContent(bool modern, bool reserved) {
        string source = reserved ? "%%{init:{\"xyChart\":{\"plotReservedSpacePercent\":90}}}%%\n" + Body
            : "%%{init:{\"xyChart\":{\"height\":700}}}%%\n" + Body.Replace("title Revenue", "title " + string.Join(' ', Enumerable.Repeat("Growth", 200)), StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var options = new PixelLayoutOptions { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic };
        var baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options));
        var hinted = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options with { AvailableWidth = 300 }));
        Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions()), SvgEncoder.EncodeToString(hinted, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RequestedBarValues_RetainTheirNaturalLabels(bool modern) {
        string source = "%%{init:{\"xyChart\":{\"showDataLabel\":true}}}%%\n" + Body;
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var options = new PixelLayoutOptions { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic };
        var baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options));
        var hinted = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options with { AvailableWidth = 300 }));
        Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions()), SvgEncoder.EncodeToString(hinted, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DenseCategoryLabels_AreNotDroppedToForceAHostFit(bool modern) {
        string source = "xychart\nx-axis [" + string.Join(',', Enumerable.Range(0, 40).Select(index => "Column" + index))
            + "]\nbar [" + string.Join(',', Enumerable.Range(0, 40)) + "]";
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var options = new PixelLayoutOptions { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic };
        var baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options));
        var hinted = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options with { AvailableWidth = 300 }));
        Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions()), SvgEncoder.EncodeToString(hinted, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, 32)]
    [InlineData(false, 1600)]
    [InlineData(true, 32)]
    [InlineData(true, 1600)]
    public void RejectedAndAlreadyFittingHints_KeepNaturalOutput(bool modern, int width) {
        using var context = new MermaidParserContext();
        var document = context.Parse(Body);
        var options = new PixelLayoutOptions { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic };
        var baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options));
        var hinted = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options with { AvailableWidth = width }));
        Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions()), SvgEncoder.EncodeToString(hinted, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, "700")]
    [InlineData(false, "250.25")]
    [InlineData(true, "700")]
    [InlineData(true, "250.25")]
    public void ExplicitWidths_KeepAuthoredGeometry(bool modern, string width) {
        string source = "%%{init:{\"xyChart\":{\"width\":" + width + ",\"height\":500}}}%%\n" + Body;
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var options = new PixelLayoutOptions { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic };
        var baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options));
        var hinted = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options with { AvailableWidth = 300 }));
        Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions()), SvgEncoder.EncodeToString(hinted, new RasterOptions()));
        Assert.Equal((int)Math.Ceiling(double.Parse(width, System.Globalization.CultureInfo.InvariantCulture)), hinted.GetSize().Width);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IndependentHeightAndHiddenFields_RemainAuthoritative(bool modern) {
        string source = "%%{init:{\"xyChart\":{\"height\":300,\"showLegend\":false,\"xAxis\":{\"showTitle\":false}}}}%%\n" + Body;
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, new PixelLayoutOptions { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic, AvailableWidth = 300 }));
        Assert.Equal((300, 300), scene.GetSize());
        var labels = Labels(scene);
        Assert.Contains("Revenue", labels);
        Assert.Contains("Sales", labels);
        Assert.DoesNotContain("Months", labels);
        Assert.DoesNotContain("Orders", labels);
        Assert.DoesNotContain("Trend", labels);
        Assert.Equal(new[] { "Orders", "Trend" }, scene.Chart!.Model.Series.Select(series => series.Name));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NarrowLayouts_KeepSourceTimeAxisCoordinates(bool modern) {
        const string source = "xychart\nx-axis 10 --> 20\nline [2,8]\nx-axis 0 --> 30\nline [3,7]";
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, new PixelLayoutOptions { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic, AvailableWidth = 300 }));
        double[] x = [], y = [];
        Assert.Equal(2, scene.Chart!.Model.Series[0].Data.CopyTo(ref x, ref y));
        Assert.Equal(new double[] { 10, 20 }, x.Take(2));
        Assert.Equal(new double[] { 2, 8 }, y.Take(2));
        Assert.Equal(2, scene.Chart.Model.Series[1].Data.CopyTo(ref x, ref y));
        Assert.Equal(new double[] { 0, 30 }, x.Take(2));
        Assert.Equal(new double[] { 3, 7 }, y.Take(2));
        Assert.Equal((0d, 30d), scene.Chart.XRange);
        Assert.Single(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvalidWidths_WarnAtTheirOriginalRangeAndUseImplicitFitting(bool modern) {
        string source = "%%{init:{\"xyChart\":{\"width\":\"invalid\"}}}%%\n" + Body;
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var options = new PixelLayoutOptions { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic, AvailableWidth = 300 };
        for (int attempt = 0; attempt < 2; attempt++) {
            var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options));
            Assert.Equal(300, scene.GetSize().Width);
            var warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Contains("invalid", document.Text(warning.Span).ToString());
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ImplicitWidths_RetainFurnitureDataAndSourceOwnership(bool modern, bool horizontal) {
        string source = horizontal ? Body.Replace("xychart\n", "xychart horizontal\n", StringComparison.Ordinal) : Body;
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var options = new PixelLayoutOptions { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic, AvailableWidth = 300 };
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options));
        var size = scene.GetSize();
        Assert.True(size.Width <= 301, $"Ordinary implicit charts should fit300px, actual {size.Width}.");
        string[] labels = Labels(scene);
        foreach (string value in new[] { "Revenue", "Months", "Sales", "Orders", "Trend", "Jan", "Feb", "Mar" })
            Assert.Contains(value, labels);
        var view = Assert.IsType<Diagramma.Charts.ChartView>(scene.Chart);
        Assert.Equal(new[] { "Orders", "Trend" }, view.Model.Series.Select(series => series.Name));
        double[] x = [], y = [];
        Assert.Equal(3, view.Model.Series[0].Data.CopyTo(ref x, ref y));
        Assert.Equal(new double[] { 20, 40, 60 }, y.Take(3));
        Assert.Equal((0d, 100d), view.YRange);
        foreach (var part in scene.Parts) {
            var span = Assert.IsType<SourceSpan>(part.SourceSpan);
            Assert.InRange(span.Start, 0, source.Length);
            Assert.InRange(span.End, span.Start, source.Length);
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static string[] Labels(PixelScene scene) => XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()))
        .Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value).ToArray();
}
