using System.Buffers;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using Diagramma.Charts;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Imaging.Terminal;

/// <summary>Frames that draw and send only what changed, checked on a terminal that shows them.</summary>
[Collection(SerialImaging.Name)]
public sealed class FrameRendererTests {
    private static ImageOptions Options(int? background = 0x1e1e1e, int scale = 1, ImageProtocol protocol = ImageProtocol.Sixel, int cellWidth = 10, int cellHeight = 20) =>
        new() { Protocol = protocol, Raster = new RasterOptions { Background = background, Scale = scale, CellWidth = cellWidth, CellHeight = cellHeight } };

    /// <summary>As much of a terminal as frames need: it moves, erases cells, and paints sixels, whose pixels are RGB or -1.</summary>
    private sealed class Screen(int width, int height, int cellWidth, int cellHeight) {
        internal readonly int[] Pixels = [.. Enumerable.Repeat(-1, width * height)];
        internal int Images { get; private set; }
        // The host has a background set, which erasing with leaves.
        private const int HostBackground = 99;
        private int _background = HostBackground;

        internal void Write(ReadOnlySpan<char> text) {
            int row = 0, column = 0;
            bool saved = false;
            while (!text.IsEmpty) {
                Assert.Equal('\e', text[0]);
                if (text[1] is '7' or '8') {
                    Assert.Equal(saved, text[1] == '8');
                    saved = !saved;
                    _background = HostBackground;
                    text = text[2..];
                }
                else if (text[1] == '[') {
                    int end = text[2..].IndexOfAnyExceptInRange('0', ';') + 2;
                    string[] numbers = text[2..end].ToString().Split(';');
                    if (text[end] == 'm') {
                        Assert.Equal(["0"], numbers);
                        Assert.True(saved);
                        _background = -1;
                    }
                    else if (text[end] == 'H') {
                        (row, column) = (int.Parse(numbers[0], CultureInfo.InvariantCulture) - 1, int.Parse(numbers[1], CultureInfo.InvariantCulture) - 1);
                    }
                    else {
                        Assert.Equal('X', text[end]);
                        for (int y = row * cellHeight; y < Math.Min(height, (row + 1) * cellHeight); y++) {
                            for (int x = column * cellWidth; x < Math.Min(width, (column + int.Parse(numbers[0], CultureInfo.InvariantCulture)) * cellWidth); x++)
                                Pixels[(y * width) + x] = _background;
                        }
                    }
                    text = text[(end + 1)..];
                }
                else {
                    int end = text.IndexOf("\e\\", StringComparison.Ordinal);
                    Sixel(text["\eP0;1q".Length..end], column * cellWidth, row * cellHeight);
                    text = text[(end + 2)..];
                    Images++;
                }
            }
            Assert.False(saved);
        }

        private void Sixel(ReadOnlySpan<char> data, int left, int top) {
            var palette = new int[256];
            int x = 0, band = 0, color = 0, at = 0, repeat = 1;
            while (at < data.Length) {
                char c = data[at++];
                switch (c) {
                    case '"':
                        Numbers(data, ref at);
                        break;
                    case '#':
                        int[] parts = Numbers(data, ref at);
                        color = parts[0];
                        if (parts.Length == 5)
                            palette[color] = (parts[2] << 16) | (parts[3] << 8) | parts[4];
                        break;
                    case '!':
                        repeat = Numbers(data, ref at)[0];
                        break;
                    case '$':
                        x = 0;
                        break;
                    case '-':
                        (x, band) = (0, band + 1);
                        break;
                    default:
                        Assert.InRange(c, '?', '~');
                        for (; repeat > 0; repeat--, x++) {
                            for (int bit = 0; bit < 6; bit++) {
                                if (((c - '?') >> bit & 1) != 0)
                                    Pixels[((top + (band * 6) + bit) * width) + left + x] = palette[color];
                            }
                        }
                        repeat = 1;
                        break;
                }
            }
        }

        private static int[] Numbers(ReadOnlySpan<char> data, ref int at) {
            int start = at;
            while (at < data.Length && data[at] is (>= '0' and <= '9') or ';')
                at++;
            return [.. data[start..at].ToString().Split(';').Select(static number => int.Parse(number, CultureInfo.InvariantCulture))];
        }
    }

    private static string Frame(FrameRenderer renderer, PixelScene scene, in ImageOptions options, int column = 0, int row = 0) {
        var output = new ArrayBufferWriter<char>();
        bool wrote = renderer.Render(scene, column, row, output, options);
        Assert.Equal(wrote, output.WrittenCount > 0);
        return new string(output.WrittenSpan);
    }

    /// <summary>The screen after the frame must be what a new renderer's whole image makes it.</summary>
    private static void Same(FrameRenderer renderer, Screen screen, PixelScene scene, in ImageOptions options, int column, int row, int width, int height) {
        screen.Write(Frame(renderer, scene, options, column, row));
        var fresh = new RgbaRaster();
        scene.Rasterize(fresh, options.Raster);
        Assert.True(fresh.Pixels.Span.SequenceEqual(renderer.LastRgba.Pixels.Span), "what was repainted is not what drawing everything makes");
        var expected = new Screen(width, height, options.Raster.CellWidth * (int)options.Raster.Scale, options.Raster.CellHeight * (int)options.Raster.Scale);
        expected.Write(Frame(new FrameRenderer(), scene, options, column, row));
        Near(expected.Pixels, screen.Pixels);
    }

    /// <summary>Of more than 255 colors, a screen that was drawn bit by bit has others that are as near to the true ones.</summary>
    private static void Near(int[] expected, int[] actual) {
        const int Slack = 20;
        long off = 0;
        for (int i = 0; i < expected.Length; i++) {
            if (expected[i] == actual[i])
                continue;
            Assert.True(expected[i] >= 0 && actual[i] >= 0, "a pixel is transparent that should not be, or the other way around");
            for (int shift = 0; shift <= 16; shift += 8) {
                int by = ((expected[i] >> shift) & 255) - ((actual[i] >> shift) & 255);
                Assert.InRange(by, -Slack, Slack);
                off += Math.Abs(by);
            }
        }
        // In percent, over the image.
        Assert.InRange(off / 3.0 / expected.Length, 0, 0.25);
    }

    [Theory]
    [InlineData(0x1e1e1e, 1, 10, 20)]
    [InlineData(null, 1, 10, 20)]
    [InlineData(0x1e1e1e, 2, 10, 20)]
    [InlineData(null, 1, 7, 13)]
    public void Marks_OfEveryDiagram(int? background, int scale, int cellWidth, int cellHeight) {
        ImageOptions options = Options(background, scale, cellWidth: cellWidth, cellHeight: cellHeight);
        foreach (string source in Rendering.Scenes.ScenePartTests.Sources.Select<object[], string>(static row => (string)row[0])) {
            PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
            (int width, int height) = scene.GetSize(options.Raster);
            (width, height) = (width + 200, height + 200);
            var screen = new Screen(width, height, options.Raster.CellWidth * (int)options.Raster.Scale, options.Raster.CellHeight * (int)options.Raster.Scale);
            var renderer = new FrameRenderer();
            for (int part = -1; part < scene.Parts.Count; part++) {
                scene.MarkPart(part);
                Same(renderer, screen, scene, options, 2, 1, width, height);
                Assert.Equal(string.Empty, Frame(renderer, scene, options, 2, 1));
            }
            scene.MarkPart();
            Same(renderer, screen, scene, options, 2, 1, width, height);
        }
    }

    [Theory]
    [InlineData(0x1e1e1e)]
    [InlineData(null)]
    public void UpdatesAndMarks_OfCharts(int? background) {
        var random = new Random(5);
        ImageOptions options = Options(background);
        foreach (PlotKind kind in Enum.GetValues<PlotKind>()) {
            double[] values = [.. Enumerable.Range(0, 12).Select(_ => (double)random.Next(1, 90))];
            var model = new ChartModel { Title = "load" };
            model.Plots.Add(new ChartSeries(ChartData.From(values), kind, "one") { Lower = new double[12], Upper = values });
            ChartView view = model.Arrange(new ChartSettings { Width = 400, Height = 240 });
            var screen = new Screen(500, 300, 10, 20);
            var renderer = new FrameRenderer();
            for (int round = 0; round < 12; round++) {
                switch (round % 4) {
                    case 0:
                        values[random.Next(12)] = random.Next(1, 90);
                        break;
                    case 1:
                        view.Mark(random.Next(12), (0, random.Next(12)));
                        break;
                    case 2:
                        model.Title = "load " + round.ToString(CultureInfo.InvariantCulture);
                        break;
                    default:
                        view.Mark();
                        break;
                }
                view.Update();
                Same(renderer, screen, view.Scene, options, 1, 1, 500, 300);
            }
        }
    }

    /// <summary>
    /// A whole frame is the image <see cref="ImageRenderer"/> writes, after a move: a pixel layout takes its columns and keeps
    /// its proportions, and a cell scene takes its columns and its rows.
    /// </summary>
    [Theory]
    [InlineData(ImageProtocol.Kitty, LayoutMode.Pixels)]
    [InlineData(ImageProtocol.ITerm2, LayoutMode.Pixels)]
    [InlineData(ImageProtocol.Kitty, LayoutMode.Cells)]
    [InlineData(ImageProtocol.ITerm2, LayoutMode.Cells)]
    public void WholeFrame_IsTheImageRenderersImage(ImageProtocol protocol, LayoutMode mode) {
        PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nA[one] --> B[two]", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Mode = mode });
        Assert.Equal(mode == LayoutMode.Cells, scene.Cells is not null);
        ImageOptions options = Options(protocol: protocol);
        string image = new ImageRenderer().RenderTerminal(scene, options);
        var output = new ArrayBufferWriter<char>();
        Assert.True(new FrameRenderer().Render(scene, 2, 3, output, options));
        Assert.Equal("\e7\e[4;3H" + image + "\e8", output.WrittenSpan.ToString());
        if (mode == LayoutMode.Cells && protocol == ImageProtocol.Kitty)
            Assert.Contains($",c={scene.Cells!.Width},r={scene.Cells.Height}", image);
    }

    /// <summary>The cell rasterizer's image is indexed, and iTerm2 gets its indexed PNG in a frame as in an image.</summary>
    [Theory]
    [InlineData(ImageProtocol.ITerm2)]
    [InlineData(ImageProtocol.Kitty)]
    public void WholeFrameOfCells_IsTheCellRastersImage(ImageProtocol protocol) {
        PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nA[one] --> B[two]", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Mode = LayoutMode.Cells });
        ImageOptions options = Options(protocol: protocol);
        options = options with { Raster = options.Raster with { Mode = RasterMode.Cells } };
        string image = new ImageRenderer().RenderTerminal(scene, options);
        var renderer = new FrameRenderer();
        Assert.Equal("\e7\e[4;3H" + image + "\e8", Frame(renderer, scene, options, 2, 3));
        Assert.Equal(string.Empty, Frame(renderer, scene, options, 2, 3));
    }

    [Fact]
    public void OtherScenes_AreCompared() {
        ImageOptions options = Options();
        var renderer = new FrameRenderer();
        // The same size, with nodes of other names.
        PixelScene first = MermaidDiagram.Arrange("flowchart LR\nA[aaa] --> B[bbb]", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), second = MermaidDiagram.Arrange("flowchart LR\nA[aaa] --> B[ddd]", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.Equal(first.GetSize(options.Raster), second.GetSize(options.Raster));
        (int width, int height) = first.GetSize(options.Raster);
        (width, height) = (width + 20, height + 40);
        var screen = new Screen(width, height, 10, 20);
        Same(renderer, screen, first, options, 0, 0, width, height);
        int whole = renderer.SentCells;
        Same(renderer, screen, second, options, 0, 0, width, height);
        Assert.InRange(renderer.SentCells, 1, whole / 4);
        Same(renderer, screen, first, options, 0, 0, width, height);
        Assert.Equal(string.Empty, Frame(renderer, MermaidDiagram.Arrange("flowchart LR\nA[aaa] --> B[bbb]", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), options));
        Assert.Equal(0, renderer.SentCells);
    }

    [Fact]
    public void OnlyWhatChanged_IsSent() {
        ImageOptions options = Options();
        var renderer = new FrameRenderer();
        PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nA[Start] --> B[One] --> C[Two] --> D[Three] --> E[End]", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        int whole = Frame(renderer, scene, options).Length;
        scene.MarkPart(0);
        Assert.InRange(Frame(renderer, scene, options).Length, 1, whole / 2);
        // One node is left and another far away entered: two pieces, not all that is between them.
        scene.MarkPart(4);
        var screen = new Screen(2000, 400, 10, 20);
        screen.Write(Frame(renderer, scene, options));
        Assert.Equal(2, screen.Images);
    }

    [Fact]
    public void OtherPlacesAndOptions_SendAll() {
        var renderer = new FrameRenderer();
        PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nA --> B", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        int whole = Frame(renderer, scene, Options()).Length;
        Assert.Equal(string.Empty, Frame(renderer, scene, Options()));
        Assert.NotEmpty(Frame(renderer, scene, Options(), 1));
        Assert.NotEmpty(Frame(renderer, scene, Options(), 1, 1));
        Assert.NotEmpty(Frame(renderer, scene, Options(0x202020), 1, 1));
        Assert.NotEmpty(Frame(renderer, scene, Options(0x202020, 2), 1, 1));
        Assert.Equal(string.Empty, Frame(renderer, scene, Options(0x202020, 2), 1, 1));
        renderer.Invalidate();
        Assert.NotEmpty(Frame(renderer, scene, Options(0x202020, 2), 1, 1));
        Assert.Equal(whole, Frame(new FrameRenderer(), scene, Options()).Length);
        Assert.NotEmpty(Frame(renderer, MermaidDiagram.Arrange("flowchart LR\nA --> B", new PixelLayoutOptions { DefaultTheme = DiagramTheme.ClassicDark }), Options(0x202020, 2), 1, 1));
    }

    [Fact]
    public void CellScenes_AreComparedByTheirPixels() {
        var renderer = new FrameRenderer();
        PixelScene first = MermaidDiagram.Arrange("flowchart LR\nA --> B", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Mode = LayoutMode.Cells });
        Assert.NotEmpty(Frame(renderer, first, Options()));
        Assert.Equal(string.Empty, Frame(renderer, first, Options()));
        // From cells to pixels and back, whether or not the sizes are the same.
        PixelScene pixels = MermaidDiagram.Arrange("flowchart LR\nA --> B", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.NotEmpty(Frame(renderer, pixels, Options()));
        Assert.NotEmpty(Frame(renderer, first, Options()));
        Assert.NotEmpty(Frame(renderer, pixels, Options()));
    }

    [Theory]
    [InlineData(ImageProtocol.Kitty)]
    [InlineData(ImageProtocol.ITerm2)]
    public void OtherProtocols_SendTheWholeImage_WhenItChanged(ImageProtocol protocol) {
        ImageOptions options = Options(protocol: protocol) with { Compression = PngCompression.Stored };
        var renderer = new FrameRenderer();
        PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nA --> B", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        string first = Frame(renderer, scene, options, 3, 4);
        Assert.StartsWith("\e7\e[5;4H", first, StringComparison.Ordinal);
        Assert.Contains(new ImageRenderer().RenderTerminal(scene, options), first, StringComparison.Ordinal);
        Assert.Equal(string.Empty, Frame(renderer, scene, options, 3, 4));
        scene.MarkPart(0);
        Assert.Contains(new ImageRenderer().RenderTerminal(scene, options), Frame(renderer, scene, options, 3, 4), StringComparison.Ordinal);
    }

    /// <summary>A transparent image only has those cells erased that lose pixels.</summary>
    [Fact]
    public void OnlyCellsThatLosePixels_AreErased() {
        PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nA[Start] --> B[One] --> C[End]", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        var renderer = new FrameRenderer();
        Frame(renderer, scene, Options(null));
        Assert.Equal(renderer.SentCells, renderer.ErasedCells);
        // Adding a mark takes nothing away.
        scene.MarkPart(0);
        Assert.DoesNotContain('X', Frame(renderer, scene, Options(null)));
        Assert.Equal(0, renderer.ErasedCells);
        scene.MarkPart(2);
        string frame = Frame(renderer, scene, Options(null));
        Assert.StartsWith("\e7\e[0m\e[", frame, StringComparison.Ordinal);
        Assert.Equal(1, frame.Split("\e[0m").Length - 1);
        Assert.InRange(renderer.ErasedCells, 1, renderer.SentCells - 1);
        Frame(renderer, scene, Options(0x202020));
        scene.MarkPart();
        Assert.DoesNotContain('X', Frame(renderer, scene, Options(0x202020)));
        Assert.Equal(0, renderer.ErasedCells);
    }

    /// <summary>Where every color is its own, the screen is the same pixel for pixel.</summary>
    [Fact]
    public void FewColors_AreExact() {
        PixelScene scene = MermaidDiagram.Arrange("block-beta\ncolumns 3\na b c\nd e f\ng h i", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        ImageOptions options = Options();
        var pixels = new RgbaRaster();
        scene.Rasterize(pixels, options.Raster);
        Assert.NotNull(new ColorQuantizer().QuantizeExactly(pixels, 0x1e1e1e));
        (int width, int height) = scene.GetSize(options.Raster);
        (width, height) = (width + 10, height + 20);
        var screen = new Screen(width, height, 10, 20);
        var renderer = new FrameRenderer();
        for (int part = -1; part < scene.Parts.Count; part++) {
            scene.MarkPart(part);
            screen.Write(Frame(renderer, scene, options));
            var expected = new Screen(width, height, 10, 20);
            expected.Write(Frame(new FrameRenderer(), scene, options));
            Assert.Equal(expected.Pixels, screen.Pixels);
        }
    }

    /// <summary>A color that is on both sides of where two pieces meet is one color on the screen.</summary>
    [Fact]
    public void Pieces_ShareTheirColors() {
        var random = new Random(4);
        var whole = new RgbaRaster();
        var part = new RgbaRaster();
        var quantizer = new ColorQuantizer();
        Span<uint> pixels = MemoryMarshal.Cast<byte, uint>(whole.Reset(64, 64, 0));
        foreach (ref uint pixel in pixels)
            pixel = RgbaRaster.Pack(random.Next(0x1000000));
        var seen = new Dictionary<uint, int>();
        Record(quantizer.QuantizeKeeping(whole, -1), pixels);
        for (int round = 0; round < 20; round++) {
            Span<uint> piece = MemoryMarshal.Cast<byte, uint>(part.Reset(16, 16, 0));
            for (int i = 0; i < piece.Length; i++)
                piece[i] = random.Next(3) == 0 ? RgbaRaster.Pack(random.Next(0x1000000)) : pixels[random.Next(pixels.Length)];
            Record(quantizer.QuantizePiece(part, -1), piece);
        }

        void Record(Raster indexed, ReadOnlySpan<uint> colors) {
            for (int i = 0; i < colors.Length; i++) {
                int shown = indexed.Palette.Span[indexed.Pixels.Span[i]];
                Assert.Equal(seen.TryAdd(colors[i], shown) ? shown : seen[colors[i]], shown);
            }
        }
    }

    [Fact]
    public void UnknownProtocolsAndPlaces_AreRefused() {
        PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nA --> B", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.Throws<ArgumentOutOfRangeException>(() => Frame(new FrameRenderer(), scene, Options(protocol: ImageProtocol.ITerm2 + 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Frame(new FrameRenderer(), scene, Options(), -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Frame(new FrameRenderer(), scene, Options(), 0, -1));
    }

    [Fact]
    public void Frames_AllocateNothing() {
        PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nA[Start] -->|go| B{Choose} --> C((Round))", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        double[] values = new double[60];
        var model = new ChartModel();
        model.YAxis.Maximum = 100;
        model.Plots.Add(new ChartSeries(ChartData.From(values), PlotKind.Area));
        ChartView view = model.Arrange(new ChartSettings { Width = 300, Height = 200 });
        FrameRenderer one = new(), two = new();
        var output = new ArrayBufferWriter<char>(1 << 20);
        ImageOptions options = Options();
        int round = 0;
        Assert.Equal(0, Allocations.Measure(() => {
            output.ResetWrittenCount();
            scene.MarkPart((round % (scene.Parts.Count + 1)) - 1);
            one.Render(scene, 0, 0, output, options);
            for (int i = 0; i < values.Length; i++)
                values[i] = (i + round) % 90;
            view.Update();
            two.Render(view.Scene, 0, 20, output, options);
            round++;
        }, warmup: 300));
    }

    [Fact]
    public void Tiles_AreCoveredOnce() {
        var random = new Random(2);
        var map = new TileMap();
        for (int round = 0; round < 300; round++) {
            map.Reset(random.Next(1, 600), random.Next(1, 900), 10, 20);
            for (int i = random.Next(0, 80); i > 0; i--)
                map.Add(random.Next(map.Columns), random.Next(map.Rows));
            var covered = new int[map.Columns * map.Rows];
            foreach ((int left, int top, int right, int bottom) in map.Cover()) {
                for (int row = top; row < bottom; row++) {
                    for (int column = left; column < right; column++)
                        covered[(row * map.Columns) + column]++;
                }
            }
            for (int i = 0; i < covered.Length; i++)
                Assert.InRange(covered[i], map[i % map.Columns, i / map.Columns] ? 1 : 0, 1);
        }
    }

    /// <summary>More edges in a row than there is room for on the stack: a comb of 600 teeth has a gap after each.</summary>
    [Fact]
    public void Outlines_MayCrossARowManyTimes() {
        var points = new List<Vector2> { new(0, 20) };
        for (int i = 0; i < 600; i++)
            points.AddRange([new(i * 4, 20), new(i * 4, 0), new((i * 4) + 2, 0), new((i * 4) + 2, 20)]);
        var target = new RgbaRaster();
        var painter = new PixelPainter(target.Reset(2400, 24, 0), 2400, 24, target.Coverage);
        painter.SetInk(0xffffff);
        painter.FillPolygon(CollectionsMarshal.AsSpan(points));
        for (int x = 0; x < 2400; x++)
            Assert.Equal(x % 4 < 2 ? 255 : 0, target.Pixels.Span[((10 * 2400) + x) * 4]);
    }

    /// <summary>Clipped drawing makes the same pixels as drawing everything, for shapes of every kind and place.</summary>
    [Fact]
    public void Clips_DoNotChangePixels() {
        var random = new Random(9);
        Span<Vector2> scratch = stackalloc Vector2[512];
        for (int round = 0; round < 400; round++) {
            const int Width = 90, Height = 70;
            var whole = new RgbaRaster();
            var clipped = new RgbaRaster();
            int left = random.Next(Width), top = random.Next(Height), right = random.Next(left, Width + 1), bottom = random.Next(top, Height + 1);
            int seed = random.Next(), background = random.Next(2) == 0 ? -1 : 0x808080;
            Draw(whole, scratch, false);
            Draw(clipped, scratch, true);
            ReadOnlySpan<uint> a = MemoryMarshal.Cast<byte, uint>(whole.Pixels.Span), b = MemoryMarshal.Cast<byte, uint>(clipped.Pixels.Span);
            uint empty = background < 0 ? 0 : RgbaRaster.Pack(background);
            for (int i = 0; i < a.Length; i++) {
                bool inside = i % Width >= left && i % Width < right && i / Width >= top && i / Width < bottom;
                Assert.Equal(inside ? a[i] : empty, b[i]);
            }

            void Draw(RgbaRaster target, Span<Vector2> points, bool clip) {
                var painter = new PixelPainter(target.Reset(Width, Height, background), Width, Height, target.Coverage);
                if (clip)
                    painter.Clip(left, top, right, bottom);
                var sink = new PixelSink(painter, points, true, background);
                var shapes = new Random(seed);
                for (int i = 0; i < 12; i++) {
                    Vector2 p = new((shapes.NextSingle() * 130) - 20, (shapes.NextSingle() * 110) - 20), q = new((shapes.NextSingle() * 130) - 20, (shapes.NextSingle() * 110) - 20);
                    var ink = new RgbaColor(shapes.Next(0x1000000), (byte)(shapes.Next(2) == 0 ? 255 : shapes.Next(256)));
                    var stroke = new GeometryStroke(ink, shapes.NextSingle() * 9, shapes.Next(2) == 0);
                    Vector2 min = Vector2.Min(p, q), max = Vector2.Max(p, q), radii = (max - min) / 2;
                    switch (shapes.Next(9)) {
                        case 0:
                            sink.FillRoundedRectangle(min.X, min.Y, max.X, max.Y, shapes.Next(2) * 5, ink);
                            break;
                        case 1:
                            sink.FillRectangle(min.X, min.Y, max.X, max.Y, ink);
                            break;
                        case 2:
                            sink.FillEllipse((min + max) / 2, radii, ink);
                            break;
                        case 3:
                            sink.StrokeLine(p, q, stroke);
                            break;
                        case 4:
                            sink.StrokeEllipse((min + max) / 2, radii, stroke);
                            break;
                        case 5:
                            sink.StrokeBezier([p, new(q.X, p.Y), new(p.X, q.Y), q], stroke);
                            break;
                        case 6:
                            sink.DrawLabel(new GeometryLabel { X = p.X, Y = p.Y, Width = 50, FontSize = 14, LineHeight = 21, FontFamily = LabelFont.SansFamily, Value = "Ågj fW", Color = ink.Rgb, Decoration = (LabelDecoration)shapes.Next(8) });
                            break;
                        case 7:
                            sink.ClearRectangle(MathF.Round(min.X), MathF.Round(min.Y), MathF.Round(max.X), MathF.Round(max.Y), -1);
                            break;
                        default:
                            sink.FillPolygon([p, q, new(p.X, q.Y), new(q.X, p.Y), (p + q) / 2], ink);
                            break;
                    }
                }
            }
        }
    }

    /// <summary>
    /// A gradient band is blended a few pixels at a time from one ink per column: over opaque, clear and translucent pixels, with whole and
    /// part coverage, each channel is what the blend's own formula gives for that pixel.
    /// </summary>
    [Fact]
    public void MultiplyGradient_BlendsEachPixelByTheFormula() {
        const int Width = 39, Height = 24;
        var random = new Random(7);
        var target = new RgbaRaster();
        var painter = new PixelPainter(target.Reset(Width, Height, -1), Width, Height, target.Coverage);
        Span<byte> pixels = target.PixelSpan;
        random.NextBytes(pixels);
        for (int i = 3; i < pixels.Length; i += 4)
            pixels[i] = (i / 4 / Width % 3) switch { 0 => 255, 1 => pixels[i], _ => (byte)(i % 8 == 3 ? 0 : 255) };
        byte[] before = pixels.ToArray();
        painter.FillPolygon([new(0, 0), new(Width - 0.5f, 0), new(Width - 0.5f, Height), new(0, Height)],
            new GeometryGradient(new(0, 0), new(Width, 0), new(0x20c0f0, 128), new(0xf08010, 40)), multiply: true);
        for (int at = 0; at < before.Length; at += 4) {
            int x = at / 4 % Width;
            float t = (x + 0.5f) * Width / (Width * Width), opacity = (byte)MathF.Round((128 * (1 - t)) + (40 * t)) / 255f;
            float source = (x == Width - 1 ? 0.5f : 1) * opacity, backdrop = before[at + 3] / 255f, alpha = source + (backdrop * (1 - source));
            for (int channel = 0; channel < 3; channel++) {
                int shift = 16 - (8 * channel);
                float ink = MathF.Round((((0x20c0f0 >> shift) & 255) * (1 - t)) + (((0xf08010 >> shift) & 255) * t)), under = before[at + channel];
                float mixed = (source * (((1 - backdrop) * ink) + (backdrop * ink * under / 255f))) + ((1 - source) * backdrop * under);
                Assert.Equal((byte)Math.Clamp(MathF.Round(mixed / alpha), 0, 255), pixels[at + channel]);
            }
            Assert.Equal((byte)MathF.Round(alpha * 255), pixels[at + 3]);
        }
    }

    /// <summary>A row takes over the segments of the row above it up to the next point down: the picture is the one drawn a row at a time.</summary>
    [Fact]
    public void FillPolygon_WholeAndRowByRow_AreTheSamePicture() {
        const int Size = 64;
        var random = new Random(11);
        for (int turn = 0; turn < 60; turn++) {
            // Up to more points than one part holds, on whole rows and between them.
            Vector2[] points = new Vector2[3 + random.Next(turn % 2 == 0 ? 6 : 60)];
            for (int i = 0; i < points.Length; i++)
                points[i] = new(random.Next(-40, 300) / 4f, turn % 3 == 0 ? random.Next(-4, 70) : random.Next(-40, 300) / 4f);
            GeometryGradient? gradient = turn % 4 == 0 ? null : new(new(0, 0), new(Size, turn % 4 == 1 ? 9 : 0), new(0x20c0f0, 128), new(0xf08010, 40));
            RgbaRaster whole = new(), rows = new();
            var painter = new PixelPainter(whole.Reset(Size, Size, 0xffffff), Size, Size, whole.Coverage);
            painter.FillPolygon(points, gradient, multiply: turn % 5 > 1);
            painter = new PixelPainter(rows.Reset(Size, Size, 0xffffff), Size, Size, rows.Coverage);
            for (int y = 0; y < Size; y++) {
                painter.Clip(0, y, Size, y + 1);
                painter.FillPolygon(points, gradient, multiply: turn % 5 > 1);
            }
            Assert.True(whole.Pixels.Span.SequenceEqual(rows.Pixels.Span), $"turn {turn}");
        }
    }
}
