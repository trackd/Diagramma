using System.Globalization;
using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

[Collection(SerialImaging.Name)]
public sealed class CartesianDataLabelTests {
    private const string Body = "xychart\nx-axis [A,B,C]\ny-axis 0 --> 10\nbar [3,6,9]";

    public static TheoryData<bool, bool, bool> Modes() {
        var result = new TheoryData<bool, bool, bool>();
        foreach (bool modern in new[] { false, true }) {
            foreach (bool horizontal in new[] { false, true }) {
                foreach (bool outside in new[] { false, true })
                    result.Add(modern, horizontal, outside);
            }
        }

        return result;
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void BarLabels_UseTheAuthoredPlacementAndRemainInsideThePlot(bool modern, bool horizontal, bool outside) {
        using var context = new MermaidParserContext();
        string source = Source("'showDataLabel':true,'showDataLabelOutsideBar':" + (outside ? "true" : "false"), horizontal);
        (PixelScene? scene, PixelSceneBuilder? builder) = Render(context, source, modern);
        GeometryLabel[] labels = ValueLabels(scene, builder);
        Assert.Equal(new[] { "3", "6", "9" }, labels.Select(label => label.Value));
        PixelCommand[] bars = builder.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle).ToArray();
        Assert.Equal(3, bars.Length);
        for (int i = 0; i < labels.Length; i++) {
            Assert.Equal(outside, horizontal ? labels[i].Left > bars[i].B.X : labels[i].Y + (labels[i].LineHeight / 2) < bars[i].A.Y);
            Assert.Equal(14, labels[i].FontSize);
        }
        AssertNoOverlap(labels);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(scene.GetSize(), (raster.Width, raster.Height));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MultipleBarSeries_LabelTheirOwnValuesInsteadOfTheFirstPlot(bool modern, bool horizontal) {
        using var context = new MermaidParserContext();
        string source = Source("'showDataLabel':true", horizontal).Replace("[A,B,C]", "[A,B]", StringComparison.Ordinal)
            .Replace("0 --> 10", "0 --> 100", StringComparison.Ordinal).Replace("bar [3,6,9]", "bar [20,40]\nbar [60,80]", StringComparison.Ordinal);
        (PixelScene? scene, PixelSceneBuilder? builder) = Render(context, source, modern);
        GeometryLabel[] labels = ValueLabels(scene, builder);
        Assert.Equal(new[] { "20", "40", "60", "80" }, labels.Select(label => label.Value));
        AssertNoOverlap(labels);
        Assert.Equal(2, scene.Chart!.Model.Series.Count);
        PixelCommand[] bars = builder.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle).ToArray();
        for (int i = 0; i < 2; i++) {
            Assert.False(labels[i].Left < bars[i + 2].B.X && labels[i].Left + labels[i].Width > bars[i + 2].A.X
                && labels[i].Y - (labels[i].LineHeight / 2) < bars[i + 2].B.Y && labels[i].Y + (labels[i].LineHeight / 2) > bars[i + 2].A.Y);
        }

        if (modern) {
            for (int i = 0; i < 2; i++)
                Assert.Equal(horizontal ? bars[i].B.X : bars[i].A.Y, horizontal ? labels[i].X : labels[i].Y, 3);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OutsideAtThePlotEdge_FallsBackInsideTheBar(bool horizontal) {
        using var context = new MermaidParserContext();
        string source = Source("'showDataLabel':true,'showDataLabelOutsideBar':true", horizontal)
            .Replace("[A,B,C]", "[A]", StringComparison.Ordinal).Replace("[3,6,9]", "[10]", StringComparison.Ordinal);
        (PixelScene? scene, PixelSceneBuilder? builder) = Render(context, source, true);
        GeometryLabel label = Assert.Single(ValueLabels(scene, builder));
        PixelCommand bar = Assert.Single(builder.Commands, command => command.Kind == PixelCommandKind.FillRectangle);
        Assert.Equal("10", label.Value);
        Assert.InRange(label.Left, bar.A.X, bar.B.X - label.Width);
        Assert.InRange(label.Y, bar.A.Y + (label.LineHeight / 2), bar.B.Y - (label.LineHeight / 2));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NegativeAndClippedValues_KeepTheirActualNumberAndSkipZeroArea(bool horizontal) {
        using var context = new MermaidParserContext();
        string source = Source("'showDataLabel':true,'showDataLabelOutsideBar':true", horizontal)
            .Replace("0 --> 10", "-10 --> 10", StringComparison.Ordinal).Replace("[3,6,9]", "[-20,0,20]", StringComparison.Ordinal);
        (PixelScene? scene, PixelSceneBuilder? builder) = Render(context, source, true);
        GeometryLabel[] labels = ValueLabels(scene, builder);
        Assert.Equal(new[] { "-20", "20" }, labels.Select(label => label.Value));
        AssertNoOverlap(labels);
        double[] x = [], y = [];
        Assert.Equal(3, scene.Chart!.Model.Series[0].Data.CopyTo(ref x, ref y));
        Assert.Equal(new double[] { -20, 0, 20 }, y.Take(3));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UniformFont_IsCappedByTheLogicalYLabelFontInBothOrientations(bool horizontal) {
        using var context = new MermaidParserContext();
        (PixelScene? scene, PixelSceneBuilder? builder) = Render(context, Source("'showDataLabel':true,'xAxis':{'labelFontSize':24},'yAxis':{'labelFontSize':10}", horizontal), true);
        GeometryLabel[] labels = ValueLabels(scene, builder);
        Assert.Equal(3, labels.Length);
        Assert.All(labels, label => Assert.Equal(10, label.FontSize));
    }

    [Theory]
    [InlineData("'showDataLabel':false")]
    [InlineData("'showDataLabelOutsideBar':true")]
    public void DisabledAndOutsideOnlyOptions_PreserveTheDefaultDrawing(string settings) {
        using var context = new MermaidParserContext();
        PixelScene baseline = Render(context, Source(""), true).Scene;
        PixelScene actual = Render(context, Source(settings), true).Scene;
        Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
    }

    [Fact]
    public void LineOnlyPlots_DoNotAcquireBarValueLabelsOrWarnings() {
        using var context = new MermaidParserContext();
        PixelScene baseline = Render(context, Source("").Replace("bar [", "line [", StringComparison.Ordinal), true).Scene;
        PixelScene actual = Render(context, Source("'showDataLabel':true").Replace("bar [", "line [", StringComparison.Ordinal), true).Scene;
        Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
    }

    [Theory]
    [InlineData("'true'")]
    [InlineData("0")]
    [InlineData("[]")]
    [InlineData("{'bad':1}")]
    public void InvalidFlags_WarnAtTheirOriginalValueWithoutEnablingLabels(string value) {
        using var context = new MermaidParserContext();
        string source = Source("'showDataLabel':" + value);
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
        Assert.Equal(value, document.Text(diagnostic.Span).ToString());
        PixelScene baseline = Render(context, Source(""), true).Scene;
        Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions()), SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }

    [Fact]
    public void AllUnfitLabels_ReportOneValueSpannedWarningAndKeepTheData() {
        using var context = new MermaidParserContext();
        string source = Source("'showDataLabel':true").Replace("0 --> 10", "0 --> 1000", StringComparison.Ordinal)
            .Replace("[3,6,9]", "[0.01,0.02,0.03]", StringComparison.Ordinal);
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        _ = OrNull.Arrange(document, options);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal("true", document.Text(diagnostic.Span).ToString());
        Assert.Equal(3, scene.Chart!.Model.Series[0].Data.Count);
        Assert.Equal(source, document.SourceText);
    }

    [Fact]
    public void NullMerges_PreserveEnabledLabelsAndAccessibilityMetadata() {
        using var context = new MermaidParserContext();
        string source = "---\nconfig: {xyChart: {showDataLabel: true}}\n---\n" + Source("'showDataLabel':null") + "\naccTitle: Data overview\naccDescr: Three observations";
        (PixelScene? scene, PixelSceneBuilder? builder) = Render(context, source, true);
        Assert.Equal(3, ValueLabels(scene, builder).Length);
        Assert.Equal("Data overview", scene.AccessibleTitle);
        Assert.Equal("Three observations", scene.AccessibleDescription);
        (PixelScene Scene, PixelSceneBuilder Builder) reset = Render(context, Source(""), true);
        Assert.Empty(ValueLabels(reset.Scene, reset.Builder));
    }

    [Theory]
    [InlineData(false, "'xyChart':{'dataLabelColor':'#123456'}", 0x123456)]
    [InlineData(true, "'xyChart':{'dataLabelColor':'#123456'}", 0x123456)]
    [InlineData(false, "'xyChartDataLabelColor':'#234567'", 0x234567)]
    [InlineData(true, "'xyChartDataLabelColor':'#234567'", 0x234567)]
    [InlineData(false, "'xyChartDataLabelColor':'#345678','xyChart':{'dataLabelColor':'#123456'}", 0x345678)]
    [InlineData(true, "'xyChartDataLabelColor':'#345678','xyChart':{'dataLabelColor':'#123456'}", 0x345678)]
    public void AuthoredDataLabelInk_UsesExistingAliasPrecedence(bool modern, string variables, int color) {
        using var context = new MermaidParserContext();
        string source = "%%{init:{'themeVariables':{" + variables + "}}}%%\n" + Source("'showDataLabel':true");
        (PixelScene? scene, PixelSceneBuilder? builder) = Render(context, source, modern);
        GeometryLabel[] labels = ValueLabels(scene, builder);
        Assert.Equal(3, labels.Length);
        Assert.All(labels, label => Assert.Equal(color, label.Color));
    }

    /// <summary>A value in its bar takes the theme's text colour where it reads there (diagram-xychart theme/table.ts).</summary>
    [Fact]
    public void DataLabelInk_IsTheThemesText() {
        using var context = new MermaidParserContext();
        (PixelScene? scene, PixelSceneBuilder? builder) = Render(context, Source("'showDataLabel':true"), true);
        GeometryLabel[] labels = ValueLabels(scene, builder);
        Assert.Equal(3, labels.Length);
        Assert.All(labels, label => Assert.Equal(DiagramTheme.Default.Text, label.Color));
    }

    [Fact]
    public void HostDataLabelInk_WithSourceThemeOptOut_AppliesOnlyToValueLabels() {
        using var context = new MermaidParserContext();
        string source = "%%{init:{'themeVariables':{'xyChart':{'dataLabelColor':'#123456'}}}}%%\n" + Source("'showDataLabel':true");
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { Theme = DiagramTheme.Default with { XyChartDataLabel = 0x456789 } };
        PixelScene scene = Assert.IsType<PixelScene>(SceneParser.Arrange(document, options));
        Assert.True(CartesianLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out _));
        GeometryLabel[] labels = ValueLabels(scene, builder);
        Assert.Equal(3, labels.Length);
        Assert.All(labels, label => Assert.Equal(0x456789, label.Color));
        Assert.NotEqual(0x456789, Assert.Single(builder.Labels, label => label.Value == "0").Color);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0x1000000)]
    public void InvalidHostDataLabelInk_IsRejectedBeforeDrawing(int color) {
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Arrange(Body,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default with { XyChartDataLabel = color } }));
    }

    [Fact]
    public void NearbyLineSegments_TriggerAClearAlternativeToOutsidePlacement() {
        using var context = new MermaidParserContext();
        string source = Source("'showDataLabel':true,'showDataLabelOutsideBar':true").Replace("[A,B,C]", "[A,B]", StringComparison.Ordinal)
            .Replace("bar [3,6,9]", "bar [5,5]\nline [5.1,5.1]", StringComparison.Ordinal);
        (PixelScene? scene, PixelSceneBuilder? builder) = Render(context, source, true);
        GeometryLabel[] labels = ValueLabels(scene, builder);
        Assert.Equal(new[] { "5", "5" }, labels.Select(label => label.Value));
        PixelCommand[] bars = builder.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle).ToArray();
        for (int i = 0; i < labels.Length; i++)
            Assert.True(labels[i].Y - (labels[i].LineHeight / 2) > bars[i].A.Y);
        AssertNoOverlap(labels);
    }

    [Fact]
    public void NumericLabels_UseInvariantFormattingRegardlessOfHostCulture() {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");
            using var context = new MermaidParserContext();
            (PixelScene? scene, PixelSceneBuilder? builder) = Render(context, Source("'showDataLabel':true").Replace("[3,6,9]", "[1.25,2.5,9.5]", StringComparison.Ordinal), true);
            Assert.Equal(new[] { "1.25", "2.5", "9.5" }, ValueLabels(scene, builder).Select(label => label.Value));
        }
        finally {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void InvalidOutsideFlag_DoesNotDisableTheValidShowFlag() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("'showDataLabel':true,'showDataLabelOutsideBar':0"));
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelScene scene = Assert.IsType<PixelScene>(SceneParser.Arrange(document, options));
        Assert.True(CartesianLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out _));
        Assert.Equal(3, ValueLabels(scene, builder).Length);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal("0", document.Text(diagnostic.Span).ToString());
    }

    [Fact]
    public void WarmedDataLabelFlags_AllocateNothingAndResetWithTheirSourceSpan() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("'showDataLabel':true,'showDataLabelOutsideBar':true"));
        _ = CartesianConfiguration.CartesianVisibility(document);
        ThemeReader.CartesianVisibilityValues settings = default;
        void Read() {
            settings = CartesianConfiguration.CartesianVisibility(document);
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.True(settings.ShowDataLabels);
        Assert.True(settings.OutsideDataLabels);
        Assert.Equal("true", document.Text(settings.DataLabelSpan).ToString());
        MermaidDocument reset = context.ParseReused(Source("'showDataLabel':false"));
        ThemeReader.CartesianVisibilityValues defaults = CartesianConfiguration.CartesianVisibility(reset);
        Assert.False(defaults.ShowDataLabels);
        Assert.Null(defaults.OutsideDataLabels);
        Assert.Equal("false", reset.Text(defaults.DataLabelSpan).ToString());
    }

    private static void AssertNoOverlap(GeometryLabel[] labels) {
        for (int i = 0; i < labels.Length; i++) {
            for (int j = i + 1; j < labels.Length; j++) {
                Assert.False(labels[i].Left < labels[j].Left + labels[j].Width && labels[j].Left < labels[i].Left + labels[i].Width
                    && MathF.Abs(labels[i].Y - labels[j].Y) < (labels[i].LineHeight + labels[j].LineHeight) / 2);
            }
        }
    }
    private static GeometryLabel[] ValueLabels(PixelScene scene, PixelSceneBuilder builder) {
        (Vector2 min, Vector2 max) = scene.Chart!.Plot;
        return builder.Labels.Where(label => label.Left >= min.X && label.Left + label.Width <= max.X
            && label.Y - (label.LineHeight / 2) >= min.Y && label.Y + (label.LineHeight / 2) <= max.Y).ToArray();
    }
    private static string Source(string settings, bool horizontal = false) => "%%{init:{'xyChart':{'width':700,'height':500" + (settings.Length == 0 ? "" : "," + settings) + "}}}%%\n" + (horizontal ? Body.Replace("xychart\n", "xychart horizontal\n", StringComparison.Ordinal) : Body);
    private static (PixelScene Scene, PixelSceneBuilder Builder) Render(MermaidParserContext context, string source, bool modern) {
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        PixelScene scene = Assert.IsType<PixelScene>(SceneParser.Arrange(document, options));
        Assert.True(CartesianLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 _));
        Assert.Empty(document.Diagnostics.ToArray());
        return (scene, builder);
    }
}
