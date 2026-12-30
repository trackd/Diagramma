using System.Numerics;
using Diagramma.Imaging;
using Diagramma.Tests.Sixel;

namespace Diagramma.Tests.Imaging.Svg;

/// <summary>The vectorized paths against plain definitions. Run the suite with DOTNET_EnableHWIntrinsic=0 for the fallbacks.</summary>
[Collection(SerialImaging.Name)]
public sealed class VectorPathTests {
    private static byte[] Noise(int length, int seed) {
        byte[] data = new byte[length];
        new Random(seed).NextBytes(data);
        return data;
    }

    private static uint Crc(uint crc, ReadOnlySpan<byte> data) {
        foreach (byte value in data) {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
                crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
        }
        return crc;
    }

    private static uint Adler(uint adler, ReadOnlySpan<byte> data) {
        uint a = adler & 0xffff, b = adler >> 16;
        foreach (byte value in data) {
            a = (a + value) % 65521;
            b = (b + a) % 65521;
        }
        return (b << 16) | a;
    }

    [Fact]
    public void Checksums_MatchTheirDefinitions_AtEveryLength() {
        byte[] noise = Noise(400, 1);
        for (int length = 0; length <= 300; length++) {
            foreach (int offset in (int[])[0, 1, 7]) {
                ReadOnlySpan<byte> data = noise.AsSpan(offset, length);
                Assert.Equal(Crc(0xFFFFFFFF, data), Checksums.UpdateCrc(0xFFFFFFFF, data));
                Assert.Equal(Crc(0x12345678, data), Checksums.UpdateCrc(0x12345678, data));
                Assert.Equal(Checksums.Tables(0x12345678, data), Checksums.UpdateCrc(0x12345678, data));
                Assert.Equal(Adler(1, data), Checksums.UpdateAdler(1, data));
                Assert.Equal(Adler(0xFFF0FFF0, data), Checksums.UpdateAdler(0xFFF0FFF0, data));
            }
        }
        Assert.Equal(0xCBF43926u, Checksums.Crc32("123456789"u8));
        Assert.Equal(0x11E60398u, Checksums.UpdateAdler(1, "Wikipedia"u8));
    }

    [Theory]
    [InlineData(5551)]
    [InlineData(5552)]
    [InlineData(5553)]
    [InlineData(100_003)]
    public void Checksums_DoNotOverflow(int length) {
        byte[] full = new byte[length];
        full.AsSpan().Fill(0xff);
        // The largest values a valid Adler-32 can hold.
        const uint Largest = (65520u << 16) | 65520u;
        Assert.Equal(Adler(Largest, full), Checksums.UpdateAdler(Largest, full));
        Assert.Equal(Crc(0xFFFFFFFF, full), Checksums.UpdateCrc(0xFFFFFFFF, full));
        Assert.Equal(Adler(1, Noise(length, 2)), Checksums.UpdateAdler(1, Noise(length, 2)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(64)]
    [InlineData(1201)]
    public void Sixel_RoundTripsRunsOfEveryLength(int width) {
        const int Height = 13;
        var random = new Random(width);
        byte[] pixels = new byte[width * Height];
        for (int i = 0; i < pixels.Length;) {
            int run = random.Next(4) == 0 ? random.Next(1, 400) : random.Next(1, 7);
            byte color = (byte)random.Next(0, 6);
            for (; run > 0 && i < pixels.Length; run--)
                pixels[i++] = color;
        }
        var palette = new SixelColor[6];
        for (int i = 1; i < palette.Length; i++)
            palette[i] = SixelColor.FromRgb(i * 0x112233);
        SixelImage decoded = SixelDecoder.Decode(SixelEncoder.Encode(pixels, width, Height, palette));
        Assert.Equal(pixels, decoded.Pixels);
        byte[] solid = new byte[width * Height];
        solid.AsSpan().Fill(3);
        Assert.Equal(solid, SixelDecoder.Decode(SixelEncoder.Encode(solid, width, Height, palette)).Pixels);
    }

    /// <summary>Near the right edge the scalar loop draws what four lanes draw in a wider image.</summary>
    [Fact]
    public void Strokes_AreTheSameInEveryLoop() {
        var random = new Random(3);
        for (int i = 0; i < 400; i++) {
            Vector2 a = Point(), b = random.Next(4) == 0 ? a with { X = Point().X } : random.Next(4) == 0 ? a with { Y = Point().Y } : Point();
            float width = 0.4f + (random.NextSingle() * 9);
            RgbaRaster narrow = Draw(40, a, b, width), wide = Draw(64, a, b, width);
            for (int y = 0; y < 40; y++)
                Assert.True(narrow.Pixels.Span.Slice(y * 160, 160).SequenceEqual(wide.Pixels.Span.Slice(y * 256, 160)), $"{a} {b} {width} row {y}");
        }

        Vector2 Point() => new(random.NextSingle() * 40, random.NextSingle() * 40);

        static RgbaRaster Draw(int size, Vector2 a, Vector2 b, float width) {
            var raster = new RgbaRaster();
            var painter = new PixelPainter(raster.Reset(size, 40, -1), size, 40, raster.Coverage);
            painter.SetInk(0x123456);
            painter.StrokePolyline([a, b], false, width, false);
            return raster;
        }
    }

    [Theory]
    [InlineData(255)]
    [InlineData(100)]
    public void SolidSpans_FillLikeSinglePixels(byte alpha) {
        var raster = new RgbaRaster();
        var painter = new PixelPainter(raster.Reset(40, 20, 0x405060), 40, 20, raster.Coverage);
        painter.SetInk(new RgbaColor(0xff8000, alpha));
        painter.FillPolygon([new(5, 5), new(35, 5), new(35, 15), new(5, 15)]);
        int expected = alpha == 255 ? 0xff8000 : ImagingSamples.Rgb(raster, 20, 10);
        Assert.NotEqual(0x405060, expected);
        for (int y = 0; y < 20; y++) {
            for (int x = 0; x < 40; x++)
                Assert.Equal(x is >= 5 and < 35 && y is >= 5 and < 15 ? expected : 0x405060, ImagingSamples.Rgb(raster, x, y));
        }
    }

    [Fact]
    public void Quantizer_RunsMatchSinglePixels_InBothPaths() {
        // 12 colors take the exact path, 400 the popular one. Equal pixels get equal indices.
        foreach (int colors in (int[])[12, 400]) {
            var random = new Random(colors);
            var raster = new RgbaRaster();
            Span<byte> pixels = raster.Reset(64, 64, 0);
            var palette = new HashSet<int>();
            for (int i = 0; i < 64 * 64;) {
                int rgb = random.Next(colors) * 40_503 & 0xffffff;
                for (int run = random.Next(1, 9); run > 0 && i < 64 * 64; run--, i++) {
                    (pixels[i * 4], pixels[(i * 4) + 1], pixels[(i * 4) + 2]) = ((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
                    palette.Add(rgb);
                }
            }
            Raster indexed = new ColorQuantizer().Quantize(raster);
            var seen = new Dictionary<int, int>();
            for (int i = 0; i < 64 * 64; i++) {
                int rgb = ImagingSamples.Rgb(raster, i % 64, i / 64), index = indexed.Pixels.Span[i];
                if (colors == 12)
                    Assert.Equal(rgb, indexed.Palette.Span[index]);
                Assert.Equal(seen.TryGetValue(rgb, out int first) ? first : index, index);
                seen[rgb] = index;
            }
            Assert.Equal(colors == 12, palette.Count <= 255);
        }
    }
}
