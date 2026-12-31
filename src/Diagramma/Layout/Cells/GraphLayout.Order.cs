namespace Diagramma.Layout.Cells;

internal static partial class GraphLayout {
    /// <summary>Mermaid 13's layered layout sweeps at most this many times per run, and stops after four in a row find no fewer crossings.</summary>
    private const int MostSweeps = 24;

    /// <summary>Up to this many ends in a gap, crossings are counted pair by pair rather than with the accumulator tree.</summary>
    private const int FewEnds = 16;

    /// <summary>Past this many dummy nodes Mermaid draws the longest edges direct; a drawing that large never fits the cells, so the ranks keep their authored order.</summary>
    private const int MostDummies = 20000;

    /// <summary>Graphs of up to this many nodes and dummies are swept twice, transposed, and mirrored when that keeps more nodes in their given order.</summary>
    private const int SmallOrder = 600;

    /// <summary>Whether an edge takes part in the rank order: a non-deferred edge between two ranks.</summary>
    private static bool Ordered(List<Node> nodes, Edge edge) => !edge.Deferred && nodes[edge.From].Rank != nodes[edge.To].Rank;

    /// <summary>
    /// What <see cref="Order"/> needs: Mermaid's rank step (2 when an edge has a label or two edges join the same pair of nodes, as every
    /// edge then gets a middle rank of its own), the dummy nodes and segments of its ordering graph, and the passes (long edges' places in
    /// the ranks they pass) it gives back. Returns how many ints it works in.
    /// </summary>
    private static int OrderSize(List<Node> nodes, List<Edge> edges, int ranks, out int step, out int passes, bool placing = false) {
        WorkWatch.Check();
        step = 1;
        for (int index = 0; index < edges.Count && step == 1; index++) {
            Edge edge = edges[index];
            if (!Ordered(nodes, edge))
                continue;
            if (edge.Label.Length > 0) {
                step = 2;
                break;
            }
            for (int other = 0; other < index; other++) {
                Edge before = edges[other];
                if (Ordered(nodes, before) && ((before.From == edge.From && before.To == edge.To) || (before.From == edge.To && before.To == edge.From))) {
                    step = 2;
                    break;
                }
            }
        }
        int dummies = 0, segments = 0;
        passes = 0;
        foreach (Edge edge in edges) {
            if (!Ordered(nodes, edge))
                continue;
            int span = Math.Abs(nodes[edge.From].Rank - nodes[edge.To].Rank);
            passes += span - 1;
            dummies += (span * step) - 1;
            segments += span * step;
        }
        if (dummies > MostDummies)
            return -1;
        int all = nodes.Count + dummies, maxRank = (ranks - 1) * step, widest = 1;
        while (widest < all)
            widest <<= 1;
        // RANK, items, pos, initial, two found orders, best, bary sum and count, moving, stack (all + segments), owner (dummies),
        // succ and pred starts, layer starts, EF, ET, succE, predE, targets, the tree.
        return (10 * all) + all + segments + dummies + (2 * (all + 1)) + maxRank + 2 + (5 * segments) + (2 * widest)
            + (placing ? PlaceSize(all, segments) : 0);
    }

    /// <summary>
    /// Orders each rank as Mermaid 13's layered layout does (<c>layOut</c> and <c>reduceCrossings</c> in
    /// <c>packages/core/src/layout/layered/layered.ts</c>): every edge is cut into rank-to-rank segments through dummy nodes (in ranks
    /// of <paramref name="step"/>); the ranks start in depth-first order from the top; barycenter sweeps, alternately down and up and
    /// with ties first kept and then turned, keep the order with the fewest crossings; adjacent swaps remove what the sweeps missed.
    /// The sweeps run twice, going down first and up first, and of two orders with as few crossings the one that keeps more nodes in
    /// their given order wins; so does the mirror image, when it keeps more. Nothing here knows of labels: a label's room comes from
    /// the order having fewer crossings.
    /// Gives back each rank's items in <paramref name="sequence"/>, from <paramref name="rankStart"/>: a node, or <c>~edge</c> for a
    /// long edge passing the rank.
    /// When <paramref name="at"/> is not empty, places every item across its rank as Mermaid 13's layered
    /// layout does (<see cref="Ordering.Place"/>): <paramref name="size"/> is each node's size across the flow in cells,
    /// <paramref name="labelSize"/> each edge's label's (0 for none, negative for one that gets no room), and <paramref name="at"/> takes the middle of each item of
    /// <paramref name="sequence"/> in half cells; <paramref name="labelSize"/> takes the middle of each edge's label node in half cells
    /// (of its bend between two neighbouring ranks, for an edge with no label), or <see cref="int.MinValue"/> for an edge with none.
    /// </summary>
    private static void Order(List<Node> nodes, List<Edge> edges, int ranks, int step, Span<int> sequence, Span<int> rankStart, Span<int> work,
        ReadOnlySpan<int> size, Span<int> labelSize, int nodeSep, int edgeSep, Span<int> at) {
        int n = nodes.Count, dummies = 0, segments = 0;
        foreach (Edge edge in edges) {
            if (Ordered(nodes, edge)) {
                int span = Math.Abs(nodes[edge.From].Rank - nodes[edge.To].Rank) * step;
                dummies += span - 1;
                segments += span;
            }
        }
        int all = n + dummies, maxRank = (ranks - 1) * step, widest = 1;
        while (widest < all)
            widest <<= 1;
        int taken = 0;
        var o = new Ordering {
            Real = n,
            MaxRank = maxRank,
            Rank = Take(work, ref taken, all),
            Items = Take(work, ref taken, all),
            Pos = Take(work, ref taken, all),
            SuccStart = Take(work, ref taken, all + 1),
            PredStart = Take(work, ref taken, all + 1),
            LayerStart = Take(work, ref taken, maxRank + 2),
            From = Take(work, ref taken, segments),
            To = Take(work, ref taken, segments),
            Succ = Take(work, ref taken, segments),
            Pred = Take(work, ref taken, segments),
            Targets = Take(work, ref taken, segments),
            Tree = Take(work, ref taken, 2 * widest),
            BarySum = Take(work, ref taken, all),
            BaryCount = Take(work, ref taken, all),
            Moving = Take(work, ref taken, all),
        };
        Span<int> owner = Take(work, ref taken, dummies), initial = Take(work, ref taken, all), best = Take(work, ref taken, all);
        Span<int> found0 = Take(work, ref taken, all), found1 = Take(work, ref taken, all), stack = Take(work, ref taken, all + segments);

        // The ordering graph: each edge from its upper end down, through a dummy in each rank between.
        for (int index = 0; index < n; index++)
            o.Rank[index] = nodes[index].Rank * step;
        int next = n, segment = 0;
        for (int index = 0; index < edges.Count; index++) {
            Edge edge = edges[index];
            if (!Ordered(nodes, edge))
                continue;
            int upper = nodes[edge.From].Rank < nodes[edge.To].Rank ? edge.From : edge.To, lower = upper == edge.From ? edge.To : edge.From;
            int previous = upper;
            for (int r = o.Rank[upper] + 1; r < o.Rank[lower]; r++) {
                int dummy = next++;
                o.Rank[dummy] = r;
                owner[dummy - n] = index;
                o.From[segment] = previous;
                o.To[segment++] = dummy;
                previous = dummy;
            }
            o.From[segment] = previous;
            o.To[segment++] = lower;
        }
        o.SuccStart.Clear();
        o.PredStart.Clear();
        for (int s = 0; s < segments; s++) {
            o.SuccStart[o.From[s] + 1]++;
            o.PredStart[o.To[s] + 1]++;
        }
        for (int v = 0; v < all; v++) {
            o.SuccStart[v + 1] += o.SuccStart[v];
            o.PredStart[v + 1] += o.PredStart[v];
        }
        Span<int> cursor = o.Pos;
        o.SuccStart[..all].CopyTo(cursor);
        for (int s = 0; s < segments; s++)
            o.Succ[cursor[o.From[s]]++] = s;
        o.PredStart[..all].CopyTo(cursor);
        for (int s = 0; s < segments; s++)
            o.Pred[cursor[o.To[s]]++] = s;
        o.LayerStart.Clear();
        for (int v = 0; v < all; v++)
            o.LayerStart[o.Rank[v] + 1]++;
        for (int r = 0; r <= maxRank; r++)
            o.LayerStart[r + 1] += o.LayerStart[r];

        // The first order: depth-first from the top, so that subtrees start out together.
        Span<int> fill = o.Tree[..(maxRank + 1)], byRank = initial;
        o.LayerStart[..(maxRank + 1)].CopyTo(fill);
        for (int v = 0; v < all; v++)
            byRank[fill[o.Rank[v]]++] = v;
        o.LayerStart[..(maxRank + 1)].CopyTo(fill);
        Span<int> visited = o.BaryCount;
        visited.Clear();
        for (int k = 0; k < all; k++) {
            if (visited[byRank[k]] != 0)
                continue;
            int depth = 0;
            stack[depth++] = byRank[k];
            while (depth > 0) {
                int v = stack[--depth];
                if (visited[v] != 0)
                    continue;
                visited[v] = 1;
                o.Items[fill[o.Rank[v]]++] = v;
                for (int j = o.SuccStart[v + 1] - 1; j >= o.SuccStart[v]; j--) {
                    int w = o.To[o.Succ[j]];
                    if (visited[w] == 0)
                        stack[depth++] = w;
                }
            }
        }
        o.Settle();
        if (segments > 0 && maxRank > 0)
            Reduce(ref o, initial, best, found0, found1);
        Span<int> centre = default;
        if (!at.IsEmpty) {
            // Each item's room across the flow, in half cells, and whether it is a node: a label's node is as wide as its label.
            Span<int> room = Take(work, ref taken, all), kind = Take(work, ref taken, all);
            for (int v = 0; v < all; v++) {
                room[v] = v < n ? size[v] : 0;
                kind[v] = v < n ? 0 : 1;
            }
            next = n;
            for (int index = 0; index < edges.Count; index++) {
                Edge edge = edges[index];
                if (!Ordered(nodes, edge))
                    continue;
                bool reversed = nodes[edge.From].Rank > nodes[edge.To].Rank;
                int ra = Math.Min(nodes[edge.From].Rank, nodes[edge.To].Rank) * step, rb = Math.Max(nodes[edge.From].Rank, nodes[edge.To].Rank) * step;
                int first = next;
                next += rb - ra - 1;
                if (labelSize[index] <= 0) {
                    // An edge with no label has a bend beside the labels of its gap, which keeps it off them.
                    if (labelSize[index] == 0)
                        labelSize[index] = step == 2 && rb - ra == 2 ? ~first : int.MinValue;
                    continue;
                }
                // Halfway along; with ranks of two, in a rank between nodes unless the edge passes ranks of nodes (Mermaid's labelRank).
                int labelRank = ra + ((rb - ra) >> 1);
                if (step == 2 && rb - ra >= 4) {
                    if ((labelRank & 1) == 1)
                        labelRank += reversed ? 1 : -1;
                }
                else if (step == 2 && (labelRank & 1) == 0) {
                    labelRank += reversed ? 1 : -1;
                }

                int labelWide = labelSize[index];
                labelSize[index] = int.MinValue;
                if (labelRank > ra && labelRank < rb) {
                    room[first + labelRank - ra - 1] = labelWide;
                    kind[first + labelRank - ra - 1] = 2;
                    labelSize[index] = ~(first + labelRank - ra - 1);
                }
            }
            centre = Take(work, ref taken, all);
            o.Place(room, kind, nodeSep, edgeSep, centre, work[taken..]);
            for (int index = 0; index < edges.Count; index++)
                labelSize[index] = labelSize[index] is < 0 and not int.MinValue ? centre[~labelSize[index]] : int.MinValue;
        }

        int k2 = 0;
        for (int r = 0; r < ranks; r++) {
            rankStart[r] = k2;
            for (int i = o.LayerStart[r * step]; i < o.LayerStart[(r * step) + 1]; i++) {
                int v = o.Items[i];
                if (!centre.IsEmpty)
                    at[k2] = centre[v];
                sequence[k2++] = v < n ? v : ~owner[v - n];
            }
        }
        rankStart[ranks] = k2;

        static Span<int> Take(Span<int> work, scoped ref int at, int length) {
            Span<int> span = work.Slice(at, length);
            at += length;
            return span;
        }
    }

    /// <summary>Mermaid's <c>reduceCrossings</c> for a graph without groups, pins or port offsets.</summary>
    private static void Reduce(ref Ordering o, Span<int> initial, Span<int> best, Span<int> found0, Span<int> found1) {
        int widest = 0;
        for (int r = 0; r <= o.MaxRank; r++)
            widest = Math.Max(widest, o.LayerStart[r + 1] - o.LayerStart[r]);
        if (widest < 2)
            return;
        int declared = o.Count(), fewest = declared;
        if (fewest == 0)
            return;
        o.Items.CopyTo(best);
        o.Items.CopyTo(initial);
        bool small = o.Items.Length <= SmallOrder;
        int chosen = -1, chosenOut = int.MaxValue;
        for (int attempt = 0; attempt < (small ? 2 : 1); attempt++) {
            if (attempt > 0) {
                initial.CopyTo(o.Items);
                o.Settle();
            }
            Span<int> found = attempt == 0 ? found0 : found1;
            int least = declared;
            initial.CopyTo(found);
            for (int i = 0, stale = 0; stale < 4 && i < MostSweeps; i++, stale++) {
                o.Sweep((i + attempt) % 2 == 0, i % 4 >= 2);
                int c = o.Count();
                if (c < least) {
                    least = c;
                    o.Items.CopyTo(found);
                    stale = 0;
                    if (c == 0)
                        break;
                }
            }
            found.CopyTo(o.Items);
            if (small && least > 0) {
                o.Settle();
                o.Transpose();
                int c = o.Count();
                if (c < least) {
                    least = c;
                    o.Items.CopyTo(found);
                }
            }
            int outOfOrder = small ? o.OutOfOrder() : 0;
            if (attempt == 0 || least < fewest || (least == fewest && outOfOrder < chosenOut)) {
                fewest = least;
                chosen = attempt;
                chosenOut = outOfOrder;
            }
        }
        Span<int> kept = chosen == 0 ? found0 : found1;
        kept.CopyTo(o.Items);
        o.Settle();
        kept.CopyTo(best);
        // A drawing and its mirror image cross as often: of those two, likewise the one that keeps more nodes in their order.
        if (!small || chosenOut == 0)
            return;
        for (int r = 0; r <= o.MaxRank; r++)
            o.Items[o.LayerStart[r]..o.LayerStart[r + 1]].Reverse();
        o.Settle();
        if (o.Count() > fewest || o.OutOfOrder() >= chosenOut) {
            best.CopyTo(o.Items);
            o.Settle();
        }
    }

    /// <summary>The ordering graph of <see cref="Order"/>: nodes then dummies, each rank's items in order, and the segments between them.</summary>
    /// <summary>How many ints <see cref="Ordering.Place"/> and its inputs and output take, past the ordering's own.</summary>
    private static int PlaceSize(int all, int segments) => (19 * all) + segments + 1;

    private ref struct Ordering {
        internal int Real, MaxRank;
        internal Span<int> Rank, Items, Pos, SuccStart, PredStart, LayerStart, From, To, Succ, Pred, Targets, Tree, BarySum, BaryCount, Moving;

        /// <summary>
        /// Mermaid 13's horizontal coordinate assignment (<c>position</c> in <c>packages/core/src/layout/layered/layered.ts</c>,
        /// Brandes and Köpf): four layouts, each lining every item up with the median of its neighbours above or below, taken from
        /// the left or the right, where no inner segment (between two dummies) is crossed, and packing the blocks as close as their
        /// rooms allow; the narrowest is kept as it is, the others moved to line up with it on their own side, and each item goes
        /// to the mean of its two middle places. An item takes half its <paramref name="room"/> each way plus half the gap beside it:
        /// <paramref name="nodeSep"/> for a node (<paramref name="kind"/> 0), <paramref name="edgeSep"/> for a bend or a label (1, 2).
        /// The edge ends have no offsets on the cell path, so the blocks line up their middles. <paramref name="centre"/> takes each
        /// item's middle in half cells. It works in <paramref name="work"/>, room for 16 × items + segments + 1.
        /// </summary>
        internal readonly void Place(ReadOnlySpan<int> room, ReadOnlySpan<int> kind, int nodeSep, int edgeSep, Span<int> centre, Span<int> work) {
            int n = Items.Length, segments = From.Length, taken = 0;
            Span<int> half = Cut(work, ref taken, n), conflict = Cut(work, ref taken, segments), root = Cut(work, ref taken, n), align = Cut(work, ref taken, n);
            Span<int> eFrom = Cut(work, ref taken, n), eTo = Cut(work, ref taken, n), eW = Cut(work, ref taken, n), indeg = Cut(work, ref taken, n);
            Span<int> outStart = Cut(work, ref taken, n + 1), outE = Cut(work, ref taken, n), fill = Cut(work, ref taken, n), topo = Cut(work, ref taken, n);
            Span<int> x = Cut(work, ref taken, n), results = Cut(work, ref taken, 4 * n);
            // Neighbours left to right.
            SortBy(SuccStart, Succ, To);
            SortBy(PredStart, Pred, From);
            for (int v = 0; v < n; v++)
                half[v] = room[v] + (kind[v] == 0 ? nodeSep : edgeSep);

            // A segment between two nodes, or a node and a dummy, may not cross a segment between two dummies.
            conflict.Clear();
            for (int r = 1; r <= MaxRank; r++) {
                int previous = LayerStart[r] - LayerStart[r - 1], s = LayerStart[r], end = LayerStart[r + 1], k0 = 0, scan = s;
                for (int i = s; i < end; i++) {
                    int v = Items[i], inner = -1;
                    if (kind[v] != 0 && PredStart[v + 1] > PredStart[v]) {
                        int u = From[Pred[PredStart[v]]];
                        if (kind[u] != 0)
                            inner = u;
                    }
                    int k1 = inner >= 0 ? Pos[inner] : previous;
                    if (inner >= 0 || i == end - 1) {
                        for (int j = scan; j <= i; j++) {
                            int w = Items[j];
                            for (int k = PredStart[w]; k < PredStart[w + 1]; k++) {
                                int e = Pred[k], up = Pos[From[e]];
                                if ((up < k0 || k1 < up) && !(kind[w] != 0 && kind[From[e]] != 0))
                                    conflict[e] = 1;
                            }
                        }
                        scan = i + 1;
                        k0 = k1;
                    }
                }
            }

            int narrowest = 0, bestWidth = int.MaxValue;
            Span<int> lows = stackalloc int[4], highs = stackalloc int[4];
            for (int variant = 0; variant < 4; variant++) {
                bool up = variant < 2, right = (variant & 1) == 1;
                ReadOnlySpan<int> start = up ? PredStart : SuccStart, list = up ? Pred : Succ, other = up ? From : To;
                for (int i = 0; i < n; i++) {
                    root[i] = i;
                    align[i] = i;
                    indeg[i] = 0;
                    outStart[i + 1] = 0;
                    x[i] = 0;
                }
                outStart[0] = 0;
                // Each item joins the block of its median neighbour on the side swept from, where that keeps the blocks in order.
                for (int step = 0; step <= MaxRank; step++) {
                    int r = up ? step : MaxRank - step, s = LayerStart[r], end = LayerStart[r + 1], adjacent = up ? r - 1 : r + 1;
                    int adjacentLast = adjacent >= 0 && adjacent <= MaxRank ? LayerStart[adjacent + 1] - LayerStart[adjacent] - 1 : 0;
                    int previousIndex = -1;
                    for (int i = right ? end - 1 : s; right ? i >= s : i < end; i += right ? -1 : 1) {
                        int v = Items[i], from = start[v], d = start[v + 1] - from;
                        if (d == 0)
                            continue;
                        int lo = from + ((d - 1) >> 1), hi = from + (d >> 1);
                        for (int pass = 0; pass < 2; pass++) {
                            if (pass == 1 && lo == hi)
                                break;
                            int e = list[pass == 0 != right ? lo : hi], w = other[e];
                            int index = right ? adjacentLast - Pos[w] : Pos[w];
                            if (align[v] == v && previousIndex < index && conflict[e] == 0) {
                                align[w] = v;
                                align[v] = root[v] = root[w];
                                previousIndex = index;
                            }
                        }
                    }
                }
                // The blocks, each kept its neighbours' rooms apart: the longest path from the leftmost, then back from the right.
                int blockEdges = 0;
                for (int r = 0; r <= MaxRank; r++) {
                    for (int i = LayerStart[r] + 1; i < LayerStart[r + 1]; i++) {
                        int a = right ? Items[i] : Items[i - 1], b = right ? Items[i - 1] : Items[i];
                        eFrom[blockEdges] = root[a];
                        eTo[blockEdges] = root[b];
                        eW[blockEdges] = half[Items[i - 1]] + half[Items[i]];
                        indeg[root[b]]++;
                        outStart[root[a] + 1]++;
                        blockEdges++;
                    }
                }
                for (int i = 0; i < n; i++)
                    outStart[i + 1] += outStart[i];
                outStart[..n].CopyTo(fill);
                for (int e = 0; e < blockEdges; e++)
                    outE[fill[eFrom[e]]++] = e;
                int count = 0;
                for (int i = 0; i < n; i++) {
                    if (root[i] == i && indeg[i] == 0)
                        topo[count++] = i;
                }
                for (int q = 0; q < count; q++) {
                    int v = topo[q];
                    for (int k = outStart[v]; k < outStart[v + 1]; k++) {
                        int e = outE[k], w = eTo[e];
                        if (x[v] + eW[e] > x[w])
                            x[w] = x[v] + eW[e];
                        if (--indeg[w] == 0)
                            topo[count++] = w;
                    }
                }
                for (int q = count - 1; q >= 0; q--) {
                    int v = topo[q], least = int.MaxValue;
                    for (int k = outStart[v]; k < outStart[v + 1]; k++) {
                        int e = outE[k];
                        least = Math.Min(least, x[eTo[e]] - eW[e]);
                    }
                    if (least != int.MaxValue && least > x[v])
                        x[v] = least;
                }
                Span<int> placed = results.Slice(variant * n, n);
                int low = int.MaxValue, high = int.MinValue;
                for (int i = 0; i < n; i++) {
                    placed[i] = right ? -x[root[i]] : x[root[i]];
                    low = Math.Min(low, placed[i] - room[i]);
                    high = Math.Max(high, placed[i] + room[i]);
                }
                lows[variant] = low;
                highs[variant] = high;
                if (high - low < bestWidth) {
                    bestWidth = high - low;
                    narrowest = variant;
                }
            }
            // The others line up with the narrowest: the left ones by their left edges, the right ones by their right.
            for (int k = 0; k < 4; k++) {
                int delta = (k & 1) == 0 ? lows[narrowest] - lows[k] : highs[narrowest] - highs[k];
                if (delta != 0) {
                    foreach (ref int value in results.Slice(k * n, n))
                        value += delta;
                }
            }
            for (int i = 0; i < n; i++) {
                int a = results[i], b = results[n + i], c = results[(2 * n) + i], d = results[(3 * n) + i];
                if (a > b)
                    (a, b) = (b, a);
                if (c > d)
                    (c, d) = (d, c);
                if (a > c)
                    (a, c) = (c, a);
                if (b > d)
                    b = d;
                if (b > c)
                    (b, c) = (c, b);
                centre[i] = (b + c) >> 1;
            }

            static Span<int> Cut(Span<int> work, scoped ref int at, int length) {
                Span<int> span = work.Slice(at, length);
                at += length;
                return span;
            }
        }

        /// <summary>Sorts each item's segments in <paramref name="list"/> by the place of their other end.</summary>
        private readonly void SortBy(ReadOnlySpan<int> start, Span<int> list, ReadOnlySpan<int> end) {
            for (int v = 0; v + 1 < start.Length; v++) {
                for (int i = start[v] + 1; i < start[v + 1]; i++) {
                    int item = list[i], j = i - 1;
                    while (j >= start[v] && Pos[end[list[j]]] > Pos[end[item]]) {
                        list[j + 1] = list[j];
                        j--;
                    }
                    list[j + 1] = item;
                }
            }
        }

        /// <summary>Each item's place in its rank.</summary>
        internal readonly void Settle() {
            for (int r = 0; r <= MaxRank; r++) {
                for (int i = LayerStart[r]; i < LayerStart[r + 1]; i++)
                    Pos[Items[i]] = i - LayerStart[r];
            }
        }

        /// <summary>The crossings between all neighbouring ranks.</summary>
        internal readonly int Count() {
            int total = 0;
            for (int r = 0; r < MaxRank; r++) {
                int south = LayerStart[r + 2] - LayerStart[r + 1];
                if (south < 2)
                    continue;
                int t = 0;
                for (int i = LayerStart[r]; i < LayerStart[r + 1]; i++) {
                    int v = Items[i], first = t;
                    for (int k = SuccStart[v]; k < SuccStart[v + 1]; k++)
                        Targets[t++] = Pos[To[Succ[k]]];
                    // In order along the node, so that edges that share it do not count as crossing.
                    for (int a = first + 1; a < t; a++) {
                        int item = Targets[a], b = a - 1;
                        while (b >= first && Targets[b] > item) {
                            Targets[b + 1] = Targets[b];
                            b--;
                        }
                        Targets[b + 1] = item;
                    }
                }
                total += Crossed(t, south);
            }
            return total;
        }

        /// <summary>The pairs out of order in <c>Targets[..t]</c>: pair by pair when few, else with an accumulator tree.</summary>
        private readonly int Crossed(int t, int places) {
            int total = 0;
            if (t <= FewEnds) {
                for (int a = 1; a < t; a++) {
                    for (int b = 0; b < a; b++)
                        total += Targets[b] > Targets[a] ? 1 : 0;
                }
                return total;
            }
            int leaves = 1;
            while (leaves < places)
                leaves <<= 1;
            Tree[..(2 * leaves)].Clear();
            for (int k = 0; k < t; k++) {
                int i = Targets[k] + leaves;
                Tree[i]++;
                while (i > 1) {
                    if ((i & 1) == 0)
                        total += Tree[i + 1];
                    i >>= 1;
                    Tree[i]++;
                }
            }
            return total;
        }

        /// <summary>
        /// One barycenter sweep, down the ranks from the second or up from the one before last: each item with neighbours in the rank
        /// swept from moves to the mean of their places, ties kept in order or, with <paramref name="turnTies"/>, turned; an item with
        /// none keeps its slot.
        /// </summary>
        internal readonly void Sweep(bool down, bool turnTies) {
            Span<int> start = down ? PredStart : SuccStart, list = down ? Pred : Succ, other = down ? From : To;
            for (int step = 1; step <= MaxRank; step++) {
                WorkWatch.Check();
                int r = down ? step : MaxRank - step, s = LayerStart[r], e = LayerStart[r + 1], movable = 0;
                for (int i = s; i < e; i++) {
                    int v = Items[i], sum = 0;
                    for (int k = start[v]; k < start[v + 1]; k++)
                        sum += Pos[other[list[k]]];
                    BarySum[v] = sum;
                    BaryCount[v] = start[v + 1] - start[v];
                    if (BaryCount[v] > 0)
                        Moving[movable++] = v;
                }
                if (movable < 2)
                    continue;
                for (int i = 1; i < movable; i++) {
                    int item = Moving[i], j = i - 1;
                    while (j >= 0 && Before(item, Moving[j], turnTies)) {
                        Moving[j + 1] = Moving[j];
                        j--;
                    }
                    Moving[j + 1] = item;
                }
                int k2 = 0;
                for (int i = s; i < e; i++) {
                    if (BaryCount[Items[i]] > 0)
                        Items[i] = Moving[k2++];
                }
                for (int i = s; i < e; i++)
                    Pos[Items[i]] = i - s;
            }
        }

        /// <summary>Whether <paramref name="a"/> goes before <paramref name="b"/>: a lower barycenter, or the same and before it now (after it, with <paramref name="turnTies"/>).</summary>
        private readonly bool Before(int a, int b, bool turnTies) {
            long left = (long)BarySum[a] * BaryCount[b], right = (long)BarySum[b] * BaryCount[a];
            return left < right || (left == right && (turnTies ? Pos[a] > Pos[b] : Pos[a] < Pos[b]));
        }

        /// <summary>How many pairs of nodes in one rank are not in the order they were given.</summary>
        internal readonly int OutOfOrder() {
            int total = 0;
            for (int r = 0; r <= MaxRank; r++) {
                for (int i = LayerStart[r]; i < LayerStart[r + 1]; i++) {
                    if (Items[i] >= Real)
                        continue;
                    for (int j = i + 1; j < LayerStart[r + 1]; j++)
                        total += Items[j] < Items[i] ? 1 : 0;
                }
            }
            return total;
        }

        /// <summary>Swaps neighbours while that saves crossings, up to eight passes.</summary>
        internal readonly void Transpose() {
            for (int pass = 0; pass < 8; pass++) {
                bool improved = false;
                for (int r = 0; r <= MaxRank; r++) {
                    WorkWatch.Check();
                    int s = LayerStart[r];
                    for (int i = s; i + 1 < LayerStart[r + 1]; i++) {
                        int a = Items[i], b = Items[i + 1];
                        if (Saved(a, b) <= 0)
                            continue;
                        Items[i] = b;
                        Items[i + 1] = a;
                        Pos[b] = i - s;
                        Pos[a] = i + 1 - s;
                        improved = true;
                    }
                }
                if (!improved)
                    break;
            }
        }

        /// <summary>The crossings with <paramref name="a"/> left of <paramref name="b"/> less those with <paramref name="b"/> left of <paramref name="a"/>.</summary>
        private readonly int Saved(int a, int b) {
            int c = 0;
            for (int k = PredStart[a]; k < PredStart[a + 1]; k++) {
                int x = Pos[From[Pred[k]]];
                for (int j = PredStart[b]; j < PredStart[b + 1]; j++) {
                    int y = Pos[From[Pred[j]]];
                    c += x > y ? 1 : y > x ? -1 : 0;
                }
            }
            for (int k = SuccStart[a]; k < SuccStart[a + 1]; k++) {
                int x = Pos[To[Succ[k]]];
                for (int j = SuccStart[b]; j < SuccStart[b + 1]; j++) {
                    int y = Pos[To[Succ[j]]];
                    c += x > y ? 1 : y > x ? -1 : 0;
                }
            }
            return c;
        }
    }
}
