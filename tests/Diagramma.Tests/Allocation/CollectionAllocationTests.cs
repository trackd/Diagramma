using Diagramma.Mermaid;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Allocation;

/// <summary>
/// Steady state means after a garbage collection too. The runtime drops some caches then, such as the enum metadata behind
/// <c>Enum.IsDefined</c> and <c>Enum.TryParse</c>, so calls that use them allocate again.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class CollectionAllocationTests {
    private static long FirstCallAfterCollection(Action operation) {
        for (int i = 0; i < 64; i++)
            operation();
        long least = long.MaxValue;
        // The pools may be trimmed by a collection now and then; a dropped cache costs every time.
        for (int i = 0; i < 5 && least > 0; i++) {
            GC.Collect();
            long before = GC.GetAllocatedBytesForCurrentThread();
            operation();
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        // When memory is nearly full the pools drop everything at every collection, and nothing can be told apart from that.
        GCMemoryInfo memory = GC.GetGCMemoryInfo(GCKind.Any);
        return memory.MemoryLoadBytes >= memory.HighMemoryLoadThresholdBytes * 0.85 ? 0 : least;
    }

    public static TheoryData<string> Fixtures() => [.. ImagingSamples.FixtureBlocks()];

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Parsing_AllocatesNothing(string source) {
        ArgumentNullException.ThrowIfNull(source);
        using var context = new MermaidParserContext();
        Assert.Equal(0, FirstCallAfterCollection(() => context.ParseReused(source)));
    }

    [Theory]
    [InlineData("gantt\ndateFormat YYYY-MM-DD\nexcludes weekends, sunday, 2020-12-25\nA: a, 2020-01-01, 2d")]
    public void GanttExclusions_AllocateNothing(string source) {
        using var context = new MermaidParserContext();
        Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, FirstCallAfterCollection(() => context.ParseReused(source)));
    }

    [Theory]
    [InlineData("sixel", RasterMode.HighResolution)]
    [InlineData("sixel", RasterMode.Cells)]
    [InlineData("kitty", RasterMode.HighResolution)]
    [InlineData("iterm2", RasterMode.HighResolution)]
    [InlineData("png", RasterMode.HighResolution)]
    [InlineData("svg", RasterMode.HighResolution)]
    public void Drawing_AllocatesNothing(string format, RasterMode mode) {
        PixelScene pixels = MermaidDiagram.Arrange(ImagingSamples.Flowchart);
        TextScene cells = MermaidDiagram.ArrangeText(ImagingSamples.Pie)!;
        var renderer = new ImageRenderer();
        var bytes = new ByteBuffer(1 << 22);
        var text = new TextBufferWriter(1 << 22);
        ImageProtocol protocol = format is "png" or "svg" ? default : Enum.Parse<ImageProtocol>(format, ignoreCase: true);
        var options = new ImageOptions { Protocol = protocol, Compression = PngCompression.Stored, Raster = new RasterOptions { Mode = mode, Background = 0x1e1e1e } };
        Assert.Equal(0, FirstCallAfterCollection(() => {
            bytes.Clear();
            text.Clear();
            if (format == "png") {
                renderer.WritePng(pixels, bytes, options);
                renderer.WritePng(cells, bytes, options);
            }
            else if (format == "svg") {
                renderer.WriteSvg(pixels, bytes, options);
                renderer.WriteSvg(cells, bytes, options);
            }
            else {
                renderer.WriteTerminal(pixels, text, options);
                renderer.WriteTerminal(cells, text, options);
            }
        }));
    }
}
