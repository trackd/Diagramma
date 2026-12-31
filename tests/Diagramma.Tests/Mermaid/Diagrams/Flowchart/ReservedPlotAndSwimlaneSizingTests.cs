using System.Numerics;
using System.Xml.Linq;
using Diagramma.Charts;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

public sealed class ReservedPlotAndSwimlaneSizingTests {
    private const string Chart = "xychart\ntitle Throughput\nx-axis Months [Jan,Feb,Mar]\ny-axis Operations 0 --> 100\nbar \"Sales\" [40,65,90]\nline \"Trend\" [50,70,95]";
    private const string Lanes = "swimlane-beta LR\nsubgraph Customer\nA[Browse] --> B[Order]\nend\nsubgraph Delivery\nC[Ship]\nend\nB --> C";

    [Fact]
    public void InvalidScopedWidth_WarnsOnceAndIsTheDefault() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"flowchart\":{\"useMaxWidth\":false},\"swimlane\":{\"useMaxWidth\":\"invalid\"}}}%%\n" + Lanes);
        for (int retry = 0; retry < 2; retry++) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
            Assert.True(scene.UseMaxWidth);
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Contains("invalid", document.Text(warning.Span).ToString(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ZeroReservation_KeepsLabelsAndBothSeriesButDropsTheLegend() {
        PixelScene scene = Render("%%{init:{\"xyChart\":{\"width\":700,\"height\":500,\"plotReservedSpacePercent\":0}}}%%\n" + Chart, true);
        string[] labels = Xml(scene).Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value).ToArray();
        Assert.Contains("Throughput", labels);
        Assert.Contains("Months", labels);
        Assert.Contains("Operations", labels);
        // Mermaid 13 fits its legend into the plot's reserved height, so with none reserved it drops the legend whole.
        Assert.DoesNotContain("Sales", labels);
        Assert.DoesNotContain("Trend", labels);
        Assert.Equal(new[] { "Sales", "Trend" }, scene.Chart!.Model.Series.Select(series => series.Name));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FullPlotReservation_PreservesDataAndAccessibleTitleWhileGivingDecorationNoRoom(bool modern, bool horizontal) {
        string body = horizontal ? Chart.Replace("xychart\n", "xychart horizontal\n", StringComparison.Ordinal) : Chart;
        PixelScene scene = Render("%%{init:{\"xyChart\":{\"width\":700,\"height\":500,\"plotReservedSpacePercent\":100}}}%%\n" + body, modern);
        ChartView view = scene.Chart!;
        (Vector2 Min, Vector2 Max) plot = view.Plot;
        Assert.True(plot.Max.X - plot.Min.X >= (modern ? 700 : 684) - 0.1f);
        Assert.True(plot.Max.Y - plot.Min.Y >= (modern ? 500 : 484) - 0.1f);
        Assert.Equal("Throughput", scene.AccessibleTitle);
        Assert.Equal("Throughput", view.Model.Title);
        Assert.Equal(new[] { "Sales", "Trend" }, view.Model.Series.Select(series => series.Name));
        Assert.All(view.Model.Series, series => Assert.Equal(3, series.Data.Count));
        Assert.Equal(ChartAxisParts.None, view.Model.XAxis.Hidden);
        Assert.Equal(ChartAxisParts.None, view.Model.YAxis.Hidden);
        IEnumerable<XElement> labels = Xml(scene).Descendants().Where(element => element.Name.LocalName == "text");
        Assert.Empty(labels);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IncreasingReservation_ReclaimsPlotSpaceWithoutChangingValues(bool modern) {
        PixelScene ChartAt(int percent) {
            return Render("%%{init:{\"xyChart\":{\"width\":700,\"height\":500,\"plotReservedSpacePercent\":" + percent + "}}}%%\n" + Chart, modern);
        }

        PixelScene small = ChartAt(20);
        PixelScene large = ChartAt(95);
        (Vector2 Min, Vector2 Max) before = small.Chart!.Plot;
        (Vector2 Min, Vector2 Max) after = large.Chart!.Plot;
        Assert.True(after.Max.X - after.Min.X >= before.Max.X - before.Min.X);
        Assert.True(after.Max.Y - after.Min.Y > before.Max.Y - before.Min.Y);
        double[] x = [], y = [];
        Assert.Equal(3, large.Chart.Model.Series[0].Data.CopyTo(ref x, ref y));
        Assert.Equal(new double[] { 40, 65, 90 }, y.AsSpan(0, 3).ToArray());
        Assert.Equal(small.GetSize(), large.GetSize());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void InvalidReservation_WarnsOnceAtTheSourceValue(int percent) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"xyChart\":{\"plotReservedSpacePercent\":" + percent + "}}}%%\n" + Chart);
        for (int retry = 0; retry < 2; retry++) {
            Assert.IsType<PixelScene>(OrNull.Arrange(document));
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            Assert.Equal(percent.ToString(System.Globalization.CultureInfo.InvariantCulture), document.Text(warning.Span).ToString());
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ScopedSwimlaneWidth_ControlsTheSvgRootWithoutChangingPlacement(bool modern, bool responsive) {
        PixelScene baseline = Render(Lanes, modern);
        PixelScene scene = Render("%%{init:{\"swimlane\":{\"useMaxWidth\":" + (responsive ? "true" : "false") + "}}}%%\n" + Lanes, modern);
        Assert.Equal(responsive, scene.UseMaxWidth);
        Assert.Equal(responsive, ((string?)Xml(scene).Root!.Attribute("style"))?.Contains("width:100%", StringComparison.Ordinal) == true);
        Assert.Equal(baseline.GetSize(), scene.GetSize());
        for (int i = 0; i < baseline.Parts.Count; i++)
            Assert.Equal(baseline.PartBounds(i), scene.PartBounds(i));
        PixelScene ordinary = Render("%%{init:{\"swimlane\":{\"useMaxWidth\":false},\"flowchart\":{\"useMaxWidth\":true}}}%%\nflowchart LR\nA --> B", modern);
        Assert.True(ordinary.UseMaxWidth);
    }

    [Fact]
    public void ScopedSwimlaneWidth_WinsOverTheSharedFlowchartSetting() {
        PixelScene scene = Render("%%{init:{\"flowchart\":{\"useMaxWidth\":true},\"swimlane\":{\"useMaxWidth\":false}}}%%\n" + Lanes, true);
        Assert.False(scene.UseMaxWidth);
    }

    private static PixelScene Render(string source, bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
        }));
        Assert.Empty(document.Diagnostics.ToArray());
        return scene;
    }
    private static XDocument Xml(PixelScene scene) => XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
}
