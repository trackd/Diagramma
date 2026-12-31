using System.Buffers.Binary;
using System.Numerics;

namespace Diagramma.Rendering;

/// <summary>Immutable, tightly packed, straight-alpha RGBA pixels supplied by a host.</summary>
/// <remarks>The memory is borrowed without copying and must remain unchanged for the lifetime of every scene using it.</remarks>
public readonly record struct GeometryImage {
    /// <summary>Creates an image up to 16 megapixels and 16,384 pixels on either side.</summary>
    /// <param name="width">Positive pixel width.</param>
    /// <param name="height">Positive pixel height.</param>
    /// <param name="pixels">Exactly four bytes per pixel, in red, green, blue, alpha order, row by row from the top left.</param>
    public GeometryImage(int width, int height, ReadOnlyMemory<byte> pixels) {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        if (height > 16_384)
            throw new ArgumentOutOfRangeException(nameof(height), "Image exceeds the supported pixel height.");
        if (width > 16_384 || (long)width * height > PixelScene.MaxRasterPixels)
            throw new ArgumentOutOfRangeException(nameof(width), "Image exceeds the supported pixel dimensions.");
        if (pixels.Length != (long)width * height * 4)
            throw new ArgumentException("Image memory must contain exactly four bytes per pixel.", nameof(pixels));
        (Width, Height, Pixels) = (width, height, pixels);
    }

    /// <summary>Pixel width; zero for an unavailable default value.</summary>
    public int Width { get; }
    /// <summary>Pixel height; zero for an unavailable default value.</summary>
    public int Height { get; }
    /// <summary>Borrowed, immutable RGBA memory.</summary>
    public ReadOnlyMemory<byte> Pixels { get; }
    internal bool Available => Width > 0;
}

/// <summary>Portable source-pixel geometry fallback; the caller retains its mutable sink.</summary>
internal static class GeometryImages {
    internal static void Draw<TSink>(in GeometryImage image, Vector2 min, Vector2 max, ref TSink sink)
        where TSink : IGeometrySink, allows ref struct {
        if (!image.Available || max.X <= min.X || max.Y <= min.Y)
            return;
        ReadOnlySpan<byte> pixels = image.Pixels.Span;
        float sx = (max.X - min.X) / image.Width, sy = (max.Y - min.Y) / image.Height;
        for (int y = 0; y < image.Height; y++) {
            int x = 0;
            while (x < image.Width) {
                int first = x;
                uint value = BinaryPrimitives.ReadUInt32LittleEndian(pixels.Slice(((y * image.Width) + x) * 4, 4));
                while (++x < image.Width && BinaryPrimitives.ReadUInt32LittleEndian(pixels.Slice(((y * image.Width) + x) * 4, 4)) == value) {
                }
                byte alpha = (byte)(value >> 24);
                if (alpha > 0) {
                    int color = (int)(((value & 255) << 16) | (value & 0xff00) | ((value >> 16) & 255));
                    sink.FillRectangle(min.X + (first * sx), min.Y + (y * sy), min.X + (x * sx), min.Y + ((y + 1) * sy), new(color, alpha));
                }
            }
        }
    }
}
