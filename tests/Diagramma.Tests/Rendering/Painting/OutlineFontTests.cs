using System.Numerics;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Rendering.Painting;

[Collection(SerialImaging.Name)]
public sealed class OutlineFontTests {
    private const int Width = 160, Height = 60;

    private static RgbaRaster Draw(string text, float size = 32, float left = 10, float stretch = 1, LabelDecoration decoration = LabelDecoration.None, string? family = null) {
        var raster = new RgbaRaster();
        Draw(raster, text, size, left, stretch, decoration, family);
        return raster;
    }

    private static void Draw(RgbaRaster raster, string text, float size, float left, float stretch, LabelDecoration decoration, string? family) {
        Span<Vector2> scratch = stackalloc Vector2[512];
        var sink = new PixelSink(new PixelPainter(raster.Reset(Width, Height, -1), Width, Height, raster.Coverage), scratch, true, -1);
        var font = new LabelFont { Size = size, Kind = family is null ? LabelFontKind.Sans : LabelFontKind.Monospace };
        sink.DrawLabel(new GeometryLabel {
            Color = 0,
            X = left,
            Y = 30,
            Width = font.Measure(text) * stretch,
            FontSize = size,
            LineHeight = size * 1.5f,
            FontFamily = font.Family,
            Value = text,
            Decoration = decoration,
        });
    }

    private static (int Left, int Top, int Right, int Bottom) Ink(RgbaRaster raster) {
        (int left, int top, int right, int bottom) = (Width, Height, 0, 0);
        for (int y = 0; y < Height; y++) {
            for (int x = 0; x < Width; x++) {
                if (ImagingSamples.Alpha(raster, x, y) >= 64)
                    (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x + 1), Math.Max(bottom, y + 1));
            }
        }
        return (left, top, right, bottom);
    }

    private static float Area(RgbaRaster raster) {
        float area = 0;
        for (int i = 3; i < raster.Pixels.Length; i += 4)
            area += raster.Pixels.Span[i] / 255f;
        return area;
    }

    [Fact]
    public void Letters_KeepTheirProportions() {
        // Arial's H is 0.716 em high and 0.561 em wide between its stems' outer edges.
        (int left, int top, int right, int bottom) = Ink(Draw("H"));
        Assert.InRange(bottom - top, 22, 24);
        Assert.InRange(right - left, 17, 20);
    }

    [Fact]
    public void Counters_StayOpen() {
        RgbaRaster raster = Draw("O");
        (int left, int top, int right, int bottom) = Ink(raster);
        Assert.Equal(0, ImagingSamples.Alpha(raster, (left + right) / 2, (top + bottom) / 2));
    }

    [Theory]
    [InlineData("å", "a")]
    [InlineData("Ü", "U")]
    [InlineData("ł", "l")]
    [InlineData("Ж", "X")]
    [InlineData("Ω", "O")]
    [InlineData("→", "-")]
    public void NonAscii_DrawsItsOwnGlyph(string text, string other) {
        Assert.NotEqual(-1, OutlineFont.Sans.Find(text[0]));
        Assert.NotEqual(-1, OutlineFont.Monospace.Find(text[0]));
        Assert.True(Area(Draw(text)) > 10);
        Assert.False(Draw(text).Pixels.Span.SequenceEqual(Draw(other).Pixels.Span));
    }

    [Fact]
    public void DecomposedText_DrawsAsComposed() =>
        Assert.True(Draw("å").Pixels.Span.SequenceEqual(Draw("å").Pixels.Span));

    [Theory]
    [InlineData("日")]
    [InlineData("\U0001F600")]
    [InlineData("\uD800")]
    [InlineData("\uD800́")]
    public void MissingGlyphs_DrawABox(string text) => Assert.True(Ink(Draw(text)).Right > 0);

    [Theory]
    [InlineData("\u2028")]
    [InlineData("\u2029")]
    [InlineData("\u00AD")]
    [InlineData("\u200B")]
    [InlineData("\u200D")]
    [InlineData("\u2060")]
    [InlineData("\uFEFF")]
    [InlineData("\u3000")]
    [InlineData("\t")]
    public void InvisibleCharacters_DrawNothing(string text) {
        Assert.Equal(0, Area(Draw(text)));
        Assert.Equal(0, Area(Draw(text, family: "monospace")));
    }

    [Fact]
    public void BoxDrawing_DrawsItsArms() {
        // ─ spans its advance on the middle of the content area; │ the content area's height; ┼ both.
        float advance = new LabelFont { Size = 32 }.Measure("─");
        (int left, int top, int right, int bottom) = Ink(Draw("─"));
        Assert.InRange(right - left, (int)advance - 1, (int)advance + 1);
        Assert.InRange(bottom - top, 1, 4);
        (left, top, right, bottom) = Ink(Draw("│"));
        Assert.InRange(right - left, 1, 4);
        Assert.InRange(bottom - top, 33, 37);
        (int crossLeft, int crossTop, int crossRight, int crossBottom) = Ink(Draw("┼"));
        Assert.True(crossRight - crossLeft > 10 && crossBottom - crossTop > 30);
        Assert.True(Area(Draw("━")) > Area(Draw("─")) * 1.5f);
        Assert.True(Area(Draw("═")) > Area(Draw("─")) * 1.5f);
        Assert.True(Area(Draw("╳")) > Area(Draw("╱")));
        // Not the missing-glyph box: a lone arm draws ink on one side of the centre only.
        (left, _, right, _) = Ink(Draw("╶"));
        Assert.True(left > 10 + (advance / 3));
    }

    [Fact]
    public void BoxGlyph_IsTheOutlineConnectorsTable() {
        foreach ((char glyph, int arms) in new[] { ('─', 10), ('│', 5), ('├', 7), ('└', 3), ('┌', 6), ('┐', 12), ('┘', 9), ('┬', 14), ('┴', 11), ('┤', 13), ('┼', 15), ('╪', 15) })
            Assert.Equal(arms, BoxGlyph.Arms(glyph));
        for (char glyph = '\u2500'; glyph <= '\u257F'; glyph++)
            Assert.NotEqual(0, BoxGlyph.Shape(glyph));
        Assert.Equal(0, BoxGlyph.Shape('\u2580'));
        Assert.Equal(0, BoxGlyph.Arms('╱'));
    }

    [Fact]
    public void EveryGlyph_FitsTheEdgeBudgetAndCloses() {
        Span<Vector4> edges = stackalloc Vector4[OutlineFont.MaxEdges];
        foreach (OutlineFont font in (OutlineFont[])[OutlineFont.Sans, OutlineFont.Monospace]) {
            Assert.True(font.Count > 600);
            for (int i = 0; i < font.Count; i++) {
                Assert.Equal(i, font.Find(font.Code(i)));
                // 4096 pixels flattens with the most steps.
                int count = font.Flatten(i, default, 4096, 4096, 0, edges);
                Vector2 sum = default;
                foreach (Vector4 edge in edges[..count])
                    sum += new Vector2(edge.Z - edge.X, edge.W - edge.Y);
                Assert.InRange(sum.Length(), 0, 0.5f);
            }
        }
    }

    [Fact]
    public void SansAdvances_AreTheMeasuredOnes() {
        for (int i = 0; i < OutlineFont.Sans.Count; i++) {
            char code = OutlineFont.Sans.Code(i);
            if (code is < (char)256 and not (char)0xAD)
                Assert.True(Math.Abs(LabelFont.Advances[code] - OutlineFont.Sans.Advance(i)) <= 1, $"U+{(int)code:X4} {LabelFont.Advances[code]} {OutlineFont.Sans.Advance(i)}");
        }
    }

    [Fact]
    public void Decorations_ChangeTheInk() {
        float plain = Area(Draw("Hi"));
        Assert.True(Area(Draw("Hi", decoration: LabelDecoration.Bold)) > plain * 1.15f);
        Assert.True(Area(Draw("Hi", decoration: LabelDecoration.Underline)) > plain + 20);
        Assert.False(Draw("Hi").Pixels.Span.SequenceEqual(Draw("Hi", decoration: LabelDecoration.Italic).Pixels.Span));
    }

    [Fact]
    public void Stretch_FillsTheGivenWidth() {
        int plain = Ink(Draw("HHH")).Right, wide = Ink(Draw("HHH", stretch: 1.1f)).Right;
        Assert.InRange(wide - plain, 5, 8);
    }

    [Theory]
    [InlineData(-400f)]
    [InlineData(-15f)]
    [InlineData(150f)]
    [InlineData(400f)]
    public void Labels_AreClippedToTheImage(float left) {
        RgbaRaster raster = Draw("WWW", left: left);
        Assert.Equal(Width, raster.Width);
        // Nothing smears along a row: the half of the image away from the text stays empty.
        int x = left < 0 ? Width - 1 : 0;
        for (int y = 0; y < Height; y++)
            Assert.Equal(0, ImagingSamples.Alpha(raster, x, y));
    }

    [Fact]
    public void Drawing_AllocatesNothing() {
        var raster = new RgbaRaster();
        Assert.Equal(0, Allocations.Measure(() => {
            Draw(raster, "Blåbär Ж → 漢 å", 16, 0, 1, LabelDecoration.Bold | LabelDecoration.Italic, null);
            Draw(raster, "Blåbär Ж", 16, 0, 1, LabelDecoration.None, LabelFont.MonospaceFamily);
        }));
    }
}
