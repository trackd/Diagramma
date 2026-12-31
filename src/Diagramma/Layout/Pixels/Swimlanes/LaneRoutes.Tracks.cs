using static Diagramma.Layout.Pixels.Swimlanes.LaneGeometry;

namespace Diagramma.Layout.Pixels.Swimlanes;

// Routes that lie on each other or hug a label (sharedTrackNudging.ts and the like passes of materializedGeometry.ts).
internal sealed partial class LaneRoutes {
    /// <summary>The step by which a run moves off another, and how often at most.</summary>
    private const double TrackShift = 7;
    private static readonly double[] s_shifts = [-TrackShift, TrackShift, -2 * TrackShift, 2 * TrackShift, -3 * TrackShift, 3 * TrackShift];

    private readonly List<int> _runEdges = [], _crowd = [];
    private readonly List<bool> _unfixable = [];

    /// <summary>
    /// <c>nudgeSharedInteriorSubpaths</c>: of two runs within 7 px of each other, one not at an end of its edge moves aside, to
    /// where it is near none, crosses nothing and meets no box; one at a time, twelve times at most.
    /// </summary>
    private void NudgeTracks() {
        const int MostRounds = 12;
        NoteBoxes();
        for (int round = 0; round < MostRounds; round++) {
            Index();
            ReadOnlySpan<LaneRun> runs = _allRuns.Span();
            _runEdges.Clear();
            _unfixable.Clear();
            for (int e = 0; e < _edgeCount; e++) {
                for (int i = 0; i < _indexed[e].RunCount; i++) {
                    _runEdges.Add(e);
                    _unfixable.Add(false);
                }
            }

            bool moved = false;
            for (int i = 0; i < runs.Length && !moved; i++) {
                // The runs near this one that come after it, in their order.
                ReadOnlySpan<IndexedRun> along = (runs[i].Level ? _levels : _uprights).Span();
                int first = FirstAt(along, runs[i].At - TrackShift), at = first;
                _crowd.Clear();
                for (; at < along.Length && along[at].At <= runs[i].At + TrackShift; at++) {
                    if (along[at].Place > i && _runEdges[i] != along[at].Edge && Crowded(runs[i], along[at].Run))
                        _crowd.Add(along[at].Place);
                }

                LaneWork.Spend(1 + at - first);
                _crowd.Sort();
                for (int j = 0; j < _crowd.Count && !moved; j++)
                    moved = Move(i, runs[i]) || Move(_crowd[j], runs[_crowd[j]]);
            }
            if (!moved)
                return;
        }

        static bool Crowded(in LaneRun a, in LaneRun b) {
            return a.Level == b.Level && Overlap(a.Low, a.High, b.Low, b.High) >= LeastShared && Math.Abs(a.At - b.At) < TrackShift;
        }

        bool Move(int place, in LaneRun run) {
            int edge = _runEdges[place];
            if (_unfixable[place] || run.Index < 1 || run.Index > _indexed[edge].PointCount - 3)
                return false;
            foreach (double shift in s_shifts) {
                if ((Shifted(edge, run, shift) && IsSafe(edge)) || (Detoured(edge, run, shift) && IsSafe(edge))) {
                    SetRoute(edge, _candidate);
                    return true;
                }
            }
            _unfixable[place] = true;
            return false;
        }

        bool Shifted(int edge, in LaneRun run, double shift) {
            if (_indexed[edge].PointCount < 4)
                return false;
            _candidate.Clear();
            _candidate.AddRange(PointsOf(edge));
            for (int i = run.Index; i <= run.Index + 1; i++)
                _candidate[i] = run.Level ? _candidate[i] with { Y = _candidate[i].Y + shift } : _candidate[i] with { X = _candidate[i].X + shift };
            return true;
        }

        // Out of the middle of the face that looks at the other box, over the moved run.
        bool Detoured(int edge, in LaneRun run, double shift) {
            ref readonly LaneNode tail = ref _nodes[_edges[edge].From];
            ref readonly LaneNode head = ref _nodes[_edges[edge].To];
            if (_indexed[edge].PointCount != 4 || run.Index != 1 || !tail.HasSize || !head.HasSize)
                return false;
            LaneRect box = tail.Rect;
            LanePoint last = PointsOf(edge)[3];
            bool ahead = run.Level ? head.X >= tail.X : head.Y >= tail.Y;
            double port = run.Level ? ahead ? box.Right : box.Left : ahead ? box.Bottom : box.Top, stub = port + (ahead ? Anchor : -Anchor);
            double end = run.Level ? run.B.X : run.B.Y, rail = run.At + shift;
            if (ahead ? end <= stub + Epsilon : end >= stub - Epsilon)
                return false;
            _candidate.Clear();
            _candidate.Append(run.Level ? [new(port, tail.Y), new(stub, tail.Y), new(stub, rail), new(end, rail), last]
                : [new(tail.X, port), new(tail.X, stub), new(rail, stub), new(rail, end), last]);
            Dedupe(_candidate);
            return true;
        }

        bool IsSafe(int edge) {
            if (!Runs(_candidate.Span(), _runs))
                return false;
            foreach (ref readonly LaneRun run in _runs.Span()) {
                if (HitsSolid(run.A, run.B, BoxRoom, _edges[edge].From, _edges[edge].To) || Hits(_labels, run.A, run.B, BoxRoom, _edges[edge].Label))
                    return false;
                ReadOnlySpan<IndexedRun> along = (run.Level ? _levels : _uprights).Span();
                int i = FirstAt(along, run.At - TrackShift - 1), first = i;
                for (; i < along.Length && along[i].At <= run.At + TrackShift + 1; i++) {
                    if (along[i].Edge != edge && Crowded(run, along[i].Run))
                        return false;
                }

                LaneWork.Spend(i - first);
            }
            return CrossingsWithOthers(_runs.Span(), edge, limit: 0) == 0;
        }
    }

    /// <summary>An edge's first or last run, from where it is drawn to leave the box: seen from the box's middle.</summary>
    private readonly record struct EndRun(int Edge, int Node, bool Start, bool Level, LanePoint At, LanePoint Inner) {
        internal double Line => Level ? At.Y : At.X;
        internal double Low => Level ? Math.Min(At.X, Inner.X) : Math.Min(At.Y, Inner.Y);
        internal double High => Level ? Math.Max(At.X, Inner.X) : Math.Max(At.Y, Inner.Y);
    }

    private readonly List<EndRun> _ends = [];

    /// <summary>
    /// <c>separateSharedRenderedTerminalLanes</c>: of two edges on one track at a box, or a level pair in and out of one face
    /// closer than 16 px, one end moves along the face; eight times at most.
    /// </summary>
    private void SeparateEnds() {
        const int MostRounds = 8;
        const double FaceRoom = 16;
        for (int round = 0; round < MostRounds; round++) {
            _ends.Clear();
            for (int e = 0; e < _edgeCount; e++) {
                Dedupe(_routes[e].Span(), _points);
                if (EndOf(e, true, _points) is { } first)
                    _ends.Add(first);
                if (EndOf(e, false, _points) is { } last)
                    _ends.Add(last);
            }
            bool moved = false;
            for (int i = 0; i < _ends.Count && !moved; i++) {
                LaneWork.Spend(_ends.Count - i);
                for (int j = i + 1; j < _ends.Count && !moved; j++) {
                    EndRun a = _ends[i], b = _ends[j];
                    if (a.Edge == b.Edge || a.Node != b.Node || a.Level != b.Level)
                        continue;
                    bool same = OnOne(a, b);
                    if (!same && !Close(a, b))
                        continue;
                    // A straight edge between boxes in line stays; else the one that arrives moves first.
                    bool straightA = IsStraight(a), straightB = IsStraight(b);
                    if (straightA != straightB ? straightA : a.Start && !b.Start)
                        (a, b) = (b, a);
                    moved = Move(a, !same) || Move(b, !same);
                }
            }
            if (!moved)
                return;
        }

        static double Along(in EndRun a, in EndRun b) {
            return Math.Max(0, Math.Min(a.High, b.High) - Math.Max(a.Low, b.Low));
        }

        static bool OnOne(in EndRun a, in EndRun b) {
            return a.Node == b.Node && a.Level == b.Level && Along(a, b) >= LeastShared && Math.Abs(a.Line - b.Line) < 0.5;
        }

        bool Close(in EndRun a, in EndRun b) {
            if (a.Node != b.Node || !a.Level || !b.Level || a.Start == b.Start)
                return false;
            LaneRect box = _nodes[a.Node].Rect;
            double shared = Along(a, b), face = box.Bottom - box.Top;
            return shared >= LeastShared && shared >= face && shared <= 2 * face && (Math.Abs(a.At.X - box.Left) < 1 || Math.Abs(a.At.X - box.Right) < 1)
                && Near(a.At.X, b.At.X, 1) && Math.Abs(a.Line - b.Line) < FaceRoom;
        }

        bool IsStraight(in EndRun end) {
            Dedupe(_routes[end.Edge].Span(), _points);
            if (_points.Count != 2)
                return false;
            ref readonly LaneNode tail = ref _nodes[_edges[end.Edge].From];
            ref readonly LaneNode head = ref _nodes[_edges[end.Edge].To];
            return (Near(_points[0].Y, _points[1].Y) && Math.Abs(tail.Y - head.Y) < 1 && Math.Abs(tail.X - head.X) > 1)
                || (Near(_points[0].X, _points[1].X) && Math.Abs(tail.X - head.X) < 1 && Math.Abs(tail.Y - head.Y) > 1);
        }

        bool Move(in EndRun end, bool close) {
            Dedupe(_routes[end.Edge].Span(), _points);
            foreach (double shift in s_shifts) {
                if (!Shift(end, shift) || EndOf(end.Edge, end.Start, _best) is not { } next || Blocked(end.Edge, next, close))
                    continue;
                SetRoute(end.Edge, _candidate);
                return true;
            }
            return false;
        }

        bool Blocked(int edge, in EndRun next, bool close) {
            LaneWork.Spend(_ends.Count);
            foreach (ref readonly EndRun other in _ends.Span()) {
                if (other.Edge != edge && (OnOne(next, other) || (close && Close(next, other))))
                    return true;
            }

            return false;
        }

        // The route with the end moved along its face, into `_candidate`, and without repeated points into `_best`.
        bool Shift(in EndRun end, double shift) {
            LaneRect box = _nodes[end.Node].Rect;
            LanePoint at = end.Level ? end.At with { Y = end.At.Y + shift } : end.At with { X = end.At.X + shift };
            LanePoint inner = end.Level ? end.Inner with { Y = end.Inner.Y + shift } : end.Inner with { X = end.Inner.X + shift };
            bool stays = Math.Abs(end.At.Y - box.Top) < 1 || Math.Abs(end.At.Y - box.Bottom) < 1 ? Near(at.Y, end.At.Y) && at.X >= box.Left + 1 && at.X <= box.Right - 1
                : (Math.Abs(end.At.X - box.Left) < 1 || Math.Abs(end.At.X - box.Right) < 1) && Near(at.X, end.At.X) && at.Y >= box.Top + 1 && at.Y <= box.Bottom - 1;
            if (!stays)
                return false;
            _candidate.Clear();
            _candidate.AddRange(_points.Span());
            if (!end.Start)
                _candidate.Reverse();
            _candidate.RemoveRange(0, SamePoint(_candidate[1], end.Inner) ? 2 : 1);
            if (_candidate.Count > 0 && !Near(_candidate[0].X, inner.X) && !Near(_candidate[0].Y, inner.Y))
                return false;
            CollectionExtensions.InsertRange(_candidate, 0, [at, inner]);
            if (!end.Start)
                _candidate.Reverse();
            Dedupe(_candidate.Span(), _best);
            return true;
        }

        EndRun? EndOf(int edge, bool start, List<LanePoint> points) {
            int node = start ? _edges[edge].From : _edges[edge].To;
            if (points.Count < 2 || !_nodes[node].HasSize)
                return null;
            LanePoint end = start ? points[0] : points[^1], next = start ? points[1] : points[^2], at = Boundary(_nodes[node], end);
            LanePoint inner = Near(next.X, at.X) || Near(next.Y, at.Y) ? next : end;
            return Near(at.X, inner.X) ? new(edge, node, start, false, at, inner) : Near(at.Y, inner.Y) ? new(edge, node, start, true, at, inner) : null;
        }

        // Where the line from a box's middle to a point leaves the box.
        static LanePoint Boundary(in LaneNode node, LanePoint to) {
            double dx = to.X - node.X, dy = to.Y - node.Y, w = node.Width / 2, h = node.Height / 2;
            if (Math.Abs(dy) * w > Math.Abs(dx) * h) {
                h = dy < 0 ? -h : h;
                return new(node.X + (dy == 0 ? 0 : h * dx / dy), node.Y + h);
            }
            w = dx < 0 ? -w : w;
            return new(node.X + w, node.Y + (dx == 0 ? 0 : w * dy / dx));
        }
    }

    /// <summary>
    /// <c>collapseRedundantRectangularDoglegs</c>: a route that steps aside and back onto its line goes straight on, where that
    /// way is free; one at a time, eight times at most.
    /// </summary>
    private void DropDoglegs() {
        const int MostRounds = 8;
        NoteBoxes();
        for (int round = 0; round < MostRounds; round++) {
            bool dropped = false;
            for (int e = 0; e < _edgeCount && !dropped; e++) {
                Dedupe(_routes[e].Span(), _points);
                for (int i = 0; i <= _points.Count - 5 && !dropped; i++) {
                    if (!Without(i) || !IsSafe(e))
                        continue;
                    SetRoute(e, _candidate);
                    dropped = true;
                }
            }
            if (!dropped)
                return;
        }

        bool Without(int i) {
            ReadOnlySpan<LanePoint> p = _points.Span()[i..];
            bool level = IsLevel(p[0], p[1]);
            int to = 0;
            if (Turns(p, 4, level) && (level ? Near(p[0].X, p[3].X) && Near(p[0].X, p[4].X) && Near(p[1].X, p[2].X) && (p[1].X - p[0].X) * (p[3].X - p[2].X) < 0
                : Near(p[0].Y, p[3].Y) && Near(p[0].Y, p[4].Y) && Near(p[1].Y, p[2].Y) && (p[1].Y - p[0].Y) * (p[3].Y - p[2].Y) < 0)) {
                to = 4;
            }
            else if (p.Length > 5 && Turns(p, 5, level) && (level ? Near(p[0].Y, p[4].Y) && Near(p[0].Y, p[5].Y) && Near(p[2].Y, p[3].Y) && (p[2].Y - p[1].Y) * (p[4].Y - p[3].Y) < 0
                : Near(p[0].X, p[4].X) && Near(p[0].X, p[5].X) && Near(p[2].X, p[3].X) && (p[2].X - p[1].X) * (p[4].X - p[3].X) < 0)) {
                to = 5;
            }

            if (to == 0)
                return false;
            _candidate.Clear();
            _candidate.AddRange(_points.Span());
            _candidate.RemoveRange(i + 1, to - 1);
            Dedupe(_candidate);
            return true;
        }

        // Runs level and upright by turns.
        static bool Turns(ReadOnlySpan<LanePoint> p, int runs, bool level) {
            for (int i = 0; i < runs; i++, level = !level) {
                if (!(level ? IsLevel(p[i], p[i + 1]) : IsUpright(p[i], p[i + 1])))
                    return false;
            }

            return true;
        }

        bool IsSafe(int edge) {
            if (!Runs(_candidate.Span(), _runs))
                return false;
            foreach (ref readonly LaneRun run in _runs.Span()) {
                if (HitsSolid(run.A, run.B, BoxRoom, _edges[edge].From, _edges[edge].To) || Hits(_labels, run.A, run.B, BoxRoom))
                    return false;
            }

            for (int e = 0; e < _edgeCount; e++) {
                if (e == edge)
                    continue;
                Dedupe(_routes[e].Span(), _scratch);
                Runs(_scratch.Span(), _otherRuns);
                LaneWork.Spend(1 + (_runs.Count * _otherRuns.Count));
                if (OnOneTrack(_runs.Span(), _otherRuns.Span()) || Crossings(_runs.Span(), _otherRuns.Span()) > 0)
                    return false;
            }
            return true;
        }
    }

    /// <summary>
    /// <c>liftRailsOffForeignEdgeLabels</c>: a run between two turns that goes over another edge's label moves to 6 px beside it,
    /// the nearer side first, where that is free and crosses no more; as often as there are such runs at most.
    /// </summary>
    private void LiftOffLabels() {
        NoteBoxes();
        if (_labels.Count == 0)
            return;
        Index();
        int rounds = 1;
        foreach (IndexedRoute route in _indexed)
            rounds += Math.Max(0, route.RunCount - 2);
        for (int round = 0; round < rounds; round++) {
            bool lifted = false;
            for (int e = 0; e < _edgeCount && !lifted; e++) {
                int count = _indexed[e].RunCount;
                if (count != _indexed[e].PointCount - 1)
                    continue;
                for (int i = 1; i < count - 1 && !lifted; i++) {
                    LaneRun run = RunsOf(e)[i];
                    if (Hugged(run, _edges[e].Label) is not { } label)
                        continue;
                    double low = (run.Level ? label.Top : label.Left) - TouchDistance, high = (run.Level ? label.Bottom : label.Right) + TouchDistance;
                    if (Math.Abs(high - run.At) < Math.Abs(low - run.At))
                        (low, high) = (high, low);
                    lifted = Move(e, run, low) || Move(e, run, high);
                }
            }
            if (!lifted)
                return;
            Index();
        }

        LaneRect? Hugged(in LaneRun run, int own) {
            LaneWork.Spend(_labels.Count);
            foreach ((int node, LaneRect box) in _labels) {
                if (node != own && (run.Level ? Overlap(run.Low, run.High, box.Left, box.Right) >= LeastShared && run.At >= box.Top - BoxRoom && run.At <= box.Bottom + BoxRoom
                    : Overlap(run.Low, run.High, box.Top, box.Bottom) >= LeastShared && run.At >= box.Left - BoxRoom && run.At <= box.Right + BoxRoom)) {
                    return box;
                }
            }

            return null;
        }

        bool Move(int e, in LaneRun run, double to) {
            ReadOnlySpan<LanePoint> points = PointsOf(e);
            _candidate.Clear();
            _candidate.AddRange(points);
            for (int i = run.Index; i <= run.Index + 1; i++)
                _candidate[i] = run.Level ? _candidate[i] with { Y = to } : _candidate[i] with { X = to };
            Dedupe(_candidate);
            Simplify(_candidate);
            if (!Runs(_candidate.Span(), _runs) || Step(points[0], points[1]) != Step(_candidate[0], _candidate[1]) || Step(points[^2], points[^1]) != Step(_candidate[^2], _candidate[^1]))
                return false;
            for (int i = 0; i < _runs.Count; i++) {
                LaneRun moved = _runs[i];
                if (HitsSolid(moved.A, moved.B, BoxRoom, i == 0 ? _edges[e].From : -1, i == _runs.Count - 1 ? _edges[e].To : -1)
                    || Hits(_labels, moved.A, moved.B, BoxRoom, _edges[e].Label) || OnOtherTrack(moved, e)) {
                    return false;
                }
            }
            if (CrossingsWithOthers(_runs.Span(), e) > _indexed[e].Crossings)
                return false;
            SetRoute(e, _candidate);
            return true;
        }

        static (int, int) Step(LanePoint a, LanePoint b) {
            return (Sign(b.X - a.X), Sign(b.Y - a.Y));
        }

        static int Sign(double d) {
            return Math.Abs(d) < Epsilon ? 0 : Math.Sign(d);
        }
    }

    /// <summary>
    /// <c>liftTopLaneTitleBandsAboveRails</c> and <c>shiftLeftLaneTitleBandsLeftOfRails</c>: where a route runs along a lane's
    /// title band, the bands of all lanes move out of its way, and the lanes grow with them.
    /// </summary>
    private void ClearTitles(bool sideways) {
        const double TitleRoom = 4;
        double by = 0;
        Index();
        for (int i = 0; i < _nodeCount; i++) {
            if (Band(i) is not { } band)
                continue;
            LaneWork.Spend(_allRuns.Count);
            foreach (ref readonly LaneRun run in _allRuns.Span()) {
                if (run.Level ? run.At >= band.Top - Epsilon && run.At <= band.Bottom + Epsilon && Overlap(run.Low, run.High, band.Left, band.Right) >= LeastShared
                    : sideways && run.At >= band.Left - Epsilon && run.At <= band.Right + Epsilon && Overlap(run.Low, run.High, band.Top, band.Bottom) >= LeastShared) {
                    by = Math.Max(by, sideways ? band.Right - (run.Level ? run.Low : run.At) + TitleRoom : band.Bottom - run.At + TitleRoom);
                }
            }
        }
        if (by <= Epsilon)
            return;
        for (int i = 0; i < _nodeCount; i++) {
            if (Band(i) is not { } band)
                continue;
            ref LaneNode lane = ref _nodes[i];
            if (sideways)
                (lane.X, lane.Width, lane.Title) = (lane.X - (by / 2), lane.Width + by, band with { Left = band.Left - by, Right = band.Right - by });
            else
                (lane.Y, lane.Height, lane.Title) = (lane.Y - (by / 2), lane.Height + by, band with { Top = band.Top - by, Bottom = band.Bottom - by });
        }

        LaneRect? Band(int i) {
            ref readonly LaneNode lane = ref _nodes[i];
            if (!lane.Group || lane.Parent >= 0 || lane.Title is not { } band || !((sideways ? lane.Width : lane.Height) > 0))
                return null;
            double width = band.Right - band.Left, height = band.Bottom - band.Top;
            return width > 0 && height > 0 && (sideways ? height >= width : width >= height) ? band : null;
        }
    }
}
