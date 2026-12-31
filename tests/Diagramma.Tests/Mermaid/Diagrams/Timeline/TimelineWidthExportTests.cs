using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Timeline;

[Collection(SerialImaging.Name)]
public sealed class TimelineWidthExportTests {
    [Theory]
    [InlineData(false, 300)]
    [InlineData(false, 600)]
    [InlineData(true, 300)]
    [InlineData(true, 600)]
    public void FittedPeriods_RetainSvgTextCpuGlyphsAndSourceOwnedHits(bool modern, int width) {
        const string source = "timeline\ntitle Release\nsection Delivery\n2025 : Design\n2026 : Build : Ship";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = width };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.Empty(document.Diagnostics.ToArray());
        XNamespace ns = "http://www.w3.org/2000/svg";
        string[] labels = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants(ns + "text").Select(label => label.Value).ToArray();
        foreach (string value in new[] { "Release", "Delivery", "2025", "2026", "Design", "Build", "Ship" })
            Assert.Contains(value, labels);
        Assert.True(TimelineLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        var withoutText = new PixelScene(builder.Commands.Where(command => command.Kind != PixelCommandKind.Label).ToArray(),
            builder.Points.ToArray(), [], size.X, size.Y);
        var shapes = new RgbaRaster();
        var glyphs = new RgbaRaster();
        withoutText.Rasterize(shapes);
        scene.Rasterize(glyphs, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(shapes.Width, glyphs.Width);
        Assert.Equal(shapes.Height, glyphs.Height);
        Assert.InRange(glyphs.Width, 1, width + 1);
        Assert.False(shapes.Pixels.Span.SequenceEqual(glyphs.Pixels.Span), "CPU output must retain the SVG label glyphs.");
        foreach (ScenePart part in scene.Parts) {
            GeometryLabel label = Assert.Single(builder.Labels, label => label.Value == part.Text);
            int hit = scene.HitTest(new(label.Left + (label.Width / 2), label.Y), 0);
            Assert.InRange(hit, 0, scene.Parts.Count - 1);
            Assert.Equal(part, scene.Parts[hit]);
            SourceSpan span = Assert.IsType<SourceSpan>(part.SourceSpan);
            Assert.Contains(part.Text, source.Substring(span.Start, span.Length));
        }
    }
}
