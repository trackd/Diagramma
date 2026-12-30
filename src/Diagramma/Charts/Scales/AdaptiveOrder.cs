using System.Numerics;

namespace Diagramma.Charts.Scales;

/// <summary>
/// Sorts indexes by a key each of them points to, for lists that are sorted again and again and are mostly in order already: an
/// insertion, which a list in order passes once, and a merge from where the insertion has moved more than a few times the list's
/// length. Both give the one stable order.
/// </summary>
internal static class AdaptiveOrder {
    /// <summary>An insertion may move this many entries for each one of the list before the merge takes over.</summary>
    private const int Moves = 8;

    /// <summary>
    /// Sorts <paramref name="items"/> by <paramref name="keys"/>, at each item or, when <paramref name="map"/> has entries, at the item's
    /// entry in it. Equal keys keep their order, or go by the item itself with <paramref name="byItem"/>. <paramref name="spare"/> is
    /// kept between calls for the merge, and made when first needed.
    /// </summary>
    /// <returns>The entries looked at.</returns>
    internal static long Sort<T>(Span<int> items, ReadOnlySpan<T> keys, ReadOnlySpan<int> map, bool byItem, ref int[]? spare) where T : struct, INumber<T> {
        long steps = items.Length, most = (long)items.Length * Moves;
        for (int k = 1; k < items.Length; k++) {
            int item = items[k], at = k;
            T key = Key(item, keys, map);
            for (; at > 0 && Before(key, item, Key(items[at - 1], keys, map), items[at - 1], byItem); at--)
                items[at] = items[at - 1];
            items[at] = item;
            steps += k - at;
            if (steps > most)
                return steps + Merge(items, keys, map, byItem, ref spare);
        }
        return steps;
    }

    private static long Merge<T>(Span<int> items, ReadOnlySpan<T> keys, ReadOnlySpan<int> map, bool byItem, ref int[]? spare) where T : struct, INumber<T> {
        if (spare is null || spare.Length < items.Length)
            spare = new int[Math.Max(items.Length, map.Length)];
        Span<int> from = items, to = spare.AsSpan(0, items.Length);
        long steps = 0;
        for (int run = 1; run < items.Length; run *= 2) {
            for (int start = 0; start < items.Length; start += 2 * run) {
                int a = start, middle = Math.Min(start + run, items.Length), b = middle, end = Math.Min(start + (2 * run), items.Length);
                for (int k = start; k < end; k++)
                    to[k] = b < end && (a == middle || Before(Key(from[b], keys, map), from[b], Key(from[a], keys, map), from[a], byItem)) ? from[b++] : from[a++];
            }
            steps += items.Length;
            Span<int> sorted = to;
            to = from;
            from = sorted;
        }
        if (from != items)
            from.CopyTo(items);
        return steps;
    }

    private static T Key<T>(int item, ReadOnlySpan<T> keys, ReadOnlySpan<int> map) => keys[map.IsEmpty ? item : map[item]];

    private static bool Before<T>(T key, int item, T otherKey, int other, bool byItem) where T : struct, INumber<T> =>
        key < otherKey || (byItem && key == otherKey && item < other);
}
