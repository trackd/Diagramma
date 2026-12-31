using Diagramma.Charts;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

public sealed class CartesianMissingValueTests {
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MissingCategoricalValues_WarnAtTheAuthoredSeriesWithoutInventingPoints(bool horizontal, bool line) {
        string statement = (line ? "line" : "bar") + " \"Measured\" [2,8]";
        string source = "xychart" + (horizontal ? " horizontal" : "") + "\naccTitle: Measured values\nx-axis [A,B,C]\ny-axis 0 --> 10\n" + statement;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        for (int attempt = 0; attempt < 3; attempt++) {
            PixelScene scene = Scene(document, true);
            ChartView chart = scene.Chart!;
            Assert.Equal(new[] { "A", "B", "C" }, chart.Model.XAxis.Categories);
            ChartSeries plot = Assert.Single(chart.Model.Series);
            double[] x = [], y = [];
            Assert.Equal(2, plot.Data.CopyTo(ref x, ref y));
            Assert.Equal(new double[] { 0, 1 }, x[..2]);
            Assert.Equal(new double[] { 2, 8 }, y[..2]);
            Assert.Equal(horizontal, chart.Model.Horizontal);
            Assert.Equal("Measured values", scene.AccessibleTitle);
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            Assert.Equal(DiagnosticCode.MissingSeriesValues, warning.Code);
            Assert.Equal(statement, document.Text(warning.Span).ToString());
            Assert.Equal(source.IndexOf(statement, StringComparison.Ordinal), warning.Span.Start);
            Assert.False(document.HasErrors);
        }
        foreach (CartesianSeries syntax in document.Descendants<CartesianSeries>()) {
            var values = new List<double>();
            foreach (CartesianValue value in syntax.Values)
                values.Add(value.Value);
            Assert.Equal(new double[] { 2, 8 }, values);
        }
        Assert.Equal(source, document.SourceText);
    }

    [Fact]
    public void IndependentShortSeries_WarnInSourceOrderAndSkipCompleteSeries() {
        const string source = "xychart\nx-axis [A,B,C]\ny-axis 0 --> 10\nbar [2,8]\nline [1,5,9]\nbar [3]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Scene(document, true);
        Assert.Equal(new[] { 2, 3, 1 }, scene.Chart!.Model.Series.Select(series => series.Data.Count));
        Diagnostic[] warnings = document.Diagnostics.ToArray();
        Assert.Equal(new[] { "bar [2,8]", "bar [3]" }, warnings.Select(warning => document.Text(warning.Span).ToString()));
        Assert.All(warnings, warning => Assert.Equal(DiagnosticCode.MissingSeriesValues, warning.Code));
        _ = Scene(document, false);
        Assert.Equal(warnings, document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("x-axis [A,B]\nbar [2,8]", 2)]
    [InlineData("x-axis [A,B]\nbar [2,8,4]", 2)]
    [InlineData("x-axis 1 --> 3\nbar [2,8]\nline [4]", 2)]
    [InlineData("bar [2,8]", 2)]
    public void CompleteExtraAndNumericValues_KeepExistingBehaviorWithoutMissingWarnings(string body, int firstCount) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("xychart\ny-axis 0 --> 10\n" + body);
        foreach (bool modern in new[] { false, true })
            Assert.Equal(firstCount, Scene(document, modern).Chart!.Model.Series[0].Data.Count);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("x-axis [A,B,C]\nx-axis \"Time\"\nbar [2,8]", true)]
    [InlineData("x-axis [A,B,C]\nx-axis [A,B]\nbar [2,8]", false)]
    [InlineData("bar [2,8]\nx-axis [A,B,C]", true)]
    public void CategoryWarnings_RespectSourceTimeDataAndLaterAxisChanges(string body, bool missing) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("xychart\ny-axis 0 --> 10\n" + body);
        Assert.Equal(2, Assert.Single(Scene(document, true).Chart!.Model.Series).Data.Count);
        if (body.StartsWith("bar", StringComparison.Ordinal)) {
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.PlotBeforeAxis, warning.Code);
            Assert.Equal("x-axis [A,B,C]", document.Text(warning.Span).ToString());
        }
        else if (missing) {
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.MissingSeriesValues, warning.Code);
            Assert.Equal("bar [2,8]", document.Text(warning.Span).ToString());
        }
        else {
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    private static PixelScene Scene(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
}
