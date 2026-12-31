using System.Globalization;
using System.Numerics;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

[Collection(SerialImaging.Name)]
public sealed class CartesianTypographyTests {
    private const string Body = "xychart\ntitle Typography probe\nx-axis Months [Jan,Feb,Mar]\ny-axis Revenue 0 --> 10\nbar \"Sales\" [2,8,4]\nline \"Trend\" [3,6,9]";
    private const string Fonts = "'titleFontSize':32,'legendFontSize':18,'xAxis':{'labelFontSize':22,'titleFontSize':26},'yAxis':{'labelFontSize':20,'titleFontSize':30}";

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AuthoredFonts_AreMeasuredAndPaintedOnTheirLogicalComponents(bool modern, bool horizontal) {
        using var context = new MermaidParserContext();
        PixelScene scene = Render(context, Source(Fonts, horizontal), modern);
        AssertFont(scene, "Typography probe", 32);
        AssertFont(scene, "Sales", 18);
        AssertFont(scene, "Trend", 18);
        AssertFont(scene, "Jan", 22);
        AssertFont(scene, "Months", 26);
        AssertFont(scene, "0", 20);
        AssertFont(scene, "Revenue", 30);
        Assert.Equal("Months", scene.Chart!.Model.XAxis.Title);
        Assert.Equal("Revenue", scene.Chart.Model.YAxis.Title);
        PixelScene baseline = Render(context, Source("", horizontal), modern);
        Assert.True(scene.Chart.Plot.Min.X > baseline.Chart!.Plot.Min.X);
        Assert.True(scene.Chart.Plot.Min.Y > baseline.Chart.Plot.Min.Y);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(scene.GetSize(), (raster.Width, raster.Height));
    }

    [Theory]
    [InlineData("titlePadding", 2)]
    [InlineData("legendPadding", 2)]
    [InlineData("xAxis':{'labelPadding", 2)]
    [InlineData("xAxis':{'titlePadding", 2)]
    [InlineData("yAxis':{'labelPadding", 2)]
    [InlineData("yAxis':{'titlePadding", 2)]
    public void Padding_IsMeasuredPerSideAndZeroRemainsExplicit(string key, int sides) {
        using var context = new MermaidParserContext();
        string close = key.Contains('{') ? "}" : "";
        PixelScene zero = Render(context, Source("'" + key + "':0" + close), true);
        PixelScene padded = Render(context, Source("'" + key + "':12" + close), true);
        (Vector2 Min, Vector2 Max) a = zero.Chart!.Plot;
        (Vector2 Min, Vector2 Max) b = padded.Chart!.Plot;
        float delta = key.StartsWith("yAxis", StringComparison.Ordinal) ? b.Min.X - a.Min.X
            : key == "titlePadding" ? b.Min.Y - a.Min.Y : key == "legendPadding" ? a.Max.X - b.Max.X : a.Max.Y - b.Max.Y;
        Assert.Equal(12 * sides, delta, 2);
    }

    [Theory]
    [InlineData("titleFontSize", "0")]
    [InlineData("titleFontSize", "0.5")]
    [InlineData("titleFontSize", "-1")]
    [InlineData("titleFontSize", "257")]
    [InlineData("legendFontSize", "'20px'")]
    [InlineData("legendFontSize", "true")]
    [InlineData("titlePadding", "-1")]
    [InlineData("titlePadding", "10001")]
    [InlineData("titlePadding", "[]")]
    [InlineData("titlePadding", "{'bad':1}")]
    public void InvalidOrOutOfBudgetMetrics_WarnAtTheValueAndKeepTheDefault(string key, string value) {
        using var context = new MermaidParserContext();
        PixelScene expected = Render(context, Source(""), true);
        string source = Source("'" + key + "':" + value);
        MermaidDocument document = context.ParseReused(source);
        PixelScene actual = Arrange(document, true);
        _ = Arrange(document, true);
        Assert.Equal(FlatSvg.EncodeToString(expected, new RasterOptions()), FlatSvg.EncodeToString(actual, new RasterOptions()));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
        Assert.Equal(value, document.Text(diagnostic.Span).ToString());
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [InlineData("' 24 '", 24)]
    [InlineData("'2.4e1'", 24)]
    [InlineData("'0x18'", 24)]
    [InlineData("'0b11000'", 24)]
    [InlineData("'0o30'", 24)]
    public void NumericStrings_UseSpanBasedConfigurationNumbers(string value, float expected) {
        using var context = new MermaidParserContext();
        PixelScene scene = Render(context, Source("'titleFontSize':" + value), true);
        AssertFont(scene, "Typography probe", expected);
    }

    [Fact]
    public void HiddenComponents_DoNotReserveAuthoredFontOrPaddingSpace() {
        using var context = new MermaidParserContext();
        const string hidden = "'showTitle':false,'showLegend':false,'xAxis':{'showTitle':false,'showLabel':false},'yAxis':{'showTitle':false,'showLabel':false}";
        PixelScene baseline = Render(context, Source(hidden), true);
        PixelScene actual = Render(context, Source("'titleFontSize':80,'titlePadding':80,'legendFontSize':80,'legendPadding':80," + hidden
            + ",'xAxis':{'showTitle':false,'showLabel':false,'titleFontSize':80,'titlePadding':80,'labelFontSize':80,'labelPadding':80},'yAxis':{'showTitle':false,'showLabel':false,'titleFontSize':80,'titlePadding':80,'labelFontSize':80,'labelPadding':80}"), true);
        Assert.Equal(baseline.Chart!.Plot, actual.Chart!.Plot);
        Assert.Equal(FlatSvg.EncodeToString(baseline, new RasterOptions()), FlatSvg.EncodeToString(actual, new RasterOptions()));
    }

    [Fact]
    public void SourceFormsAndHostFont_PreserveAbsoluteAuthoredSizesAndSemanticMetadata() {
        using var context = new MermaidParserContext();
        string source = "---\nconfig:\n  xyChart:\n    titleFontSize: 24\n    xAxis:\n      labelFontSize: 22\n---\n%%{init:{\"xyChart\":{\"titleFontSize\":null,\"xAxis\":{\"labelFontSize\":26}}}}%%\n" + Body;
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { Theme = DiagramTheme.Default, Font = new LabelFont { Size = 24 } }));
        AssertFont(scene, "Typography probe", 24);
        AssertFont(scene, "Jan", 26);
        AssertFont(scene, "0", 21);
        Assert.Equal("Typography probe", scene.AccessibleTitle);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(256)]
    public void FontBudgetEndpoints_AreAccepted(int size) {
        using var context = new MermaidParserContext();
        string source = Source("'titleFontSize':" + size).Replace("Typography probe", "T", StringComparison.Ordinal)
            .Replace("'width':700,'height':500", "'width':1600,'height':1200", StringComparison.Ordinal);
        PixelScene scene = Render(context, source, true);
        AssertFont(scene, "T", size);
    }

    [Fact]
    public void LargerTitle_WrapsAndStaysInsideItsConfiguredCanvas() {
        using var context = new MermaidParserContext();
        string source = Source("'titleFontSize':36,'titlePadding':8").Replace("Typography probe", "Readable heading that needs several lines", StringComparison.Ordinal)
            .Replace("'width':700,'height':500", "'width':300,'height':500", StringComparison.Ordinal);
        PixelScene scene = Render(context, source, true);
        Assert.True(CartesianLayout.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? builder, out _));
        GeometryLabel[] title = builder.Labels.Where(label => label.FontSize == 36).ToArray();
        Assert.True(title.Length > 1);
        Assert.Equal("Readable heading that needs several lines", string.Join(' ', title.Select(label => label.Value)));
        Assert.All(title, label => {
            Assert.InRange(label.Left, 0, 300);
            Assert.InRange(label.Left + label.Width, 0, 300);
            Assert.True(label.Y < scene.Chart!.Plot.Min.Y);
        });
    }

    [Fact]
    public void WarmedTypographySettings_ReuseTheirTypedValueWithoutAllocating() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(Fonts));
        CartesianTypography? first = CartesianConfiguration.CartesianVisibility(document).Typography;
        Assert.NotNull(first);
        CartesianTypography? current = null;
        void Read() {
            current = CartesianConfiguration.CartesianVisibility(document).Typography;
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.Same(first, current);
        Assert.Null(CartesianConfiguration.CartesianVisibility(context.ParseReused(Source(""))).Typography);
    }

    [Fact]
    public void MultilineLegend_UsesMeasuredRowsAndStaysInsideTheFrame() {
        // Mermaid 13: a name of several lines keeps its first line where one line sits and pushes the next row down by its
        // extra lines; the box stays right of the plot, inside the frame.
        using var context = new MermaidParserContext();
        string source = Source("'legendFontSize':20,'legendPadding':8").Replace("\"Sales\"", "\"Sales<br>for Q1\"", StringComparison.Ordinal);
        PixelScene scene = Render(context, source, true);
        Assert.True(CartesianLayout.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? builder, out _));
        GeometryLabel[] labels = builder.Labels.Where(label => label.FontSize == 20 && label.Value != "Typography probe").ToArray();
        Assert.Equal(new[] { "Sales", "for Q1", "Trend" }, labels.Select(label => label.Value));
        Assert.All(labels, label => {
            Assert.InRange(label.Left, scene.Chart!.Plot.Max.X, 700);
            Assert.InRange(label.Left + label.Width, 0, 700 - 8);
        });
        float extra = labels[1].Y - labels[0].Y;
        Assert.True(extra > 20);
        Assert.Equal(20 + extra + 10, labels[2].Y - labels[0].Y, 2);
    }

    [Fact]
    public void LegendWiderThanItsRoom_IsDroppedWhole() {
        // Mermaid 13 drops the legend whole when it does not fit beside the plot's reserved share; it never wraps a name.
        using var context = new MermaidParserContext();
        string source = Source("'legendFontSize':20,'legendPadding':8")
            .Replace("Sales", "Sales for a longer reporting interval", StringComparison.Ordinal)
            .Replace("'width':700,'height':500", "'width':300,'height':500", StringComparison.Ordinal);
        PixelScene scene = Render(context, source, true);
        Assert.True(CartesianLayout.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? builder, out _));
        Assert.DoesNotContain(builder.Labels, label => label.FontSize == 20 && label.Value != "Typography probe");
        Assert.Equal(new[] { "Sales for a longer reporting interval", "Trend" }, scene.Chart!.Model.Series.Select(series => series.Name));
    }

    [Fact]
    public void HostFace_IsRetainedForAuthoredMeasurementSvgAndCpuPainting() {
        using var context = new MermaidParserContext();
        var face = new HostFace();
        MermaidDocument document = context.ParseReused(Source("'titleFontSize':32,'legendFontSize':18,'xAxis':{'labelFontSize':22,'showTitle':false},'yAxis':{'labelFontSize':20,'showTitle':false}"));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Font = new LabelFont { Face = face } }));
        AssertFont(scene, "Typography probe", 32);
        AssertFont(scene, "Sales", 18);
        AssertFont(scene, "Jan", 22);
        AssertFont(scene, "0", 20);
        Assert.All(new float[] { 18, 20, 22, 32 }, size => Assert.Contains(size, face.Sizes));
        Assert.Contains("Host XY Sans", FlatSvg.EncodeToString(scene, new RasterOptions()));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.True(face.RasterCalls > 0);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private sealed class HostFace : ILabelFontFace {
        internal readonly HashSet<float> Sizes = [];
        internal int RasterCalls;
        public string Family => "Host XY Sans";
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) {
            Sizes.Add(size);
            return text.Length * size * ((decoration & LabelDecoration.Bold) != 0 ? 0.7f : 0.6f);
        }
        public LabelInkBounds GetInkBounds(in GeometryLabel label) =>
            new(new(label.Left, label.Y - (label.FontSize / 2)), new(label.Left + label.Width, label.Y + (label.FontSize / 2)));
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) {
            RasterCalls++;
            coverage.Fill(255);
        }
    }

    private static void AssertFont(PixelScene scene, string text, float size) {
        XElement label = Assert.Single(XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants().Where(element => element.Name.LocalName == "text" && element.Value == text));
        Assert.Equal(size.ToString(CultureInfo.InvariantCulture), label.Attribute("font-size")?.Value);
    }
    private static string Source(string settings, bool horizontal = false) => "%%{init:{'xyChart':{'width':700,'height':500" + (settings.Length == 0 ? "" : "," + settings) + "}}}%%\n" + (horizontal ? Body.Replace("xychart\n", "xychart horizontal\n", StringComparison.Ordinal) : Body);
    private static PixelScene Render(MermaidParserContext context, string source, bool modern) {
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Arrange(document, modern);
        Assert.Empty(document.Diagnostics.ToArray());
        return scene;
    }
    private static PixelScene Arrange(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
}
