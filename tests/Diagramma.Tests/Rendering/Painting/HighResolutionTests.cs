using Diagramma.Imaging;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Rendering.Painting;

[Collection(SerialImaging.Name)]
public sealed class HighResolutionTests {
    private static readonly RasterOptions Options = new() { CellWidth = 8, CellHeight = 16 };

    private static TextScene Build(SceneStroke[]? strokes = null, SceneShape[]? shapes = null, SceneLabel[]? labels = null, Arrow[]? arrows = null,
        Sector[]? sectors = null, Area[]? areas = null, ScenePath[]? paths = null, int width = 20, int height = 10) =>
        new(width, height, string.Empty, string.Empty, strokes ?? [], shapes ?? [], labels ?? [], arrows ?? [], [], sectors ?? [],
            default, areas ?? [], paths ?? []);

    private static RgbaRaster Draw(TextScene scene, RasterOptions? options = null) {
        var raster = new RgbaRaster();
        scene.Rasterize(raster, options ?? Options);
        return raster;
    }

    private static (int Partial, int Full) CountAlpha(RgbaRaster raster) {
        int partial = 0, full = 0;
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        for (int i = 3; i < pixels.Length; i += 4) {
            if (pixels[i] == 255)
                full++;
            else if (pixels[i] != 0)
                partial++;
        }
        return (partial, full);
    }

    [Fact]
    public void DiagonalStroke_HasAntiAliasedEdges() {
        RgbaRaster raster = Draw(Build(strokes: [new SceneStroke(1, 1, 15, 8, false)]));
        (int partial, int full) = CountAlpha(raster);
        Assert.True(partial > 50, $"partial {partial}");
        Assert.True(full > 20, $"full {full}");
        // Over a transparent background ink stays the foreground; coverage lives in alpha.
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        for (int i = 0; i < pixels.Length; i += 4) {
            if (pixels[i + 3] != 0)
                Assert.Equal(0xd4, pixels[i]);
        }
    }

    [Fact]
    public void EdgeCoverage_IsBetweenBackgroundAndInk() {
        RgbaRaster raster = Draw(Build(strokes: [new SceneStroke(1, 1, 15, 8, false)]), Options with { Background = 0x000000, Foreground = 0xffffff });
        Assert.True(raster.IsOpaque);
        bool between = false;
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        for (int i = 0; i < pixels.Length; i += 4) {
            Assert.Equal(255, pixels[i + 3]);
            Assert.Equal(pixels[i], pixels[i + 1]);
            between |= pixels[i] is > 0 and < 255;
        }
        Assert.True(between);
    }

    [Fact]
    public void DottedStroke_HasGaps() {
        RgbaRaster solid = Draw(Build(strokes: [new SceneStroke(1, 2, 18, 2, false)]));
        RgbaRaster dotted = Draw(Build(strokes: [new SceneStroke(1, 2, 18, 2, true)]));
        int y = (int)(2.5 * 16);
        int runs = 0;
        bool inside = false;
        for (int x = 0; x < dotted.Width; x++) {
            bool ink = ImagingSamples.Alpha(dotted, x, y) > 128;
            if (ink && !inside)
                runs++;
            inside = ink;
        }
        Assert.True(runs > 10, $"runs {runs}");
        Assert.True(CountAlpha(solid).Full > CountAlpha(dotted).Full);
    }

    public static TheoryData<string> Kinds() {
        var data = new TheoryData<string>();
        foreach (ShapeKind kind in Enum.GetValues<ShapeKind>())
            data.Add(kind.ToString());
        return data;
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EveryShapeKind_Renders(string kindCase) {
        var kind = Enum.Parse<ShapeKind>(kindCase);
        var shape = new SceneShape(2, 1, 12, 7, kind, "s") { Style = new SceneStyle { Fill = TextColor.FromRgb(0xff0000) }, HeaderRows = 1 };
        RgbaRaster raster = Draw(Build(shapes: [shape]));
        (int partial, int full) = CountAlpha(raster);
        if (kind == ShapeKind.Text) {
            Assert.Equal(0, partial + full);
            return;
        }
        Assert.True(full > 0, kind.ToString());
        if (kind is ShapeKind.ForkState or ShapeKind.JoinState or ShapeKind.Actor)
            return;
        // Filled shapes hold their fill at the center and anti-alias their outline.
        Assert.Equal(0xff0000, ImagingSamples.Rgb(raster, (int)(8.5 * 8), (int)(4.5 * 16) + 3));
        if (kind is not (ShapeKind.Rectangle or ShapeKind.Cluster or ShapeKind.Class or ShapeKind.Entity or ShapeKind.Activation or ShapeKind.Subroutine))
            Assert.True(partial > 0, kind.ToString());
    }

    [Fact]
    public void RoundedShapes_HaveCurvedCorners() {
        var rect = new SceneShape(2, 1, 12, 7, ShapeKind.Rectangle, "r");
        var stadium = rect with { Kind = ShapeKind.Stadium };
        int x = (int)(2.5 * 8), y = (int)(1.5 * 16);
        Assert.True(ImagingSamples.Alpha(Draw(Build(shapes: [rect])), x, y) > 128);
        Assert.Equal(0, ImagingSamples.Alpha(Draw(Build(shapes: [stadium])), x, y));
    }

    [Fact]
    public void Sector_Area_Path_AndArrow_Render() {
        var sector = new Sector(1, 1, 9, 8, 0, Math.PI / 2, TextColor.FromRgb(0x00ff00), "a", 1);
        var area = new Area(11, 1, 6, 3, "a", "a", 1, new SceneStyle { Fill = TextColor.FromRgb(0x0000ff) });
        ScenePoint[] triangle = [new(11, 5), new(17, 5), new(14, 9)];
        var path = new ScenePath(triangle, new SceneStyle { Stroke = TextColor.FromRgb(0xffff00), Fill = TextColor.FromRgb(0xff00ff) }, Closed: true);
        var open = new ScenePath(new ScenePoint[] { new(1, 9.5), new(9, 9.2) }, new SceneStyle { Stroke = TextColor.FromRgb(0x00ffff) });
        RgbaRaster raster = Draw(Build(sectors: [sector], areas: [area], paths: [path, open], arrows: [new Arrow(18, 2, '▼')], height: 11));
        // Sector from 0 to 90 degrees covers the lower-right quarter of its ellipse (screen y grows down).
        float cx = (1.5f + 4) * 8, cy = (1.5f + 3.5f) * 16;
        Assert.Equal(0x00ff00, ImagingSamples.Rgb(raster, (int)cx + 8, (int)cy + 16));
        Assert.Equal(0, ImagingSamples.Alpha(raster, (int)cx - 8, (int)cy - 16));
        Assert.Equal(0x0000ff, ImagingSamples.Rgb(raster, 14 * 8, 2 * 16));
        Assert.Equal(0xff00ff, ImagingSamples.Rgb(raster, 14 * 8, 6 * 16));
        Assert.True(ImagingSamples.Alpha(raster, 5 * 8, (int)(9.35 * 16)) > 0);
        Assert.True(ImagingSamples.Alpha(raster, (int)(18.5 * 8), (int)(3.2 * 16)) > 0);
    }

    [Fact]
    public void CartesianAndRadar_Render() {
        Assert.True(CountAlpha(Draw(ImagingSamples.Parse(ImagingSamples.XyChart))).Full > 100);
        // A radar's cells are Mermaid 13's table: text and bar glyphs, no plot to rasterise.
        TextScene radar = ImagingSamples.Parse("radar-beta\naxis A,B,C\ncurve a{1,2,3}\ncurve b{3,2,1}");
        Assert.Contains("█", radar.ToText(CellCharset.Unicode), StringComparison.Ordinal);
    }

    [Fact]
    public void GanttAndRadarBars_FillTheirCellsInTheirColour() {
        // The bars are marks: both raster modes paint each bar cell whole, in the task's status colour or the curve's.
        TextScene gantt = ImagingSamples.Parse("gantt\ndateFormat YYYY-MM-DD\nplain :p, 2024-01-01, 2d\nhot :crit, 2024-01-03, 2d\nend :milestone, 2024-01-04, 0d\n");
        TextScene radar = ImagingSamples.Parse("radar-beta\naxis A,B,C\ncurve a{1,2,3}\ncurve b{3,2,1}");
        foreach (RasterMode mode in Enum.GetValues<RasterMode>()) {
            AssertBars(gantt, mode, [Palette.ChartColors[0], Palette.ChartColors[2]]);
            AssertBars(radar, mode, [Palette.ChartColors[0], Palette.ChartColors[1]]);
        }

        static void AssertBars(TextScene scene, RasterMode mode, ReadOnlySpan<int> colors) {
            RgbaRaster raster = Draw(scene, Options with { Mode = mode, Labels = RasterLabels.Bake });
            string[] rows = scene.ToText().Split('\n');
            Span<int> seen = stackalloc int[colors.Length];
            for (int y = 0; y < rows.Length; y++) {
                for (int x = 0; x < rows[y].Length; x++) {
                    if (rows[y][x] == '◆') {
                        // A milestone is a diamond, not the font's missing-glyph box: its middle is inked.
                        Assert.Equal(255, ImagingSamples.Alpha(raster, (x * 8) + 4, (y * 16) + 8));
                        continue;
                    }
                    if (rows[y][x] != '█')
                        continue;
                    int px = (x * 8) + 4, py = (y * 16) + 8;
                    Assert.Equal(255, ImagingSamples.Alpha(raster, px, py));
                    int index = colors.IndexOf(ImagingSamples.Rgb(raster, px, py));
                    Assert.True(index >= 0, $"{mode}: bar cell ({x}, {y}) is {ImagingSamples.Rgb(raster, px, py):x6}");
                    seen[index]++;
                }
            }
            foreach (int count in seen)
                Assert.True(count > 0, mode.ToString());
        }
    }

    [Fact]
    public void EveryFixture_RendersInBothModes() {
        var raster = new RgbaRaster();
        foreach (string block in ImagingSamples.FixtureBlocks()) {
            TextScene scene = ImagingSamples.Parse(block);
            foreach (RasterMode mode in Enum.GetValues<RasterMode>()) {
                scene.Rasterize(raster, Options with { Mode = mode });
                Assert.Equal(scene.Width * 8, raster.Width);
                Assert.Equal(scene.Height * 16, raster.Height);
                // A text shape (a label with no border) paints no pixels of its own.
                if (!scene.Strokes.IsEmpty || scene.Shapes.ToArray().Any(shape => shape.Kind != ShapeKind.Text) || !scene.Sectors.IsEmpty || !scene.Paths.IsEmpty)
                    Assert.True(CountAlpha(raster).Full > 0, $"{mode}: {block}");
            }
        }
    }

    [Fact]
    public void CellMode_ExpandsTheCellRasterExactly() {
        foreach (string source in (string[])[ImagingSamples.Flowchart, ImagingSamples.Pie, ImagingSamples.XyChart]) {
            TextScene scene = ImagingSamples.Parse(source);
            Raster cells = scene.Rasterize(8, 16);
            RgbaRaster raster = Draw(scene, Options with { Mode = RasterMode.Cells, Foreground = 0x123456 });
            ReadOnlySpan<int> palette = cells.Palette.Span;
            for (int i = 0; i < cells.Pixels.Length; i++) {
                byte index = cells.Pixels.Span[i];
                int x = i % cells.Width, y = i / cells.Width;
                Assert.Equal(index == 0 ? 0 : 255, ImagingSamples.Alpha(raster, x, y));
                if (index != 0)
                    Assert.Equal(palette.IsEmpty || palette[index] < 0 ? 0x123456 : palette[index], ImagingSamples.Rgb(raster, x, y));
            }
        }
    }

    [Fact]
    public void Labels_ReserveOverlayAndBake() {
        var shape = new SceneShape(1, 1, 10, 3, ShapeKind.Rectangle, "s") { Style = new SceneStyle { Fill = TextColor.FromRgb(0x0000ff) } };
        var label = new SceneLabel(3, 2, "AB");
        TextScene scene = Build(shapes: [shape], labels: [label]);
        int x0 = 3 * 8, y0 = 2 * 16;
        RgbaRaster reserved = Draw(scene);
        Assert.Equal(0, ImagingSamples.Alpha(reserved, x0 + 4, y0 + 8));
        RgbaRaster overlay = Draw(scene, Options with { Labels = RasterLabels.Overlay });
        Assert.Equal(0x0000ff, ImagingSamples.Rgb(overlay, x0 + 4, y0 + 1));
        RgbaRaster baked = Draw(scene, Options with { Labels = RasterLabels.Bake, Foreground = 0xffffff });
        int ink = 0;
        for (int y = y0; y < y0 + 16; y++) {
            for (int x = x0; x < x0 + 16; x++)
                ink += ImagingSamples.Rgb(baked, x, y) == 0xffffff ? 1 : 0;
        }
        Assert.True(ink > 10, $"ink {ink}");
        // Bake also works on the cell rasterizer's output.
        RgbaRaster cellBaked = Draw(scene, Options with { Mode = RasterMode.Cells, Labels = RasterLabels.Bake, Foreground = 0xffffff });
        Assert.Contains(Enumerable.Range(0, 16), x => ImagingSamples.Rgb(cellBaked, x0 + x, y0 + 8) == 0xffffff);
    }

    [Fact]
    public void Options_AreValidated() {
        var raster = new RgbaRaster();
        TextScene scene = Build();
        Assert.Throws<ArgumentOutOfRangeException>(() => scene.Rasterize(raster, Options with { Scale = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => scene.Rasterize(raster, Options with { CellWidth = 200 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => scene.Rasterize(raster, Options with { Mode = RasterMode.Cells, CellWidth = 100, Scale = 2 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => scene.Rasterize(raster, Options with { Background = 0x1000000 }));
    }

    [Fact]
    public void Scale_MultipliesSize() {
        TextScene scene = ImagingSamples.Parse(ImagingSamples.Flowchart);
        RgbaRaster raster = Draw(scene, Options with { Scale = 2 });
        Assert.Equal(scene.Width * 16, raster.Width);
    }

    [Fact]
    public void Quantizer_IsExactForFewColors() {
        RgbaRaster raster = Draw(ImagingSamples.Parse(ImagingSamples.Pie), Options with { Mode = RasterMode.Cells });
        Raster indexed = new ColorQuantizer().Quantize(raster);
        Assert.True(indexed.Palette.Length <= 16);
        for (int i = 0; i < indexed.Pixels.Length; i++) {
            int x = i % raster.Width, y = i / raster.Width;
            byte index = indexed.Pixels.Span[i];
            Assert.Equal(ImagingSamples.Alpha(raster, x, y) == 0, index == 0);
            if (index != 0)
                Assert.Equal(ImagingSamples.Rgb(raster, x, y), indexed.Palette.Span[index]);
        }
    }

    [Fact]
    public void Quantizer_FallsBackToAtMost255Colors() {
        var raster = new RgbaRaster();
        Span<byte> pixels = raster.Reset(64, 64, 0);
        for (int i = 0; i < 64 * 64; i++) {
            pixels[i * 4] = (byte)(i * 7);
            pixels[(i * 4) + 1] = (byte)(i * 13);
            pixels[(i * 4) + 2] = (byte)(i >> 4);
        }
        Raster indexed = new ColorQuantizer().Quantize(raster);
        Assert.Equal(256, indexed.Palette.Length);
        Assert.DoesNotContain((byte)0, indexed.Pixels.ToArray());
    }
}
