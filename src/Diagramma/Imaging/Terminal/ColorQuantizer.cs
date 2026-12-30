using System.Runtime.InteropServices;

namespace Diagramma.Imaging.Terminal;

/// <summary>
/// Reduces an <see cref="RgbaRaster"/> to an indexed <see cref="Raster"/> (index 0 transparent, at most 255 colors)
/// for sixel and indexed PNG. Exact when the image has 255 or fewer distinct colors, which covers flat diagrams;
/// otherwise a popularity palette over a 4-bit-per-channel histogram with nearest-color mapping. All scratch,
/// including the returned raster, is owned and reused: quantizing again allocates nothing.
/// </summary>
internal sealed class ColorQuantizer {
    private const int TableSize = 1024;
    private const int Bins = 4096;
    private readonly Raster _output = new();
    private readonly int[] _keys = new int[TableSize];
    private readonly byte[] _values = new byte[TableSize];
    private int[]? _counts;
    private long[]? _sums;
    private byte[]? _binMap;
    private int[]? _order;
    private int[]? _orderKeys;

    /// <summary>
    /// Quantizes <paramref name="source"/>. With <paramref name="matte"/> set (the opaque RGB the image will sit on),
    /// partly transparent pixels are composited onto it and only fully transparent ones stay transparent; with -1,
    /// alpha below 128 is transparent and the rest is opaque. The result is this quantizer's raster, overwritten next call.
    /// </summary>
    public Raster Quantize(RgbaRaster source, int matte = -1) {
        Layout.WorkWatch.Check();
        ArgumentNullException.ThrowIfNull(source);
        if (matte is < -1 or > 0xffffff)
            throw new ArgumentOutOfRangeException(nameof(matte));
        int width = source.Width, height = source.Height;
        ReadOnlySpan<uint> pixels = MemoryMarshal.Cast<byte, uint>(source.Pixels.Span);
        byte[] indices = _output.Reset(width, height);
        if (pixels.IsEmpty) {
            _output.ResetPalette(1)[0] = -1;
            return _output;
        }
        if (!Exact(pixels, indices, matte))
            Popular(pixels, indices, matte);
        return _output;
    }

    /// <summary>The image with its own colors, or null when it has more than 255.</summary>
    internal Raster? QuantizeExactly(RgbaRaster source, int matte) {
        byte[] indices = _output.Reset(source.Width, source.Height);
        return Exact(MemoryMarshal.Cast<byte, uint>(source.Pixels.Span), indices, matte) ? _output : null;
    }

    private int[]? _keptPalette;
    private byte[]? _kept;
    private int _keptCount;

    /// <summary>
    /// Starts a palette that is kept for pieces of the image (<see cref="QuantizePiece"/>), and returns the image in it.
    /// </summary>
    internal Raster QuantizeKeeping(RgbaRaster source, int matte) {
        byte[] indices = _output.Reset(source.Width, source.Height);
        Popular(MemoryMarshal.Cast<byte, uint>(source.Pixels.Span), indices, matte);
        ReadOnlySpan<int> palette = _output.Palette.Span;
        palette.CopyTo(_keptPalette ??= new int[256]);
        _keptCount = palette.Length;
        _kept ??= new byte[Bins];
        for (int bin = 0; bin < Bins; bin++)
            _kept[bin] = _counts![bin] == 0 ? (byte)0 : _binMap![bin];
        return _output;
    }

    /// <summary>
    /// A piece in the palette that was kept. A color always becomes the same one, so pieces do not show where they meet; ones
    /// that are new get an entry of their own while there are any, and then the nearest.
    /// </summary>
    internal Raster QuantizePiece(RgbaRaster source, int matte) {
        ReadOnlySpan<uint> pixels = MemoryMarshal.Cast<byte, uint>(source.Pixels.Span);
        byte[] indices = _output.Reset(source.Width, source.Height);
        Span<byte> kept = _kept!;
        Count(pixels, matte);
        for (int bin = 0; bin < Bins; bin++) {
            if (_counts![bin] == 0 || kept[bin] != 0)
                continue;
            if (_keptCount < 256) {
                _keptPalette![_keptCount] = Average(bin);
                kept[bin] = (byte)_keptCount++;
            }
            else {
                kept[bin] = Nearest(_keptPalette.AsSpan(0, _keptCount), Average(bin));
            }
        }
        Map(pixels, indices, kept, matte);
        _keptPalette.AsSpan(0, _keptCount).CopyTo(_output.ResetPalette(_keptCount));
        return _output;
    }

    /// <summary>Opaque RGB for a pixel, or -1 when it is transparent.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Resolve(uint packed, int matte) {
        if (!BitConverter.IsLittleEndian)
            packed = System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(packed);
        int alpha = (int)(packed >> 24);
        int r = (int)(packed & 0xff), g = (int)((packed >> 8) & 0xff), b = (int)((packed >> 16) & 0xff);
        if (alpha == 255)
            return (r << 16) | (g << 8) | b;
        if (alpha == 0 || (matte < 0 && alpha < 128))
            return -1;
        if (matte < 0)
            return (r << 16) | (g << 8) | b;
        int rest = 255 - alpha;
        r = ((r * alpha) + (((matte >> 16) & 0xff) * rest) + 127) / 255;
        g = ((g * alpha) + (((matte >> 8) & 0xff) * rest) + 127) / 255;
        b = ((b * alpha) + ((matte & 0xff) * rest) + 127) / 255;
        return (r << 16) | (g << 8) | b;
    }

    private bool Exact(ReadOnlySpan<uint> pixels, byte[] indices, int matte) {
        Span<int> keys = _keys;
        Span<byte> values = _values;
        keys.Clear();
        Span<int> palette = stackalloc int[256];
        palette[0] = -1;
        int count = 1;
        uint previous = 0;
        byte previousIndex = 0;
        bool hasPrevious = false;
        for (int i = 0; i < pixels.Length; i++) {
            uint packed = pixels[i];
            if (hasPrevious && packed == previous) {
                indices[i] = previousIndex;
                continue;
            }
            int rgb = Resolve(packed, matte);
            byte index = 0;
            if (rgb >= 0) {
                int key = rgb + 1;
                int slot = (int)(unchecked((uint)(key * -1640531535)) >> 22); // a hash wraps by design
                while (keys[slot] != 0 && keys[slot] != key)
                    slot = (slot + 1) & (TableSize - 1);
                if (keys[slot] == 0) {
                    if (count == 256)
                        return false;
                    keys[slot] = key;
                    values[slot] = (byte)count;
                    palette[count++] = rgb;
                }
                index = values[slot];
            }
            int run = Run(pixels, i);
            indices.AsSpan(i, run).Fill(index);
            i += run - 1;
            previous = packed;
            previousIndex = index;
            hasPrevious = true;
        }
        palette[..count].CopyTo(_output.ResetPalette(count));
        return true;
    }

    /// <summary>Whether a pixel that was painted no longer is.</summary>
    internal static bool Uncovers(ReadOnlySpan<uint> before, ReadOnlySpan<uint> now, int matte) {
        for (int i = 0; i < now.Length; i++) {
            if (before[i] != now[i] && Resolve(now[i], matte) < 0 && Resolve(before[i], matte) >= 0)
                return true;
        }
        return false;
    }

    private void Count(ReadOnlySpan<uint> pixels, int matte) {
        Span<int> counts = _counts ??= new int[Bins];
        Span<long> sums = _sums ??= new long[Bins * 3];
        counts.Clear();
        sums.Clear();
        for (int i = 0; i < pixels.Length; i++) {
            int run = Run(pixels, i);
            int rgb = Resolve(pixels[i], matte);
            i += run - 1;
            if (rgb < 0)
                continue;
            int bin = Bin(rgb);
            counts[bin] += run;
            sums[bin * 3] += ((rgb >> 16) & 0xff) * (long)run;
            sums[(bin * 3) + 1] += ((rgb >> 8) & 0xff) * (long)run;
            sums[(bin * 3) + 2] += (rgb & 0xff) * (long)run;
        }
    }

    private void Popular(ReadOnlySpan<uint> pixels, byte[] indices, int matte) {
        Count(pixels, matte);
        Span<int> counts = _counts;
        Span<byte> binMap = _binMap ??= new byte[Bins];
        Span<int> order = _order ??= new int[Bins];
        Span<int> orderKeys = _orderKeys ??= new int[Bins];
        int occupied = 0;
        for (int bin = 0; bin < Bins; bin++) {
            if (counts[bin] == 0)
                continue;
            order[occupied] = bin;
            orderKeys[occupied++] = -counts[bin];
        }
        orderKeys[..occupied].Sort(order[..occupied]);
        int colors = Math.Min(occupied, 255);
        Span<int> palette = _output.ResetPalette(colors + 1);
        palette[0] = -1;
        for (int i = 0; i < colors; i++)
            palette[i + 1] = Average(order[i]);
        for (int i = 0; i < occupied; i++) {
            int bin = order[i];
            binMap[bin] = i < colors ? (byte)(i + 1) : Nearest(palette, Average(bin));
        }
        Map(pixels, indices, binMap, matte);
    }

    private static void Map(ReadOnlySpan<uint> pixels, Span<byte> indices, ReadOnlySpan<byte> binMap, int matte) {
        for (int i = 0; i < pixels.Length; i++) {
            int run = Run(pixels, i);
            int rgb = Resolve(pixels[i], matte);
            byte mapped = rgb < 0 ? (byte)0 : binMap[Bin(rgb)];
            indices.Slice(i, run).Fill(mapped);
            i += run - 1;
        }
    }

    /// <summary>How many equal pixels start at <paramref name="i"/>.</summary>
    private static int Run(ReadOnlySpan<uint> pixels, int i) {
        int run = i + 1 < pixels.Length && pixels[i + 1] == pixels[i] ? pixels[i..].IndexOfAnyExcept(pixels[i]) : 1;
        return run < 0 ? pixels.Length - i : run;
    }

    private int Average(int bin) {
        int[] counts = _counts!;
        long[] sums = _sums!;
        long n = counts[bin];
        return (int)(((sums[bin * 3] + (n / 2)) / n) << 16 | ((sums[(bin * 3) + 1] + (n / 2)) / n) << 8 | ((sums[(bin * 3) + 2] + (n / 2)) / n));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Bin(int rgb) => ((rgb >> 12) & 0xf00) | ((rgb >> 8) & 0xf0) | ((rgb >> 4) & 0xf);

    private static byte Nearest(ReadOnlySpan<int> palette, int rgb) {
        int best = 1, bestDistance = int.MaxValue;
        for (int i = 1; i < palette.Length; i++) {
            int dr = ((palette[i] >> 16) & 0xff) - ((rgb >> 16) & 0xff);
            int dg = ((palette[i] >> 8) & 0xff) - ((rgb >> 8) & 0xff);
            int db = (palette[i] & 0xff) - (rgb & 0xff);
            int distance = (dr * dr * 2) + (dg * dg * 4) + (db * db * 3);
            if (distance < bestDistance) {
                bestDistance = distance;
                best = i;
            }
        }
        return (byte)best;
    }
}
