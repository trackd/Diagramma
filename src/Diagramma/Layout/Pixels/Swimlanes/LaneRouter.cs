using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Swimlanes;

/// <summary>A point of a lane route. Double, as Mermaid 13 computes it: its passes compare for equality and to within 1e-6.</summary>
internal readonly record struct LanePoint(double X, double Y);

/// <summary>A side of a box, in the flow's own frame: ranks grow down.</summary>
internal enum LaneFace : byte { Top, Bottom, Left, Right }

/// <summary>The outlines whose side faces end in a vertex (Mermaid 13's <c>isDiamondShape</c> and <c>isHexagonShape</c>).</summary>
internal enum LaneShape : byte { Flat, Diamond, Hexagon }

/// <summary>A box the router reads: its middle, its layout size, the size it is drawn at and the lane it stands in (-1: none).</summary>
internal struct LaneBox {
    internal double X, Y, Width, Height, DrawnWidth, DrawnHeight;
    internal int Lane;
    internal LaneShape Shape;
    /// <summary>A lane, a nested group or a label's node: routes run through it.</summary>
    internal bool Open;
}

/// <summary>An edge the router routes, between two boxes. One from a box to itself gets no route here.</summary>
internal readonly record struct LaneLink(int From, int To, bool Labelled);

/// <summary>
/// Mermaid 13's swimlane router (core/src/layout/swimlane/orthogonalRouter/router.ts), step by step: the side each end takes
/// (6.1, 6.2), where on it the end sits (6.3), a route from anchor to anchor over the lines the routes share (pipes), and then
/// the tracks of each shared line, ordered to cross less (phase 2) and set apart (phase 3). The boxes stand in the flow's
/// frame, ranks growing down; a sideways diagram is routed turned.
/// </summary>
internal sealed partial class LaneRouter {
    private const double Epsilon = 1e-6;
    /// <summary>The room kept round a box (<c>NODE_PADDING</c>), and how far from that the lines beside it run (<c>*_PIPE_MARGIN</c>).</summary>
    private const double Padding = 8, Margin = 15;
    /// <summary>How far past a box in the way the search looks (<c>ROUTING_MARGIN</c>), and past the two anchors.</summary>
    private const double Detour = 25, Around = 50;
    /// <summary>How far an end leaves a box straight before it may turn (<c>ANCHOR_OFFSET</c>).</summary>
    private const double Anchor = 20;
    /// <summary>How far apart a face's ends are at least and at most, and how much of a diamond's face they spread over.</summary>
    private const double LeastPort = 8, MostPort = 20, DiamondPorts = 0.3;

    private LaneBox[] _boxes = [];
    private LaneLink[] _links = [];
    private int _boxCount, _linkCount;
    /// <summary>The closed boxes, grown by <see cref="Padding"/>, in box order; and each box's place among them, or -1.</summary>
    private readonly List<(double Left, double Top, double Right, double Bottom, int Box)> _walls = [];
    private readonly List<int> _wallOf = [];
    /// <summary>How many edges each box has.</summary>
    private readonly List<int> _incident = [];
    private readonly List<Ends> _ends = [];
    private readonly Dictionary<(int Box, LaneFace Face), int> _load = [];
    private readonly HashSet<(int Box, LaneFace Face)> _arrivals = [], _departures = [];
    private readonly List<(int Box, LaneFace Face, bool Head, double Other, int Link)> _ports = [];
    private readonly Dictionary<(int Box, LaneFace Face), (int Count, bool Labelled)> _faces = [];
    private readonly List<int> _order = [], _siblings = [];
    private readonly List<LanePoint> _path = [], _full = [], _corners = [];

    /// <summary>An edge's two ends: the faces they take, and how far off a face's middle each sits (NaN: alone on it).</summary>
    private struct Ends {
        internal LaneFace Leave, Arrive;
        internal double LeaveOffset, ArriveOffset;
        /// <summary>From the tail's middle to the head's.</summary>
        internal double Dx, Dy;
        internal readonly bool HasOffset => !double.IsNaN(LeaveOffset) || !double.IsNaN(ArriveOffset);
    }

    /// <summary>
    /// Routes every link. <paramref name="routes"/> gets each one's points from port to port, and is left empty for a link from
    /// a box to itself.
    /// </summary>
    internal void Route(LaneBox[] boxes, int boxCount, LaneLink[] links, int linkCount, List<LanePoint>[] routes) {
        (_boxes, _boxCount, _links, _linkCount) = (boxes, boxCount, links, linkCount);
        _walls.Clear();
        _wallOf.Clear();
        for (int i = 0; i < boxCount; i++) {
            ref readonly LaneBox box = ref boxes[i];
            _wallOf.Add(box.Open ? -1 : _walls.Count);
            if (!box.Open)
                _walls.Add((box.X - (box.Width / 2) - Padding, box.Y - (box.Height / 2) - Padding, box.X + (box.Width / 2) + Padding, box.Y + (box.Height / 2) + Padding, i));
        }
        SortWalls();
        _incident.Clear();
        CollectionsMarshal.SetCount(_incident, boxCount);
        Span<int> incident = CollectionsMarshal.AsSpan(_incident);
        incident.Clear();
        foreach (LaneLink link in links.AsSpan(0, linkCount)) {
            if (link.From == link.To)
                continue;
            incident[link.From]++;
            incident[link.To]++;
        }
        ResetLines();
        ChooseFaces();
        SpreadPorts();
        OrderLinks();
        int left = 0;
        foreach (int link in _order) {
            routes[link].Clear();
            left += links[link].From != links[link].To && !IsMaybeStraight(link) ? 1 : 0;
        }
        foreach (int link in _order) {
            if (links[link].From == links[link].To)
                continue;
            // A path takes a look at every box, and at least two legs do; a run on a track takes one more when it is set apart.
            LaneWork.Foresee(_walls.Count * ((3L * left) + _segments.Count));
            left -= IsMaybeStraight(link) ? 0 : 1;
            RouteLink(link, routes[link]);
        }
        ReleaseSearch();
        ReduceCrossings();
        SetTracksApart();
        for (int link = 0; link < linkCount; link++) {
            if (_linkSegments[link].Count > 0)
                Rebuild(link, routes[link]);
        }
    }

    private static bool IsUpright(LaneFace face) => face is LaneFace.Top or LaneFace.Bottom;

    /// <summary>
    /// Mermaid 13's <c>chooseOrthogonalSide</c>: the face toward a point (<paramref name="dx"/>, <paramref name="dy"/>) away,
    /// along the flow unless the point lies more than three times as far across.
    /// </summary>
    internal static LaneFace FaceToward(double dx, double dy) {
        double across = Math.Abs(dx), along = Math.Abs(dy);
        return along > Epsilon && along * 3 >= across ? dy > 0 ? LaneFace.Bottom : LaneFace.Top
            : across > Epsilon ? dx > 0 ? LaneFace.Right : LaneFace.Left
            : LaneFace.Bottom;
    }

    /// <summary>Steps 6.1 to 6.2c: the face each end takes.</summary>
    private void ChooseFaces() {
        _ends.Clear();
        _load.Clear();
        for (int i = 0; i < _linkCount; i++) {
            LaneLink link = _links[i];
            double dx = _boxes[link.To].X - _boxes[link.From].X, dy = _boxes[link.To].Y - _boxes[link.From].Y;
            var ends = new Ends { Dx = dx, Dy = dy, Leave = FaceToward(dx, dy), Arrive = FaceToward(-dx, -dy), LeaveOffset = double.NaN, ArriveOffset = double.NaN };
            _ends.Add(ends);
            if (link.From == link.To)
                continue;
            CollectionsMarshal.GetValueRefOrAddDefault(_load, (link.From, ends.Leave), out _)++;
            CollectionsMarshal.GetValueRefOrAddDefault(_load, (link.To, ends.Arrive), out _)++;
        }
        Span<Ends> all = CollectionsMarshal.AsSpan(_ends);
        SplitSiblings(all);

        // 6.2b: an edge out of a diamond by a face another arrives on moves to its other face when that is free; a face of a
        // diamond has one pin, at its vertex.
        _arrivals.Clear();
        for (int i = 0; i < _linkCount; i++) {
            if (_links[i].From != _links[i].To)
                _arrivals.Add((_links[i].To, all[i].Arrive));
        }

        for (int i = 0; i < _linkCount; i++) {
            LaneLink link = _links[i];
            if (link.From == link.To || _boxes[link.From].Shape != LaneShape.Diamond || !_arrivals.Contains((link.From, all[i].Leave)))
                continue;
            LaneFace other = IsUpright(all[i].Leave) ? all[i].Dx >= 0 ? LaneFace.Right : LaneFace.Left : all[i].Dy >= 0 ? LaneFace.Bottom : LaneFace.Top;
            if (!_arrivals.Contains((link.From, other)) && _load.GetValueOrDefault((link.From, other)) == 0)
                Move(link.From, ref all[i].Leave, other);
        }

        // 6.2c: an edge into a hexagon by a face another leaves by moves likewise; its left and right faces end in a vertex.
        _departures.Clear();
        for (int i = 0; i < _linkCount; i++) {
            if (_links[i].From != _links[i].To)
                _departures.Add((_links[i].From, all[i].Leave));
        }

        for (int i = 0; i < _linkCount; i++) {
            LaneLink link = _links[i];
            if (link.From == link.To || _boxes[link.To].Shape != LaneShape.Hexagon || !_departures.Contains((link.To, all[i].Arrive)))
                continue;
            LaneFace other = IsUpright(all[i].Arrive) ? all[i].Dx >= 0 ? LaneFace.Left : LaneFace.Right : all[i].Dy >= 0 ? LaneFace.Top : LaneFace.Bottom;
            if (_departures.Contains((link.To, other)) || _load.GetValueOrDefault((link.To, other)) > 0)
                continue;
            Move(link.To, ref all[i].Arrive, other);
            // It arrives along the flow now, so it leaves by the face that looks at its head, where that is free and the one it
            // has is not.
            LaneFace facing = all[i].Dy >= 0 ? LaneFace.Bottom : LaneFace.Top;
            if (IsUpright(other) && _arrivals.Contains((link.From, all[i].Leave)) && !_arrivals.Contains((link.From, facing)) && _load.GetValueOrDefault((link.From, facing)) == 0)
                Move(link.From, ref all[i].Leave, facing);
        }

        void Move(int box, ref LaneFace face, LaneFace to) {
            _load[(box, face)] = Math.Max(0, _load.GetValueOrDefault((box, face)) - 1);
            _load[(box, to)] = 1;
            face = to;
        }
    }

    /// <summary>
    /// Step 6.2: of the edges that leave a box by one face, each but the one the face suits best moves to the face toward its
    /// other end across that one, when fewer ends use it.
    /// </summary>
    private void SplitSiblings(Span<Ends> all) {
        _siblings.Clear();
        for (int i = 0; i < _linkCount; i++) {
            if (_links[i].From != _links[i].To)
                _siblings.Add(i);
        }
        // A group changes the load of its own box alone, so only a box's own groups must come in the order of their first edge.
        Span<int> list = CollectionsMarshal.AsSpan(_siblings);
        LaneSort.Sort(list, new ByTail(_links, all));
        Span<(int First, int Start, int End)> groups = stackalloc (int, int, int)[4];
        for (int start = 0; start < list.Length;) {
            int box = _links[list[start]].From, end = start, count = 0;
            for (; end < list.Length && _links[list[end]].From == box; end++) {
                if (end == start || all[list[end]].Leave != all[list[end - 1]].Leave)
                    groups[count++] = (list[end], end, end);
                groups[count - 1].End = end + 1;
            }
            LaneSort.Sort(groups[..count], new ByFirst());
            foreach ((_, int from, int to) in groups[..count]) {
                if (to - from > 1)
                    SplitGroup(box, list[from..to], all);
            }
            start = end;
        }
    }

    private void SplitGroup(int box, Span<int> group, Span<Ends> all) {
        LaneSort.Sort(group, new ByStrength(all));
        foreach (int link in group[1..]) {
            ref Ends ends = ref all[link];
            bool upright = IsUpright(ends.Leave);
            double toward = upright ? ends.Dx : ends.Dy;
            (LaneFace ahead, LaneFace back) = upright ? (LaneFace.Right, LaneFace.Left) : (LaneFace.Bottom, LaneFace.Top);
            LaneFace other = toward > 0 ? ahead : toward < 0 ? back
                : _load.GetValueOrDefault((box, back)) < _load.GetValueOrDefault((box, ahead)) ? back : ahead;
            int now = _load.GetValueOrDefault((box, ends.Leave)), then = _load.GetValueOrDefault((box, other));
            if (then >= now)
                continue;
            _load[(box, ends.Leave)] = now - 1;
            _load[(box, other)] = then + 1;
            ends.Leave = other;
        }
    }

    private readonly ref struct ByTail(LaneLink[] links, ReadOnlySpan<Ends> ends) : IComparer<int> {
        private readonly ReadOnlySpan<Ends> _ends = ends;
        public int Compare(int x, int y) {
            int order = links[x].From.CompareTo(links[y].From);
            return order != 0 ? order : _ends[x].Leave != _ends[y].Leave ? _ends[x].Leave.CompareTo(_ends[y].Leave) : x.CompareTo(y);
        }
    }

    private readonly struct ByFirst : IComparer<(int First, int Start, int End)> {
        public int Compare((int First, int Start, int End) x, (int First, int Start, int End) y) => x.First.CompareTo(y.First);
    }

    /// <summary>The more an edge's other end lies along its face's axis, the more the face suits it; ties in edge order.</summary>
    private readonly ref struct ByStrength(ReadOnlySpan<Ends> ends) : IComparer<int> {
        private readonly ReadOnlySpan<Ends> _ends = ends;
        public int Compare(int x, int y) {
            double a = Strength(_ends[x]), b = Strength(_ends[y]);
            return Math.Abs(a - b) > 1e-9 ? b.CompareTo(a) : x.CompareTo(y);
        }
        private static double Strength(in Ends ends) {
            double across = Math.Abs(ends.Dx), along = Math.Abs(ends.Dy);
            return IsUpright(ends.Leave) ? across == 0 ? double.PositiveInfinity : along / across : along == 0 ? double.PositiveInfinity : across / along;
        }
    }

    /// <summary>Step 6.3: the ends of one role on one face, in the order of their other ends, spread evenly 8 to 20 px apart.</summary>
    private void SpreadPorts() {
        Span<Ends> all = CollectionsMarshal.AsSpan(_ends);
        _ports.Clear();
        _faces.Clear();
        for (int i = 0; i < _linkCount; i++) {
            LaneLink link = _links[i];
            if (link.From == link.To)
                continue;
            Add(link.From, all[i].Leave, false, link.To, i);
            Add(link.To, all[i].Arrive, true, link.From, i);
        }
        Span<(int Box, LaneFace Face, bool Head, double Other, int Link)> ports = CollectionsMarshal.AsSpan(_ports);
        LaneSort.Sort(ports, new ByPort());
        for (int start = 0; start < ports.Length;) {
            (int box, LaneFace face, bool head, _, _) = ports[start];
            int end = start + 1;
            while (end < ports.Length && ports[end].Box == box && ports[end].Face == face && ports[end].Head == head)
                end++;
            int count = end - start;
            if (count > 1) {
                double room = IsUpright(face) ? _boxes[box].DrawnWidth : _boxes[box].DrawnHeight;
                if (_boxes[box].Shape == LaneShape.Diamond)
                    room *= DiamondPorts;
                double spacing = Math.Min(Math.Min(MostPort, room / (count - 1)), Math.Max(LeastPort, room / (count + 1)));
                double first = -(spacing * (count - 1)) / 2;
                for (int at = 0; at < count; at++) {
                    ref Ends ends = ref all[ports[start + at].Link];
                    (head ? ref ends.ArriveOffset : ref ends.LeaveOffset) = first + (at * spacing);
                }
            }
            start = end;
        }

        void Add(int box, LaneFace face, bool head, int other, int link) {
            _ports.Add((box, face, head, IsUpright(face) ? _boxes[other].X : _boxes[other].Y, link));
            ref (int Count, bool Labelled) ends = ref CollectionsMarshal.GetValueRefOrAddDefault(_faces, (box, face), out _);
            ends = (ends.Count + 1, ends.Labelled || _links[link].Labelled);
        }
    }

    private readonly struct ByPort : IComparer<(int Box, LaneFace Face, bool Head, double Other, int Link)> {
        public int Compare((int Box, LaneFace Face, bool Head, double Other, int Link) x, (int Box, LaneFace Face, bool Head, double Other, int Link) y) {
            int order = x.Box.CompareTo(y.Box);
            if (order == 0)
                order = x.Face.CompareTo(y.Face);
            if (order == 0)
                order = x.Head.CompareTo(y.Head);
            if (order == 0)
                order = x.Other.CompareTo(y.Other);
            return order != 0 ? order : x.Link.CompareTo(y.Link);
        }
    }

    /// <summary>The order the edges are routed in: those between two lanes first, then the shorter first; within 1 px in edge order.</summary>
    private void OrderLinks() {
        _order.Clear();
        for (int i = 0; i < _linkCount; i++)
            _order.Add(i);
        LaneSort.Sort(CollectionsMarshal.AsSpan(_order), new ByLength(_links, _boxes, CollectionsMarshal.AsSpan(_ends)));
    }

    private readonly ref struct ByLength(LaneLink[] links, LaneBox[] boxes, ReadOnlySpan<Ends> ends) : IComparer<int> {
        private readonly ReadOnlySpan<Ends> _ends = ends;
        public int Compare(int x, int y) {
            int order = Crosses(y) - Crosses(x);
            if (order != 0)
                return order;
            double a = Math.Abs(_ends[x].Dx) + Math.Abs(_ends[x].Dy), b = Math.Abs(_ends[y].Dx) + Math.Abs(_ends[y].Dy);
            return Math.Abs(a - b) > 1 ? a.CompareTo(b) : x.CompareTo(y);
        }
        private int Crosses(int link) {
            int from = boxes[links[link].From].Lane, to = boxes[links[link].To].Lane;
            return from >= 0 && to >= 0 && from != to ? 1 : 0;
        }
    }

    /// <summary>Where on its box an end sits.</summary>
    private LanePoint Port(int box, LaneFace face, double offset) {
        ref readonly LaneBox at = ref _boxes[box];
        LanePoint port = face switch {
            LaneFace.Top => new(at.X, at.Y - (at.DrawnHeight / 2)),
            LaneFace.Bottom => new(at.X, at.Y + (at.DrawnHeight / 2)),
            LaneFace.Left => new(at.X - (at.DrawnWidth / 2), at.Y),
            _ => new(at.X + (at.DrawnWidth / 2), at.Y),
        };
        return double.IsNaN(offset) ? port : IsUpright(face) ? port with { X = port.X + offset } : port with { Y = port.Y + offset };
    }

    /// <summary>Whether a leg runs into a closed box other than the two given (Mermaid 13's <c>isSegmentBlocked</c>).</summary>
    private bool Blocked(LanePoint a, LanePoint b, int from, int to) {
        double left = Math.Min(a.X, b.X), right = Math.Max(a.X, b.X), top = Math.Min(a.Y, b.Y), bottom = Math.Max(a.Y, b.Y);
        bool level = Math.Abs(a.X - b.X) > Epsilon;
        // Charged for every box, though it looks at few: the allowance then goes as far as it did, and no drawing changes.
        LaneWork.Spend(_walls.Count);
        ReadOnlySpan<(double Left, double Top, double Right, double Bottom, int Box)> walls = CollectionsMarshal.AsSpan(_walls);
        foreach ((_, int wall) in level ? Reaching(_wallsByTop, _tallest, a.Y, a.Y) : Reaching(_wallsByLeft, _widest, a.X, a.X)) {
            (double wallLeft, double wallTop, double wallRight, double wallBottom, int box) = walls[wall];
            if ((level ? wallTop < a.Y && wallBottom > a.Y && wallRight > left && wallLeft < right
                    : wallLeft < a.X && wallRight > a.X && wallBottom > top && wallTop < bottom)
                && box != from && box != to) {
                return true;
            }
        }
        return false;
    }

    /// <summary>The first closed box, other than the edge's own, a point lies in; -1 for none.</summary>
    private int WallAt(LanePoint point, LaneLink link) {
        ReadOnlySpan<(double Left, double Top, double Right, double Bottom, int Box)> walls = CollectionsMarshal.AsSpan(_walls);
        int first = -1;
        foreach ((_, int i) in Reaching(_wallsByTop, _tallest, point.Y, point.Y)) {
            if ((first < 0 || i < first) && point.X > walls[i].Left && point.X < walls[i].Right && point.Y > walls[i].Top && point.Y < walls[i].Bottom
                && walls[i].Box != link.From && walls[i].Box != link.To) {
                first = i;
            }
        }

        return first;
    }

    /// <summary>The closed boxes by where they begin, and the widest and tallest of them, so that a point or a leg is held against few.</summary>
    private readonly List<(double At, int Wall)> _wallsByLeft = [], _wallsByTop = [];
    private double _widest, _tallest;
    /// <summary>Whether the lines round a box are among the shared ones already, where they stay.</summary>
    private readonly List<bool> _lined = [];

    private void SortWalls() {
        _wallsByLeft.Clear();
        _wallsByTop.Clear();
        _lined.Clear();
        (_widest, _tallest) = (0, 0);
        for (int i = 0; i < _walls.Count; i++) {
            (double left, double top, double right, double bottom, _) = _walls[i];
            _wallsByLeft.Add((left, i));
            _wallsByTop.Add((top, i));
            _lined.Add(false);
            (_widest, _tallest) = (Math.Max(_widest, right - left), Math.Max(_tallest, bottom - top));
        }
        CollectionsMarshal.AsSpan(_wallsByLeft).Sort(static (a, b) => a.At.CompareTo(b.At));
        CollectionsMarshal.AsSpan(_wallsByTop).Sort(static (a, b) => a.At.CompareTo(b.At));
    }

    /// <summary>The boxes that begin before <paramref name="high"/> and may reach past <paramref name="low"/>, a pixel to spare.</summary>
    private static ReadOnlySpan<(double At, int Wall)> Reaching(List<(double At, int Wall)> walls, double longest, double low, double high) {
        ReadOnlySpan<(double At, int Wall)> sorted = CollectionsMarshal.AsSpan(walls);
        int first = First(sorted, low - longest - 1);
        return sorted[first..Math.Max(first, First(sorted, high + 1))];

        static int First(ReadOnlySpan<(double At, int Wall)> sorted, double at) {
            int low = 0, high = sorted.Length;
            while (low < high) {
                int middle = (low + high) >>> 1;
                if (sorted[middle].At < at)
                    low = middle + 1;
                else
                    high = middle;
            }
            return low;
        }
    }

    /// <summary>
    /// An end's anchor, <see cref="Anchor"/> straight out of its port. One that lands in another box is <paramref name="pushed"/>
    /// past that box instead, and <paramref name="gap"/> is the last free line before the box, where the route turns aside.
    /// </summary>
    private LanePoint AnchorOf(LanePoint port, LaneFace face, int box, int opposite, LaneLink link, out bool pushed, out double gap) {
        ref readonly LaneBox at = ref _boxes[box];
        bool upright = IsUpright(face), ahead = upright ? port.Y > at.Y : port.X > at.X;
        double step = ahead ? Anchor : -Anchor;
        LanePoint anchor = upright ? port with { Y = port.Y + step } : port with { X = port.X + step };
        int wall = WallAt(anchor, link);
        pushed = wall >= 0;
        gap = 0;
        if (!pushed)
            return anchor;
        (double left, double top, double right, double bottom, _) = _walls[wall];
        if (upright) {
            gap = ahead ? Math.Min(top - 2, port.Y + Anchor) : Math.Max(bottom + 2, port.Y - Anchor);
            return new(_boxes[opposite].X >= port.X ? right + Margin : left - Margin, ahead ? bottom + Margin : top - Margin);
        }
        gap = ahead ? Math.Min(left - 2, port.X + Anchor) : Math.Max(right + 2, port.X - Anchor);
        return new(ahead ? right + Margin : left - Margin, _boxes[opposite].Y >= port.Y ? bottom + Margin : top - Margin);
    }

    /// <summary>One edge, from port to port: straight where its ports face each other, else over the shared lines.</summary>
    private void RouteLink(int index, List<LanePoint> route) {
        LaneLink link = _links[index];
        Ends ends = _ends[index];
        LanePoint tail = Port(link.From, ends.Leave, ends.LeaveOffset), head = Port(link.To, ends.Arrive, ends.ArriveOffset);
        LanePoint leaves = AnchorOf(tail, ends.Leave, link.From, link.To, link, out bool tailPushed, out double gap);
        LanePoint arrives = AnchorOf(head, ends.Arrive, link.To, link.From, link, out bool headPushed, out _);
        if (!tailPushed && !headPushed && Straight(index, tail, leaves, arrives, head)) {
            route.Add(tail);
            route.Add(leaves);
            route.Add(arrives);
            route.Add(head);
            return;
        }
        LanePoint source = leaves with { X = _lines[Line(true, leaves.X)].Coord };
        LanePoint target = arrives with { X = _lines[Line(true, arrives.X)].Coord };
        FindPath(index, source, target);
        ShortenDetour(link);

        _full.Clear();
        _full.Add(tail);
        if (tailPushed) {
            // The step into the gap before the box, the turn beside it, and past it.
            bool upright = IsUpright(ends.Leave);
            _full.Add(upright ? new(tail.X, gap) : new(gap, tail.Y));
            _full.Add(upright ? new(leaves.X, gap) : new(gap, leaves.Y));
            _full.Add(leaves);
        }
        _full.AddRange(_path);
        if (headPushed) {
            // In Mermaid's order, which ends at the anchor instead of beside the port.
            _full.Add(IsUpright(ends.Arrive) ? new(head.X, arrives.Y) : new(arrives.X, head.Y));
            _full.Add(arrives);
        }
        _full.Add(head);
        DropOvershoot(_full);
        Corners(_full, _corners);
        AddSegments(index, _corners);
    }

    /// <summary>
    /// The centred straight line: whether the ports face each other with nothing between, on faces they have to themselves, or
    /// share without a label on a box with no more than two edges. It counts as routed for the searches after it.
    /// </summary>
    private bool Straight(int index, LanePoint tail, LanePoint source, LanePoint target, LanePoint head) {
        LaneLink link = _links[index];
        Ends ends = _ends[index];
        bool level = Math.Abs(source.Y - target.Y) < Margin;
        if ((!level && Math.Abs(source.X - target.X) >= Margin) || !IsMaybeStraight(index) || Blocked(tail, head, link.From, link.To))
            return false;
        AddRouted(!level, level ? tail.Y : tail.X, level ? Math.Min(tail.X, head.X) : Math.Min(tail.Y, head.Y), level ? Math.Max(tail.X, head.X) : Math.Max(tail.Y, head.Y));
        return true;
    }

    /// <summary>Whether the faces of an edge's ends leave it the centred straight line, wherever its boxes stand.</summary>
    private bool IsMaybeStraight(int index) {
        LaneLink link = _links[index];
        Ends ends = _ends[index];
        return !ends.HasOffset && Allows(link.From, ends.Leave) && Allows(link.To, ends.Arrive);

        bool Allows(int box, LaneFace face) {
            (int count, bool labelled) = _faces.GetValueOrDefault((box, face));
            return count <= 1 || (!labelled && _incident[box] <= 2);
        }
    }

    /// <summary>
    /// A path of more than four points that went past both ends to one side only becomes one detour there: out, along past the
    /// boxes in the way, and back, where those legs are free.
    /// </summary>
    private void ShortenDetour(LaneLink link) {
        if (_path.Count <= 4)
            return;
        LanePoint start = _path[0], end = _path[^1];
        double left = Math.Min(start.X, end.X), right = Math.Max(start.X, end.X), top = Math.Min(start.Y, end.Y), bottom = Math.Max(start.Y, end.Y);
        double least = left, most = right;
        foreach (LanePoint point in _path)
            (least, most) = (Math.Min(least, point.X), Math.Max(most, point.X));
        if ((most > right) == (least < left))
            return;
        double beside = most > right ? most : least, back = end.Y;
        bool down = end.Y > start.Y, met = false;
        double furthest = down ? double.NegativeInfinity : double.PositiveInfinity;
        foreach ((double wallLeft, double wallTop, double wallRight, double wallBottom, _) in _walls) {
            if (!(left < wallRight && right > wallLeft && top < wallBottom && bottom > wallTop))
                continue;
            met = true;
            furthest = down ? Math.Max(furthest, wallBottom) : Math.Min(furthest, wallTop);
        }
        if (met) {
            double past = down ? furthest + Margin : furthest - Margin;
            if (down ? past < end.Y - Epsilon : past > end.Y + Epsilon)
                back = past;
        }
        LanePoint first = new(beside, start.Y), second = new(beside, back), third = new(end.X, back);
        if (Blocked(start, first, link.From, link.To) || Blocked(first, second, link.From, link.To) || Blocked(second, third, link.From, link.To)
            || (back != end.Y && Blocked(third, end, link.From, link.To))) {
            return;
        }

        _path.Clear();
        _path.Add(start);
        _path.Add(first);
        _path.Add(second);
        if (Math.Abs(back - end.Y) >= Epsilon)
            _path.Add(third);
        _path.Add(end);
    }

    /// <summary>Drops the last point but one where the route runs past its end and back.</summary>
    private static void DropOvershoot(List<LanePoint> route) {
        LanePoint a = route[^3], b = route[^2], c = route[^1];
        bool level = Math.Abs(a.Y - b.Y) < Epsilon && Math.Abs(b.Y - c.Y) < Epsilon;
        if (!level && !(Math.Abs(a.X - b.X) < Epsilon && Math.Abs(b.X - c.X) < Epsilon))
            return;
        double there = level ? b.X - a.X : b.Y - a.Y, all = level ? c.X - a.X : c.Y - a.Y;
        if (there != 0 && Math.Sign(there) == Math.Sign(all) && Math.Abs(there) > Math.Abs(all))
            route.RemoveAt(route.Count - 2);
    }

    /// <summary>The points a route turns at, or turns back at; the first after the port stays whatever it does.</summary>
    private static void Corners(List<LanePoint> route, List<LanePoint> corners) {
        corners.Clear();
        corners.Add(route[0]);
        for (int k = 1; k < route.Count - 1; k++) {
            LanePoint before = corners[^1], at = route[k], after = route[k + 1];
            bool level = Math.Abs(before.Y - at.Y) < Epsilon && Math.Abs(at.Y - after.Y) < Epsilon;
            bool goesOn = level ? (at.X > before.X) == (after.X > at.X)
                : Math.Abs(before.X - at.X) < Epsilon && Math.Abs(at.X - after.X) < Epsilon && (at.Y > before.Y) == (after.Y > at.Y);
            if (k == 1 || !goesOn)
                corners.Add(at);
        }
        corners.Add(route[^1]);
    }
}
