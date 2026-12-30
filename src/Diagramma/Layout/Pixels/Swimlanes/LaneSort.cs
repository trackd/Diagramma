using System.Buffers;
using System.Runtime.CompilerServices;

namespace Diagramma.Layout.Pixels.Swimlanes;

/// <summary>
/// What Mermaid 13's lane router takes from JavaScript where .NET's own differs: a stable sort that asks its comparison the
/// same questions in the same order (several comparisons treat near values as equal, so the order asked in decides the
/// result), and the rounding of <c>toFixed</c>.
/// </summary>
internal static class LaneSort {
    /// <summary>A shorter list is sorted by insertion; a longer one by merging runs of half this to this.</summary>
    private const int LongestRun = 64;

    /// <summary>
    /// Sorts in place, stably. Under 64 items it is the binary insertion JavaScript's sort does; above, merged runs, which
    /// give the same order for every consistent comparison.
    /// </summary>
    internal static void Sort<T, TOrder>(Span<T> items, TOrder order) where TOrder : struct, IComparer<T>, allows ref struct {
        int count = items.Length, run = count, odd = 0;
        while (run >= LongestRun) {
            odd |= run & 1;
            run >>= 1;
        }
        run += odd;
        if (count < 2)
            return;
        for (int at = 0; at < count; at += run)
            Insert(items[at..Math.Min(at + run, count)], order);
        if (run >= count)
            return;
        T[] scratch = ArrayPool<T>.Shared.Rent(count);
        for (; run < count; run *= 2)
            for (int at = 0; at + run < count; at += 2 * run)
                Merge(items[at..Math.Min(at + (2 * run), count)], run, scratch, order);
        ArrayPool<T>.Shared.Return(scratch, RuntimeHelpers.IsReferenceOrContainsReferences<T>());
    }

    private static void Insert<T, TOrder>(Span<T> items, TOrder order) where TOrder : struct, IComparer<T>, allows ref struct {
        if (items.Length < 2)
            return;
        // The run the list starts with, turned round when it falls.
        int start = 2;
        bool falls = order.Compare(items[1], items[0]) < 0;
        while (start < items.Length && order.Compare(items[start], items[start - 1]) < 0 == falls)
            start++;
        if (falls)
            items[..start].Reverse();
        for (; start < items.Length; start++) {
            T moving = items[start];
            int low = 0, high = start;
            while (low < high) {
                int middle = low + ((high - low) >> 1);
                if (order.Compare(moving, items[middle]) < 0)
                    high = middle;
                else
                    low = middle + 1;
            }
            items[low..start].CopyTo(items[(low + 1)..]);
            items[low] = moving;
        }
    }

    private static void Merge<T, TOrder>(Span<T> items, int middle, Span<T> scratch, TOrder order) where TOrder : struct, IComparer<T>, allows ref struct {
        items[..middle].CopyTo(scratch);
        int left = 0, right = middle, at = 0;
        while (left < middle && right < items.Length)
            items[at++] = order.Compare(items[right], scratch[left]) < 0 ? items[right++] : scratch[left++];
        scratch[left..middle].CopyTo(items[at..]);
    }

    /// <summary>
    /// <paramref name="value"/> in steps of 1 / <paramref name="scale"/>, as <c>toFixed</c> rounds it: the exact value, halves
    /// away from zero. What rounds to zero from below stays apart from zero, as its text does ("-0.0").
    /// </summary>
    internal static long Fixed(double value, double scale) {
        double size = Math.Abs(value), scaled = size * scale;
        // What the product lost: both halves of the value times a small scale are exact.
        double upper = BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(size) & -1L << 27), error = (upper * scale) - scaled + ((size - upper) * scale);
        double whole = Math.Floor(scaled), rest = scaled - whole - 0.5;
        long steps = (long)whole + (rest > 0 || (rest == 0 && error >= 0) ? 1 : 0);
        return value >= 0 ? steps : steps == 0 ? long.MinValue : -steps;
    }
}
