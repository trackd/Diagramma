using Diagramma.Charts;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

public sealed class CartesianAxisReplacementTests {
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public void CategoryToRange_ReplacesTheScaleAndMapsActualNumericCoordinates(bool modern, bool horizontal, bool bar) {
        string source = "xychart" + (horizontal ? " horizontal" : "") + "\nx-axis [A,B,C]\nx-axis Position 10 --> 30\ny-axis 0 --> 10\n" + (bar ? "bar" : "line") + " [2,8]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Scene(document, modern);
        ChartView chart = scene.Chart!;
        Assert.Equal(ChartScale.Linear, chart.Model.XAxis.Scale);
        Assert.Null(chart.Model.XAxis.Categories);
        Assert.Equal((10d, 30d), chart.XRange);
        Assert.Equal("Position", chart.Model.XAxis.Title);
        Assert.Equal(horizontal, chart.Model.Horizontal);
        AssertData(Assert.Single(chart.Model.Series), [10, 30], [2, 8]);
        var hits = new ChartHit[1];
        Assert.Equal(1, chart.NearestAt(30, hits));
        Assert.Equal(30, hits[0].X);
        Assert.Equal(8, hits[0].Y);
        Assert.Equal(source, document.SourceText);
        var categoryNames = new List<string>();
        foreach (CartesianCategory category in document.Descendants<CartesianCategory>())
            categoryNames.Add(category.Node.Text.ToString());
        Assert.Equal(new[] { "A", "B", "C" }, categoryNames);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RangeToCategories_ReplacesTheNumericDomainAndResetsAbsentAxisTitles(bool modern, bool horizontal) {
        string source = "xychart" + (horizontal ? " horizontal" : "") + "\nx-axis Position 10 --> 30\nx-axis [A,B,C]\ny-axis Revenue 0 --> 10\ny-axis 0 --> 20\nline [2,5,8]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        ChartView chart = Scene(document, modern).Chart!;
        Assert.Equal(ChartScale.Category, chart.Model.XAxis.Scale);
        Assert.Equal(new[] { "A", "B", "C" }, chart.Model.XAxis.Categories);
        Assert.Null(chart.Model.XAxis.Title);
        Assert.Null(chart.Model.YAxis.Title);
        Assert.Equal((0d, 20d), chart.YRange);
        AssertData(Assert.Single(chart.Model.Series), [0, 1, 2], [2, 5, 8]);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TitleOnlyStatements_PreserveTheirDataAndSetTheLatestTitle(bool modern, bool category) {
        string source = "xychart\nx-axis " + (category ? "[A,B]" : "10 --> 30") + "\nx-axis \"Time\"\ny-axis 0 --> 10\ny-axis \"Value\"\nline [2,8]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        ChartView chart = Scene(document, modern).Chart!;
        Assert.Equal(category ? ChartScale.Category : ChartScale.Linear, chart.Model.XAxis.Scale);
        Assert.Equal("Time", chart.Model.XAxis.Title);
        Assert.Equal("Value", chart.Model.YAxis.Title);
        Assert.Equal((0d, 10d), chart.YRange);
        AssertData(Assert.Single(chart.Model.Series), category ? [0, 1] : [10, 30], [2, 8]);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RepeatedScaleChanges_UseOnlyTheLastDataVariant(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("xychart\nx-axis [A,B]\nx-axis 10 --> 30\nx-axis [C,D,E]\nx-axis 40 --> 60\ny-axis 0 --> 10\nbar [2,8]");
        ChartView chart = Scene(document, modern).Chart!;
        Assert.Equal(ChartScale.Linear, chart.Model.XAxis.Scale);
        Assert.Equal((40d, 60d), chart.XRange);
        AssertData(Assert.Single(chart.Model.Series), [40, 60], [2, 8]);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static void AssertData(ChartSeries series, double[] expectedX, double[] expectedY) {
        double[] x = [], y = [];
        int count = series.Data.CopyTo(ref x, ref y);
        Assert.Equal(expectedX.Length, count);
        Assert.Equal(expectedX, x[..count]);
        Assert.Equal(expectedY, y[..count]);
    }

    private static PixelScene Scene(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
}
