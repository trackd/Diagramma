// Six-row bands and run-length encoding merged from fullscreen's SixelEncoder and
// PSTextMate's VT.Sixel. Copyright (c) 2026 trackd, Andree Renneus. MIT.
using System.Runtime.Intrinsics;

namespace Diagramma.Sixel;

/// <summary>How raster bytes map to sixel color registers.</summary>
internal enum SixelPixels : byte {
    /// <summary>Each byte is a palette index. Zero, and any index outside the palette, is transparent.</summary>
    Indexed,
    /// <summary>Any non-zero byte is ink in palette entry 1; zero is transparent.</summary>
    Mask,
}

/// <summary>
/// DEC sixel encoder for indexed rasters. Writes straight into an <see cref="IBufferWriter{T}"/>
/// and rents its scratch planes, so encoding into a reused writer does not allocate.
/// </summary>
internal static class SixelEncoder {
    internal const string Start = "\u001bP0;1q";
    internal const string StringTerminator = "\u001b\\";
    private const int MaxPalette = 256;

    /// <summary>Encodes to a new string.</summary>
    public static string Encode(ReadOnlySpan<byte> pixels, int width, int height, ReadOnlySpan<SixelColor> palette, SixelPixels mode = SixelPixels.Indexed) {
        TextBufferWriter output = TextBufferWriter.Rent();
        try {
            Encode(output, pixels, width, height, palette, mode);
            return output.ToString();
        }
        finally {
            TextBufferWriter.Return(output);
        }
    }

    /// <summary>Encodes into a <see cref="TextWriter"/>, buffering through a pooled writer.</summary>
    public static void Encode(TextWriter writer, ReadOnlySpan<byte> pixels, int width, int height, ReadOnlySpan<SixelColor> palette, SixelPixels mode = SixelPixels.Indexed) {
        ArgumentNullException.ThrowIfNull(writer);
        if (writer is TextBufferWriter buffer) {
            Encode(buffer, pixels, width, height, palette, mode);
            return;
        }
        TextBufferWriter output = TextBufferWriter.Rent();
        try {
            output.Attach(writer);
            Encode(output, pixels, width, height, palette, mode);
            output.Flush();
        }
        finally {
            TextBufferWriter.Return(output);
        }
    }

    /// <summary>
    /// Encodes one frame. The whole canvas is declared, but only ink is sent: palette index zero
    /// never paints, so the caller owns erasing earlier frames. Registers are defined at their
    /// first painted pixel, so unused palette entries cost nothing.
    /// </summary>
    public static void Encode<TWriter>(TWriter output, ReadOnlySpan<byte> pixels, int width, int height, ReadOnlySpan<SixelColor> palette, SixelPixels mode = SixelPixels.Indexed)
        where TWriter : IBufferWriter<char> {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (pixels.Length != checked(width * height))
            throw new ArgumentException("The pixel buffer does not match width × height.", nameof(pixels));
        if (palette.Length > MaxPalette)
            throw new ArgumentException("A sixel palette cannot exceed 256 entries.", nameof(palette));
        if (mode == SixelPixels.Mask && palette.Length < 2)
            throw new ArgumentException("Mask rasters need an ink color at palette index 1.", nameof(palette));

        int colors = mode == SixelPixels.Mask ? 2 : palette.Length;
        WriteCanvas(output, width, height);
        if (colors < 2) {
            Imaging.Terminal.TerminalText.Write(output, '?');
            Imaging.Terminal.TerminalText.Write(output, StringTerminator);
            return;
        }

        // One six-bit column mask per (color, x). Only planes painted in a band are cleared afterwards.
        int planeLength = checked(width * colors);
        byte[] rented = ArrayPool<byte>.Shared.Rent(planeLength);
        try {
            Span<byte> planes = rented.AsSpan(0, planeLength);
            planes.Clear();
            Span<int> ends = stackalloc int[MaxPalette];
            Span<byte> bandColors = stackalloc byte[MaxPalette];
            Span<bool> defined = stackalloc bool[MaxPalette];
            defined.Clear();
            ends.Clear();
            int emittedBand = 0, selected = -1;
            bool painted = false;
            for (int top = 0; top < height; top += 6) {
                Layout.WorkWatch.Check();
                int bottom = Math.Min(top + 6, height);
                int bandColorCount = 0;
                // Visit each source pixel once, rather than once per palette color.
                for (int y = top; y < bottom; y++) {
                    ReadOnlySpan<byte> row = pixels.Slice(y * width, width);
                    byte bit = (byte)(1 << (y - top));
                    int run;
                    for (int x = 0; x < row.Length; x += run) {
                        int color = row[x];
                        run = x + 1 < row.Length && row[x + 1] == color ? row[x..].IndexOfAnyExcept((byte)color) : 1;
                        if (run < 0)
                            run = row.Length - x;
                        if (color == 0)
                            continue;
                        if (mode == SixelPixels.Mask)
                            color = 1;
                        else if (color >= colors)
                            continue;
                        if (ends[color] == 0)
                            bandColors[bandColorCount++] = (byte)color;
                        if (run == 1)
                            planes[(color * width) + x] |= bit;
                        else
                            Or(planes.Slice((color * width) + x, run), bit);
                        if (x + run > ends[color])
                            ends[color] = x + run;
                    }
                }

                for (int i = 0; i < bandColorCount; i++) {
                    int color = bandColors[i];
                    if (i == 0) {
                        int band = top / 6;
                        if (band > emittedBand) {
                            int count = band - emittedBand;
                            output.GetSpan(count)[..count].Fill('-');
                            output.Advance(count);
                        }
                        emittedBand = band;
                    }
                    else {
                        Imaging.Terminal.TerminalText.Write(output, '$');
                    }
                    painted = true;
                    if (!defined[color]) {
                        WriteColor(output, color, palette[color]);
                        defined[color] = true;
                        selected = color;
                    }
                    else if (selected != color) {
                        Imaging.Terminal.TerminalText.Write(output, '#');
                        Imaging.Terminal.TerminalText.Write(output, color);
                        selected = color;
                    }

                    Span<byte> plane = planes.Slice(color * width, ends[color]);
                    WriteRuns(output, plane);
                    plane.Clear();
                    ends[color] = 0;
                }
            }

            if (!painted)
                Imaging.Terminal.TerminalText.Write(output, '?');
            Imaging.Terminal.TerminalText.Write(output, StringTerminator);
        }
        finally {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    private static void Or(Span<byte> span, byte bit) {
        while (Vector128.IsHardwareAccelerated && span.Length >= Vector128<byte>.Count) {
            (Vector128.Create<byte>(span) | Vector128.Create(bit)).CopyTo(span);
            span = span[Vector128<byte>.Count..];
        }
        foreach (ref byte value in span)
            value |= bit;
    }

    /// <summary>
    /// Writes a plane as runs. A run never takes more characters than it has pixels, so one span holds them all and the
    /// writer is called once per plane: calls through <see cref="IBufferWriter{T}"/> per character are slow under AOT.
    /// </summary>
    private static void WriteRuns<TWriter>(TWriter output, ReadOnlySpan<byte> plane) where TWriter : IBufferWriter<char> {
        Span<char> buffer = output.GetSpan(plane.Length);
        int x = 0, written = 0;
        while (x < plane.Length) {
            byte mask = plane[x];
            int count = x + 1 < plane.Length && plane[x + 1] != mask ? 1 : plane[x..].IndexOfAnyExcept(mask);
            if (count < 0)
                count = plane.Length - x;
            x += count;
            char value = (char)(63 + mask);
            // "!<n><c>" is 2 + digits long, which is shorter than a literal run only past 3.
            if (count > 3) {
                buffer[written++] = '!';
                written += Imaging.Terminal.TerminalText.Digits(buffer[written..], count);
                buffer[written++] = value;
                continue;
            }
            for (; count > 0; count--)
                buffer[written++] = value;
        }
        output.Advance(written);
    }

    private static void WriteCanvas<TWriter>(TWriter output, int width, int height) where TWriter : IBufferWriter<char> {
        Imaging.Terminal.TerminalText.Write(output, Start + "\"1;1;");
        Imaging.Terminal.TerminalText.Write(output, width);
        Imaging.Terminal.TerminalText.Write(output, ';');
        Imaging.Terminal.TerminalText.Write(output, height);
    }

    private static void WriteColor<TWriter>(TWriter output, int register, SixelColor color) where TWriter : IBufferWriter<char> {
        Imaging.Terminal.TerminalText.Write(output, '#');
        Imaging.Terminal.TerminalText.Write(output, register);
        Imaging.Terminal.TerminalText.Write(output, ";2;");
        Imaging.Terminal.TerminalText.Write(output, Percent(color.R));
        Imaging.Terminal.TerminalText.Write(output, ';');
        Imaging.Terminal.TerminalText.Write(output, Percent(color.G));
        Imaging.Terminal.TerminalText.Write(output, ';');
        Imaging.Terminal.TerminalText.Write(output, Percent(color.B));
    }

    /// <summary>Sixel RGB channels are 0–100; round to nearest.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int Percent(byte channel) => ((channel * 100) + 127) / 255;
}
