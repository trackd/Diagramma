using System.Buffers.Binary;
using System.IO.Compression;
using System.Runtime.Intrinsics;

namespace Diagramma.Imaging;

/// <summary>How PNG image data is deflated.</summary>
public enum PngCompression : byte {
    /// <summary><c>ZLibStream</c> at the level that is best for drawings. Allocates the compressor's state per image.</summary>
    Optimal,
    /// <summary><c>ZLibStream</c> at <see cref="CompressionLevel.Fastest"/>. Allocates the compressor's state per image.</summary>
    Fastest,
    /// <summary><c>ZLibStream</c> at <see cref="CompressionLevel.SmallestSize"/>. Allocates the compressor's state per image.</summary>
    SmallestSize,
    /// <summary>Stored (uncompressed) deflate blocks written by hand: larger files, zero allocations into a reused writer.</summary>
    Stored,
}

/// <summary>Scanline filtering before deflate.</summary>
public enum PngFilter : byte {
    /// <summary>
    /// A row like the one above is Up, nothing but zeros. Another whose colors are mostly those of the pixel before, as a drawing's are,
    /// stays as it is. The rest get the filter type (None, Sub or Up) with the smallest sum of absolute signed residuals, the libpng heuristic. Indexed rows stay unfiltered, as the PNG specification recommends, and
    /// <see cref="PngCompression.Stored"/> output is never filtered, because filtering cannot shrink stored data.
    /// </summary>
    Adaptive,
    /// <summary>Filter type 0 on every row.</summary>
    Unfiltered,
}

/// <summary>Options for <see cref="PngEncoder"/>. The default is optimal compression with adaptive filters, a transparent background and the 0xd4d4d4 foreground.</summary>
internal readonly record struct PngOptions {
    /// <summary>Deflate strategy.</summary>
    public PngCompression Compression { get; init; }
    /// <summary>Scanline filters for compressed output.</summary>
    public PngFilter Filter { get; init; }
    /// <summary>RGB for indexed palette entries of -1 (the cell raster's "inherit foreground"); null is 0xd4d4d4.</summary>
    public int? Foreground { get; init; }
    /// <summary>Opaque RGB for indexed pixel 0; null keeps index 0 transparent through a tRNS chunk.</summary>
    public int? Background { get; init; }
    /// <summary>The Mermaid source that the file holds; null for none.</summary>
    public string? Source { get; init; }
}

/// <summary>
/// Minimal PNG writer for Diagramma rasters: color type 3 (8-bit indexed with PLTE and tRNS), color type 6
/// (8-bit straight RGBA) and color type 2 (the same without alpha, for an opaque raster). Chunks are IHDR, PLTE, tRNS, iTXt (the source, when asked for), IDAT, IEND; rows of colors get adaptive filters (<see cref="PngFilter"/>), and CRCs
/// come from a hand-rolled table. Not a general codec: no reading, interlacing, other depths or other chunks.
/// </summary>
internal static class PngEncoder {
    private const int DefaultForeground = 0xd4d4d4;
    private const int MaxStoredBlock = 65535;
    private static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Encodes an indexed raster as color type 3 into a new array.</summary>
    public static byte[] Encode(Raster raster, in PngOptions options = default) {
        var output = new ByteBuffer(1024);
        Encode(output, raster, options);
        return output.ToArray();
    }

    /// <summary>Encodes an RGBA raster as color type 6, or as type 2 when it is opaque, into a new array.</summary>
    public static byte[] Encode(RgbaRaster raster, in PngOptions options = default) {
        var output = new ByteBuffer(1024);
        Encode(output, raster, options);
        return output.ToArray();
    }

    /// <summary>
    /// Encodes an indexed raster as color type 3. Index 0 is transparent (or <see cref="PngOptions.Background"/>);
    /// a raster without a palette is a mask whose non-zero pixels are the foreground; indices past the palette are transparent.
    /// </summary>
    public static void Encode(IBufferWriter<byte> output, Raster raster, in PngOptions options = default) {
        ArgumentNullException.ThrowIfNull(raster);
        EncodeIndexed(output, raster.Pixels.Span, raster.Width, raster.Height, raster.Palette.Span, options);
    }

    /// <summary>Encodes an RGBA raster as color type 6, or as type 2 when it is opaque.</summary>
    public static void Encode(IBufferWriter<byte> output, RgbaRaster raster, in PngOptions options = default) {
        ArgumentNullException.ThrowIfNull(raster);
        EncodeRgba(output, raster.Pixels.Span, raster.Width, raster.Height, options, raster.IsOpaque);
    }

    /// <summary>
    /// Encodes straight-alpha RGBA bytes (R, G, B, A per pixel) as color type 6, or without their alpha as type 2 when they are
    /// <paramref name="opaque"/> and compressed: a quarter less to compress.
    /// </summary>
    public static void EncodeRgba(IBufferWriter<byte> output, ReadOnlySpan<byte> rgba, int width, int height, in PngOptions options = default, bool opaque = false) {
        ArgumentNullException.ThrowIfNull(output);
        Check(width, height);
        if (rgba.Length != checked(width * height * 4))
            throw new ArgumentException("The pixel buffer does not match width × height × 4.", nameof(rgba));
        opaque &= options.Compression != PngCompression.Stored;
        WriteHeader(output, width, height, opaque ? (byte)2 : (byte)6);
        if (options.Source is not null)
            PictureSource.WritePng(output, options.Source, options.Compression);
        if (opaque)
            WriteImage(output, new RgbRows(rgba, width), height, width * 3, 3, options.Compression, options.Filter);
        else
            WriteImage(output, new RgbaRows(rgba, width), height, width * 4, 4, options.Compression, options.Filter);
        WriteChunk(output, "IEND"u8, []);
    }

    /// <summary>
    /// Encodes palette indices as color type 3. <paramref name="palette"/> holds RGB values; -1 is the foreground and
    /// index 0 is the background (transparent unless <see cref="PngOptions.Background"/> is set). An empty palette means a mask.
    /// </summary>
    public static void EncodeIndexed(IBufferWriter<byte> output, ReadOnlySpan<byte> pixels, int width, int height, ReadOnlySpan<int> palette, in PngOptions options = default) {
        ArgumentNullException.ThrowIfNull(output);
        Check(width, height);
        if (pixels.Length != checked(width * height))
            throw new ArgumentException("The pixel buffer does not match width × height.", nameof(pixels));
        if (palette.Length > 256)
            throw new ArgumentException("A PNG palette cannot exceed 256 entries.", nameof(palette));
        int foreground = options.Foreground ?? DefaultForeground;
        if ((uint)foreground > 0xffffff || options.Background is < 0 or > 0xffffff)
            throw new ArgumentOutOfRangeException(nameof(options));
        bool mask = palette.IsEmpty;
        int entries = mask ? 2 : Math.Max(palette.Length, 1);
        WriteHeader(output, width, height, 3);

        Span<byte> plte = stackalloc byte[256 * 3];
        for (int i = 0; i < entries; i++) {
            int rgb = i == 0 ? options.Background ?? 0 : Raster.InkOf(palette, i, foreground);
            if ((uint)rgb > 0xffffff)
                throw new ArgumentException("The palette contains an invalid RGB color.", nameof(palette));
            plte[i * 3] = (byte)(rgb >> 16);
            plte[(i * 3) + 1] = unchecked((byte)(rgb >> 8));
            plte[(i * 3) + 2] = unchecked((byte)rgb);
        }
        WriteChunk(output, "PLTE"u8, plte[..(entries * 3)]);
        // tRNS lists alphas from index 0 up to the last non-opaque entry: only index 0 is ever transparent.
        if (options.Background is null)
            WriteChunk(output, "tRNS"u8, [0]);
        if (options.Source is not null)
            PictureSource.WritePng(output, options.Source, options.Compression);
        WriteImage(output, new IndexedRows(pixels, width, mask ? 2 : entries, mask), height, width, 1, options.Compression, options.Filter);
        WriteChunk(output, "IEND"u8, []);
    }

    private static void Check(int width, int height) {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
    }

    private static void WriteHeader(IBufferWriter<byte> output, int width, int height, byte colorType) {
        Signature.CopyTo(output.GetSpan(8));
        output.Advance(8);
        Span<byte> header = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], height);
        header[8] = 8; // bit depth
        header[9] = colorType;
        header[10] = 0; // deflate
        header[11] = 0; // adaptive filtering, per-row filter byte
        header[12] = 0; // no interlace
        WriteChunk(output, "IHDR"u8, header);
    }

    internal static void WriteChunk(IBufferWriter<byte> output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data) {
        Span<byte> span = output.GetSpan(data.Length + 12);
        BinaryPrimitives.WriteInt32BigEndian(span, data.Length);
        type.CopyTo(span[4..]);
        data.CopyTo(span[8..]);
        BinaryPrimitives.WriteUInt32BigEndian(span[(8 + data.Length)..], Checksums.Crc32(span.Slice(4, 4 + data.Length)));
        output.Advance(data.Length + 12);
    }

    private static void WriteImage<TRows>(IBufferWriter<byte> output, TRows rows, int height, int rowBytes, int bytesPerPixel, PngCompression compression, PngFilter filter)
        where TRows : IRowSource, allows ref struct {
        int scanline = rowBytes + 1;
        if (compression == PngCompression.Stored) {
            WriteStored(output, rows, height, rowBytes);
            return;
        }
        int level = compression switch {
            PngCompression.Fastest => 1,
            PngCompression.SmallestSize => 9,
            // The runs of a drawing are 2 % larger at level 4 than at 6, in a third less time; an indexed raster is small already.
            PngCompression.Optimal => bytesPerPixel > 1 ? 4 : 6,
            _ => throw new ArgumentOutOfRangeException(nameof(compression)),
        };
        // Raw current and previous rows plus the filtered scanline; only rows of colors are filtered adaptively.
        bool adaptive = filter == PngFilter.Adaptive && bytesPerPixel > 1;
        // Larger than the 8 KiB that the zlib stream rents meanwhile: the pool keeps one array of a type and size for each thread.
        byte[] rented = ArrayPool<byte>.Shared.Rent(Math.Max((rowBytes * 2) + scanline, 8193));
        try {
            Span<byte> current = rented.AsSpan(0, rowBytes);
            Span<byte> previous = rented.AsSpan(rowBytes, rowBytes);
            Span<byte> line = rented.AsSpan(rowBytes * 2, scanline);
            previous.Clear();
            using (var zlib = new ZLibStream(new IdatStream(output), new ZLibCompressionOptions { CompressionLevel = level }, leaveOpen: false)) {
                for (int y = 0; y < height; y++) {
                    Layout.WorkWatch.Check();
                    rows.Fill(y, current);
                    if (adaptive) {
                        Filters.Apply(Filters.Choose(current, previous, bytesPerPixel), current, previous, bytesPerPixel, line);
                        Span<byte> swap = previous;
                        previous = current;
                        current = swap;
                    }
                    else {
                        line[0] = 0;
                        current.CopyTo(line[1..]);
                    }
                    zlib.Write(line);
                }
            }
        }
        finally {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    /// <summary>One IDAT chunk holding a zlib stream of stored blocks, written in place with running CRC and Adler-32.</summary>
    private static void WriteStored<TRows>(IBufferWriter<byte> output, TRows rows, int height, int rowBytes) where TRows : IRowSource, allows ref struct {
        long total = (long)height * (rowBytes + 1);
        long blocks = Math.Max(1, (total + MaxStoredBlock - 1) / MaxStoredBlock);
        long length = 2 + (blocks * 5) + total + 4;
        if (length > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(height), "Stored PNG data exceeds one IDAT chunk.");
        Span<byte> head = output.GetSpan(10);
        BinaryPrimitives.WriteInt32BigEndian(head, (int)length);
        "IDAT"u8.CopyTo(head[4..]);
        head[8] = 0x78; // deflate, 32K window
        head[9] = 0x01; // no preset dictionary, fastest level; 0x7801 is divisible by 31
        uint crc = Checksums.UpdateCrc(0xFFFFFFFFu, head.Slice(4, 6));
        output.Advance(10);
        uint adler = 1;
        long remaining = total;
        int blockLeft = 0;
        for (int y = 0; y < height; y++) {
            Layout.WorkWatch.Check();
            // The filter byte, then the row, split across block boundaries as needed.
            for (int part = 0; part < 2; part++) {
                int count = part == 0 ? 1 : rowBytes;
                int offset = 0;
                while (offset < count) {
                    if (blockLeft == 0) {
                        blockLeft = (int)Math.Min(remaining, MaxStoredBlock);
                        remaining -= blockLeft;
                        Span<byte> block = output.GetSpan(5);
                        block[0] = (byte)(remaining == 0 ? 1 : 0); // BFINAL, BTYPE 00
                        BinaryPrimitives.WriteUInt16LittleEndian(block[1..], (ushort)blockLeft);
                        BinaryPrimitives.WriteUInt16LittleEndian(block[3..], unchecked((ushort)~blockLeft)); // the ones' complement of its 16 bits
                        crc = Checksums.UpdateCrc(crc, block[..5]);
                        output.Advance(5);
                    }
                    int take = Math.Min(blockLeft, count - offset);
                    Span<byte> data = output.GetSpan(take)[..take];
                    if (part == 0)
                        data[0] = 0;
                    else
                        rows.Fill(y, offset, data);
                    crc = Checksums.UpdateCrc(crc, data);
                    adler = Checksums.UpdateAdler(adler, data);
                    output.Advance(take);
                    offset += take;
                    blockLeft -= take;
                }
            }
        }
        Span<byte> tail = output.GetSpan(8);
        BinaryPrimitives.WriteUInt32BigEndian(tail, adler);
        crc = Checksums.UpdateCrc(crc, tail[..4]);
        BinaryPrimitives.WriteUInt32BigEndian(tail[4..], ~crc);
        output.Advance(8);
    }

    private interface IRowSource {
        void Fill(int y, Span<byte> row);
        void Fill(int y, int offset, Span<byte> part);
    }

    private readonly ref struct RgbaRows(ReadOnlySpan<byte> rgba, int width) : IRowSource {
        private readonly ReadOnlySpan<byte> _rgba = rgba;
        private readonly int _stride = width * 4;
        public void Fill(int y, Span<byte> row) => _rgba.Slice(y * _stride, _stride).CopyTo(row);
        public void Fill(int y, int offset, Span<byte> part) => _rgba.Slice((y * _stride) + offset, part.Length).CopyTo(part);
    }

    /// <summary>The colors of opaque RGBA pixels.</summary>
    private readonly ref struct RgbRows(ReadOnlySpan<byte> rgba, int width) : IRowSource {
        private readonly ReadOnlySpan<byte> _rgba = rgba;
        private readonly int _stride = width * 4;
        public void Fill(int y, Span<byte> row) {
            ReadOnlySpan<byte> pixels = _rgba.Slice(y * _stride, _stride);
            int from = 0, to = 0;
            if (Vector128.IsHardwareAccelerated) {
                // Four pixels at a time; the four bytes left over are written again by the next.
                Vector128<byte> colors = Vector128.Create((byte)0, 1, 2, 4, 5, 6, 8, 9, 10, 12, 13, 14, 255, 255, 255, 255);
                for (; to + 16 <= row.Length; from += 16, to += 12)
                    Vector128.Shuffle(Vector128.Create(pixels.Slice(from, 16)), colors).CopyTo(row[to..]);
            }
            for (; to < row.Length; from += 4, to += 3)
                (row[to], row[to + 1], row[to + 2]) = (pixels[from], pixels[from + 1], pixels[from + 2]);
        }
        // Only stored data is written in parts, and that keeps its alpha.
        public void Fill(int y, int offset, Span<byte> part) => throw new NotSupportedException();
    }

    private readonly ref struct IndexedRows(ReadOnlySpan<byte> pixels, int width, int entries, bool mask) : IRowSource {
        private readonly ReadOnlySpan<byte> _pixels = pixels;
        public void Fill(int y, Span<byte> row) => Fill(y, 0, row);
        public void Fill(int y, int offset, Span<byte> part) {
            ReadOnlySpan<byte> source = _pixels.Slice((y * width) + offset, part.Length);
            for (int i = 0; i < source.Length; i++) {
                byte index = source[i];
                part[i] = mask ? (byte)(index == 0 ? 0 : 1) : index < entries ? index : (byte)0;
            }
        }
    }

    /// <summary>Wraps each write from the compressor in its own IDAT chunk.</summary>
    private sealed class IdatStream(IBufferWriter<byte> output) : WriteOnlyStream {
        public override void Write(ReadOnlySpan<byte> buffer) {
            if (!buffer.IsEmpty)
                WriteChunk(output, "IDAT"u8, buffer);
        }
    }
}
