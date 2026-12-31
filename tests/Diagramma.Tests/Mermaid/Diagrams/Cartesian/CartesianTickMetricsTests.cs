using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

public sealed class CartesianTickMetricsTests {
    private const string Body = "xychart\nx-axis Months [Jan,Feb,Mar]\ny-axis Revenue 0 --> 10\nline [2,8,4]";
    private const string Metrics = "'xAxis':{'tickLength':7,'tickWidth':3,'axisLineWidth':4},'yAxis':{'tickLength':11,'tickWidth':5,'axisLineWidth':6}";

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AuthoredTickGeometry_FollowsLogicalAxesAndKeepsWidthsIndependent(bool modern, bool horizontal) {
        using var context = new MermaidParserContext();
        PixelSceneBuilder builder = Arrange(context, Source(Metrics, horizontal), modern);
        PixelCommand[] shortLines = builder.Commands.Where(command => command.Kind == PixelCommandKind.StrokeLine && Length(command) is > 1 and < 12).ToArray();
        Assert.Equal(14, shortLines.Length);
        Assert.Equal(3, shortLines.Count(command => MathF.Abs(Length(command) - 7) < 0.001f));
        Assert.Equal(11, shortLines.Count(command => MathF.Abs(Length(command) - 11) < 0.001f));
        foreach (PixelCommand line in shortLines) {
            bool x = MathF.Abs(Length(line) - 7) < 0.001f;
            Assert.Equal(x ? 3 : 5, line.Width * new RasterOptions().LineWidth, 3);
            Assert.Equal(x != horizontal, line.A.X == line.B.X);
        }
        PixelCommand[] longLines = builder.Commands.Where(command => command.Kind == PixelCommandKind.StrokeLine && Length(command) > 100).ToArray();
        PixelCommand xAxis = Assert.Single(longLines, line => MathF.Abs((line.Width * new RasterOptions().LineWidth) - 4) < 0.001f);
        PixelCommand yAxis = Assert.Single(longLines, line => MathF.Abs((line.Width * new RasterOptions().LineWidth) - 6) < 0.001f);
        Assert.Equal(horizontal, xAxis.A.X == xAxis.B.X);
        Assert.Equal(!horizontal, yAxis.A.X == yAxis.B.X);
        Assert.Single(builder.Commands, command => command.Kind == PixelCommandKind.StrokePolyline);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TickLengthReservesDepthButTickWidthDoesNot(bool horizontal) {
        using var context = new MermaidParserContext();
        PixelScene baseline = Render(context, Source("'xAxis':{'tickLength':0,'tickWidth':0},'yAxis':{'tickLength':0,'tickWidth':0}", horizontal));
        PixelScene thick = Render(context, Source("'xAxis':{'tickLength':0,'tickWidth':20},'yAxis':{'tickLength':0,'tickWidth':30}", horizontal));
        Assert.Equal(baseline.Chart!.Plot, thick.Chart!.Plot);
        PixelScene longer = Render(context, Source("'xAxis':{'tickLength':7},'yAxis':{'tickLength':11}", horizontal));
        Assert.Equal(horizontal ? 7 : 11, longer.Chart!.Plot.Min.X - baseline.Chart.Plot.Min.X, 3);
        if (horizontal)
            Assert.Equal(11, longer.Chart.Plot.Min.Y - baseline.Chart.Plot.Min.Y, 3);
        else
            Assert.Equal(7, baseline.Chart.Plot.Max.Y - longer.Chart.Plot.Max.Y, 3);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AxisLineWidthReservesOnlyItsVisibleLogicalDepth(bool modern, bool horizontal) {
        using var context = new MermaidParserContext();
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene baseline = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(Source("'xAxis':{'axisLineWidth':0},'yAxis':{'axisLineWidth':0}", horizontal)), options));
        PixelScene wider = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(Source("'xAxis':{'axisLineWidth':4},'yAxis':{'axisLineWidth':6}", horizontal)), options));
        Assert.Equal(horizontal ? 4 : 6, wider.Chart!.Plot.Min.X - baseline.Chart!.Plot.Min.X, 3);
        // Mermaid 13's layout in every theme: a horizontal chart's value axis is above its plot.
        if (horizontal)
            Assert.Equal(6, wider.Chart.Plot.Min.Y - baseline.Chart.Plot.Min.Y, 3);
        else
            Assert.Equal(4, baseline.Chart.Plot.Max.Y - wider.Chart.Plot.Max.Y, 3);
    }

    [Fact]
    public void ZeroStrokeWidths_RemovePaintWithoutRemovingTickLengthSpace() {
        using var context = new MermaidParserContext();
        const string visible = "'xAxis':{'tickLength':9,'tickWidth':2,'axisLineWidth':0},'yAxis':{'tickLength':9,'tickWidth':2,'axisLineWidth':0}";
        const string invisible = "'xAxis':{'tickLength':9,'tickWidth':0,'axisLineWidth':0},'yAxis':{'tickLength':9,'tickWidth':0,'axisLineWidth':0}";
        PixelScene baseline = Render(context, Source(visible));
        PixelScene hidden = Render(context, Source(invisible));
        Assert.Equal(baseline.Chart!.Plot, hidden.Chart!.Plot);
        PixelSceneBuilder builder = Arrange(context, Source(invisible), true);
        Assert.DoesNotContain(builder.Commands, command => command.Kind == PixelCommandKind.StrokeLine);
        Assert.Single(builder.Commands, command => command.Kind == PixelCommandKind.StrokePolyline);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HiddenTicksAndLines_IgnoreTheirAuthoredMetrics(bool modern) {
        using var context = new MermaidParserContext();
        const string hidden = "'xAxis':{'showTick':false,'showAxisLine':false},'yAxis':{'showTick':false,'showAxisLine':false}";
        const string large = "'xAxis':{'showTick':false,'showAxisLine':false,'tickLength':80,'tickWidth':40,'axisLineWidth':60},'yAxis':{'showTick':false,'showAxisLine':false,'tickLength':70,'tickWidth':30,'axisLineWidth':50}";
        PixelSceneBuilder expected = Arrange(context, Source(hidden), modern);
        PixelSceneBuilder actual = Arrange(context, Source(large), modern);
        Assert.Equal(expected.Commands, actual.Commands);
        Assert.Equal(expected.Labels, actual.Labels);
    }

    [Theory]
    [InlineData("tickLength", "-1")]
    [InlineData("tickLength", "10001")]
    [InlineData("tickWidth", "257")]
    [InlineData("tickWidth", "true")]
    [InlineData("axisLineWidth", "[]")]
    [InlineData("axisLineWidth", "{'bad':1}")]
    public void InvalidMetrics_WarnOnceAtTheirOriginalValueAndKeepTheDefault(string key, string value) {
        using var context = new MermaidParserContext();
        PixelScene expected = Render(context, Source(""));
        string source = Source("'xAxis':{'" + key + "':" + value + "}");
        MermaidDocument document = context.ParseReused(source);
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        _ = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.Equal(value, document.Text(warning.Span).ToString());
    }

    [Fact]
    public void NumericStringsAndNullOverrides_KeepTypedCachedMetricsAndSourceSpans() {
        using var context = new MermaidParserContext();
        string source = "---\nconfig:\n  xyChart:\n    xAxis:\n      tickLength: '0x10'\n      tickWidth: '2e0'\n      axisLineWidth: 3\n---\n%%{init:{'xyChart':{'xAxis':{'tickLength':null,'axisLineWidth':4}}}}%%\n" + Body;
        MermaidDocument document = context.ParseReused(source);
        CartesianTypography? settings = CartesianConfiguration.CartesianVisibility(document).Typography;
        Assert.NotNull(settings);
        Assert.Equal(16, settings.X.TickLength);
        Assert.Equal(2, settings.X.TickWidth);
        Assert.Equal(4, settings.X.AxisLineWidth);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
        for (int i = 0; i < 10; i++)
            _ = CartesianConfiguration.CartesianVisibility(document);
        Assert.Equal(0, Allocations.Measure(() => _ = CartesianConfiguration.CartesianVisibility(document)));
        Assert.Null(CartesianConfiguration.CartesianVisibility(context.ParseReused(Body)).Typography);
    }

    private static float Length(PixelCommand command) => Vector2.Distance(command.A, command.B);
    private static string Source(string settings, bool horizontal = false) => "%%{init:{'xyChart':{'width':700,'height':500" + (settings.Length == 0 ? "" : "," + settings) + "}}}%%\n" + (horizontal ? Body.Replace("xychart\n", "xychart horizontal\n", StringComparison.Ordinal) : Body);
    private static PixelScene Render(MermaidParserContext context, string source) => Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
    private static PixelSceneBuilder Arrange(MermaidParserContext context, string source, bool modern) {
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        return builder;
    }
}
