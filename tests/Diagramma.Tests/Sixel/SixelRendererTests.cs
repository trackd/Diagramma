using Diagramma.Mermaid;
using Diagramma.Tests.Mermaid.Parsing.Styles;
using System.Runtime.CompilerServices;

namespace Diagramma.Tests.Sixel;

/// <summary>Ported from TextMate's VTTests and AllocationTests (diagram parts only).</summary>
public sealed class SixelRendererTests {
    [Fact]
    public void Sixel_WritesPreparedRasterWithoutMaterializingAString() {
        TextScene scene = MermaidDiagram.ArrangeText("flowchart TD\n A --> B", new TextLayoutOptions { Width = 24 })!;
        Raster raster = scene.Rasterize(2, 4);
        using var writer = new TextBufferWriter(4096);
        string expected = raster.ToSixel(0x123456);
        SixelRenderer.WriteSixel(raster, writer, 0x123456);
        Assert.Equal(expected, writer.ToString());
        Assert.Equal(0, Allocations.Measure(() => SixelBatch(raster, writer), iterations: 1));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void SixelBatch(Raster raster, TextBufferWriter writer) {
        for (int index = 0; index < 1000; index++) {
            writer.Clear();
            SixelRenderer.WriteSixel(raster, writer, 0x123456);
        }
    }

    [Fact]
    public void IndexedSixel_DefinesRegistersAtFirstUseWithTransparentRunsAndMasks() {
        var raster = new Raster(3, 2, (byte[])[1, 2, 0, 0, 2, 1], (int[])[0, 0xff0000, 0x00ff00]);
        // TextMate's encoder defined both registers before the first band; the merged one defines each at first use.
        string expected = "\u001bP0;1q\"1;1;3;2#1;2;100;0;0@?A$#2;2;0;100;0?B\u001b\\";
        Assert.Equal(expected, raster.ToSixel());
        Assert.Equal(raster.Pixels.ToArray(), StyleTests.Decode(expected, 3, 2));
    }

    [Theory]
    [InlineData(3, 2, 3)]
    [InlineData(31, 13, 16)]
    [InlineData(17, 19, 256)]
    public void IndexedSixel_ReusedPlanesPreserveAllColorsPartialBandsAndBlankBands(int width, int height, int colorCount) {
        byte[] pixels = new byte[width * height];
        int[] palette = new int[colorCount];
        for (int color = 1; color < palette.Length; color++)
            palette[color] = color * 12345;
        for (int y = 0; y < height; y++) {
            if (y is >= 6 and < 12)
                continue;
            for (int x = 0; x < width; x++)
                pixels[(y * width) + x] = (byte)(((x * 17) + (y * 31)) % colorCount);
        }
        var raster = new Raster(width, height, pixels, palette);
        for (int iteration = 0; iteration < 3; iteration++) {
            string encoded = raster.ToSixel();
            Assert.Equal(pixels, StyleTests.Decode(encoded, width, height));
            var blank = new Raster(width, height, new byte[pixels.Length], palette);
            Assert.Equal(blank.Pixels.ToArray(), StyleTests.Decode(blank.ToSixel(), width, height));
        }
    }

    [Theory]
    [InlineData("treemap-beta\n\"A\": 6\n\"B\": 3")]
    public void PreparedFractionalCharts_AppendStyledCellsWithoutAllocating(string source) {
        TextScene scene = MermaidDiagram.ArrangeText(source)!;
        Assert.NotNull(scene);
        var sink = new CountingSink();
        scene.AppendTo(sink, TextStyle.Plain);
        Assert.Equal(scene.ToText().Length, sink.Characters);
        Assert.True(sink.StyledRuns > 0);
        Assert.Equal(0, Allocations.Measure(() => scene.AppendTo(sink, TextStyle.Plain)));
    }

    private sealed class CountingSink : ITextSink {
        public long Characters { get; private set; }
        public int StyledRuns { get; private set; }

        public void Append(ReadOnlySpan<char> text, TextStyle style) {
            Characters += text.Length;
            if (!style.Foreground.IsDefault)
                StyledRuns++;
        }
    }
}
