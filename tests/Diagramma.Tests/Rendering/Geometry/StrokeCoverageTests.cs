using System.Numerics;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Rendering.Geometry;

/// <summary>A stroke of many segments blends each pixel once, so joints are no darker than the line.</summary>
[Collection(SerialImaging.Name)]
public sealed class StrokeCoverageTests {
    private delegate void Command(ref PixelSink sink);

    private static RgbaRaster Pixels(Command draw) {
        var raster = new RgbaRaster();
        Span<Vector2> scratch = stackalloc Vector2[512];
        var sink = new PixelSink(new PixelPainter(raster.Reset(120, 120, -1), 120, 120, raster.Coverage), scratch, true, -1);
        draw(ref sink);
        return raster;
    }

    private static void AssertClose(RgbaRaster expected, RgbaRaster actual) {
        for (int y = 0; y < 120; y++) {
            for (int x = 0; x < 120; x++)
                Assert.True(Math.Abs(ImagingSamples.Alpha(expected, x, y) - ImagingSamples.Alpha(actual, x, y)) <= 3, $"({x},{y}): {ImagingSamples.Alpha(expected, x, y)} {ImagingSamples.Alpha(actual, x, y)}");
        }
    }

    [Fact]
    public void ZeroWidth_LeavesTheRasterTransparentForEveryStrokeShape() {
        var stroke = new GeometryStroke { Ink = new RgbaColor(0xff0000), Width = 0 };
        var raster = Pixels((ref PixelSink sink) => {
            sink.StrokeLine(new(10, 10), new(100, 100), stroke);
            sink.StrokePolyline([new(10, 20), new(80, 20), new(80, 80)], true, stroke);
            sink.StrokeBezier([new(10, 10), new(30, 80), new(80, 30), new(100, 100)], stroke);
            sink.StrokeEllipse(new(50, 50), new(20, 30), stroke);
            sink.StrokeRoundedRectangle(10, 10, 100, 100, 5, stroke);
            sink.StrokeArc(new(50, 50), new(20, 30), 0, Math.PI, stroke);
        });
        for (int index = 3; index < raster.Pixels.Length; index += 4)
            Assert.Equal(0, raster.Pixels.Span[index]);
    }

    [Fact]
    public void DashedRectangle_StartsItsPatternWhereAnSvgRectDoes() {
        // An SVG rect's outline starts at (x + rx, y) and goes clockwise: dashes at 20..40 and 50..70 of the top side.
        var stroke = new GeometryStroke(new RgbaColor(0xff0000), 2, true) { Pattern = (20, 10) };
        RgbaRaster raster = Pixels((ref PixelSink sink) => sink.StrokeRoundedRectangle(10, 20, 110, 100, 10, stroke));
        Assert.True(ImagingSamples.Alpha(raster, 25, 20) > 200);
        Assert.Equal(0, ImagingSamples.Alpha(raster, 45, 20));
        Assert.True(ImagingSamples.Alpha(raster, 60, 20) > 200);
        Assert.Equal(0, ImagingSamples.Alpha(raster, 75, 20));
        // Without corners the start is the top left corner, and an inverted rectangle is the same outline.
        RgbaRaster square = Pixels((ref PixelSink sink) => sink.StrokeRoundedRectangle(10, 20, 110, 100, 0, stroke));
        Assert.True(ImagingSamples.Alpha(square, 20, 20) > 200);
        Assert.Equal(0, ImagingSamples.Alpha(square, 35, 20));
        AssertClose(square, Pixels((ref PixelSink sink) => sink.StrokeRoundedRectangle(110, 100, 10, 20, 0, stroke)));
        AssertClose(raster, Pixels((ref PixelSink sink) => sink.StrokeRoundedRectangle(110, 100, 10, 20, 10, stroke)));
    }

    [Fact]
    public void DefaultDashes_HaveRoundCapsAsTheSvgWrites() {
        // Width 4: the SVG writes 8 on and 14 off with round caps, so ink from 8 to 20 and nothing from 20 to 30.
        var stroke = new GeometryStroke(new RgbaColor(0xff0000), 4, true);
        Assert.Equal(new StrokeDashes(8, 14, StrokeCap.Round) { Reach = 2 }, stroke.Dashes);
        RgbaRaster raster = Pixels((ref PixelSink sink) => sink.StrokeLine(new(10, 50), new(110, 50), stroke));
        Assert.True(ImagingSamples.Alpha(raster, 8, 50) > 200);
        Assert.Equal(0, ImagingSamples.Alpha(raster, 7, 50));
        Assert.True(ImagingSamples.Alpha(raster, 19, 50) > 200);
        // The cap is round: its corner is not inked.
        Assert.True(ImagingSamples.Alpha(raster, 19, 48) < 128);
        Assert.Equal(0, ImagingSamples.Alpha(raster, 20, 48));
        Assert.Equal(0, ImagingSamples.Alpha(raster, 25, 50));
        Assert.True(ImagingSamples.Alpha(raster, 32, 50) > 200);
    }

    [Fact]
    public void ExplicitDashes_AreCutSquareAsTheSvgWrites() {
        var stroke = new GeometryStroke(new RgbaColor(0xff0000), 4, true) { Pattern = (12, 10) };
        Assert.Equal(new StrokeDashes(12, 10, StrokeCap.Butt), stroke.Dashes);
        RgbaRaster raster = Pixels((ref PixelSink sink) => sink.StrokeLine(new(10, 50), new(110, 50), stroke));
        // Butt caps: nothing before the line's start or past its end, and a dash's corner is inked.
        Assert.Equal(0, ImagingSamples.Alpha(raster, 8, 50));
        Assert.Equal(255, ImagingSamples.Alpha(raster, 10, 50));
        Assert.Equal(255, ImagingSamples.Alpha(raster, 21, 48));
        Assert.Equal(0, ImagingSamples.Alpha(raster, 22, 50));
        Assert.Equal(255, ImagingSamples.Alpha(raster, 109, 50));
        Assert.Equal(0, ImagingSamples.Alpha(raster, 110, 50));
    }

    /// <summary>A wide line's dash ends across the line where it ends along it, however near the bend, and turns the line's own corner.</summary>
    [Theory]
    [InlineData(true, 255)]
    [InlineData(false, 0)]
    public void WideDash_AtACorner_IsItsOwnOutline(bool miter, byte corner) {
        var stroke = new GeometryStroke(new RgbaColor(0xff0000), 20, true) { Pattern = (15, 100), Join = miter ? StrokeJoin.Miter : StrokeJoin.Round };
        RgbaRaster raster = Pixels((ref PixelSink sink) => sink.StrokePolyline([new(30, 50), new(40, 50), new(40, 110)], false, stroke));
        // Ten pixels to the corner at (40, 50) and five on from it.
        Assert.Equal(0, ImagingSamples.Alpha(raster, 28, 50));
        Assert.Equal(255, ImagingSamples.Alpha(raster, 35, 58));
        Assert.Equal(255, ImagingSamples.Alpha(raster, 45, 53));
        Assert.Equal(0, ImagingSamples.Alpha(raster, 45, 57));
        Assert.Equal(corner, ImagingSamples.Alpha(raster, 48, 41));
    }

    /// <summary>The outer side of a wide line's tight curve is round, not cut by the few steps that do for a thin line.</summary>
    [Fact]
    public void WideCurve_IsRoundAtItsOuterSide() {
        var stroke = new GeometryStroke(new RgbaColor(0xff0000), 100, false) { Ends = StrokeCap.Butt };
        RgbaRaster raster = Pixels((ref PixelSink sink) => sink.StrokeBezier([new(10, 60), new(12.76f, 60), new(15, 62.24f), new(15, 65)], stroke));
        // The outline is an arc 55 px from (10, 65).
        for (int degree = 10; degree <= 80; degree += 5) {
            (float sin, float cos) = MathF.SinCos(degree * MathF.PI / 180);
            Assert.Equal(255, ImagingSamples.Alpha(raster, (int)(10 + (53.5f * cos)), (int)(65 - (53.5f * sin))));
            Assert.Equal(0, ImagingSamples.Alpha(raster, (int)(10 + (56.5f * cos)), (int)(65 - (56.5f * sin))));
        }
    }

    [Fact]
    public void PatternOfNoLength_IsASolidLine() {
        var stroke = new GeometryStroke(new RgbaColor(0xff0000), 2, true) { Pattern = (0, 0) };
        RgbaRaster raster = Pixels((ref PixelSink sink) => sink.StrokeLine(new(10, 50), new(110, 50), stroke));
        AssertClose(Pixels((ref PixelSink sink) => sink.StrokeLine(new(10, 50), new(110, 50), stroke with { Dotted = false })), raster);
    }

    [Theory]
    [InlineData(1.3f, 255, false)]
    [InlineData(3.5f, 255, false)]
    [InlineData(3.5f, 100, false)]
    [InlineData(2f, 255, true)]
    public void SplitStraightStroke_MatchesOneLine(float width, byte alpha, bool dotted) {
        var stroke = new GeometryStroke { Ink = new RgbaColor(0xff0000, alpha), Width = width, Dotted = dotted };
        foreach ((Vector2 from, Vector2 to) in ((Vector2, Vector2)[])[(new(20.2f, 10), new(20.2f, 110)), (new(10, 33.3f), new(110, 33.3f)), (new(10, 10), new(100, 83))]) {
            Vector2 a = from, b = to;
            RgbaRaster line = Pixels((ref PixelSink sink) => sink.StrokeLine(a, b, stroke));
            AssertClose(line, Pixels((ref PixelSink sink) => {
                Span<Vector2> points = stackalloc Vector2[51];
                for (int i = 0; i < points.Length; i++)
                    points[i] = Vector2.Lerp(a, b, i / 50f);
                sink.StrokePolyline(points, false, stroke);
            }));
            AssertClose(line, Pixels((ref PixelSink sink) => sink.StrokeBezier([a, Vector2.Lerp(a, b, 1 / 3f), Vector2.Lerp(a, b, 2 / 3f), b], stroke)));
            // More flattened points than the sink's scratch holds.
            AssertClose(line, Pixels((ref PixelSink sink) => {
                Span<Vector2> points = stackalloc Vector2[(600 * 3) + 1];
                for (int i = 0; i < points.Length; i++)
                    points[i] = Vector2.Lerp(a, b, i / (points.Length - 1f));
                sink.StrokeBezier(points, stroke);
            }));
        }
    }

    [Fact]
    public void TranslucentCorner_BlendsOnce() {
        var stroke = new GeometryStroke { Ink = new RgbaColor(0xff0000, 100), Width = 8 };
        RgbaRaster raster = Pixels((ref PixelSink sink) => sink.StrokePolyline([new(20, 20), new(80, 20), new(80, 80)], true, stroke));
        for (int i = 3; i < raster.Pixels.Length; i += 4)
            Assert.True(raster.Pixels.Span[i] <= 100);
    }

    /// <summary>
    /// A corner radius over half a side is brought down to it on that axis, as a browser does with <c>rx</c> and
    /// <c>ry</c>: the outline stays inside the rectangle and keeps both its symmetries.
    /// </summary>
    [Theory]
    [InlineData(10, 30, 60, 40, 8)]
    [InlineData(10, 10, 20, 50, 8)]
    [InlineData(10, 10, 16, 16, 8)]
    [InlineData(10, 10, 60, 50, 8)]
    public void RoundedRectangle_KeepsItsCornersInsideWhateverTheRadius(float left, float top, float right, float bottom, float radius) {
        foreach (bool fill in (bool[])[true, false]) {
            RgbaRaster raster = Pixels((ref PixelSink sink) => {
                if (fill)
                    sink.FillRoundedRectangle(left, top, right, bottom, radius, new RgbaColor(0xff0000));
                else
                    sink.StrokeRoundedRectangle(left, top, right, bottom, radius, new GeometryStroke(new RgbaColor(0xff0000), 1, false));
            });
            ReadOnlySpan<byte> pixels = raster.Pixels.Span;
            int width = raster.Width, reach = fill ? 0 : 1;
            for (int y = 0; y < raster.Height; y++) {
                for (int x = 0; x < width; x++) {
                    byte alpha = pixels[(((y * width) + x) * 4) + 3];
                    if (x < left - reach || x >= right + reach || y < top - reach || y >= bottom + reach)
                        Assert.True(alpha == 0, $"{(fill ? "fill" : "stroke")} outside at {x},{y}");
                    // The same from the right and from below.
                    int acrossX = (int)(left + right) - 1 - x, acrossY = (int)(top + bottom) - 1 - y;
                    if (acrossX >= 0 && acrossX < width && acrossY >= 0 && acrossY < raster.Height) {
                        Assert.InRange(alpha - pixels[(((y * width) + acrossX) * 4) + 3], -2, 2);
                        Assert.InRange(alpha - pixels[(((acrossY * width) + x) * 4) + 3], -2, 2);
                    }
                }
            }
            int middle = ((((int)(top + bottom) / 2) * width) + ((int)(left + right) / 2)) * 4;
            Assert.Equal(fill ? 255 : 0, pixels[middle + 3]);
            // The sides are straight between the corners, or meet at the middle: a fill reaches the left edge there.
            if (fill)
                Assert.InRange(pixels[(((((int)(top + bottom) / 2) * width) + (int)left) * 4) + 3], 200, 255);
        }
    }
}
