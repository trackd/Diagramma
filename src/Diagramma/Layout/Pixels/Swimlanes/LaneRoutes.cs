using static Diagramma.Layout.Pixels.Swimlanes.LaneGeometry;

namespace Diagramma.Layout.Pixels.Swimlanes;

/// <summary>A box of a lane layout: a node, a nested group, a lane (a group without a parent) or an edge's label.</summary>
internal struct LaneNode {
    internal double X, Y, Width, Height;
    internal bool Group, Label;
    /// <summary>The group it stands in and the lane that is in, -1 for none. A label's parent is the lane it is put in.</summary>
    internal int Parent, Lane;
    internal LaneShape Shape;
    /// <summary>Whether its outline is its box, so a route may be cut there.</summary>
    internal bool DrawsBox;
    /// <summary>A lane's title band, or where a nested group's title goes.</summary>
    internal LaneRect? Title;
    /// <summary>The size of a lane's or group's title as written.</summary>
    internal (double Width, double Height)? TitleSize;
    /// <summary>The room a lane keeps beside its members, and a nested group on each side.</summary>
    internal double Padding;
    internal LaneRect? Inset;
    internal readonly LaneRect Rect => LaneRect.Around(X, Y, Width, Height);
    internal readonly bool HasSize => Width > 0 && Height > 0;
}

/// <summary>An edge of a lane layout, with its label's node (-1: none).</summary>
internal readonly record struct LaneEdge(int From, int To, int Label);

/// <summary>
/// Mermaid 13's passes over the routes of a swimlane, once they stand the way the diagram runs
/// (core/src/layout/swimlane/postProcessing.ts): each looks at the routes as drawn and changes one where that is safe. In
/// Mermaid's order, as later passes build on what earlier ones left. One pass is left out:
/// <c>liftObstacleHuggingSameSideRails</c>, which changed nothing in Mermaid's 156 swimlanes or 500 generated ones.
/// </summary>
internal sealed partial class LaneRoutes {
    /// <summary>How far two runs must lie on each other to count as one track.</summary>
    private const double LeastShared = 8;
    /// <summary>How far outside the boxes a route is led round them, and the step between such tracks.</summary>
    private const double Anchor = 20;
    /// <summary>The least room between two arrowheads on one face, and under which a turn of one route touches another.</summary>
    private const double ArrowSpacing = 12, TouchDistance = 6;
    private static readonly LaneFace[] s_faces = [LaneFace.Top, LaneFace.Bottom, LaneFace.Left, LaneFace.Right];

    private LaneNode[] _nodes = [];
    private LaneEdge[] _edges = [];
    private List<LanePoint>[] _routes = [];
    private int _nodeCount, _edgeCount;
    /// <summary>The boxes routes keep out of: nodes, and labels as they stood when the pass began.</summary>
    private readonly List<(int Node, LaneRect Rect)> _solid = [], _labels = [];
    private readonly List<LanePoint> _points = [], _candidate = [], _best = [], _scratch = [];
    private readonly List<LaneRun> _runs = [], _otherRuns = [], _bestRuns = [];

    /// <summary>Called after each pass, for the tests that compare them with Mermaid's one by one.</summary>
    internal Action<string>? Passed;

    internal void Clean(LaneNode[] nodes, int nodeCount, LaneEdge[] edges, int edgeCount, List<LanePoint>[] routes, bool sideways) {
        Begin(nodes, nodeCount, edges, edgeCount, routes);
        for (int e = 0; e < edgeCount; e++) {
            if (routes[e].Count < 2)
                continue;
            Square(routes[e].Span(), _scratch);
            Simplify(_scratch);
            SetRoute(e, _scratch);
        }
        Passed?.Invoke("orthogonalize");
        Keep();
        LaneWork.Tidying = true;
        try {
            Run(sideways);
        }
        catch (LaneWork.Stopped) {
            LaneWork.Tidying = false;
            LaneWork.NoteStopped(edgeCount);
            GoBack();
            // What a drawing needs however its lines run: labels on them, ends on the boxes' outlines, titles free of them.
            PlaceLabels();
            ClipEnds();
            FitEnds();
            ClearTitles(sideways);
            ClearTitles(sideways);
            CropEnds();
        }
        finally {
            LaneWork.Tidying = false;
        }
    }

    /// <summary>The nodes and the routes after the last pass that ran to its end.</summary>
    private LaneNode[] _keptNodes = [];
    private readonly List<LanePoint> _keptPoints = [];
    private readonly List<int> _keptEnds = [];

    private void Keep() {
        if (_keptNodes.Length < _nodeCount)
            _keptNodes = new LaneNode[_nodeCount];
        _nodes.AsSpan(0, _nodeCount).CopyTo(_keptNodes);
        _keptPoints.Clear();
        _keptEnds.Clear();
        for (int e = 0; e < _edgeCount; e++) {
            _keptPoints.AddRange(_routes[e].Span());
            _keptEnds.Add(_keptPoints.Count);
        }
    }

    private void GoBack() {
        _keptNodes.AsSpan(0, _nodeCount).CopyTo(_nodes);
        for (int e = 0, start = 0; e < _edgeCount; start = _keptEnds[e++]) {
            _routes[e].Clear();
            _routes[e].AddRange(_keptPoints.Span()[start.._keptEnds[e]]);
        }
    }

    internal void Begin(LaneNode[] nodes, int nodeCount, LaneEdge[] edges, int edgeCount, List<LanePoint>[] routes) =>
        (_nodes, _nodeCount, _edges, _edgeCount, _routes) = (nodes, nodeCount, edges, edgeCount, routes);

    internal void Run(bool sideways) {
        ShortenDetours();
        Done("simplifyDetouredEdges");
        StraightenSiblings();
        Done("straightenCollinearSiblingDetours");
        SwapPorts();
        Done("portSwapToLShape");
        PlaceLabels();
        Done("anchorLabelsToPolyline");
        ClipEnds();
        Done("clipEdgeEndpointsToNodeBoundaries");
        DropShortStubs();
        Done("collapseShortTerminalStub");
        NudgeTracks();
        Done("nudgeSharedInteriorSubpaths");
        SeparateEnds();
        Done("separateSharedRenderedTerminalLanes");
        DropDoglegs();
        Done("collapseRedundantRectangularDoglegs");
        Done("liftObstacleHuggingSameSideRails");
        SwapTails();
        Done("swapDestinationTerminalTailsToReduceCrossings");
        Settle();
        NudgeTracks();
        Done("nudgeSharedInteriorSubpaths");
        Settle();
        bool aligned = StraightenAligned();
        if (AlignEnds() || aligned) {
            PlaceLabels();
            FitEnds();
        }
        Done("alignTerminalLegsAndRefresh");
        if (DropSpikes()) {
            PlaceLabels();
            Done("anchorLabelsToPolyline");
            FitEnds();
            Done("prepareEdgeEndpointsForRenderer");
        }
        if (KeepApart && PartTracks()) {
            PlaceLabels();
            FitEnds();
        }
        for (int i = 0; i < 2; i++) {
            ClearTitles(sideways);
            Done(sideways ? "shiftLeftLaneTitleBandsLeftOfRails" : "liftTopLaneTitleBandsAboveRails");
        }
        CropEnds();
    }

    /// <summary>Mermaid 13's <c>finalizeRenderedEdges</c>.</summary>
    private void Settle() {
        ResolveCrossings();
        Done("resolveRenderedOrthogonalCrossings");
        SeparateEnds();
        Done("separateSharedRenderedTerminalLanes");
        ReassignRails();
        Done("reassignCrossingExternalRailChannels");
        CutJogs();
        Done("shortcutRedundantOrthogonalJogs");
        PlaceLabels();
        Done("anchorLabelsToPolyline");
        FitEnds();
        Done("prepareEdgeEndpointsForRenderer");
        Done("liftObstacleHuggingSameSideRails");
        LiftOffLabels();
        Done("liftRailsOffForeignEdgeLabels");
        PlaceLabels();
        Done("anchorLabelsToPolyline");
        FitEnds();
        Done("prepareEdgeEndpointsForRenderer");
    }

    private void Done(string pass) {
        Keep();
        Passed?.Invoke(pass);
    }

    private void SetRoute(int edge, List<LanePoint> points) {
        _routes[edge].Clear();
        _routes[edge].AddRange(points.Span());
    }

    /// <summary>Notes the boxes routes keep out of, as they stand now.</summary>
    private void NoteBoxes() {
        _solid.Clear();
        _labels.Clear();
        _byLeft.Clear();
        _byTop.Clear();
        (_widest, _tallest) = (0, 0);
        for (int i = 0; i < _nodeCount; i++) {
            ref readonly LaneNode node = ref _nodes[i];
            if (!node.Group && node.HasSize)
                (node.Label ? _labels : _solid).Add((i, node.Rect));
        }
        foreach ((int node, LaneRect rect) in _solid) {
            _byLeft.Add((rect.Left, node, rect));
            _byTop.Add((rect.Top, node, rect));
            (_widest, _tallest) = (Math.Max(_widest, rect.Right - rect.Left), Math.Max(_tallest, rect.Bottom - rect.Top));
        }
        _byLeft.Span().Sort(static (a, b) => a.At.CompareTo(b.At));
        _byTop.Span().Sort(static (a, b) => a.At.CompareTo(b.At));
    }

    private bool IsSolid(int node) => !_nodes[node].Group && !_nodes[node].Label && _nodes[node].HasSize;

    /// <summary>Whether a leg meets one of the boxes, grown by <paramref name="by"/>, other than the two given.</summary>
    private static bool Hits(List<(int Node, LaneRect Rect)> boxes, LanePoint a, LanePoint b, double by, int except = -1, int other = -1) {
        LaneWork.Spend(boxes.Count);
        foreach (ref readonly (int Node, LaneRect Rect) box in boxes.Span()) {
            if (box.Rect.Meets(a, b, by) && box.Node != except && box.Node != other)
                return true;
        }

        return false;
    }

    /// <summary>The nodes' boxes by where they begin, and the widest and tallest of them: a leg is only held against those that reach it.</summary>
    private readonly List<(double At, int Node, LaneRect Rect)> _byLeft = [], _byTop = [];
    private double _widest, _tallest;

    /// <summary>The same for the nodes' boxes.</summary>
    private bool HitsSolid(LanePoint a, LanePoint b, double by, int except = -1, int other = -1) => BoxesOn(a, b, by, out _, out _, except, other, 1) > 0;

    /// <summary>How many of the nodes' boxes, grown by <paramref name="by"/>, a leg meets, counted up to <paramref name="most"/>, and the first two.</summary>
    private int BoxesOn(LanePoint a, LanePoint b, double by, out int one, out int two, int except = -1, int other = -1, int most = 3) {
        bool level = Math.Abs(a.X - b.X) > Math.Abs(a.Y - b.Y);
        ReadOnlySpan<(double At, int Node, LaneRect Rect)> boxes = (level ? _byTop : _byLeft).Span();
        double first = level ? Math.Min(a.Y, b.Y) - _tallest : Math.Min(a.X, b.X) - _widest, last = level ? Math.Max(a.Y, b.Y) : Math.Max(a.X, b.X);
        // A pixel more than the room asked for, as the boxes' own sizes are rounded.
        (first, last) = (first - Math.Abs(by) - 1, last + Math.Abs(by) + 1);
        int low = 0, high = boxes.Length;
        while (low < high) {
            int middle = (low + high) >>> 1;
            if (boxes[middle].At < first)
                low = middle + 1;
            else
                high = middle;
        }
        (one, two) = (-1, -1);
        int at = low, count = 0;
        for (; at < boxes.Length && boxes[at].At <= last && count < most; at++) {
            if (boxes[at].Rect.Meets(a, b, by) && boxes[at].Node != except && boxes[at].Node != other) {
                (one, two) = count == 0 ? (boxes[at].Node, -1) : count == 1 ? (one, boxes[at].Node) : (one, two);
                count++;
            }
        }

        LaneWork.Spend(1 + at - low);
        return count;
    }

    /// <summary>The box round all nodes, and <see cref="Anchor"/> outside it.</summary>
    private LaneRect Outside() {
        LaneRect all = new(double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity);
        foreach ((_, LaneRect rect) in _solid)
            all = new(Math.Min(all.Left, rect.Left), Math.Min(all.Top, rect.Top), Math.Max(all.Right, rect.Right), Math.Max(all.Bottom, rect.Bottom));
        return all.Grown(Anchor);
    }

    private static double Side(in LaneRect rect, LaneFace face) => face switch { LaneFace.Top => rect.Top, LaneFace.Bottom => rect.Bottom, LaneFace.Left => rect.Left, _ => rect.Right };

    private static LaneFace NearestFace(LanePoint point, in LaneRect rect) {
        LaneFace best = LaneFace.Top;
        double least = Math.Abs(point.Y - rect.Top);
        if (Math.Abs(point.Y - rect.Bottom) is double bottom && bottom < least)
            (best, least) = (LaneFace.Bottom, bottom);
        if (Math.Abs(point.X - rect.Left) is double left && left < least)
            (best, least) = (LaneFace.Left, left);
        return Math.Abs(point.X - rect.Right) < least ? LaneFace.Right : best;
    }

    private int[] _claims = [];

    /// <summary>
    /// <c>simplifyDetouredEdges</c>: a route with four turns or more goes plainly from face to face, or round the whole drawing,
    /// where that meets no more of the other routes and turns less, leaving from faces no other edge uses.
    /// </summary>
    private void ShortenDetours() {
        NoteBoxes();
        LaneRect outside = Outside();
        if (_claims.Length < _nodeCount * 4)
            _claims = new int[_nodeCount * 4];
        _claims.AsSpan(0, _nodeCount * 4).Clear();
        _met.Clear();
        _metRuns.Clear();
        for (int e = 0; e < _edgeCount; e++) {
            Claim(e, 1);
            _met.Add(default);
            NoteMet(e);
        }
        for (int e = 0; e < _edgeCount; e++) {
            LaneEdge edge = _edges[e];
            if (_routes[e].Count < 2 || (Bends(_routes[e].Span()) is int turns && turns < 4) || !IsSolid(edge.From) || !IsSolid(edge.To))
                continue;
            int bends = Bends(_routes[e].Span()), met = Meetings(e, _routes[e], true), apart = Meetings(e, _routes[e], false), least = met;
            bool found = false;
            Claim(e, -1);
            LaneRect from = _nodes[edge.From].Rect, to = _nodes[edge.To].Rect;
            foreach (LaneFace leave in s_faces) {
                if (_claims[(edge.From * 4) + (int)leave] > 0)
                    continue;
                LanePoint tail = FaceMiddle(_nodes[edge.From].X, _nodes[edge.From].Y, from, leave);
                foreach (LaneFace arrive in s_faces) {
                    if (_claims[(edge.To * 4) + (int)arrive] > 0)
                        continue;
                    LanePoint head = FaceMiddle(_nodes[edge.To].X, _nodes[edge.To].Y, to, arrive);
                    if (PortPath(tail, leave, head, arrive, Anchor, _candidate))
                        Try();
                    if (leave == arrive) {
                        TrackPath(tail, leave, head, Side(outside, leave), _candidate);
                        Try();
                    }
                }
            }
            if (found) {
                SetRoute(e, _best);
                NoteMet(e);
            }
            Claim(e, 1);

            void Try() {
                for (int i = 1; i < _candidate.Count; i++) {
                    if (HitsSolid(_candidate[i - 1], _candidate[i], -1, edge.From, edge.To))
                        return;
                }

                int turns = Bends(_candidate.Span());
                if (met > 0) {
                    int meets = Meetings(e, _candidate, true, turns >= bends ? least - 1 : least);
                    if (meets > least || (meets == least && turns >= bends))
                        return;
                    least = meets;
                }
                else if (turns >= bends || Meetings(e, _candidate, false, apart) > apart) {
                    return;
                }
                (bends, found) = (turns, true);
                _best.Clear();
                _best.AddRange(_candidate.Span());
            }
        }

        void Claim(int e, int by) {
            if (_routes[e].Count == 0)
                return;
            if (IsSolid(_edges[e].From))
                _claims[(_edges[e].From * 4) + (int)NearestFace(_routes[e][0], _nodes[_edges[e].From].Rect)] += by;
            if (IsSolid(_edges[e].To))
                _claims[(_edges[e].To * 4) + (int)NearestFace(_routes[e][^1], _nodes[_edges[e].To].Rect)] += by;
        }
    }

    /// <summary>Each route's runs, a stretch of <see cref="_metRuns"/>, and the box round them.</summary>
    private readonly List<(int First, int Count, LaneRect Reach)> _met = [];
    private readonly List<LaneRun> _metRuns = [];

    private void NoteMet(int edge) {
        if (_routes[edge].Count < 2) {
            _met[edge] = default;
            return;
        }
        Runs(_routes[edge].Span(), _otherRuns);
        _met[edge] = (_metRuns.Count, _otherRuns.Count, Reach(_otherRuns.Span()));
        _metRuns.AddRange(_otherRuns.Span());
    }

    private static LaneRect Reach(ReadOnlySpan<LaneRun> runs) {
        LaneRect all = new(double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity);
        foreach (ref readonly LaneRun run in runs)
            all = new(Math.Min(all.Left, Math.Min(run.A.X, run.B.X)), Math.Min(all.Top, Math.Min(run.A.Y, run.B.Y)), Math.Max(all.Right, Math.Max(run.A.X, run.B.X)), Math.Max(all.Bottom, Math.Max(run.A.Y, run.B.Y)));
        return all;
    }

    /// <summary>
    /// How often a path crosses, touches or runs along the other routes; those that share an end only when asked for. Past
    /// <paramref name="limit"/> it stops counting. Runs that meet lie in each other's reach, but for less than a pixel.
    /// </summary>
    private int Meetings(int edge, List<LanePoint> path, bool all, int limit = int.MaxValue) {
        Runs(path.Span(), _runs);
        LaneRect reach = Reach(_runs.Span()).Grown(1);
        LaneEdge own = _edges[edge];
        ReadOnlySpan<LaneRun> noted = _metRuns.Span();
        int count = 0, steps = _edgeCount;
        for (int e = 0; e < _edgeCount && count <= limit; e++) {
            ref readonly (int First, int Count, LaneRect Reach) route = ref _met.Span()[e];
            if (route.Count == 0 || route.Reach.Left > reach.Right || route.Reach.Right < reach.Left || route.Reach.Top > reach.Bottom || route.Reach.Bottom < reach.Top)
                continue;
            LaneEdge other = _edges[e];
            if (e == edge || (!all && (other.From == own.From || other.From == own.To || other.To == own.From || other.To == own.To)))
                continue;
            steps += _runs.Count * route.Count;
            foreach (ref readonly LaneRun a in _runs.Span()) {
                foreach (ref readonly LaneRun b in noted.Slice(route.First, route.Count)) {
                    if (Touch(a.A, a.B, b.A, b.B, Epsilon, Epsilon) || Shared(a, b, Epsilon) >= LeastShared)
                        count++;
                }
            }
        }
        LaneWork.Spend(steps);
        return count;
    }

    /// <summary>Whether a leg crosses, touches or runs along another edge's route.</summary>
    private bool MeetsAny(LanePoint a, LanePoint b, int edge, bool skipPoints) {
        const double Fine = 1e-6;
        for (int e = 0; e < _edgeCount; e++) {
            if (e == edge)
                continue;
            ReadOnlySpan<LanePoint> route = _routes[e].Span();
            LaneWork.Spend(1 + route.Length);
            for (int i = 1; i < route.Length; i++) {
                if (!(skipPoints && SamePoint(route[i - 1], route[i], Fine))
                    && (Touch(a, b, route[i - 1], route[i], Fine) || OnOneLine(a, b, route[i - 1], route[i], Fine))) {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>Whether a route of four points goes over one track: level, upright, level (<paramref name="level"/>), or turned.</summary>
    private static bool IsThreeRuns(List<LanePoint> route, double epsilon, out bool level) {
        level = false;
        if (route.Count != 4)
            return false;
        level = IsLevel(route[0], route[1], epsilon) && IsUpright(route[1], route[2], epsilon) && IsLevel(route[2], route[3], epsilon);
        return level || (IsUpright(route[0], route[1], epsilon) && IsLevel(route[1], route[2], epsilon) && IsUpright(route[2], route[3], epsilon));
    }

    /// <summary>
    /// <c>straightenCollinearSiblingDetours</c>: an edge between two boxes in line that goes over a track runs straight, beside
    /// the other edges of the pair and their labels, where a line there is free.
    /// </summary>
    private void StraightenSiblings() {
        NoteBoxes();
        Span<double> shifts = stackalloc double[7];
        for (int e = 0; e < _edgeCount; e++) {
            const double Fine = 1e-6;
            LaneEdge edge = _edges[e];
            if (!IsThreeRuns(_routes[e], Fine, out _) || !IsSolid(edge.From) || !IsSolid(edge.To))
                continue;
            ref readonly LaneNode tail = ref _nodes[edge.From];
            ref readonly LaneNode head = ref _nodes[edge.To];
            bool upright = Near(tail.X, head.X, Fine), level = Near(tail.Y, head.Y, Fine);
            if (upright == level)
                continue;
            LaneRect from = tail.Rect, to = head.Rect;
            bool ahead = upright ? head.Y > tail.Y : head.X > tail.X;
            LanePoint start = upright ? new(tail.X, ahead ? from.Bottom : from.Top) : new(ahead ? from.Right : from.Left, tail.Y);
            LanePoint end = upright ? new(head.X, ahead ? to.Top : to.Bottom) : new(ahead ? to.Left : to.Right, head.Y);
            if (HitsSolid(start, end, -1, edge.From, edge.To))
                continue;
            double label = HalfLabel(e, upright);
            bool paired = false;
            for (int other = 0; other < _edgeCount; other++) {
                LaneEdge o = _edges[other];
                if (other == e || !((o.From == edge.From && o.To == edge.To) || (o.From == edge.To && o.To == edge.From)))
                    continue;
                paired = true;
                label = Math.Max(label, HalfLabel(other, upright));
            }
            LaneWork.Spend(_edgeCount);
            double shift = Math.Max(label > 0 ? label + 3 : 0, paired ? ArrowSpacing : 4);
            shifts[0] = 0;
            int count = 1;
            foreach (double by in (ReadOnlySpan<double>)[shift, Math.Max(TouchDistance, shift), Math.Max(ArrowSpacing, shift)]) {
                if (shifts[1..count].Contains(by))
                    continue;
                shifts[count++] = by;
                shifts[count++] = -by;
            }
            (LanePoint, LanePoint)? crowded = null, clear = null;
            foreach (double by in shifts[..count]) {
                LanePoint a = upright ? start with { X = start.X + by } : start with { Y = start.Y + by };
                LanePoint b = upright ? end with { X = end.X + by } : end with { Y = end.Y + by };
                if (!(OnFace(a, from) && OnFace(b, to)) || HitsSolid(a, b, -1, edge.From, edge.To) || MeetsAny(a, b, e, false))
                    continue;
                if (Crowds(e, edge.From, a, upright) || Crowds(e, edge.To, b, upright) || TouchesTurn(e, a, b)) {
                    crowded ??= (a, b);
                    continue;
                }
                clear = (a, b);
                break;
            }
            if ((clear ?? crowded) is not ( { } first, { } last))
                continue;
            _routes[e].Clear();
            _routes[e].Add(first);
            _routes[e].Add(last);

            bool OnFace(LanePoint p, in LaneRect r) {
                return upright ? p.X > r.Left && p.X < r.Right : p.Y > r.Top && p.Y < r.Bottom;
            }
        }

        double HalfLabel(int e, bool upright) {
            return _edges[e].Label is >= 0 and int label && _nodes[label].Label ? upright ? _nodes[label].Width / 2 : _nodes[label].Height / 2 : 0;
        }

        // Another edge's end within an arrowhead of this one on the same face.
        bool Crowds(int e, int node, LanePoint end, bool upright) {
            double middle = upright ? _nodes[node].Y : _nodes[node].X;
            int side = Math.Sign((upright ? end.Y : end.X) - middle);
            LaneWork.Spend(_edgeCount);
            for (int other = 0; other < _edgeCount; other++) {
                if (other == e || _routes[other].Count == 0)
                    continue;
                if ((_edges[other].To == node && Beside(_routes[other][^1])) || (_edges[other].From == node && Beside(_routes[other][0])))
                    return true;
            }
            return false;

            bool Beside(LanePoint p) {
                return Math.Sign((upright ? p.Y : p.X) - middle) == side && Math.Abs(upright ? p.X - end.X : p.Y - end.Y) < ArrowSpacing - 1e-6;
            }
        }

        bool TouchesTurn(int e, LanePoint a, LanePoint b) {
            _scratch.Clear();
            _scratch.Add(a);
            _scratch.Add(b);
            for (int other = 0; other < _edgeCount; other++) {
                if (other != e && _routes[other].Count > 0 && TouchAtTurn(_scratch.Span(), _routes[other].Span()))
                    return true;
            }

            return false;
        }
    }

    private readonly List<LaneRun> _touchA = [], _touchB = [];
    private readonly List<LanePoint> _touchPoints = [];

    /// <summary>Whether a turn of one route comes within <see cref="TouchDistance"/> of the other.</summary>
    private bool TouchAtTurn(ReadOnlySpan<LanePoint> first, ReadOnlySpan<LanePoint> second) {
        Dedupe(first, _touchPoints);
        Runs(_touchPoints.Span(), _touchA);
        Dedupe(second, _touchPoints);
        Runs(_touchPoints.Span(), _touchB);
        LaneWork.Spend(1 + (_touchA.Count * _touchB.Count));
        return Touches(_touchA, _touchB) || Touches(_touchB, _touchA);

        static bool Touches(List<LaneRun> turning, List<LaneRun> runs) {
            for (int i = 1; i < turning.Count; i++) {
                if (turning[i - 1].Level == turning[i].Level)
                    continue;
                foreach (ref readonly LaneRun run in runs.Span()) {
                    if (Distance(turning[i].A, run) < TouchDistance)
                        return true;
                }
            }
            return false;
        }
    }

    /// <summary>
    /// <c>portSwapToLShape</c>: an edge that goes over a track leaves from the face across instead, up to 16 px off its middle,
    /// where the one turn that leaves is free.
    /// </summary>
    private void SwapPorts() {
        const double Fine = 1e-6;
        NoteBoxes();
        for (int e = 0; e < _edgeCount; e++) {
            LaneEdge edge = _edges[e];
            if (_routes[e].Count < 4)
                continue;
            Dedupe(_routes[e].Span(), _points, Fine);
            if (!IsThreeRuns(_points, Fine, out bool level) || !IsSolid(edge.From) || !IsSolid(edge.To))
                continue;
            ref readonly LaneNode tail = ref _nodes[edge.From];
            ref readonly LaneNode head = ref _nodes[edge.To];
            if (Near(tail.X, head.X, Fine) || Near(tail.Y, head.Y, Fine))
                continue;
            LaneRect from = tail.Rect;
            LanePoint end = _points[3];
            foreach (double by in (ReadOnlySpan<double>)[0, 8, -8, 16, -16]) {
                double at = (level ? tail.X : tail.Y) + by;
                if (level ? at <= from.Left + Fine || at >= from.Right - Fine : at <= from.Top + Fine || at >= from.Bottom - Fine)
                    continue;
                LanePoint start = level ? new(at, head.Y > tail.Y ? from.Bottom : from.Top) : new(head.X > tail.X ? from.Right : from.Left, at);
                LanePoint corner = level ? new(at, end.Y) : new(end.X, at);
                bool noFirst = SamePoint(start, corner, Fine), noSecond = SamePoint(corner, end, Fine);
                if ((noFirst && noSecond) || (!noFirst && HitsSolid(start, corner, -1, edge.From)) || (!noSecond && HitsSolid(corner, end, -1, edge.To))
                    || (!noFirst && MeetsAny(start, corner, e, true)) || (!noSecond && MeetsAny(corner, end, e, true))) {
                    continue;
                }

                _routes[e].Clear();
                if (!noFirst)
                    _routes[e].Add(start);
                _routes[e].Add(corner);
                if (!noSecond)
                    _routes[e].Add(end);
                break;
            }
        }
    }
}
