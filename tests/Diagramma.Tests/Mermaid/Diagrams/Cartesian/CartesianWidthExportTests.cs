using System.Numerics;
using Diagramma.Charts;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

[Collection(SerialImaging.Name)]
public sealed class CartesianWidthExportTests {
    [Theory]
    [InlineData(300)]
    [InlineData(600)]
    public void ClassicNumericEndpoints_StayInsideFittedCanvas(int width) {
        const string source = "xychart\ntitle Load\nx-axis Time 0 --> 100\ny-axis Value -0.4 --> 0.4\nline [-0.3,0,0.3]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { Width = width }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel endpoint = Assert.Single(drawing.Labels, label => label.Value == "100");
        Assert.True(endpoint.Left + endpoint.Width <= size.X, $"Numeric endpoint exceeds {size.X}: {endpoint.Left + endpoint.Width}.");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void HiddenBottomDecorations_KeepClassicVerticalTickInsideCanvas() {
        const string source = "%%{init:{'xyChart':{'xAxis':{'showTitle':false,'showLabel':false},'showLegend':false}}}%%\nxychart\nx-axis [Jan,Feb,Mar]\ny-axis 0 --> 100\nbar [20,40,60]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel endpoint = Assert.Single(drawing.Labels, label => label.Value == "0");
        Assert.True(endpoint.Y + (endpoint.LineHeight / 2) <= size.Y);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FittedCharts_RetainCpuGlyphsWholePartsAndSourceOwnedHits(bool modern, bool horizontal) {
        string source = "xychart" + (horizontal ? " horizontal" : "") + "\ntitle Revenue\nx-axis Months [Jan,Feb,Mar]\ny-axis Sales 0 --> 100\nbar Orders [20,40,60]\nline Trend [30,50,70]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 300 };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.True(CartesianLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.Equal(300, size.X);
        Assert.Equal(14, Assert.Single(drawing.Labels, label => label.Value == "Feb").FontSize);
        Assert.Equal(20, Assert.Single(drawing.Labels, label => label.Value == "Revenue").FontSize);
        for (int i = 0; i < scene.Parts.Count; i++) {
            (Vector2 min, Vector2 max) = scene.PartBounds(i);
            Assert.True(min.X >= -0.1f && min.Y >= -0.1f && max.X <= size.X + 0.1f && max.Y <= size.Y + 0.1f);
        }
        Span<ChartHit> hits = stackalloc ChartHit[2];
        Assert.Equal(2, scene.Chart!.NearestAt(1, hits));
        Assert.Equal(0, hits[0].Series);
        Assert.Equal(1, hits[0].Index);
        Assert.Equal(40, hits[0].Y);
        int part = scene.HitTest(hits[0].Position, 0.1f);
        Assert.InRange(part, 0, scene.Parts.Count - 1);
        SourceSpan span = Assert.IsType<SourceSpan>(scene.Parts[part].SourceSpan);
        Assert.Equal("40", source.Substring(span.Start, span.Length));
        var noText = new PixelScene(drawing.Commands.Where(command => command.Kind != PixelCommandKind.Label).ToArray(), drawing.Points.ToArray(), [], size.X, size.Y);
        var shapes = new RgbaRaster();
        var glyphs = new RgbaRaster();
        noText.Rasterize(shapes);
        scene.Rasterize(glyphs, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(shapes.Width, glyphs.Width);
        Assert.Equal(shapes.Height, glyphs.Height);
        Assert.False(shapes.Pixels.Span.SequenceEqual(glyphs.Pixels.Span));
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
