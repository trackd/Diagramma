using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Imaging;

[Collection(SerialImaging.Name)]
public sealed class ImageRendererTests {
    [Fact]
    public void CellSixel_IsByteIdenticalToTheExistingPath() {
        foreach (string source in (string[])[ImagingSamples.Flowchart, ImagingSamples.Pie, ImagingSamples.XyChart]) {
            TextScene scene = ImagingSamples.Parse(source);
            string expected = scene.Rasterize(4, 8).ToSixel(0x123456);
            var options = new ImageOptions { Raster = new RasterOptions { Mode = RasterMode.Cells, CellWidth = 4, CellHeight = 8, Foreground = 0x123456 } };
            Assert.Equal(expected, new ImageRenderer().RenderTerminal(scene, options));
        }
    }

    [Fact]
    public void HighResolutionSixel_DecodesToTheQuantizedRaster() {
        TextScene scene = ImagingSamples.Parse(ImagingSamples.Pie);
        var renderer = new ImageRenderer();
        var options = new ImageOptions { Raster = new RasterOptions { CellWidth = 6, CellHeight = 12, Background = 0x202020 } };
        string sixel = renderer.RenderTerminal(scene, options);
        Raster indexed = new ColorQuantizer().Quantize(renderer.LastRgba, 0x202020);
        var palette = new SixelColor[indexed.Palette.Length];
        for (int i = 1; i < palette.Length; i++)
            palette[i] = SixelColor.FromRgb(indexed.Palette.Span[i]);
        Assert.Equal(SixelEncoder.Encode(indexed.Pixels.Span, indexed.Width, indexed.Height, palette), sixel);
        Assert.StartsWith("\u001bP0;1q\"1;1;" + (scene.Width * 6).ToString(System.Globalization.CultureInfo.InvariantCulture), sixel);
    }

    [Fact]
    public void Kitty_DefaultsToSceneCells() {
        TextScene scene = ImagingSamples.Parse(ImagingSamples.Flowchart);
        string command = new ImageRenderer().RenderTerminal(scene, new ImageOptions {
            Protocol = ImageProtocol.Kitty, Kitty = new KittyOptions { ImageId = 9, ZIndex = -1 },
        });
        Assert.StartsWith($"\u001b_Ga=T,f=32,s={scene.Width * 10},v={scene.Height * 20},i=9,c={scene.Width},r={scene.Height},z=-1,q=2", command);
    }

    [Fact]
    public void AnUnknownProtocol_IsRefused() {
        TextScene scene = ImagingSamples.Parse(ImagingSamples.Flowchart);
        var renderer = new ImageRenderer();
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.RenderTerminal(scene, new ImageOptions { Protocol = ImageProtocol.ITerm2 + 1 }));
    }

    [Fact]
    public void Png_CellModeIsIndexedAndHighResolutionIsRgba() {
        TextScene scene = ImagingSamples.Parse(ImagingSamples.Flowchart);
        var renderer = new ImageRenderer();
        Assert.Equal(3, PngReader.Read(renderer.RenderPng(scene, new ImageOptions { Raster = new RasterOptions { Mode = RasterMode.Cells } })).ColorType);
        Assert.Equal(6, PngReader.Read(renderer.RenderPng(scene)).ColorType);
        Assert.Equal(6, PngReader.Read(renderer.RenderPng(scene, new ImageOptions { Raster = new RasterOptions { Mode = RasterMode.Cells, Labels = RasterLabels.Bake } })).ColorType);
    }
}

/// <summary>Steady-state allocations of the new image paths into reused targets and writers.</summary>
[Collection(SerialAllocations.Name)]
public sealed class ImagingAllocationTests {
    public static TheoryData<string> Sources => new() {
        ImagingSamples.Flowchart, ImagingSamples.Pie, ImagingSamples.XyChart, ImagingSamples.LargeFlowchart(),
        "radar-beta\naxis A,B,C\ncurve a{1,2,3}\ncurve b{3,2,1}",
        "sankey-beta\nA,B,6\nA,C,3\nB,D,2",
        "sequenceDiagram\n Alice->>Bob: Hello\n Bob-->>Alice: Hi\n Note over Alice,Bob: done",
    };

    /// <summary>
    /// Grows every buffer once, then lets the garbage collector finish before measuring. A background gen 2 collection
    /// started by the first (large) allocations would otherwise trim <c>ArrayPool</c> mid-measurement and make a rent allocate.
    /// </summary>
    private static long Settled(Action operation) {
        operation();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        return Allocations.Measure(operation);
    }

    [Theory]
    [MemberData(nameof(Sources))]
    public void HighResolutionRasterize_IntoReusedTarget_AllocatesNothing(string source) {
        TextScene scene = ImagingSamples.Parse(source);
        var raster = new RgbaRaster();
        var options = new RasterOptions { CellWidth = 6, CellHeight = 12, Labels = RasterLabels.Bake };
        Assert.Equal(0, Settled(() => scene.Rasterize(raster, options)));
    }

    [Theory]
    [MemberData(nameof(Sources))]
    public void Protocols_IntoReusedWriters_AllocateNothing(string source) {
        TextScene scene = ImagingSamples.Parse(source);
        var renderer = new ImageRenderer();
        using var text = new TextBufferWriter(1 << 16);
        var bytes = new ByteBuffer(1 << 16);
        var raster = new RasterOptions { CellWidth = 6, CellHeight = 12 };
        foreach (ImageProtocol protocol in (ImageProtocol[])[ImageProtocol.Sixel, ImageProtocol.Kitty, ImageProtocol.ITerm2]) {
            var options = new ImageOptions { Protocol = protocol, Raster = raster, Compression = PngCompression.Stored };
            long allocated = Settled(() => {
                text.Clear();
                renderer.WriteTerminal(scene, text, options);
            });
            Assert.True(allocated == 0, $"{protocol}: {allocated} B");
        }
        var png = new ImageOptions { Raster = raster, Compression = PngCompression.Stored };
        foreach (ImageOptions options in (ImageOptions[])[png, png with { IndexedPng = true }, png with { Raster = raster with { Mode = RasterMode.Cells } }]) {
            long allocated = Settled(() => {
                bytes.Clear();
                renderer.WritePng(scene, bytes, options);
            });
            Assert.True(allocated == 0, $"PNG {options.IndexedPng} {options.Raster.Mode}: {allocated} B");
        }
    }

    [Theory]
    [MemberData(nameof(Sources))]
    public void Svg_IntoReusedBuffer_AllocatesNothing(string source) {
        TextScene scene = ImagingSamples.Parse(source);
        var renderer = new ImageRenderer();
        var bytes = new ByteBuffer(1 << 16);
        foreach (RasterOptions raster in (RasterOptions[])[new() { Labels = RasterLabels.Reserve }, new() { Labels = RasterLabels.Overlay }, new() { Background = 0x1e1e1e }]) {
            long allocated = Settled(() => {
                bytes.Clear();
                SvgEncoder.Encode(bytes, scene, raster);
            });
            Assert.True(allocated == 0, $"{raster.Labels} {raster.Background}: {allocated} B");
        }
        var options = new ImageOptions();
        Assert.Equal(0, Settled(() => {
            bytes.Clear();
            renderer.WriteSvg(scene, bytes, options);
        }));
    }

    /// <summary>No terminal protocol has an image without pixels, so a drawing with no cells writes nothing; a PNG cannot be empty.</summary>
    [Theory]
    [InlineData(ImageProtocol.Sixel)]
    [InlineData(ImageProtocol.Kitty)]
    [InlineData(ImageProtocol.ITerm2)]
    public void EmptyDrawing_WritesNothing(ImageProtocol protocol) {
        const string source = "architecture-beta\naccTitle: only a title";
        var renderer = new ImageRenderer();
        var options = new ImageOptions { Protocol = protocol };
        TextScene cells = MermaidDiagram.ArrangeText(source);
        Assert.Equal((0, 0, ""), (cells.Width, cells.Height, cells.ToText()));
        Assert.Equal("", renderer.RenderTerminal(cells, options));
        Assert.Equal("", renderer.RenderTerminal(cells, options with { Raster = new RasterOptions { Scale = 2 } }));

        PixelScene arranged = MermaidDiagram.Arrange(source, new PixelLayoutOptions { Mode = LayoutMode.Cells });
        Assert.Equal("", renderer.RenderTerminal(arranged, options));
        Assert.False(renderer.TryRenderPng(arranged, out _, options));
        Assert.Contains("nothing to draw", Assert.Throws<ArgumentOutOfRangeException>(() => renderer.RenderPng(arranged, options)).Message, StringComparison.Ordinal);
        Assert.Contains("nothing to draw", Assert.Throws<ArgumentOutOfRangeException>(() => renderer.RenderPng(cells, options)).Message, StringComparison.Ordinal);
        Assert.StartsWith("<svg", renderer.RenderSvg(arranged, options), StringComparison.Ordinal);
    }
}
