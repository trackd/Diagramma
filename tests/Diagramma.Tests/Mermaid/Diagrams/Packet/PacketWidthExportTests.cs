using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Mermaid.Diagrams.Packet;

[Collection(SerialImaging.Name)]
public sealed class PacketWidthExportTests {
    [Theory]
    [InlineData(false, 300)]
    [InlineData(false, 600)]
    [InlineData(true, 300)]
    [InlineData(true, 600)]
    public void FittedFields_RetainSvgTextCpuGlyphsAndSourceOwnedHitAreas(bool modern, int width) {
        const string source = "packet-beta\ntitle Header\n0-7: \"Version\"\n8-15: \"Length\"\n16-31: \"Payload\"";
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var options = new PixelLayoutOptions {
            Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic, AvailableWidth = width,
        };
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options));
        Assert.Empty(document.Diagnostics.ToArray());
        XNamespace ns = "http://www.w3.org/2000/svg";
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        string[] labels = svg.Descendants(ns + "text").Select(text => text.Value).ToArray();
        foreach (string value in new[] { "0", "7", "8", "15", "16", "31", "Version", "Length", "Payload", "Header" })
            Assert.Contains(value, labels);
        var shapes = new RgbaRaster();
        var glyphs = new RgbaRaster();
        Assert.True(PacketLowering.Lower(document, options, null, out var builder, out var size));
        // Pixel scenes always bake labels; the control keeps the exact shapes but omits their text commands.
        var withoutText = new PixelScene(builder.Commands.Where(command => command.Kind != PixelCommandKind.Label).ToArray(),
            builder.Points.ToArray(), [], size.X, size.Y);
        withoutText.Rasterize(shapes);
        scene.Rasterize(glyphs, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(shapes.Width, glyphs.Width);
        Assert.Equal(shapes.Height, glyphs.Height);
        Assert.InRange(glyphs.Width, width / 2, width + 2);
        Assert.False(shapes.Pixels.Span.SequenceEqual(glyphs.Pixels.Span), "CPU output must include the retained SVG label glyphs.");
        Assert.Equal(3, scene.Parts.Count);
        for (int i = 0; i < scene.Parts.Count; i++) {
            var part = scene.Parts[i];
            var span = Assert.IsType<SourceSpan>(part.SourceSpan);
            Assert.Contains(new[] { "0-7: \"Version\"", "8-15: \"Length\"", "16-31: \"Payload\"" }[i], source.Substring(span.Start, span.Length));
            var (min, max) = scene.PartBounds(i);
            Assert.Equal(i, scene.HitTest((min + max) / 2, 0));
        }
    }
}
