using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4BetaWidthExportTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WrappedTitleInk_ReachesCpuAndLeavesGroupSourceHitsIntact(bool modern) {
        string title = string.Concat(Enumerable.Repeat("ReadableTitle", 18));
        string header = string.Concat(Enumerable.Repeat("BoundaryIdentifier", 12));
        string source = "%%{init:{\"themeVariables\":{\"c4TitleColor\":\"#123456\"}}}%%\nc4-beta\nlegend off\ntitle " + title
            + "\ngroup g \"" + header + "\" {\ncontainer a \"API\"\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 300 };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.True(C4BetaLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.InRange(size.X, 160, 301);
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        string text = string.Concat(XDocument.Parse(svg).Descendants(ns + "text").Select(label => label.Value));
        Assert.Contains(title, text);
        Assert.Contains(header, text);
        Assert.Contains("#123456", svg);
        GeometryLabel[] titleLabels = drawing.Labels.Where(label => label.Color == 0x123456).ToArray();
        Assert.True(titleLabels.Length > 1);
        Assert.Equal(title, string.Concat(titleLabels.Select(label => label.Value)));
        foreach (GeometryLabel label in drawing.Labels.Where(label => header.Contains(label.Value, StringComparison.Ordinal) && label.Value.Length > 0)) {
            int hit = scene.HitTest(new(label.Left + (label.Width / 2), label.Y), 0);
            Assert.InRange(hit, 0, scene.Parts.Count - 1);
            Assert.Equal("g", scene.Parts[hit].Id);
            Assert.Contains(header, document.Text(scene.Parts[hit].SourceSpan!.Value).ToString(), StringComparison.Ordinal);
        }
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        bool ink = false;
        foreach (GeometryLabel label in titleLabels) {
            for (int y = Math.Max(0, (int)(label.Y - (label.LineHeight / 2))); y < Math.Min(raster.Height, label.Y + (label.LineHeight / 2)) && !ink; y++) {
                for (int x = Math.Max(0, (int)label.Left); x < Math.Min(raster.Width, label.Left + label.Width) && !ink; x++) {
                    ReadOnlySpan<byte> pixel = raster.Pixels.Span.Slice(((y * raster.Width) + x) * 4, 4);
                    ink = pixel[0] == 0x12 && pixel[1] == 0x34 && pixel[2] == 0x56;
                }
            }
        }
        Assert.True(ink, "CPU glyphs must keep the authored wrapped-title colour.");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, 300)]
    [InlineData(false, 600)]
    [InlineData(true, 300)]
    [InlineData(true, 600)]
    public void WrappedFields_RetainSvgCpuGlyphsAndSourceOwnedHits(bool modern, int width) {
        string word = string.Concat(Enumerable.Repeat("ReadableIdentifier", 12));
        string declaration = "container api \"" + word + "\"";
        string source = "c4-beta\nlegend off\n" + declaration;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = width };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        XNamespace ns = "http://www.w3.org/2000/svg";
        IEnumerable<string> labels = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants(ns + "text").Select(label => label.Value);
        Assert.Contains(word, string.Concat(labels));
        Assert.True(C4BetaLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.InRange(size.X, 160, width + 1);
        foreach (GeometryLabel label in drawing.Labels) {
            int hit = scene.HitTest(new(label.Left + (label.Width / 2), label.Y), 0);
            Assert.InRange(hit, 0, scene.Parts.Count - 1);
            Assert.Equal("api", scene.Parts[hit].Id);
            SourceSpan span = Assert.IsType<SourceSpan>(scene.Parts[hit].SourceSpan);
            Assert.Equal(declaration, source.Substring(span.Start, span.Length));
        }
        (Vector2 min, Vector2 max) = scene.PartBounds(0);
        Assert.True(min.X >= 0 && min.Y >= 0 && max.X <= size.X && max.Y <= size.Y);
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
