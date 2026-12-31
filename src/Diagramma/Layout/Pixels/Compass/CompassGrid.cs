using System.Numerics;

namespace Diagramma.Layout.Pixels.Compass;

/// <summary>The cells <see cref="CompassGrid.Place"/> writes: each sibling's column and row, and whether it has one yet.</summary>
internal interface ICompassCells {
    ref int Column(int sibling);
    ref int Row(int sibling);
    ref bool Placed(int sibling);
}

/// <summary>
/// Mermaid 13's compass grid placement (core/src/layout/compass/grid.ts <c>placeOnGrid</c>) for the siblings of one container,
/// shared by architecture's text and the <c>layout: compass</c> engine of the other graph types (<see cref="CompassEngine"/>): every
/// sibling takes a cell, a link puts its far end one cell along its step from its near end, and a taken cell moves it on,
/// alternating between farther along and to either side. A part no link joins to the rest goes to the right of the parts before.
/// </summary>
internal static class CompassGrid {
    /// <summary>
    /// Places <paramref name="count"/> siblings by <paramref name="links"/> (siblings' indexes, and the step from the first to
    /// the second); <paramref name="taken"/> is scratch.
    /// </summary>
    internal static void Place<TCells>(int count, List<(int From, int To, Vector2 Step)> links, TCells cells, HashSet<(int, int)> taken)
        where TCells : ICompassCells {
        // Each sibling's links, in their order: where they start in `joined`, and a link's number twice, one more at its far end.
        int[] first = new int[count + 1];
        foreach ((int from, int to, _) in links) {
            first[from]++;
            if (to != from)
                first[to]++;
        }
        int entries = 0;
        for (int i = 0; i <= count; i++)
            entries = first[i] += entries;
        int[] joined = new int[entries];
        for (int i = links.Count - 1; i >= 0; i--) {
            (int from, int to, _) = links[i];
            joined[--first[from]] = i * 2;
            if (to != from)
                joined[--first[to]] = (i * 2) + 1;
        }
        // The siblings of the current part in the order they were placed, which is also the order their links are followed in.
        int[] group = new int[count];
        // How far out the last neighbour each way went: a taken cell is never freed, so the next one goes no nearer.
        Buffer16<int> scratch = default;
        Span<int> rings = scratch;
        int start = 0;
        for (int seed = 0; seed < count; seed++) {
            if (cells.Placed(seed))
                continue;
            int size = 0;
            taken.Clear();
            Put(seed, 0, 0);
            for (int next = 0; next < size; next++) {
                int from = group[next];
                rings.Clear();
                for (int entry = first[from]; entry < first[from + 1]; entry++) {
                    (int a, int b, Vector2 step) = links[joined[entry] >> 1];
                    bool forward = (joined[entry] & 1) == 0;
                    int other = forward ? b : a;
                    if (cells.Placed(other))
                        continue;
                    Vector2 way = forward ? step : -step;
                    int column = cells.Column(from) + (int)way.X, row = cells.Row(from) + (int)way.Y;
                    ref int ring = ref rings[(((int)way.X + 1) * 3) + (int)way.Y + 1];
                    (int, int) cell;
                    while (taken.Contains(cell = way.Y == 0 ? (column, row + Aside(ring)) : (column + Aside(ring), row)))
                        ring++;
                    Put(other, cell.Item1, cell.Item2);
                }
            }
            int left = int.MaxValue, above = int.MaxValue, right = int.MinValue;
            foreach (int item in group.AsSpan(0, size)) {
                left = Math.Min(left, cells.Column(item));
                above = Math.Min(above, cells.Row(item));
                right = Math.Max(right, cells.Column(item));
            }
            foreach (int item in group.AsSpan(0, size)) {
                cells.Column(item) = cells.Column(item) - left + start;
                cells.Row(item) -= above;
            }
            start += right - left + 1;

            void Put(int item, int column, int row) {
                cells.Column(item) = column;
                cells.Row(item) = row;
                cells.Placed(item) = true;
                taken.Add((column, row));
                group[size++] = item;
            }
        }

        // On to either side in turn: 0, 1, -1, 2, -2 and so on.
        static int Aside(int ring) {
            return ring % 2 == 0 ? -(ring / 2) : (ring + 1) / 2;
        }
    }
}
