using System.Numerics;
using Diagramma.Charts;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

public sealed class CartesianAxisSemanticsTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NumericSeries_InterpolateIndependentlyAndPlaceSingletonsAtTheMinimum(bool horizontal) {
        using var context = new MermaidParserContext();
        string source = Header(horizontal) + "\nx-axis Position 10 --> 30\ny-axis Value 0 --> 10\nline [2,4,6]\nline [3,5]\nbar [7]";
        PixelScene scene = Render(context, source, true);
        Assert.Equal((10d, 30d), scene.Chart!.XRange);
        AssertData(scene.Chart.Model.Series[0], [10, 20, 30], [2, 4, 6]);
        AssertData(scene.Chart.Model.Series[1], [10, 30], [3, 5]);
        AssertData(scene.Chart.Model.Series[2], [10], [7]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OmittedXAxis_UsesTheFirstSeriesNumericDomainWithoutWideningIt(bool modern) {
        using var context = new MermaidParserContext();
        PixelScene scene = Render(context, "xychart\ny-axis 0 --> 10\nbar [2,4]\nline [3,5,7]", modern);
        Assert.Equal(ChartScale.Linear, scene.Chart!.Model.XAxis.Scale);
        Assert.Equal((1d, 2d), scene.Chart.XRange);
        AssertData(scene.Chart.Model.Series[0], [1, 2], [2, 4]);
        AssertData(scene.Chart.Model.Series[1], [1, 1.5, 2], [3, 5, 7]);
        PixelScene reversed = Render(context, "xychart\ny-axis 0 --> 10\nline [3,5,7]\nbar [2,4]", modern);
        Assert.Equal((1d, 3d), reversed.Chart!.XRange);
        AssertData(reversed.Chart.Model.Series[1], [1, 3], [2, 4]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SingletonInferredX_KeepsEverySeriesAtOneWithReadableResolvedBounds(bool modern) {
        using var context = new MermaidParserContext();
        PixelScene scene = Render(context, "xychart\ny-axis 0 --> 10\nbar [4]\nline [2,5,8]", modern);
        AssertData(scene.Chart!.Model.Series[0], [1], [4]);
        AssertData(scene.Chart.Model.Series[1], [1, 1, 1], [2, 5, 8]);
        var hits = new ChartHit[2];
        Assert.Equal(2, scene.Chart.NearestAt(1, hits));
        Assert.All(hits, hit => {
            Assert.Equal((scene.Chart.Plot.Min.X + scene.Chart.Plot.Max.X) / 2, hit.Position.X, 2);
            Assert.Equal(1, scene.Chart.ToData(hit.Position)!.Value.X, 4);
        });
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CrossZeroBars_StartAtZeroAndDoNotDrawAZeroAreaBar(bool modern, bool horizontal) {
        using var context = new MermaidParserContext();
        string source = Header(horizontal) + "\nx-axis [Negative,Positive,Zero]\ny-axis -10 --> 10\nbar [-5,5,0]";
        PixelScene scene = Render(context, source, modern);
        PixelCommand[] bars = Bars(context, source, modern);
        Assert.Equal(2, bars.Length);
        var hits = new ChartHit[1];
        Assert.Equal(1, scene.Chart!.NearestAt(2, hits));
        Vector2 zero = hits[0].Position;
        Assert.Equal(0, hits[0].Y);
        if (horizontal) {
            Assert.Equal(zero.X, bars[0].B.X, 3);
            Assert.Equal(zero.X, bars[1].A.X, 3);
            Assert.True(bars[0].A.X < zero.X);
            Assert.True(bars[1].B.X > zero.X);
        }
        else {
            Assert.Equal(zero.Y, bars[0].A.Y, 3);
            Assert.Equal(zero.Y, bars[1].B.Y, 3);
            Assert.True(bars[0].B.Y > zero.Y);
            Assert.True(bars[1].A.Y < zero.Y);
        }
        AssertData(scene.Chart.Model.Series[0], [0, 1, 2], [-5, 5, 0]);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void NegativeToZeroDomain_UsesZeroAtTheUpperBoundary(bool modern, bool horizontal) {
        using var context = new MermaidParserContext();
        string source = Header(horizontal) + "\nx-axis [Negative,Zero]\ny-axis -10 --> 0\nbar [-5,0]";
        PixelScene scene = Render(context, source, modern);
        PixelCommand bar = Assert.Single(Bars(context, source, modern));
        var hits = new ChartHit[1];
        Assert.Equal(1, scene.Chart!.NearestAt(1, hits));
        Assert.Equal(0, hits[0].Y);
        Assert.Equal(horizontal ? hits[0].Position.X : hits[0].Position.Y, horizontal ? bar.B.X : bar.A.Y, 3);
    }

    [Theory]
    [InlineData(false, 2, 8)]
    [InlineData(true, 2, 8)]
    [InlineData(false, -8, -2)]
    [InlineData(true, -8, -2)]
    public void AutomaticValueDomain_UsesDataExtremaWithoutForcingZero(bool modern, double minimum, double maximum) {
        using var context = new MermaidParserContext();
        string source = "xychart\nx-axis [A,B,C]\nbar [" + minimum + "," + ((minimum + maximum) / 2) + "," + maximum + "]";
        PixelScene scene = Render(context, source, modern);
        Assert.Equal((minimum, maximum), scene.Chart!.YRange);
        // Mermaid 13's value scale, in every theme, retains endpoint padding, so the minimum
        // datum has a short bar from the range edge to its tick position.
        Assert.Equal(3, Bars(context, source, modern).Length);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void EntirelyNegativeDomains_UseTheRangeEdgeBaseline(bool modern, bool horizontal) {
        using var context = new MermaidParserContext();
        string source = Header(horizontal) + "\nx-axis [Lower,Higher]\ny-axis -10 --> -1\nbar [-8,-2]";
        PixelScene scene = Render(context, source, modern);
        PixelCommand[] bars = Bars(context, source, modern);
        Assert.Equal(2, bars.Length);
        foreach (PixelCommand bar in bars)
            Assert.Equal(horizontal ? scene.Chart!.Plot.Min.X : scene.Chart!.Plot.Max.Y, horizontal ? bar.A.X : bar.B.Y, 3);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HorizontalNumericX_IncreasesUpwardAndInteractionUsesTheSameMapping(bool modern) {
        using var context = new MermaidParserContext();
        PixelScene scene = Render(context, "xychart horizontal\nx-axis 10 --> 30\ny-axis 0 --> 10\nbar [2,5,8]", modern);
        var lower = new ChartHit[1];
        var upper = new ChartHit[1];
        Assert.Equal(1, scene.Chart!.NearestAt(10, lower));
        Assert.Equal(1, scene.Chart.NearestAt(30, upper));
        Assert.True(lower[0].Position.Y > upper[0].Position.Y);
        Assert.Equal(10, scene.Chart.ToData(lower[0].Position)!.Value.X, 3);
        Assert.Equal(30, scene.Chart.ToData(upper[0].Position)!.Value.X, 3);
        Assert.Equal(0, scene.Chart.HitTest(lower[0].Position)!.Value.Index);
        Assert.Equal(2, scene.Chart.HitTest(upper[0].Position)!.Value.Index);
    }

    [Fact]
    public void CategoryOverflow_IsClippedBeforeValueDomainInferenceAndRetainsRawSource() {
        using var context = new MermaidParserContext();
        const string source = "xychart\nx-axis [A,B,C]\nbar [2,4,6,100]\nline [3,5]";
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal((2d, 6d), scene.Chart!.YRange);
        AssertData(scene.Chart.Model.Series[0], [0, 1, 2], [2, 4, 6]);
        AssertData(scene.Chart.Model.Series[1], [0, 1], [3, 5]);
        Assert.Equal(source, document.SourceText);
        int rawValues = 0;
        bool retainedClippedValue = false;
        foreach (CartesianValue value in document.Descendants<CartesianValue>()) {
            rawValues++;
            if (value.Value == 100) {
                retainedClippedValue = true;
                Assert.Equal(new SourceSpan(source.IndexOf("100", StringComparison.Ordinal), 3), value.Node.Span);
                Assert.Equal("100", document.Text(value.Node.Span).ToString());
            }
        }
        Assert.Equal(6, rawValues);
        Assert.True(retainedClippedValue);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.MissingSeriesValues, warning.Code);
        Assert.Equal("line [3,5]", document.Text(warning.Span).ToString());
    }

    [Fact]
    public void GenericChartSemanticsAndCellRestrictions_ArePreserved() {
        var model = new ChartModel { Horizontal = true };
        model.Plots.Add(new ChartSeries(ChartData.From(new double[] { 10, 30 }, new double[] { 2, 8 }), PlotKind.Line));
        ChartView chart = model.Arrange(new ChartSettings { Width = 700, Height = 500 });
        var lower = new ChartHit[1];
        var upper = new ChartHit[1];
        chart.NearestAt(10, lower);
        chart.NearestAt(30, upper);
        Assert.True(lower[0].Position.Y < upper[0].Position.Y);
        // Plots of unequal length are drawn, as Mermaid draws them.
        Assert.True(MermaidDiagram.TryArrangeText("xychart\nbar [1,2]\nline [1,2,3]", out TextScene? cells, new TextLayoutOptions { Width = 160 }));
        Assert.Contains("█ bar 1", cells.ToText(), StringComparison.Ordinal);
        Assert.Contains("● line 1", cells.ToText(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReversedRange_RunsTheAxisDownwardWithBarsFromItsStart(bool modern, bool horizontal) {
        // Mermaid 13 accepts `y-axis 100 --> 0` and draws 100 at the axis start, so a smaller value makes a longer bar.
        using var context = new MermaidParserContext();
        string source = Header(horizontal) + "\nx-axis [a, b, c]\ny-axis 100 --> 0\nbar [20, 50, 80]";
        PixelScene scene = Render(context, source, modern);
        Assert.Equal(100, scene.Chart!.Model.YAxis.Minimum);
        Assert.Equal(0, scene.Chart.Model.YAxis.Maximum);
        PixelCommand[] bars = Bars(context, source, modern);
        float[] lengths = [.. bars.Select(bar => horizontal ? bar.B.X - bar.A.X : bar.B.Y - bar.A.Y).Where(length => length > 0).TakeLast(3)];
        Assert.Equal(3, lengths.Length);
        Assert.True(lengths[0] > lengths[1] && lengths[1] > lengths[2], string.Join(", ", lengths));
    }

    [Theory]
    [InlineData("xychart\nx-axis 10 --> 1\ny-axis 100 --> 0\nbar [1, 2]")]
    [InlineData("xychart\ny-axis -1-->-2\nbar [1]")]
    public void ReversedRanges_DrawInEveryOutput(string source) {
        using var context = new MermaidParserContext();
        Render(context, source, modern: true);
        Render(context, source, modern: false);
        Assert.NotNull(MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 160 }));
    }

    private static void AssertData(ChartSeries series, double[] expectedX, double[] expectedY) {
        double[] x = [], y = [];
        int count = series.Data.CopyTo(ref x, ref y);
        Assert.Equal(expectedX.Length, count);
        Assert.Equal(expectedX, x.Take(count));
        Assert.Equal(expectedY, y.Take(count));
    }
    private static string Header(bool horizontal) => horizontal ? "xychart horizontal" : "xychart";
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void DomainSpanningZero_RunsBarsFromZero(bool modern, bool horizontal) {
        // Mermaid 13 (diagram-xychart layout/layout.ts): when the value domain spans zero, bars run from zero to their value.
        using var context = new MermaidParserContext();
        string source = Header(horizontal) + "\nx-axis [Lower,Higher]\nbar [-5, 10]";
        Render(context, source, modern);
        PixelCommand[] bars = Bars(context, source, modern);
        Assert.Equal(2, bars.Length);
        // Both bars start on one baseline, zero, and run to their values on either side of it: -5 half as far as 10.
        (float negative, float positive, float negativeBase, float positiveBase) = horizontal
            ? (bars[0].A.X, bars[1].B.X, bars[0].B.X, bars[1].A.X)
            : (bars[0].B.Y, bars[1].A.Y, bars[0].A.Y, bars[1].B.Y);
        Assert.Equal(negativeBase, positiveBase, 2);
        Assert.Equal(2, (positive - positiveBase) / (negativeBase - negative), 2);
    }

    private static PixelScene Render(MermaidParserContext context, string source, bool modern) {
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        Assert.Empty(document.Diagnostics.ToArray());
        return scene;
    }
    private static PixelCommand[] Bars(MermaidParserContext context, string source, bool modern) {
        Assert.True(CartesianLayout.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, null, out PixelSceneBuilder? builder, out _));
        return builder.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle).ToArray();
    }
}
