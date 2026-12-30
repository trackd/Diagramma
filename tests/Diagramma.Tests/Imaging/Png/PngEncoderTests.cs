using Diagramma.Imaging;

namespace Diagramma.Tests.Imaging.Png;

[Collection(SerialImaging.Name)]
public sealed class PngEncoderTests {
    public static TheoryData<PngCompression> Compressions => new() { PngCompression.Optimal, PngCompression.Fastest, PngCompression.SmallestSize, PngCompression.Stored };

    [Theory]
    [MemberData(nameof(Compressions))]
    public void Indexed_PaletteRaster_RoundTripsPixelsAndPalette(PngCompression compression) {
        Raster raster = ImagingSamples.Parse(ImagingSamples.Pie).Rasterize(4, 8);
        Assert.False(raster.Palette.IsEmpty);
        byte[] png = PngEncoder.Encode(raster, new PngOptions { Compression = compression, Foreground = 0x112233 });
        PngReader reader = PngReader.Read(png);
        Assert.Equal("IHDR", reader.ChunkOrder[0]);
        Assert.Equal("PLTE", reader.ChunkOrder[1]);
        Assert.Equal("tRNS", reader.ChunkOrder[2]);
        Assert.All(reader.ChunkOrder.Skip(3).SkipLast(1), chunk => Assert.Equal("IDAT", chunk));
        Assert.Equal("IEND", reader.ChunkOrder[^1]);
        Assert.Equal((raster.Width, raster.Height, 8, 3), (reader.Width, reader.Height, reader.BitDepth, reader.ColorType));
        Assert.Equal([0], reader.Transparency);
        Assert.True(raster.Pixels.Span.SequenceEqual(reader.Pixels));
        ReadOnlySpan<int> palette = raster.Palette.Span;
        Assert.Equal(palette.Length * 3, reader.Palette.Length);
        for (int i = 1; i < palette.Length; i++) {
            int expected = palette[i] < 0 ? 0x112233 : palette[i];
            Assert.Equal(expected, (reader.Palette[i * 3] << 16) | (reader.Palette[(i * 3) + 1] << 8) | reader.Palette[(i * 3) + 2]);
        }
    }

    [Fact]
    public void Indexed_MaskRaster_HasTwoEntryPalette() {
        Raster raster = ImagingSamples.Parse(ImagingSamples.Flowchart).Rasterize(4, 8);
        Assert.True(raster.Palette.IsEmpty);
        PngReader reader = PngReader.Read(PngEncoder.Encode(raster));
        Assert.Equal([0, 0, 0, 0xd4, 0xd4, 0xd4], reader.Palette);
        Assert.True(raster.Pixels.Span.SequenceEqual(reader.Pixels));
    }

    [Fact]
    public void Indexed_Background_ReplacesTransparency() {
        Raster raster = ImagingSamples.Parse(ImagingSamples.Flowchart).Rasterize(4, 8);
        PngReader reader = PngReader.Read(PngEncoder.Encode(raster, new PngOptions { Background = 0x102030 }));
        Assert.Null(reader.Transparency);
        Assert.DoesNotContain("tRNS", reader.ChunkOrder);
        Assert.Equal([0x10, 0x20, 0x30], reader.Palette[..3]);
    }

    [Theory]
    [MemberData(nameof(Compressions))]
    public void Rgba_RoundTripsPixels(PngCompression compression) {
        foreach (bool opaque in new[] { false, true }) {
            var raster = new RgbaRaster();
            ImagingSamples.Parse(ImagingSamples.Pie).Rasterize(raster, new RasterOptions { CellWidth = 6, CellHeight = 12, Background = opaque ? new RgbaColor(0xffffff) : null });
            Assert.Equal(opaque, raster.IsOpaque);
            PngReader reader = PngReader.Read(PngEncoder.Encode(raster, new PngOptions { Compression = compression }));
            // Opaque pixels are written without their alpha, but for stored data.
            Assert.Equal((raster.Width, raster.Height, 8, opaque && compression != PngCompression.Stored ? 2 : 6), (reader.Width, reader.Height, reader.BitDepth, reader.ColorType));
            Assert.DoesNotContain("PLTE", reader.ChunkOrder);
            Assert.True(raster.Pixels.Span.SequenceEqual(reader.Pixels));
        }
    }

    [Fact]
    public void AdaptiveFilters_MixFilterTypesAndRoundTrip() {
        // Random, ramp and flat rows make different filter types the cheapest.
        var random = new Random(1234);
        byte[] rgba = new byte[64 * 64 * 4];
        for (int y = 0; y < 64; y++) {
            for (int x = 0; x < 64; x++) {
                int kind = y % 5;
                int value = kind switch { 0 => random.Next(256), 1 => x * 3, 2 => 7, 3 => (x + y) * 2, _ => (x * y) & 0xff };
                rgba.AsSpan(((y * 64) + x) * 4, 4).Fill((byte)(value + (kind == 0 ? 0 : random.Next(2))));
            }
        }
        var output = new ByteBuffer();
        PngEncoder.EncodeRgba(output, rgba, 64, 64);
        PngReader reader = PngReader.Read(output.Span);
        Assert.Equal(rgba, reader.Pixels);
        Assert.True(reader.Filters.Distinct().Count() >= 2, string.Join(",", reader.Filters.Distinct()));
        Assert.All(reader.Filters, filter => Assert.InRange(filter, 0, 2));
    }

    [Fact]
    public void Filters_AreSkippedForFlatRowsUnfilteredIndexedAndStored() {
        var raster = new RgbaRaster();
        ImagingSamples.Parse(ImagingSamples.Pie).Rasterize(raster, new RasterOptions { CellWidth = 6, CellHeight = 12 });
        PngReader adaptive = PngReader.Read(PngEncoder.Encode(raster));
        // Up only where a row is the one above again.
        int stride = raster.Width * 4;
        for (int y = 1; y < raster.Height; y++)
            Assert.Equal(raster.Pixels.Span.Slice(y * stride, stride).SequenceEqual(raster.Pixels.Span.Slice((y - 1) * stride, stride)) ? 2 : 0, adaptive.Filters[y]);
        Assert.True(raster.Pixels.Span.SequenceEqual(adaptive.Pixels));
        Assert.All(PngReader.Read(PngEncoder.Encode(raster, new PngOptions { Filter = PngFilter.Unfiltered })).Filters, filter => Assert.Equal(0, filter));
        Assert.All(PngReader.Read(PngEncoder.Encode(raster, new PngOptions { Compression = PngCompression.Stored })).Filters, filter => Assert.Equal(0, filter));
        Assert.All(PngReader.Read(PngEncoder.Encode(ImagingSamples.Parse(ImagingSamples.Pie).Rasterize(4, 8))).Filters, filter => Assert.Equal(0, filter));
    }

    [Fact]
    public void Stored_WritesOneIdatOfStoredBlocksAcrossBlockBoundaries() {
        var raster = new RgbaRaster();
        ImagingSamples.Parse(ImagingSamples.LargeFlowchart(40)).Rasterize(raster);
        Assert.True(raster.Pixels.Length > 3 * 65535);
        byte[] png = PngEncoder.Encode(raster, new PngOptions { Compression = PngCompression.Stored });
        PngReader reader = PngReader.Read(png);
        Assert.Equal(1, reader.IdatChunks);
        int idat = png.AsSpan().IndexOf("IDAT"u8);
        Assert.Equal(0x78, png[idat + 4]);
        Assert.Equal(0x01, png[idat + 5]);
        Assert.True(raster.Pixels.Span.SequenceEqual(reader.Pixels));
    }

    [Fact]
    public void Stored_TinyImage_IsOneFinalBlock() {
        byte[] rgba = [1, 2, 3, 4, 5, 6, 7, 8];
        var output = new ByteBuffer();
        PngEncoder.EncodeRgba(output, rgba, 2, 1, new PngOptions { Compression = PngCompression.Stored });
        PngReader reader = PngReader.Read(output.Span);
        Assert.Equal(rgba, reader.Pixels);
        int idat = output.Span.IndexOf("IDAT"u8);
        Assert.Equal(1, output.Span[idat + 6]); // BFINAL, stored
    }

    [Fact]
    public void IndexedPng_FromHighResolution_QuantizesToPalette() {
        TextScene scene = ImagingSamples.Parse(ImagingSamples.Pie);
        var renderer = new ImageRenderer();
        byte[] png = renderer.RenderPng(scene, new ImageOptions { IndexedPng = true, Raster = new RasterOptions { Background = 0x101010 } });
        PngReader reader = PngReader.Read(png);
        Assert.Equal(3, reader.ColorType);
        Assert.True(reader.Palette.Length <= 256 * 3);
        // Every decoded index resolves to a palette color close to the RGBA source.
        RgbaRaster source = renderer.LastRgba;
        for (int i = 0; i < reader.Pixels.Length; i += 37) {
            int index = reader.Pixels[i];
            int rgb = ImagingSamples.Rgb(source, i % source.Width, i / source.Width);
            Assert.InRange(Math.Abs(reader.Palette[index * 3] - (rgb >> 16)), 0, 24);
            Assert.InRange(Math.Abs(reader.Palette[(index * 3) + 1] - ((rgb >> 8) & 0xff)), 0, 24);
            Assert.InRange(Math.Abs(reader.Palette[(index * 3) + 2] - (rgb & 0xff)), 0, 24);
        }
    }

    [Fact]
    public void Rejects_MismatchedBuffers() {
        var output = new ByteBuffer();
        Assert.Throws<ArgumentException>(() => PngEncoder.EncodeRgba(output, new byte[7], 2, 1));
        Assert.Throws<ArgumentException>(() => PngEncoder.EncodeIndexed(output, new byte[3], 2, 1, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => PngEncoder.EncodeRgba(output, [], 0, 1));
    }
}
