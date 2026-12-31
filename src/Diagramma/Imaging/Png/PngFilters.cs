using System.Numerics;

namespace Diagramma.Imaging.Png;

/// <summary>
/// PNG filter types 0–2 (None, Sub, Up; ISO 15948 §9) and the minimum-sum-of-absolute-residuals choice between them,
/// vectorized with <see cref="Vector{T}"/>. Average and Paeth are not tried: on flat diagram rows Up or Sub already
/// zeroes almost everything, and scoring all five per byte cost about ten times the deflate time.
/// </summary>
internal static class Filters {
    /// <summary>
    /// Whether at least half the bytes of a row are those of the pixel before. Deflate finds such runs itself, and text drawn on them
    /// again and again, which a filter would make differ from row to row: most drawings are 10 to 25 % smaller unfiltered.
    /// </summary>
    private static bool IsFlat(ReadOnlySpan<byte> row, int bpp) {
        int same = 0, i = bpp, width = Vector<byte>.Count;
        while (Vector.IsHardwareAccelerated && row.Length - i >= width) {
            // A lane counts to 255.
            Vector<byte> counts = Vector<byte>.Zero;
            for (int batch = 0; batch < 255 && row.Length - i >= width; batch++, i += width)
                counts -= Vector.Equals(new Vector<byte>(row[i..]), new Vector<byte>(row[(i - bpp)..]));
            Vector.Widen(counts, out Vector<ushort> low, out Vector<ushort> high);
            same += (int)Total(low + high);
        }
        for (; i < row.Length; i++)
            same += row[i] == row[i - bpp] ? 1 : 0;
        return same * 2 >= row.Length;
    }

    /// <summary>Returns None for a flat row, else None, Sub or Up, whichever leaves the smallest sum of absolute signed residuals.</summary>
    internal static byte Choose(ReadOnlySpan<byte> row, ReadOnlySpan<byte> previous, int bpp) {
        // Repeated rows (backgrounds, vertical strokes) are the common case: Up leaves only zeros.
        if (row.SequenceEqual(previous))
            return 2;
        if (IsFlat(row, bpp))
            return 0;
        long none = 0, sub = 0, up = 0;
        int i = 0;
        for (; i < bpp && i < row.Length; i++) {
            none += Cost(row[i]);
            sub += Cost(row[i]);
            up += Cost(row[i] - previous[i]);
        }
        if (Vector.IsHardwareAccelerated && row.Length - i >= Vector<byte>.Count) {
            int width = Vector<byte>.Count;
            Vector<ushort> noneSum = Vector<ushort>.Zero;
            Vector<ushort> subSum = Vector<ushort>.Zero;
            Vector<ushort> upSum = Vector<ushort>.Zero;
            int batched = 0;
            for (; i + width <= row.Length; i += width) {
                var x = new Vector<byte>(row[i..]);
                var a = new Vector<byte>(row[(i - bpp)..]);
                var b = new Vector<byte>(previous[i..]);
                Accumulate(ref noneSum, x);
                Accumulate(ref subSum, x - a);
                Accumulate(ref upSum, x - b);
                // Each lane gains at most 2 × 128 per step, so flush before a ushort can overflow.
                if (++batched == 255) {
                    none += Total(noneSum);
                    sub += Total(subSum);
                    up += Total(upSum);
                    noneSum = subSum = upSum = Vector<ushort>.Zero;
                    batched = 0;
                }
            }
            none += Total(noneSum);
            sub += Total(subSum);
            up += Total(upSum);
        }
        for (; i < row.Length; i++) {
            none += Cost(row[i]);
            sub += Cost(row[i] - row[i - bpp]);
            up += Cost(row[i] - previous[i]);
        }
        return up <= sub && up <= none ? (byte)2 : sub < none ? (byte)1 : (byte)0;
    }

    /// <summary>Writes the filter byte and the filtered row into <paramref name="line"/> (one byte longer than the row).</summary>
    internal static void Apply(byte type, ReadOnlySpan<byte> row, ReadOnlySpan<byte> previous, int bpp, Span<byte> line) {
        line[0] = type;
        Span<byte> output = line[1..];
        if (type == 0) {
            row.CopyTo(output);
            return;
        }
        int i = 0;
        if (type == 1) {
            for (; i < bpp && i < row.Length; i++)
                output[i] = row[i];
        }
        ReadOnlySpan<byte> reference = type == 1 ? row : previous;
        int offset = type == 1 ? bpp : 0;
        if (Vector.IsHardwareAccelerated) {
            for (; i + Vector<byte>.Count <= row.Length; i += Vector<byte>.Count)
                (new Vector<byte>(row[i..]) - new Vector<byte>(reference[(i - offset)..])).CopyTo(output[i..]);
        }
        for (; i < row.Length; i++)
            output[i] = unchecked((byte)(row[i] - reference[i - offset])); // modulo 256, as the format says
    }

    /// <summary>Adds the magnitudes of residual bytes read as signed (|-128| is 128) into 16-bit lanes.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Accumulate(ref Vector<ushort> sum, Vector<byte> residual) {
        var magnitude = Vector.AsVectorByte(Vector.Abs(Vector.AsVectorSByte(residual)));
        Vector.Widen(magnitude, out Vector<ushort> low, out Vector<ushort> high);
        sum += low + high;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static long Total(Vector<ushort> sum) {
        Vector.Widen(sum, out Vector<uint> low, out Vector<uint> high);
        return Vector.Sum(low + high);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Cost(int residual) => Math.Abs((int)unchecked((sbyte)(byte)residual)); // a residual is modulo 256
}
