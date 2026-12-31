using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Layered;

/// <summary>Which way ranks grow.</summary>
internal enum FlowDirection : byte { Down, Up, Right, Left }

/// <summary>Space around a cluster's content in pixels. The top inset has room for the title.</summary>
internal readonly record struct Insets(float Left, float Top, float Right, float Bottom);

/// <summary>Distances in pixels and the one limit of <see cref="LayeredGraph.Arrange"/>.</summary>
internal readonly record struct LayeredSpacing(float Node, float Rank, float Edge, float Margin, int MaxVertices);

/// <summary>
/// A layered (Sugiyama, dagre-style) layout in pixels over boxes, nested clusters, and edges that may carry a label box.
/// It knows nothing of Mermaid, text or drawing: callers add sized items, call <see cref="Arrange"/>, and read back item
/// centers, cluster sizes, edge routes and label centers. Every cluster is laid out as its own level, then placed in its
/// parent as one box, so members cannot leave it; an edge that crosses a cluster's border passes through a port on it.
/// </summary>
internal sealed partial class LayeredGraph(bool pooled = false) : IDisposable {
    internal const float AttachmentFraction = 0.65f;
    /// <summary>How far outside a box an edge starts bending, so lines and arrowheads meet borders squarely.</summary>
    private float Approach => MathF.Min(14, _spacing.Rank * 0.3f);
    /// <summary>How far a self-loop reaches beside its box: Mermaid 13's <c>loop</c> (core/src/layout/units.ts).</summary>
    internal const float LoopReach = 26;
    /// <summary>The room between a self-loop and its label: Mermaid 13's <c>loopGap</c>.</summary>
    internal const float LoopLabelGap = 6;

    internal enum ItemKind : byte { Node, Cluster, Port }

    internal struct Item {
        internal ItemKind Kind;
        /// <summary>The enclosing cluster, or -1.</summary>
        internal int Parent;
        internal float Width, Height;
        /// <summary>Absolute center, set by <see cref="Arrange"/>.</summary>
        internal float X, Y;
        /// <summary>Clusters: content insets, smallest size, and requested direction.</summary>
        internal Insets Insets;
        internal float MinWidth;
        /// <summary>Clusters: how much of <see cref="Insets"/> at the top and the bottom is for edges to the cluster's own content, not for its title.</summary>
        internal (float Top, float Bottom) OwnRoom;
        /// <summary>Clusters: the width of the title, where <see cref="MinWidth"/> leaves room for more than that and the insets.</summary>
        internal float? Title;
        /// <summary>Clusters: how far below the top a line to the cluster's own content starts, clear of the title.</summary>
        internal float Header;
        /// <summary>Clusters: the width of a title at the top that a line to the cluster's own content keeps off, and its side: -1, 0 or 1.</summary>
        internal (float Width, float Side) TopTitle;
        /// <summary>Clusters: the band of a title at the top: <see cref="Header"/>, or the padding there is more of above than below.</summary>
        internal readonly float TitleBand => Header > 0 ? Header : MathF.Max(0, Insets.Top - Insets.Bottom);
        internal FlowDirection? Direction;
        /// <summary>Clusters: an edge crosses the border, so the cluster takes its parent's direction.</summary>
        internal bool Crossed;
        /// <summary>Ports: on the first-rank side.</summary>
        internal bool Entry;
        /// <summary>Center relative to the parent's top left.</summary>
        internal Vector2 Local;
        internal int Rank;
        /// <summary>Nodes, for <see cref="Stepped"/> routes: the part of a side across the flow that edge ends spread along, in a level whose ranks run down and in one whose ranks run across, or null for all but a corner at each end.</summary>
        internal (float Down, float Across)? Spans;
        /// <summary>How much of its sides across a downward flow an end may take where its line then runs straight, if more than <see cref="Spans"/>.</summary>
        internal float Straight;
        /// <summary>How much of its sides ends with a mark may take where they do not fit in <see cref="Spans"/>; 0 for no more.</summary>
        internal (float Down, float Across) Reaches;
        /// <summary>The sides whose ends took more than <see cref="Spans"/> (<see cref="OrthogonalRoutes.PartMarks"/>): 1 the one its edges enter from above, 2 the one below.</summary>
        internal byte Parted;
        /// <summary>Nodes: comes after the others whatever its index (<see cref="PutLast"/>).</summary>
        internal bool Last;

        internal readonly Vector2 Center => new(X, Y);
        internal readonly float Left => X - (Width / 2);
        internal readonly float Top => Y - (Height / 2);
        internal readonly float Right => X + (Width / 2);
        internal readonly float Bottom => Y + (Height / 2);
    }

    internal struct Edge {
        internal int From, To;
        internal float LabelWidth, LabelHeight;
        internal int Length;
        /// <summary>Points against the ranks (a cycle was broken here).</summary>
        internal bool Reversed;
        /// <summary>Joins a cluster to its own content; not routed.</summary>
        internal bool Skipped;
        /// <summary>Joins a cluster (<see cref="Common"/>) to its own content, through a port on the cluster's first-rank or last-rank side.</summary>
        internal bool Own;
        internal bool OrthogonalEnds;
        /// <summary>Whether its route had points on the way at the ranks it passes, which <see cref="DropStraightPoints"/> left out.</summary>
        internal bool Passes;
        /// <summary>Where its heads are, for <see cref="HeadRoom"/>: 1 at <see cref="To"/>, 2 at <see cref="From"/>, 3 at both, 0 at neither.</summary>
        internal byte Heads;
        internal int Common;
        internal Vector2 Label;
        internal int RouteStart, RouteCount;
        /// <summary>Room an end label takes at the tail and the head, across a sideways flow (X) and along a downward one (Y), with the room before it.</summary>
        internal Vector2 TailEnd, HeadEnd;
        /// <summary>How far the marks at its tail and its head reach along it.</summary>
        internal float TailMark, HeadMark;
        /// <summary>Where on their boxes its ends are held, from the middle of the side and across the flow (<see cref="HoldEnds"/>); null where they are shared out.</summary>
        internal float? TailAt, HeadAt;
        /// <summary>Drawn straight, or between the clusters around its ends, to keep within the vertex limit.</summary>
        internal bool Simplified;
        internal readonly bool HasLabel => LabelWidth > 0;
        internal readonly bool IsLoop => From == To;
    }

    /// <summary>One stretch of an edge inside one level; From and To are items of that level, in the edge's own direction.</summary>
    private struct Segment {
        internal int Edge, From, To;
        /// <summary>The ranks run from To to From.</summary>
        internal bool Flipped;
        /// <summary>In the level where both ends meet: it takes part in ranking and carries the label.</summary>
        internal bool Common;
        internal int Start, Count;
    }

    private sealed class Level {
        internal required int Cluster { get; init; }
        internal FlowDirection Direction { get; set; }
        /// <summary>Whether the ranks of boxes follow each other with no rank between, see <see cref="SingleStep(ReadOnlySpan{Segment})"/>.</summary>
        internal bool Single { get; set; }
        internal List<int> Items { get; } = [];
        internal List<Segment> Segments { get; } = [];
        /// <summary>How many of the last <see cref="Segments"/> are drawn straight, with no bends; see <see cref="FitBends"/>.</summary>
        internal int Straight { get; set; }
    }

    // A pooled graph gives them back when it is disposed: a large one has megabytes of them, for the length of one drawing.
    private readonly RecordBuffer<Item> _items = new(once: pooled, rents: pooled);
    private readonly List<Edge> _edges = [];
    private readonly List<Vector2> _routes = [];
    private readonly List<Vector2> _local = [];
    private readonly List<Level> _levels = [];
    private readonly Dictionary<(int Edge, int Cluster), int> _ports = [];
    private readonly Dictionary<int, int> _levelOf = [];
    private readonly List<int> _own = [];
    /// <summary>The ports of <see cref="_own"/>, which do not count for whether levels are ordered across clusters.</summary>
    private int _ownPorts;
    /// <summary>Per labelled edge to a cluster's own content: how far along its line, from the cluster's end, its label's row starts.</summary>
    private readonly Dictionary<int, float> _ownRows = [];
    private LayeredSpacing _spacing;

    /// <summary>What the lane layout asks of each item besides its size; empty for any other engine.</summary>
    internal LaneItem[] LaneFacts { get; set; } = [];

    /// <summary>Each item's rank in the lane layout where the type gives them itself (Mermaid 13's <c>swimlaneInLayers</c>), none left out.</summary>
    internal int[]? LaneRanks { get; set; }

    /// <summary>Marks an edge whose route ends on a group's frame as it is, which is not cut there: at both ends where both are groups.</summary>
    internal void SetInside(int edge) {
        ref Edge inside = ref CollectionsMarshal.AsSpan(_edges)[edge];
        bool from = _items[inside.From].Kind == ItemKind.Cluster, to = _items[inside.To].Kind == ItemKind.Cluster;
        (inside.Own, inside.Common) = (true, from == to ? -1 : from ? inside.From : inside.To);
    }

    /// <summary>The middle of each group's title as the lane layout placed it; null where it has none, empty for any other engine.</summary>
    internal Vector2?[] LaneTitles { get; set; } = [];

    /// <summary>The middle of each group's title across, as the compass engine placed it; not a number where it has none, empty for any other engine.</summary>
    internal float[] SideTitles { get; set; } = [];

    /// <summary>The room over a title the compass engine placed (core/src/layout/compass/metrics.ts <c>titleTop</c>).</summary>
    internal const float SideTitleTop = 6;

    /// <summary>The drawing's size, including the margin.</summary>
    internal float Width { get; private set; }
    internal float Height { get; private set; }
    /// <summary>Edge crossings left after ordering, over all levels.</summary>
    internal int Crossings { get; private set; }
    /// <summary>Boxes and bends placed, the measure <see cref="LayeredSpacing.MaxVertices"/> limits.</summary>
    internal int Vertices { get; private set; }

    /// <summary>The edges the compass engine drew on a plain route, past the search steps of its render (<see cref="CompassWork"/>).</summary>
    internal int StraightRoutes { get; set; }
    /// <summary>Items in the order they were added; ports created by <see cref="Arrange"/> follow them.</summary>
    internal ReadOnlySpan<Item> Items => _items.Span;
    internal ReadOnlySpan<Edge> Edges => CollectionsMarshal.AsSpan(_edges);
    private ref Item At(int item) => ref _items.Change()[item];
    private ref Edge EdgeAt(int edge) => ref CollectionsMarshal.AsSpan(_edges)[edge];

    /// <summary>An edge's points, in its own direction. The first and last lie inside their boxes; the caller clips them to the outline.</summary>
    internal ReadOnlySpan<Vector2> Route(int edge) => CollectionsMarshal.AsSpan(_routes).Slice(_edges[edge].RouteStart, _edges[edge].RouteCount);

    /// <summary>Room for <paramref name="additional"/> more boxes without growing.</summary>
    internal void ReserveNodes(int additional) => _items.Reserve(additional);

    /// <summary>Gives the storage back; the graph is empty then.</summary>
    public void Dispose() => _items.Release();

    /// <summary>Room for <paramref name="additional"/> more edges without growing.</summary>
    internal void ReserveEdges(int additional) => _edges.EnsureCapacity(checked(_edges.Count + additional));

    internal int AddNode(float width, float height, int parent = -1) {
        _items.Add(new Item { Kind = ItemKind.Node, Width = width, Height = height, Parent = parent });
        return _items.Count - 1;
    }

    /// <summary>
    /// Whether an edge between a cluster and its own content is drawn, as Mermaid 13's state diagrams do: from below the cluster's
    /// title into the member, or back; otherwise it is skipped.
    /// </summary>
    internal bool RoutesOwnEdges { get; set; }

    /// <summary>
    /// Asked once the boxes of a graph without clusters that runs down or up have their places across the page, before a line is
    /// routed: whether to leave it there, as Mermaid 13 does to lay out again for ports on the wrong side (layered/index.ts,
    /// <c>misfits</c>). <see cref="Arrange"/> then returns true, and only the boxes' <see cref="Item.X"/> is set.
    /// </summary>
    internal Func<bool>? Leaves { get; init; }
    private bool _left;

    /// <summary>
    /// The room a marker at the head of an edge takes (Mermaid 13's <c>headRoom</c>): a rank of labels whose edges all have
    /// their head at the same one end sits half of it nearer the other end, so each label is midway along the line that
    /// shows. 0, the default, leaves every label rank midway between its neighbours. Set before <see cref="Arrange"/>.
    /// </summary>
    internal float HeadRoom { get; set; }

    /// <summary>
    /// Whether the marks set by <see cref="SetMarks"/> are drawn whole however short the line beside them is, as ER draws its
    /// cardinalities: a stepped edge then turns only past its mark.
    /// </summary>
    internal bool WholeMarks { get; set; }

    internal void SetTitle(int cluster, float width) => At(cluster).Title = width;

    /// <summary>
    /// Adds a cluster; <paramref name="header"/> is how far below its top a line to its own content starts. With a
    /// <paramref name="title"/> only a line that would run through it starts lower, at the foot of its band.
    /// </summary>
    internal int AddCluster(Insets insets, float minWidth = 0, FlowDirection? direction = null, int parent = -1, float header = 0, (float Width, float Side) title = default) {
        _items.Add(new Item { Kind = ItemKind.Cluster, Insets = insets, MinWidth = minWidth, Direction = direction, Parent = parent, Header = header, TopTitle = title });
        return _items.Count - 1;
    }

    /// <summary>Puts a node after those added later, where the order they were given in decides.</summary>
    internal void PutLast(int item) => At(item).Last = true;

    internal void SetParent(int item, int parent) => At(item).Parent = parent;

    internal void OffsetLabel(int edge, Vector2 offset) => EdgeAt(edge).Label += offset;

    /// <summary>The group at one end of <paramref name="edge"/> that holds the box at its other end, or -1.</summary>
    internal int GroupAround(in Edge edge) {
        return edge.From == edge.To ? -1 : Holds(edge.To, edge.From) ? edge.To : Holds(edge.From, edge.To) ? edge.From : -1;

        bool Holds(int group, int item) {
            if (Items[group].Kind != ItemKind.Cluster)
                return false;
            for (int at = Items[item].Parent, steps = Items.Length; at >= 0 && at < Items.Length && steps > 0; at = Items[at].Parent, steps--) {
                if (at == group)
                    return true;
            }
            return false;
        }
    }

    /// <summary>Sets how far the marks at an edge's tail and head reach along it, for <see cref="LinkLabels.Stem"/> and <see cref="WholeMarks"/>.</summary>
    internal void SetMarks(int edge, float tail, float head) => (EdgeAt(edge).TailMark, EdgeAt(edge).HeadMark) = (tail, head);

    /// <summary>
    /// Holds the ends of an edge between two boxes where the caller says, as a JSON row holds the end of its link (Mermaid 13's
    /// edge ports, core/src/layout/layered/ports.ts): from the middle of the side, across the flow, null to share it out with the rest.
    /// </summary>
    internal void HoldEnds(int edge, float? tail, float? head) {
        (EdgeAt(edge).TailAt, EdgeAt(edge).HeadAt) = (tail, head);
        HoldsEnds |= tail is not null || head is not null;
    }

    /// <summary>Whether any edge has an end the caller holds.</summary>
    private bool HoldsEnds { get; set; }

    /// <summary>Gives <paramref name="edge"/> end labels for <see cref="Stepped"/> routes, each the room it takes with the room before it.</summary>
    internal void SetEndRooms(int edge, Vector2 tail, Vector2 head) {
        EdgeAt(edge).TailEnd = tail;
        EdgeAt(edge).HeadEnd = head;
        HasEndRooms |= tail != Vector2.Zero || head != Vector2.Zero;
    }

    /// <summary>Whether any edge has an end label (<see cref="SetEndRooms"/>).</summary>
    private bool HasEndRooms { get; set; }

    internal void SetClusterInsets(int cluster, Insets insets) => At(cluster).Insets = insets;

    internal void SetSize(int item, Vector2 size) {
        At(item).Width = size.X;
        At(item).Height = size.Y;
    }

    /// <summary>Places an already-sized, flat graph from caller-supplied node centers.</summary>
    internal void PlaceNodes(ReadOnlySpan<Vector2> centers, float margin) => PlaceNodes(centers, new Vector2(margin));

    internal void PlaceNodes(ReadOnlySpan<Vector2> centers, Vector2 margin) {
        Vector2 low = new(float.PositiveInfinity), high = new(float.NegativeInfinity);
        for (int i = 0; i < centers.Length; i++) {
            Vector2 half = new(_items[i].Width / 2, _items[i].Height / 2);
            low = Vector2.Min(low, centers[i] - half);
            high = Vector2.Max(high, centers[i] + half);
        }
        if (centers.IsEmpty)
            low = high = Vector2.Zero; // nothing placed: the margins alone, as the grid frames an empty drawing
        Vector2 shift = margin - low;
        for (int i = 0; i < centers.Length; i++) {
            ref Item item = ref At(i);
            item.X = centers[i].X + shift.X;
            item.Y = centers[i].Y + shift.Y;
        }
        Width = high.X - low.X + (margin.X * 2);
        Height = high.Y - low.Y + (margin.Y * 2);
        Vertices = centers.Length;
    }

    internal bool PlaceFlatRoutes(IReadOnlyList<List<Vector2>> routes, float margin, int maxVertices, IReadOnlyList<Vector2>? labels = null) =>
        PlaceFlatRoutes(routes, new Vector2(margin), maxVertices, labels);

    /// <summary>Records caller-routed paths, preserving their supplied outline endpoints.</summary>
    internal bool PlaceFlatRoutes(IReadOnlyList<List<Vector2>> routes, Vector2 margin, int maxVertices, IReadOnlyList<Vector2>? labels = null) {
        int vertices = _items.Count;
        if (!LayoutBudget.Fits(vertices, maxVertices))
            return false;
        Vector2 low = Vector2.Zero, high = new(Width, Height);
        for (int i = 0; i < routes.Count; i++) {
            List<Vector2> route = routes[i];
            vertices += route.Count;
            if (!LayoutBudget.Fits(vertices, maxVertices))
                return false;
            ref Edge edge = ref EdgeAt(i);
            edge.Label = labels is null ? PixelRouter.Middle(route) : labels[i];
            Vector2 half = new(edge.LabelWidth / 2, edge.LabelHeight / 2);
            if (edge.HasLabel) {
                low = Vector2.Min(low, edge.Label - half - margin);
                high = Vector2.Max(high, edge.Label + half + margin);
            }
            foreach (Vector2 point in route) {
                low = Vector2.Min(low, point - margin);
                high = Vector2.Max(high, point + margin);
            }
        }
        Vector2 shift = -low;
        for (int i = 0; i < _items.Count; i++) {
            ref Item item = ref At(i);
            item.X += shift.X;
            item.Y += shift.Y;
        }
        foreach (ref Vector2? title in LaneTitles.AsSpan())
            title += shift;
        foreach (ref float title in SideTitles.AsSpan())
            title += shift.X;
        _routes.Clear();
        for (int i = 0; i < routes.Count; i++) {
            ref Edge edge = ref EdgeAt(i);
            edge.Label += shift;
            edge.RouteStart = _routes.Count;
            edge.RouteCount = routes[i].Count;
            foreach (Vector2 point in routes[i])
                _routes.Add(point + shift);
        }
        Width = high.X - low.X;
        Height = high.Y - low.Y;
        Vertices = vertices;
        return true;
    }

    /// <summary>
    /// Frames the page anew on what is drawn: the boxes, frames, lines and labels, without the room the layout keeps beside them.
    /// Mermaid 13 does so for c4-beta (diagram-c4 beta/scene.ts <c>extent</c>).
    /// </summary>
    internal void FrameDrawn(float margin) {
        Vector2 low = new(float.PositiveInfinity), high = new(float.NegativeInfinity);
        foreach (ref readonly Item item in _items.Change())
            Take(item.Center, new Vector2(item.Width, item.Height) / 2);
        Span<Vector2> points = CollectionsMarshal.AsSpan(_routes);
        foreach (ref readonly Edge edge in CollectionsMarshal.AsSpan(_edges)) {
            if (edge.HasLabel)
                Take(edge.Label, new Vector2(edge.LabelWidth, edge.LabelHeight) / 2);
            foreach (Vector2 point in points.Slice(edge.RouteStart, edge.RouteCount))
                Take(point, Vector2.Zero);
        }
        if (low.X > high.X)
            return;
        Vector2 shift = new Vector2(margin) - low;
        foreach (ref Item item in _items.Change())
            (item.X, item.Y) = (item.X + shift.X, item.Y + shift.Y);
        foreach (ref Edge edge in CollectionsMarshal.AsSpan(_edges))
            edge.Label += shift;
        foreach (ref Vector2 point in points)
            point += shift;
        Width = high.X - low.X + (margin * 2);
        Height = high.Y - low.Y + (margin * 2);

        void Take(Vector2 middle, Vector2 half) {
            low = Vector2.Min(low, middle - half);
            high = Vector2.Max(high, middle + half);
        }
    }

    /// <param name="from">The item it starts at.</param>
    /// <param name="to">The item it ends at.</param>
    /// <param name="labelWidth">The label's width; 0 for none.</param>
    /// <param name="labelHeight">The label's height.</param>
    /// <param name="length">How many ranks it spans at least.</param>
    /// <param name="orthogonalEnds">Keep cardinality glyph stems perpendicular to their box sides.</param>
    /// <param name="heads">Where its heads are, for <see cref="HeadRoom"/>: 1 at <paramref name="to"/>, 2 at <paramref name="from"/>, 3 at both, 0 at neither.</param>
    internal int AddEdge(int from, int to, float labelWidth = 0, float labelHeight = 0, int length = 1, bool orthogonalEnds = false, byte heads = 1) {
        _edges.Add(new Edge { From = from, To = to, LabelWidth = labelWidth, LabelHeight = labelHeight, Length = length, OrthogonalEnds = orthogonalEnds, Heads = heads });
        return _edges.Count - 1;
    }

    /// <summary>
    /// Places everything. Past <see cref="LayeredSpacing.MaxVertices"/> the longest edges go straight, see <see cref="FitBends"/>;
    /// false when even the boxes are more. Call once.
    /// </summary>
    internal bool Arrange(FlowDirection direction, in LayeredSpacing spacing) {
        _spacing = spacing;
        if (!LayoutBudget.Fits(_items.Count, spacing.MaxVertices))
            return false;
        BuildLevels(direction);
        ReserveOwnLabels();
        for (int level = 0; level < _levels.Count; level++)
            Rank(_levels[level]);
        if (!FitBends())
            return false;
        ArrangeLevels(direction);
        if (Stepped && !_left) {
            MeetStraight();
            PartEnds();
            ClearOwnLabels();
            if (!KeepsWay)
                DropStraightPoints();
        }
        return true;
    }

    /// <summary>
    /// Places every level, inner levels first (a cluster's size is its level's), then puts them in the plane and joins the
    /// routes; in the order across clusters where <paramref name="order"/> is given.
    /// </summary>
    private void PlaceLevels(Flat? order) {
        Vertices = 0;
        Crossings = 0;
        _local.Clear();
        for (int level = _levels.Count - 1; level >= 0; level--)
            Place(_levels[level], order);
        if (_left)
            return;
        foreach (Level level in _levels) {
            Vector2 origin = Origin(level.Cluster);
            foreach (int index in level.Items) {
                ref Item item = ref At(index);
                item.X = origin.X + item.Local.X;
                item.Y = origin.Y + item.Local.Y;
            }
        }
        JoinRoutes();
    }

    /// <summary>The way the ranks run inside a cluster, or in the drawing for -1.</summary>
    internal FlowDirection DirectionIn(int cluster) => _levelOf.TryGetValue(cluster, out int level) ? _levels[level].Direction : FlowDirection.Down;

    private Vector2 Origin(int cluster) => cluster < 0 ? Vector2.Zero : new Vector2(At(cluster).Left, At(cluster).Top);

    private readonly struct BySeq(int[] seq) : IComparer<int> {
        public int Compare(int x, int y) => seq[x] != seq[y] ? seq[x].CompareTo(seq[y]) : x.CompareTo(y);
    }

    /// <summary>One level per cluster, parents first.</summary>
    private void BuildLevels(FlowDirection direction) {
        _levels.Add(new Level { Cluster = -1, Direction = direction });
        _levelOf[-1] = 0;
        int count = _items.Count;
        // One rented array for both: each item's place in Mermaid 13's `seq` order, then how many clusters it is in.
        int[] seq = ArrayPool<int>.Shared.Rent(checked(count * 2));
        Span<int> depth = seq.AsSpan(count, count);
        depth.Clear();
        int deepest = 0;
        for (int i = 0; i < count; i++) {
            for (int parent = _items[i].Parent; parent >= 0; parent = _items[parent].Parent)
                depth[i]++;
            deepest = Math.Max(deepest, depth[i]);
        }
        for (int d = 0; d <= deepest; d++) {
            for (int i = 0; i < count; i++) {
                if (depth[i] == d && _items[i].Kind == ItemKind.Cluster) {
                    _levelOf[i] = _levels.Count;
                    _levels.Add(new Level { Cluster = i });
                }
            }
        }
        if (_levels.Count == 1)
            _levels[0].Items.EnsureCapacity(count);
        for (int i = 0; i < count; i++)
            _levels[_levelOf[_items[i].Parent]].Items.Add(i);
        // A level's items in Mermaid 13's `seq` order (compound-levels.ts levelsOf): boxes in the order they were added,
        // then clusters, each cluster taking the least of its own items; cycle breaking and ranking start from that order.
        int nodes = 0;
        for (int pass = 0; pass < 2; pass++) {
            for (int i = 0; i < count; i++) {
                if (_items[i].Kind != ItemKind.Cluster && _items[i].Last == (pass == 1))
                    seq[i] = nodes++;
            }
        }
        for (int i = 0, clusters = 0; i < count; i++) {
            if (_items[i].Kind == ItemKind.Cluster)
                seq[i] = nodes + clusters++;
        }
        for (int l = _levels.Count - 1; l > 0; l--) {
            foreach (int item in _levels[l].Items)
                seq[_levels[l].Cluster] = Math.Min(seq[_levels[l].Cluster], seq[item]);
        }
        foreach (Level level in _levels) {
            Span<int> items = CollectionsMarshal.AsSpan(level.Items);
            // Only clusters and items that go last can be out of order.
            for (int i = 1; i < items.Length; i++) {
                if (seq[items[i - 1]] > seq[items[i]]) {
                    items.Sort(new BySeq(seq));
                    break;
                }
            }
        }

        FitPorts(depth);
        for (int e = 0; e < _edges.Count; e++) {
            ref Edge edge = ref EdgeAt(e);
            if (edge.IsLoop)
                continue;
            bool fromGroup = Contains(edge.From, edge.To);
            if (fromGroup || Contains(edge.To, edge.From)) {
                edge.Skipped = true;
                if (RoutesOwnEdges) {
                    // The clusters it crosses take their parent's direction. A line out to the cluster goes on with the ranks, to the
                    // last side (Mermaid 13's compound-state.ts `addPort`); a labelled one runs against them to its label's row.
                    edge.Own = true;
                    edge.Reversed = !fromGroup && edge.HasLabel;
                    edge.Common = fromGroup ? edge.From : edge.To;
                    for (int item = fromGroup ? edge.To : edge.From; item != edge.Common; item = _items[item].Parent)
                        Cross(item);
                    _own.Add(e);
                }
                continue;
            }
            int from = edge.From, to = edge.To;
            int fromDepth = depth[from], toDepth = depth[to];
            for (; fromDepth > toDepth; fromDepth--)
                from = Cross(from);
            for (; toDepth > fromDepth; toDepth--)
                to = Cross(to);
            while (_items[from].Parent != _items[to].Parent) {
                from = Cross(from);
                to = Cross(to);
            }
            edge.Common = _items[from].Parent;
            _levels[_levelOf[edge.Common]].Segments.Add(new Segment { Edge = e, From = from, To = to, Common = true });
        }
        ArrayPool<int>.Shared.Return(seq);
        for (int level = 1; level < _levels.Count; level++) {
            Item cluster = _items[_levels[level].Cluster];
            FlowDirection inherited = _levels[_levelOf[cluster.Parent]].Direction;
            _levels[level].Direction = cluster.Crossed ? inherited : cluster.Direction ?? inherited;
        }

        int Cross(int item) {
            int parent = _items[item].Parent;
            At(parent).Crossed = true;
            return parent;
        }
    }

    internal bool Contains(int cluster, int item) {
        for (int parent = _items[item].Parent; parent >= 0; parent = _items[parent].Parent) {
            if (parent == cluster)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Breaks cycles, ranks a level's boxes, then adds the ports of edges whose ends meet here to the clusters they enter:
    /// their direction is only known now, and inner levels come later.
    /// </summary>
    private void Rank(Level level) {
        // An edge between this level's cluster and its own content enters through a port on the first-rank side, or leaves on the
        // last; it takes part in the ranking, as 13.0.0's start and end ports do.
        foreach (int e in _own) {
            Edge edge = _edges[e];
            if (edge.Common != level.Cluster)
                continue;
            bool fromGroup = edge.From == edge.Common;
            for (int item = fromGroup ? edge.To : edge.From; item != edge.Common; item = _items[item].Parent) {
                AddPort(e, item, leaving: !fromGroup);
                _ownPorts++;
            }
        }
        SortPorts(level);
        Span<Segment> segments = CollectionsMarshal.AsSpan(level.Segments);
        // Each box's place among this level's boxes, by item: rented, as only this level's items are written and read.
        int[] index = ArrayPool<int>.Shared.Rent(_items.Count);
        int lowest = 0, highest = int.MaxValue;
        try {
            int boxes = 0;
            foreach (int item in level.Items) {
                if (_items[item].Kind != ItemKind.Port)
                    index[item] = boxes++;
            }
            int edges = 0;
            foreach (Segment segment in segments) {
                if (segment.Common)
                    edges++;
            }
            var connections = new GraphConnection[edges];
            int[] segmentOf = new int[edges];
            edges = 0;
            for (int s = 0; s < segments.Length; s++) {
                if (!segments[s].Common)
                    continue;
                segmentOf[edges] = s;
                connections[edges++] = new(index[segments[s].From], index[segments[s].To]);
            }

            // Depth-first from the boxes nothing leads into, in the order of their first edge, then from every box not yet
            // reached, in order (Mermaid 13's `orient`, layered.ts, D717); an edge back into the open path is turned around.
            bool[] back = new bool[edges];
            LayeredLayout.FindBackEdges(boxes, connections, back, [], sourcesFirst: true);
            for (int e = 0; e < edges; e++) {
                if (back[e])
                    segments[segmentOf[e]].Flipped = true;
            }
            foreach (ref Segment segment in segments) {
                if (segment.Common)
                    EdgeAt(segment.Edge).Reversed = segment.Flipped;
            }
            int[] ranks = RankBoxes(level, CollectionsMarshal.AsSpan(level.Segments), index, boxes);
            foreach (int rank in ranks)
                (highest, lowest) = (Math.Min(highest, rank), Math.Max(lowest, rank));
            if (boxes == 0)
                highest = 0;
            // Boxes take even ranks (2, 4, …): 0 and the last are the port rows, and the odd ranks between hold bends and labels.
            foreach (int item in level.Items) {
                ref Item box = ref At(item);
                if (box.Kind != ItemKind.Port)
                    box.Rank = ranks[index[item]] - highest + 2;
            }
        }
        finally {
            ArrayPool<int>.Shared.Return(index);
        }
        foreach (int item in level.Items) {
            ref Item port = ref At(item);
            if (port.Kind == ItemKind.Port)
                port.Rank = port.Entry ? 0 : lowest - highest + 4;
        }

        foreach (Segment segment in segments) {
            if (!segment.Common)
                continue;
            Edge edge = _edges[segment.Edge];
            for (int item = edge.From; item != segment.From; item = _items[item].Parent)
                AddPort(segment.Edge, item, leaving: true);
            for (int item = edge.To; item != segment.To; item = _items[item].Parent)
                AddPort(segment.Edge, item, leaving: false);
        }
        level.Single = SingleStep(CollectionsMarshal.AsSpan(level.Segments));
        if (!level.Single)
            return;
        // Boxes take every rank between the port rows.
        foreach (int item in level.Items) {
            ref Item box = ref At(item);
            box.Rank /= 2;
        }
    }

    /// <summary>The passes of <see cref="Balance"/> that move boxes toward their side with more edges (Mermaid 13's <c>rank</c>).</summary>
    private const int BalancePasses = 8;

    /// <summary>
    /// Ranks a level's boxes as Mermaid 13's <c>rank</c> (core/src/layout/layered/layered.ts, <see cref="Balance"/>). The ports
    /// on the cluster's border take part as boxes on its first and last side, as 13.0.0's start and end ports do, so a member
    /// reached from outside counts that edge. Ranks are 2 apart (the label ranks between); the ports' are not returned.
    /// </summary>
    private int[] RankBoxes(Level level, ReadOnlySpan<Segment> segments, int[] index, int boxes) {
        const int Step = 2;
        int nodes = boxes;
        foreach (int item in level.Items) {
            if (_items[item].Kind == ItemKind.Port)
                index[item] = nodes++;
        }
        int arcs = segments.Length;
        int size = (3 * arcs) + nodes + BalanceScratch(nodes, arcs);
        int[] block = ArrayPool<int>.Shared.Rent(Math.Max(1, size));
        try {
            Span<int> all = block.AsSpan(0, size);
            all.Clear();
            Span<int> from = all[..arcs], to = all.Slice(arcs, arcs), length = all.Slice(2 * arcs, arcs), rank = all.Slice(3 * arcs, nodes);
            for (int s = 0; s < arcs; s++) {
                Segment segment = segments[s];
                int upper, lower;
                if (segment.Common) {
                    (upper, lower) = segment.Flipped ? (segment.To, segment.From) : (segment.From, segment.To);
                }
                else {
                    // A port's edge: an entry port lies above its member, an exit port below.
                    int port = _items[segment.From].Kind == ItemKind.Port ? segment.From : segment.To;
                    int member = port == segment.From ? segment.To : segment.From;
                    (upper, lower) = _items[port].Entry ? (port, member) : (member, port);
                }
                (from[s], to[s]) = (index[upper], index[lower]);
                length[s] = (segment.Common ? Math.Max(1, _edges[segment.Edge].Length) : 1) * Step;
            }
            // Entry ports start above every box, so they do not push their members down a rank.
            foreach (int item in level.Items) {
                if (_items[item].Kind == ItemKind.Port && _items[item].Entry)
                    rank[index[item]] = -Step;
            }
            Balance(nodes, from, to, length, rank, all[((3 * arcs) + nodes)..]);
            int[] ranks = new int[boxes];
            rank[..boxes].CopyTo(ranks);
            return ranks;
        }
        finally {
            ArrayPool<int>.Shared.Return(block);
        }
    }

    /// <summary>The scratch <see cref="Balance"/> takes for <paramref name="nodes"/> nodes and <paramref name="arcs"/> arcs.</summary>
    private static int BalanceScratch(int nodes, int arcs) => (2 * (nodes + 1)) + (2 * arcs) + (2 * nodes);

    /// <summary>
    /// Mermaid 13's <c>rank</c> (core/src/layout/layered/layered.ts) over arcs that run from <paramref name="from"/> down to
    /// <paramref name="to"/> at least <paramref name="length"/> ranks: the longest path from the nodes nothing leads into, in
    /// topological order, then up to eight passes from the last node in that order to the first that move a node with more
    /// arcs on one side than the other as near those arcs as their lengths let it. <paramref name="rank"/> holds each node's
    /// first rank and receives its rank; <paramref name="scratch"/> is at least <see cref="BalanceScratch"/> long.
    /// </summary>
    internal static void Balance(int nodes, ReadOnlySpan<int> from, ReadOnlySpan<int> to, ReadOnlySpan<int> length, Span<int> rank, Span<int> scratch) {
        int arcs = from.Length;
        Span<int> outStart = scratch[..(nodes + 1)], inStart = scratch.Slice(nodes + 1, nodes + 1);
        int at = 2 * (nodes + 1);
        Span<int> outArcs = scratch.Slice(at, arcs), inArcs = scratch.Slice(at + arcs, arcs);
        at += 2 * arcs;
        Span<int> indegree = scratch.Slice(at, nodes), topo = scratch.Slice(at + nodes, nodes);
        outStart.Clear();
        inStart.Clear();
        indegree.Clear();
        topo.Clear();
        for (int s = 0; s < arcs; s++) {
            outStart[from[s] + 1]++;
            inStart[to[s] + 1]++;
        }
        for (int v = 0; v < nodes; v++) {
            outStart[v + 1] += outStart[v];
            inStart[v + 1] += inStart[v];
        }
        // In arc order; indegree and topo count as cursors, then are cleared.
        for (int s = 0; s < arcs; s++) {
            outArcs[outStart[from[s]] + indegree[from[s]]++] = s;
            inArcs[inStart[to[s]] + topo[to[s]]++] = s;
        }
        topo.Clear();
        for (int v = 0; v < nodes; v++)
            indegree[v] = inStart[v + 1] - inStart[v];
        int count = 0;
        for (int v = 0; v < nodes; v++) {
            if (indegree[v] == 0)
                topo[count++] = v;
        }
        for (int q = 0; q < count; q++) {
            int v = topo[q];
            foreach (int arc in outArcs[outStart[v]..outStart[v + 1]]) {
                int w = to[arc];
                rank[w] = Math.Max(rank[w], rank[v] + length[arc]);
                if (--indegree[w] == 0)
                    topo[count++] = w;
            }
        }
        // The longest path leaves loosely attached nodes far from their neighbours: each moves toward its side with more arcs.
        for (int pass = 0; pass < BalancePasses; pass++) {
            WorkWatch.Check();
            bool changed = false;
            for (int q = count - 1; q >= 0; q--) {
                int v = topo[q];
                int ins = inStart[v + 1] - inStart[v], outs = outStart[v + 1] - outStart[v];
                if (ins == outs)
                    continue;
                int next;
                if (outs > ins) {
                    next = int.MaxValue;
                    foreach (int arc in outArcs[outStart[v]..outStart[v + 1]])
                        next = Math.Min(next, rank[to[arc]] - length[arc]);
                }
                else {
                    next = int.MinValue;
                    foreach (int arc in inArcs[inStart[v]..inStart[v + 1]])
                        next = Math.Max(next, rank[from[arc]] + length[arc]);
                }
                if (next != rank[v]) {
                    rank[v] = next;
                    changed = true;
                }
            }
            if (!changed)
                break;
        }
    }

    /// <summary>
    /// Puts a level's ports in the order their edges were written, as Mermaid 13 adds them (compound-levels.ts
    /// <c>assignEdges</c>): here they come level by level from outside, which is another order in a cluster in a cluster.
    /// </summary>
    private void SortPorts(Level level) {
        Span<Segment> segments = CollectionsMarshal.AsSpan(level.Segments);
        int first = 0;
        while (first < segments.Length && segments[first].Common)
            first++;
        segments = segments[first..];
        bool sorted = true;
        for (int s = 1; s < segments.Length && sorted; s++)
            sorted = segments[s - 1].Edge < segments[s].Edge;
        if (sorted)
            return;
        // An edge has one port in a level at most, so no two compare equal.
        segments.Sort(static (a, b) => a.Edge.CompareTo(b.Edge));
        Span<int> ports = CollectionsMarshal.AsSpan(level.Items)[^segments.Length..];
        for (int s = 0; s < segments.Length; s++)
            ports[s] = _items[segments[s].From].Kind == ItemKind.Port ? segments[s].From : segments[s].To;
    }

    private void AddPort(int edge, int item, bool leaving) {
        int cluster = _items[item].Parent;
        // Forward edges leave through the last-rank side and enter through the first; reversed edges the other way round.
        bool entry = _edges[edge].Reversed == leaving;
        int port = _items.Count;
        _items.Add(new Item { Kind = ItemKind.Port, Parent = cluster, Entry = entry });
        _ports[(edge, cluster)] = port;
        Level level = _levels[_levelOf[cluster]];
        level.Items.Add(port);
        level.Segments.Add(new Segment {
            Edge = edge,
            From = leaving ? item : port,
            To = leaving ? port : item,
            Flipped = _edges[edge].Reversed,
        });
    }

    /// <summary>Where a segment's end attaches inside a level: an item's center, or the port of this edge on a child cluster.</summary>
    private bool TryGetPort(int edge, int item, out int port) {
        port = -1;
        return _items[item].Kind == ItemKind.Cluster && _ports.TryGetValue((edge, item), out port);
    }

    /// <summary>Where the caller holds an edge's end at a box (<see cref="HoldEnds"/>).</summary>
    private float? HeldAt(int edge, int item) {
        ref readonly Edge held = ref EdgeAt(edge);
        return item == held.From ? held.TailAt : item == held.To ? held.HeadAt : null;
    }

    /// <summary>Whether an end has its place before the ends of its box are shared out: on a cluster's port, or where the caller holds it.</summary>
    private bool IsHeld(int edge, int item) => HeldAt(edge, item) is not null || TryGetPort(edge, item, out _);

    /// <summary>
    /// Scratch of <see cref="JoinRoutes"/>, one per thread and reused: each edge's segments by level, the clusters on the
    /// way in, and per box how many loops it has and how far those on its near and on its far side reach.
    /// </summary>
    private sealed class Joins {
        /// <summary>Per edge, its segments from <see cref="First"/>: level, start and count in the local points.</summary>
        internal int[] First = [], Level = [], Start = [], Count = [];
        internal readonly Stack<int> Way = new();
        internal int[] LoopCount = [];
        internal float[] LoopExtent = [];
        /// <summary>Per item, how many edges have it at an end; per pair of ends (either way round), how many edges join them.</summary>
        internal int[] Degree = [];
        internal readonly Dictionary<(int, int), int> Pairs = [];

        internal void Index(LayeredGraph graph) {
            int edges = graph._edges.Count, total = 0;
            Steps.Grow(ref First, edges + 1);
            Array.Clear(First, 0, edges + 1);
            foreach (Level level in graph._levels) {
                foreach (Segment segment in level.Segments)
                    First[segment.Edge + 1]++;
                total += level.Segments.Count;
            }
            for (int e = 0; e < edges; e++)
                First[e + 1] += First[e];
            Steps.Grow(ref Level, total);
            Steps.Grow(ref Start, total);
            Steps.Grow(ref Count, total);
            // Filling moves each edge's first entry on; they are stepped back after.
            for (int l = 0; l < graph._levels.Count; l++) {
                foreach (Segment segment in graph._levels[l].Segments) {
                    int at = First[segment.Edge]++;
                    (Level[at], Start[at], Count[at]) = (l, segment.Start, segment.Count);
                }
            }
            for (int e = edges; e > 0; e--)
                First[e] = First[e - 1];
            First[0] = 0;
        }

        /// <summary>The points of an edge's segment in a level: the last one there, as a map by edge and level kept it.</summary>
        internal (int Start, int Count) Part(int edge, int level) {
            for (int at = First[edge + 1] - 1; at >= First[edge]; at--) {
                if (Level[at] == level)
                    return (Start[at], Count[at]);
            }
            throw new KeyNotFoundException();
        }
    }

    [ThreadStatic]
    private static Joins? t_joins;

    /// <summary>Chains each edge's segments, outermost last on the way out and first on the way in.</summary>
    private void JoinRoutes() {
        Joins joins = t_joins ??= new Joins();
        joins.Index(this);
        Stack<int> way = joins.Way;
        way.Clear();
        Steps.Grow(ref joins.LoopCount, _items.Count);
        Steps.Grow(ref joins.LoopExtent, 2 * _items.Count);
        Array.Clear(joins.LoopCount, 0, _items.Count);
        Array.Clear(joins.LoopExtent, 0, 2 * _items.Count);
        // What Direct reads of every other edge's ends, counted once rather than per edge.
        Steps.Grow(ref joins.Degree, _items.Count);
        Array.Clear(joins.Degree, 0, _items.Count);
        joins.Pairs.Clear();
        foreach (ref readonly Edge other in CollectionsMarshal.AsSpan(_edges)) {
            joins.Degree[other.From]++;
            if (other.To != other.From)
                joins.Degree[other.To]++;
            (int, int) pair = (Math.Min(other.From, other.To), Math.Max(other.From, other.To));
            joins.Pairs[pair] = joins.Pairs.GetValueOrDefault(pair) + 1;
        }
        // Resolve every label before testing direct visibility, including labels on later edges.
        for (int e = 0; e < _edges.Count; e++) {
            ref Edge edge = ref EdgeAt(e);
            if (edge.IsLoop) {
                edge.RouteStart = _routes.Count;
                Loop(ref edge, joins);
                edge.RouteCount = _routes.Count - edge.RouteStart;
            }
            else if (!edge.Skipped) {
                edge.Label += Origin(edge.Common);
            }
        }
        for (int e = 0; e < _edges.Count; e++) {
            ref Edge edge = ref EdgeAt(e);
            if (edge.IsLoop)
                continue;
            edge.RouteStart = _routes.Count;
            if (edge.Own) {
                OwnRoute(e, ref edge);
            }
            else if (!edge.Skipped && Direct(e, out Vector2 first, out Vector2 last)) {
                _routes.Add(first);
                _routes.Add(last);
            }
            else if (!edge.Skipped) {
                for (int cluster = _items[edge.From].Parent; cluster != edge.Common; cluster = _items[cluster].Parent)
                    Append(joins.Part(e, _levelOf[cluster]), Origin(cluster), edge.RouteStart);
                Vector2 common = Origin(edge.Common);
                Append(joins.Part(e, _levelOf[edge.Common]), common, edge.RouteStart);
                for (int cluster = _items[edge.To].Parent; cluster != edge.Common; cluster = _items[cluster].Parent)
                    way.Push(cluster);
                while (way.TryPop(out int cluster))
                    Append(joins.Part(e, _levelOf[cluster]), Origin(cluster), edge.RouteStart);
            }
            edge.RouteCount = _routes.Count - edge.RouteStart;
        }

        // From below the cluster's title through its port and the ports of the clusters between into the member, or back.
        void OwnRoute(int index, ref Edge edge) {
            int group = edge.Common;
            bool fromGroup = edge.From == group;
            int member = fromGroup ? edge.To : edge.From;
            if (fromGroup) {
                for (int cluster = _items[member].Parent; cluster != group; cluster = _items[cluster].Parent)
                    way.Push(cluster);
                way.Push(group);
                while (way.TryPop(out int cluster))
                    Append(joins.Part(index, _levelOf[cluster]), Origin(cluster), edge.RouteStart);
            }
            else {
                for (int cluster = _items[member].Parent; ; cluster = _items[cluster].Parent) {
                    Append(joins.Part(index, _levelOf[cluster]), Origin(cluster), edge.RouteStart);
                    if (cluster == group)
                        break;
                }
            }
            Span<Vector2> route = CollectionsMarshal.AsSpan(_routes)[edge.RouteStart..];
            // A line that starts beside the title, at the cluster's top, has its label below the title all the same.
            float above = 0;
            if (OnTop(edge) && route.Length > 1) {
                ref Vector2 frame = ref route[fromGroup ? 0 : ^1];
                Vector2 next = route[fromGroup ? 1 : ^2];
                frame.Y = MathF.Min(_items[group].Top + OwnStart(_items[group], frame.X), MathF.Max(frame.Y, next.Y - 1));
                above = MathF.Max(0, _items[group].Top + _items[group].Insets.Top - _items[group].OwnRoom.Top - frame.Y);
            }
            edge.Skipped = false;
            if (edge.HasLabel) {
                bool vertical = _levels[_levelOf[group]].Direction is FlowDirection.Down or FlowDirection.Up;
                edge.Label = Along(route, above + _ownRows[index] + ((vertical ? edge.LabelHeight : edge.LabelWidth) / 2), fromEnd: !fromGroup);
            }
        }

        bool Direct(int index, out Vector2 first, out Vector2 last) {
            first = last = default;
            Edge edge = _edges[index];
            Item from = _items[edge.From], to = _items[edge.To];
            // Stepped routes never cut across: each piece keeps to its tracks.
            if (Stepped || Curved || from.Kind != ItemKind.Node || to.Kind != ItemKind.Node || from.Parent != to.Parent
                || from.Rank == to.Rank) {
                return false;
            }

            (int Start, int Count) part = joins.Part(index, _levelOf[edge.Common]);
            Vector2 origin = Origin(edge.Common);
            first = _local[part.Start] + origin;
            last = _local[part.Start + part.Count - 1] + origin;
            if (edge.OrthogonalEnds) {
                int fromDegree = joins.Degree[edge.From], toDegree = joins.Degree[edge.To];
                bool vertical = _levels[_levelOf[from.Parent]].Direction is FlowDirection.Down or FlowDirection.Up;
                float a = vertical ? first.X : first.Y, b = vertical ? last.X : last.Y;
                float fromMin = vertical ? from.Left : from.Top, fromMax = vertical ? from.Right : from.Bottom;
                float toMin = vertical ? to.Left : to.Top, toMax = vertical ? to.Right : to.Bottom;
                float fromInset = MathF.Min(8, (fromMax - fromMin) / 4), toInset = MathF.Min(8, (toMax - toMin) / 4);
                if (MathF.Abs(a - b) >= 0.01f) {
                    if (toDegree == 1 && a >= toMin + toInset && a <= toMax - toInset)
                        b = a;
                    else if (fromDegree == 1 && b >= fromMin + fromInset && b <= fromMax - fromInset)
                        a = b;
                    else
                        return false;
                }
                if (vertical) {
                    first.X = a;
                    last.X = b;
                }
                else {
                    first.Y = a;
                    last.Y = b;
                }
            }
            Vector2 middle = default;
            if (edge.HasLabel) {
                Vector2 visibleStart = PixelRoutes.Border(first, last, new(from.Left, from.Top), new(from.Right, from.Bottom));
                Vector2 visibleEnd = PixelRoutes.Border(last, first, new(to.Left, to.Top), new(to.Right, to.Bottom));
                middle = (visibleStart + visibleEnd) / 2;
            }
            Vector2 labelHalf = new((edge.LabelWidth / 2) + 2, (edge.LabelHeight / 2) + 2);
            if (edge.HasLabel && from.Parent >= 0) {
                Item owner = _items[from.Parent];
                if (middle.X - labelHalf.X < owner.Left + owner.Insets.Left || middle.X + labelHalf.X > owner.Right - owner.Insets.Right
                    || middle.Y - labelHalf.Y < owner.Top + owner.Insets.Top || middle.Y + labelHalf.Y > owner.Bottom - owner.Insets.Bottom) {
                    return false;
                }
            }
            // Another edge between the same ends.
            if (joins.Pairs[(Math.Min(edge.From, edge.To), Math.Max(edge.From, edge.To))] > 1)
                return false;
            // Only what reaches the line's box (2 px about the line, 1 more for rounding) or the label's can be in the way.
            Vector2 reachMin = Vector2.Min(first, last) - new Vector2(3), reachMax = Vector2.Max(first, last) + new Vector2(3);
            if (edge.HasLabel) {
                reachMin = Vector2.Min(reachMin, middle - labelHalf - Vector2.One);
                reachMax = Vector2.Max(reachMax, middle + labelHalf + Vector2.One);
            }
            ReadOnlySpan<Item> items = _items.Change();
            for (int i = 0; i < items.Length; i++) {
                ref readonly Item item = ref items[i];
                if (item.Right < reachMin.X || item.Left > reachMax.X || item.Bottom < reachMin.Y || item.Top > reachMax.Y)
                    continue;
                if (item.Kind == ItemKind.Cluster && Contains(i, edge.From) && Contains(i, edge.To))
                    continue;
                if (edge.HasLabel && item.Kind != ItemKind.Port && middle.X + labelHalf.X > item.Left && middle.X - labelHalf.X < item.Right
                    && middle.Y + labelHalf.Y > item.Top && middle.Y - labelHalf.Y < item.Bottom) {
                    return false;
                }

                if (i != edge.From && i != edge.To && item.Kind != ItemKind.Port
                    && PixelRoutes.Crosses(first, last, new(item.Left - 2, item.Top - 2), new(item.Right + 2, item.Bottom + 2))) {
                    return false;
                }
            }
            ReadOnlySpan<Edge> edges = CollectionsMarshal.AsSpan(_edges);
            for (int i = 0; i < edges.Length; i++) {
                ref readonly Edge other = ref edges[i];
                if (i != index && other.HasLabel && !other.Skipped) {
                    Vector2 half = new((other.LabelWidth / 2) + 2, (other.LabelHeight / 2) + 2);
                    if (other.Label.X + half.X < reachMin.X || other.Label.X - half.X > reachMax.X
                        || other.Label.Y + half.Y < reachMin.Y || other.Label.Y - half.Y > reachMax.Y) {
                        continue;
                    }

                    if (PixelRoutes.Crosses(first, last, other.Label - half, other.Label + half)
                        || (edge.HasLabel && MathF.Abs(middle.X - other.Label.X) < labelHalf.X + half.X && MathF.Abs(middle.Y - other.Label.Y) < labelHalf.Y + half.Y)) {
                        return false;
                    }
                }
            }
            if (edge.HasLabel)
                EdgeAt(index).Label = middle;
            return true;
        }

        void Append((int Start, int Count) part, Vector2 origin, int start) {
            foreach (Vector2 local in CollectionsMarshal.AsSpan(_local).Slice(part.Start, part.Count)) {
                Vector2 point = origin + local;
                if (_routes.Count == start || Vector2.DistanceSquared(_routes[^1], point) > 0.01f)
                    _routes.Add(point);
            }
        }
    }

    /// <summary>Between the labels of a cluster's edges to its own content.</summary>
    private const float OwnLabelGap = 4;
    /// <summary>Before the first such label: an arrowhead on the cluster's end stays clear of every label.</summary>
    private const float OwnHeadRoom = 16;

    /// <summary>The room for the start of a line below a cluster's title (Mermaid 13's <c>portSep</c>, core/src/layout/units.ts).</summary>
    private const float OwnStem = 20;

    /// <summary>
    /// How far below a cluster's top a line at <paramref name="x"/> to its own content starts: at the top, or below the title it would
    /// run through (Mermaid 13's compound-own.ts <c>underTopTitle</c>). A cluster with a header has it start there wherever it is.
    /// </summary>
    private static float OwnStart(in Item cluster, float x) {
        float below = cluster.Insets.Top - cluster.OwnRoom.Top;
        if (cluster.TopTitle.Width <= 0)
            return MathF.Min(cluster.Header, below);
        float half = cluster.TopTitle.Width / 2, middle = cluster.X + (cluster.TopTitle.Side * ((cluster.Width / 2) - cluster.Insets.Left - half));
        return MathF.Abs(x - middle) < half + OwnTitleGap ? below : 0;
    }

    /// <summary>Between a title and a line beside it (Mermaid 13's <c>endLabelAcross</c>, core/src/layout/units.ts).</summary>
    private const float OwnTitleGap = 6;

    /// <summary>Whether an edge between a cluster and its own content meets the cluster's top, where the title is.</summary>
    private bool OnTop(in Edge edge) => _levels[_levelOf[edge.Common]].Direction switch {
        FlowDirection.Down => edge.HasLabel || edge.From == edge.Common,
        FlowDirection.Up => !edge.HasLabel && edge.To == edge.Common,
        _ => false,
    };

    /// <summary>
    /// Makes room on a cluster's first-rank side for the labels of its edges to its own content: each label has a row of its
    /// own there, on its line, as in Mermaid 13's band of such labels below the title. A line without one that meets the top gets
    /// room to start in (Mermaid 13's compound-place.ts <c>fitLevel</c>).
    /// </summary>
    private void ReserveOwnLabels() {
        var rows = new Dictionary<int, (float Row, float Head, float Foot)>();
        HashSet<int>? stems = null;
        // A mark longer than an arrowhead (an ER cardinality) stays clear of the labels too, at the frame and at the member, where the
        // frame's padding is free already.
        foreach (int e in _own) {
            Edge edge = _edges[e];
            if (!edge.HasLabel)
                continue;
            Insets insets = _items[edge.Common].Insets;
            float free = _levels[_levelOf[edge.Common]].Direction == FlowDirection.Right ? insets.Right : insets.Left;
            (float frame, float member) = edge.From == edge.Common ? (edge.TailMark, edge.HeadMark) : (edge.HeadMark, edge.TailMark);
            (float Row, float Head, float Foot) room = rows.GetValueOrDefault(edge.Common, (OwnHeadRoom, OwnHeadRoom, 0));
            float head = MathF.Max(room.Head, frame + OwnLabelGap);
            rows[edge.Common] = (head, head, MathF.Max(room.Foot, member - free));
        }
        foreach (int e in _own) {
            Edge edge = _edges[e];
            if (!edge.HasLabel) {
                if (OnTop(edge) && (stems ??= []).Add(edge.Common)) {
                    ref Item top = ref At(edge.Common);
                    top.Insets = top.Insets with { Top = top.Insets.Top + OwnStem };
                    top.OwnRoom.Top += OwnStem;
                }
                continue;
            }
            ref Item cluster = ref At(edge.Common);
            Insets insets = cluster.Insets;
            FlowDirection direction = _levels[_levelOf[edge.Common]].Direction;
            float along = (direction is FlowDirection.Down or FlowDirection.Up ? edge.LabelHeight : edge.LabelWidth) + OwnLabelGap;
            (float row, float head, float foot) = rows[edge.Common];
            _ownRows[e] = row;
            rows[edge.Common] = (row + along, head, foot);
            if (direction is FlowDirection.Down or FlowDirection.Up)
                // Beside another such line the label stands to one side of its own (ClearOwnLabels).
                cluster.MinWidth = MathF.Max(cluster.MinWidth, (edge.LabelWidth * (row == head ? 1 : 2)) + insets.Left + insets.Right);
            if (row == head)
                along += head + foot;
            if (direction == FlowDirection.Down)
                cluster.OwnRoom.Top += along;
            else if (direction == FlowDirection.Up)
                cluster.OwnRoom.Bottom += along;
            cluster.Insets = direction switch {
                FlowDirection.Down => insets with { Top = insets.Top + along },
                FlowDirection.Up => insets with { Bottom = insets.Bottom + along },
                FlowDirection.Right => insets with { Left = insets.Left + along },
                _ => insets with { Right = insets.Right + along },
            };
        }
    }

    /// <summary>The point <paramref name="distance"/> along a polyline from its start or end, or the far end on a shorter one.</summary>
    private static Vector2 Along(ReadOnlySpan<Vector2> route, float distance, bool fromEnd) {
        int count = route.Length;
        for (int i = 1; i < count; i++) {
            Vector2 a = route[fromEnd ? count - i : i - 1], b = route[fromEnd ? count - i - 1 : i];
            float step = Vector2.Distance(a, b);
            if (step >= distance && step > 0)
                return Between.Lerp(a, b, distance / step);
            distance -= step;
        }
        return count == 0 ? default : route[fromEnd ? 0 : ^1];
    }

    /// <summary>The room a loop takes beside its box: its reach, and its label's size with the loop gap (Mermaid 13's <c>reserveLoop</c>).</summary>
    private float LoopRoom(float label) => Reach + (label > 0 ? label + LoopGap : 0);

    /// <summary>
    /// How far a self-loop reaches beside its box, and the room between it and its label (Mermaid 13's <c>loop</c> and
    /// <c>loopGap</c>, core/src/layout/units.ts). ER reaches past its cardinality marks, 42 (diagram-er/src/layout/ends.ts
    /// erMetrics), requirement past its marker (diagram-requirement/src/layout/prepare.ts requirementMetrics).
    /// </summary>
    internal float Reach { get; set; } = LoopReach;
    internal float LoopGap { get; set; } = LoopLabelGap;

    /// <summary>
    /// A loop out of one side of the box and back, beside it across the flow, as Mermaid 13's <c>selfLoop</c>
    /// (layered/index.ts): a box's loops take its two sides in turn, each past those already on its side, and their ends
    /// spread towards the corners, so none runs along an inner one. The first point lies inside the box; the caller clips it.
    /// </summary>
    private void Loop(ref Edge edge, Joins joins) {
        Item item = _items[edge.From];
        bool vertical = _levels[_levelOf[item.Parent]].Direction is FlowDirection.Down or FlowDirection.Up;
        int nth = joins.LoopCount[edge.From]++;
        int side = nth & 1;
        float sign = 1 - (2 * side), label = vertical ? edge.LabelWidth : edge.LabelHeight;
        ref float used = ref joins.LoopExtent[(2 * edge.From) + side];
        float off = used;
        used += LoopRoom(label);
        float along = (vertical ? item.Height : item.Width) * (0.5f - (0.25f / ((nth >> 1) + 1)));
        float outside = sign * (((vertical ? item.Width : item.Height) / 2) + off + Reach);
        Span<Vector2> points = [new(0, -along), new(outside, -along), new(outside, along), new(0, along)];
        foreach (Vector2 point in points)
            _routes.Add(item.Center + (vertical ? point : new Vector2(point.Y, point.X)));
        // Past the loop's farthest point by the loop gap, so the label neither covers the line nor the box.
        Vector2 beyond = new(outside + (sign * (LoopGap + (label / 2))), 0);
        edge.Label = item.Center + (vertical ? beyond : new Vector2(beyond.Y, beyond.X));
    }
}
