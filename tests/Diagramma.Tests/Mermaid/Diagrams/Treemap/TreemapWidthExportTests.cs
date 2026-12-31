using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Treemap;

[Collection(SerialImaging.Name)]
public sealed class TreemapWidthExportTests {
    [Theory]
    [InlineData(false, 300)]
    [InlineData(false, 600)]
    [InlineData(true, 300)]
    [InlineData(true, 600)]
    public void FittedHierarchy_RetainsSvgTextCpuGlyphsAndSourceOwnedHits(bool modern, int width) {
        const string source = "treemap-beta\n\"Budget\"\n  \"Build\": 6\n  \"Test\": 3\n  \"Docs\": 1";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = width };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.Empty(document.Diagnostics.ToArray());
        XNamespace ns = "http://www.w3.org/2000/svg";
        var xml = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        string[] labels = xml.Descendants(ns + "text").Select(label => label.Value).ToArray();
        foreach (string value in new[] { "Budget", "Build", "Test", "Docs", "10", "6", "3", "1" })
            Assert.Contains(value, labels);
        Assert.True(TreemapLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        var withoutText = new PixelScene(builder.Commands.Where(command => command.Kind != PixelCommandKind.Label).ToArray(),
            builder.Points.ToArray(), [], size.X, size.Y);
        var shapes = new RgbaRaster();
        var glyphs = new RgbaRaster();
        withoutText.Rasterize(shapes);
        scene.Rasterize(glyphs, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(shapes.Width, glyphs.Width);
        Assert.Equal(shapes.Height, glyphs.Height);
        Assert.InRange(glyphs.Width, width / 2, width + 1);
        Assert.False(shapes.Pixels.Span.SequenceEqual(glyphs.Pixels.Span), "CPU output must retain the SVG label glyphs.");
        for (int i = 1; i < scene.Parts.Count; i++) {
            (Vector2 min, Vector2 max) = scene.PartBounds(i);
            Assert.Equal(i, scene.HitTest((min + max) / 2, 0));
            SourceSpan span = Assert.IsType<SourceSpan>(scene.Parts[i].SourceSpan);
            Assert.Contains(scene.Parts[i].Text, source.Substring(span.Start, span.Length));
        }
    }
}
