using System.Globalization;
using System.Numerics;
using Diagramma.Charts;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

public sealed class CartesianHeightTests {
    private const string Body = "xychart\ntitle Revenue\nx-axis Months [Jan,Feb,Mar]\ny-axis Sales 0 --> 100\nbar Orders [20,40,60]\nline Trend [30,50,70]";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShortHorizontalCategories_KeepEveryRowReadableBeforeOptionalFurniture(bool modern) {
        string source = "%%{init:{'xyChart':{'height':180}}}%%\n" + Body.Replace("xychart\n", "xychart horizontal\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel[] categories = drawing.Labels.Where(label => label.Value is "Jan" or "Feb" or "Mar").OrderBy(label => label.Y).ToArray();
        Assert.Equal(3, categories.Length);
        for (int i = 1; i < categories.Length; i++)
            Assert.True(categories[i].Y - categories[i - 1].Y >= (categories[i].LineHeight + categories[i - 1].LineHeight) / 2);
        Assert.Equal(180, size.Y);
        Assert.Equal(new[] { "Jan", "Feb", "Mar" }, drawing.Chart!.Model.XAxis.Categories);
        Assert.Equal("Revenue", drawing.Chart.Model.Title);
        Assert.Equal(new[] { "Orders", "Trend" }, drawing.Chart.Model.Series.Select(series => series.Name));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ShortNumericTickMarks_FollowTheReadableLabelDensity() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{'xyChart':{'height':180}}}%%\n" + Body);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? drawing, out _));
        int labels = drawing.Labels.Count(label => double.TryParse(label.Value, CultureInfo.InvariantCulture, out _));
        int marks = drawing.Commands.Count(command => command.Kind == PixelCommandKind.StrokeLine && command.A.Y == command.B.Y && command.B.X < drawing.Chart!.Plot.Min.X);
        Assert.InRange(labels, 2, 10);
        Assert.Equal(labels, marks);
        Assert.Equal(11, drawing.Chart!.Model.YAxis.Ticks!.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NormalHeight_KeepsEveryNumericTickAndHiddenLabelsStayHidden(bool modern) {
        using var context = new MermaidParserContext();
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        Assert.True(CartesianLayout.Arrange(context.ParseReused(Body), options, null, out PixelSceneBuilder? natural, out _));
        GeometryLabel[] labels = natural.Labels.Where(label => double.TryParse(label.Value, CultureInfo.InvariantCulture, out _)).ToArray();
        Assert.Equal(11, labels.Length);
        string hidden = "%%{init:{'xyChart':{'yAxis':{'showLabel':false}}}}%%\n" + Body;
        Assert.True(CartesianLayout.Arrange(context.ParseReused(hidden), options, null, out PixelSceneBuilder? withoutLabels, out _));
        Assert.DoesNotContain(withoutLabels.Labels, label => double.TryParse(label.Value, CultureInfo.InvariantCulture, out _));
    }

    [Fact]
    public void ModernNumericTicks_ExportTheirMeasuredLineHeight() {
        using var context = new MermaidParserContext();
        Assert.True(CartesianLayout.Arrange(context.ParseReused(Body), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? drawing, out _));
        GeometryLabel[] labels = drawing.Labels.Where(label => double.TryParse(label.Value, CultureInfo.InvariantCulture, out _)).ToArray();
        Assert.NotEmpty(labels);
        Assert.All(labels, label => Assert.Equal(label.FontSize * 1.15f, label.LineHeight));
    }

    [Theory]
    [InlineData(false, 180)]
    [InlineData(true, 180)]
    [InlineData(false, 300)]
    [InlineData(true, 300)]
    public void AuthoredNumericFont_ControlsMeasuredDensityWithoutShrinking(bool modern, int height) {
        string source = "%%{init:{'xyChart':{'height':" + height + ",'yAxis':{'labelFontSize':28}}}}%%\n" + Body;
        using var context = new MermaidParserContext();
        Assert.True(CartesianLayout.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, null, out PixelSceneBuilder? drawing, out _));
        GeometryLabel[] labels = drawing.Labels.Where(label => double.TryParse(label.Value, CultureInfo.InvariantCulture, out _)).OrderBy(label => label.Y).ToArray();
        Assert.Contains(labels, label => label.Value == "0");
        Assert.Contains(labels, label => label.Value == "100");
        Assert.All(labels, label => Assert.Equal(28, label.FontSize));
        for (int i = 1; i < labels.Length; i++)
            Assert.True(labels[i].Y - labels[i - 1].Y >= (labels[i].LineHeight + labels[i - 1].LineHeight) / 2);
    }

    [Fact]
    public void ReducedLabelDensity_KeepsOriginalTicksDataAndHitSpans() {
        string source = "%%{init:{'xyChart':{'height':180}}}%%\n" + Body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300 }));
        ChartView view = scene.Chart!;
        Assert.Equal(11, view.Model.YAxis.Ticks!.Count);
        Assert.Equal((0d, 100d), view.YRange);
        Span<ChartHit> hits = stackalloc ChartHit[2];
        Assert.Equal(2, view.NearestAt(1, hits));
        Assert.Equal(40, hits[0].Y);
        int authoredPart = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].SourceSpan is SourceSpan value && document.Text(value).SequenceEqual("40"));
        (Vector2 min, Vector2 max) = scene.PartBounds(authoredPart);
        int part = scene.HitTest((min + max) / 2, 0.1f);
        Assert.InRange(part, 0, scene.Parts.Count - 1);
        SourceSpan span = Assert.IsType<SourceSpan>(scene.Parts[part].SourceSpan);
        Assert.Equal("40", document.Text(span).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, 200)]
    [InlineData(false, 180)]
    [InlineData(false, 300)]
    [InlineData(true, 120)]
    [InlineData(true, 180)]
    [InlineData(true, 300)]
    public void ShortNumericAxes_KeepSeparatedLabelsAndRangeEndpoints(bool modern, int height) {
        string source = "%%{init:{'xyChart':{'height':" + height + "}}}%%\n" + Body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 300 };
        Assert.True(CartesianLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel[] labels = drawing.Labels.Where(label => double.TryParse(label.Value, CultureInfo.InvariantCulture, out _)).OrderBy(label => label.Y).ToArray();
        Assert.Contains(labels, label => label.Value == "0");
        Assert.Contains(labels, label => label.Value == "100");
        for (int i = 1; i < labels.Length; i++) {
            Assert.True(labels[i].Y - labels[i - 1].Y >= (labels[i].LineHeight + labels[i - 1].LineHeight) / 2,
                $"Overlapping {labels[i - 1].Value}/{labels[i].Value} in {height}px: {labels[i].Y - labels[i - 1].Y}.");
        }

        Assert.Equal(height, size.Y);
        Assert.Equal((0d, 100d), drawing.Chart!.YRange);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
