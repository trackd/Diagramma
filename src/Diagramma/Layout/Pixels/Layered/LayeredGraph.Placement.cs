using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Layered;

/// <summary>Placement of one level: bends, ordering, coordinates and segment points, in (cross, rank) coordinates first.</summary>
internal sealed partial class LayeredGraph {
    private const int OrderingRounds = 24;
    /// <summary>The widest gap between edges that share a side of a box.</summary>
    internal float SideStep { get; set; } = 20;

    private struct Vertex {
        /// <summary>The item, or -1 for a bend or a label.</summary>
        internal int Item;
        internal int Rank;
        internal int Order;
        /// <summary>Extent across the ranks, and along them.</summary>
        internal float Breadth, Depth;
        /// <summary>How far the middle of the room lies past <see cref="Cross"/>, toward the high side: a box's one-sided loop room.</summary>
        internal float Lean;
        internal float Cross;
        internal readonly float Low => Cross - (Breadth / 2) + Lean;
        internal readonly float High => Cross + (Breadth / 2) + Lean;
        internal float Desired;
        /// <summary>The room it keeps from its neighbors in its rank, as <see cref="Gap"/> gives it.</summary>
        internal float Gap;
        internal bool Label;
        /// <summary>A bend on the straight way between its edge's points before and after it, left out of a curved route.</summary>
        internal bool OnLine;
    }

    /// <summary>Joins vertices of adjacent ranks; offsets say where on a wide box (a cluster's port) it attaches.</summary>
    private readonly record struct Link(int Upper, int Lower, float UpperOffset, float LowerOffset);

    /// <summary>
    /// One level being placed, or the flat layout. One per thread and reused, its arrays grown and never shrunk, so they
    /// may be longer than what they hold: <see cref="Count"/>, <see cref="LinkCount"/> and <see cref="LayerCount"/> say
    /// how much is in use. A placement keeps nothing in it past <see cref="Place"/>.
    /// </summary>
    private sealed class Workspace {
        internal Vertex[] Vertices = [];
        internal int Count;
        internal Link[] Links = [];
        internal int LinkCount;
        /// <summary>Per link, upper then lower end: attached to a port, so not to be spread.</summary>
        internal bool[] Fixed = [];
        /// <summary>Links grouped by their lower vertex (Above) and by their upper vertex (Below): offsets, then link indices.</summary>
        internal int[] AboveStart = [], Above = [], BelowStart = [], Below = [];
        /// <summary>Scratch of crossing counting: each link's place among all links into its lower layer, and the Fenwick tree.</summary>
        internal int[] Slots = [], Tree = [];
        /// <summary>Per vertex of the flat layout: the cluster it belongs in (-1 for none), kept contiguous in each rank; else null.</summary>
        internal int[]? Groups;
        /// <summary>Per rank, where <see cref="HasHeld"/>: its order is given (Mermaid 13's <c>fixed</c>, ports sorted by their hints), so it is not swept.</summary>
        internal bool[] Held = [];
        internal bool HasHeld;
        internal int[] LayerStart = [], Layers = [];
        internal int LayerCount;

        // Scratch of one placement: per item, its vertex and how far its loops reach; per segment, its first bend; per
        // vertex, a sort key; the first order's search; the rank coordinates and one segment's points.
        internal int[] VertexOf = [], Chains = [], Filled = [], Used = [], Roots = [];
        internal bool[] Seen = [];
        internal readonly Stack<int> Open = new();
        internal float[] Loops = [], LoopLean = [], Keys = [], Start = [], End = [], Shift = [];
        /// <summary>Per rank: 1 where a node sends an edge on, 2 where one receives an edge.</summary>
        internal byte[] RankEnds = [];
        internal readonly List<Vector2> Points = [];
        // Per cluster of a rank being arranged in groups: the sum and count of its members' desired places, and where the first is.
        internal float[] GroupSum = [];
        internal int[] GroupCount = [], GroupFirst = [];
        internal readonly PositionScratch Position = new();

        internal Span<Link> AllLinks => Links.AsSpan(0, LinkCount);
        /// <summary>Every rank's vertices, rank after rank.</summary>
        internal Span<int> AllLayers => Layers.AsSpan(0, Count);
        internal Span<int> Layer(int rank) => Layers.AsSpan(LayerStart[rank], LayerStart[rank + 1] - LayerStart[rank]);
        internal ReadOnlySpan<int> LinksAbove(int vertex) => Above.AsSpan(AboveStart[vertex], AboveStart[vertex + 1] - AboveStart[vertex]);
        internal ReadOnlySpan<int> LinksBelow(int vertex) => Below.AsSpan(BelowStart[vertex], BelowStart[vertex + 1] - BelowStart[vertex]);
        internal bool IsHeld(int rank) => HasHeld && Held[rank];

        internal void Hold(int rank) {
            if (!HasHeld) {
                Steps.Grow(ref Held, LayerCount);
                Array.Clear(Held, 0, LayerCount);
                HasHeld = true;
            }
            Held[rank] = true;
        }

        /// <summary>Starts a placement of up to <paramref name="vertices"/> vertices and exactly <paramref name="links"/> links.</summary>
        internal void Reset(int vertices, int links) {
            Count = 0;
            Steps.Grow(ref Vertices, vertices);
            Steps.Grow(ref Links, links);
            LinkCount = links;
            Steps.Grow(ref Fixed, links * 2);
            Array.Clear(Fixed, 0, links * 2);
            Groups = null;
            HasHeld = false;
        }
    }

    [ThreadStatic]
    private static Workspace? t_work;

    private static Workspace Work => t_work ??= new Workspace();

    private static bool IsVertical(FlowDirection direction) => direction is FlowDirection.Down or FlowDirection.Up;

    private void Place(Level level, Flat? order) {
        bool vertical = IsVertical(level.Direction);
        Span<Segment> segments = CollectionsMarshal.AsSpan(level.Segments)[..^level.Straight];
        int needed = level.Items.Count;
        foreach (Segment segment in segments)
            needed += Bends(segment);
        Vertices += needed;

        Workspace work = Work;
        work.Reset(needed, needed - level.Items.Count + segments.Length);
        Steps.Grow(ref work.VertexOf, _items.Count);
        int[] vertexOf = work.VertexOf;
        int ranks = 1;
        float[] loops = LoopExtents(work, vertical);
        foreach (int index in level.Items) {
            Item item = _items[index];
            vertexOf[index] = work.Count;
            work.Vertices[work.Count++] = new Vertex {
                Item = index,
                Rank = item.Rank,
                Breadth = (vertical ? item.Width : item.Height) + loops[index],
                Lean = work.LoopLean[index],
                Depth = vertical ? item.Height : item.Width,
                Gap = item.Kind == ItemKind.Port ? _spacing.Edge : _spacing.Node,
            };
            ranks = Math.Max(ranks, item.Rank + 1);
        }
        Steps.Grow(ref work.Chains, segments.Length);
        int[] chains = work.Chains;
        int links = 0;
        for (int s = 0; s < segments.Length; s++) {
            Segment segment = segments[s];
            (int top, int bottom) = segment.Flipped ? (segment.To, segment.From) : (segment.From, segment.To);
            int span = _items[bottom].Rank - _items[top].Rank;
            Edge edge = _edges[segment.Edge];
            int labelAt = segment.Common && edge.HasLabel ? LabelRank(_items[top].Rank, span, segment.Flipped) : -1;
            int previous = vertexOf[top];
            float offset = Offset(segment.Edge, top, vertical);
            chains[s] = work.Count;
            for (int rank = _items[top].Rank + 1; rank < _items[bottom].Rank; rank++) {
                bool label = rank == labelAt;
                work.Vertices[work.Count] = new Vertex {
                    Item = -1,
                    Rank = rank,
                    Label = label,
                    Gap = _spacing.Edge,
                    Breadth = !label ? 0 : vertical ? edge.LabelWidth : edge.LabelHeight,
                    Depth = !label ? 0 : vertical ? edge.LabelHeight : edge.LabelWidth,
                };
                work.Links[links++] = new Link(previous, work.Count, offset, 0);
                previous = work.Count++;
                offset = 0;
            }
            work.Links[links++] = new Link(previous, vertexOf[bottom], offset, Offset(segment.Edge, bottom, vertical));
        }
        Group(work, ranks);
        bool[] flipped = Scratch.FlippedLinks(work.LinkCount);
        Steps.Grow(ref Scratch.EndMarks, work.LinkCount * 2);
        bool[] marks = Scratch.EndMarks;
        Array.Clear(marks, 0, work.LinkCount * 2);
        for (int s = 0, link = 0; s < segments.Length; s++) {
            Segment segment = segments[s];
            (int top, int bottom) = segment.Flipped ? (segment.To, segment.From) : (segment.From, segment.To);
            work.Fixed[link * 2] = IsHeld(segment.Edge, top);
            marks[link * 2] = Marked(segment.Edge, top);
            flipped.AsSpan(link, _items[bottom].Rank - _items[top].Rank).Fill(segment.Flipped);
            link += _items[bottom].Rank - _items[top].Rank;
            work.Fixed[(link * 2) - 1] = IsHeld(segment.Edge, bottom);
            marks[(link * 2) - 1] = Marked(segment.Edge, bottom);
        }
        if (order is { Active: true })
            OrderByKeys(order, level, work, segments, chains);
        Crossings += Order(work).Best;
        SpreadSteps(work, vertical);
        Position(work);
        PullToHeld(work);
        AlignLabels(work);
        Settle(work, vertical);
        Snap(work);
        AlignPorts(work);
        if (!Stepped)
            LeaveOutBends(work, segments, chains);
        if (Leaves is { } leaves && vertical && _levels.Count == 1) {
            // Where `Finish` will put them.
            float low = float.PositiveInfinity;
            foreach (ref readonly Vertex vertex in work.Vertices.AsSpan(0, work.Count))
                low = MathF.Min(low, vertex.Low);
            foreach (int index in level.Items)
                At(index).X = work.Vertices[vertexOf[index]].Cross + (_spacing.Margin - low);
            if (_left = leaves())
                return;
        }
        Finish(level, work, segments, chains, vertexOf, vertical);
    }

    /// <summary>Whether an edge has a mark at one of its boxes.</summary>
    private bool Marked(int index, int item) {
        ref readonly Edge edge = ref CollectionsMarshal.AsSpan(_edges)[index];
        return (item == edge.To && (edge.Heads & 1) != 0) || (item == edge.From && (edge.Heads & 2) != 0);
    }

    /// <summary>
    /// Whether a level has no labelled edge and no two edges between the same boxes, so its ranks of boxes follow each other
    /// with no rank between, as in Mermaid 13's layered layout (layered.ts, <c>step</c>): a rank between holds labels, or sets
    /// two edges between the same boxes apart.
    /// </summary>
    private bool SingleStep(ReadOnlySpan<Segment> segments) {
        _pairs.Clear();
        foreach (Segment segment in segments) {
            if ((segment.Common && _edges[segment.Edge].HasLabel) || !_pairs.Add(segment.From < segment.To ? (segment.From, segment.To) : (segment.To, segment.From)))
                return false;
        }
        return true;
    }

    private readonly HashSet<(int, int)> _pairs = [];

    /// <summary>
    /// The rank of the label of an edge from a box at rank <paramref name="top"/> to one <paramref name="span"/> ranks below
    /// (boxes 2 apart, a rank between), as Mermaid 13's layered layout places it (layered.ts, <c>labelRank</c>): halfway. An
    /// edge that passes ranks of boxes has it in one of those, beside the boxes, where it takes no height of its own: the one
    /// halfway, or of the two either side of halfway, the one nearer the box the edge starts from (the lower when it is turned
    /// against the flow). An edge between neighbouring ranks has it in the rank between them.
    /// </summary>
    internal static int LabelRank(int top, int span, bool turned) {
        int half = span / 2, rank = top + half;
        if (span >= 4 && (half & 1) == 1)
            rank += turned ? 1 : -1;
        return rank;
    }

    /// <summary>
    /// The room each box's loops and their labels take beside it (the result), and how far the middle of that room lies
    /// past the box's middle (<see cref="Workspace.LoopLean"/>), as Mermaid 13's <c>reserveLoop</c> (layered/index.ts)
    /// reserves it: a box takes each loop's room on the side it is drawn on, every other loop on the far side, so its middle
    /// moves that way; a cluster takes it on both sides, so the loop stays inside its parent.
    /// </summary>
    private float[] LoopExtents(Workspace work, bool vertical) {
        Steps.Grow(ref work.Loops, _items.Count);
        Steps.Grow(ref work.LoopLean, _items.Count);
        Steps.Grow(ref work.Used, _items.Count);
        float[] extents = work.Loops, lean = work.LoopLean;
        int[] count = work.Used;
        Array.Clear(extents, 0, _items.Count);
        Array.Clear(lean, 0, _items.Count);
        Array.Clear(count, 0, _items.Count);
        foreach (ref readonly Edge edge in CollectionsMarshal.AsSpan(_edges)) {
            if (!edge.IsLoop)
                continue;
            float room = LoopRoom(vertical ? edge.LabelWidth : edge.LabelHeight);
            if (_items[edge.From].Kind == ItemKind.Cluster) {
                extents[edge.From] += 2 * room;
                continue;
            }
            extents[edge.From] += room;
            lean[edge.From] += (count[edge.From]++ & 1) == 0 ? room / 2 : -room / 2;
        }
        return extents;
    }

    private float Offset(int edge, int item, bool vertical) {
        if (!TryGetPort(edge, item, out int port))
            return HeldAt(edge, item) ?? 0;
        Item cluster = _items[item];
        return vertical ? _items[port].Local.X - (cluster.Width / 2) : _items[port].Local.Y - (cluster.Height / 2);
    }

    private static void Group(Workspace work, int ranks) {
        int count = work.Count, links = work.LinkCount;
        Steps.Grow(ref work.AboveStart, count + 1);
        Steps.Grow(ref work.BelowStart, count + 1);
        Array.Clear(work.AboveStart, 0, count + 1);
        Array.Clear(work.BelowStart, 0, count + 1);
        foreach (Link link in work.AllLinks) {
            work.AboveStart[link.Lower + 1]++;
            work.BelowStart[link.Upper + 1]++;
        }
        for (int i = 0; i < count; i++) {
            work.AboveStart[i + 1] += work.AboveStart[i];
            work.BelowStart[i + 1] += work.BelowStart[i];
        }
        Steps.Grow(ref work.Above, links);
        Steps.Grow(ref work.Below, links);
        Steps.Grow(ref work.Filled, count * 2);
        int[] filled = work.Filled;
        Array.Clear(filled, 0, count * 2);
        for (int l = 0; l < links; l++) {
            Link link = work.Links[l];
            work.Above[work.AboveStart[link.Lower] + filled[link.Lower]++] = l;
            work.Below[work.BelowStart[link.Upper] + filled[count + link.Upper]++] = l;
        }

        // First order: depth-first from the top, so connected vertices start near each other. Links are taken in the order they
        // were written, as in Mermaid 13, not yet by where they attach.
        Steps.Grow(ref work.LayerStart, ranks + 1);
        Array.Clear(work.LayerStart, 0, ranks + 1);
        work.LayerCount = ranks;
        for (int i = 0; i < count; i++)
            work.LayerStart[work.Vertices[i].Rank + 1]++;
        for (int rank = 0; rank < ranks; rank++)
            work.LayerStart[rank + 1] += work.LayerStart[rank];
        Steps.Grow(ref work.Layers, count);
        Steps.Grow(ref work.Used, ranks);
        Steps.Grow(ref work.Seen, count);
        Steps.Grow(ref work.Roots, count);
        Span<int> used = work.Used.AsSpan(0, ranks);
        Span<bool> seen = work.Seen.AsSpan(0, count);
        Span<int> roots = work.Roots.AsSpan(0, count);
        used.Clear();
        seen.Clear();
        Stack<int> open = work.Open;
        open.Clear();
        for (int i = 0; i < count; i++)
            roots[work.LayerStart[work.Vertices[i].Rank] + used[work.Vertices[i].Rank]++] = i;
        used.Clear();
        foreach (int root in roots) {
            open.Push(root);
            while (open.TryPop(out int vertex)) {
                if (seen[vertex])
                    continue;
                seen[vertex] = true;
                int rank = work.Vertices[vertex].Rank;
                work.Vertices[vertex].Order = used[rank];
                work.Layers[work.LayerStart[rank] + used[rank]++] = vertex;
                ReadOnlySpan<int> below = work.LinksBelow(vertex);
                for (int i = below.Length - 1; i >= 0; i--)
                    open.Push(work.Links[below[i]].Lower);
            }
        }

        // By where they attach, so crossings between edges of one cluster's ports are seen; ties in link order, which
        // they are filled in.
        for (int i = 0; i < count; i++) {
            ByOffset(work.Links, work.Above.AsSpan(work.AboveStart[i], work.AboveStart[i + 1] - work.AboveStart[i]), upper: false);
            ByOffset(work.Links, work.Below.AsSpan(work.BelowStart[i], work.BelowStart[i + 1] - work.BelowStart[i]), upper: true);
        }
    }

    /// <summary>
    /// Crossing minimization as Mermaid 13's <c>reduceCrossings</c> (core/src/layout/layered/layered.ts): barycenter sweeps
    /// from the first order, keeping the best seen, until four in a row bring no fewer crossings, then neighbor swaps. Small
    /// graphs run it twice, going down first and going up first, and keep the order with fewer crossings, or with as few
    /// the one that keeps more boxes in the order they were written; then its mirror image, where that keeps more so.
    /// </summary>
    private (int Best, int Declared) Order(Workspace work) {
        Steps.Grow(ref work.Tree, work.LinkCount + 1);
        Steps.Grow(ref work.Slots, work.LinkCount);
        int[] tree = work.Tree;
        int declared = Count(work, tree), widest = 0;
        for (int rank = 0; rank < work.LayerCount; rank++)
            widest = Math.Max(widest, work.Layer(rank).Length);
        if (widest < 2)
            return (declared, declared);
        // Groups start contiguous, each where its members are on average (Mermaid 13's `groupArranger`).
        int start = declared;
        if (work.Groups is not null) {
            for (int rank = 0; rank < work.LayerCount; rank++) {
                foreach (int vertex in work.Layer(rank))
                    work.Vertices[vertex].Desired = work.Vertices[vertex].Order;
                ArrangeGroups(work, rank);
            }
            start = Count(work, tree);
        }
        if (start == 0)
            return (0, declared);
        start = Math.Min(start, declared);
        Steps scratch = Scratch;
        int count = work.Count;
        Steps.Grow(ref scratch.Initial, count);
        Steps.Grow(ref scratch.Found, count);
        Steps.Grow(ref scratch.Chosen, count);
        Span<int> initial = scratch.Initial.AsSpan(0, count), found = scratch.Found.AsSpan(0, count), chosen = scratch.Chosen.AsSpan(0, count);
        work.AllLayers.CopyTo(initial);
        initial.CopyTo(chosen);
        bool small = work.Count <= SmallOrder;
        int best = start, chosenOut = int.MaxValue, chosenPlain = int.MaxValue;
        for (int attempt = 0; attempt < (small ? 2 : 1); attempt++) {
            if (attempt > 0) {
                initial.CopyTo(work.Layers);
                NumberAll(work);
            }
            int fewest = start;
            initial.CopyTo(found);
            for (int round = 0, stale = 0; stale < 4 && round < OrderingRounds; round++, stale++) {
                bool down = (round + attempt) % 2 == 0, right = round % 4 >= 2;
                for (int i = 1; i < work.LayerCount; i++) {
                    int rank = down ? i : work.LayerCount - 1 - i;
                    if (work.IsHeld(rank))
                        continue;
                    if (work.Groups is null)
                        Sweep(work, rank, down, right);
                    else
                        SweepGroups(work, rank, down);
                }
                int crossings = Count(work, tree);
                if (crossings < fewest) {
                    fewest = crossings;
                    work.AllLayers.CopyTo(found);
                    stale = 0;
                    if (crossings == 0)
                        break;
                }
            }
            found.CopyTo(work.Layers);
            if (small && fewest > 0) {
                NumberAll(work);
                Transpose(work);
                int crossings = Count(work, tree);
                if (crossings < fewest) {
                    fewest = crossings;
                    work.AllLayers.CopyTo(found);
                }
            }
            int outOfOrder = small ? OutOfOrder(work, _asMermaid) : 0;
            if (small && _asMermaid && attempt > 0 && fewest == best) {
                int plain = OutOfOrder(work, false);
                _ownDiffers |= (plain < chosenPlain) != (outOfOrder < chosenOut);
            }
            if (attempt == 0 || fewest < best || (fewest == best && outOfOrder < chosenOut)) {
                if (small && _asMermaid)
                    chosenPlain = OutOfOrder(work, false);
                best = fewest;
                found.CopyTo(chosen);
                chosenOut = outOfOrder;
            }
        }
        chosen.CopyTo(work.Layers);
        NumberAll(work);
        // The grouped order kept may cross more than the ungrouped start it was measured against.
        if (work.Groups is not null)
            best = Count(work, tree);
        // A drawing and its mirror image cross as often; of the two, the one that keeps more in the written order.
        bool held = Held(work, 0) || Held(work, work.LayerCount - 1);
        if (small && (chosenOut != 0 || (_asMermaid && chosenPlain != 0)) && (!held || (_asMermaid && !work.IsHeld(0) && !work.IsHeld(work.LayerCount - 1)))) {
            for (int rank = 0; rank < work.LayerCount; rank++)
                work.Layer(rank).Reverse();
            NumberAll(work);
            bool more = Count(work, tree) > best, kept = more || OutOfOrder(work, _asMermaid) >= chosenOut;
            if (!more && _asMermaid)
                _ownDiffers |= !held && (OutOfOrder(work, false) >= chosenPlain) != kept;
            if (kept) {
                chosen.CopyTo(work.Layers);
                NumberAll(work);
            }
            else {
                _ownDiffers |= held;
            }
        }
        return (best, declared);

        // A rank of a cluster's ports keeps the ports' order (Mermaid 13's `fixed`).
        bool Held(Workspace work, int rank) {
            foreach (int vertex in work.Layer(rank)) {
                if (work.Vertices[vertex].Item >= 0 && _items[work.Vertices[vertex].Item].Kind == ItemKind.Port)
                    return true;
            }
            return false;
        }
    }

    /// <summary>Mermaid 13's bound on the graphs whose order is sought twice and mirrored: those small enough to read node by node.</summary>
    private const int SmallOrder = 600;

    private static void NumberAll(Workspace work) {
        for (int rank = 0; rank < work.LayerCount; rank++)
            Number(work, rank);
    }

    /// <summary>
    /// How many pairs of boxes in one rank are not in the order they were written (Mermaid 13's <c>outOfOrder</c>): by their
    /// place in the level, as 13 counts them, or by the source.
    /// </summary>
    private static int OutOfOrder(Workspace work, bool byPlace) {
        int total = 0;
        for (int rank = 0; rank < work.LayerCount; rank++) {
            Span<int> layer = work.Layer(rank);
            for (int i = 0; i < layer.Length; i++) {
                int item = work.Vertices[layer[i]].Item;
                if (item < 0)
                    continue;
                for (int j = i + 1; j < layer.Length; j++) {
                    int other = work.Vertices[layer[j]].Item;
                    if (other >= 0 && (byPlace ? layer[j] < layer[i] : other < item))
                        total++;
                }
            }
        }
        return total;
    }

    private static void Number(Workspace work, int rank) {
        Span<int> layer = work.Layer(rank);
        for (int i = 0; i < layer.Length; i++)
            work.Vertices[layer[i]].Order = i;
    }

    /// <summary>One rank by its barycenters; equal ones keep their order, or with <paramref name="right"/> trade it (Mermaid 13's <c>biasRight</c>).</summary>
    private static void Sweep(Workspace work, int rank, bool down, bool right) {
        WorkWatch.Check();
        Span<int> layer = work.Layer(rank);
        foreach (int vertex in layer) {
            ReadOnlySpan<int> links = down ? work.LinksAbove(vertex) : work.LinksBelow(vertex);
            float sum = 0;
            foreach (int link in links) {
                Link l = work.Links[link];
                sum += down
                    ? work.Vertices[l.Upper].Order + Fraction(l.UpperOffset, work.Vertices[l.Upper].Breadth)
                    : work.Vertices[l.Lower].Order + Fraction(l.LowerOffset, work.Vertices[l.Lower].Breadth);
            }
            work.Vertices[vertex].Desired = links.IsEmpty ? -1 : sum / links.Length;
        }
        // Vertices with neighbors are sorted into the slots such vertices hold; the rest stay where they are.
        int[]? rented = layer.Length <= 256 ? null : ArrayPool<int>.Shared.Rent(layer.Length);
        Span<int> movable = rented is null ? stackalloc int[layer.Length] : rented.AsSpan(0, layer.Length);
        int count = 0;
        foreach (int vertex in layer) {
            if (work.Vertices[vertex].Desired >= -0.75f)
                movable[count++] = vertex;
        }
        movable = movable[..count];
        if (count > 32)
            SortByDesired(movable, work.Vertices, right);
        else
            SortTotal(movable, new ByDesired(work.Vertices, right));
        int next = 0;
        for (int i = 0; i < layer.Length; i++) {
            if (work.Vertices[layer[i]].Desired >= -0.75f)
                layer[i] = movable[next++];
        }
        if (rented is not null)
            ArrayPool<int>.Shared.Return(rented);
        Number(work, rank);
        static float Fraction(float offset, float breadth) {
            return breadth > 0 ? offset / breadth : 0;
        }
    }

    /// <summary>
    /// Sorts by a comparer that leaves no two items equal, so any sort gives the same order: a short span by insertion,
    /// which does not box the comparer as <see cref="MemoryExtensions.Sort{T, TComparer}(Span{T}, TComparer)"/> does.
    /// </summary>
    private static void SortTotal<T, TComparer>(Span<T> span, TComparer comparer) where TComparer : struct, IComparer<T> {
        if (span.Length > 32) {
            span.Sort(comparer);
            return;
        }
        for (int i = 1; i < span.Length; i++) {
            T item = span[i];
            int j = i;
            for (; j > 0 && comparer.Compare(span[j - 1], item) > 0; j--)
                span[j] = span[j - 1];
            span[j] = item;
        }
    }

    /// <summary>
    /// Sorts many vertices as <see cref="ByDesired"/> does, by one number that holds both: the bits of the position, made to rise with
    /// it, above those of the order. No two are equal.
    /// </summary>
    private static void SortByDesired(Span<int> span, Vertex[] vertices, bool right) {
        ulong[] rented = ArrayPool<ulong>.Shared.Rent(span.Length);
        Span<ulong> keys = rented.AsSpan(0, span.Length);
        bool sorted = true;
        for (int i = 0; i < span.Length; i++) {
            ref readonly Vertex vertex = ref vertices[span[i]];
            // Adding zero turns -0 into 0, which it equals.
            uint bits = BitConverter.SingleToUInt32Bits(vertex.Desired + 0f);
            bits = (bits >> 31) != 0 ? ~bits : bits | 0x8000_0000;
            keys[i] = ((ulong)bits << 32) | (uint)(right ? ~vertex.Order : vertex.Order);
            sorted &= i == 0 || keys[i - 1] < keys[i];
        }
        if (!sorted)
            keys.Sort(span);
        ArrayPool<ulong>.Shared.Return(rented);
    }

    /// <summary>By desired position, then by current order (reversed with <c>right</c>), so equal vertices trade places only when asked.</summary>
    private readonly struct ByDesired(Vertex[] vertices, bool right) : IComparer<int> {
        public int Compare(int x, int y) {
            int order = vertices[x].Desired.CompareTo(vertices[y].Desired);
            return order != 0 ? order : right ? vertices[y].Order.CompareTo(vertices[x].Order) : vertices[x].Order.CompareTo(vertices[y].Order);
        }
    }

    /// <summary>Swaps neighbors while that removes crossings.</summary>
    private static void Transpose(Workspace work) {
        bool improved = true;
        for (int pass = 0; improved && pass < 8; pass++) {
            improved = false;
            for (int rank = 0; rank < work.LayerCount; rank++) {
                if (work.IsHeld(rank))
                    continue;
                WorkWatch.Check();
                Span<int> layer = work.Layer(rank);
                for (int i = 0; i + 1 < layer.Length; i++) {
                    int left = layer[i], right = layer[i + 1];
                    if (work.Groups is not null && work.Groups[left] != work.Groups[right])
                        continue;
                    int kept = Pair(work, left, right), swapped = Pair(work, right, left);
                    if (swapped >= kept)
                        continue;
                    (layer[i], layer[i + 1]) = (right, left);
                    (work.Vertices[left].Order, work.Vertices[right].Order) = (i + 1, i);
                    improved = true;
                }
            }
        }

        static int Pair(Workspace work, int left, int right) {
            int crossings = 0;
            foreach (int a in work.LinksAbove(left)) {
                foreach (int b in work.LinksAbove(right))
                    crossings += Behind(work, work.Links[a].Upper, work.Links[a].UpperOffset, work.Links[b].Upper, work.Links[b].UpperOffset);
            }
            foreach (int a in work.LinksBelow(left)) {
                foreach (int b in work.LinksBelow(right))
                    crossings += Behind(work, work.Links[a].Lower, work.Links[a].LowerOffset, work.Links[b].Lower, work.Links[b].LowerOffset);
            }
            return crossings;
        }

        static int Behind(Workspace work, int a, float aOffset, int b, float bOffset) {
            return (a == b ? aOffset > bOffset : work.Vertices[a].Order > work.Vertices[b].Order) ? 1 : 0;
        }
    }

    /// <summary>Crossings between adjacent layers: inversions counted with a Fenwick tree over the ends of the lower layer.</summary>
    private static int Count(Workspace work, int[] tree) {
        int total = 0;
        for (int rank = 0; rank + 1 < work.LayerCount; rank++) {
            int size = 0;
            foreach (int vertex in work.Layer(rank + 1)) {
                float last = float.NaN;
                foreach (int link in work.LinksAbove(vertex)) {
                    if (work.Links[link].LowerOffset != last)
                        size++;
                    last = work.Links[link].LowerOffset;
                    work.Slots[link] = size;
                }
            }
            Array.Clear(tree, 0, size + 1);
            int seen = 0;
            foreach (int vertex in work.Layer(rank)) {
                ReadOnlySpan<int> links = work.LinksBelow(vertex);
                for (int start = 0, end; start < links.Length; start = end) {
                    float offset = work.Links[links[start]].UpperOffset;
                    for (end = start; end < links.Length && work.Links[links[end]].UpperOffset == offset; end++) {
                        int notGreater = 0;
                        for (int i = work.Slots[links[end]]; i > 0; i &= i - 1)
                            notGreater += tree[i];
                        total += seen - notGreater;
                    }
                    foreach (int link in links[start..end]) {
                        for (int i = work.Slots[link]; i <= size; i += i & -i)
                            tree[i]++;
                        seen++;
                    }
                }
            }
        }
        return total;
    }

    /// <summary>
    /// Sorts the links of one vertex by where they attach to it, ties in link order: a total order, so this gives what any
    /// sort would. Mostly they are few and in order already, so an insertion sort; a cluster many edges enter has thousands.
    /// </summary>
    private static void ByOffset(Link[] links, Span<int> span, bool upper) {
        if (span.Length > 32) {
            span.Sort(new ByEnd(links, upper));
            return;
        }
        var ends = new ByEnd(links, upper);
        for (int i = 1; i < span.Length; i++) {
            int link = span[i], j = i;
            for (; j > 0 && ends.Compare(span[j - 1], link) > 0; j--)
                span[j] = span[j - 1];
            span[j] = link;
        }
    }

    private readonly struct ByEnd(Link[] links, bool upper) : IComparer<int> {
        public int Compare(int x, int y) {
            int order = upper ? links[x].UpperOffset.CompareTo(links[y].UpperOffset) : links[x].LowerOffset.CompareTo(links[y].LowerOffset);
            return order != 0 ? order : x.CompareTo(y);
        }
    }

    /// <summary>
    /// Keeps the free ends on one side of a box at least <paramref name="gap"/> from the ends held on a port into a cluster's
    /// content, whichever way either runs, as Mermaid 13's <c>settle</c> does (layered.ts): a line that ends at a cluster and
    /// one that runs on to something in it have different ends, so they never share a stub.
    /// </summary>
    private static void KeepFromHeld(Workspace work, int vertex, bool above, float span, float gap) {
        bool any = false;
        foreach (int link in above ? work.LinksAbove(vertex) : work.LinksBelow(vertex))
            any |= work.Fixed[(link * 2) + (above ? 1 : 0)];
        if (!any)
            return;
        Steps scratch = Scratch;
        scratch.Sides.Clear();
        scratch.SideLinks.Clear();
        scratch.SideRoom.Clear();
        int most = AddRuns(work, vertex, above, span, gap);
        Steps.Grow(ref scratch.Wanted, most);
        Steps.Grow(ref scratch.Placed, most);
        Steps.Grow(ref scratch.Sum, most);
        Steps.Grow(ref scratch.Count, most);
        foreach (EndRun run in scratch.Sides) {
            ReadOnlySpan<int> links = CollectionsMarshal.AsSpan(scratch.SideLinks).Slice(run.Start, run.Count);
            Span<float> wanted = scratch.Wanted.AsSpan(0, run.Count), offsets = scratch.Placed.AsSpan(0, run.Count);
            for (int j = 0; j < links.Length; j++)
                wanted[j] = offsets[j] = End(work, links[j], above);
            FitRun(work, run, links, wanted, offsets);
        }
    }

    private static float Separation(in Vertex left, in Vertex right) =>
        ((left.Breadth + right.Breadth) / 2) + left.Lean - right.Lean + ((Gap(left) + Gap(right)) / 2);

    /// <summary>Bends, labels and ports keep the edge spacing from their neighbors, boxes the node spacing; set as vertices are made.</summary>
    private static float Gap(in Vertex vertex) => vertex.Gap;

    /// <summary>
    /// How far each rank moves for <see cref="HeadRoom"/>, as Mermaid 13's layered engine moves a rank that holds labels and
    /// bends only (core/src/layout/layered/layered.ts, D682): where every label's edge has its head at the same one end, the
    /// rank sits half the head room nearer the other end, by at most half the gap on that side.
    /// </summary>
    private float[] LabelShifts(Workspace work, ReadOnlySpan<Segment> segments, int[] chains, int rows) {
        Steps.Grow(ref work.Shift, rows);
        Steps.Grow(ref work.Seen, rows);
        float[] shift = work.Shift;
        Span<bool> boxed = work.Seen.AsSpan(0, rows);
        shift.AsSpan(0, rows).Clear();
        boxed.Clear();
        foreach (Vertex vertex in work.Vertices.AsSpan(0, work.Count)) {
            if (vertex.Item >= 0)
                boxed[vertex.Rank] = true;
        }
        // 1: the heads are on the later ranks' side, so the labels move to the earlier; 2: the other way; 3: both, so they stay.
        for (int s = 0; s < segments.Length; s++) {
            Segment segment = segments[s];
            (int top, int bottom) = segment.Flipped ? (segment.To, segment.From) : (segment.From, segment.To);
            int bends = _items[bottom].Rank - _items[top].Rank - 1;
            if (bends <= 0)
                continue;
            foreach (Vertex bend in work.Vertices.AsSpan(chains[s], bends)) {
                if (!bend.Label)
                    continue;
                int heads = _edges[segment.Edge].Heads;
                int side = heads is 1 or 2 ? heads == 2 != segment.Flipped ? 2 : 1 : 3;
                shift[bend.Rank] = (int)shift[bend.Rank] | side;
            }
        }
        float most = MathF.Min(HeadRoom / 2, _spacing.Rank / 4);
        for (int rank = 0; rank < rows; rank++)
            shift[rank] = boxed[rank] ? 0 : shift[rank] switch { 1 => -most, 2 => most, _ => 0 };
        return shift;
    }

    /// <summary>
    /// For each node and cluster of <paramref name="level"/>: 1 in a rank whose boxes only send edges on to later ranks, 2 in one
    /// whose boxes only receive them from earlier ranks, else 0. Mermaid 13's layered engine stands the first kind of rank on one
    /// line and hangs the second from one (core/src/layout/layered/layered.ts, <c>arrives</c> and <c>leaves</c>), so the edges of
    /// boxes of different heights set out from, or arrive at, the same level.
    /// </summary>
    private byte[] SidesOfRanks(Level level, Workspace work, ReadOnlySpan<Segment> segments, int rows) {
        Steps.Grow(ref work.RankEnds, rows);
        Span<byte> ends = work.RankEnds.AsSpan(0, rows);
        ends.Clear();
        foreach (ref readonly Segment segment in segments) {
            (int top, int bottom) = segment.Flipped ? (segment.To, segment.From) : (segment.From, segment.To);
            // An edge between a cluster and its own content ranks nothing in Mermaid 13.
            if (_items[bottom].Rank <= _items[top].Rank || _edges[segment.Edge].Own)
                continue;
            if (_items[top].Kind != ItemKind.Port)
                ends[_items[top].Rank] |= 1;
            if (_items[bottom].Kind != ItemKind.Port)
                ends[_items[bottom].Rank] |= 2;
        }
        byte[] sides = ArrayPool<byte>.Shared.Rent(_items.Count);
        sides.AsSpan(0, _items.Count).Clear();
        foreach (int index in level.Items) {
            if (_items[index].Kind != ItemKind.Port && ends[_items[index].Rank] is 1 or 2)
                sides[index] = ends[_items[index].Rank];
        }
        return sides;
    }

    /// <summary>Rank coordinates, the level's size, item positions and segment points, turned into the level's direction.</summary>
    /// <summary>The room between a rank of border ports alone and the boxes (Mermaid 13's <c>portSep</c>, units.ts).</summary>
    internal const float PortSep = 20;

    /// <summary>How many times the usual height a gap grows to at most, for curves that cross (Mermaid 13's <c>MAX_GAP</c>).</summary>
    private const float MostGap = 3;

    /// <summary>How steep the straight lines across a gap are at least, while it may grow (Mermaid 13's <c>MIN_SLOPE</c>).</summary>
    private const float LeastSlope = 0.125f;

    private void Finish(Level level, Workspace work, Span<Segment> segments, int[] chains, int[] vertexOf, bool vertical) {
        int rows = work.LayerCount;
        Steps.Grow(ref work.Start, rows);
        Steps.Grow(ref work.End, rows);
        float[] start = work.Start, end = work.End;
        float position = 0;
        bool first = true;
        Steps? steps = Stepped || Curved ? PlanSteps(level, work, segments, chains, vertexOf) : null;
        float[]? need = steps is not null && HasEndRooms ? RoomForEnds(segments, steps, rows, vertical) : null;
        float[]? shift = HeadRoom > 0 ? LabelShifts(work, segments, chains, rows) : null;
        float moved = 0;
        int held = -1;
        float low = float.PositiveInfinity, high = float.NegativeInfinity;
        // A rank of the cluster's border ports alone keeps 13.0.0's portSep from the boxes (layered.ts, portOnly).
        bool startPorts = rows > 1 && work.Layer(0).Length > 0, endPorts = rows > 1 && work.Layer(rows - 1).Length > 0;
        foreach (int index in work.Layer(0))
            startPorts &= work.Vertices[index].Item >= 0 && _items[work.Vertices[index].Item].Kind == ItemKind.Port;
        foreach (int index in work.Layer(rows - 1))
            endPorts &= work.Vertices[index].Item >= 0 && _items[work.Vertices[index].Item].Kind == ItemKind.Port;
        if (Curved) {
            // Which curves need a level depends on how high the gaps are to begin with.
            PlaceRanks(grow: false);
            Steps.Grow(ref steps!.Tall, rows);
            Array.Clear(steps.Tall, 0, rows);
            if (Linear) {
                foreach (ref readonly Link link in work.Links.AsSpan(0, work.LinkCount)) {
                    float across = MathF.Abs(work.Vertices[link.Upper].Cross + link.UpperOffset - work.Vertices[link.Lower].Cross - link.LowerOffset);
                    ref float widest = ref steps.Tall[work.Vertices[link.Upper].Rank];
                    widest = MathF.Max(widest, across * LeastSlope);
                }
            }
            else {
                AssignTracks(steps, start.AsSpan(0, rows), end.AsSpan(0, rows));
            }
        }
        PlaceRanks(grow: steps is not null);
        if (low > high)
            low = high = 0;

        Item cluster = level.Cluster < 0 ? default : _items[level.Cluster];
        Insets actual = level.Cluster < 0 ? new(_spacing.Margin, _spacing.Margin, _spacing.Margin, _spacing.Margin) : cluster.Insets;
        // Insets as (cross low, rank low, cross high, rank high) in the level's direction.
        Insets insets = level.Direction switch {
            FlowDirection.Down => actual,
            FlowDirection.Up => new(actual.Left, actual.Bottom, actual.Right, actual.Top),
            FlowDirection.Right => new(actual.Top, actual.Left, actual.Bottom, actual.Right),
            _ => new(actual.Top, actual.Right, actual.Bottom, actual.Left),
        };
        float crossShift = insets.Left - low, rankShift = insets.Top;
        float crossSize = high - low + insets.Left + insets.Right;
        float rankSize = position + insets.Top + insets.Bottom;
        if (vertical && crossSize < cluster.MinWidth) {
            crossShift += (cluster.MinWidth - crossSize) / 2;
            crossSize = cluster.MinWidth;
        }
        else if (!vertical && rankSize < cluster.MinWidth) {
            rankShift += (cluster.MinWidth - rankSize) / 2;
            rankSize = cluster.MinWidth;
        }
        float width = vertical ? crossSize : rankSize, height = vertical ? rankSize : crossSize;
        if (level.Cluster < 0) {
            (Width, Height) = (width, height);
        }
        else {
            At(level.Cluster).Width = width;
            At(level.Cluster).Height = height;
        }

        FlowDirection direction = level.Direction;
        Vector2 Turn(float cross, float rank) {
            return direction switch {
                FlowDirection.Down => new(cross, rank),
                FlowDirection.Up => new(cross, height - rank),
                FlowDirection.Right => new(rank, cross),
                _ => new(width - rank, cross),
            };
        }

        byte[] sides = SidesOfRanks(level, work, segments, rows);
        foreach (int index in level.Items) {
            ref Item item = ref At(index);
            Vertex vertex = work.Vertices[vertexOf[index]];
            float rank = item.Kind == ItemKind.Port ? (item.Entry ? 0 : rankSize) : Middle(index, item.Rank, vertex.Depth);
            item.Local = Turn(vertex.Cross + crossShift, rank);
        }

        List<Vector2> points = work.Points;
        for (int s = 0; s < segments.Length; s++) {
            ref Segment segment = ref segments[s];
            (int top, int bottom) = segment.Flipped ? (segment.To, segment.From) : (segment.From, segment.To);
            int bends = _items[bottom].Rank - _items[top].Rank - 1;
            ReadOnlySpan<Vertex> chain = work.Vertices.AsSpan(chains[s], bends);
            points.Clear();
            // Each segment has one link more than bends, and they were made in this order.
            int firstLink = chains[s] - level.Items.Count + s;
            if (steps is not null && steps.First[s] < steps.First[s + 1]) {
                StepRoute(s, segment.Edge, top, bottom, chain, firstLink, bends);
                if (segment.Flipped)
                    points.Reverse();
                segment.Start = _local.Count;
                segment.Count = points.Count;
                foreach (Vector2 point in points)
                    _local.Add(Turn(point.X, point.Y));
                continue;
            }
            End(segment.Edge, top, work.Links[firstLink].UpperOffset, false);
            foreach (Vertex bend in chain) {
                if (bend.OnLine)
                    continue;
                float cross = bend.Cross + crossShift, inset = Inset(bend), from = start[bend.Rank] + rankShift + inset, to = end[bend.Rank] + rankShift - inset;
                points.Add(new(cross, from));
                if (bend.Label) {
                    float middle = (from + to) / 2;
                    points.Add(new(cross, middle));
                    EdgeAt(segment.Edge).Label = Turn(cross, middle);
                }
                if (to > from)
                    points.Add(new(cross, to));
            }
            End(segment.Edge, bottom, work.Links[firstLink + bends].LowerOffset, true);
            if (segment.Flipped)
                points.Reverse();
            segment.Start = _local.Count;
            segment.Count = points.Count;
            foreach (Vector2 point in points)
                _local.Add(Turn(point.X, point.Y));
        }
        // An edge without bends (Mermaid 13's `direct`) runs from border to border, its label halfway.
        foreach (ref Segment segment in CollectionsMarshal.AsSpan(level.Segments)[^level.Straight..]) {
            Vector2 from = Border(segment.Edge, segment.From, entering: segment.Flipped), to = Border(segment.Edge, segment.To, entering: !segment.Flipped);
            segment.Start = _local.Count;
            segment.Count = 2;
            _local.Add(from);
            _local.Add(to);
            if (segment.Common && _edges[segment.Edge].HasLabel)
                EdgeAt(segment.Edge).Label = (from + to) / 2;
        }
        ArrayPool<byte>.Shared.Return(sides);
        return;

        Vector2 Border(int edge, int index, bool entering) {
            Item item = _items[index];
            Vertex vertex = work.Vertices[vertexOf[index]];
            float cross = vertex.Cross + crossShift + Offset(edge, index, vertical);
            return Turn(cross, item.Kind == ItemKind.Port ? item.Entry ? 0 : rankSize
                : Middle(index, item.Rank, vertex.Depth) + ((entering ? -1 : 1) * vertex.Depth / 2));
        }

        void PlaceRanks(bool grow) {
            (position, moved, held, first) = (0, 0, -1, true);
            for (int rank = 0; rank < rows; rank++) {
                float depth = 0;
                bool content = false;
                foreach (int index in work.Layer(rank)) {
                    Vertex vertex = work.Vertices[index];
                    depth = Math.Max(depth, vertex.Depth);
                    content |= vertex.Item < 0 || _items[vertex.Item].Kind != ItemKind.Port;
                    low = Math.Min(low, vertex.Low);
                    high = Math.Max(high, vertex.High);
                }
                if (content) {
                    if (!first) {
                        position += GapAbove(rank, grow);
                        // A rank of labels sits nearer the ends without a head; the rank after it keeps its place.
                        if (shift is not null) {
                            position += shift[rank] - moved;
                            moved = shift[rank];
                        }
                    }
                    else if (startPorts) {
                        position += GapAbove(rank, grow);
                    }

                    first = false;
                }
                else if (rank == rows - 1 && endPorts && !first) {
                    position += GapAbove(rank, grow);
                }
                // A gap grows to hold its tracks (Mermaid 13's `gapUnder`) and its end labels (`roomForEnds`).
                if (grow && !steps!.Empty[rank]) {
                    if (held >= 0)
                        position += MathF.Max(0, MathF.Max(GapRoom(held), need?[held] ?? 0) - (position - end[held]));
                    held = rank;
                }
                start[rank] = position;
                position += depth;
                end[rank] = position;
            }
        }

        // The usual gap above a rank. The ports of a cluster's border are as many ranks from the boxes as two ranks of boxes
        // from each other, and share their own, smaller room among them (Mermaid 13's `usual`).
        float GapAbove(int rank, bool grow) {
            int step = level.Single ? 1 : 2;
            float boxes = _spacing.Rank / step;
            float usual = (startPorts && rank <= step) || (endPorts && rank >= rows - step) ? PortSep / step : boxes;
            return grow && Linear ? MathF.Max(usual, MathF.Min(MostGap * boxes, steps!.Tall[rank - 1])) : usual;
        }

        // A curve's bend beside labels keeps to the middle half of its rank, which leaves the curves on either side more room.
        float Inset(in Vertex bend) {
            return Curved && !bend.Label && steps!.Between[bend.Rank] ? (end[bend.Rank] - start[bend.Rank]) / 4 : 0;
        }

        // How high the gap below a rank must be for its tracks or levels, or for curves that cross.
        float GapRoom(int rank) {
            return Linear ? 0 : !Curved ? OrthogonalRoutes.TrackRoom(steps!.Tracks[rank], steps.Marked[rank], HeadRoom, steps.TopRoom[rank], steps.BottomRoom[rank])
            : steps!.Tracks[rank] > 0 ? OrthogonalRoutes.LevelRoom(steps.Tracks[rank]) : MathF.Min(MostGap * _spacing.Rank, steps.Tall[rank]);
        }

        // The middle of a box's rank, or of the cluster's first or last inner rank beside which it sits.
        float Middle(int index, int rank, float depth) {
            float middle = ((start[rank] + end[rank]) / 2) + rankShift;
            if (sides[index] is not (1 or 2))
                return middle;
            float slack = (end[rank] - start[rank] - depth) / 2;
            return sides[index] == 1 ? middle + slack : middle - slack;
        }

        // A stepped segment: from inside the top box along the flow, across each gap on its track where it does not run
        // straight, through the bends in ranks that hold more than bends, into the bottom box.
        void StepRoute(int s, int edge, int top, int bottom, ReadOnlySpan<Vertex> chain, int firstLink, int bends) {
            int piece = steps.First[s];
            StepEnd(edge, top, work.Links[firstLink].UpperOffset, false);
            foreach (Vertex bend in chain) {
                if (steps.Empty[bend.Rank])
                    continue;
                Across(piece++);
                float cross = bend.Cross + crossShift, inset = Inset(bend), from = start[bend.Rank] + rankShift + inset, to = end[bend.Rank] + rankShift - inset;
                points.Add(new(cross, from));
                if (bend.Label) {
                    float middle = (from + to) / 2;
                    points.Add(new(cross, middle));
                    EdgeAt(edge).Label = Turn(cross, middle);
                }
                if (to > from)
                    points.Add(new(cross, to));
            }
            Across(piece);
            StepEnd(edge, bottom, work.Links[firstLink + bends].LowerOffset, true);
        }

        void Across(int piece) {
            int track = steps.Track[piece];
            if (track == -1)
                return;
            int upper = steps.Rank[piece], lower = steps.Lower[piece];
            if (Curved) {
                float level = OrthogonalRoutes.LevelAt(end[upper] + rankShift, start[lower] + rankShift, steps.Levels[piece], track >= 0 ? track : -track - 3);
                points.Add(new(steps.From[piece] + crossShift, level));
                if (track >= 0)
                    points.Add(new(steps.To[piece] + crossShift, level));
                return;
            }
            float y = OrthogonalRoutes.TrackAt(end[upper] + rankShift, start[lower] + rankShift, steps.Tracks[upper], track, steps.Marked[upper], HeadRoom, steps.TopRoom[upper], steps.BottomRoom[upper]);
            points.Add(new(steps.From[piece] + crossShift, y));
            points.Add(new(steps.To[piece] + crossShift, y));
        }

        // A stepped segment's end: inside its box, or on a port.
        void StepEnd(int edge, int index, float offset, bool entering) {
            Item item = _items[index];
            Vertex vertex = work.Vertices[vertexOf[index]];
            float cross = vertex.Cross + offset + crossShift;
            if (item.Kind == ItemKind.Port) {
                points.Add(new(cross, item.Entry ? 0 : rankSize));
                return;
            }
            float middle = Middle(index, item.Rank, vertex.Depth);
            float sign = entering ? -1 : 1;
            float depth = vertex.Depth / 2;
            Vector2 end = new(cross, Curved || IsHeld(edge, index) ? middle + (sign * depth) : middle);
            // A curve is cut where its last leg meets the outline, which on a slant would bring parted ends together again, so
            // these run straight on to the oval, the only shape with curves that has them.
            if (Curved && (item.Parted & (entering ? 1 : 2)) != 0) {
                float aside = 2 * offset / vertex.Breadth;
                Vector2 meets = new(cross, middle + (sign * depth * MathF.Sqrt(MathF.Max(0, 1 - (aside * aside)))));
                points.Add(entering ? end : meets);
                end = entering ? meets : end;
            }
            points.Add(end);
        }

        // A segment's end: from inside the box straight out to a short approach point, or a port.
        void End(int edge, int index, float offset, bool entering) {
            Item item = _items[index];
            Vertex vertex = work.Vertices[vertexOf[index]];
            float cross = vertex.Cross + offset + crossShift;
            float rowEdge = (entering ? start[item.Rank] : end[item.Rank]) + rankShift;
            float sign = entering ? -1 : 1;
            if (item.Kind == ItemKind.Port) {
                points.Add(new(cross, item.Entry ? 0 : rankSize));
                return;
            }
            if (Curved) {
                StepEnd(edge, index, offset, entering);
                return;
            }
            float middle = Middle(index, item.Rank, vertex.Depth);
            float border = middle + (sign * vertex.Depth / 2);
            Vector2 inside = new(cross, IsHeld(edge, index) ? border : middle);
            Vector2 outside = new(cross, MathF.Abs(rowEdge - border) > 1 ? rowEdge + (sign * Approach) : border + (sign * Approach));
            if (entering) {
                points.Add(outside);
                points.Add(inside);
            }
            else {
                points.Add(inside);
                points.Add(outside);
            }
        }
    }
}
