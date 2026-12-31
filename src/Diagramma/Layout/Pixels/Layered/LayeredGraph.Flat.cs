using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Layered;

/// <summary>
/// Order across clusters, as Mermaid 13's compound layout settles it (core/src/layout/layered/compound.ts and
/// compound-layer.ts): a flat layout of every box, clusters kept contiguous in each rank, gives each box and cluster a
/// place across the flow (<c>flatLayout</c>, its <c>key</c>) and each cluster's far ports a hint (<c>farHint</c>); each
/// level starts from that order (<c>chooseOrder</c>, which keeps a level's own order where that crosses less), and ports
/// on a cluster's far side then follow where their routes turn outside it (<c>refinePortOrder</c>).
/// </summary>
internal sealed partial class LayeredGraph {
    /// <summary>Mermaid 13's bounds on the graphs whose levels are laid out more than once (<c>isOrdered</c>).</summary>
    private const int MaxOrderedPorts = 400, MaxOrderedEdges = 500;
    /// <summary>How many more crossings than the flat layout's the flat order may leave before a level's own is tried.</summary>
    private const float FlatSlack = 1.5f;
    private const int FlatSpare = 4;
    /// <summary>How much the place at the next rank counts in a far port's hint: it only breaks ties.</summary>
    private const float NextRankWeight = 1e-6f;
    /// <summary>Crossings this close to a box two edges share are those edges fanning in or out (Mermaid 13's <c>fan</c>).</summary>
    internal const float Fan = 24;

    /// <summary>
    /// The order across clusters of one layout, kept apart from the graph so a drawing without it carries none of it. One
    /// per thread and reused: a layout lays out on one thread, and nothing keeps it past <see cref="ArrangeLevels"/>.
    /// </summary>
    internal sealed class Flat {
        /// <summary>In use by a layout on this thread.</summary>
        internal bool Busy;
        /// <summary>Per item: its place across the flow in the flat layout, a cluster's the mean of its boxes'; NaN for none.</summary>
        internal float[] Key = [];
        /// <summary>Whether levels start from <see cref="Key"/> (Mermaid 13's <c>keyed</c>).</summary>
        internal bool Keyed;
        /// <summary>Crossings the flat layout leaves.</summary>
        internal int Crossings;
        /// <summary>Per cluster: the last flat rank its boxes take.</summary>
        internal int[] LastRank = [];
        /// <summary>Per edge between two boxes: its points in the flat layout, rank and place, from <see cref="Start"/>; -1 for none.</summary>
        internal int[] Start = [], Count = [];
        internal readonly List<(int Rank, float Cross)> Points = [];
        /// <summary>Per port: where its route turns outside its cluster, once <see cref="Hinted"/> (0 where it has none).</summary>
        internal float[] Hint = [];
        internal bool Hinted;
        /// <summary>The hints of the placement kept in <see cref="t_turned"/>.</summary>
        internal float[] KeptHint = [];
        /// <summary>Per port: its edge, times two, plus one where the edge leaves the cluster there.</summary>
        internal int[] Ports = [];
        /// <summary>The edges as ranking left them, to lay out again from.</summary>
        internal Edge[] Given = [];
        internal readonly List<(float At, float Hint)> Seen = [];
        /// <summary>Per route point: the bounds of the piece that ends there, for <see cref="RouteCrossings"/>.</summary>
        internal Vector2[] Low = [], High = [];
        /// <summary>Per route point, the edge of that piece; the pieces, and where each starts along the flow, in that order.</summary>
        internal int[] PieceEdge = [], PieceAt = [];
        internal float[] PieceKey = [];

        // Scratch of the flat layout: per item, its box (or -1); per box, its item, rank and finishing order; per flat edge,
        // its edge, ends, whether it is turned, its upper
        // box and first bend; per vertex, its cluster; per item, the sum and count of its boxes' places.
        internal int[] Leaf = [], Boxes = [], Ranks = [], Finished = [];
        internal readonly List<int> Edges = [];
        internal GraphConnection[] Connections = [];
        internal bool[] Back = [];
        internal int[] Tops = [], Chains = [], Groups = [], Counts = [];
        internal float[] Sums = [];

        /// <summary>Levels are not laid out as they would be without the order across clusters.</summary>
        internal bool Active => Keyed || Hinted;
        internal int EdgeOf(int port) => Ports[port] >> 1;
        internal bool Leaves(int port) => (Ports[port] & 1) != 0;
    }

    [ThreadStatic]
    private static Flat? t_flat;

    /// <summary>Everything a placement writes, to go back to one (Mermaid 13's <c>snapshot</c> and <c>restore</c>).</summary>
    /// <summary>One per thread and reused: a layout keeps at most one placement at a time beside <see cref="t_turned"/>.</summary>
    private sealed class Placed {
        internal Item[] Items = [];
        internal Edge[] Edges = [];
        internal readonly List<Vector2> Routes = [], Local = [];
        internal (int Start, int Count)[] Segments = [];
        internal float Width, Height;
        internal int Crossings, Vertices;
    }

    [ThreadStatic]
    private static Placed? t_placed;
    /// <summary>The placement with clusters turned, while the one without is made.</summary>
    [ThreadStatic]
    private static Placed? t_turned;

    private static T[] Fit<T>(T[] buffer, int count) => buffer.Length >= count ? buffer : new T[Math.Max(count, buffer.Length * 2)];

    /// <summary>Ranks are known: places the levels, in Mermaid 13's order across clusters where the graph is small enough.</summary>
    private void ArrangeLevels(FlowDirection direction) {
        // As Mermaid 13's compound-levels.ts budgetPorts, which passes over the links of a cluster to its own content.
        int ports = -_ownPorts;
        foreach (Item item in _items)
            ports += item.Kind == ItemKind.Port ? 1 : 0;
        bool ordered = ports > 1 && ports <= MaxOrderedPorts && _edges.Count <= MaxOrderedEdges;
        if (!ordered) {
            MakeRoomForMarks();
            PlaceLevels(null);
            return;
        }
        bool flat = _levels.Count > 1;
        foreach (Level level in _levels)
            flat &= level.Direction == direction;
        Flat order = t_flat ??= new Flat();
        if (order.Busy)
            order = new Flat();
        order.Busy = true;
        try {
            ArrangeOrdered(order, flat);
            // With every box at Mermaid 13's size the order is Mermaid 13's; a box that grows for its marks grows only then.
            if (MakeRoomForMarks())
                Replace(order);
        }
        finally {
            order.Busy = false;
        }
    }

    /// <summary>
    /// Whether a level chooses between orders that cross as often as Mermaid 13 does (layered.ts <c>reduceCrossings</c>): a
    /// cluster whose lines go on outside it may turn round to keep more boxes as written, and boxes and clusters count as
    /// written in the level's order, the boxes first. Else no such cluster turns, and they count in the source's order. And
    /// whether the two chose differently.
    /// </summary>
    private bool _asMermaid, _ownDiffers;

    /// <summary>
    /// Mermaid 13 chooses each level's order by what is inside it, without a look at the lines outside. Its choices are kept
    /// unless the whole drawing crosses more than with ours (<see cref="_asMermaid"/>), which takes one more placement of the
    /// drawing, not one per cluster, and only where the two differ. What was chosen stays set, to place the drawing so again.
    /// </summary>
    private void ArrangeOrdered(Flat order, bool flat) {
        int count = _items.Count;
        Steps.Grow(ref order.Ports, count);
        foreach (Level level in _levels) {
            foreach (Segment segment in level.Segments) {
                // A port has one segment, to it where the edge leaves its cluster and from it where the edge enters.
                if (_items[segment.To].Kind == ItemKind.Port)
                    order.Ports[segment.To] = (segment.Edge * 2) + 1;
                if (_items[segment.From].Kind == ItemKind.Port)
                    order.Ports[segment.From] = segment.Edge * 2;
            }
        }
        order.Keyed = order.Hinted = false;
        flat = flat && FlatLayout(order);
        Steps.Grow(ref order.Given, _edges.Count);
        CollectionsMarshal.AsSpan(_edges).CopyTo(order.Given);
        (_asMermaid, _ownDiffers) = (true, false);
        int turned = PlaceOrdered(order, flat);
        if (!_ownDiffers)
            return;
        if (turned < 0)
            turned = RouteCrossings(order);
        if (turned == 0)
            return;
        Placed first = Keep(ref t_turned);
        bool keyed = order.Keyed, hinted = order.Hinted;
        (order.Hint, order.KeptHint) = (order.KeptHint, order.Hint);
        order.Given.AsSpan(0, _edges.Count).CopyTo(CollectionsMarshal.AsSpan(_edges));
        _routes.Clear();
        _asMermaid = false;
        int own = PlaceOrdered(order, flat);
        if ((own < 0 ? RouteCrossings(order) : own) < turned)
            return;
        Restore(first);
        (order.Hint, order.KeptHint) = (order.KeptHint, order.Hint);
        (order.Keyed, order.Hinted, _asMermaid) = (keyed, hinted, true);
    }

    /// <summary>Places the levels, once more where that crosses less; how many crossings that leaves, or -1 where they were not counted.</summary>
    private int PlaceOrdered(Flat order, bool flat) {
        order.Hinted = false;
        order.Keyed = flat;
        PlaceLevels(order);
        int crossings = -1;
        if (flat) {
            crossings = RouteCrossings(order);
            if (crossings > (order.Crossings * FlatSlack) + FlatSpare) {
                Placed first = Keep(ref t_placed);
                order.Keyed = false;
                Replace(order);
                int own = RouteCrossings(order);
                if (own >= crossings) {
                    order.Keyed = true;
                    Restore(first);
                }
                else {
                    crossings = own;
                }
            }
        }
        return order.Keyed == flat ? RefinePortOrder(order, crossings) : crossings;
    }

    /// <summary>Lays the levels out again from the edges as they were given.</summary>
    private void Replace(Flat order) {
        order.Given.AsSpan(0, _edges.Count).CopyTo(CollectionsMarshal.AsSpan(_edges));
        _routes.Clear();
        PlaceLevels(order);
    }

    /// <summary>
    /// Ports on a cluster's far side follow their routes outside it; laid out again, kept where that crosses less. How many
    /// crossings that leaves, or -1 where they were not counted.
    /// </summary>
    private int RefinePortOrder(Flat order, int crossings) {
        if (!HintPorts(order)) {
            order.Hinted = false;
            return crossings;
        }
        int before = crossings >= 0 ? crossings : RouteCrossings(order);
        if (before == 0) {
            order.Hinted = false;
            return 0;
        }
        Placed first = Keep(ref t_placed);
        Replace(order);
        int after = RouteCrossings(order);
        if (after < before)
            return after;
        Restore(first);
        order.Hinted = false;
        return before;
    }

    private Placed Keep(ref Placed? kept) {
        Placed placed = kept ??= new Placed();
        placed.Items = Fit(placed.Items, _items.Count);
        _items.Change().CopyTo(placed.Items);
        placed.Edges = Fit(placed.Edges, _edges.Count);
        CollectionsMarshal.AsSpan(_edges).CopyTo(placed.Edges);
        placed.Routes.Clear();
        placed.Routes.AddRange(CollectionsMarshal.AsSpan(_routes));
        placed.Local.Clear();
        placed.Local.AddRange(CollectionsMarshal.AsSpan(_local));
        (placed.Width, placed.Height, placed.Crossings, placed.Vertices) = (Width, Height, Crossings, Vertices);
        int count = 0;
        foreach (Level level in _levels)
            count += level.Segments.Count;
        placed.Segments = Fit(placed.Segments, count);
        count = 0;
        foreach (Level level in _levels) {
            foreach (Segment segment in level.Segments)
                placed.Segments[count++] = (segment.Start, segment.Count);
        }
        return placed;
    }

    private void Restore(Placed placed) {
        placed.Items.AsSpan(0, _items.Count).CopyTo(_items.Change());
        placed.Edges.AsSpan(0, _edges.Count).CopyTo(CollectionsMarshal.AsSpan(_edges));
        _routes.Clear();
        _routes.AddRange(CollectionsMarshal.AsSpan(placed.Routes));
        _local.Clear();
        _local.AddRange(CollectionsMarshal.AsSpan(placed.Local));
        (Width, Height, Crossings, Vertices) = (placed.Width, placed.Height, placed.Crossings, placed.Vertices);
        int count = 0;
        foreach (Level level in _levels) {
            Span<Segment> segments = CollectionsMarshal.AsSpan(level.Segments);
            for (int s = 0; s < segments.Length; s++)
                (segments[s].Start, segments[s].Count) = placed.Segments[count++];
        }
    }

    /// <summary>
    /// Mermaid 13's <c>flatLayout</c>: every box in one graph, ranked and ordered with each cluster contiguous in each rank,
    /// then placed across the flow. False, and nothing done, where edges written that long need more vertices than the limit. Boxes take their place as their key, clusters the mean of their boxes'.
    /// </summary>
    private bool FlatLayout(Flat order) {
        int count = _items.Count;
        Steps.Grow(ref order.Leaf, count);
        int[] leaf = order.Leaf;
        int leaves = 0;
        leaf.AsSpan(0, count).Fill(-1);
        for (int pass = 0; pass < 2; pass++) {
            for (int i = 0; i < count; i++) {
                if (_items[i].Kind == ItemKind.Node && _items[i].Last == (pass == 1))
                    leaf[i] = leaves++;
            }
        }
        Steps.Grow(ref order.Boxes, leaves);
        int[] boxes = order.Boxes;
        for (int i = 0; i < count; i++) {
            if (leaf[i] >= 0)
                boxes[leaf[i]] = i;
        }
        List<int> flatEdges = order.Edges;
        flatEdges.Clear();
        for (int e = 0; e < _edges.Count; e++) {
            Edge edge = _edges[e];
            if (!edge.IsLoop && leaf[edge.From] >= 0 && leaf[edge.To] >= 0)
                flatEdges.Add(e);
        }
        Steps.Grow(ref order.Connections, flatEdges.Count);
        Steps.Grow(ref order.Back, flatEdges.Count);
        Steps.Grow(ref order.Finished, leaves);
        Span<GraphConnection> connections = order.Connections.AsSpan(0, flatEdges.Count);
        Span<bool> back = order.Back.AsSpan(0, flatEdges.Count);
        Span<int> finished = order.Finished.AsSpan(0, leaves);
        for (int f = 0; f < flatEdges.Count; f++)
            connections[f] = new(leaf[_edges[flatEdges[f]].From], leaf[_edges[flatEdges[f]].To]);
        LayeredLayout.FindBackEdges(leaves, connections, back, finished, sourcesFirst: true);
        int[] ranks = FlatRanks(order, leaves, SingleStep(flatEdges, connections) ? 1 : 2);

        // Vertices: the boxes, then each edge's bends, a label among them as in Place.
        long bends = 0;
        int needed = leaves, links = 0;
        for (int f = 0; f < flatEdges.Count; f++) {
            int span = Math.Abs(ranks[connections[f].To] - ranks[connections[f].From]);
            bends += span - 1;
            if (leaves + bends > _spacing.MaxVertices)
                return false;
            needed += span - 1;
            links += span;
        }
        Workspace work = Work;
        work.Reset(needed, links);
        Steps.Grow(ref order.Groups, needed);
        int[] groups = order.Groups;
        int highest = 0;
        bool vertical = IsVertical(_levels[0].Direction);
        for (int b = 0; b < leaves; b++) {
            Item item = _items[boxes[b]];
            work.Vertices[work.Count++] = new Vertex {
                Item = boxes[b],
                Rank = ranks[b],
                Breadth = vertical ? item.Width : item.Height,
                Depth = vertical ? item.Height : item.Width,
                Gap = _spacing.Node,
            };
            groups[b] = item.Parent;
            highest = Math.Max(highest, ranks[b]);
        }
        Steps.Grow(ref order.Tops, flatEdges.Count);
        Steps.Grow(ref order.Chains, flatEdges.Count);
        int[] tops = order.Tops, chains = order.Chains;
        links = 0;
        for (int f = 0; f < flatEdges.Count; f++) {
            (int top, int bottom) = back[f] ? (connections[f].To, connections[f].From) : (connections[f].From, connections[f].To);
            tops[f] = top;
            Edge edge = _edges[flatEdges[f]];
            int span = ranks[bottom] - ranks[top];
            int labelAt = edge.HasLabel ? LabelRank(ranks[top], span, back[f]) : -1;
            int group = Common(_items[boxes[top]].Parent, _items[boxes[bottom]].Parent);
            int previous = top;
            chains[f] = work.Count;
            for (int rank = ranks[top] + 1; rank < ranks[bottom]; rank++) {
                bool label = rank == labelAt;
                groups[work.Count] = group;
                work.Vertices[work.Count] = new Vertex {
                    Item = -1,
                    Rank = rank,
                    Label = label,
                    Gap = _spacing.Edge,
                    Breadth = !label ? 0 : vertical ? edge.LabelWidth : edge.LabelHeight,
                    Depth = !label ? 0 : vertical ? edge.LabelHeight : edge.LabelWidth,
                };
                work.Links[links++] = new Link(previous, work.Count, 0, 0);
                previous = work.Count++;
            }
            work.Links[links++] = new Link(previous, bottom, 0, 0);
        }
        Group(work, highest + 1);
        work.Groups = groups;
        (int best, int declared) = Order(work);
        order.Crossings = Math.Min(best, declared);
        Position(work);

        Steps.Grow(ref order.Key, count);
        float[] key = order.Key;
        key.AsSpan(0, count).Fill(float.NaN);
        Steps.Grow(ref order.LastRank, count);
        int[] lastRank = order.LastRank;
        lastRank.AsSpan(0, count).Fill(-1);
        Steps.Grow(ref order.Sums, count);
        Steps.Grow(ref order.Counts, count);
        float[] sums = order.Sums;
        int[] counts = order.Counts;
        Array.Clear(sums, 0, count);
        Array.Clear(counts, 0, count);
        for (int b = 0; b < leaves; b++) {
            float cross = work.Vertices[b].Cross;
            key[boxes[b]] = cross;
            for (int parent = _items[boxes[b]].Parent; parent >= 0; parent = _items[parent].Parent) {
                sums[parent] += cross;
                counts[parent]++;
                lastRank[parent] = Math.Max(lastRank[parent], ranks[b]);
            }
        }
        for (int i = 0; i < count; i++) {
            if (counts[i] > 0)
                key[i] = sums[i] / counts[i];
        }
        Steps.Grow(ref order.Start, _edges.Count);
        Steps.Grow(ref order.Count, _edges.Count);
        int[] flatStart = order.Start, flatCount = order.Count;
        flatStart.AsSpan(0, _edges.Count).Fill(-1);
        flatCount.AsSpan(0, _edges.Count).Clear();
        List<(int Rank, float Cross)> points = order.Points;
        points.Clear();
        for (int f = 0; f < flatEdges.Count; f++) {
            int top = tops[f], bottom = top == connections[f].From ? connections[f].To : connections[f].From;
            flatStart[flatEdges[f]] = points.Count;
            points.Add((ranks[top], work.Vertices[top].Cross));
            for (int v = chains[f], rank = ranks[top] + 1; rank < ranks[bottom]; v++, rank++)
                points.Add((rank, work.Vertices[v].Cross));
            points.Add((ranks[bottom], work.Vertices[bottom].Cross));
            flatCount[flatEdges[f]] = points.Count - flatStart[flatEdges[f]];
        }
        return true;

        int Common(int a, int b) {
            int depthA = Depth(a), depthB = Depth(b);
            for (; depthA > depthB; depthA--)
                a = _items[a].Parent;
            for (; depthB > depthA; depthB--)
                b = _items[b].Parent;
            while (a != b) {
                a = _items[a].Parent;
                b = _items[b].Parent;
            }
            return a;
        }
    }

    /// <summary>How deep a cluster is nested: 0 for none, 1 for a top cluster.</summary>
    private int Depth(int cluster) {
        int depth = 0;
        for (; cluster >= 0; cluster = _items[cluster].Parent)
            depth++;
        return depth;
    }

    /// <summary>Whether the flat graph needs no rank between its ranks of boxes, as <see cref="SingleStep(ReadOnlySpan{Segment})"/> for a level.</summary>
    private bool SingleStep(List<int> edges, ReadOnlySpan<GraphConnection> connections) {
        _pairs.Clear();
        for (int f = 0; f < connections.Length; f++) {
            (int from, int to) = (connections[f].From, connections[f].To);
            if (_edges[edges[f]].HasLabel || !_pairs.Add(from < to ? (from, to) : (to, from)))
                return false;
        }
        return true;
    }

    /// <summary>Ranks of the flat graph as <see cref="RankBoxes"/> ranks a level (Mermaid 13's <c>rank</c>, <see cref="Balance"/>); boxes on every <paramref name="step"/>th rank from 0.</summary>
    private int[] FlatRanks(Flat order, int boxes, int step) {
        int edges = order.Edges.Count;
        ReadOnlySpan<GraphConnection> connections = order.Connections.AsSpan(0, edges);
        ReadOnlySpan<bool> back = order.Back.AsSpan(0, edges);
        Steps.Grow(ref order.Ranks, boxes);
        Span<int> ranks = order.Ranks.AsSpan(0, boxes);
        ranks.Clear();
        int size = (3 * edges) + BalanceScratch(boxes, edges);
        int[] block = ArrayPool<int>.Shared.Rent(Math.Max(1, size));
        try {
            Span<int> all = block.AsSpan(0, size);
            Span<int> from = all[..edges], to = all.Slice(edges, edges), length = all.Slice(2 * edges, edges);
            for (int f = 0; f < edges; f++) {
                (from[f], to[f]) = back[f] ? (connections[f].To, connections[f].From) : (connections[f].From, connections[f].To);
                length[f] = Math.Max(1, _edges[order.Edges[f]].Length) * step;
            }
            Balance(boxes, from, to, length, ranks, all[(3 * edges)..]);
        }
        finally {
            ArrayPool<int>.Shared.Return(block);
        }
        int highest = boxes == 0 ? 0 : int.MaxValue;
        foreach (int rank in ranks)
            highest = Math.Min(highest, rank);
        for (int b = 0; b < boxes; b++)
            ranks[b] -= highest;
        return order.Ranks;
    }

    /// <summary>
    /// A level's first order from the flat layout (Mermaid 13's <c>KEY</c> sort: each rank whose vertices all have keys,
    /// bends taking their place between their ends), then its port ranks by their hints, which then stay as they are.
    /// </summary>
    private void OrderByKeys(Flat order, Level level, Workspace work, ReadOnlySpan<Segment> segments, int[] chains) {
        Steps.Grow(ref work.Keys, work.Count);
        float[] keys = work.Keys;
        for (int v = 0; v < work.Count; v++)
            keys[v] = work.Vertices[v].Item < 0 || !order.Keyed ? float.NaN : KeyOf(order, work.Vertices[v].Item);
        if (order.Keyed) {
            for (int s = 0; s < segments.Length; s++) {
                Segment segment = segments[s];
                (int top, int bottom) = segment.Flipped ? (segment.To, segment.From) : (segment.From, segment.To);
                int from = _items[top].Rank, to = _items[bottom].Rank;
                float a = KeyOf(order, top), b = KeyOf(order, bottom);
                for (int rank = from + 1, v = chains[s]; rank < to; rank++, v++)
                    keys[v] = a + ((b - a) * (rank - from) / (to - from));
            }
            for (int rank = 0; rank < work.LayerCount; rank++)
                SortRank(work, rank, keys);
        }
        for (int v = 0; v < work.Count; v++) {
            int item = work.Vertices[v].Item;
            keys[v] = item >= 0 && _items[item].Kind == ItemKind.Port ? HintOf(order, level, item) : float.NaN;
        }
        foreach (int rank in (ReadOnlySpan<int>)[0, work.LayerCount - 1]) {
            if (SortRank(work, rank, keys))
                work.Hold(rank);
        }
        NumberAll(work);
    }

    /// <summary>An item's key: a port takes that of the edge's end outside its cluster.</summary>
    private float KeyOf(Flat order, int item) {
        if (_items[item].Kind != ItemKind.Port)
            return order.Key[item];
        Edge edge = _edges[order.EdgeOf(item)];
        return order.Key[order.Leaves(item) ? edge.To : edge.From];
    }

    /// <summary>A port's hint: from its route, else from the flat layout where it leaves on its cluster's far side (Mermaid 13's <c>farHint</c>).</summary>
    private float HintOf(Flat order, Level level, int port) {
        if (order.Hinted && !float.IsNaN(order.Hint[port]))
            return order.Hint[port];
        int edge = order.EdgeOf(port);
        if (!order.Keyed || level.Cluster < 0 || !order.Leaves(port) || _items[port].Entry || order.Start[edge] < 0)
            return float.NaN;
        int last = order.LastRank[level.Cluster];
        float inside = order.Key[_edges[edge].From], outside = 0;
        foreach ((int rank, float cross) in CollectionsMarshal.AsSpan(order.Points).Slice(order.Start[edge], order.Count[edge])) {
            if (rank == last)
                inside = cross;
            if (rank == last + 1)
                outside = cross;
        }
        return inside + (outside * NextRankWeight);
    }

    /// <summary>Mermaid 13's <c>sortLayer</c>: a rank of two or more, every key known, put in key order (stable). True where it was.</summary>
    private static bool SortRank(Workspace work, int rank, float[] keys) {
        if (rank < 0 || rank >= work.LayerCount)
            return false;
        Span<int> layer = work.Layer(rank);
        if (layer.Length < 2)
            return false;
        foreach (int vertex in layer) {
            if (float.IsNaN(keys[vertex]))
                return false;
        }
        for (int i = 1; i < layer.Length; i++) {
            int vertex = layer[i], j = i;
            for (; j > 0 && keys[layer[j - 1]] > keys[vertex]; j--)
                layer[j] = layer[j - 1];
            layer[j] = vertex;
        }
        return true;
    }

    /// <summary>One rank of the flat layout by its barycenters, each cluster kept together (Mermaid 13's grouped <c>sweep</c>).</summary>
    private void SweepGroups(Workspace work, int rank, bool down) {
        WorkWatch.Check();
        Span<int> layer = work.Layer(rank);
        int across = down ? (rank > 0 ? work.Layer(rank - 1).Length : 0) : (rank + 1 < work.LayerCount ? work.Layer(rank + 1).Length : 0);
        for (int i = 0; i < layer.Length; i++) {
            int vertex = layer[i];
            ReadOnlySpan<int> links = down ? work.LinksAbove(vertex) : work.LinksBelow(vertex);
            if (links.IsEmpty) {
                // No neighbor in the rank swept from: it keeps its relative place.
                work.Vertices[vertex].Desired = (float)i * across / layer.Length;
                continue;
            }
            float sum = 0;
            foreach (int link in links)
                sum += work.Vertices[down ? work.Links[link].Upper : work.Links[link].Lower].Order;
            work.Vertices[vertex].Desired = sum / links.Length;
        }
        ArrangeGroups(work, rank);
    }

    /// <summary>
    /// Mermaid 13's <c>groupArranger</c>: a rank by its vertices' <see cref="Vertex.Desired"/>, siblings compared in their
    /// nearest common cluster, a cluster by the mean of its members there, ties by where they first are.
    /// </summary>
    private void ArrangeGroups(Workspace work, int rank) {
        Span<int> layer = work.Layer(rank);
        int[] groups = work.Groups!;
        // Per cluster in the rank: its members' desired places summed and counted, and where the first is.
        Steps.Grow(ref work.GroupSum, _items.Count);
        Steps.Grow(ref work.GroupCount, _items.Count);
        Steps.Grow(ref work.GroupFirst, _items.Count);
        float[] sums = work.GroupSum;
        int[] counts = work.GroupCount, firsts = work.GroupFirst;
        for (int i = 0; i < layer.Length; i++) {
            for (int group = groups[layer[i]]; group >= 0; group = _items[group].Parent)
                counts[group] = 0;
        }
        for (int i = 0; i < layer.Length; i++) {
            for (int group = groups[layer[i]]; group >= 0; group = _items[group].Parent) {
                if (counts[group]++ == 0) {
                    sums[group] = 0;
                    firsts[group] = i;
                }
                sums[group] += work.Vertices[layer[i]].Desired;
            }
        }
        var comparer = new Siblings(this, work);
        bool sorted = true;
        for (int i = 1; i < layer.Length && sorted; i++)
            sorted = comparer.Compare(layer[i - 1], layer[i]) < 0;
        if (!sorted) {
            // Stable, as Array.prototype.sort.
            for (int i = 1; i < layer.Length; i++) {
                int vertex = layer[i], j = i;
                for (; j > 0 && comparer.Compare(layer[j - 1], vertex) > 0; j--)
                    layer[j] = layer[j - 1];
                layer[j] = vertex;
            }
        }
        Number(work, rank);
    }

    private readonly struct Siblings(LayeredGraph graph, Workspace work) {
        internal int Compare(int a, int b) {
            int[] groups = work.Groups!;
            int ca = groups[a], cb = groups[b];
            // The siblings under the nearest common cluster: a vertex, or the cluster that holds it (as ~cluster).
            int ia = a, ib = b;
            int da = graph.Depth(ca), db = graph.Depth(cb);
            for (; da > db; da--) {
                ia = ~ca;
                ca = graph._items[ca].Parent;
            }
            for (; db > da; db--) {
                ib = ~cb;
                cb = graph._items[cb].Parent;
            }
            while (ca != cb) {
                ia = ~ca;
                ca = graph._items[ca].Parent;
                ib = ~cb;
                cb = graph._items[cb].Parent;
            }
            int order = Key(ia).CompareTo(Key(ib));
            return order != 0 ? order : First(ia).CompareTo(First(ib));
        }

        private float Key(int sibling) {
            if (sibling >= 0)
                return work.Vertices[sibling].Desired;
            return work.GroupSum[~sibling] / work.GroupCount[~sibling];
        }

        private int First(int sibling) => sibling >= 0 ? work.Vertices[sibling].Order : work.GroupFirst[~sibling];
    }

    /// <summary>
    /// Mermaid 13's <c>hintPorts</c>: each port on a cluster's far side takes as its hint where its route turns past the
    /// straight run out of it, across the flow from the cluster's side. True where two such ports are out of that order.
    /// </summary>
    private bool HintPorts(Flat order) {
        // A port without a hint leaves its rank free to be ordered.
        Steps.Grow(ref order.Hint, _items.Count);
        order.Hint.AsSpan(0, _items.Count).Fill(float.NaN);
        order.Hinted = true;
        bool again = false;
        List<(float At, float Hint)> seen = order.Seen;
        for (int l = 1; l < _levels.Count; l++) {
            Level level = _levels[l];
            bool vertical = IsVertical(level.Direction);
            Item box = _items[level.Cluster];
            seen.Clear();
            foreach (int port in level.Items) {
                Item item = _items[port];
                if (item.Kind != ItemKind.Port || item.Entry)
                    continue;
                float hint = RouteHint(order, port, box, vertical);
                if (float.IsNaN(hint))
                    continue;
                order.Hint[port] = hint;
                seen.Add((vertical ? item.Local.X : item.Local.Y, hint));
            }
            seen.Sort((p, q) => p.At.CompareTo(q.At));
            for (int i = 1; i < seen.Count; i++)
                again |= seen[i - 1].Hint > seen[i].Hint;
        }
        return again;
    }

    /// <summary>Mermaid 13's <c>hintOf</c>: where the port's route goes on past the straight run out of it, or NaN.</summary>
    private float RouteHint(Flat order, int index, Item box, bool vertical) {
        int portEdge = order.EdgeOf(index);
        bool leaving = order.Leaves(index);
        Edge edge = _edges[portEdge];
        if (edge.RouteCount < 2)
            return float.NaN;
        ReadOnlySpan<Vector2> route = Route(portEdge);
        Vector2 at = _items[index].Center;
        int found = -1;
        for (int k = 0; k < route.Length && (found < 0 || leaving); k++) {
            if (MathF.Abs(route[k].X - at.X) < 0.01f && MathF.Abs(route[k].Y - at.Y) < 0.01f)
                found = k;
        }
        if (found < 0)
            return float.NaN;
        int step = leaving ? 1 : -1, next = found + step;
        while (next >= 0 && next < route.Length && MathF.Abs(Across(route[next]) - Across(route[found])) < 0.5f)
            next += step;
        if (next < 0 || next >= route.Length)
            return float.NaN;
        return Across(route[next]) - (vertical ? box.Left : box.Top);

        float Across(Vector2 point) {
            return vertical ? point.X : point.Y;
        }
    }

    /// <summary>How far apart places may lie and still count as on one line (Mermaid 13's <c>IN_LINE</c>, crossings.ts).</summary>
    private const float SameLine = 0.5f;

    /// <summary>
    /// Crossings between the drawn routes (Mermaid 13's <c>routeCrossings</c> over straight pieces): pairs of pieces of
    /// different edges that cross, less those where two edges fan into or out of a box they share, or run into it on one line.
    /// </summary>
    internal int RouteCrossings(Flat order) {
        int total = 0;
        // Each piece's bounds, a pixel wider, by the route point it ends at: pieces cross only at a point on both, so
        // pieces whose bounds are apart do not, and need no closer look.
        int points = _routes.Count;
        Steps.Grow(ref order.Low, points);
        Steps.Grow(ref order.High, points);
        Steps.Grow(ref order.PieceEdge, points);
        Steps.Grow(ref order.PieceAt, points);
        Steps.Grow(ref order.PieceKey, points);
        Vector2[] low = order.Low, high = order.High;
        int[] edgeOf = order.PieceEdge;
        // Pieces in the order they start along the flow, where an edge has one at a time, so each is compared only with
        // those that start before it ends.
        bool vertical = IsVertical(_levels[0].Direction);
        int count = 0;
        for (int e = 0; e < _edges.Count; e++) {
            Edge edge = _edges[e];
            if (edge.IsLoop)
                continue;
            for (int k = edge.RouteStart + 1; k < edge.RouteStart + edge.RouteCount; k++) {
                low[k] = Vector2.Min(_routes[k - 1], _routes[k]) - Vector2.One;
                high[k] = Vector2.Max(_routes[k - 1], _routes[k]) + Vector2.One;
                edgeOf[k] = e;
                order.PieceKey[count] = vertical ? low[k].Y : low[k].X;
                order.PieceAt[count++] = k;
            }
        }
        Span<int> pieces = order.PieceAt.AsSpan(0, count);
        Span<float> starts = order.PieceKey.AsSpan(0, count);
        starts.Sort(pieces);
        for (int p = 0; p < count; p++) {
            int one = pieces[p];
            Vector2 lowOne = low[one], highOne = high[one];
            float end = vertical ? highOne.Y : highOne.X;
            for (int q = p + 1; q < count && starts[q] <= end; q++) {
                int two = pieces[q];
                if (edgeOf[one] != edgeOf[two] && low[two].X <= highOne.X && lowOne.X <= high[two].X && low[two].Y <= highOne.Y && lowOne.Y <= high[two].Y)
                    total += edgeOf[one] < edgeOf[two] ? Crossing(one, two) : Crossing(two, one);
            }
        }
        return total;

        // 1 where the pieces that end at route points i and j cross, away from a box their edges share.
        int Crossing(int i, int j) {
            if (!Crosses(_routes[i - 1], _routes[i], _routes[j - 1], _routes[j], out Vector2 at))
                return 0;
            Edge ea = _edges[edgeOf[i]], eb = _edges[edgeOf[j]];
            int endA = Ends(ea, i), endB = Ends(eb, j);
            return Fanned(ea.From, eb.From, 1, 1) || Fanned(ea.From, eb.To, 1, 2) || Fanned(ea.To, eb.From, 2, 1) || Fanned(ea.To, eb.To, 2, 2) ? 0 : 1;

            bool Fanned(int x, int y, int pe, int qe) {
                if (x != y)
                    return false;
                Item box = _items[x];
                return ((endA & pe) != 0 && (endB & qe) != 0)
                    || (MathF.Abs(at.X - box.X) < (box.Width / 2) + Fan && MathF.Abs(at.Y - box.Y) < (box.Height / 2) + Fan)
                    || (OnEndRun(ea, pe == 2, at) && OnEndRun(eb, qe == 2, at));
            }
        }

        // Whether a place is on the straight run an edge leaves its box by, or enters it by (Mermaid 13's `endRuns`, `onRun`):
        // across a cluster's border the run goes on past the edge's first or last piece.
        bool OnEndRun(in Edge edge, bool last, Vector2 at) {
            ReadOnlySpan<Vector2> route = CollectionsMarshal.AsSpan(_routes).Slice(edge.RouteStart, edge.RouteCount);
            int step = last ? -1 : 1, end = last ? route.Length - 1 : 0, far = end + step;
            while (far + step >= 0 && far + step < route.Length && InLine(route[end], route[far], route[far + step]))
                far += step;
            Vector2 run = route[far] - route[end], to = at - route[end];
            float length = run.LengthSquared(), along = length > 0 ? Math.Clamp(Vector2.Dot(to, run) / length, 0, 1) : 0;
            return (to - (run * along)).LengthSquared() < SameLine * SameLine;
        }

        static bool InLine(Vector2 a, Vector2 b, Vector2 c) {
            return (MathF.Abs(a.X - b.X) < SameLine && MathF.Abs(a.X - c.X) < SameLine) || (MathF.Abs(a.Y - b.Y) < SameLine && MathF.Abs(a.Y - c.Y) < SameLine);
        }

        // 1 for an edge's first piece, 2 for its last, 3 for its only one.
        static int Ends(in Edge edge, int point) {
            return (point == edge.RouteStart + 1 ? 1 : 0) | (point == edge.RouteStart + edge.RouteCount - 1 ? 2 : 0);
        }

        // Points on the other's line count to one side, so a crossing at a joint counts once.
        static bool Crosses(Vector2 p0, Vector2 p1, Vector2 q0, Vector2 q1, out Vector2 at) {
            at = default;
            Vector2 d = p1 - p0, e = q1 - q0;
            float d1 = (d.X * (q0.Y - p0.Y)) - (d.Y * (q0.X - p0.X)), d2 = (d.X * (q1.Y - p0.Y)) - (d.Y * (q1.X - p0.X));
            if ((d1 > 0) == (d2 > 0))
                return false;
            float d3 = (e.X * (p0.Y - q0.Y)) - (e.Y * (p0.X - q0.X)), d4 = (e.X * (p1.Y - q0.Y)) - (e.Y * (p1.X - q0.X));
            if ((d3 > 0) == (d4 > 0))
                return false;
            at = p0 + (d * (d3 / (d3 - d4)));
            return true;
        }
    }
}
