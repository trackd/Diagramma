using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Entity;

[Collection(SerialImaging.Name)]
public sealed class EntityWidthExportTests {
    [Theory]
    [InlineData(300)]
    [InlineData(600)]
    public void CompactedForks_KeepSvgCpuGlyphsAndOriginalHitRanges(int width) {
        const string source = "erDiagram\nA ||--o| B : optional\nA ||--|{ C : required\nA ||--o{ D : several";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.True(EntityLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.True(size.X <= 450);
        XNamespace ns = "http://www.w3.org/2000/svg";
        string[] labels = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants(ns + "text").Select(label => label.Value).ToArray();
        foreach (string value in new[] { "A", "B", "C", "D", "optional", "required", "several" })
            Assert.Contains(value, labels);
        for (int i = 0; i < scene.Parts.Count; i++) {
            (Vector2 min, Vector2 max) = scene.PartBounds(i);
            Assert.True(min.X >= 0 && min.Y >= 0 && max.X <= size.X + 0.1f && max.Y <= size.Y + 0.1f);
        }
        foreach (string id in new[] { "A", "B", "C", "D" }) {
            GeometryLabel label = Assert.Single(drawing.Labels, label => label.Value == id);
            int hit = scene.HitTest(new(label.Left + (label.Width / 2), label.Y), 0);
            Assert.InRange(hit, 0, scene.Parts.Count - 1);
            Assert.Equal(id, scene.Parts[hit].Id);
            SourceSpan span = Assert.IsType<SourceSpan>(scene.Parts[hit].SourceSpan);
            Assert.Equal(id, source.Substring(span.Start, span.Length));
        }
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
