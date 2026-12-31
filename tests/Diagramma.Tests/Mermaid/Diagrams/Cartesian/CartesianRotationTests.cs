using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

[Collection(SerialImaging.Name)]
public sealed class CartesianRotationTests {
    private const string Body = "xychart\ntitle Rotation probe\nx-axis Months [January,February,March]\ny-axis Revenue 0 --> 10\nbar [2,8,4]";
    private static readonly string[] Categories = ["January", "February", "March"];

    public static TheoryData<bool, float> Angles() {
        var result = new TheoryData<bool, float>();
        foreach (bool modern in new[] { false, true }) {
            foreach (float angle in new[] { -90f, -45f, 45f, 90f })
                result.Add(modern, angle);
        }

        return result;
    }

    [Theory]
    [MemberData(nameof(Angles))]
    public void BottomLabels_RotateWithMeasuredDepthAndStayWithinTheFrame(bool modern, float angle) {
        using var context = new MermaidParserContext();
        string source = Source("'xAxis':{'labelRotation':" + angle.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}");
        PixelScene scene = Render(context, source, modern);
        GeometryLabel[] labels = Arrange(context, source, modern).Labels.Where(label => Categories.Contains(label.Value)).ToArray();
        Assert.Equal(Categories, labels.Select(label => label.Value));
        Assert.All(labels, label => {
            Assert.Equal(angle, label.Rotation);
            (Vector2 min, Vector2 max) = Bounds(label);
            Assert.InRange(min.X, 0, 700);
            Assert.InRange(max.X, min.X, 700);
            Assert.True(min.Y >= scene.Chart!.Plot.Max.Y);
            Assert.InRange(max.Y, min.Y, 500);
        });
        PixelScene baseline = Render(context, Source(""), modern);
        Assert.True(scene.Chart!.Plot.Max.Y < baseline.Chart!.Plot.Max.Y);
        Assert.Equal(baseline.Chart.Plot.Min, scene.Chart.Plot.Min);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(scene.GetSize(), (raster.Width, raster.Height));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void LeftAndTopLabels_IgnoreRotationAsTheReferencesDo(bool modern, bool horizontal) {
        using var context = new MermaidParserContext();
        string settings = horizontal ? "'xAxis':{'labelRotation':45},'yAxis':{'labelRotation':-45}" : "'yAxis':{'labelRotation':45}";
        PixelScene baseline = Render(context, Source("", horizontal), modern);
        PixelScene actual = Render(context, Source(settings, horizontal), modern);
        Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("91")]
    [InlineData("-91")]
    [InlineData("180")]
    [InlineData("'1e100'")]
    public void FiniteAnglesOutsideTheRange_NormalizeToZeroWithoutWarnings(string value) {
        using var context = new MermaidParserContext();
        PixelScene baseline = Render(context, Source(""), true);
        PixelScene actual = Render(context, Source("'xAxis':{'labelRotation':" + value + "}"), true);
        Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
    }

    [Theory]
    [InlineData("'NaN'")]
    [InlineData("'45deg'")]
    [InlineData("true")]
    [InlineData("[]")]
    [InlineData("{'bad':1}")]
    public void InvalidAngles_WarnAtTheOriginalValueAndKeepTheDefault(string value) {
        using var context = new MermaidParserContext();
        string source = Source("'xAxis':{'labelRotation':" + value + "}");
        MermaidDocument document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
        Assert.Equal(value, document.Text(diagnostic.Span).ToString());
        Assert.Equal(source, document.SourceText);
    }

    [Fact]
    public void SignedStringsNullMergesAndPaletteOptOut_PreserveTheAuthoredAngle() {
        using var context = new MermaidParserContext();
        string source = "---\nconfig: {xyChart: {xAxis: {labelRotation: '-4.5e1'}}}\n---\n%%{init:{\"xyChart\":{\"xAxis\":{\"labelRotation\":null}}}}%%\n" + Body;
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { Theme = DiagramTheme.Default };
        Assert.NotNull(MermaidDiagram.Arrange(document, options));
        Assert.True(CartesianLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out _));
        Assert.All(builder.Labels.Where(label => Categories.Contains(label.Value)), label => Assert.Equal(-45, label.Rotation));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(source, document.SourceText);
    }

    [Fact]
    public void VerticalLabels_KeepLongCategoryNamesVisibleInANarrowChart() {
        using var context = new MermaidParserContext();
        string source = Source("'xAxis':{'labelRotation':90}")
            .Replace("January,February,March", "JanuaryReportingInterval,FebruaryReportingInterval,MarchReportingInterval", StringComparison.Ordinal)
            .Replace("'width':700", "'width':300", StringComparison.Ordinal);
        PixelScene scene = Render(context, source, true);
        GeometryLabel[] labels = Arrange(context, source, true).Labels.Where(label => label.Rotation == 90).ToArray();
        Assert.Equal(new[] { "JanuaryReportingInterval", "FebruaryReportingInterval", "MarchReportingInterval" }, labels.Select(label => label.Value));
        Assert.All(labels, label => {
            (Vector2 min, Vector2 max) = Bounds(label);
            Assert.InRange(min.X, 0, 300);
            Assert.InRange(max.X, min.X, 300);
            Assert.InRange(min.Y, scene.Chart!.Plot.Max.Y, 500);
            Assert.InRange(max.Y, min.Y, 500);
        });
    }

    [Fact]
    public void ASubsequentZeroAngle_ClearsTheMergedRotationAndWarmedReadsAllocateNothing() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("'xAxis':{'labelRotation':-45}"));
        _ = CartesianConfiguration.CartesianVisibility(document);
        float current = 0;
        void Read() {
            current = CartesianConfiguration.CartesianVisibility(document).Typography!.X.LabelRotation;
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.Equal(-45, current);
        PixelScene reset = Render(context, "---\nconfig: {xyChart: {xAxis: {labelRotation: 45}}}\n---\n" + Source("'xAxis':{'labelRotation':0}"), true);
        PixelScene baseline = Render(context, Source(""), true);
        Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions()), SvgEncoder.EncodeToString(reset, new RasterOptions()));
    }

    private static (Vector2 Min, Vector2 Max) Bounds(GeometryLabel label) {
        float halfHeight = label.LineHeight / 2;
        var matrix = Matrix3x2.CreateRotation(label.Rotation * MathF.PI / 180, new(label.X, label.Y));
        var a = Vector2.Transform(new(label.Left, label.Y - halfHeight), matrix);
        var b = Vector2.Transform(new(label.Left + label.Width, label.Y - halfHeight), matrix);
        var c = Vector2.Transform(new(label.Left + label.Width, label.Y + halfHeight), matrix);
        var d = Vector2.Transform(new(label.Left, label.Y + halfHeight), matrix);
        return (Vector2.Min(Vector2.Min(a, b), Vector2.Min(c, d)), Vector2.Max(Vector2.Max(a, b), Vector2.Max(c, d)));
    }
    private static string Source(string settings, bool horizontal = false) => "%%{init:{'xyChart':{'width':700,'height':500" + (settings.Length == 0 ? "" : "," + settings) + "}}}%%\n" + (horizontal ? Body.Replace("xychart\n", "xychart horizontal\n", StringComparison.Ordinal) : Body);
    private static PixelScene Render(MermaidParserContext context, string source, bool modern) {
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        Assert.Empty(document.Diagnostics.ToArray());
        return scene;
    }
    private static PixelSceneBuilder Arrange(MermaidParserContext context, string source, bool modern) {
        Assert.True(CartesianLayout.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, null, out PixelSceneBuilder? builder, out _));
        return builder;
    }
}
