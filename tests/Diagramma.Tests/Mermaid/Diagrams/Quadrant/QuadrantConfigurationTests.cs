using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Diagramma.Charts;

namespace Diagramma.Tests.Mermaid.Diagrams.Quadrant;

[Collection(SerialImaging.Name)]
public sealed class QuadrantConfigurationTests {
    private const string Empty = "quadrantChart\ntitle Priorities\nx-axis Low reach --> High reach\ny-axis Low value --> High value\nquadrant-1 Plan\nquadrant-2 Review\nquadrant-3 Stop\nquadrant-4 Maintain";
    private const string Body = Empty + "\nA: [0.25, 0.75]\nB: [0.75, 0.25]";
    private static string Init(string settings, string body = Body) => "%%{init: {\"quadrantChart\": {" + settings + "}}}%%\n" + body;
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LabelsWrapAsMermaid13Does(bool modern) {
        // Mermaid 13 (diagram-quadrant layout/layout.ts): a lone x start label is start-anchored at the square's left edge
        // and wraps at 0.9 of the whole side; a quadrant label wraps at 0.9 of its half; a point label never wraps.
        string words = string.Join(' ', Enumerable.Repeat("word", 40));
        string source = $"quadrantChart\nx-axis Start\nquadrant-1 {words}\nP {words}: [0.5, 0.5]";
        (PixelScene _, PixelSceneBuilder? builder, Vector2 _, XElement? svg) = Arrange(source, modern);
        (Vector2 min, Vector2 max) = Plot(svg);
        GeometryLabel start = Label(builder, "Start");
        Near(min.X, start.Left);
        GeometryLabel[] quarter = [.. builder.Labels.Where(label => label.Value.StartsWith("word", StringComparison.Ordinal))];
        Assert.True(quarter.Length > 1);
        Assert.All(quarter, line => Assert.True(line.Width <= ((max.X - min.X) / 2 * 0.9f) + 0.5f));
        Assert.Single(builder.Labels, label => label.Value == "P " + words);
    }

    private static (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, XElement Svg) Arrange(string source, bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.True(QuadrantLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        PixelScene scene = builder.Build(size.X, size.Y);
        return (scene, builder, size, XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!);
    }
    private static float Number(XElement element, string name) => float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);
    private static (Vector2 Min, Vector2 Max) Plot(XElement svg) {
        XElement[] rectangles = svg.Descendants().Where(element => element.Name.LocalName == "rect" && (string?)element.Attribute("fill") is { } fill && fill != "none" && (string?)element.Attribute("width") != "100%").ToArray();
        Assert.Equal(4, rectangles.Length);
        return (new(rectangles.Min(item => Number(item, "x")), rectangles.Min(item => Number(item, "y"))),
            new(rectangles.Max(item => Number(item, "x") + Number(item, "width")), rectangles.Max(item => Number(item, "y") + Number(item, "height"))));
    }
    private static GeometryLabel Label(PixelSceneBuilder builder, string value) => Assert.Single(builder.Labels, label => label.Value == value);
    private static void Near(float expected, float actual) => Assert.InRange(MathF.Abs(expected - actual), 0, 0.02f);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CanvasDimensions_AllowRectangularPlotsAndPreserveNormalizedPointPositions(bool modern) {
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, XElement Svg) actual = Arrange(Init("\"chartWidth\":900,\"chartHeight\":360"), modern);
        (Vector2 Min, Vector2 Max) plot = Plot(actual.Svg);
        Assert.True(plot.Max.X - plot.Min.X > 2 * (plot.Max.Y - plot.Min.Y));
        XElement[] circles = actual.Svg.Descendants().Where(element => element.Name.LocalName == "circle").ToArray();
        Assert.Equal(2, circles.Length);
        // Mermaid 13 draws the last-declared point first, so the first is on top (render/render.ts drawPoints).
        Near(plot.Min.X + ((plot.Max.X - plot.Min.X) * 0.25f), Number(circles[1], "cx"));
        Near(plot.Max.Y - ((plot.Max.Y - plot.Min.Y) * 0.75f), Number(circles[1], "cy"));
        Near(plot.Min.X + ((plot.Max.X - plot.Min.X) * 0.75f), Number(circles[0], "cx"));
        Near(plot.Max.Y - ((plot.Max.Y - plot.Min.Y) * 0.25f), Number(circles[0], "cy"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AxisSides_HonorEmptyChartPositionsAndForceTheXAxisBelowPoints(bool modern) {
        const string settings = "\"xAxisPosition\":\"top\",\"yAxisPosition\":\"right\"";
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, XElement Svg) empty = Arrange(Init(settings, Empty), modern);
        (Vector2 Min, Vector2 Max) plot = Plot(empty.Svg);
        Assert.True(Label(empty.Builder, "Low reach").Y < plot.Min.Y);
        Assert.True(Label(empty.Builder, "High value").X > plot.Max.X);
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, XElement Svg) populated = Arrange(Init(settings), modern);
        (Vector2 Min, Vector2 Max) withPoints = Plot(populated.Svg);
        Assert.True(Label(populated.Builder, "Low reach").Y > withPoints.Max.Y);
        Assert.True(Label(populated.Builder, "High value").X > withPoints.Max.X);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SourceFontsAndPointRadius_RespectRoleMetricsAndInlineOverrides(bool modern) {
        string source = Init("\"titleFontSize\":30,\"xAxisLabelFontSize\":18,\"yAxisLabelFontSize\":20,\"quadrantLabelFontSize\":22,\"pointLabelFontSize\":14,\"pointRadius\":9", Body.Replace("B: [0.75, 0.25]", "B: [0.75, 0.25] radius: 3", StringComparison.Ordinal));
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, XElement Svg) actual = Arrange(source, modern);
        foreach ((string? value, int size) in new[] { ("Priorities", 30), ("Low reach", 18), ("High value", 20), ("Plan", 22), ("A", 14) })
            Assert.Equal(size, Label(actual.Builder, value).FontSize);
        XElement[] circles = actual.Svg.Descendants().Where(element => element.Name.LocalName == "circle").ToArray();
        // The last-declared point is drawn first.
        Assert.Equal(9, Number(circles[1], "r"));
        Assert.Equal(3, Number(circles[0], "r"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TitleAndQuadrantPadding_ReserveActualSpaceInsideConfiguredDimensions(bool modern) {
        const string dimensions = "\"chartWidth\":700,\"chartHeight\":500,";
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, XElement Svg) titleSmall = Arrange(Init(dimensions + "\"titlePadding\":0"), modern);
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, XElement Svg) titleLarge = Arrange(Init(dimensions + "\"titlePadding\":20"), modern);
        Near(20, Label(titleLarge.Builder, "Priorities").Y - Label(titleSmall.Builder, "Priorities").Y);
        Near(40, Plot(titleLarge.Svg).Min.Y - Plot(titleSmall.Svg).Min.Y);
        Assert.Equal(titleSmall.Size, titleLarge.Size);
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, XElement Svg) small = Arrange(Init(dimensions + "\"quadrantPadding\":10"), modern);
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, XElement Svg) large = Arrange(Init(dimensions + "\"quadrantPadding\":30"), modern);
        (Vector2 Min, Vector2 Max) before = Plot(small.Svg);
        (Vector2 Min, Vector2 Max) after = Plot(large.Svg);
        Near(20, after.Min.X - before.Min.X);
        Near(20, after.Min.Y - before.Min.Y);
        Near(-20, after.Max.X - before.Max.X);
        Near(-20, after.Max.Y - before.Max.Y);
        Assert.Equal(small.Size, large.Size);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AxisAndPointPadding_SeparateTheCorrectLabelsWithoutChangingTheirText(bool modern) {
        const string dimensions = "\"chartWidth\":700,\"chartHeight\":500,";
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, XElement Svg) small = Arrange(Init(dimensions + "\"xAxisLabelPadding\":5,\"yAxisLabelPadding\":5"), modern);
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, XElement Svg) large = Arrange(Init(dimensions + "\"xAxisLabelPadding\":25,\"yAxisLabelPadding\":25"), modern);
        Near(20, Label(large.Builder, "Low reach").Y - Plot(large.Svg).Max.Y - (Label(small.Builder, "Low reach").Y - Plot(small.Svg).Max.Y));
        Near(20, Plot(large.Svg).Min.X - Label(large.Builder, "Low value").X - (Plot(small.Svg).Min.X - Label(small.Builder, "Low value").X));
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, XElement Svg) close = Arrange(Init("\"pointTextPadding\":0,\"quadrantTextTopPadding\":5"), modern);
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, XElement Svg) spaced = Arrange(Init("\"pointTextPadding\":12,\"quadrantTextTopPadding\":25"), modern);
        Near(12, Label(spaced.Builder, "A").Y - Label(close.Builder, "A").Y);
        Near(20, Label(spaced.Builder, "Plan").Y - Label(close.Builder, "Plan").Y);
        Assert.Equal(close.Builder.Labels.Select(label => label.Value), spaced.Builder.Labels.Select(label => label.Value));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BorderWidths_UseAuthoredPixelsAndCanBeDisabled(bool modern) {
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, XElement Svg) actual = Arrange(Init("\"quadrantExternalBorderStrokeWidth\":4,\"quadrantInternalBorderStrokeWidth\":2"), modern);
        Assert.Contains(actual.Svg.Descendants(), element => element.Name.LocalName == "rect" && (string?)element.Attribute("fill") == "none" && (string?)element.Attribute("stroke-width") == "4");
        Assert.Equal(2, actual.Svg.Descendants().Count(element => element.Name.LocalName == "line" && (string?)element.Attribute("stroke-width") == "2"));
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, XElement Svg) hidden = Arrange(Init("\"quadrantExternalBorderStrokeWidth\":0,\"quadrantInternalBorderStrokeWidth\":0"), modern);
        Assert.DoesNotContain(hidden.Svg.Descendants(), element => element.Attribute("stroke-width") is not null && Number(element, "stroke-width") > 0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ZeroFontsAndRadius_HidePaintWithoutLosingPointMetadataOrBreakingCpuRendering(bool modern) {
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, XElement Svg) actual = Arrange(Init("\"titleFontSize\":0,\"xAxisLabelFontSize\":0,\"yAxisLabelFontSize\":0,\"quadrantLabelFontSize\":0,\"pointLabelFontSize\":0,\"pointRadius\":0"), modern);
        Assert.DoesNotContain(actual.Builder.Labels, label => label.FontSize > 0);
        var content = new QuadrantContent { Look = new() { Metrics = new QuadrantMetrics { PointRadius = 0, PointFontSize = 0 } } };
        content.Items.Add(new QuadrantItem("A", 0.25, 0.75));
        content.Items.Add(new QuadrantItem("B", 0.75, 0.25));
        var view = ChartView.Create(new ChartModel { Content = content }, new ChartSettings());
        var seen = new SortedDictionary<int, string>();
        (int width, int height) = view.Scene.GetSize();
        for (int y = 0; y < height; y += 4) {
            for (int x = 0; x < width; x += 4) {
                if (view.HitTest(new Vector2(x, y)) is { } hit)
                    seen[hit.Index] = view.DescribeX(hit);
            }
        }
        Assert.Equal(new[] { "A", "B" }, seen.Values);
        foreach (XElement? circle in actual.Svg.Descendants().Where(element => element.Name.LocalName == "circle"))
            Assert.Equal(0, Number(circle, "r"));
        var raster = new RgbaRaster();
        actual.Scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.True(raster.Width > 0 && raster.Height > 0);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("{}")]
    public void InvalidDimensions_WarnAndRetainTheDefault(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"chartWidth\":" + value + ",\"chartHeight\":600"));
        QuadrantMetrics? metrics = QuadrantConfiguration.QuadrantGeometry(document);
        Assert.NotNull(metrics);
        Assert.Null(metrics.Value.Width);
        Assert.Equal(600, metrics.Value.Height);
        Assert.Single(document.Diagnostics.ToArray());
    }

    /// <summary>
    /// Mermaid 13 takes any non-negative number (diagram-quadrant config.ts, NON_NEGATIVE): a large font or radius is drawn as
    /// written, and only a length past the largest raster is held to it with a warning ("configuration numbers").
    /// </summary>
    [Fact]
    public void LargeValues_AreTakenAsWrittenUpToTheConfigurationRanges() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"titleFontSize\":300,\"pointRadius\":1200,\"quadrantExternalBorderStrokeWidth\":80,\"chartWidth\":20000"));
        QuadrantMetrics metrics = QuadrantConfiguration.QuadrantGeometry(document)!.Value;
        Assert.Equal(300, metrics.TitleFontSize);
        Assert.Equal(1200, metrics.PointRadius);
        Assert.Equal(80, metrics.ExternalBorderWidth);
        Assert.Equal(16_384, metrics.Width);
        Assert.Equal(DiagnosticCode.ValueOutOfRange, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Fact]
    public void InvalidMetricsAndSides_WarnForEachOptionAndRetainDefaults() {
        string[] numeric = ["chartWidth", "chartHeight", "titleFontSize", "titlePadding", "quadrantPadding", "xAxisLabelPadding", "yAxisLabelPadding", "xAxisLabelFontSize", "yAxisLabelFontSize", "quadrantLabelFontSize", "quadrantTextTopPadding", "pointTextPadding", "pointLabelFontSize", "pointRadius", "quadrantInternalBorderStrokeWidth", "quadrantExternalBorderStrokeWidth"];
        foreach (string key in numeric.Concat(["xAxisPosition", "yAxisPosition"])) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(Init("\"" + key + "\":true"));
            Assert.Null(QuadrantConfiguration.QuadrantGeometry(document));
            Assert.Single(document.Diagnostics.ToArray());
        }
    }

    [Fact]
    public void NumericStringsAndNullOverrides_PreserveIndependentSettings() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"chartWidth\":\"720.5\",\"pointRadius\":0")
            .Replace("quadrantChart\ntitle", "%%{init: {\"quadrantChart\":{\"chartWidth\":null,\"chartHeight\":360}}}%%\nquadrantChart\ntitle", StringComparison.Ordinal));
        QuadrantMetrics? metrics = QuadrantConfiguration.QuadrantGeometry(document);
        Assert.NotNull(metrics);
        Assert.Equal(720.5f, metrics.Value.Width);
        Assert.Equal(360, metrics.Value.Height);
        Assert.Equal(0, metrics.Value.PointRadius);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TinyCanvas_CornerPointLabelsHangUnderTheirPointsInsideTheDrawing(bool modern) {
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, XElement Svg) actual = Arrange(Init("\"chartWidth\":0,\"chartHeight\":0,\"pointRadius\":12",
            Empty + "\nSearch: [0, 1]\nReports: [1, 0]"), modern);
        // Mermaid 13 hangs a point's label 5 below its centre whatever else is there (diagram-quadrant layout/layout.ts points);
        // a corner label is kept in the square rather than run off it.
        foreach (string name in (string[])["Search", "Reports"]) {
            GeometryLabel point = Label(actual.Builder, name);
            Assert.True(point.Left >= 0 && point.Left + point.Width <= actual.Size.X && point.Y + (point.FontSize / 2) <= actual.Size.Y, name);
        }
        Assert.True(actual.Size.X > 100 && actual.Size.Y > 100);
    }
    /// <summary>
    /// Mermaid 13's view box and square for the campaigns chart with one setting changed, as 13.0.0 draws them in Edge
    /// (diagram-quadrant layout/layout.ts square, render/render.ts bounds): the square is what the chart's width and height
    /// leave after the padding, the axis bands and the title band, and the view box grows over a title wider than the chart.
    /// </summary>
    [Theory]
    [InlineData("", 500, 500, 31, 45, 464, 424)]
    [InlineData("chartWidth: 300", 340, 500, 51, 45, 264, 424)]
    [InlineData("chartHeight: 700", 500, 700, 31, 45, 464, 624)]
    [InlineData("titleFontSize: 32", 542, 500, 52, 57, 464, 412)]
    [InlineData("titlePadding: 30", 500, 500, 31, 85, 464, 384)]
    [InlineData("quadrantPadding: 25", 500, 500, 51, 65, 424, 384)]
    [InlineData("yAxisLabelPadding: 20", 500, 500, 61, 45, 434, 424)]
    [InlineData("yAxisLabelFontSize: 9", 500, 500, 24, 45, 471, 424)]
    [InlineData("yAxisPosition: right", 500, 500, 5, 45, 464, 424)]
    [InlineData("pointRadius: 12", 500, 500, 31, 45, 464, 424)]
    public void Settings_DrawMermaid13sViewBoxAndSquare(string setting, float width, float height, float left, float top, float side, float tall) {
        string source = (setting.Length == 0 ? "" : "---\nconfig:\n  quadrantChart:\n    " + setting + "\n---\n") + Campaigns;
        foreach (bool modern in (ReadOnlySpan<bool>)[true, false]) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, XElement Svg) actual = Arrange(source, modern);
            (Vector2 min, Vector2 max) = Plot(actual.Svg);
            // Text is measured with the embedded face, so a title past the chart's edge may differ by a pixel or two.
            Assert.InRange(MathF.Abs(actual.Size.X - width), 0, 2);
            Assert.InRange(MathF.Abs(actual.Size.Y - height), 0, 1);
            Assert.InRange(MathF.Abs(min.X - left), 0, 1.01f);
            Assert.InRange(MathF.Abs(min.Y - top), 0, 0.01f);
            Assert.InRange(MathF.Abs(max.X - min.X - side), 0, 0.01f);
            Assert.InRange(MathF.Abs(max.Y - min.Y - tall), 0, 0.01f);
        }
    }

    /// <summary>
    /// A chart too small for its square: Mermaid 13 clamps the square to nothing and draws every point on one line, and v12
    /// drew a negative size; it is held to 4 em each way (deliberate-differences.json, quadrant charts).
    /// </summary>
    [Fact]
    public void SquareTheChartLeavesNoRoomFor_IsHeldToFourEm() {
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, XElement Svg) actual = Arrange("---\nconfig:\n  quadrantChart:\n    chartHeight: 60\n    chartWidth: 40\n---\n" + Campaigns, true);
        (Vector2 min, Vector2 max) = Plot(actual.Svg);
        Near(64, max.X - min.X);
        Near(64, max.Y - min.Y);
    }

    private const string Campaigns = "quadrantChart\n    title Reach and engagement of campaigns\n    x-axis Low Reach --> High Reach\n"
        + "    y-axis Low Engagement --> High Engagement\n    quadrant-1 We should expand\n    quadrant-2 Need to promote\n"
        + "    quadrant-3 Re-evaluate\n    quadrant-4 May be improved\n    Campaign A: [0.3, 0.6]\n    Campaign B: [0.45, 0.23]\n"
        + "    Campaign C: [0.57, 0.69]\n    Campaign D: [0.78, 0.34]\n    Campaign E: [0.40, 0.34]\n    Campaign F: [0.35, 0.78]";
}
