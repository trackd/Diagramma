using Diagramma.Charts;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

public sealed class CartesianAxisHistoryTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LaterNumericAxis_KeepsEarlierCoordinatesAndMapsLaterPlotsOnTheNewRange(bool horizontal) {
        string source = Header(horizontal) + "\nx-axis 10 --> 20\nline [2,8]\nx-axis 0 --> 30\nline [3,7]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        for (int attempt = 0; attempt < 2; attempt++) {
            ChartView chart = Scene(document, true).Chart!;
            Assert.Equal((0d, 30d), chart.XRange);
            AssertData(chart.Model.Series[0], [10, 20], [2, 8]);
            AssertData(chart.Model.Series[1], [0, 30], [3, 7]);
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.PlotBeforeAxis, warning.Code);
            Assert.Equal("x-axis 0 --> 30", document.Text(warning.Span).ToString());
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            Assert.False(document.HasErrors);
        }
        Assert.Equal(source, document.SourceText);
    }

    [Fact]
    public void LaterAxis_DoesNotReplaceTheInferredFirstPlotCoordinates() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("xychart\nbar [2,8]\nx-axis 10 --> 20\nline [3,7]");
        ChartView chart = Scene(document, true).Chart!;
        AssertData(chart.Model.Series[0], [1, 2], [2, 8]);
        AssertData(chart.Model.Series[1], [10, 20], [3, 7]);
        Assert.Equal(DiagnosticCode.PlotBeforeAxis, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Fact]
    public void ReorderedCategories_MapEarlierLabelsInsteadOfReindexingTheirValues() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("xychart\nx-axis [A,B,C]\nline [2,5,8]\nx-axis [C,A,B]\nline [3,6,9]");
        ChartView chart = Scene(document, true).Chart!;
        Assert.Equal(new[] { "C", "A", "B" }, chart.Model.XAxis.Categories);
        AssertData(chart.Model.Series[0], [1, 2, 0], [2, 5, 8]);
        AssertData(chart.Model.Series[1], [0, 1, 2], [3, 6, 9]);
        Assert.Equal(DiagnosticCode.PlotBeforeAxis, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Fact]
    public void GrowingCategories_DoNotRestoreEarlierClippedValuesOrWidenTheirDomain() {
        const string source = "xychart\nx-axis [A,B]\nbar [2,8,100]\nx-axis [A,B,C]\nline [3,5,7]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        ChartView chart = Scene(document, true).Chart!;
        AssertData(chart.Model.Series[0], [0, 1], [2, 8]);
        Assert.Equal((2d, 8d), chart.YRange);
        Assert.Equal(DiagnosticCode.PlotBeforeAxis, Assert.Single(document.Diagnostics.ToArray()).Code);
        bool retainedClippedValue = false;
        foreach (CartesianValue value in document.Descendants<CartesianValue>())
            retainedClippedValue |= value.Value == 100;
        Assert.True(retainedClippedValue);
        Assert.Equal(source, document.SourceText);
    }

    [Fact]
    public void ShrinkingCategories_KeepsEarlierValuesAndPlacesUnknownLabelsAtTheStart() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("xychart\nx-axis [A,B,C]\nline [2,5,8]\nx-axis [B,A]\nbar [3,7]");
        ChartView chart = Scene(document, true).Chart!;
        AssertData(chart.Model.Series[0], [1, 0, 0], [2, 5, 8]);
        AssertData(chart.Model.Series[1], [0, 1], [3, 7]);
        Assert.Equal((2d, 8d), chart.YRange);
        Assert.Equal(DiagnosticCode.PlotBeforeAxis, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ScaleKindChanges_ConvertOriginalCoordinatesOntoTheFinalAxis(bool finalCategory) {
        string body = finalCategory
            ? "x-axis 10 --> 20\nline [2,8]\nx-axis [20,10]\nbar [3,7]"
            : "x-axis [10,20]\nline [2,8]\nx-axis 0 --> 30\nbar [3,7]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("xychart\n" + body);
        ChartView chart = Scene(document, true).Chart!;
        AssertData(chart.Model.Series[0], finalCategory ? [1, 0] : [10, 20], [2, 8]);
        AssertData(chart.Model.Series[1], finalCategory ? [0, 1] : [0, 30], [3, 7]);
        Assert.Equal(DiagnosticCode.PlotBeforeAxis, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Fact]
    public void MissingValues_UseTheCategoryListAtThePlotDeclaration() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("xychart\nx-axis [A,B,C]\nbar [2,8]\nx-axis [A,B]");
        AssertData(Assert.Single(Scene(document, true).Chart!.Model.Series), [0, 1], [2, 8]);
        Diagnostic[] warnings = document.Diagnostics.ToArray();
        Assert.Equal(new[] { DiagnosticCode.MissingSeriesValues, DiagnosticCode.PlotBeforeAxis }, warnings.Select(item => item.Code));
        Assert.Equal("bar [2,8]", document.Text(warnings[0].Span).ToString());
        Assert.Equal("x-axis [A,B]", document.Text(warnings[1].Span).ToString());
    }

    [Theory]
    [InlineData("x-axis [A,B]\nline [2,8]\nx-axis [A,B]\nx-axis \"Time\"")]
    [InlineData("x-axis 10 --> 20\nline [2,8]\nx-axis 0 --> 30\nx-axis 10 --> 20")]
    public void EqualTitleOnlyAndRestoredAxes_DoNotWarnAboutUnchangedFinalCoordinates(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("xychart\n" + body);
        Assert.Equal(2, Scene(document, true).Chart!.Model.Series[0].Data.Count);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("x-axis [bad,0x10,0b11,0o10]\nline [2,4,6,8]\nx-axis 1 --> 20", new double[] { 1, 16, 3, 8 })]
    [InlineData("x-axis 10 --> 20\nline [2,8]\nx-axis [\"10.0\",20,10]", new double[] { 2, 1 })]
    [InlineData("x-axis 0.0000001 --> 0.000001\nline [2,8]\nx-axis [\"1e-7\",\"0.000001\"]", new double[] { 0, 1 })]
    public void HistoricalCoordinates_UseNativeNumericConversionAndCanonicalCategorySpelling(string body, double[] expectedX) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("xychart\n" + body);
        ChartSeries series = Scene(document, true).Chart!.Model.Series[0];
        double[] x = [], y = [];
        int count = series.Data.CopyTo(ref x, ref y);
        Assert.Equal(expectedX, x[..count]);
        Assert.Equal(DiagnosticCode.PlotBeforeAxis, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    private static void AssertData(ChartSeries series, double[] expectedX, double[] expectedY) {
        double[] x = [], y = [];
        int count = series.Data.CopyTo(ref x, ref y);
        Assert.Equal(expectedX.Length, count);
        Assert.Equal(expectedX, x[..count]);
        Assert.Equal(expectedY, y[..count]);
    }

    private static string Header(bool horizontal) => "xychart" + (horizontal ? " horizontal" : "");
    private static PixelScene Scene(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
}
