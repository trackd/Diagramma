using Diagramma.Imaging;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Imaging.Security;

/// <summary>A raster over 16 megapixels is reported and refused without a throw (security audit finding 4).</summary>
public sealed class RasterLimitTests {
    // 120 bytes of configuration ask for a raster of gigapixels.
    private const string Huge = "---\nconfig:\n  gantt:\n    barHeight: 1e7\n    leftPadding: 1e7\n---\ngantt\ndateFormat YYYY-MM-DD\nsection s\nt :a1, 2024-01-01, 3d";

    [Fact]
    public void AHugeRaster_IsReported_AndRefusedWithoutAThrow() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Huge);
        PixelScene scene = MermaidDiagram.Arrange(document);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.RasterTooLarge);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.False(scene.CanRasterize(out int width, out int height));
        Assert.Equal((0, 0), (width, height));
        var renderer = new ImageRenderer();
        Assert.False(renderer.TryRenderPng(scene, out byte[]? png));
        Assert.Null(png);
        Assert.Throws<MermaidException>(() => renderer.RenderPng(scene));
        Assert.StartsWith("<svg", renderer.RenderSvg(scene), StringComparison.Ordinal);
    }

    [Fact]
    public void ASmallRaster_IsDrawn() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\nA --> B");
        PixelScene scene = MermaidDiagram.Arrange(document);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.RasterTooLarge);
        Assert.True(scene.CanRasterize(out int width, out int height));
        Assert.Equal(scene.GetSize(), (width, height));
        Assert.True(new ImageRenderer().TryRenderPng(scene, out byte[]? png));
        Assert.Equal(new ImageRenderer().RenderPng(scene), png);
    }

    // A size that is not finite never reaches a host from arrange (it is LayoutFailed there); a scene that has one anyway is
    // refused by CanRasterize rather than thrown from.
    [Theory]
    [InlineData(float.NegativeInfinity)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NaN)]
    public void NonFiniteSize_IsRefusedWithoutThrowing(float height) {
        var scene = new PixelScene([], [], [], 0, height);
        Assert.False(scene.CanRasterize(out int width, out int rows));
        Assert.Equal((0, 0), (width, rows));
        Assert.False(new ImageRenderer().TryRenderPng(scene, out byte[]? png));
        Assert.Null(png);
    }

    // The largest image there is, all of it under each line or box: a solid line's pixel counts as 6 filled ones, a wide dashed one's as 48.
    [Theory]
    [InlineData("line", 42)]
    [InlineData("dashes", 5)]
    [InlineData("box", 256)]
    public void ADrawingThatPaintsTooMuch_IsRefused_AndOneJustUnderItIsNot(string kind, int most) {
        const int Size = 4096;
        var options = new RasterOptions { LineWidth = 1 };
        Assert.True(Of(most).CanRasterize(out int width, out int height, options));
        Assert.Equal((Size, Size), (width, height));
        PixelScene over = Of(most + 1);
        Assert.False(over.CanRasterize(out width, out height, options));
        Assert.Equal((0, 0), (width, height));
        Assert.Throws<MermaidException>(() => over.Rasterize(new RgbaRaster(), options));

        PixelScene Of(int count) {
            var builder = new PixelSceneBuilder();
            for (int i = 0; i < count; i++) {
                if (kind == "box")
                    builder.FillRectangle(new(0, 0), new(Size, Size), 0, 0xff0000);
                else
                    builder.StrokePolyline([new(0, Size / 2), new(Size, Size / 2)], 0xff0000, 2 * Size, kind == "dashes");
            }
            return builder.Build(Size, Size);
        }
    }

    [Fact]
    public void ASourceWithManyVeryWideLines_IsRefusedInEveryImage_AndDrawnAsSvg() {
        var source = new System.Text.StringBuilder("flowchart LR\n");
        for (int i = 0; i < 40; i++)
            source.Append(System.Globalization.CultureInfo.InvariantCulture, $"n{i} --> n{((i * 7) + 1) % 40}\n");
        using var context = new MermaidParserContext();
        PixelScene narrow = MermaidDiagram.Arrange(context.ParseReused(source.ToString()));
        PixelScene wide = MermaidDiagram.Arrange(context.ParseReused(source + "linkStyle default stroke-width:1000px,stroke-dasharray:5 3 2 7\n"));
        var raster = new RasterOptions { Scale = 2 };
        Assert.True(narrow.CanRasterize(out _, out _, raster));
        Assert.False(wide.CanRasterize(out _, out _, raster));

        var renderer = new ImageRenderer();
        Assert.False(renderer.TryRenderPng(wide, out byte[]? png, new ImageOptions { Raster = raster }));
        Assert.Null(png);
        Assert.Contains("too wide", Assert.Throws<MermaidException>(() => renderer.RenderPng(wide, new ImageOptions { Raster = raster })).Message, StringComparison.Ordinal);
        foreach (ImageProtocol protocol in new[] { ImageProtocol.Sixel, ImageProtocol.Kitty, ImageProtocol.ITerm2 }) {
            var options = new ImageOptions { Protocol = protocol, Raster = raster };
            Assert.Throws<MermaidException>(() => renderer.RenderTerminal(wide, options));
            Assert.Throws<MermaidException>(() => new FrameRenderer().Render(wide, 0, 0, new System.Buffers.ArrayBufferWriter<char>(), options));
        }
        Assert.StartsWith("<svg", renderer.RenderSvg(wide), StringComparison.Ordinal);
    }

    // A radar curve below its least value goes through the middle and crosses itself, so its halves would cancel in a signed sum.
    [Fact]
    public void AnOutlineThatCrossesItself_CountsForAllItPaints() {
        Assert.Equal(10_000, PixelScene.Inside([new(0, 0), new(100, 0), new(100, 100), new(0, 100)]));
        Assert.InRange(PixelScene.Inside([new(0, 0), new(100, 100), new(100, 0), new(0, 100)]), 5_000, 10_000);

        const int Size = 200;
        var random = new Random(1);
        for (int n = 0; n < 200; n++) {
            var outline = new System.Numerics.Vector2[random.Next(3, 12)];
            foreach (ref System.Numerics.Vector2 point in outline.AsSpan())
                point = new(random.NextSingle() * Size, random.NextSingle() * Size);
            var pixels = new byte[Size * Size * 4];
            var painter = new PixelPainter(pixels, Size, Size, new float[Size + 2]);
            painter.SetInk(new RgbaColor(0));
            painter.FillPolygon(outline);
            double painted = 0;
            for (int i = 3; i < pixels.Length; i += 4)
                painted += pixels[i] / 255.0;
            // The painter samples each row four times.
            Assert.InRange(painted, 0, PixelScene.Inside(outline) + 30);
        }
    }
}
