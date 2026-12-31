
namespace Diagramma.Tests.Sixel;

public sealed class SixelEncoderTests {
    private static SixelColor[] Palette(int count) {
        var palette = new SixelColor[count];
        for (int i = 1; i < count; i++)
            palette[i] = new((byte)(i * 37), (byte)(255 - (i * 11)), (byte)(i * 5));
        return palette;
    }

    private static byte[] Random(int width, int height, int colors, int seed) {
        var random = new Random(seed);
        byte[] pixels = new byte[width * height];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = random.Next(3) == 0 ? (byte)0 : (byte)random.Next(colors);
        return pixels;
    }

    [Theory]
    [InlineData(1, 1, 2)]
    [InlineData(7, 13, 5)]
    [InlineData(64, 50, 16)]
    [InlineData(31, 6, 256)]
    [InlineData(3, 1, 256)]
    public void IndexedRoundTrip_DecodesToTheSameRaster(int width, int height, int colors) {
        SixelColor[] palette = Palette(colors);
        byte[] pixels = Random(width, height, colors, seed: (width * 1000) + height);
        SixelImage image = SixelDecoder.Decode(SixelEncoder.Encode(pixels, width, height, palette));
        Assert.Equal(width, image.Width);
        Assert.Equal(height, image.Height);
        Assert.Equal(pixels, image.Pixels);
        foreach ((int register, (int R, int G, int B) rgb) in image.Registers) {
            SixelColor expected = palette[register];
            Assert.Equal((SixelEncoder.Percent(expected.R), SixelEncoder.Percent(expected.G), SixelEncoder.Percent(expected.B)), rgb);
        }
    }

    [Fact]
    public void UnusedPaletteEntries_AreNotDefined() {
        byte[] pixels = [0, 3, 3, 0];
        SixelImage image = SixelDecoder.Decode(SixelEncoder.Encode(pixels, 4, 1, Palette(8)));
        Assert.Equal([3], image.Registers.Keys);
    }

    [Fact]
    public void MaskMode_PaintsEveryNonZeroByteWithInkOne() {
        byte[] pixels = [0, 9, 200, 0, 1, 0];
        SixelImage image = SixelDecoder.Decode(SixelEncoder.Encode(pixels, 3, 2, Palette(2), SixelPixels.Mask));
        Assert.Equal(new byte[] { 0, 1, 1, 0, 1, 0 }, image.Pixels);
    }

    [Fact]
    public void IndicesOutsideThePalette_AreTransparent() {
        byte[] pixels = [1, 7, 2];
        SixelImage image = SixelDecoder.Decode(SixelEncoder.Encode(pixels, 3, 1, Palette(3)));
        Assert.Equal(new byte[] { 1, 0, 2 }, image.Pixels);
    }

    [Fact]
    public void EmptyRaster_IsAValidBlankCanvas() {
        string sixel = SixelEncoder.Encode(new byte[12], 4, 3, Palette(4));
        Assert.Equal("\u001bP0;1q\"1;1;4;3?\u001b\\", sixel);
    }

    [Fact]
    public void LongRuns_UseTheRepeatIntroducerWithAllDigits() {
        const int width = 200_000;
        byte[] pixels = new byte[width];
        pixels.AsSpan().Fill(1);
        string sixel = SixelEncoder.Encode(pixels, width, 1, Palette(2));
        Assert.Contains("!200000@", sixel, StringComparison.Ordinal);
        Assert.Equal(pixels, SixelDecoder.Decode(sixel).Pixels);
    }

    [Theory]
    [InlineData(1, "@")]
    [InlineData(3, "@@@")]
    [InlineData(4, "!4@")]
    public void ShortRuns_AreLiteralUntilRepeatIsShorter(int width, string run) {
        byte[] pixels = new byte[width];
        pixels.AsSpan().Fill(1);
        string sixel = SixelEncoder.Encode(pixels, width, 1, Palette(2));
        Assert.EndsWith(run + "\u001b\\", sixel, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(255, 100)]
    [InlineData(128, 50)]
    [InlineData(212, 83)]
    [InlineData(3, 1)]
    public void Channels_RoundToNearestPercent(byte channel, int percent) =>
        Assert.Equal(percent, SixelEncoder.Percent(channel));

    [Fact]
    public void BlankBands_AdvanceWithGraphicsNewLines() {
        // Ink only in the third band: two '-' before it, and no '$' at the start of a band.
        byte[] pixels = new byte[2 * 18];
        pixels[(13 * 2) + 1] = 1;
        string sixel = SixelEncoder.Encode(pixels, 2, 18, Palette(2));
        Assert.Contains("--#1;2;", sixel, StringComparison.Ordinal);
        Assert.DoesNotContain("-$", sixel, StringComparison.Ordinal);
        Assert.Equal(pixels, SixelDecoder.Decode(sixel).Pixels);
    }

    [Fact]
    public void InvalidInput_Throws() {
        Assert.Throws<ArgumentException>(() => SixelEncoder.Encode(new byte[3], 2, 2, Palette(2)));
        Assert.Throws<ArgumentException>(() => SixelEncoder.Encode(new byte[4], 2, 2, new SixelColor[257]));
        Assert.Throws<ArgumentException>(() => SixelEncoder.Encode(new byte[4], 2, 2, Palette(1), SixelPixels.Mask));
        Assert.Throws<ArgumentOutOfRangeException>(() => SixelEncoder.Encode([], 0, 1, Palette(2)));
    }

    [Fact]
    public void EncodingIntoAReusedPayload_DoesNotAllocate() {
        SixelColor[] palette = Palette(64);
        byte[] pixels = Random(320, 120, 64, seed: 7);
        var payload = new SixelPayload();
        Assert.Equal(0, Allocations.Measure(() => {
            payload.Clear();
            SixelEncoder.Encode(payload, pixels, 320, 120, palette);
        }));
        Assert.Equal(pixels, SixelDecoder.Decode(payload.ToString()).Pixels);
    }

    [Fact]
    public void TextWriterOverload_MatchesStringOutput() {
        byte[] pixels = Random(40, 20, 9, seed: 3);
        SixelColor[] palette = Palette(9);
        using var writer = new StringWriter();
        SixelEncoder.Encode(writer, pixels, 40, 20, palette);
        Assert.Equal(SixelEncoder.Encode(pixels, 40, 20, palette), writer.ToString());
    }

    [Fact]
    public void DiagramRaster_MonochromeUsesTheForeground() {
        var raster = new Raster(3, 1, new byte[] { 0, 5, 1 });
        SixelImage image = SixelDecoder.Decode(SixelRenderer.EncodeSixel(raster, foreground: 0xff8000));
        Assert.Equal(new byte[] { 0, 1, 1 }, image.Pixels);
        Assert.Equal((100, 50, 0), image.Registers[1]);
    }

    [Fact]
    public void DiagramRaster_NegativePaletteEntriesInheritTheForeground() {
        var raster = new Raster(2, 1, new byte[] { 1, 2 }, new int[] { 0, -1, 0x0000ff });
        SixelImage image = SixelDecoder.Decode(SixelRenderer.EncodeSixel(raster, foreground: 0xffffff));
        Assert.Equal(new byte[] { 1, 2 }, image.Pixels);
        Assert.Equal((100, 100, 100), image.Registers[1]);
        Assert.Equal((0, 0, 100), image.Registers[2]);
    }

    [Fact]
    public void DiagramRaster_RejectsInvalidColors() {
        var raster = new Raster(1, 1, new byte[] { 1 }, new int[] { 0, 0x1000000 });
        Assert.Throws<ArgumentException>(() => SixelRenderer.EncodeSixel(raster));
        Assert.Throws<ArgumentOutOfRangeException>(() => SixelRenderer.EncodeSixel(new Raster(1, 1, new byte[1]), -2));
    }
}
