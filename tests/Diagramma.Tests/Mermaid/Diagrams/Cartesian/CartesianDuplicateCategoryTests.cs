using Diagramma.Charts;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

public sealed class CartesianDuplicateCategoryTests {
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RepeatedNames_KeepASlotEachWithoutDroppingValues(bool modern, bool horizontal) {
        // Mermaid 13 keeps every category, repeated names too; each value keeps its own slot so none is hidden.
        string source = "xychart" + (horizontal ? " horizontal" : "")
            + "\nx-axis [A,A,B,C,B]\ny-axis 0 --> 10\nline [1,4,8,6,9]\nbar [2,3,7,5,8]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Scene(document, modern);
        ChartView chart = scene.Chart!;
        Assert.Equal(new[] { "A", "A", "B", "C", "B" }, chart.Model.XAxis.Categories);
        AssertData(chart.Model.Series[0], [0, 1, 2, 3, 4], [1, 4, 8, 6, 9]);
        AssertData(chart.Model.Series[1], [0, 1, 2, 3, 4], [2, 3, 7, 5, 8]);
        var hits = new ChartHit[2];
        Assert.Equal(2, chart.NearestAt(1, hits));
        Assert.All(hits, hit => Assert.Equal(1, hit.X));
        Assert.Equal(source, document.SourceText);
        int categories = 0;
        foreach (CartesianCategory category in document.Descendants<CartesianCategory>())
            categories++;
        Assert.Equal(5, categories);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void HistoricalNames_MapOntoTheFirstMatchingFinalCategory() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("xychart\nx-axis [A,A,B]\nline [1,4,8]\nx-axis [B,C,B,A]\nbar [2,3,5,7]");
        ChartView chart = Scene(document, true).Chart!;
        Assert.Equal(new[] { "B", "C", "B", "A" }, chart.Model.XAxis.Categories);
        AssertData(chart.Model.Series[0], [3, 3, 0], [1, 4, 8]);
        AssertData(chart.Model.Series[1], [0, 1, 2, 3], [2, 3, 5, 7]);
        Assert.Equal(DiagnosticCode.PlotBeforeAxis, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OneRepeatedName_SpreadsEveryValueOverItsOwnSlot(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("xychart\nx-axis [A,A,A]\ny-axis 0 --> 10\nline [1,4,8]");
        ChartView chart = Scene(document, modern).Chart!;
        Assert.Equal(new[] { "A", "A", "A" }, chart.Model.XAxis.Categories);
        AssertData(chart.Model.Series[0], [0, 1, 2], [1, 4, 8]);
        var hits = new ChartHit[1];
        Assert.Equal(1, chart.NearestAt(1, hits));
        Assert.Equal((chart.Plot.Min.X + chart.Plot.Max.X) / 2, hits[0].Position.X, 2);
    }

    private static void AssertData(ChartSeries series, double[] expectedX, double[] expectedY) {
        double[] x = [], y = [];
        int count = series.Data.CopyTo(ref x, ref y);
        Assert.Equal(expectedX, x[..count]);
        Assert.Equal(expectedY, y[..count]);
    }

    private static PixelScene Scene(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(
        OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
}
