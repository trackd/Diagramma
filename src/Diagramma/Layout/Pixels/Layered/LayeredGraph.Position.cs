namespace Diagramma.Layout.Pixels.Layered;

// The coordinates across the ranks: Mermaid 13.0.0's layered.ts `position` and `pullToHeld`, after U. Brandes and B. Köpf,
// "Fast and Simple Horizontal Coordinate Assignment" (Graph Drawing 2001).
internal sealed partial class LayeredGraph {
    /// <summary>How far out of line a vertex must be for <see cref="PullToHeld"/> to place its rank again (Mermaid 13's <c>IN_LINE</c>).</summary>
    private const float InLine = 0.5f;

    /// <summary>
    /// Brings the ports of a cluster's border into line with the ends of their edges on the boxes inside, so that an edge turns
    /// once, outside the border or inside it (Mermaid 13's <c>alignPorts</c>). Ports are placed further apart than ends on a short
    /// side are. A side of the border keeps its places unless every port on it can move without meeting the one before it.
    /// </summary>
    private void AlignPorts(Workspace work) {
        Steps scratch = Scratch;
        scratch.FindEmpty(work);
        AlignSide(0);
        if (work.LayerCount > 1)
            AlignSide(work.LayerCount - 1);

        void AlignSide(int rank) {
            bool entries = rank == 0;
            ReadOnlySpan<int> ports = work.Layer(rank);
            Steps.Grow(ref scratch.Placed, ports.Length);
            Span<float> places = scratch.Placed.AsSpan(0, ports.Length);
            for (int i = 0; i < ports.Length; i++) {
                int at = ports[i];
                if (work.Vertices[at].Item < 0 || _items[work.Vertices[at].Item].Kind != ItemKind.Port)
                    return;
                // Past the bends in ranks that hold nothing else, to what the edge meets next.
                int link;
                do {
                    ReadOnlySpan<int> next = entries ? work.LinksBelow(at) : work.LinksAbove(at);
                    if (next.Length != 1)
                        return;
                    link = next[0];
                    at = entries ? work.Links[link].Lower : work.Links[link].Upper;
                } while (work.Vertices[at].Item < 0 && scratch.Empty[work.Vertices[at].Rank]);
                places[i] = work.Vertices[at].Cross + (entries ? work.Links[link].LowerOffset : work.Links[link].UpperOffset);
                if (i > 0 && places[i] < places[i - 1] + Twin)
                    return;
            }
            for (int i = 0; i < ports.Length; i++)
                work.Vertices[ports[i]].Cross = places[i];
        }
    }

    /// <summary>What <see cref="Position"/> works on, longer than what it holds; the vertices' arrays have an entry per vertex.</summary>
    private sealed class PositionScratch {
        /// <summary>Per link: it would cross a run of bends, so nothing is lined up along it.</summary>
        internal bool[] Conflict = [];
        /// <summary>Per vertex: the first of its block, the next one in it, and how far it stands from the first.</summary>
        internal int[] Root = [], Next = [];
        internal double[] Shift = [], At = [];
        // The blocks beside each other: per block how many stand before it, its pairs, and an order in which each comes after those.
        internal int[] Waiting = [], Start = [], Filled = [], Sorted = [], Pairs = [], To = [], From = [];
        internal double[] Apart = [];
        /// <summary>The four placements, four entries per vertex.</summary>
        internal double[] Placed = [];
        // Pulling: which sweep pulled each vertex, one rank's places from the left and from the right, and one vertex's ends.
        internal byte[] Pulled = [];
        internal float[] Low = [], High = [], Ends = [];

        internal void Grow(int vertices, int links) {
            Steps.Grow(ref Conflict, links);
            Steps.Grow(ref Root, vertices);
            Steps.Grow(ref Next, vertices);
            Steps.Grow(ref Shift, vertices);
            Steps.Grow(ref At, vertices);
            Steps.Grow(ref Waiting, vertices);
            Steps.Grow(ref Start, vertices + 1);
            Steps.Grow(ref Filled, vertices);
            Steps.Grow(ref Sorted, vertices);
            Steps.Grow(ref Pairs, vertices);
            Steps.Grow(ref From, vertices);
            Steps.Grow(ref To, vertices);
            Steps.Grow(ref Apart, vertices);
            Steps.Grow(ref Placed, vertices * 4);
        }
    }

    /// <summary>Orders links by where their far ends stand in the next or the previous rank, then as they came.</summary>
    private readonly struct ByFarEnd(Workspace work, bool above) : IComparer<int> {
        public int Compare(int x, int y) {
            int order = Order(x).CompareTo(Order(y));
            return order != 0 ? order : x.CompareTo(y);
        }

        private int Order(int link) => work.Vertices[above ? work.Links[link].Upper : work.Links[link].Lower].Order;
    }

    /// <summary>
    /// Places every vertex across the ranks: four times, lining up each vertex with the middle one of its neighbours above or
    /// below, from the left or from the right, and never across a run of bends, so long edges come out straight. The four are
    /// brought over the narrowest, and each vertex stands midway between the middle two of its places. The work grows with the
    /// vertices and links, bends counted, but for sorting each vertex's links.
    /// </summary>
    private static void Position(Workspace work) {
        int count = work.Count, layers = work.LayerCount;
        Vertex[] vertices = work.Vertices;
        for (int vertex = 0; vertex < count; vertex++) {
            Span<int> above = work.Above.AsSpan(work.AboveStart[vertex]..work.AboveStart[vertex + 1]), below = work.Below.AsSpan(work.BelowStart[vertex]..work.BelowStart[vertex + 1]);
            if (above.Length > 1)
                SortTotal(above, new ByFarEnd(work, above: true));
            if (below.Length > 1)
                SortTotal(below, new ByFarEnd(work, above: false));
        }
        PositionScratch scratch = work.Position;
        scratch.Grow(count, work.LinkCount);
        MarkConflicts(work, scratch.Conflict);
        for (int variant = 0; variant < 4; variant++) {
            bool fromAbove = variant < 2, right = (variant & 1) == 1;
            LineUp(work, scratch, fromAbove, right);
            PlaceBlocks(work, scratch, right);
            double[] shift = scratch.Shift, at = scratch.At;
            for (int vertex = 0; vertex < count; vertex++)
                scratch.Placed[(vertex * 4) + variant] = (right ? -at[scratch.Root[vertex]] : at[scratch.Root[vertex]]) + shift[vertex];
        }

        double[] placed = scratch.Placed;
        Span<double> low = [double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity];
        Span<double> high = [double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity];
        for (int vertex = 0; vertex < count; vertex++) {
            double half = vertices[vertex].Breadth / 2, lean = vertices[vertex].Lean;
            for (int variant = 0; variant < 4; variant++) {
                double at = placed[(vertex * 4) + variant] + lean;
                low[variant] = Math.Min(low[variant], at - half);
                high[variant] = Math.Max(high[variant], at + half);
            }
        }
        int narrowest = 0;
        for (int variant = 1; variant < 4; variant++) {
            if (high[variant] - low[variant] < high[narrowest] - low[narrowest])
                narrowest = variant;
        }
        for (int vertex = 0; vertex < count; vertex++) {
            Span<double> places = placed.AsSpan(vertex * 4, 4);
            for (int variant = 0; variant < 4; variant++)
                places[variant] += (variant & 1) == 0 ? low[narrowest] - low[variant] : high[narrowest] - high[variant];
            // The middle two of the four.
            double lower = Math.Max(Math.Min(places[0], places[1]), Math.Min(places[2], places[3]));
            double upper = Math.Min(Math.Max(places[0], places[1]), Math.Max(places[2], places[3]));
            vertices[vertex].Cross = (float)((lower + upper) / 2);
        }
    }

    /// <summary>Marks the links that would cross a link between two bends of one edge: such an edge keeps its line, the other gives way.</summary>
    private static void MarkConflicts(Workspace work, bool[] conflict) {
        Vertex[] vertices = work.Vertices;
        Link[] links = work.Links;
        Array.Clear(conflict, 0, work.LinkCount);
        for (int rank = 1; rank < work.LayerCount; rank++) {
            Span<int> layer = work.Layer(rank);
            int before = 0, scanned = 0;
            for (int i = 0; i < layer.Length; i++) {
                int inner = -1;
                if (vertices[layer[i]].Item < 0) {
                    int upper = links[work.LinksAbove(layer[i])[0]].Upper;
                    if (vertices[upper].Item < 0)
                        inner = upper;
                }
                if (inner < 0 && i != layer.Length - 1)
                    continue;
                int after = inner >= 0 ? vertices[inner].Order : work.Layer(rank - 1).Length;
                for (; scanned <= i; scanned++) {
                    bool bend = vertices[layer[scanned]].Item < 0;
                    foreach (int link in work.LinksAbove(layer[scanned])) {
                        ref readonly Vertex upper = ref vertices[links[link].Upper];
                        if ((upper.Order < before || upper.Order > after) && !(bend && upper.Item < 0))
                            conflict[link] = true;
                    }
                }
                before = after;
            }
        }
    }

    /// <summary>
    /// Joins each vertex to the middle one of its neighbours in the rank before, of two middle ones the first that is free, so
    /// that no two joins cross. Joined vertices are a block: they keep their distance, their links straight where they attach.
    /// </summary>
    private static void LineUp(Workspace work, PositionScratch scratch, bool fromAbove, bool right) {
        int[] root = scratch.Root, next = scratch.Next;
        double[] shift = scratch.Shift;
        for (int vertex = 0; vertex < work.Count; vertex++)
            root[vertex] = next[vertex] = vertex;
        Array.Clear(shift, 0, work.Count);
        for (int step = 1; step < work.LayerCount; step++) {
            int rank = fromAbove ? step : work.LayerCount - 1 - step;
            Span<int> layer = work.Layer(rank);
            int last = work.Layer(fromAbove ? rank - 1 : rank + 1).Length - 1, taken = -1;
            for (int i = 0; i < layer.Length; i++) {
                int vertex = layer[right ? layer.Length - 1 - i : i];
                ReadOnlySpan<int> links = fromAbove ? work.LinksAbove(vertex) : work.LinksBelow(vertex);
                if (links.IsEmpty)
                    continue;
                int first = links[(links.Length - 1) / 2], second = links[links.Length / 2];
                if (right)
                    (first, second) = (second, first);
                if (!Join(first) && second != first)
                    Join(second);

                bool Join(int index) {
                    ref readonly Link link = ref work.Links[index];
                    int other = fromAbove ? link.Upper : link.Lower;
                    int order = right ? last - work.Vertices[other].Order : work.Vertices[other].Order;
                    if (order <= taken || scratch.Conflict[index])
                        return false;
                    next[other] = vertex;
                    next[vertex] = root[vertex] = root[other];
                    shift[vertex] = shift[other] + (fromAbove ? (double)link.UpperOffset - link.LowerOffset : (double)link.LowerOffset - link.UpperOffset);
                    taken = order;
                    return true;
                }
            }
        }
    }

    /// <summary>
    /// Places the blocks: each as near the start side as those before it let it, then back towards the blocks after it, so that
    /// none is left behind. Where <paramref name="right"/>, the start side is the right one and places count from it.
    /// </summary>
    private static void PlaceBlocks(Workspace work, PositionScratch scratch, bool right) {
        int count = work.Count, pairs = 0, sorted = 0;
        int[] root = scratch.Root, waiting = scratch.Waiting, start = scratch.Start, from = scratch.From, to = scratch.To, order = scratch.Sorted;
        double[] shift = scratch.Shift, at = scratch.At, apart = scratch.Apart;
        Array.Clear(waiting, 0, count);
        Array.Clear(start, 0, count + 1);
        Array.Clear(at, 0, count);
        for (int rank = 0; rank < work.LayerCount; rank++) {
            Span<int> layer = work.Layer(rank);
            for (int i = 1; i < layer.Length; i++) {
                int left = layer[i - 1], next = layer[i];
                double separation = Separation(work.Vertices[left], work.Vertices[next]) + shift[left] - shift[next];
                (int before, int after) = right ? (root[next], root[left]) : (root[left], root[next]);
                (from[pairs], to[pairs], apart[pairs]) = (before, after, separation);
                pairs++;
                waiting[after]++;
                start[before + 1]++;
            }
        }
        for (int vertex = 0; vertex < count; vertex++)
            start[vertex + 1] += start[vertex];
        Array.Copy(start, scratch.Filled, count);
        for (int pair = 0; pair < pairs; pair++)
            scratch.Pairs[scratch.Filled[from[pair]]++] = pair;

        for (int vertex = 0; vertex < count; vertex++) {
            if (root[vertex] == vertex && waiting[vertex] == 0)
                order[sorted++] = vertex;
        }
        for (int i = 0; i < sorted; i++) {
            int block = order[i];
            foreach (int pair in scratch.Pairs.AsSpan(start[block]..start[block + 1])) {
                int after = to[pair];
                at[after] = Math.Max(at[after], at[block] + apart[pair]);
                if (--waiting[after] == 0)
                    order[sorted++] = after;
            }
        }
        for (int i = sorted - 1; i >= 0; i--) {
            int block = order[i];
            double most = double.PositiveInfinity;
            foreach (int pair in scratch.Pairs.AsSpan(start[block]..start[block + 1]))
                most = Math.Min(most, at[to[pair]] - apart[pair]);
            if (most > at[block] && !double.IsPositiveInfinity(most))
                at[block] = most;
        }
    }

    /// <summary>
    /// Pulls what leads to a port towards it: <see cref="Position"/> lines up one bend with each box, so the rest of the bends
    /// that end along a group's side stay packed together. Up the ranks from the lower ends, then down from the upper ones, a
    /// bend, or a box with no edges on the far side, goes to the median of its ends on the near side when one of them is at a
    /// port or was pulled in the same sweep; its rank is then placed again, in order and no closer than before.
    /// </summary>
    private void PullToHeld(Workspace work) {
        if (!work.Fixed.AsSpan(0, work.LinkCount * 2).Contains(true))
            return;
        Vertex[] vertices = work.Vertices;
        PositionScratch scratch = work.Position;
        int widest = 0;
        for (int rank = 0; rank < work.LayerCount; rank++)
            widest = Math.Max(widest, work.Layer(rank).Length);
        Steps.Grow(ref scratch.Pulled, work.Count);
        Steps.Grow(ref scratch.Low, widest);
        Steps.Grow(ref scratch.High, widest);
        byte[] pulled = scratch.Pulled;
        Array.Clear(pulled, 0, work.Count);
        for (byte sweep = 1; sweep <= 2; sweep++) {
            bool down = sweep == 2;
            for (int step = 1; step < work.LayerCount; step++) {
                Span<int> layer = work.Layer(down ? step : work.LayerCount - 1 - step);
                Span<float> low = scratch.Low.AsSpan(0, layer.Length), high = scratch.High.AsSpan(0, layer.Length);
                bool moves = false;
                for (int i = 0; i < layer.Length; i++) {
                    int vertex = layer[i];
                    low[i] = vertices[vertex].Cross;
                    if (pulled[vertex] != 0 || !Follows(vertex, down) || !Median(vertex, down, sweep, out float middle))
                        continue;
                    low[i] = middle;
                    pulled[vertex] = sweep;
                    moves |= MathF.Abs(middle - vertices[vertex].Cross) > InLine;
                }
                if (!moves)
                    continue;
                low.CopyTo(high);
                for (int i = 1; i < layer.Length; i++)
                    low[i] = MathF.Max(low[i], low[i - 1] + Separation(vertices[layer[i - 1]], vertices[layer[i]]));
                for (int i = layer.Length - 1; i > 0; i--)
                    high[i - 1] = MathF.Min(high[i - 1], high[i] - Separation(vertices[layer[i - 1]], vertices[layer[i]]));
                for (int i = 0; i < layer.Length; i++)
                    vertices[layer[i]].Cross = (low[i] + high[i]) / 2;
            }
        }

        // A bend, a label, or a box with no edges on the side the pull goes to.
        bool Follows(int vertex, bool down) {
            int item = vertices[vertex].Item;
            return item < 0 || (_items[item].Kind != ItemKind.Port && (down ? work.LinksBelow(vertex) : work.LinksAbove(vertex)).IsEmpty);
        }

        bool Median(int vertex, bool down, byte sweep, out float middle) {
            ReadOnlySpan<int> links = down ? work.LinksAbove(vertex) : work.LinksBelow(vertex);
            Steps.Grow(ref scratch.Ends, links.Length);
            Span<float> ends = scratch.Ends.AsSpan(0, links.Length);
            bool pull = false;
            for (int k = 0; k < links.Length; k++) {
                Link link = work.Links[links[k]];
                pull |= work.Fixed[(links[k] * 2) + (down ? 0 : 1)] || pulled[down ? link.Upper : link.Lower] == sweep;
                ends[k] = down ? vertices[link.Upper].Cross + link.UpperOffset - link.LowerOffset : vertices[link.Lower].Cross + link.LowerOffset - link.UpperOffset;
            }
            middle = 0;
            if (!pull)
                return false;
            ends.Sort();
            middle = (ends[(ends.Length - 1) / 2] + ends[ends.Length / 2]) / 2;
            return true;
        }
    }
}
