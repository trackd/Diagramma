
namespace Diagramma.Sixel;

/// <summary>Sixel output for diagram rasters; palette entries of -1 take the host foreground.</summary>
internal static class SixelRenderer {
    public static string EncodeSixel(Raster raster, int foreground = 0xd4d4d4) {
        TextBufferWriter output = TextBufferWriter.Rent();
        try {
            WriteSixel(output, raster, foreground);
            return output.ToString();
        }
        finally {
            TextBufferWriter.Return(output);
        }
    }

    public static void WriteSixel(Raster raster, TextWriter writer, int foreground = 0xd4d4d4) {
        ArgumentNullException.ThrowIfNull(writer);
        if (writer is TextBufferWriter buffer) {
            WriteSixel(buffer, raster, foreground);
            return;
        }
        TextBufferWriter output = TextBufferWriter.Rent();
        try {
            output.Attach(writer);
            WriteSixel(output, raster, foreground);
            output.Flush();
        }
        finally {
            TextBufferWriter.Return(output);
        }
    }

    /// <summary>
    /// Encodes high-resolution RGBA output: <paramref name="quantizer"/> reduces it to at most 255 colors (compositing
    /// partial alpha onto <paramref name="matte"/> when it is an RGB value) and its reused raster is encoded.
    /// </summary>
    public static void WriteSixel<TWriter>(TWriter output, RgbaRaster raster, Imaging.Terminal.ColorQuantizer quantizer, int matte = -1) where TWriter : IBufferWriter<char> {
        ArgumentNullException.ThrowIfNull(quantizer);
        WriteSixel(output, quantizer.Quantize(raster, matte));
    }

    public static void WriteSixel<TWriter>(TWriter output, Raster raster, int foreground = 0xd4d4d4) where TWriter : IBufferWriter<char> {
        ArgumentNullException.ThrowIfNull(raster);
        if ((uint)foreground > 0xffffff)
            throw new ArgumentOutOfRangeException(nameof(foreground));
        ReadOnlySpan<int> source = raster.Palette.Span;
        if (source.Length > 256)
            throw new ArgumentException("A Sixel palette cannot exceed 256 entries.", nameof(raster));
        Span<SixelColor> palette = stackalloc SixelColor[256];
        if (source.IsEmpty) {
            palette[1] = SixelColor.FromRgb(foreground);
            SixelEncoder.Encode(output, raster.Pixels.Span, raster.Width, raster.Height, palette[..2], SixelPixels.Mask);
            return;
        }
        for (int index = 1; index < source.Length; index++) {
            int color = Raster.InkOf(source, index, foreground);
            if ((uint)color > 0xffffff)
                throw new ArgumentException("The Sixel palette contains an invalid RGB color.", nameof(raster));
            palette[index] = SixelColor.FromRgb(color);
        }
        SixelEncoder.Encode(output, raster.Pixels.Span, raster.Width, raster.Height, palette[..source.Length]);
    }
}
