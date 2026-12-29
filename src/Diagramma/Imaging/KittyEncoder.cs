using System.IO.Compression;

namespace Diagramma.Imaging;

/// <summary>What a kitty delete command (<c>a=d</c>) asks for besides removing the placements.</summary>
[Flags]
public enum KittyDeleteOptions : byte {
    /// <summary>Keep the image data (<c>d=i</c>) and let the terminal reply.</summary>
    None = 0,
    /// <summary>Also free the image data (<c>d=I</c> rather than <c>d=i</c>).</summary>
    FreeData = 1,
    /// <summary>Suppress the terminal's reply (<c>q=2</c>).</summary>
    Quiet = 2,
}

/// <summary>Pixel format sent to a kitty-protocol terminal.</summary>
public enum KittyFormat : byte {
    /// <summary><c>f=32</c>: four bytes per pixel, R, G, B, A.</summary>
    Rgba,
    /// <summary><c>f=24</c>: three bytes per pixel; alpha is dropped. Smaller, for opaque images.</summary>
    Rgb,
}

/// <summary>
/// Options for one kitty graphics transmit-and-display command (<c>a=T</c>). Zero ids and sizes are omitted.
/// The default sends RGBA, uncompressed, in quiet mode.
/// </summary>
public readonly record struct KittyOptions {
    /// <summary>Image id (<c>i=</c>); 0 omits it. Keep ids stable to replace or delete an image later.</summary>
    public uint ImageId { get; init; }
    /// <summary>Placement id (<c>p=</c>); 0 omits it.</summary>
    public uint PlacementId { get; init; }
    /// <summary>Columns to scale the image into (<c>c=</c>); 0 omits it.</summary>
    public int Columns { get; init; }
    /// <summary>Rows to scale the image into (<c>r=</c>); 0 omits it.</summary>
    public int Rows { get; init; }
    /// <summary>Z-index (<c>z=</c>); 0 omits it. Negative values put the image under the terminal's text, which suits host-drawn labels.</summary>
    public int ZIndex { get; init; }
    /// <summary>Pixel format (<c>f=</c>).</summary>
    public KittyFormat Format { get; init; }
    /// <summary>Deflate the pixels (<c>o=z</c>). Allocates the compressor's state per image.</summary>
    public bool Compress { get; init; }
    /// <summary>Let the terminal answer with OK or error replies; by default <c>q=2</c> silences them.</summary>
    public bool Responses { get; init; }
    /// <summary>Leave the cursor where it was (<c>C=1</c>) instead of moving it past the image.</summary>
    public bool KeepCursor { get; init; }
}

/// <summary>
/// Kitty graphics protocol commands for an image that <see cref="ImageRenderer"/> has written under a <see cref="KittyOptions.ImageId"/>:
/// <see cref="Place(IBufferWriter{char}, in KittyOptions)"/> shows it again (moved or resized) without resending pixels, and
/// <see cref="Delete(IBufferWriter{char}, uint, uint, KittyDeleteOptions)"/> removes it.
/// </summary>
public static class KittyEncoder {
    // Pixels go as base64 in chunks of at most 4096 characters (m=1 … m=0). Uncompressed encoding into a reused writer allocates
    // nothing. Transmit stores an image by id without showing it. Frame editing is not implemented.

    /// <summary>Base64 characters per chunk; the protocol's maximum.</summary>
    internal const int ChunkSize = 4096;
    private const int RawChunk = ChunkSize / 4 * 3;
    private const string Start = "\u001b_G";
    private const string End = "\u001b\\";

    /// <summary>Encodes a transmit-and-display command to a new string.</summary>
    internal static string Encode(RgbaRaster raster, in KittyOptions options = default) {
        TextBufferWriter output = TextBufferWriter.Rent();
        try {
            Write(output, raster, options);
            return output.ToString();
        }
        finally {
            TextBufferWriter.Return(output);
        }
    }

    /// <summary>Writes a transmit-and-display command for an RGBA raster.</summary>
    internal static void Write(IBufferWriter<char> output, RgbaRaster raster, in KittyOptions options = default) {
        ArgumentNullException.ThrowIfNull(raster);
        Write(output, raster.Pixels.Span, raster.Width, raster.Height, options);
    }

    /// <summary>Writes a transmit-and-display command for straight RGBA bytes (R, G, B, A per pixel).</summary>
    internal static void Write(IBufferWriter<char> output, ReadOnlySpan<byte> rgba, int width, int height, in KittyOptions options = default) =>
        WriteImage(output, rgba, width, height, options, transmitOnly: false);

    /// <summary>
    /// Writes a transmit-only command (<c>a=t</c>): the terminal stores the image under <see cref="KittyOptions.ImageId"/>
    /// (required) and shows nothing. Placement fields are ignored; show it with <see cref="Place(IBufferWriter{char}, in KittyOptions)"/>.
    /// </summary>
    internal static void Transmit(IBufferWriter<char> output, ReadOnlySpan<byte> rgba, int width, int height, in KittyOptions options) {
        ArgumentOutOfRangeException.ThrowIfZero(options.ImageId, nameof(options));
        WriteImage(output, rgba, width, height, options, transmitOnly: true);
    }

    /// <summary>Writes a transmit-only command for an RGBA raster.</summary>
    internal static void Transmit(IBufferWriter<char> output, RgbaRaster raster, in KittyOptions options) {
        ArgumentNullException.ThrowIfNull(raster);
        Transmit(output, raster.Pixels.Span, raster.Width, raster.Height, options);
    }

    /// <summary>
    /// Writes a placement command (<c>a=p</c>) for an image already transmitted under <see cref="KittyOptions.ImageId"/>
    /// (required), at the cursor. Uses the placement id, cells, z-index, keep-cursor and quiet fields; a placement id that
    /// already exists on that image is moved. Pixel format and compression fields are ignored.
    /// </summary>
    public static void Place(IBufferWriter<char> output, in KittyOptions options) {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentOutOfRangeException.ThrowIfZero(options.ImageId, nameof(options));
        if (options.Columns < 0 || options.Rows < 0)
            throw new ArgumentOutOfRangeException(nameof(options));
        TerminalText.Write(output, Start + "a=p");
        Key(output, "i", options.ImageId);
        WritePlacement(output, options);
        if (!options.Responses)
            TerminalText.Write(output, ",q=2");
        TerminalText.Write(output, End);
    }

    /// <summary>Returns the placement command as a string.</summary>
    public static string Place(in KittyOptions options) {
        TextBufferWriter output = TextBufferWriter.Rent();
        try {
            Place(output, options);
            return output.ToString();
        }
        finally {
            TextBufferWriter.Return(output);
        }
    }

    private static void WritePlacement(IBufferWriter<char> output, in KittyOptions options) {
        if (options.PlacementId != 0)
            Key(output, "p", options.PlacementId);
        if (options.Columns != 0)
            Key(output, "c", (uint)options.Columns);
        if (options.Rows != 0)
            Key(output, "r", (uint)options.Rows);
        if (options.ZIndex != 0) {
            TerminalText.Write(output, ",z=");
            TerminalText.Write(output, options.ZIndex);
        }
        if (options.KeepCursor)
            TerminalText.Write(output, ",C=1");
    }

    private static void WriteImage(IBufferWriter<char> output, ReadOnlySpan<byte> rgba, int width, int height, in KittyOptions options, bool transmitOnly) {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (rgba.Length != checked(width * height * 4))
            throw new ArgumentException("The pixel buffer does not match width × height × 4.", nameof(rgba));
        if (options.Columns < 0 || options.Rows < 0)
            throw new ArgumentOutOfRangeException(nameof(options));
        if (options.Format > KittyFormat.Rgb)
            throw new ArgumentOutOfRangeException(nameof(options));

        var chunks = new Chunker(output, options, width, height, transmitOnly);
        if (!options.Compress) {
            WritePixels(rgba, options.Format, ref chunks, null);
        }
        else {
            var compressed = new ByteBuffer(Math.Max(1024, rgba.Length / 8));
            using (var zlib = new ZLibStream(new BufferWriterStream(compressed), CompressionLevel.Fastest))
                WritePixels(rgba, options.Format, ref chunks, zlib);
            chunks.Write(compressed.Span);
        }
        chunks.Finish();
    }

    /// <summary>Sends the pixels on in the format asked for: to the compressor when there is one, else straight to the chunks.</summary>
    private static void WritePixels(ReadOnlySpan<byte> rgba, KittyFormat format, ref Chunker chunks, ZLibStream? zlib) {
        if (format == KittyFormat.Rgba) {
            Send(rgba, ref chunks, zlib);
            return;
        }
        WriteRgb(rgba, stackalloc byte[RawChunk], ref chunks, zlib);
    }

    private static void WriteRgb(ReadOnlySpan<byte> rgba, scoped Span<byte> rgb, ref Chunker chunks, ZLibStream? zlib) {
        for (int offset = 0; offset < rgba.Length;) {
            int pixels = Math.Min(RawChunk / 3, (rgba.Length - offset) / 4);
            ToRgb(rgba.Slice(offset, pixels * 4), rgb);
            Send(rgb[..(pixels * 3)], ref chunks, zlib);
            offset += pixels * 4;
        }
    }

    private static void Send(scoped ReadOnlySpan<byte> bytes, ref Chunker chunks, ZLibStream? zlib) {
        if (zlib is null)
            chunks.Write(bytes);
        else
            zlib.Write(bytes);
    }

    /// <summary>Writes <c>a=d</c> for an image id, and optionally one placement; <paramref name="options"/> defaults to freeing the data quietly.</summary>
    public static void Delete(IBufferWriter<char> output, uint imageId, uint placementId = 0, KittyDeleteOptions options = KittyDeleteOptions.FreeData | KittyDeleteOptions.Quiet) {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentOutOfRangeException.ThrowIfZero(imageId);
        TerminalText.Write(output, Start + "a=d,d=");
        TerminalText.Write(output, (options & KittyDeleteOptions.FreeData) != 0 ? "I" : "i");
        Key(output, "i", imageId);
        if (placementId != 0)
            Key(output, "p", placementId);
        if ((options & KittyDeleteOptions.Quiet) != 0)
            TerminalText.Write(output, ",q=2");
        TerminalText.Write(output, End);
    }

    /// <summary>Returns the delete command as a string.</summary>
    public static string Delete(uint imageId, uint placementId = 0, KittyDeleteOptions options = KittyDeleteOptions.FreeData | KittyDeleteOptions.Quiet) {
        TextBufferWriter output = TextBufferWriter.Rent();
        try {
            Delete(output, imageId, placementId, options);
            return output.ToString();
        }
        finally {
            TextBufferWriter.Return(output);
        }
    }

    private static void ToRgb(ReadOnlySpan<byte> rgba, Span<byte> rgb) {
        for (int source = 0, target = 0; source < rgba.Length; source += 4, target += 3) {
            rgb[target] = rgba[source];
            rgb[target + 1] = rgba[source + 1];
            rgb[target + 2] = rgba[source + 2];
        }
    }

    /// <summary>Buffers raw bytes into 3072-byte groups so every chunk but the last is exactly 4096 base64 characters.</summary>
    private ref struct Chunker {
        private readonly IBufferWriter<char> _output;
        private readonly KittyOptions _options;
        private readonly int _width;
        private readonly int _height;
        private Span<byte> _pending;
        private int _count;
        private bool _started;
        private readonly bool _transmitOnly;
        private readonly byte[] _rented;

        internal Chunker(IBufferWriter<char> output, in KittyOptions options, int width, int height, bool transmitOnly) {
            _transmitOnly = transmitOnly;
            _output = output;
            _options = options;
            _width = width;
            _height = height;
            _rented = ArrayPool<byte>.Shared.Rent(RawChunk);
            _pending = _rented.AsSpan(0, RawChunk);
        }

        internal void Write(scoped ReadOnlySpan<byte> data) {
            while (!data.IsEmpty) {
                if (_count == RawChunk) {
                    Emit(more: true);
                }
                int take = Math.Min(RawChunk - _count, data.Length);
                data[..take].CopyTo(_pending[_count..]);
                _count += take;
                data = data[take..];
            }
        }

        internal void Finish() {
            Emit(more: false);
            ArrayPool<byte>.Shared.Return(_rented);
        }

        private void Emit(bool more) {
            TerminalText.Write(_output, Start);
            if (!_started) {
                TerminalText.Write(_output, _transmitOnly ? "a=t,f=" : "a=T,f=");
                TerminalText.Write(_output, _options.Format == KittyFormat.Rgba ? "32" : "24");
                Key(_output, "s", (uint)_width);
                Key(_output, "v", (uint)_height);
                if (_options.Compress)
                    TerminalText.Write(_output, ",o=z");
                if (_options.ImageId != 0)
                    Key(_output, "i", _options.ImageId);
                if (!_transmitOnly)
                    WritePlacement(_output, _options);
                if (!_options.Responses)
                    TerminalText.Write(_output, ",q=2");
                if (more)
                    TerminalText.Write(_output, ",m=1");
                _started = true;
            }
            else {
                // Continuation chunks carry only m (and q).
                TerminalText.Write(_output, more ? "m=1" : "m=0");
                if (!_options.Responses)
                    TerminalText.Write(_output, ",q=2");
            }
            TerminalText.Write(_output, ";");
            TerminalText.Base64(_output, _pending[.._count]);
            TerminalText.Write(_output, End);
            _count = 0;
        }
    }

    private static void Key(IBufferWriter<char> output, string key, uint value) {
        TerminalText.Write(output, ',');
        TerminalText.Write(output, key);
        TerminalText.Write(output, '=');
        TerminalText.Write(output, value);
    }
}
