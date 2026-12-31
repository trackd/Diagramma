using System.Numerics;
using System.Text;
using System.Xml.Linq;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Rendering.Geometry;

/// <summary>The curve and pixel-label commands, sent straight to both sinks.</summary>
public sealed class GeometryCommandTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private static readonly GeometryStroke Line = new(new RgbaColor(0xff0000), 2, false);

    private delegate void PixelDraw(ref PixelSink sink);
    private delegate void SvgDraw(ref SvgWriter sink);

    private static RgbaRaster Pixels(int width, int height, PixelDraw draw) {
        var raster = new RgbaRaster();
        Span<Vector2> scratch = stackalloc Vector2[512];
        Span<byte> pixels = raster.Reset(width, height, -1);
        var sink = new PixelSink(new PixelPainter(pixels, width, height, raster.Coverage), scratch, false, -1);
        draw(ref sink);
        return raster;
    }

    private static XElement Vector(SvgDraw draw) {
        var buffer = new ByteBuffer();
        var sink = new SvgWriter(buffer, "cells");
        sink.BeginFrame(new GeometryFrame(400, 100, -1, false));
        draw(ref sink);
        sink.EndFrame();
        return XDocument.Parse(FlatSvg.Of(Encoding.UTF8.GetString(buffer.Span))).Root!;
    }

    [Fact]
    public void GradientPolygon_InterpolatesAndClampsOnTransparentRaster() {
        GeometryGradient gradient = new(new(10, 0), new(30, 0), new(0xff0000, 128), new(0x0000ff, 128));
        Vector2[] polygon = [new(0, 0), new(40, 0), new(40, 10), new(0, 10)];
        RgbaRaster raster = Pixels(40, 10, (ref sink) => sink.FillGradientPolygon(polygon, gradient));
        byte[] pixels = raster.Pixels.ToArray();
        byte[] At(int x) {
            return pixels[(((5 * raster.Width) + x) * 4)..((((5 * raster.Width) + x) * 4) + 4)];
        }

        Assert.Equal(new byte[] { 255, 0, 0, 128 }, At(2));
        Assert.Equal(new byte[] { 0, 0, 255, 128 }, At(37));
        Assert.InRange(At(19)[0], 130, 135);
        Assert.InRange(At(19)[2], 120, 125);
        Assert.Equal(128, At(19)[3]);
    }

    [Fact]
    public void GradientScene_ScalesEndpointsAndRasterizes() {
        var builder = new PixelSceneBuilder();
        builder.FillGradientPolygon([new(0, 0), new(20, 0), new(20, 10), new(0, 10)],
            new GeometryGradient(new(0, 0), new(20, 0), new(0xff0000, 128), new(0x0000ff, 128)));
        PixelScene scene = builder.Build(20, 10);
        RasterOptions options = new() { Scale = 2, Background = null };
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, options)).Root!;
        XElement gradient = Assert.Single(root.Descendants(Svg + "linearGradient"));
        Assert.Equal("40", (string?)gradient.Attribute("x2"));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, options);
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        int left = ((10 * raster.Width) + 2) * 4, right = ((10 * raster.Width) + 37) * 4;
        Assert.True(pixels[left] > pixels[right]);
        Assert.True(pixels[left + 2] < pixels[right + 2]);
        Assert.Equal(128, pixels[left + 3]);
    }

    /// <summary>A miter fills the corner of its outline, a bevel cuts it and a round join is between the two, in SVG and in pixels.</summary>
    [Fact]
    public void AuthoredJoins_ShapeTheCorner() {
        Assert.True(StyleDirectives.StyleRegistry.Css("stroke-linejoin:miter", out SceneStyle miter));
        Assert.True(StyleDirectives.StyleRegistry.Css("stroke-linejoin:round", out SceneStyle round));
        Assert.True(StyleDirectives.StyleRegistry.Css("stroke-linejoin:bevel", out SceneStyle bevel));
        (int sharp, string sharpSvg) = Corner(miter);
        (int soft, string softSvg) = Corner(round);
        (int cut, string cutSvg) = Corner(bevel);
        Assert.True(sharp > soft && soft > cut, $"{sharp} {soft} {cut}");
        Assert.Equal(Corner(default), (sharp, sharpSvg));
        Assert.DoesNotContain("stroke-linejoin", sharpSvg, StringComparison.Ordinal);
        Assert.Contains("stroke-linejoin=\"round\"", softSvg);
        Assert.Contains("stroke-linejoin=\"bevel\"", cutSvg);

        static (int Ink, string Svg) Corner(SceneStyle style) {
            var builder = new PixelSceneBuilder();
            (int Commands, int Labels) start = builder.Recorded;
            builder.StrokePolygon([new(20, 20), new(60, 20), new(60, 60), new(20, 60)], new RgbaColor(0x112233), 12);
            builder.Fade(start, style);
            PixelScene scene = builder.Build(80, 80);
            var raster = new RgbaRaster();
            scene.Rasterize(raster);
            int ink = 0;
            for (int y = 12; y < 20; y++) {
                for (int x = 12; x < 20; x++)
                    ink += raster.Pixels.Span[(((y * raster.Width) + x) * 4) + 3];
            }

            return (ink, FlatSvg.EncodeToString(scene, new RasterOptions { Background = null }));
        }
    }

    /// <summary>An outline in a theme's gradient turns its corners as one in a single ink does.</summary>
    [Fact]
    public void GradientOutline_KeepsItsCorners() {
        Assert.Equal(Corner(new RgbaColor(0x112233)), Corner(new RgbaColor(PixelScene.GradientOutline)));

        static byte[] Corner(RgbaColor ink) {
            var builder = new PixelSceneBuilder();
            builder.StrokePolygon([new(20, 20), new(60, 20), new(60, 60), new(20, 60)], ink, 12);
            PixelScene scene = builder.Build(80, 80);
            scene.Look = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("---\nconfig:\n  theme: neo\n---\nflowchart LR\n  a")).Look;
            Assert.NotNull(scene.Look!.Gradient);
            var raster = new RgbaRaster();
            scene.Rasterize(raster);
            byte[] alpha = new byte[raster.Width * raster.Height];
            for (int i = 0; i < alpha.Length; i++)
                alpha[i] = raster.Pixels.Span[(i * 4) + 3];
            return alpha;
        }
    }

    /// <summary>A dashed line of no length has no ink where its dashes are cut square, as in a browser; one with round ends is a dot.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DashedLine_OfNoLength(bool round) {
        var builder = new PixelSceneBuilder();
        builder.StrokePolyline([new(10, 10), new(10, 10)], new RgbaColor(0x112233), 4, true, new StrokePattern(2, 2) { Cap = round ? StrokeCap.Round : StrokeCap.Butt });
        var raster = new RgbaRaster();
        builder.Build(20, 20).Rasterize(raster);
        Assert.Equal(round, raster.Pixels.Span.ContainsAnyExcept((byte)0));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MultiplyPolygon_CompositesAgainstOpaqueAndTransparentPixels(bool gradient) {
        Vector2[] polygon = [new(0, 0), new(10, 0), new(10, 10), new(0, 10)];
        RgbaColor foreground = new(0xff8000, 128);
        GeometryGradient fill = new(new(0, 0), new(10, 0), foreground, foreground);
        var builder = new PixelSceneBuilder();
        builder.FillPolygon(polygon, new RgbaColor(0x80c080));
        if (gradient)
            builder.FillGradientPolygon(polygon, fill, multiply: true);
        else
            builder.FillPolygon(polygon, foreground, multiply: true);
        PixelScene scene = builder.Build(10, 10);
        var raster = new RgbaRaster();
        scene.Rasterize(raster);
        byte[] pixel = raster.Pixels.Span.Slice(((5 * 10) + 5) * 4, 4).ToArray();
        Assert.Equal(new byte[] { 128, 144, 64, 255 }, pixel);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions { Background = null })).Root!;
        Assert.Equal("mix-blend-mode:multiply", (string?)root.Descendants(Svg + "polygon").Last().Attribute("style"));

        var transparent = new PixelSceneBuilder();
        if (gradient)
            transparent.FillGradientPolygon(polygon, fill, multiply: true);
        else
            transparent.FillPolygon(polygon, foreground, multiply: true);
        transparent.Build(10, 10).Rasterize(raster);
        Assert.Equal(new byte[] { 255, 128, 0, 128 }, raster.Pixels.Span.Slice(((5 * 10) + 5) * 4, 4).ToArray());

        var translucent = new PixelSceneBuilder();
        translucent.FillPolygon(polygon, new RgbaColor(0x80c080, 128));
        if (gradient)
            translucent.FillGradientPolygon(polygon, fill, multiply: true);
        else
            translucent.FillPolygon(polygon, foreground, multiply: true);
        translucent.Build(10, 10).Rasterize(raster);
        byte[] overlap = raster.Pixels.Span.Slice(((5 * 10) + 5) * 4, 4).ToArray();
        Assert.InRange(overlap[0], 169, 171);
        Assert.InRange(overlap[1], 138, 140);
        Assert.InRange(overlap[2], 42, 43);
        Assert.Equal(192, overlap[3]);
    }

    [Fact]
    public void LegacyStructSink_FallsBackForMultiplyGradient() {
        var builder = new PixelSceneBuilder();
        builder.FillGradientPolygon([new(0, 0), new(20, 0), new(20, 10), new(0, 10)],
            new GeometryGradient(new(0, 0), new(20, 0), new(0xff0000, 128), new(0x0000ff, 64)), multiply: true);
        var sink = new LegacyStructSink();
        builder.Build(20, 10).Draw(new RasterOptions(), ref sink);
        Assert.Equal(1, sink.PolygonCalls);
        Assert.Equal(new RgbaColor(0x800080, 96), sink.LastPolygonInk);
    }

    [Fact]
    public void LegacyStructSink_DrawsGradientWithDocumentedMidpointFallback() {
        var builder = new PixelSceneBuilder();
        builder.FillGradientPolygon([new(0, 0), new(20, 0), new(20, 10), new(0, 10)],
            new GeometryGradient(new(0, 0), new(20, 0), new(0xff0000, 128), new(0x0000ff, 64)));
        PixelScene scene = builder.Build(20, 10);
        var sink = new LegacyStructSink();

        Assert.False(HasNativeGradientSupport(ref sink));
        scene.Draw(new RasterOptions(), ref sink);

        Assert.Equal(1, sink.PolygonCalls);
        Assert.Equal(new RgbaColor(0x800080, 96), sink.LastPolygonInk);
    }

    [Fact]
    public void NativeSinks_ReportGradientSupport() {
        var svg = new SvgWriter(new ByteBuffer(), "cells");
        Assert.True(HasNativeGradientSupport(ref svg));

        var raster = new RgbaRaster();
        Span<byte> pixels = raster.Reset(2, 2, -1);
        Span<Vector2> scratch = stackalloc Vector2[8];
        var pixel = new PixelSink(new PixelPainter(pixels, 2, 2, raster.Coverage), scratch, false, -1);
        Assert.True(HasNativeGradientSupport(ref pixel));
    }

    [Fact]
    public void IndependentSvgGradients_KeepDistinctContentIdsWhenEmbeddedTogether() {
        RgbaColor red = new(0xff0000, 128), blue = new(0x0000ff, 128);
        GeometryGradient[] gradients = [
            new(new(0, 0), new(20, 0), red, blue),
            new(new(0, 0), new(20, 0), new(0x00ff00, 128), new(0xffff00, 128)),
            new(new(0, 1), new(20, 1), red, blue),
        ];
        XElement[] roots = gradients.Select(GradientSvg).ToArray();
        XElement combined = new(Svg + "svg",
            roots.SelectMany(static root => root.Elements()).Select(static element => new XElement(element)));

        string[] ids = combined.Descendants(Svg + "linearGradient").Select(element => (string)element.Attribute("id")!).ToArray();
        string[] references = combined.Descendants(Svg + "polygon")
            .Select(element => ((string)element.Attribute("fill")!)[5..^1]).ToArray();
        Assert.Equal(gradients.Length, ids.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(ids, references);
        Assert.Equal(ids[0], (string)Assert.Single(GradientSvg(gradients[0]).Descendants(Svg + "linearGradient")).Attribute("id")!);
    }

    [Fact]
    public void RepeatedSvgGradients_ReuseConsecutiveDefinitionsAndKeepLaterIdsUnique() {
        GeometryGradient first = new(new(0, 0), new(20, 0), new(0xff0000), new(0x0000ff));
        GeometryGradient second = first with { To = new RgbaColor(0x00ff00) };
        Vector2[] polygon = [new(0, 0), new(20, 0), new(20, 10), new(0, 10)];
        XElement root = Vector((ref sink) => {
            sink.FillGradientPolygon(polygon, first);
            sink.FillMultiplyGradientPolygon(polygon, first);
            sink.FillGradientPolygon(polygon, second);
            sink.FillGradientPolygon(polygon, first);
        });
        XElement[] definitions = root.Descendants(Svg + "linearGradient").ToArray();
        Assert.Equal(3, definitions.Length);
        string[] ids = definitions.Select(element => (string)element.Attribute("id")!).ToArray();
        Assert.Equal(3, ids.Distinct(StringComparer.Ordinal).Count());
        string[] references = root.Descendants(Svg + "polygon").Select(element => (string)element.Attribute("fill")!).ToArray();
        Assert.Equal([$"url(#{ids[0]})", $"url(#{ids[0]})", $"url(#{ids[1]})", $"url(#{ids[2]})"], references);
        Assert.Equal("#0000ff", (string?)definitions[0].Elements(Svg + "stop").Last().Attribute("stop-color"));
        Assert.Equal("#00ff00", (string?)definitions[1].Elements(Svg + "stop").Last().Attribute("stop-color"));
        Assert.Equal("#0000ff", (string?)definitions[2].Elements(Svg + "stop").Last().Attribute("stop-color"));
    }

    [Fact]
    public void Bezier_RasterFollowsTheCurve() {
        RgbaRaster raster = Pixels(100, 60, static (ref sink) => sink.StrokeBezier([new(10, 10), new(10, 50), new(90, 50), new(90, 10)], Line));
        // The lowest point is at t = 1/2: y = (10 + 150 + 150 + 10) / 8 = 40.
        Assert.True(ImagingSamples.Alpha(raster, 10, 10) > 200);
        Assert.True(ImagingSamples.Alpha(raster, 50, 39) > 200);
        Assert.Equal(0, ImagingSamples.Alpha(raster, 50, 48));
        Assert.Equal(0, ImagingSamples.Alpha(raster, 50, 20));
    }

    [Fact]
    public void Bezier_DashContinuesAcrossSegmentsAndLongCurves() {
        // A straight dashed line has the same dashes drawn as one segment or as 200 collinear curves.
        GeometryStroke dashed = Line with { Dotted = true };
        RgbaRaster one = Pixels(3300, 20, (ref sink) => sink.StrokeLine(new(10, 10), new(3210, 10), dashed));
        var points = new List<Vector2> { new(10, 10) };
        for (int i = 0; i < 200; i++) {
            float x = 10 + (i * 16);
            points.AddRange([new(x + 5, 10), new(x + 11, 10), new(x + 16, 10)]);
        }
        RgbaRaster many = Pixels(3300, 20, (ref sink) => sink.StrokeBezier(points.ToArray(), dashed));
        // Mid-dash and mid-gap pixels; edge pixels differ where capsules overlap.
        for (int period = 0; period < 280; period++) {
            int dash = 10 + (period * 11) + 3, gap = dash + 5;
            Assert.Equal(ImagingSamples.Alpha(one, dash, 10), ImagingSamples.Alpha(many, dash, 10));
            Assert.Equal(0, ImagingSamples.Alpha(one, gap, 10));
            Assert.Equal(0, ImagingSamples.Alpha(many, gap, 10));
        }
    }

    [Fact]
    public void CustomDashPattern_RasterAndSvgUseTheSameLengths() {
        GeometryStroke dashed = Line with { Dotted = true, Pattern = (8, 6) };
        RgbaRaster raster = Pixels(60, 20, (ref sink) => sink.StrokeLine(new(10, 10), new(50, 10), dashed));
        Assert.True(ImagingSamples.Alpha(raster, 13, 10) > 200);
        Assert.Equal(0, ImagingSamples.Alpha(raster, 20, 10));
        Assert.True(ImagingSamples.Alpha(raster, 27, 10) > 200);
        XElement line = Assert.Single(Vector((ref sink) => sink.StrokeLine(new(10, 10), new(50, 10), dashed)).Descendants(Svg + "line"));
        Assert.Equal("8 6", (string?)line.Attribute("stroke-dasharray"));
        Assert.Equal("butt", (string?)line.Attribute("stroke-linecap"));
    }

    /// <summary>
    /// An authored pattern's cap (StrokePattern.Cap, CSS stroke-linecap) is drawn from the same data in SVG and raster: round
    /// and square dashes reach half the width (1 px here) past their length into the gap, butt ones stop at it. The 8 6
    /// dash from x 10 ends at 18; the pixel at 18.5 is ink with a cap and gap without.
    /// </summary>
    [Theory]
    [InlineData(0, "butt")]
    [InlineData(1, null)]
    [InlineData(2, "square")]
    public void DashPatternCap_RasterAndSvgDrawTheSameCap(int capIndex, string? written) {
        var cap = (StrokeCap)capIndex;
        GeometryStroke dashed = Line with { Dotted = true, Pattern = new StrokePattern(8, 6).WithCap(cap) };
        RgbaRaster raster = Pixels(60, 20, (ref sink) => sink.StrokeLine(new(10, 10), new(50, 10), dashed));
        Assert.True(ImagingSamples.Alpha(raster, 13, 10) > 200);
        int edge = ImagingSamples.Alpha(raster, 18, 10);
        if (cap == StrokeCap.Butt)
            Assert.True(edge < 30, edge.ToString(System.Globalization.CultureInfo.InvariantCulture));
        else
            Assert.True(edge > 100, edge.ToString(System.Globalization.CultureInfo.InvariantCulture));
        // The gap's middle stays clear either way.
        Assert.Equal(0, ImagingSamples.Alpha(raster, 21, 10));
        XElement line = Assert.Single(Vector((ref sink) => sink.StrokeLine(new(10, 10), new(50, 10), dashed)).Descendants(Svg + "line"));
        Assert.Equal("8 6", (string?)line.Attribute("stroke-dasharray"));
        Assert.Equal(written, (string?)line.Attribute("stroke-linecap"));
    }

    /// <summary>
    /// An animated pattern (Mermaid 13's animated edge, shared/src/svg/document.ts animateEdge) is drawn still in the raster,
    /// pixel for pixel as the same pattern unanimated; SVG writes it with a SMIL <c>&lt;animate&gt;</c> of its dash offset from
    /// 900 to 0 in its seconds, forever, inside the line's element. No script and no keyframes.
    /// </summary>
    [Fact]
    public void AnimatedDashPattern_IsStillInTheRasterAndMovesInSvg() {
        StrokePattern still = new StrokePattern(9, 5).WithCap(StrokeCap.Round);
        GeometryStroke moving = Line with { Dotted = true, Pattern = still with { AnimationSeconds = 50 } };
        GeometryStroke quiet = Line with { Dotted = true, Pattern = still };
        RgbaRaster a = Pixels(60, 20, (ref sink) => sink.StrokeLine(new(10, 10), new(50, 10), moving));
        RgbaRaster b = Pixels(60, 20, (ref sink) => sink.StrokeLine(new(10, 10), new(50, 10), quiet));
        Assert.True(a.Pixels.Span.SequenceEqual(b.Pixels.Span));
        XElement line = Assert.Single(Vector((ref sink) => sink.StrokeLine(new(10, 10), new(50, 10), moving)).Descendants(Svg + "line"));
        Assert.Equal("9 5", (string?)line.Attribute("stroke-dasharray"));
        XElement animate = Assert.Single(line.Elements(Svg + "animate"));
        Assert.Equal(("stroke-dashoffset", "900", "0", "50", "indefinite"), ((string?)animate.Attribute("attributeName"), (string?)animate.Attribute("from"),
            (string?)animate.Attribute("to"), (string?)animate.Attribute("dur"), (string?)animate.Attribute("repeatCount")));
        Assert.Empty(Vector((ref sink) => sink.StrokeLine(new(10, 10), new(50, 10), quiet)).Descendants(Svg + "animate"));
    }

    [Fact]
    public void CustomDashPattern_BezierRasterUsesPatternAcrossSegments() {
        GeometryStroke dashed = Line with { Dotted = true, Pattern = (8, 6) };
        Vector2[] points = [new(10, 10), new(15, 10), new(20, 10), new(25, 10), new(30, 10), new(35, 10), new(40, 10)];
        RgbaRaster raster = Pixels(60, 20, (ref sink) => sink.StrokeBezier(points, dashed));
        Assert.True(ImagingSamples.Alpha(raster, 13, 10) > 200);
        Assert.Equal(0, ImagingSamples.Alpha(raster, 20, 10));
        Assert.True(ImagingSamples.Alpha(raster, 27, 10) > 200);
        Assert.Equal(0, ImagingSamples.Alpha(raster, 34, 10));
    }

    [Fact]
    public void Bezier_SvgIsACubicPath() {
        XElement path = Assert.Single(Vector(static (ref sink) => sink.StrokeBezier([new(1, 2), new(3, 4), new(5, 6), new(7, 8)], Line)).Descendants(Svg + "path"));
        Assert.Equal("M1,2 C3,4 5,6 7,8", (string?)path.Attribute("d"));
        Assert.Equal("none", (string?)path.Attribute("fill"));
        Assert.Equal("#ff0000", (string?)path.Attribute("stroke"));
    }

    private static GeometryLabel Label(GeometryAnchor anchor, float x) => new() {
        X = x,
        Y = 30,
        Anchor = anchor,
        Width = 100,
        FontSize = 16,
        LineHeight = 24,
        FontFamily = LabelFont.SansFamily,
        Value = "HHHHHHHHHH",
        Color = 0x00ff00,
        Decoration = LabelDecoration.Bold | LabelDecoration.Underline | LabelDecoration.Strikethrough,
    };

    [Theory]
    [InlineData(LabelFont.SansStack)]
    [InlineData(LabelFont.MonospaceStack)]
    public void RotatedLabel_RasterAndSvgUseTheSameAnchor(string family) {
        var font = new LabelFont { Size = 16, Kind = family == LabelFont.MonospaceFamily ? LabelFontKind.Monospace : LabelFontKind.Sans };
        GeometryLabel label = new() {
            X = 100,
            Y = 80,
            Anchor = GeometryAnchor.Start,
            Width = font.Measure("Hello"),
            FontSize = 16,
            LineHeight = 24,
            FontFamily = family,
            Value = "Hello",
            Rotation = -90,
            Color = 0xff0000,
        };
        var builder = new PixelSceneBuilder();
        builder.Label(label);
        PixelScene scene = builder.Build(200, 160);
        XElement text = Assert.Single(XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(Svg + "text"));
        Assert.Equal("rotate(-90 100 80)", (string?)text.Attribute("transform"));
        var raster = new RgbaRaster();
        scene.Rasterize(raster);
        int top = raster.Height, bottom = 0, left = raster.Width, right = 0;
        for (int y = 0; y < raster.Height; y++) {
            for (int x = 0; x < raster.Width; x++) {
                if (ImagingSamples.Alpha(raster, x, y) == 0)
                    continue;
                (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
            }
        }
        Assert.True(right - left < bottom - top);
        Assert.True(top < label.Y - 20);
        Assert.InRange(right, 90, 110);
    }

    [Fact]
    public void RotatedLabel_IncrementalRepaintMatchesFullRaster() {
        var font = new LabelFont { Size = 18 };
        GeometryLabel label = new() {
            X = 180,
            Y = 180,
            Width = font.Measure("Rotated label"),
            FontSize = 18,
            LineHeight = 24,
            FontFamily = font.Family,
            Value = "Rotated label",
            Rotation = -90,
            Color = 0xff0000,
            Decoration = LabelDecoration.Bold | LabelDecoration.Underline,
        };
        static PixelScene Make(GeometryLabel value) {
            var builder = new PixelSceneBuilder();
            builder.Label(value);
            return builder.Build(400, 400);
        }
        PixelScene original = Make(label), updated = Make(label with { Rotation = -45 });
        RasterOptions options = new() { Background = null };
        var before = new RgbaRaster();
        var expected = new RgbaRaster();
        original.Rasterize(before, options);
        updated.Rasterize(expected, options);
        var snapshot = new PixelScene.Snapshot();
        snapshot.Take(original);
        var tiles = new TileMap();
        tiles.Reset(400, 400, 16, 16);
        snapshot.Compare(updated, 1, 1, tiles);
        Assert.True(tiles.Count > 0);
        updated.Repaint(options, before, tiles);
        Assert.True(before.Pixels.Span.SequenceEqual(expected.Pixels.Span));
    }

    [Theory]
    [InlineData("□")]
    [InlineData("●")]
    [InlineData("日")]
    public void RotatedLabel_DrawsMarkersAndMissingGlyphBoxes(string value) {
        var font = new LabelFont { Size = 24 };
        var builder = new PixelSceneBuilder();
        builder.Label(new GeometryLabel {
            X = 60,
            Y = 60,
            Width = font.Measure(value),
            FontSize = 24,
            LineHeight = 29,
            FontFamily = font.Family,
            Value = value,
            Rotation = 45,
            Color = 0xff0000,
            Decoration = LabelDecoration.Underline | LabelDecoration.Strikethrough,
        });
        var raster = new RgbaRaster();
        builder.Build(120, 120).Rasterize(raster);
        Assert.True(raster.Pixels.Span.ToArray().Where((_, index) => index % 4 == 3).Count(alpha => alpha > 0) > 40);
    }

    [Fact]
    public void RotatedLabel_IsPassedToExternalSinksWithScaledAnchor() {
        var builder = new PixelSceneBuilder();
        builder.Label(Label(GeometryAnchor.Middle, 100) with { Rotation = -45 });
        var sink = new LegacyStructSink();
        builder.Build(200, 100).Draw(new RasterOptions { Scale = 2 }, ref sink);
        Assert.Equal(-45, sink.LastLabel.Rotation);
        Assert.Equal(200, sink.LastLabel.X);
        Assert.Equal(60, sink.LastLabel.Y);
        Assert.Equal(200, sink.LastLabel.Width);
    }

    private static bool HasNativeGradientSupport<TSink>(ref TSink sink) where TSink : IGeometrySink, allows ref struct =>
        sink.SupportsGradientFills;

    private static XElement GradientSvg(GeometryGradient gradient) {
        var builder = new PixelSceneBuilder();
        builder.FillGradientPolygon([new(0, 0), new(20, 0), new(20, 10), new(0, 10)], gradient);
        PixelScene scene = builder.Build(20, 10);
        return XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
    }

    [Theory]
    [InlineData(GeometryAnchor.Start, 50)]
    [InlineData(GeometryAnchor.Middle, 100)]
    [InlineData(GeometryAnchor.End, 150)]
    public void Label_RasterIsCenteredInItsMeasuredBox(GeometryAnchor anchor, float x) {
        GeometryLabel label = Label(anchor, x);
        RgbaRaster raster = Pixels(200, 60, (ref sink) => sink.DrawLabel(label));
        int left = 200, right = 0, top = 60, bottom = 0;
        for (int py = 0; py < 60; py++) {
            for (int px = 0; px < 200; px++) {
                if (ImagingSamples.Alpha(raster, px, py) < 64)
                    continue;
                (left, right, top, bottom) = (Math.Min(left, px), Math.Max(right, px), Math.Min(top, py), Math.Max(bottom, py));
            }
        }
        Assert.InRange(left, 49, 54);
        Assert.InRange(right, 145, 150);
        Assert.InRange((top + bottom) / 2f, 28, 32);
    }

    [Theory]
    [InlineData(255, 255, 0)]
    [InlineData(128, 128, 0)]
    [InlineData(128, 128, 30)]
    [InlineData(0, 0, 0)]
    public void Label_RasterHonorsOpacity(byte alpha, int expectedMaximum, float rotation) {
        GeometryLabel plain = Label(GeometryAnchor.Start, 50);
        GeometryLabel label = plain with { Color = plain.Color with { Alpha = alpha }, Rotation = rotation };
        RgbaRaster raster = Pixels(200, 60, (ref sink) => sink.DrawLabel(label));
        byte maximum = raster.Pixels.ToArray().Where((_, index) => index % 4 == 3).Max();
        Assert.Equal(expectedMaximum, maximum);
    }

    [Theory]
    [InlineData(GeometryAnchor.Start, null)]
    [InlineData(GeometryAnchor.Middle, "middle")]
    [InlineData(GeometryAnchor.End, "end")]
    public void Label_SvgIsAnchoredText(GeometryAnchor anchor, string? expected) {
        GeometryLabel label = Label(anchor, 100);
        XElement text = Assert.Single(Vector((ref sink) => sink.DrawLabel(label)).Descendants(Svg + "text"));
        Assert.Equal(expected, (string?)text.Attribute("text-anchor"));
        Assert.Equal(LabelFont.SansFamily, (string?)text.Attribute("font-family"));
        Assert.Equal("16", (string?)text.Attribute("font-size"));
        Assert.Equal("central", (string?)text.Parent!.Attribute("dominant-baseline"));
        Assert.Equal("bold", (string?)text.Attribute("font-weight"));
        Assert.Equal("underline line-through", (string?)text.Attribute("text-decoration"));
        Assert.Equal("HHHHHHHHHH", text.Value);
    }

    [Fact]
    public void CellText_AfterAPixelLabel_KeepsItsOwnFont() {
        GeometryLabel label = Label(GeometryAnchor.Start, 0);
        XElement root = Vector((ref sink) => {
            sink.DrawLabel(label);
            sink.DrawText(new GeometryText { CellWidth = 8, CellHeight = 16, Cells = 1, Value = "x", Fill = -1 });
        });
        Assert.Equal("cells", (string?)root.Descendants(Svg + "text").Last().Attribute("font-family"));
    }

    [Theory]
    [InlineData(0, "rect")]
    [InlineData(1, "polygon")]
    [InlineData(2, "polygon")]
    [InlineData(3, "ellipse")]
    [InlineData(4, "rect")]
    [InlineData(5, "path")]
    [InlineData(6, "line")]
    [InlineData(7, "polyline")]
    [InlineData(8, "path")]
    [InlineData(9, "ellipse")]
    [InlineData(10, "rect")]
    [InlineData(11, "path")]
    public void Svg_GeometryBetweenLabelsPreservesPaintOrder(int kind, string shape) {
        GeometryLabel label = Label(GeometryAnchor.Start, 0);
        Vector2[] triangle = [new(1, 1), new(10, 1), new(5, 10)];
        Vector2[] curve = [new(1, 1), new(3, 1), new(7, 10), new(10, 10)];
        XElement root = Vector((ref sink) => {
            sink.DrawLabel(label with { Value = "before" });
            switch (kind) {
                case 0:
                    sink.FillRectangle(1, 1, 10, 10, new RgbaColor(0xff0000));
                    break;
                case 1:
                    sink.FillPolygon(triangle, new RgbaColor(0xff0000));
                    break;
                case 2:
                    sink.FillGradientPolygon(triangle, new GeometryGradient(new(1, 1), new(10, 10), new(0xff0000), new(0x0000ff)));
                    break;
                case 3:
                    sink.FillEllipse(new(5, 5), new(4, 3), new RgbaColor(0xff0000));
                    break;
                case 4:
                    sink.FillRoundedRectangle(1, 1, 10, 10, 2, new RgbaColor(0xff0000));
                    break;
                case 5:
                    sink.FillSector(new(5, 5), new(4, 3), 0, Math.PI, new RgbaColor(0xff0000));
                    break;
                case 6:
                    sink.StrokeLine(new(1, 1), new(10, 10), Line);
                    break;
                case 7:
                    sink.StrokePolyline(triangle, false, Line);
                    break;
                case 8:
                    sink.StrokeBezier(curve, Line);
                    break;
                case 9:
                    sink.StrokeEllipse(new(5, 5), new(4, 3), Line);
                    break;
                case 10:
                    sink.StrokeRoundedRectangle(1, 1, 10, 10, 2, Line);
                    break;
                case 11:
                    sink.StrokeArc(new(5, 5), new(4, 3), 0, Math.PI, Line);
                    break;
            }
            sink.DrawLabel(label with { Value = "after" });
        });
        XElement[] elements = root.Descendants().ToArray();
        int before = Array.FindIndex(elements, element => element.Name == Svg + "text" && element.Value == "before");
        int geometry = Array.FindLastIndex(elements, element => element.Name == Svg + shape);
        int after = Array.FindIndex(elements, element => element.Name == Svg + "text" && element.Value == "after");
        Assert.True(before >= 0 && geometry > before && after > geometry);
        Assert.Equal("round", (string?)elements[geometry].Parent!.Attribute("stroke-linecap"));
        Assert.Equal("evenodd", (string?)elements[geometry].Parent!.Attribute("fill-rule"));
    }

    [Fact]
    public void Svg_GeometryAfterLabelsIsNotMaskedByEarlierBackdropClear() {
        var builder = new PixelSceneBuilder();
        builder.FillRectangle(new(0, 0), new(20, 20), 0, new RgbaColor(0x0000ff));
        builder.FillRectangle(new(0, 0), new(10, 10), 0, PixelScene.Backdrop);
        builder.Label(Label(GeometryAnchor.Start, 0));
        builder.StrokeLine(new(0, 5), new(20, 5), new RgbaColor(0xff0000), 1);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(builder.Build(20, 20), new RasterOptions { Background = null })).Root!;
        XElement line = Assert.Single(root.Descendants(Svg + "line"));
        Assert.Null(line.Parent!.Attribute("mask"));
        Assert.NotEmpty(root.Descendants(Svg + "mask"));
    }

    private struct LegacyStructSink : IGeometrySink {
        public int PolygonCalls { get; private set; }
        public RgbaColor LastPolygonInk { get; private set; }
        public GeometryLabel LastLabel { get; private set; }

        public readonly void BeginFrame(in GeometryFrame frame) { }
        public readonly void FillRectangle(float left, float top, float right, float bottom, RgbaColor ink) { }
        public void FillPolygon(scoped ReadOnlySpan<Vector2> points, RgbaColor ink) {
            PolygonCalls++;
            LastPolygonInk = ink;
        }
        public readonly void FillEllipse(Vector2 center, Vector2 radii, RgbaColor ink) { }
        public readonly void FillRoundedRectangle(float left, float top, float right, float bottom, float radius, RgbaColor ink) { }
        public readonly void FillSector(Vector2 center, Vector2 radii, double start, double sweep, RgbaColor ink) { }
        public readonly void StrokeLine(Vector2 start, Vector2 finish, in GeometryStroke stroke) { }
        public readonly void StrokePolyline(scoped ReadOnlySpan<Vector2> points, bool closed, in GeometryStroke stroke) { }
        public readonly void StrokeBezier(scoped ReadOnlySpan<Vector2> points, in GeometryStroke stroke) { }
        public readonly void StrokeEllipse(Vector2 center, Vector2 radii, in GeometryStroke stroke) { }
        public readonly void StrokeRoundedRectangle(float left, float top, float right, float bottom, float radius, in GeometryStroke stroke) { }
        public readonly void StrokeArc(Vector2 center, Vector2 radii, double start, double sweep, in GeometryStroke stroke) { }
        public readonly void ClearRectangle(float left, float top, float right, float bottom, int background) { }
        public readonly void DrawText(in GeometryText text) { }
        public void DrawLabel(in GeometryLabel label) => LastLabel = label;
        public readonly void EndFrame() { }
    }

    /// <summary>Letter spacing follows each character: the SVG writes it, the rasterizer advances by it, the measure counts code points.</summary>
    [Fact]
    public void LetterSpacing_IsWrittenAdvancedAndMeasured() {
        var font = new LabelFont { Size = 16 };
        float plain = font.Measure("IIII");
        GeometryLabel Label(float spacing) {
            return new() { X = 2, Y = 20, Width = font.Measure("IIII", false, spacing), FontSize = 16, LineHeight = 20, FontFamily = font.Family, Value = "IIII", Color = 0, LetterSpacing = spacing };
        }

        Assert.Equal(plain + 32, Label(8).Width, 3);
        Assert.Equal(font.Measure("a\U0001F600") + 4, font.Measure("a\U0001F600", false, 2), 3);
        static int Right(RgbaRaster raster, int width) {
            byte[] pixels = raster.Pixels.ToArray();
            int right = -1;
            for (int i = 3; i < pixels.Length; i += 4) {
                if (pixels[i] > 64)
                    right = Math.Max(right, i / 4 % width);
            }

            return right;
        }
        int Drawn(float spacing) {
            return Right(Pixels(160, 40, (ref sink) => sink.DrawLabel(Label(spacing))), 160);
        }

        Assert.InRange(Drawn(8) - Drawn(0), 22, 26);
        XElement spaced = Vector((ref sink) => sink.DrawLabel(Label(8)));
        Assert.Equal("8", (string?)spaced.Descendants(Svg + "text").Single().Attribute("letter-spacing"));
        XElement unset = Vector((ref sink) => sink.DrawLabel(Label(0)));
        Assert.Null(unset.Descendants(Svg + "text").Single().Attribute("letter-spacing"));
    }
}
