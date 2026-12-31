using System.Xml.Linq;
using Diagramma.Charts;
using Diagramma.Imaging;
using Diagramma.Tests.Mermaid.Parsing.Configuration;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

[Collection(SerialImaging.Name)]
public sealed class CartesianVisibilityTests {
    private const string Body = "xychart\ntitle Visibility probe\nx-axis Months [Jan,Feb,Mar]\ny-axis Revenue 0 --> 10\nbar \"Sales\" [2,8,4]\nline \"Trend\" [3,6,9]";

    public static TheoryData<bool, bool> Appearances() => new() { { false, false }, { false, true }, { true, false }, { true, true } };

    [Theory]
    [MemberData(nameof(Appearances))]
    public void HiddenTitle_ReclaimsSpaceWithoutRemovingSemanticOrAccessibleTitle(bool modern, bool horizontal) {
        using var context = new MermaidParserContext();
        PixelScene baseline = Render(context, Init("'showTitle':true,'showLegend':true", horizontal), modern);
        PixelScene hidden = Render(context, Init("'showTitle':false,'showLegend':true", horizontal), modern);
        Assert.Contains("Visibility probe", Labels(baseline));
        Assert.DoesNotContain("Visibility probe", Labels(hidden));
        Assert.Equal("Visibility probe", hidden.Chart!.Model.Title);
        Assert.Equal("Visibility probe", hidden.AccessibleTitle);
        Assert.True(hidden.Chart.Plot.Min.Y < baseline.Chart!.Plot.Min.Y);
        Assert.Equal(baseline.Chart.Plot.Max, hidden.Chart.Plot.Max);
        Assert.Contains("Sales", Labels(hidden));
        Assert.Contains("Trend", Labels(hidden));
        Assert.Equal(new[] { "Sales", "Trend" }, hidden.Chart.Model.Series.Select(series => series.Name));
    }

    [Theory]
    [MemberData(nameof(Appearances))]
    public void HiddenLegend_ReclaimsSpaceAndPreservesNamedSeriesAndAxes(bool modern, bool horizontal) {
        using var context = new MermaidParserContext();
        PixelScene baseline = Render(context, Init("'showTitle':true,'showLegend':true", horizontal), modern);
        PixelScene hidden = Render(context, Init("'showTitle':true,'showLegend':false", horizontal), modern);
        Assert.DoesNotContain("Sales", Labels(hidden));
        Assert.DoesNotContain("Trend", Labels(hidden));
        Assert.Contains("Visibility probe", Labels(hidden));
        Assert.Contains("Months", Labels(hidden));
        Assert.Contains("Revenue", Labels(hidden));
        // Mermaid 13's legend sits right of the plot in every theme, so hiding it gives the plot width back.
        Assert.True(hidden.Chart!.Plot.Max.X > baseline.Chart!.Plot.Max.X);
        Assert.Equal(baseline.Chart.Plot.Min, hidden.Chart.Plot.Min);
        Assert.Equal(new[] { "Sales", "Trend" }, hidden.Chart.Model.Series.Select(series => series.Name));
        Assert.False(hidden.Chart.Model.ShowLegend);
        var raster = new RgbaRaster();
        hidden.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(hidden.GetSize(), (raster.Width, raster.Height));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HidingBoth_DoesNotResurrectTheFrontMatterCaption(bool modern) {
        using var context = new MermaidParserContext();
        string body = Body.Replace("title Visibility probe\n", "", StringComparison.Ordinal);
        string source = "---\ntitle: Front caption\nconfig: {xyChart: {width: 700, height: 500, showTitle: false, showLegend: false}}\n---\n" + body;
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Arrange(document, modern);
        Assert.DoesNotContain("Front caption", Labels(scene));
        Assert.DoesNotContain("Sales", Labels(scene));
        Assert.Equal("Front caption", scene.AccessibleTitle);
        Assert.Equal("Front caption", scene.Chart!.Model.Title);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void HiddenInlineTitle_PreservesExplicitAccessibilityMetadata() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'showTitle':false") + "\naccTitle: Screen reader title\naccDescr: Detailed meaning");
        PixelScene scene = Arrange(document, true);
        Assert.Equal("Screen reader title", scene.AccessibleTitle);
        Assert.Equal("Detailed meaning", scene.AccessibleDescription);
        Assert.Equal("Visibility probe", scene.Chart!.Model.Title);
        Assert.DoesNotContain("Visibility probe", Labels(scene));
        Assert.Contains("<title", SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("---\nconfig: {xyChart: {showTitle: true, showLegend: true}}\n---\n%%{init:{\"xyChart\":{\"showTitle\":false,\"showLegend\":false}}}%%")]
    [InlineData("---\nconfig: {xyChart: {showTitle: false, showLegend: false}}\n---\n%%{init:{\"xyChart\":{\"showTitle\":null,\"showLegend\":null}}}%%")]
    [InlineData("%%{init:{\"xyChart\":{\"showTitle\":false,\"showLegend\":false}}}%%\n%%{init:{\"xyChart\":{\"showTitle\":null,\"showLegend\":null}}}%%")]
    public void SourceFormsAndNullMerges_KeepExplicitFalseAndOriginalSource(string preamble) {
        using var context = new MermaidParserContext();
        string source = preamble + "\n" + Body;
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Arrange(document, true);
        foreach (string value in new[] { "Visibility probe", "Sales", "Trend" })
            Assert.DoesNotContain(value, Labels(scene));
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    public static TheoryData<string, string> InvalidValues() {
        var values = new TheoryData<string, string>();
        foreach (string key in new[] { "showTitle", "showLegend" }) {
            foreach (string value in new[] { "'false'", "0", "1", "''", "[]", "{'bad':1}" })
                values.Add(key, value);
        }

        return values;
    }

    [Theory]
    [MemberData(nameof(InvalidValues))]
    public void InvalidVisibility_WarnsAtItsValueAndRetainsTheDefault(string key, string value) {
        using var context = new MermaidParserContext();
        PixelScene baseline = Render(context, Init("'showTitle':true,'showLegend':true"), true);
        MermaidDocument document = context.ParseReused(Init("'" + key + "':" + value));
        PixelScene actual = Arrange(document, true);
        Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
        _ = Arrange(document, true);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(value, document.Text(diagnostic.Span).ToString());
    }

    [Fact]
    public void PaletteOptOut_DoesNotDisableSourceVisibilityAndOtherScopesStaySeparate() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'showTitle':false,'showLegend':false"));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { Theme = DiagramTheme.Default }));
        Assert.DoesNotContain("Visibility probe", Labels(scene));
        Assert.DoesNotContain("Sales", Labels(scene));
        PixelScene isolated = Render(context, "%%{init:{'state':{'showTitle':false,'showLegend':false}}}%%\n" + Body, true);
        Assert.Contains("Visibility probe", Labels(isolated));
        Assert.Contains("Sales", Labels(isolated));
    }

    [Fact]
    public void GenericChartDefaultsAndCellOutput_ArePreserved() {
        var model = new ChartModel { Title = "Generic title" };
        model.Plots.Add(new ChartSeries(ChartData.From(new double[] { 1, 2 }), PlotKind.Line, "Generic series"));
        model.Plots.Add(new ChartSeries(ChartData.From(new double[] { 2, 1 }), PlotKind.Line, "Another"));
        ChartView chart = model.Arrange(new ChartSettings { Width = 700, Height = 500 });
        Assert.Contains("Generic title", Labels(chart.Scene));
        Assert.Contains("Generic series", Labels(chart.Scene));
        // The text drawing drops the title with showTitle, as Mermaid 13's does; its legend is the key to the marks and stays.
        string baseline = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(Body, new TextLayoutOptions { Width = 160 })).ToText();
        string hidden = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(Init("'showTitle':false,'showLegend':false"), new TextLayoutOptions { Width = 160 })).ToText();
        Assert.StartsWith("Visibility probe\n", baseline, StringComparison.Ordinal);
        Assert.Equal(baseline["Visibility probe\n".Length..], hidden);
        Assert.Contains("█ Sales\n● Trend", hidden, StringComparison.Ordinal);
    }

    [Fact]
    public void WarmedVisibilityReads_UsePooledTypedValuesWithoutAllocationsOrStaleContext() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'showTitle':false,'showLegend':true"));
        ThemeReader.CartesianVisibilityValues first = CartesianConfiguration.CartesianVisibility(document);
        Assert.False(first.ShowTitle);
        Assert.True(first.ShowLegend);
        ThemeReader.CartesianVisibilityValues read = default;
        void Read() {
            read = CartesianConfiguration.CartesianVisibility(document);
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.Equal(first, read);
        PixelScene actual = Arrange(document, true);
        Assert.DoesNotContain("Visibility probe", Labels(actual));
        Assert.Contains("Sales", Labels(actual));
        ThemeReader.CartesianVisibilityValues plain = CartesianConfiguration.CartesianVisibility(context.ParseReused(Body));
        Assert.Null(plain.ShowTitle);
        Assert.Null(plain.ShowLegend);
    }

    [Fact]
    public void LaterTrueValues_CanReenableBothComponentsWithoutChangingTheSourceModel() {
        using var context = new MermaidParserContext();
        string source = "---\nconfig: {xyChart: {showTitle: false, showLegend: false}}\n---\n" + Init("'showTitle':true,'showLegend':true");
        MermaidDocument document = context.ParseReused(source);
        PixelScene actual = Arrange(document, true);
        Assert.Contains("Visibility probe", Labels(actual));
        Assert.Contains("Sales", Labels(actual));
        Assert.Equal("Visibility probe", actual.Chart!.Model.Title);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static string Init(string settings, bool horizontal = false) =>
        "%%{init:{'xyChart':{'width':700,'height':500" + (settings.Length == 0 ? "" : "," + settings) + "}}}%%\n" + (horizontal ? Body.Replace("xychart\n", "xychart horizontal\n", StringComparison.Ordinal) : Body);
    private static PixelScene Render(MermaidParserContext context, string source, bool modern) {
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Arrange(document, modern);
        Assert.Empty(document.Diagnostics.ToArray().WithoutConfigKeys());
        return scene;
    }
    private static PixelScene Arrange(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
    private static string[] Labels(PixelScene scene) => XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value).ToArray();
}
