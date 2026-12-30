namespace Diagramma.Charts.Content;

/// <summary>
/// d3-hierarchy's treemap as Mermaid 13 ports it (packages/diagram-treemap/src/layout/tiles.ts; ISC, see LICENSE.ThirdParty.txt),
/// for the drawing in pixels and the one in text: siblings largest first, tiled by <c>treemapSquarify</c> with ratio φ.
/// </summary>
internal static class TreemapTiling {
    private static readonly double GoldenRatio = (1 + Math.Sqrt(5)) / 2;

    /// <summary>The largest power of two a run's weight is tiled at as it is (layout/metrics.ts <c>MAX_TILE_WEIGHT</c>).</summary>
    private const int MostWeight = 500;

    /// <summary>A rectangle by its edges.</summary>
    internal readonly record struct Cell(double X0, double Y0, double X1, double Y1) {
        /// <summary>d3's paddings: so much off each side; a cell too small for it shrinks to its middle.</summary>
        internal Cell Inset(double left, double top, double right, double bottom) {
            double x0 = X0 + left, y0 = Y0 + top, x1 = X1 - right, y1 = Y1 - bottom;
            if (x1 < x0)
                x0 = x1 = (x0 + x1) / 2;
            if (y1 < y0)
                y0 = y1 = (y0 + y1) / 2;
            return new(x0, y0, x1, y1);
        }

        internal Cell Inset(double sides) => Inset(sides, sides, sides, sides);
    }

    /// <summary>
    /// d3's `sort((a, b) => b.value - a.value)`: every run of siblings largest first, equal ones in their order. Relinks
    /// <paramref name="next"/> and <paramref name="first"/>; returns the new first root.
    /// </summary>
    internal static int Sort(int root, int[] first, int[] next, double[] totals) {
        int[] order = ArrayPool<int>.Shared.Rent(next.Length);
        try {
            root = Run(root);
            for (int i = 0; i < first.Length; i++) {
                if (first[i] >= 0)
                    first[i] = Run(first[i]);
            }
        }
        finally {
            ArrayPool<int>.Shared.Return(order);
        }
        return root;

        int Run(int head) {
            int count = 0;
            for (int item = head; item >= 0; item = next[item])
                order[count++] = item;
            if (count < 2)
                return head;
            Span<int> run = order.AsSpan(0, count);
            run.Sort(new LargestFirst(totals));
            for (int i = 1; i < count; i++)
                next[run[i - 1]] = run[i];
            next[run[^1]] = -1;
            return run[0];
        }
    }

    /// <summary>Larger totals first; siblings come in index order, so a tie keeps it.</summary>
    private readonly struct LargestFirst(double[] totals) : IComparer<int> {
        public int Compare(int a, int b) {
            int order = totals[b].CompareTo(totals[a]);
            return order != 0 ? order : a.CompareTo(b);
        }
    }

    /// <summary>
    /// Writes to <paramref name="cells"/> where the siblings from <paramref name="from"/> on stand in <paramref name="area"/>, without
    /// their paddings: each row takes siblings while its worst aspect ratio does not get worse, and lies along the shorter side of what
    /// is left.
    /// </summary>
    internal static void Squarify(int from, ReadOnlySpan<int> next, ReadOnlySpan<double> totals, Cell area, Span<Cell> cells) {
        (double x0, double y0, double x1, double y1) = area;
        double value = 0;
        for (int item = from; item >= 0; item = next[item])
            value += totals[item];
        // Past 2^500 the products below overflow: a power of two off every weight changes no rectangle.
        double scale = 1;
        if (value > Math.ScaleB(1, MostWeight)) {
            scale = Math.ScaleB(1, MostWeight - 1 - Math.ILogB(value));
            value *= scale;
        }
        for (int i0 = from; i0 >= 0;) {
            double dx = x1 - x0, dy = y1 - y0, sumValue;
            int i1 = i0;
            do {
                sumValue = totals[i1] * scale;
                i1 = next[i1];
            } while (sumValue == 0 && i1 >= 0);
            double minValue = sumValue, maxValue = sumValue;
            double alpha = Math.Max(dy / dx, dx / dy) / (value * GoldenRatio), beta = sumValue * sumValue * alpha;
            double minRatio = Math.Max(maxValue / beta, beta / minValue);
            for (; i1 >= 0; i1 = next[i1]) {
                double nodeValue = totals[i1] * scale;
                sumValue += nodeValue;
                minValue = Math.Min(minValue, nodeValue);
                maxValue = Math.Max(maxValue, nodeValue);
                beta = sumValue * sumValue * alpha;
                double newRatio = Math.Max(maxValue / beta, beta / minValue);
                if (newRatio > minRatio) {
                    sumValue -= nodeValue;
                    break;
                }
                minRatio = newRatio;
            }
            double k;
            if (dx < dy) {
                // `treemapDice`: the row side by side across the top.
                double end = value != 0 ? y0 + (dy * sumValue / value) : y1;
                k = sumValue != 0 ? dx / sumValue : 0;
                double at = x0;
                for (int item = i0; item != i1; item = next[item])
                    cells[item] = new(at, y0, at += totals[item] * scale * k, end);
                if (value != 0)
                    y0 = end;
            }
            else {
                // `treemapSlice`: the row stacked down the left.
                double end = value != 0 ? x0 + (dx * sumValue / value) : x1;
                k = sumValue != 0 ? dy / sumValue : 0;
                double at = y0;
                for (int item = i0; item != i1; item = next[item])
                    cells[item] = new(x0, at, end, at += totals[item] * scale * k);
                if (value != 0)
                    x0 = end;
            }
            value -= sumValue;
            i0 = i1;
        }
    }
}
