using static Diagramma.Layout.Pixels.Swimlanes.LaneGeometry;

namespace Diagramma.Layout.Pixels.Swimlanes;

// The routes' ends (core/src/layout/swimlane/direction: endpointClip.ts, terminalStub.ts, terminalGeometry.ts,
// alignedEdgeStraightening.ts, terminalLegAlignment.ts, spikeRemoval.ts, edgeEndCrop.ts).
internal sealed partial class LaneRoutes {
    /// <summary>How far an end keeps from its box's corners (<c>CORNER_CLEARANCE</c>).</summary>
    private const double CornerRoom = 4;
    /// <summary>How far a changed route keeps from boxes it does not end at.</summary>
    private const double BoxRoom = 2;

    private static bool IsSideways(LaneFace face) => face is LaneFace.Left or LaneFace.Right;

    /// <summary>
    /// <c>clipEdgeEndpointsToNodeBoundaries</c>: a route begins and ends where it leaves and enters its boxes, and a straight one
    /// keeps off their corners.
    /// </summary>
    private void ClipEnds() {
        for (int e = 0; e < _edgeCount; e++) {
            if (_routes[e].Count < 2)
                continue;
            ref readonly LaneNode tail = ref _nodes[_edges[e].From];
            ref readonly LaneNode head = ref _nodes[_edges[e].To];
            _points.Clear();
            _points.AddRange(_routes[e].Span());
            if (tail.HasSize)
                Clip(_points, tail.Rect);
            if (head.HasSize) {
                _points.Reverse();
                Clip(_points, head.Rect);
                _points.Reverse();
            }
            Square(_points.Span(), _candidate);
            Simplify(_candidate);
            OffCorners(_candidate, tail, head);
            Square(_candidate.Span(), _points);
            Simplify(_points);
            SetRoute(e, _points);
        }

        // Cuts the points at the start that lie inside the box, back to where the route comes out.
        static void Clip(List<LanePoint> points, in LaneRect box) {
            int outside = 0;
            while (outside < points.Count && box.Holds(points[outside], 0.5))
                outside++;
            if (outside == 0 || outside == points.Count)
                return;
            LanePoint o = points[outside], i = points[outside - 1];
            points[outside - 1] = Near(o.Y, i.Y) ? new(o.X < box.Left ? box.Left : box.Right, o.Y)
                : Near(o.X, i.X) ? new(o.X, o.Y < box.Top ? box.Top : box.Bottom)
                : new(Math.Min(box.Right, Math.Max(box.Left, o.X)), Math.Min(box.Bottom, Math.Max(box.Top, o.Y)));
            points.RemoveRange(0, outside - 1);
        }
    }

    /// <summary>The face an end sits on, for a leg that leaves it square.</summary>
    private static LaneFace? FaceAt(LanePoint end, LanePoint next, in LaneRect box) {
        if (Near(end.Y, next.Y) && end.Y >= box.Top - Epsilon && end.Y <= box.Bottom + Epsilon) {
            if (Near(end.X, box.Left))
                return LaneFace.Left;
            if (Near(end.X, box.Right))
                return LaneFace.Right;
        }
        return !Near(end.X, next.X) || end.X < box.Left - Epsilon || end.X > box.Right + Epsilon ? null
            : Near(end.Y, box.Top) ? LaneFace.Top
            : Near(end.Y, box.Bottom) ? LaneFace.Bottom
            : null;
    }

    private static (double Low, double High) FaceRange(in LaneRect box, bool sideways) {
        (double min, double max) = sideways ? (box.Top, box.Bottom) : (box.Left, box.Right);
        (double low, double high) = (min + CornerRoom, max - CornerRoom);
        return low <= high ? (low, high) : ((min + max) / 2, (min + max) / 2);
    }

    /// <summary>Moves a straight route of two points off the corners of the boxes it joins; whether it did.</summary>
    private static bool OffCorners(List<LanePoint> route, in LaneNode tail, in LaneNode head) {
        if (route.Count != 2)
            return false;
        (LanePoint a, LanePoint b) = (route[0], route[1]);
        bool level = Near(a.Y, b.Y);
        if (!level && !Near(a.X, b.X))
            return false;
        double low = double.NegativeInfinity, high = double.PositiveInfinity;
        if (tail.HasSize && FaceAt(a, b, tail.Rect) is { } leave && IsSideways(leave) == level)
            (low, high) = FaceRange(tail.Rect, level);
        if (head.HasSize && FaceAt(b, a, head.Rect) is { } arrive && IsSideways(arrive) == level) {
            (double from, double to) = FaceRange(head.Rect, level);
            (low, high) = (Math.Max(low, from), Math.Min(high, to));
        }
        if (low > high || double.IsInfinity(low))
            return false;
        double now = level ? a.Y : a.X, at = Math.Min(high, Math.Max(low, now));
        if (Near(at, now))
            return false;
        (route[0], route[1]) = level ? (a with { Y = at }, b with { Y = at }) : (a with { X = at }, b with { X = at });
        return true;
    }

    /// <summary>
    /// <c>collapseShortTerminalStub</c>: a last run under 10 px, which the arrowhead would hide, goes: the run before it goes
    /// into the middle of the face it runs at.
    /// </summary>
    private void DropShortStubs() {
        const double Least = 10;
        NoteBoxes();
        for (int e = 0; e < _edgeCount; e++) {
            Dedupe(_routes[e].Span(), _points);
            int last = _points.Count - 1;
            if (last < 3)
                continue;
            LanePoint end = _points[last], turn = _points[last - 1], before = _points[last - 2];
            double length = Length(end.X - turn.X, end.Y - turn.Y);
            bool upright = IsUpright(before, turn);
            if (length >= Least || length < Epsilon || !(IsLevel(turn, end) ? upright : IsUpright(turn, end) && IsLevel(before, turn)))
                continue;
            LaneEdge edge = _edges[e];
            if (!_nodes[edge.To].HasSize)
                continue;
            LaneRect box = _nodes[edge.To].Rect;
            LanePoint from = upright ? new(_nodes[edge.To].X, before.Y) : new(before.X, _nodes[edge.To].Y);
            LanePoint into = upright ? new(from.X, turn.Y - before.Y < 0 ? box.Bottom : box.Top) : new(turn.X - before.X > 0 ? box.Right : box.Left, from.Y);
            if (HitsSolid(from, into, BoxRoom, edge.To) || Hits(_labels, from, into, BoxRoom) || (_nodes[edge.From].HasSize && _nodes[edge.From].Rect.Holds(from, BoxRoom))
                || CrossesOther(e, from, into)) {
                continue;
            }

            if (HitsSolid(_points[last - 3], from, BoxRoom, edge.From, edge.To) || CrossesOther(e, _points[last - 3], from))
                continue;
            _points.RemoveRange(last - 2, 3);
            _points.Add(from);
            _points.Add(into);
            SetRoute(e, _points);
            if (edge.Label < 0 || !_nodes[edge.Label].HasSize)
                continue;
            ref LaneNode label = ref _nodes[edge.Label];
            double longest = -1;
            for (int i = 1; i < _points.Count; i++) {
                LanePoint a = _points[i - 1], b = _points[i];
                double run = Length(b.X - a.X, b.Y - a.Y);
                if (run > longest && ((Near(a.Y, b.Y) && run >= label.Width + 2) || (Near(a.X, b.X) && run >= label.Height + 2)))
                    (longest, label.X, label.Y) = (run, (a.X + b.X) / 2, (a.Y + b.Y) / 2);
            }
        }

        // Runs that lie exactly on one of this edge's own do not count.
        bool CrossesOther(int edge, LanePoint a, LanePoint b) {
            bool level = IsLevel(a, b);
            if (!level && !IsUpright(a, b))
                return false;
            LaneRun run = new(0, a, b, level);
            for (int e = 0; e < _edgeCount; e++) {
                if (e == edge)
                    continue;
                Runs(_routes[e].Span(), _otherRuns);
                LaneWork.Spend(1 + _otherRuns.Count);
                foreach (ref readonly LaneRun other in _otherRuns.Span()) {
                    if (Cross(run, other) && !IsOwn(other))
                        return true;
                }
            }
            return false;

            bool IsOwn(in LaneRun other) {
                for (int i = 1; i < _points.Count; i++) {
                    if (Same(_points[i - 1], other.A) && Same(_points[i], other.B))
                        return true;
                }

                return false;
            }

            static bool Same(LanePoint p, LanePoint q) {
                return LaneSort.Fixed(p.X, 1000) == LaneSort.Fixed(q.X, 1000) && LaneSort.Fixed(p.Y, 1000) == LaneSort.Fixed(q.Y, 1000);
            }
        }
    }

    /// <summary>
    /// <c>prepareEdgeEndpointsForRenderer</c>: every end sits on its box, 4 px or more off the corners, without a stretch along
    /// the box's own side. Mermaid doubles the end points of a route that turns, and later passes see them.
    /// </summary>
    private void FitEnds() {
        for (int e = 0; e < _edgeCount; e++)
            FitEnd(e);
    }

    private void FitEnd(int e) {
        if (_routes[e].Count < 2)
            return;
        ref readonly LaneNode tail = ref _nodes[_edges[e].From];
        ref readonly LaneNode head = ref _nodes[_edges[e].To];
        List<LanePoint> route = _candidate;
        Dedupe(_routes[e].Span(), route);
        if (tail.HasSize) {
            Snap(route, tail.Rect, false);
            DropBorder(route, tail.Rect);
        }
        if (head.HasSize) {
            route.Reverse();
            Snap(route, head.Rect, true);
            DropBorder(route, head.Rect);
            route.Reverse();
        }
        if (!OffCorners(route, tail, head) && route.Count != 2) {
            if (tail.HasSize)
                OffCorner(route, tail.Rect);
            if (head.HasSize) {
                route.Reverse();
                OffCorner(route, head.Rect);
                route.Reverse();
            }
        }
        _routes[e].Clear();
        if (route.Count > 2)
            _routes[e].Add(route[0]);
        _routes[e].AddRange(route.Span());
        if (route.Count > 2)
            _routes[e].Add(route[^1]);

        static LanePoint? Next(List<LanePoint> route) {
            for (int i = 1; i < route.Count; i++) {
                if (!SamePoint(route[i], route[0]))
                    return route[i];
            }

            return route.Count > 1 ? route[1] : null;
        }

        // The first point, onto the side of the box its leg meets: the nearer, or the one the leg comes from.
        static void Snap(List<LanePoint> route, in LaneRect box, bool fromInner) {
            if (Next(route) is not { } inner)
                return;
            LanePoint end = route[0];
            if (Near(inner.Y, end.Y)) {
                if (end.Y >= box.Top - Epsilon && end.Y <= box.Bottom + Epsilon) {
                    route[0] = new(fromInner && inner.X < box.Left - Epsilon ? box.Left : fromInner && inner.X > box.Right + Epsilon ? box.Right
                        : Math.Abs(end.X - box.Left) <= Math.Abs(end.X - box.Right) ? box.Left : box.Right, inner.Y);
                }
            }
            else if (Near(inner.X, end.X) && end.X >= box.Left - Epsilon && end.X <= box.Right + Epsilon) {
                route[0] = new(inner.X, fromInner && inner.Y < box.Top - Epsilon ? box.Top : fromInner && inner.Y > box.Bottom + Epsilon ? box.Bottom
                    : Math.Abs(end.Y - box.Top) <= Math.Abs(end.Y - box.Bottom) ? box.Top : box.Bottom);
            }
        }

        // A first run along the box's own side, before one that leaves it there.
        static void DropBorder(List<LanePoint> route, in LaneRect box) {
            if (route.Count < 3)
                return;
            (LanePoint a, LanePoint b, LanePoint c) = (route[0], route[1], route[2]);
            bool acrossIn = Math.Min(a.X, b.X) >= box.Left - Epsilon && Math.Max(a.X, b.X) <= box.Right + Epsilon;
            bool alongIn = Math.Min(a.Y, b.Y) >= box.Top - Epsilon && Math.Max(a.Y, b.Y) <= box.Bottom + Epsilon;
            bool leaves = acrossIn && Near(a.Y, box.Top) && Near(b.Y, box.Top) ? Near(b.X, c.X) && c.Y < box.Top - Epsilon
                : acrossIn && Near(a.Y, box.Bottom) && Near(b.Y, box.Bottom) ? Near(b.X, c.X) && c.Y > box.Bottom + Epsilon
                : alongIn && Near(a.X, box.Left) && Near(b.X, box.Left) ? Near(b.Y, c.Y) && c.X < box.Left - Epsilon
                : alongIn && Near(a.X, box.Right) && Near(b.X, box.Right) && Near(b.Y, c.Y) && c.X > box.Right + Epsilon;
            if (leaves)
                route.RemoveAt(0);
        }

        // Moves the first run off the box's corner.
        static void OffCorner(List<LanePoint> route, in LaneRect box) {
            if (Next(route) is not { } next || FaceAt(route[0], next, box) is not { } face)
                return;
            bool level = IsSideways(face);
            LanePoint end = route[0];
            (double low, double high) = FaceRange(box, level);
            double now = level ? end.Y : end.X, at = Math.Min(high, Math.Max(low, now));
            if (Near(now, at))
                return;
            for (int i = 0; i < route.Count && Near(level ? route[i].Y : route[i].X, now); i++)
                route[i] = level ? route[i] with { Y = at } : route[i] with { X = at };
        }
    }

    /// <summary>Whether no other route goes through a face of a box, but for the edge's own and one more.</summary>
    private bool FaceIsFree(int node, LaneFace face, int edge, int also = -1) {
        LaneRect box = _nodes[node].Rect;
        LaneWork.Spend(_edgeCount);
        for (int e = 0; e < _edgeCount; e++) {
            if (e != edge && e != also && _routes[e].Count > 0 && ((_edges[e].From == node && Through(_routes[e][0])) || (_edges[e].To == node && Through(_routes[e][^1]))))
                return false;
        }

        return true;

        bool Through(LanePoint p) {
            return face switch {
                LaneFace.Top => box.Top - p.Y > -Epsilon,
                LaneFace.Bottom => p.Y - box.Bottom > -Epsilon,
                LaneFace.Left => box.Left - p.X > -Epsilon,
                _ => p.X - box.Right > -Epsilon,
            } && (IsSideways(face) ? p.Y >= box.Top - Epsilon && p.Y <= box.Bottom + Epsilon : p.X >= box.Left - Epsilon && p.X <= box.Right + Epsilon);
        }
    }

    /// <summary>Whether a changed route keeps off the boxes, but for its own where it ends, and off the other labels.</summary>
    private bool ClearOfBoxes(int edge, List<LanePoint> moved) {
        Runs(moved.Span(), _runs);
        foreach (ref readonly LaneRun run in _runs.Span()) {
            bool ends = run.Index == 0 || run.Index == _runs.Count - 1;
            if (HitsSolid(run.A, run.B, -BoxRoom, ends ? _edges[edge].From : -1, ends ? _edges[edge].To : -1) || Hits(_labels, run.A, run.B, -BoxRoom, _edges[edge].Label))
                return false;
        }
        return true;
    }

    /// <summary>Whether a changed route lies on no other, crosses none more often and comes near no turn it was not near before.</summary>
    private bool ClearOfRoutes(int edge, List<LanePoint> now, List<LanePoint> moved, int except = -1) {
        Runs(moved.Span(), _runs);
        Runs(now.Span(), _bestRuns);
        for (int e = 0; e < _edgeCount; e++) {
            if (e == edge || e == except)
                continue;
            Dedupe(_routes[e].Span(), _scratch);
            if (_scratch.Count < 2)
                continue;
            Runs(_scratch.Span(), _otherRuns);
            LaneWork.Spend(1 + ((_runs.Count + _bestRuns.Count) * _otherRuns.Count));
            foreach (ref readonly LaneRun a in _runs.Span()) {
                foreach (ref readonly LaneRun b in _otherRuns.Span()) {
                    if (OnOneLine(a.A, a.B, b.A, b.B, Epsilon))
                        return false;
                }
            }

            if (Crossings(_runs.Span(), _otherRuns.Span()) > Crossings(_bestRuns.Span(), _otherRuns.Span())
                || (TouchAtTurn(moved.Span(), _scratch.Span()) && !TouchAtTurn(now.Span(), _scratch.Span()))) {
                return false;
            }
        }
        return true;
    }

    private readonly List<LanePoint> _twin = [], _twinMoved = [];

    /// <summary>
    /// <c>straightenAlignedCrossLaneEdges</c>: an edge between two boxes of different groups that stand in line, face to face,
    /// runs straight where the faces and the line are free; two edges there and back run side by side, 12 px apart.
    /// </summary>
    private bool StraightenAligned() {
        NoteBoxes();
        bool changed = false;
        for (int e = 0; e < _edgeCount; e++) {
            if (Line(e) is not (LanePoint a, LanePoint b, LaneFace leave, LaneFace arrive))
                continue;
            LaneEdge edge = _edges[e];
            Dedupe(_routes[e].Span(), _points);
            if (_points.Count < 2)
                continue;
            _candidate.Clear();
            _candidate.Append([a, b]);
            if (!(_points.Count == 2 && SamePoint(_points[0], a) && SamePoint(_points[1], b)) && FaceIsFree(edge.From, leave, e) && FaceIsFree(edge.To, arrive, e)
                && ClearOfBoxes(e, _candidate) && ClearOfRoutes(e, _points, _candidate)) {
                SetRoute(e, _candidate);
                changed = true;
                continue;
            }
            int twin = Twin(e);
            if (twin < 0 || _points.Count < 3 || _nodes[edge.From].Shape != LaneShape.Flat || _nodes[edge.To].Shape != LaneShape.Flat)
                continue;
            Dedupe(_routes[twin].Span(), _twin);
            if (_twin.Count < 2 || !FaceIsFree(edge.From, leave, e, twin) || !FaceIsFree(edge.To, arrive, e, twin))
                continue;
            bool upright = a.X == b.X;
            double middle = upright ? a.X : a.Y;
            if (!Fits(_nodes[edge.From].Rect) || !Fits(_nodes[edge.To].Rect))
                continue;
            foreach (double side in (ReadOnlySpan<double>)[-ArrowSpacing / 2, ArrowSpacing / 2]) {
                Shift(_candidate, side, false);
                Shift(_twinMoved, -side, true);
                if (!ClearOfBoxes(e, _candidate) || !ClearOfBoxes(twin, _twinMoved) || !ClearOfRoutes(e, _points, _candidate, twin) || !ClearOfRoutes(twin, _twin, _twinMoved, e))
                    continue;
                SetRoute(e, _candidate);
                SetRoute(twin, _twinMoved);
                changed = true;
                break;
            }

            bool Fits(in LaneRect box) {
                return middle - ArrowSpacing >= (upright ? box.Left : box.Top) && middle + ArrowSpacing <= (upright ? box.Right : box.Bottom);
            }

            void Shift(List<LanePoint> into, double by, bool back) {
                LanePoint first = upright ? a with { X = a.X + by } : a with { Y = a.Y + by }, last = upright ? b with { X = b.X + by } : b with { Y = b.Y + by };
                into.Clear();
                into.Append(back ? [last, first] : [first, last]);
            }
        }
        return changed;

        // The one edge the other way, -1 for none or more.
        int Twin(int e) {
            int twin = -1;
            LaneWork.Spend(_edgeCount);
            for (int other = 0; other < _edgeCount; other++) {
                if (other == e || _edges[other].From != _edges[e].To || _edges[other].To != _edges[e].From)
                    continue;
                if (twin >= 0)
                    return -1;
                twin = other;
            }
            return twin;
        }

        (LanePoint, LanePoint, LaneFace, LaneFace)? Line(int e) {
            ref readonly LaneNode tail = ref _nodes[_edges[e].From];
            ref readonly LaneNode head = ref _nodes[_edges[e].To];
            if (_edges[e].From == _edges[e].To || tail.Group || head.Group || !tail.HasSize || !head.HasSize || tail.Parent == head.Parent)
                return null;
            LaneRect from = tail.Rect, to = head.Rect;
            if (Math.Abs(tail.X - head.X) <= 1) {
                bool down = to.Top > from.Bottom;
                return down ? (new(tail.X, from.Bottom), new(tail.X, to.Top), LaneFace.Bottom, LaneFace.Top)
                    : to.Bottom >= from.Top ? null : (new(tail.X, from.Top), new(tail.X, to.Bottom), LaneFace.Top, LaneFace.Bottom);
            }
            if (Math.Abs(tail.Y - head.Y) > 1)
                return null;
            bool right = to.Left > from.Right;
            return right ? (new(from.Right, tail.Y), new(to.Left, tail.Y), LaneFace.Right, LaneFace.Left)
                : to.Right >= from.Left ? null : (new(from.Left, tail.Y), new(to.Right, tail.Y), LaneFace.Left, LaneFace.Right);
        }
    }

    /// <summary>
    /// <c>alignTerminalLegsToPorts</c>: an end at a box's corner, or off the vertex of a diamond, moves to the middle of its face
    /// with the run that leaves it, where no other edge uses the face and the way is free.
    /// </summary>
    private bool AlignEnds() {
        NoteBoxes();
        bool changed = false;
        for (int e = 0; e < _edgeCount; e++) {
            for (int back = 0; back < 2; back++) {
                int node = back == 0 ? _edges[e].From : _edges[e].To;
                Dedupe(_routes[e].Span(), _points);
                if (!_nodes[node].HasSize || _points.Count < 3)
                    continue;
                _candidate.Clear();
                _candidate.AddRange(_points.Span());
                if (back == 1)
                    _candidate.Reverse();
                LaneRect box = _nodes[node].Rect;
                (LanePoint end, LanePoint next, LanePoint after) = (_candidate[0], _candidate[1], _candidate[2]);
                if (LeavingFace(end, next, box) is not { } face)
                    continue;
                bool sideways = IsSideways(face);
                double middle = sideways ? _nodes[node].Y : _nodes[node].X, along = sideways ? end.Y : end.X;
                (double low, double high) = sideways ? (box.Top, box.Bottom) : (box.Left, box.Right);
                if (Near(sideways ? next.Y : next.X, sideways ? after.Y : after.X) || Near(along, middle)
                    || (_nodes[node].Shape != LaneShape.Diamond && Math.Min(along - low, high - along) > CornerRoom + Epsilon) || !FaceIsFree(node, face, e)) {
                    continue;
                }

                _candidate[0] = sideways ? end with { Y = middle } : end with { X = middle };
                _candidate[1] = sideways ? next with { Y = middle } : next with { X = middle };
                Dedupe(_candidate);
                Simplify(_candidate);
                if (back == 1)
                    _candidate.Reverse();
                if (!ClearOfBoxes(e, _candidate) || !ClearOfRoutes(e, _points, _candidate))
                    continue;
                SetRoute(e, _candidate);
                changed = true;
            }
        }
        return changed;

        static LaneFace? LeavingFace(LanePoint end, LanePoint next, in LaneRect box) {
            if (Near(end.X, next.X) && end.X >= box.Left - Epsilon && end.X <= box.Right + Epsilon) {
                if (Near(end.Y, box.Bottom) && next.Y > end.Y)
                    return LaneFace.Bottom;
                if (Near(end.Y, box.Top) && next.Y < end.Y)
                    return LaneFace.Top;
            }
            return !Near(end.Y, next.Y) || end.Y < box.Top - Epsilon || end.Y > box.Bottom + Epsilon ? null
                : Near(end.X, box.Right) && next.X > end.X ? LaneFace.Right
                : Near(end.X, box.Left) && next.X < end.X ? LaneFace.Left
                : null;
        }
    }

    /// <summary><c>collapseRouteSpikes</c>: takes out the points a route turns straight back at.</summary>
    private bool DropSpikes() {
        bool changed = false;
        for (int e = 0; e < _edgeCount; e++) {
            if (_routes[e].Count < 3)
                continue;
            Dedupe(_routes[e].Span(), _points);
            bool cut = false;
            for (int at = Spike(_points); at >= 0; at = Spike(_points)) {
                _points.RemoveAt(at);
                Dedupe(_points);
                cut = true;
            }
            if (!cut)
                continue;
            Simplify(_points);
            if (_points.Count < 2)
                continue;
            SetRoute(e, _points);
            changed = true;
        }
        return changed;

        static int Spike(List<LanePoint> points) {
            for (int i = 1; i < points.Count - 1; i++) {
                double x1 = points[i].X - points[i - 1].X, y1 = points[i].Y - points[i - 1].Y, x2 = points[i + 1].X - points[i].X, y2 = points[i + 1].Y - points[i].Y;
                if ((x1 * x2) + (y1 * y2) >= 0)
                    continue;
                double shorter = Math.Min(Length(x1, y1), Length(x2, y2));
                if (shorter > 0 && Math.Abs((x1 * y2) - (y1 * x2)) < Epsilon * shorter)
                    return i;
            }
            return -1;
        }
    }

    private readonly List<(int Edge, int Start, int Count)> _cropped = [];
    private readonly List<LanePoint> _uncropped = [];

    /// <summary>
    /// <c>cropEdgeEndsToShapes</c> and what follows it: a route ends where it first meets the box it goes to, for shapes whose
    /// outline is their box; undone where that puts an end at a corner, a run through another box or a label off its route.
    /// </summary>
    private bool CropEnds() {
        _cropped.Clear();
        _uncropped.Clear();
        for (int e = 0; e < _edgeCount; e++) {
            ref readonly LaneNode tail = ref _nodes[_edges[e].From];
            ref readonly LaneNode head = ref _nodes[_edges[e].To];
            if (_routes[e].Count == 0 || _edges[e].From == _edges[e].To || tail.Group || head.Group)
                continue;
            _points.Clear();
            _points.AddRange(_routes[e].Span());
            bool cut = head.DrawsBox && head.HasSize && Crop(_points, head.Rect);
            if (tail.DrawsBox && tail.HasSize) {
                _points.Reverse();
                cut |= Crop(_points, tail.Rect);
                _points.Reverse();
            }
            if (!cut || !HasLength(_points))
                continue;
            _cropped.Add((e, _uncropped.Count, _routes[e].Count));
            _uncropped.AddRange(_routes[e].Span());
            SetRoute(e, _points);
        }
        if (_cropped.Count == 0)
            return false;
        foreach ((int e, _, _) in _cropped)
            FitEnd(e);
        NoteBoxes();
        foreach ((int e, int start, int count) in _cropped) {
            if (AtCorner(_edges[e].From, _routes[e][0]) || AtCorner(_edges[e].To, _routes[e][^1]) || HitsMore(e, _uncropped.Span().Slice(start, count)))
                Undo(e, start, count);
        }

        PlaceLabels();
        foreach ((int e, int start, int count) in _cropped) {
            if (_edges[e].Label is >= 0 and int label && _nodes[label].HasSize && !RunsThrough(_routes[e].Span(), _nodes[label].Rect)
                && RunsThrough(_uncropped.Span().Slice(start, count), _nodes[label].Rect)) {
                Undo(e, start, count);
            }
        }

        return true;

        void Undo(int e, int start, int count) {
            _routes[e].Clear();
            _routes[e].AddRange(_uncropped.Span().Slice(start, count));
        }

        bool AtCorner(int node, LanePoint p) {
            LaneRect r = _nodes[node].Rect;
            const double Clear = CornerRoom - Epsilon;
            return _nodes[node].HasSize && Math.Min(Math.Abs(p.X - r.Left), Math.Abs(p.X - r.Right)) < Clear && Math.Min(Math.Abs(p.Y - r.Top), Math.Abs(p.Y - r.Bottom)) < Clear;
        }

        bool HitsMore(int e, ReadOnlySpan<LanePoint> old) {
            LaneWork.Spend((_solid.Count + _labels.Count) * (long)old.Length);
            foreach ((_, LaneRect rect) in _solid) {
                if (RunsThrough(_routes[e].Span(), rect) && !RunsThrough(old, rect))
                    return true;
            }

            foreach ((int node, LaneRect rect) in _labels) {
                if (node != _edges[e].Label && RunsThrough(_routes[e].Span(), rect) && !RunsThrough(old, rect))
                    return true;
            }

            return false;
        }

        static bool HasLength(List<LanePoint> route) {
            for (int i = 1; i < route.Count; i++) {
                if (!SamePoint(route[i], route[i - 1], 1e-6))
                    return true;
            }

            return false;
        }

        // Ends the route at the first square leg that is in the box for a pixel or more; whether it found one.
        static bool Crop(List<LanePoint> route, in LaneRect box) {
            for (int i = 0; i < route.Count - 1; i++) {
                LanePoint a = route[i], b = route[i + 1];
                double dx = b.X - a.X, dy = b.Y - a.Y, from = 0, to = 1;
                if ((!Near(a.X, b.X, 1e-6) && !Near(a.Y, b.Y, 1e-6)) || !Inside(a.X, dx, box.Left, box.Right, ref from, ref to)
                    || !Inside(a.Y, dy, box.Top, box.Bottom, ref from, ref to) || (to - from) * Length(dx, dy) < 1) {
                    continue;
                }

                route.RemoveRange(i + 1, route.Count - i - 1);
                route.Add(new(a.X + (from * dx), a.Y + (from * dy)));
                return true;
            }
            return false;
        }

        // The stretch of a leg between two sides of a box, of the stretch given.
        static bool Inside(double start, double delta, double low, double high, ref double from, ref double to) {
            if (Math.Abs(delta) <= 1e-6)
                return start > low && start < high;
            double a = (low - start) / delta, b = (high - start) / delta;
            (from, to) = (Math.Max(from, Math.Min(a, b)), Math.Min(to, Math.Max(a, b)));
            return from <= to;
        }
    }
}
