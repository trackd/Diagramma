using static Diagramma.Layout.Pixels.Swimlanes.LaneGeometry;

namespace Diagramma.Layout.Pixels.Swimlanes;

/// <summary>
/// What Mermaid 13 does to a swimlane once its routes are clean (core/src/layout/swimlane/layoutCore.ts, after
/// <c>postProcessSwimlaneLayout</c>): ends go back on their boxes, lanes grow round the routes, edges from a box to itself get
/// their loops, and titles the room they need. In Mermaid's order; boxes and routes move together.
/// </summary>
internal sealed partial class LaneFinish {
    /// <summary>The room between a route and the border of the lane or group it runs in.</summary>
    private const double Margin = 10;
    /// <summary>The least room beside a lane's title, on each side (<c>MIN_TOP_LANE_HORIZONTAL_PADDING</c>).</summary>
    private const double BesideTitle = 20;

    private LaneNode[] _nodes = [];
    private LaneEdge[] _edges = [];
    private List<LanePoint>[] _routes = [];
    private int _nodeCount, _edgeCount;
    private bool _sideways;
    private readonly List<(double At, int Node)> _lanes = [];

    /// <summary>Called after each step, for the tests that compare them with Mermaid's one by one.</summary>
    internal Action<string>? Passed;

    /// <summary>Runs every step. <paramref name="sides"/> are the sides a loop tries, in order: <see cref="LoopSides"/>.</summary>
    internal void Run(LaneNode[] nodes, int nodeCount, LaneEdge[] edges, int edgeCount, List<LanePoint>[] routes, bool sideways, ReadOnlySpan<LaneFace> sides) {
        (_nodes, _nodeCount, _edges, _edgeCount, _routes, _sideways) = (nodes, nodeCount, edges, edgeCount, routes, sideways);
        PutEndsBack();
        Passed?.Invoke("reattachTerminals");
        if (KeepApart) {
            OpenTracks();
            PartFromFrames();
        }
        // A loop's label stands nowhere until the loop does.
        foreach (LaneEdge edge in edges.AsSpan(0, edgeCount)) {
            if (edge.From == edge.To && edge.Label >= 0)
                nodes[edge.Label].X = double.NaN;
        }

        FitToRoutes();
        Passed?.Invoke("fitLanesToRoutes");
        RouteLoops(sides);
        Passed?.Invoke("routeSelfLoops");
        FitToRoutes();
        Passed?.Invoke("fitLanesToRoutes");
        FitToTitles();
        Passed?.Invoke("fitLanesToTitles");
        PlaceTitles();
        Passed?.Invoke("placeNestedTitles");
    }

    private bool IsLane(int node) => _nodes[node].Group && _nodes[node].Parent < 0;

    private void Note(int edgesPasses) => LaneWork.Spend((long)edgesPasses * (_nodeCount + _edgeCount));

    /// <summary><c>reattachTerminals</c>: an end that is not on its box is led on to it, straight where it lies beside it.</summary>
    private void PutEndsBack() {
        for (int e = 0; e < _edgeCount; e++) {
            List<LanePoint> route = _routes[e];
            if (route.Count < 2)
                continue;
            PutStartBack(route, _nodes[_edges[e].From].Rect);
            if (OnBorder(route[^1], _nodes[_edges[e].To].Rect))
                continue;
            route.Reverse();
            PutStartBack(route, _nodes[_edges[e].To].Rect);
            route.Reverse();
        }
        Note(1);
    }

    private const double On = 0.5;

    private static bool Within(double at, double low, double high) => at >= low - On && at <= high + On;

    private static bool OnBorder(LanePoint p, in LaneRect box) =>
        ((Math.Abs(p.X - box.Left) <= On || Math.Abs(p.X - box.Right) <= On) && Within(p.Y, box.Top, box.Bottom))
        || ((Math.Abs(p.Y - box.Top) <= On || Math.Abs(p.Y - box.Bottom) <= On) && Within(p.X, box.Left, box.Right));

    private static void PutStartBack(List<LanePoint> route, in LaneRect box) {
        LanePoint start = route[0];
        bool inX = Within(start.X, box.Left, box.Right), inY = Within(start.Y, box.Top, box.Bottom);
        if ((inX && inY) || OnBorder(start, box))
            return;
        double level = start.Y < box.Top ? box.Top : box.Bottom, upright = start.X < box.Left ? box.Left : box.Right;
        if (!inX && !inY) {
            double low = box.Left + 4, high = box.Right - 4, x = low > high ? (low + high) / 2 : Math.Min(high, Math.Max(low, start.X));
            route.Insert(0, start with { X = x });
            route.Insert(0, new(x, level));
            return;
        }
        LanePoint side = inX ? start with { Y = level } : start with { X = upright };
        // A first leg that leaves the box straight is made longer.
        int next = 1;
        while (next < route.Count && route[next] == start)
            next++;
        bool goesOn = next < route.Count && (inX
            ? Math.Abs(route[next].X - start.X) <= On && (start.Y < box.Top ? route[next].Y <= start.Y : route[next].Y >= start.Y)
            : Math.Abs(route[next].Y - start.Y) <= On && (start.X < box.Left ? route[next].X <= start.X : route[next].X >= start.X));
        if (goesOn)
            route[0] = side;
        else
            route.Insert(0, side);
    }

    private static (double Low, double High) Reach(in LaneNode node, bool x) {
        double half = (x ? node.Width : node.Height) / 2, middle = x ? node.X : node.Y;
        return (middle - half, middle + half);
    }

    /// <summary>Gives a lane or group another reach; its title keeps its place at the start, or spans it as before.</summary>
    private static void SetReach(ref LaneNode node, bool x, double low, double high) {
        (double oldLow, double oldHigh) = Reach(node, x);
        if (x)
            (node.X, node.Width) = ((low + high) / 2, high - low);
        else
            (node.Y, node.Height) = ((low + high) / 2, high - low);
        if (node.Title is not { } title)
            return;
        (double from, double to) = x ? (title.Left, title.Right) : (title.Top, title.Bottom);
        bool spans = Math.Abs(from - oldLow) < 0.5 && Math.Abs(to - oldHigh) < 0.5;
        double by = low - oldLow;
        (from, to) = spans ? (low, high) : (from + by, to + by);
        node.Title = x ? title with { Left = from, Right = to } : title with { Top = from, Bottom = to };
    }

    private static double At(LanePoint point, bool x) => x ? point.X : point.Y;

    private static LanePoint Moved(LanePoint point, bool x, double by) => x ? point with { X = point.X + by } : point with { Y = point.Y + by };

    /// <summary><c>followBorder</c>: ends on a lane's or group's border go with it.</summary>
    private void FollowBorder(int node, bool x, double from, double to) {
        for (int e = 0; e < _edgeCount; e++) {
            if ((_edges[e].From != node && _edges[e].To != node) || _routes[e].Count < 2)
                continue;
            if (_edges[e].From == node)
                MoveStart(_routes[e]);
            if (_edges[e].To == node) {
                _routes[e].Reverse();
                MoveStart(_routes[e]);
                _routes[e].Reverse();
            }
        }
        Note(1);

        void MoveStart(List<LanePoint> route) {
            LanePoint start = route[0];
            if (Math.Abs(At(start, x) - from) > 0.5)
                return;
            int copies = 1;
            while (copies < route.Count && SamePoint(route[copies], start, 1e-6))
                copies++;
            LanePoint moved = x ? start with { X = to } : start with { Y = to };
            if (copies < route.Count && Math.Abs(At(route[copies], !x) - At(start, !x)) < 0.5) {
                route.RemoveRange(0, copies - 1);
                route[0] = moved;
            }
            else {
                route.Insert(0, moved);
            }
        }
    }

    /// <summary><c>fitLanesToRoutes</c>: the lanes reach round every route and label, all alike along the flow, the outer two across it.</summary>
    private void FitToRoutes() {
        LaneRect all = new(double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity);
        for (int e = 0; e < _edgeCount; e++) {
            ReadOnlySpan<LanePoint> route = _routes[e].Span();
            if (route.Length < 2)
                continue;
            // An end on a lane or group lies on its border.
            int from = 0, to = route.Length;
            if (_nodes[_edges[e].From].Group) {
                while (from < to && SamePoint(route[from], route[0], 1e-6))
                    from++;
            }

            if (_nodes[_edges[e].To].Group) {
                while (to > from && SamePoint(route[to - 1], route[^1], 1e-6))
                    to--;
            }

            foreach (LanePoint point in route[from..to])
                Hold(new(point.X, point.Y, point.X, point.Y));
        }
        _lanes.Clear();
        for (int i = 0; i < _nodeCount; i++) {
            if (_nodes[i].Label) {
                if (!double.IsNaN(_nodes[i].X))
                    Hold(_nodes[i].Rect);
            }
            else if (IsLane(i) && _nodes[i].HasSize) {
                _lanes.Add((_sideways ? _nodes[i].Y : _nodes[i].X, i));
            }
        }
        Note(1);
        if (_lanes.Count == 0 || double.IsInfinity(all.Left))
            return;
        bool flow = _sideways;
        double low = double.PositiveInfinity, high = double.NegativeInfinity, band = 0;
        foreach ((_, int lane) in _lanes) {
            (double first, double last) = Reach(_nodes[lane], flow);
            (low, high) = (Math.Min(low, first), Math.Max(high, last));
            if (_nodes[lane].Title is { } title)
                band = Math.Max(band, flow ? title.Right - title.Left : title.Bottom - title.Top);
        }
        double start = Math.Min(low, (flow ? all.Left : all.Top) - Margin - band), end = Math.Max(high, (flow ? all.Right : all.Bottom) + Margin);
        if (start < low || end > high) {
            foreach ((_, int lane) in _lanes) {
                (double first, double last) = Reach(_nodes[lane], flow);
                SetReach(ref _nodes[lane], flow, start, end);
                FollowBorder(lane, flow, first, start);
                FollowBorder(lane, flow, last, end);
            }
        }
        // The first of those that lie first, and the last of those that lie last.
        int near = 0, far = 0;
        for (int i = 1; i < _lanes.Count; i++) {
            if (_lanes[i].At < _lanes[near].At)
                near = i;
            if (_lanes[i].At >= _lanes[far].At)
                far = i;
        }
        (near, far) = (_lanes[near].Node, _lanes[far].Node);
        (double nearLow, double nearHigh) = Reach(_nodes[near], !flow);
        double before = (flow ? all.Top : all.Left) - Margin, after = (flow ? all.Bottom : all.Right) + Margin;
        if (before < nearLow) {
            SetReach(ref _nodes[near], !flow, before, nearHigh);
            FollowBorder(near, !flow, nearLow, before);
        }
        (double farLow, double farHigh) = Reach(_nodes[far], !flow);
        if (after > farHigh) {
            SetReach(ref _nodes[far], !flow, farLow, after);
            FollowBorder(far, !flow, farHigh, after);
        }

        void Hold(in LaneRect box) {
            all = new(Math.Min(all.Left, box.Left), Math.Min(all.Top, box.Top), Math.Max(all.Right, box.Right), Math.Max(all.Bottom, box.Bottom));
        }
    }

    /// <summary><c>shiftBeyond</c>: everything whose middle, or point, lies from <paramref name="at"/> on moves by <paramref name="by"/>.</summary>
    private void ShiftBeyond(bool x, double at, double by) {
        ShiftBeyond(_nodes.AsSpan(0, _nodeCount), _routes.AsSpan(0, _edgeCount), x, at, by);
        Note(1);
    }

    internal static void ShiftBeyond(Span<LaneNode> nodes, ReadOnlySpan<List<LanePoint>> routes, bool x, double at, double by) {
        foreach (ref LaneNode node in nodes) {
            if ((x ? node.X : node.Y) < at || (node.Group && !node.HasSize))
                continue;
            if (x)
                node.X += by;
            else
                node.Y += by;
            if (node.Title is { } title)
                node.Title = x ? title with { Left = title.Left + by, Right = title.Right + by } : title with { Top = title.Top + by, Bottom = title.Bottom + by };
        }
        foreach (List<LanePoint> route in routes) {
            foreach (ref LanePoint point in route.Span()) {
                if (At(point, x) >= at)
                    point = Moved(point, x, by);
            }
        }
    }

    /// <summary><c>fitLanesToTitles</c>: a lane is at least as wide across the flow as its title, and what follows makes room.</summary>
    private void FitToTitles() {
        bool x = !_sideways;
        _lanes.Clear();
        for (int i = 0; i < _nodeCount; i++) {
            if (IsLane(i) && _nodes[i].TitleSize is not null && _nodes[i].HasSize)
                _lanes.Add((x ? _nodes[i].X : _nodes[i].Y, i));
        }

        _lanes.Span().Sort(static (a, b) => a.At.CompareTo(b.At) is var by && by != 0 ? by : a.Node.CompareTo(b.Node));
        foreach ((_, int lane) in _lanes) {
            (double low, double high) = Reach(_nodes[lane], x);
            double grow = _nodes[lane].TitleSize!.Value.Width + (2 * Math.Max(_nodes[lane].Padding, BesideTitle)) - (high - low);
            if (grow <= 0)
                continue;
            (double middle, LaneRect? title) = (x ? _nodes[lane].X : _nodes[lane].Y, _nodes[lane].Title);
            ShiftBeyond(x, low + 0.5, grow / 2);
            ShiftBeyond(x, high + (grow / 2) - 0.5, grow / 2);
            Restore(lane, x, middle, title);
            SetReach(ref _nodes[lane], x, low, high + grow);
        }
    }

    private void Restore(int lane, bool x, double middle, LaneRect? title) {
        ref LaneNode node = ref _nodes[lane];
        if (x)
            node.X = middle;
        else
            node.Y = middle;
        if (title is not null)
            node.Title = title;
    }

    /// <summary><c>widenLaneSide</c>: a lane grows on one side, and what lies beyond makes room.</summary>
    private void Widen(int lane, bool x, bool atStart, double grow) {
        (double low, double high) = Reach(_nodes[lane], x);
        (double middle, LaneRect? title) = (x ? _nodes[lane].X : _nodes[lane].Y, _nodes[lane].Title);
        ShiftBeyond(x, atStart ? low + 0.5 : high - 0.5, grow);
        Restore(lane, x, middle, title);
        SetReach(ref _nodes[lane], x, low, high + grow);
    }

    /// <summary><c>growGroupToBox</c>: a nested group reaches round a box, with the margin or its own padding above.</summary>
    private void GrowRound(int group, in LaneRect box) {
        if (!_nodes[group].HasSize)
            return;
        Grow(true, box.Left - Margin, box.Right + Margin);
        Grow(false, box.Top - Math.Max(Margin, _nodes[group].Inset?.Top ?? Margin), box.Bottom + Margin);

        void Grow(bool x, double low, double high) {
            (double oldLow, double oldHigh) = Reach(_nodes[group], x);
            (low, high) = (Math.Min(low, oldLow), Math.Max(high, oldHigh));
            if (low >= oldLow && high <= oldHigh)
                return;
            SetReach(ref _nodes[group], x, low, high);
            if (low < oldLow)
                FollowBorder(group, x, oldLow, low);
            if (high > oldHigh)
                FollowBorder(group, x, oldHigh, high);
        }
    }
}
