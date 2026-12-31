using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Layered;

// Mermaid 13's stepped routing (core/src/layout/layered/layered.ts with `tracks`, which `curveRouting` in
// shared/src/svg/route.ts asks for by flowchart's default `rounded` curve): every piece of an edge that does not run
// straight across a gap between ranks turns onto a track of that gap and back, so routes run at right angles. Ends that
// share a side spread around its middle (`spread`, `sideEnds`) and then slide along it where that brings an edge into
// line (`settle`). Two pieces in a gap share a track only where they do not overlap, or where they leave from or reach
// the same point, as the branches of a tree do; which goes above the other is whichever makes them cross less
// (`assignTracks`).
internal sealed partial class LayeredGraph {
    /// <summary>
    /// Whether routes run at right angles with each turn on a track of its gap, as Mermaid 13's layered layout routes
    /// them for a stepped curve (flowchart's default `rounded`). Off, an edge runs from bend to bend in straight pieces,
    /// for curves drawn through them. Set before <see cref="Arrange"/>.
    /// </summary>
    internal bool Stepped { get; set; }

    /// <summary>
    /// Whether routes are for curves that run along the flow, as Mermaid 13's layered layout routes them for its `curved`: an edge
    /// goes from border to border in one curve a gap, or along a level of the gap where it would run along another. Set before
    /// <see cref="Arrange"/>, not with <see cref="Stepped"/>.
    /// </summary>
    internal bool Curved { get; set; }

    /// <summary>
    /// With <see cref="Curved"/>, whether the routes are for straight lines from point to point (Mermaid 13's `linear`): none takes
    /// a level, and a gap grows until the lines across it are not too flat.
    /// </summary>
    internal bool Linear { get; set; }

    /// <summary>
    /// Mermaid 13's <c>portPitch</c> for <see cref="Stepped"/> routes: the most room between two ends on a side. ER widens it
    /// to hold a cardinality mark (diagram-er/src/layout/ends.ts <c>erMetrics</c>).
    /// </summary>
    internal float PortPitch { get; set; } = OrthogonalRoutes.PortPitch;

    /// <summary>Mermaid 13's <c>corner</c>: how far edge ends keep from each end of a plain side.</summary>
    private const float Corner = 12;

    /// <summary>
    /// The pieces of one level's edges that cross a gap between ranks, as <see cref="PlanSteps"/> finds them, and the
    /// scratch the stepped passes reuse from one level and drawing to the next.
    /// </summary>
    private sealed class Steps {
        /// <summary>Per piece: where it leaves and arrives across the flow, the ranks above and below its gap, and its track (or -1).</summary>
        internal readonly List<float> From = [], To = [];
        internal readonly List<int> Rank = [], Lower = [], Track = [];
        // A curve's piece that goes along its level has it in Track; one that runs straight past the level before its own, -2 less that own level.
        /// <summary>For curves, per piece: how many levels the pieces it has to do with take. Per rank: how high its gap should be for curves that cross.</summary>
        internal readonly List<int> Levels = [];
        internal float[] Tall = [];
        internal int[] GapLevels = [];
        /// <summary>Per segment, its first piece; one more entry closes the last.</summary>
        internal readonly List<int> First = [];
        /// <summary>
        /// Per rank: whether it holds only bends, its gap's track count, and the ends of its gap where the outer track is next to a
        /// head (1 the top, 2 the bottom). Longer than the ranks.
        /// </summary>
        internal bool[] Empty = [];
        /// <summary>Per rank: whether it holds no boxes, only labels and bends.</summary>
        internal bool[] Between = [];
        internal int[] Tracks = [];
        internal byte[] Marked = [];
        /// <summary>Per rank: the room beside the first and last track of its gap for marks drawn whole (<see cref="WholeMarks"/>).</summary>
        internal float[] TopRoom = [], BottomRoom = [];
        /// <summary>The runs near a rank of boxes, for <see cref="RoomForMarks"/>.</summary>
        internal readonly List<OuterRun> OuterRuns = [];
        // End labels: per item the room the labels below and above it take, and per rank the room its gap needs.
        internal float[] Below = [], Above = [], Need = [];
        // Ordering: the first order, the best of one attempt and the one chosen.
        internal int[] Initial = [], Found = [], Chosen = [];

        // Spread and settle: each side's runs of ends (Start, Count into SideLinks and SideRoom), and the kinds, room, wanted
        // places and offsets of one side's ends.
        internal readonly List<(int Order, int Link)> Ends = [];
        internal readonly List<EndRun> Sides = [];
        internal readonly List<int> SideLinks = [];
        internal readonly List<Vector2> Slid = [];
        internal readonly List<float> SideRoom = [];
        internal readonly HashSet<(int Vertex, bool Above)> Free = [];
        internal OrthogonalRoutes.EndKind[] Kinds = [];
        internal float[] Room = [], Wanted = [], Placed = [], Sum = [], Count = [];
        // Tracks: one gap's pieces, their ends and their tracks.
        internal readonly List<int> Pieces = [];
        internal float[] GapFrom = [], GapTo = [];
        internal int[] GapTrack = [];

        /// <summary>Per link of the level being placed, whether its edge runs up the ranks; good until the next level.</summary>
        internal bool[] Flipped = [];

        /// <summary>By link end (the upper, then the lower): whether an edge ends there with a mark.</summary>
        internal bool[] EndMarks = [];
        internal bool[] SideMarks = [];

        internal bool[] FlippedLinks(int count) {
            Grow(ref Flipped, count);
            Array.Clear(Flipped);
            return Flipped;
        }

        // Snap: each edge from one point held in place to the next, the blocks of vertices in line, and the edges to snap.
        internal readonly List<(int Upper, int Lower, float UpperOffset, float LowerOffset)> Lines = [];
        internal int[] Block = [], NextMember = [], LastMember = [], Size = [];
        internal readonly List<int> Near = [];

        /// <summary>The bends in ranks of bends alone, for a curved route.</summary>
        internal readonly List<Passing> Passing = [];

        // Label alignment: per vertex how many ends may move along the side above it and the one below, whether it is
        // lined up, and the labels and bends of the edge at hand.
        internal int[] FreeAbove = [], FreeBelow = [];
        internal bool[] Done = [];
        internal readonly List<int> Chain = [];

        internal static void Grow<T>(ref T[] array, int size) {
            if (array.Length < size)
                array = new T[Math.Max(size, array.Length * 2)];
        }

        internal void Clear() {
            From.Clear();
            To.Clear();
            Rank.Clear();
            Lower.Clear();
            Track.Clear();
            Levels.Clear();
            First.Clear();
        }

        /// <summary>Marks the ranks that hold nothing but bends, which pieces run past, in <see cref="Empty"/>.</summary>
        internal void FindEmpty(Workspace work) {
            if (Empty.Length < work.LayerCount)
                Empty = new bool[Math.Max(work.LayerCount, Empty.Length * 2)];
            Grow(ref Between, work.LayerCount);
            for (int rank = 0; rank < work.LayerCount; rank++) {
                bool bends = work.Layer(rank).Length > 0, between = bends;
                foreach (int index in work.Layer(rank)) {
                    ref readonly Vertex vertex = ref work.Vertices[index];
                    between &= vertex.Item < 0;
                    bends &= vertex.Item < 0 && !vertex.Label;
                }
                (Empty[rank], Between[rank]) = (bends, between);
            }
        }

    }

    /// <summary>Neighbouring ends on one side of a box that may move along it, between <paramref name="Low"/> and <paramref name="High"/> from its middle: the side's own span, less what the ends held on it take.</summary>
    private readonly record struct EndRun(int Vertex, bool Above, int Start, int Count, float Span, float Low, float High);

    [ThreadStatic] private static Steps? t_steps;

    private static Steps Scratch => t_steps ??= new Steps();

    /// <summary>
    /// Mermaid 13's `spread` for stepped routes: the ends on one side of a box sit around its middle, <see
    /// cref="OrthogonalRoutes.PortPitch"/> apart at most and within the side's span, in the order of where they lead. Before placement;
    /// <see cref="Settle"/> slides them once the boxes are placed.
    /// </summary>
    private void SpreadSteps(Workspace work, bool vertical) {
        Steps scratch = Scratch;
        List<(int Order, int Link)> ends = scratch.Ends;
        for (int vertex = 0; vertex < work.Count; vertex++) {
            Vertex box = work.Vertices[vertex];
            if (box.Item < 0 || _items[box.Item].Kind == ItemKind.Port)
                continue;
            float span = Span(box.Item, vertical);
            for (int side = 0; side < 2; side++) {
                bool above = side == 0;
                ends.Clear();
                foreach (int link in above ? work.LinksAbove(vertex) : work.LinksBelow(vertex)) {
                    if (!work.Fixed[(link * 2) + (above ? 1 : 0)])
                        ends.Add((work.Vertices[above ? work.Links[link].Upper : work.Links[link].Lower].Order, link));
                }
                ends.Sort();
                int count = ends.Count;
                if (count < 2) {
                    KeepFromHeld(work, vertex, above, span, PortPitch);
                    continue;
                }
                Steps.Grow(ref scratch.Kinds, count);
                Steps.Grow(ref scratch.Room, count);
                Steps.Grow(ref scratch.Placed, count);
                Span<OrthogonalRoutes.EndKind> kinds = scratch.Kinds.AsSpan(0, count);
                // An end above a box arrives at it, one below leaves it, unless its edge runs up the ranks.
                for (int i = 0; i < count; i++)
                    kinds[i] = above != scratch.Flipped[ends[i].Link] ? OrthogonalRoutes.EndKind.Arrives : OrthogonalRoutes.EndKind.Leaves;
                Span<float> room = scratch.Room.AsSpan(0, count), offsets = scratch.Placed.AsSpan(0, count);
                float total = OrthogonalRoutes.SideEnds(kinds, span, room, PortPitch), reach = vertical ? _items[box.Item].Reaches.Down : _items[box.Item].Reaches.Across;
                if (reach > span) {
                    Steps.Grow(ref scratch.SideMarks, count);
                    Span<bool> marks = scratch.SideMarks.AsSpan(0, count);
                    for (int i = 0; i < count; i++)
                        marks[i] = scratch.EndMarks[(ends[i].Link * 2) + (above ? 1 : 0)];
                    float parted = OrthogonalRoutes.PartMarks(marks, reach, room, total);
                    if (parted != total)
                        At(box.Item).Parted |= (byte)(above ? 1 : 2);
                    total = parted;
                }
                OrthogonalRoutes.Place(room, total, offsets);
                for (int i = 0; i < count; i++)
                    SetEnd(work, ends[i].Link, above, offsets[i]);
                KeepFromHeld(work, vertex, above, span, PortPitch);
            }
        }
    }

    /// <summary>Mermaid 13's <c>snap</c> and <c>bendSnap</c>: how far a block with a box in it, and one of bends only, moves at most to bring an edge into line.</summary>
    private const float SnapBox = 12, SnapBend = 24;

    /// <summary>
    /// Mermaid 13's <c>snap</c>: brings edges that are nearly straight into line, nearest first, by moving a box or bend a
    /// little across the flow along with everything already in line with it, where the vertices beside them leave room.
    /// What is in line stays in line, so each move leaves one more edge straight. Runs after <see cref="Settle"/>.
    /// </summary>
    private static void Snap(Workspace work) {
        Steps scratch = Scratch;
        scratch.FindEmpty(work);
        bool[] empty = scratch.Empty;
        List<(int Upper, int Lower, float UpperOffset, float LowerOffset)> lines = scratch.Lines;
        lines.Clear();
        // Each edge from one point that is held in place to the next, past the bends in ranks that hold nothing else.
        for (int link = 0; link < work.LinkCount; link++) {
            if (Passed(work.Links[link].Upper))
                continue;
            int last = link;
            while (Passed(work.Links[last].Lower)) {
                ReadOnlySpan<int> next = work.LinksBelow(work.Links[last].Lower);
                if (next.Length != 1)
                    break;
                last = next[0];
            }
            lines.Add((work.Links[link].Upper, work.Links[last].Lower, work.Links[link].UpperOffset, work.Links[last].LowerOffset));
        }
        // Every vertex a block of its own, to begin with; a block's members are linked through NextMember, up to its LastMember.
        int count = work.Count;
        Steps.Grow(ref scratch.Block, count);
        Steps.Grow(ref scratch.NextMember, count);
        Steps.Grow(ref scratch.LastMember, count);
        Steps.Grow(ref scratch.Size, count);
        int[] block = scratch.Block, nextMember = scratch.NextMember, lastMember = scratch.LastMember, size = scratch.Size;
        for (int v = 0; v < count; v++) {
            block[v] = v;
            nextMember[v] = -1;
            lastMember[v] = v;
            size[v] = 1;
        }
        List<int> near = scratch.Near;
        near.Clear();
        for (int k = 0; k < lines.Count; k++) {
            float d = MathF.Abs(Off(k));
            if (d < 0.01f)
                Join(lines[k].Upper, lines[k].Lower);
            else if (d <= SnapBend + OrthogonalRoutes.Rounding)
                near.Add(k);
        }
        SortTotal(CollectionsMarshal.AsSpan(near), new ByOff(work, lines));
        foreach (int k in near) {
            float d = Off(k);
            if (MathF.Abs(d) < 0.01f) {
                Join(lines[k].Upper, lines[k].Lower);
                continue;
            }
            int upper = block[lines[k].Upper], lower = block[lines[k].Lower];
            if (upper == lower)
                continue;
            // The smaller block moves, if it can; else the other.
            (int first, int second) = size[upper] <= size[lower] ? (upper, lower) : (lower, upper);
            if (Shift(first, first == upper ? d : -d, d) || Shift(second, second == upper ? d : -d, d))
                Join(lines[k].Upper, lines[k].Lower);
        }

        bool Passed(int vertex) {
            return work.Vertices[vertex].Item < 0 && !work.Vertices[vertex].Label && empty[work.Vertices[vertex].Rank];
        }

        float Off(int k) {
            return work.Vertices[lines[k].Lower].Cross + lines[k].LowerOffset - work.Vertices[lines[k].Upper].Cross - lines[k].UpperOffset;
        }

        void Join(int x, int y) {
            int keep = block[x], drop = block[y];
            if (keep == drop)
                return;
            if (size[keep] < size[drop])
                (keep, drop) = (drop, keep);
            nextMember[lastMember[keep]] = drop;
            lastMember[keep] = lastMember[drop];
            for (int v = drop; v >= 0; v = nextMember[v])
                block[v] = keep;
            size[keep] += size[drop];
        }

        // Moves block `id` by `shift`, if it may: one with a box or a border's port in it only as far as SnapBox, and
        // only where those beside it keep their room.
        bool Shift(int id, float shift, float d) {
            for (int v = id; v >= 0; v = nextMember[v]) {
                Vertex vertex = work.Vertices[v];
                if (MathF.Abs(d) > SnapBox + OrthogonalRoutes.Rounding && (vertex.Item >= 0 || vertex.Label))
                    return false;
                ReadOnlySpan<int> layer = work.Layer(vertex.Rank);
                int at = layer.IndexOf(v);
                if (at > 0 && !Room(layer[at - 1], v, -1))
                    return false;
                if (at + 1 < layer.Length && !Room(layer[at + 1], v, 1))
                    return false;
            }
            for (int v = id; v >= 0; v = nextMember[v])
                work.Vertices[v].Cross += shift;
            return true;

            bool Room(int neighbour, int v, int side) {
                return block[neighbour] == id
                || side * (work.Vertices[neighbour].Cross - work.Vertices[v].Cross - shift) >= Separation(work.Vertices[v], work.Vertices[neighbour]) - 0.01f;
            }
        }
    }

    /// <summary>The edges to snap, nearest to straight first.</summary>
    private readonly struct ByOff(Workspace work, List<(int Upper, int Lower, float UpperOffset, float LowerOffset)> lines) : IComparer<int> {
        public int Compare(int x, int y) {
            int order = MathF.Abs(Off(x)).CompareTo(MathF.Abs(Off(y)));
            return order != 0 ? order : x.CompareTo(y);
        }

        private float Off(int k) => work.Vertices[lines[k].Lower].Cross + lines[k].LowerOffset - work.Vertices[lines[k].Upper].Cross - lines[k].UpperOffset;
    }

    /// <summary>
    /// Mermaid 13's <c>alignLabels</c>: brings the labels and bends of each edge into line with an end of the edge, so that it
    /// runs straight from that end and turns once, at the other: with the end that has fewer ends beside it on its box, or else
    /// the nearer one, as far as what is beside them in their ranks leaves room. Where they share no such line, each is brought
    /// into line with the nearest point above or below it that is held in place. Runs before <see cref="Settle"/>, whose ends
    /// then slide to meet the line.
    /// </summary>
    private void AlignLabels(Workspace work) {
        Steps scratch = Scratch;
        scratch.FindEmpty(work);
        bool[] empty = scratch.Empty;
        int count = work.Count;
        Steps.Grow(ref scratch.FreeAbove, count);
        Steps.Grow(ref scratch.FreeBelow, count);
        Steps.Grow(ref scratch.Done, count);
        int[] freeAbove = scratch.FreeAbove, freeBelow = scratch.FreeBelow;
        bool[] done = scratch.Done;
        Array.Clear(freeAbove, 0, count);
        Array.Clear(freeBelow, 0, count);
        Array.Clear(done, 0, count);
        for (int link = 0; link < work.LinkCount; link++) {
            if (!work.Fixed[link * 2])
                freeBelow[work.Links[link].Upper]++;
            if (!work.Fixed[(link * 2) + 1])
                freeAbove[work.Links[link].Lower]++;
        }
        List<int> chain = scratch.Chain;
        for (int rank = 1; rank < work.LayerCount - 1; rank++) {
            foreach (int vertex in work.Layer(rank)) {
                if (InPlace(vertex) && !done[vertex])
                    AlignEdge(vertex);
            }
        }

        // A label, or a bend in a rank that holds something besides bends.
        bool InPlace(int vertex) {
            return IsBend(vertex) && (work.Vertices[vertex].Label || !empty[work.Vertices[vertex].Rank]);
        }

        bool IsBend(int vertex) {
            return work.Vertices[vertex].Item < 0;
        }

        void AlignEdge(int vertex) {
            int top = vertex;
            while (IsBend(work.Links[work.LinksAbove(top)[0]].Upper))
                top = work.Links[work.LinksAbove(top)[0]].Upper;
            chain.Clear();
            int bottom = top;
            float low = float.NegativeInfinity, high = float.PositiveInfinity;
            for (int bend = top; IsBend(bend); bend = work.Links[work.LinksBelow(bend)[0]].Lower) {
                bottom = bend;
                if (!InPlace(bend))
                    continue;
                done[bend] = true;
                chain.Add(bend);
                (float least, float most) = Room(bend);
                low = MathF.Max(low, least);
                high = MathF.Min(high, most);
            }
            if (low <= high + OrthogonalRoutes.Rounding) {
                float line = OrthogonalRoutes.LineUp(work.Vertices[chain[0]].Cross, EndAt(work.LinksAbove(top)[0], above: true), EndAt(work.LinksBelow(bottom)[0], above: false), low, high);
                foreach (int bend in chain)
                    work.Vertices[bend].Cross = line;
                return;
            }
            foreach (int bend in chain) {
                (float least, float most) = Room(bend);
                if (least <= most + OrthogonalRoutes.Rounding)
                    work.Vertices[bend].Cross = OrthogonalRoutes.LineUp(work.Vertices[bend].Cross, EndAt(Follow(bend, above: true), above: true), EndAt(Follow(bend, above: false), above: false), least, most);
            }
        }

        // The link that reaches the next point held in place, up or down from a bend, past the bends in ranks that hold nothing else.
        int Follow(int bend, bool above) {
            int link = (above ? work.LinksAbove(bend) : work.LinksBelow(bend))[0];
            while (true) {
                int next = above ? work.Links[link].Upper : work.Links[link].Lower;
                if (!IsBend(next) || InPlace(next))
                    return link;
                link = (above ? work.LinksAbove(next) : work.LinksBelow(next))[0];
            }
        }

        // Where a link ends, up or down, and how many ends share that side of the box there: none at a point that is not on a box.
        (float At, int Beside) EndAt(int link, bool above) {
            Link ends = work.Links[link];
            int other = above ? ends.Upper : ends.Lower;
            int item = work.Vertices[other].Item;
            int beside = item < 0 || _items[item].Kind == ItemKind.Port ? 0 : above ? freeBelow[other] : freeAbove[other];
            return (work.Vertices[other].Cross + (above ? ends.UpperOffset : ends.LowerOffset), beside);
        }

        // The room its neighbours in its rank leave a label or bend: a full gap from a box or between two labels or two
        // bends, half of one between a label and a line that passes it.
        (float Least, float Most) Room(int vertex) {
            ReadOnlySpan<int> layer = work.Layer(work.Vertices[vertex].Rank);
            int at = work.Vertices[vertex].Order;
            return (at > 0 ? work.Vertices[layer[at - 1]].Cross + Clear(layer[at - 1], 1) : float.NegativeInfinity,
                at + 1 < layer.Length ? work.Vertices[layer[at + 1]].Cross - Clear(layer[at + 1], -1) : float.PositiveInfinity);

            float Clear(int neighbour, int side) {
                ref readonly Vertex self = ref work.Vertices[vertex];
                ref readonly Vertex other = ref work.Vertices[neighbour];
                float gap = other.Item >= 0 && _items[other.Item].Kind != ItemKind.Port ? (Gap(other) + Gap(self)) / 2
                    : other.Item < 0 && other.Label == self.Label ? Gap(self) : Gap(self) / 2;
                return ((other.Breadth + self.Breadth) / 2) + (side * other.Lean) + gap;
            }
        }
    }

    /// <summary>
    /// The part of a box's side that edge ends spread along: its own, else all but <see cref="Corner"/> at each end, or on a
    /// cluster all but its padding (Mermaid 13's compound-layer.ts <c>layerNodes</c>).
    /// </summary>
    private float Span(int item, bool vertical) {
        ref readonly Item box = ref _items.Change()[item];
        return MathF.Max(0, box.Spans is { } spans ? vertical ? spans.Down : spans.Across
            : (vertical ? box.Width : box.Height) - (2 * (box.Kind == ItemKind.Cluster ? box.Insets.Left : Corner)));
    }

    /// <summary>How far apart the ends on one side of a box must be for their marks to stay clear of each other; 0 where ends may share a place.</summary>
    internal float MarkPitch { get; set; }

    /// <summary>
    /// Grows each box whose fuller side is too short for its ends' marks beside each other, by no more than they need. Mermaid 13
    /// keeps the box's size and draws the marks over each other. Whether any box grew.
    /// </summary>
    private bool MakeRoomForMarks() {
        if (MarkPitch <= 0)
            return false;
        bool grew = false;
        int[] ends = ArrayPool<int>.Shared.Rent(_items.Count * 2);
        ends.AsSpan(0, _items.Count * 2).Clear();
        foreach (Level level in _levels) {
            foreach (Segment segment in level.Segments) {
                (int top, int bottom) = segment.Flipped ? (segment.To, segment.From) : (segment.From, segment.To);
                ends[(top * 2) + 1]++;
                ends[bottom * 2]++;
            }
            bool vertical = IsVertical(level.Direction);
            foreach (int index in level.Items) {
                ref Item box = ref At(index);
                int count = Math.Max(ends[index * 2], ends[(index * 2) + 1]);
                if (box.Kind != ItemKind.Node || count < 2)
                    continue;
                float breadth = ((count - 1) * MarkPitch) + (2 * Corner);
                ref float side = ref vertical ? ref box.Width : ref box.Height;
                if (side >= breadth)
                    continue;
                side = breadth;
                grew = true;
            }
        }
        ArrayPool<int>.Shared.Return(ends);
        return grew;
    }

    /// <summary>Sets the part of a node's sides that edge ends spread along (Mermaid 13's per-shape `span`), when ranks run down and across.</summary>
    internal void SetSpans(int item, float down, float across) => At(item).Spans = (down, across);

    /// <summary>Sets how much of a node's sides across a downward flow a straight line may end on (<see cref="OrthogonalRoutes.StraightSpan"/>).</summary>
    internal void SetStraight(int item, float down) => At(item).Straight = down;

    /// <summary>Sets how much of a node's sides ends with a mark may take (<see cref="OrthogonalRoutes.SideReaches"/>).</summary>
    internal void SetReaches(int item, Vector2 reaches) => At(item).Reaches = (reaches.X, reaches.Y);

    /// <summary>
    /// Mermaid 13's `settle`: the ends that share a side slide towards where their edges go, keeping their order and
    /// spacing, so that an edge whose two sides face each other runs straight. An end with a side to itself stays in the
    /// middle. On a cluster they keep clear of the lines that pass through its border. Runs once the boxes are placed.
    /// </summary>
    private void Settle(Workspace work, bool vertical) {
        Steps scratch = Scratch;
        scratch.FindEmpty(work);
        bool[] empty = scratch.Empty;
        List<EndRun> sides = scratch.Sides;
        List<int> sideLinks = scratch.SideLinks;
        HashSet<(int Vertex, bool Above)> free = scratch.Free;
        sides.Clear();
        sideLinks.Clear();
        scratch.SideRoom.Clear();
        free.Clear();
        int most = 0;
        for (int vertex = 0; vertex < work.Count; vertex++) {
            Vertex box = work.Vertices[vertex];
            if (box.Item < 0 || _items[box.Item].Kind == ItemKind.Port)
                continue;
            for (int side = 0; side < 2; side++) {
                bool above = side == 0;
                int count = 0;
                foreach (int link in above ? work.LinksAbove(vertex) : work.LinksBelow(vertex))
                    count += work.Fixed[(link * 2) + (above ? 1 : 0)] ? 0 : 1;
                if (count < 2)
                    continue;
                most = Math.Max(most, AddRuns(work, vertex, above, Span(box.Item, vertical), PortPitch));
                free.Add((vertex, above));
            }
        }
        Steps.Grow(ref scratch.Wanted, most);
        Steps.Grow(ref scratch.Placed, most);
        Steps.Grow(ref scratch.Sum, most);
        Steps.Grow(ref scratch.Count, most);
        for (int pass = 0, moved = 1; moved > 0 && pass < 6; pass++) {
            WorkWatch.Check();
            moved = 0;
            foreach (EndRun run in sides) {
                ReadOnlySpan<int> links = CollectionsMarshal.AsSpan(sideLinks).Slice(run.Start, run.Count);
                Span<float> wanted = scratch.Wanted.AsSpan(0, run.Count), offsets = scratch.Placed.AsSpan(0, run.Count);
                for (int j = 0; j < links.Length; j++) {
                    wanted[j] = Wanted(links[j], run.Vertex, run.Above, run.Span, pass > 0);
                    offsets[j] = End(work, links[j], run.Above);
                }
                moved += FitRun(work, run, links, wanted, offsets);
            }
        }

        // Where an end on a side of `vertex` should be, from the middle of the side: toward the next point its edge
        // reaches that is held in place, past bends in ranks that hold nothing else.
        float Wanted(int link, int vertex, bool above, float span, bool again) {
            int other = above ? work.Links[link].Upper : work.Links[link].Lower;
            float otherEnd = above ? work.Links[link].UpperOffset : work.Links[link].LowerOffset;
            while (work.Vertices[other].Item < 0 && !work.Vertices[other].Label && empty[work.Vertices[other].Rank]) {
                ReadOnlySpan<int> next = above ? work.LinksAbove(other) : work.LinksBelow(other);
                if (next.Length != 1)
                    break;
                link = next[0];
                otherEnd = above ? work.Links[next[0]].UpperOffset : work.Links[next[0]].LowerOffset;
                other = above ? work.Links[next[0]].Upper : work.Links[next[0]].Lower;
            }
            Vertex far = work.Vertices[other];
            float width = far.Item >= 0 && !work.Fixed[(link * 2) + (above ? 0 : 1)] && free.Contains((other, !above)) ? Span(far.Item, vertical) : 0;
            return OrthogonalRoutes.Wanted(work.Vertices[vertex].Cross, span, far.Cross + otherEnd, far.Cross, width, again);
        }
    }

    /// <summary>
    /// Adds the runs of free ends on one side of a box to <see cref="Steps.Sides"/>, in the order of where they lead: an end
    /// held on a port divides them and keeps <paramref name="gap"/> clear. The room between a run's ends is as it is now, and
    /// stays as they slide. Returns how many ends the longest run has.
    /// </summary>
    private static int AddRuns(Workspace work, int vertex, bool above, float span, float gap) {
        Steps scratch = Scratch;
        List<(int Order, int Link)> ends = scratch.Ends;
        ends.Clear();
        foreach (int link in above ? work.LinksAbove(vertex) : work.LinksBelow(vertex))
            ends.Add((work.Vertices[above ? work.Links[link].Upper : work.Links[link].Lower].Order, link));
        ends.Sort();
        int most = 0;
        float low = -span / 2;
        for (int i = 0; i < ends.Count; i++) {
            if (Held(i)) {
                low = End(work, ends[i].Link, above) + gap;
                continue;
            }
            int start = scratch.SideLinks.Count;
            for (; i < ends.Count && !Held(i); i++) {
                scratch.SideLinks.Add(ends[i].Link);
                scratch.SideRoom.Add(scratch.SideLinks.Count - 1 == start ? 0 : End(work, ends[i].Link, above) - End(work, ends[i - 1].Link, above));
            }
            int count = scratch.SideLinks.Count - start;
            float high = i < ends.Count ? End(work, ends[i].Link, above) - gap : span / 2;
            scratch.Sides.Add(new EndRun(vertex, above, start, count, span, low, high));
            most = Math.Max(most, count);
            i--;
        }
        return most;

        bool Held(int i) {
            return work.Fixed[(ends[i].Link * 2) + (above ? 1 : 0)];
        }
    }

    /// <summary>Slides a run's ends to their <paramref name="wanted"/> places as far as its room lets them; returns how many moved.</summary>
    private static int FitRun(Workspace work, in EndRun run, ReadOnlySpan<int> links, ReadOnlySpan<float> wanted, Span<float> offsets) {
        Steps scratch = Scratch;
        int moved = OrthogonalRoutes.Fit(wanted, CollectionsMarshal.AsSpan(scratch.SideRoom).Slice(run.Start, run.Count), run.Low, run.High, offsets,
            scratch.Sum.AsSpan(0, run.Count), scratch.Count.AsSpan(0, run.Count));
        for (int j = 0; j < links.Length; j++)
            SetEnd(work, links[j], run.Above, offsets[j]);
        return moved;
    }

    private static float End(Workspace work, int link, bool above) => above ? work.Links[link].LowerOffset : work.Links[link].UpperOffset;

    private static void SetEnd(Workspace work, int link, bool above, float offset) {
        ref Link end = ref work.Links[link];
        end = above ? end with { LowerOffset = offset } : end with { UpperOffset = offset };
    }

    /// <summary>
    /// Mermaid 13's <c>markOuterHeads</c> (core/src/layout/layered/layered.ts): a head at an end of a gap needs room only beside the
    /// track nearest its box, so the ends of gaps where that track's edge has one are marked. A gap of one track has enough.
    /// </summary>
    private void MarkOuterHeads(Steps steps, ReadOnlySpan<Segment> segments) {
        for (int s = 0; s < segments.Length; s++) {
            int first = steps.First[s], last = steps.First[s + 1] - 1;
            if (first > last)
                continue;
            // The part of an edge inside a cluster has its head where the part ends, as in 13.0.0, wherever the edge's own are.
            int heads = segments[s].Common ? _edges[segments[s].Edge].Heads : 1;
            int top = steps.Rank[first], bottom = steps.Rank[last];
            if (steps.Tracks[top] > 1 && steps.Track[first] == 0 && (heads & (segments[s].Flipped ? 1 : 2)) != 0)
                steps.Marked[top] |= 1;
            if (steps.Tracks[bottom] > 1 && steps.Track[last] == steps.Tracks[bottom] - 1 && (heads & (segments[s].Flipped ? 2 : 1)) != 0)
                steps.Marked[bottom] |= 2;
        }
    }

    /// <summary>
    /// The room beside a gap's tracks for each to turn past the mark at its edge's end (<see cref="WholeMarks"/>). Mermaid 13
    /// keeps <see cref="HeadRoom"/> for every kind of head, less than a cardinality's mark: a line that turns before its end
    /// leaves the circle beside it. A line of another edge that runs across the mark goes past it too.
    /// </summary>
    private void RoomForMarks(Steps steps, ReadOnlySpan<Segment> segments) {
        FindOuterRuns(steps, segments);
        for (int s = 0; s < segments.Length; s++) {
            int first = steps.First[s], last = steps.First[s + 1] - 1;
            if (first > last)
                continue;
            ref readonly Edge edge = ref CollectionsMarshal.AsSpan(_edges)[segments[s].Edge];
            float tail = segments[s].From == edge.From ? edge.TailMark : 0, head = segments[s].To == edge.To ? edge.HeadMark : 0;
            (float upper, float lower) = segments[s].Flipped ? (head, tail) : (tail, head);
            int top = steps.Rank[first], bottom = steps.Rank[last];
            if (steps.Track[first] >= 0)
                steps.TopRoom[top] = MathF.Max(steps.TopRoom[top], Beside(upper, steps.Track[first]));
            if (steps.Track[last] >= 0)
                steps.BottomRoom[bottom] = MathF.Max(steps.BottomRoom[bottom], Beside(lower, steps.Tracks[bottom] - 1 - steps.Track[last]));
            if (upper > 0)
                steps.TopRoom[top] = MathF.Max(steps.TopRoom[top], Past(steps, top, steps.From[first], upper, steps.TopRoom[top], fromTop: true));
            if (lower > 0)
                steps.BottomRoom[bottom] = MathF.Max(steps.BottomRoom[bottom], Past(steps, bottom, steps.To[last], lower, steps.BottomRoom[bottom], fromTop: false));
        }

        // What a mark needs beside the lines on other tracks that cross its own line, the nearest track first.
        static float Past(Steps steps, int rank, float at, float mark, float room, bool fromTop) {
            float need = PastMark(mark);
            for (int between = 0; between < steps.Tracks[rank] && need > room; between++, need -= OrthogonalRoutes.TrackPitch) {
                if (Crossed(CollectionsMarshal.AsSpan(steps.OuterRuns), rank, fromTop ? between : steps.Tracks[rank] - 1 - between, at))
                    return need;
            }
            return room;
        }

        // What a mark and the rounded corner past it need beyond the margin and the tracks between it and its own.
        static float Beside(float mark, int tracks) {
            return mark == 0 ? 0 : mark + PixelEdges.DefaultCornerRadius - OrthogonalRoutes.TrackMargin - (tracks * OrthogonalRoutes.TrackPitch);
        }
    }

    /// <summary>Between a mark and a line that crosses its edge past it.</summary>
    private const float MarkClear = 3;

    /// <summary>The room a line on the nearest track needs beyond the margin to pass a mark.</summary>
    private static float PastMark(float mark) => mark + MarkClear - OrthogonalRoutes.TrackMargin;

    /// <summary>A piece that runs along a track, by the rank above its gap. Once sorted, <see cref="High"/> is the highest of its track so far.</summary>
    private readonly record struct OuterRun(int Rank, int Track, float Low, float High);

    /// <summary>
    /// The pieces on the tracks so near a rank of boxes that a mark can reach them, sorted, so that <see cref="Crossed"/>
    /// finds the one across an end without a look at the others.
    /// </summary>
    private void FindOuterRuns(Steps steps, ReadOnlySpan<Segment> segments) {
        List<OuterRun> runs = steps.OuterRuns;
        runs.Clear();
        ReadOnlySpan<Edge> edges = CollectionsMarshal.AsSpan(_edges);
        float longest = 0;
        foreach (ref readonly Segment segment in segments) {
            ref readonly Edge edge = ref edges[segment.Edge];
            longest = MathF.Max(longest, MathF.Max(edge.TailMark, edge.HeadMark));
        }
        float reach = PastMark(longest);
        if (longest == 0 || reach <= 0)
            return;
        for (int p = 0; p < steps.From.Count; p++) {
            int track = steps.Track[p], rank = steps.Rank[p];
            if (track >= 0 && Math.Min(track, steps.Tracks[rank] - 1 - track) * OrthogonalRoutes.TrackPitch < reach)
                runs.Add(new OuterRun(rank, track, MathF.Min(steps.From[p], steps.To[p]), MathF.Max(steps.From[p], steps.To[p])));
        }
        runs.Sort(static (a, b) => a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank) : a.Track != b.Track ? a.Track.CompareTo(b.Track) : a.Low.CompareTo(b.Low));
        Span<OuterRun> sorted = CollectionsMarshal.AsSpan(runs);
        for (int i = 1; i < sorted.Length; i++) {
            if (sorted[i].Rank == sorted[i - 1].Rank && sorted[i].Track == sorted[i - 1].Track && sorted[i].High < sorted[i - 1].High)
                sorted[i] = sorted[i] with { High = sorted[i - 1].High };
        }
    }

    /// <summary>Whether a run on a track goes across a place: the last to start before it, or one before that, ends past it.</summary>
    private static bool Crossed(ReadOnlySpan<OuterRun> runs, int rank, int track, float at) {
        int low = 0, high = runs.Length;
        while (low < high) {
            int middle = (low + high) / 2;
            OuterRun run = runs[middle];
            if (run.Rank != rank ? run.Rank < rank : run.Track != track ? run.Track < track : run.Low < at)
                low = middle + 1;
            else
                high = middle;
        }
        return low > 0 && runs[low - 1].Rank == rank && runs[low - 1].Track == track && runs[low - 1].High > at;
    }

    /// <summary>
    /// Finds the pieces of every segment that cross a gap, past ranks that hold only bends, and gives those that do not
    /// run straight a track. Crosses are the vertices' own, before the level's shift. The result is scratch, good until
    /// the next level is placed.
    /// </summary>
    private Steps PlanSteps(Level level, Workspace work, Span<Segment> segments, int[] chains, int[] vertexOf) {
        Steps steps = Scratch;
        steps.Clear();
        steps.FindEmpty(work);
        if (steps.Tracks.Length < work.LayerCount)
            steps.Tracks = new int[Math.Max(work.LayerCount, steps.Tracks.Length * 2)];
        Array.Clear(steps.Tracks);
        for (int s = 0; s < segments.Length; s++) {
            ref Segment segment = ref segments[s];
            (int top, int bottom) = segment.Flipped ? (segment.To, segment.From) : (segment.From, segment.To);
            int bends = _items[bottom].Rank - _items[top].Rank - 1;
            int firstLink = chains[s] - level.Items.Count + s;
            steps.First.Add(steps.From.Count);
            float at = work.Vertices[vertexOf[top]].Cross + work.Links[firstLink].UpperOffset;
            int rank = _items[top].Rank;
            // An edge that keeps a bend to stay clear of its twin is drawn through its bends, as is one that passes labels.
            if (Linear || (Curved && DrawnThrough(steps, work.Vertices.AsSpan(chains[s], bends))))
                continue;
            for (int b = 0; b < bends; b++) {
                Vertex bend = work.Vertices[chains[s] + b];
                if (steps.Empty[bend.Rank])
                    continue;
                Add(steps, at, bend.Cross, rank, bend.Rank);
                (at, rank) = (bend.Cross, bend.Rank);
            }
            Add(steps, at, work.Vertices[vertexOf[bottom]].Cross + work.Links[firstLink + bends].LowerOffset, rank, _items[bottom].Rank);
        }
        steps.First.Add(steps.From.Count);
        if (Curved)
            return steps;
        AssignTracks(steps);
        Steps.Grow(ref steps.Marked, work.LayerCount);
        Array.Clear(steps.Marked);
        if (HeadRoom > 0)
            MarkOuterHeads(steps, segments);
        Steps.Grow(ref steps.TopRoom, work.LayerCount);
        Steps.Grow(ref steps.BottomRoom, work.LayerCount);
        Array.Clear(steps.TopRoom);
        Array.Clear(steps.BottomRoom);
        if (WholeMarks)
            RoomForMarks(steps, segments);
        return steps;

        static void Add(Steps steps, float from, float to, int rank, int lower) {
            steps.From.Add(from);
            steps.To.Add(to);
            steps.Rank.Add(rank);
            steps.Lower.Add(lower);
            steps.Track.Add(-1);
            steps.Levels.Add(0);
        }

        static bool DrawnThrough(Steps steps, ReadOnlySpan<Vertex> bends) {
            foreach (Vertex bend in bends) {
                if (steps.Empty[bend.Rank] != bend.OnLine)
                    return true;
            }
            return false;
        }
    }

    /// <summary>Whether a piece runs so far across its gap that it goes along its level, rather than past it in one curve.</summary>
    private static bool RunsOnLevel(Steps steps, int piece, float room) =>
        MathF.Abs(steps.From[piece] - steps.To[piece]) > OrthogonalRoutes.LevelWide * room;

    /// <summary>
    /// Mermaid 13's <c>roomForEnds</c>: the room each gap needs for the end labels (<see cref="SetEndRooms"/>) beside the
    /// ends of the rank above it and of the next rank that holds more than bends; a node's labels on one side may stand one
    /// past another, so each end makes room for all of them. Per rank, good until the next level.
    /// </summary>
    private float[] RoomForEnds(ReadOnlySpan<Segment> segments, Steps steps, int rows, bool vertical) {
        int items = _items.Count;
        Steps.Grow(ref steps.Below, items);
        Steps.Grow(ref steps.Above, items);
        Steps.Grow(ref steps.Need, rows);
        Array.Clear(steps.Below, 0, items);
        Array.Clear(steps.Above, 0, items);
        Array.Clear(steps.Need, 0, rows);
        for (int pass = 0; pass < 2; pass++) {
            foreach (ref readonly Segment segment in segments) {
                Edge edge = _edges[segment.Edge];
                if (edge.IsLoop)
                    continue;
                float tail = segment.From == edge.From ? Along(edge.TailEnd) : 0, head = segment.To == edge.To ? Along(edge.HeadEnd) : 0;
                (int top, int bottom, float upper, float lower) = segment.Flipped ? (segment.To, segment.From, head, tail) : (segment.From, segment.To, tail, head);
                if (pass == 0) {
                    steps.Below[top] += upper;
                    steps.Above[bottom] += lower;
                    continue;
                }
                if (upper <= 0 && lower <= 0)
                    continue;
                int from = _items[top].Rank, to = _items[bottom].Rank;
                if (to <= from)
                    continue;
                int next = from + 1, previous = to - 1;
                while (next < to && steps.Empty[next])
                    next++;
                while (previous > from && steps.Empty[previous])
                    previous--;
                (upper, lower) = (steps.Below[top], steps.Above[bottom]);
                if (next == to) {
                    Grow(from, upper + lower);
                }
                else {
                    Grow(from, upper);
                    Grow(previous, lower);
                }
            }
        }
        return steps.Need;

        float Along(Vector2 room) {
            return vertical ? room.Y : room.X;
        }

        void Grow(int rank, float side) {
            if (side > 0)
                steps.Need[rank] = MathF.Max(steps.Need[rank], side);
        }
    }

    /// <summary>Gives every piece that does not run straight a track of its gap (Mermaid 13's <c>assignTracks</c>, for <c>tracks</c>).</summary>
    /// <param name="steps">The pieces.</param>
    /// <param name="start">For curves, where each rank starts and ends along the flow before its gaps grow; else empty.</param>
    /// <param name="stop">See <paramref name="start"/>.</param>
    private void AssignTracks(Steps steps, ReadOnlySpan<float> start = default, ReadOnlySpan<float> stop = default) {
        List<int> pieces = steps.Pieces;
        pieces.Clear();
        for (int k = 0; k < steps.From.Count; k++) {
            // A held end cannot slide into line: however little it is off, its line turns on a track.
            if (MathF.Abs(steps.From[k] - steps.To[k]) >= (HoldsEnds ? 0.01f : OrthogonalRoutes.InLine))
                pieces.Add(k);
        }
        // By gap, then as they came.
        SortTotal(CollectionsMarshal.AsSpan(pieces), new ByRank(steps.Rank));
        for (int first = 0, end; first < pieces.Count; first = end) {
            int rank = steps.Rank[pieces[first]];
            for (end = first + 1; end < pieces.Count && steps.Rank[pieces[end]] == rank;)
                end++;
            int count = end - first;
            Steps.Grow(ref steps.GapFrom, count);
            Steps.Grow(ref steps.GapTo, count);
            Steps.Grow(ref steps.GapTrack, count);
            for (int i = 0; i < count; i++) {
                steps.GapFrom[i] = steps.From[pieces[first + i]];
                steps.GapTo[i] = steps.To[pieces[first + i]];
            }
            Span<int> tracks = steps.GapTrack.AsSpan(0, count);
            if (!start.IsEmpty) {
                Steps.Grow(ref steps.GapLevels, count);
                Span<int> levels = steps.GapLevels.AsSpan(0, count);
                float room = start[steps.Lower[pieces[first]]] - stop[rank];
                steps.Tracks[rank] = OrthogonalRoutes.Levels(steps.GapFrom.AsSpan(0, count), steps.GapTo.AsSpan(0, count), room, tracks, levels, out steps.Tall[rank]);
                for (int i = 0; i < count; i++) {
                    int piece = pieces[first + i];
                    steps.Levels[piece] = levels[i];
                    steps.Track[piece] = tracks[i] >= 0 && RunsOnLevel(steps, piece, room) ? tracks[i] : tracks[i] > 0 ? -2 - tracks[i] : -1;
                }
                continue;
            }
            steps.Tracks[rank] = OrthogonalRoutes.Tracks(steps.GapFrom.AsSpan(0, count), steps.GapTo.AsSpan(0, count), tracks, HoldsEnds);
            for (int i = 0; i < count; i++)
                steps.Track[pieces[first + i]] = tracks[i];
        }
    }

    private readonly struct ByRank(List<int> rank) : IComparer<int> {
        public int Compare(int x, int y) {
            int order = rank[x].CompareTo(rank[y]);
            return order != 0 ? order : x.CompareTo(y);
        }
    }
}
