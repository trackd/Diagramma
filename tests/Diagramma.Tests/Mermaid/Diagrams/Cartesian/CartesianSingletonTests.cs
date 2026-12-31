using System.Numerics;
using Diagramma.Charts;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

public sealed class CartesianSingletonTests {
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void SingletonLine_DrawsOneVisibleMarkerAtTheActualDataCoordinate(bool horizontal, bool category) {
        using var context = new MermaidParserContext();
        string source = "xychart" + (horizontal ? " horizontal" : "") + "\naccTitle: One recorded value\nx-axis " + (category ? "[One]" : "10 --> 20")
            + "\ny-axis 0 --> 10\nline \"Measured\" [4]";
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.True(CartesianLayout.Arrange(context.ParseReused(source), options, null, out PixelSceneBuilder? builder, out _));
        PixelCommand marker = Assert.Single(builder.Commands, command => command.Kind == PixelCommandKind.FillEllipse);
        ChartView chart = scene.Chart!;
        var points = new ChartHit[1];
        Assert.Equal(1, chart.NearestAt(category ? 0 : 10, points));
        Assert.Equal(category ? 0 : 10, points[0].X);
        Assert.Equal(4, points[0].Y);
        Vector2 expected = points[0].Position;
        Assert.Equal(expected.X, marker.A.X, 3);
        Assert.Equal(expected.Y, marker.A.Y, 3);
        Assert.True(marker.B.X > 0 && marker.B.Y > 0);
        Assert.Equal(chart.Model.Series[0].Color, marker.Ink.Rgb);
        Assert.Equal("One recorded value", scene.AccessibleTitle);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
        ChartHit hit = Assert.IsType<ChartHit>(chart.HitTest(expected));
        Assert.Equal(0, hit.Series);
        Assert.Equal(0, hit.Index);
    }

    [Fact]
    public void UnequalLineSeries_MarkOnlyTheSingletonAndRetainTheOtherSegment() {
        using var context = new MermaidParserContext();
        const string source = "xychart\nx-axis 10 --> 20\ny-axis 0 --> 10\nline [2,8]\nline [4]";
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? builder, out _));
        Assert.Single(builder.Commands, command => command.Kind == PixelCommandKind.FillEllipse);
        Assert.Single(builder.Commands, command => command.Kind == PixelCommandKind.StrokePolyline);
    }

    [Fact]
    public void InferredConstantDomains_KeepTheSingletonCenteredAndItsActualValue() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("xychart\nline [4]");
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.True(CartesianLayout.Arrange(context.ParseReused(document.SourceText), options, null, out PixelSceneBuilder? builder, out _));
        PixelCommand marker = Assert.Single(builder.Commands, command => command.Kind == PixelCommandKind.FillEllipse);
        ChartView chart = scene.Chart!;
        Assert.Equal((chart.Plot.Min + chart.Plot.Max) / 2, marker.A);
        ChartHit hit = Assert.IsType<ChartHit>(chart.HitTest(marker.A));
        Assert.Equal(1, hit.X);
        Assert.Equal(4, hit.Y);
        Assert.True(chart.XRange.Minimum < 1 && chart.XRange.Maximum > 1);
        Assert.True(chart.YRange.Minimum < 4 && chart.YRange.Maximum > 4);
    }

    [Theory]
    [InlineData("x-axis [One]\ny-axis 0 --> 10\nline [4,8]", 1)]
    [InlineData("x-axis 10 --> 20\ny-axis 0 --> 10\nline [20]", 0)]
    [InlineData("x-axis [One,Two]\ny-axis 0 --> 10\nline [4,8]", 0)]
    [InlineData("x-axis [One]\ny-axis 0 --> 10\nbar [4]", 0)]
    public void EffectiveSingletonClipping_RespectsTheViewportAndOtherSeriesKinds(string body, int markers) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("xychart\n" + body);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? builder, out _));
        Assert.Equal(markers, builder.Commands.Count(command => command.Kind == PixelCommandKind.FillEllipse));
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
