using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace Diagramma.Rendering;

/// <summary>
/// Owned straight-alpha RGBA pixels (bytes R, G, B, A per pixel, rows top to bottom). Reusable as a
/// <see cref="TextScene.Rasterize(RgbaRaster, RasterOptions?)"/> target: once it has grown to the largest
/// size drawn, repeated calls allocate nothing.
/// </summary>
public sealed class RgbaRaster {
    private byte[] _pixels = [];
    private float[] _coverage = [];
    private Raster? _cells;

    /// <summary>Creates an empty raster.</summary>
    public RgbaRaster() {
    }

    /// <summary>Width in pixels.</summary>
    public int Width { get; private set; }
    /// <summary>Height in pixels.</summary>
    public int Height { get; private set; }
    /// <summary>Width × Height × 4 bytes in R, G, B, A order. Views taken earlier are overwritten by the next rasterize.</summary>
    public ReadOnlyMemory<byte> Pixels => _pixels.AsMemory(0, Width * Height * 4);
    /// <summary>True when every pixel has alpha 255 (an opaque background was drawn).</summary>
    public bool IsOpaque { get; private set; }

    /// <summary>Copies an indexed raster into this one; index 0 is <paramref name="background"/> (-1 transparent), -1 entries are <paramref name="foreground"/>.</summary>
    internal void CopyFrom(Raster source, int foreground = 0xd4d4d4, int background = -1) {
        ArgumentNullException.ThrowIfNull(source);
        Expand(source, 1, foreground, background);
    }

    internal Raster CellScratch => _cells ??= new Raster();

    internal Span<byte> Reset(int width, int height, int background) {
        int length = checked(width * height * 4);
        if (_pixels.Length < length)
            _pixels = new byte[length];
        if (_coverage.Length < width + 2)
            _coverage = new float[width + 2];
        Width = width;
        Height = height;
        Span<byte> pixels = _pixels.AsSpan(0, length);
        if (background < 0) {
            pixels.Clear();
            IsOpaque = false;
        }
        else {
            MemoryMarshal.Cast<byte, uint>(pixels).Fill(Pack(background));
            IsOpaque = true;
        }
        return pixels;
    }

    internal Span<float> Coverage => _coverage;
    internal Span<byte> PixelSpan => _pixels.AsSpan(0, Width * Height * 4);

    /// <summary>Expands an indexed raster, repeating each pixel <paramref name="scale"/> times in both directions.</summary>
    internal void Expand(Raster source, int scale, int foreground, int background) {
        int width = checked(source.Width * scale);
        int height = checked(source.Height * scale);
        Span<byte> pixels = Reset(width, height, background);
        ReadOnlySpan<int> palette = source.Palette.Span;
        Span<uint> lookup = stackalloc uint[256];
        lookup[0] = background < 0 ? 0 : Pack(background);
        for (int i = 1; i < 256; i++)
            lookup[i] = palette.IsEmpty || i < palette.Length ? Pack(Raster.InkOf(palette, i, foreground)) : lookup[0];
        Span<uint> target = MemoryMarshal.Cast<byte, uint>(pixels);
        ReadOnlySpan<byte> indices = source.Pixels.Span;
        for (int y = 0; y < source.Height; y++) {
            ReadOnlySpan<byte> row = indices.Slice(y * source.Width, source.Width);
            Span<uint> line = target.Slice(y * scale * width, width);
            for (int x = 0; x < row.Length; x++) {
                if (row[x] == 0)
                    continue;
                if (scale == 1)
                    line[x] = lookup[row[x]];
                else
                    line.Slice(x * scale, scale).Fill(lookup[row[x]]);
            }
            for (int repeat = 1; repeat < scale; repeat++)
                line.CopyTo(target.Slice(((y * scale) + repeat) * width, width));
        }
    }

    /// <summary>Packs RGB as an opaque RGBA pixel in memory order.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static uint Pack(int rgb) {
        uint packed = (uint)((rgb >> 16) & 0xff) | (uint)(rgb & 0xff00) | (uint)((rgb & 0xff) << 16) | 0xff000000u;
        return BitConverter.IsLittleEndian ? packed : BinaryPrimitives.ReverseEndianness(packed);
    }
}
