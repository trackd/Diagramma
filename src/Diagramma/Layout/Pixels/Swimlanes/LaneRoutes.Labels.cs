using static Diagramma.Layout.Pixels.Swimlanes.LaneGeometry;

namespace Diagramma.Layout.Pixels.Swimlanes;

// Where the labels go on the routes (core/src/layout/swimlane/direction/labelAnchoring.ts).
internal sealed partial class LaneRoutes {
    /// <summary>A label's room to boxes and other routes, to the lane it is moved into, to its edge's ends and to its turns.</summary>
    private const double LabelRoom = 3, LabelLaneRoom = 1, LabelEndRoom = 12;
    private static readonly double s_labelTurnRoom = 5 * Math.Sqrt(2);
    /// <summary>How far along a run a label is tried, the best place first.</summary>
    private static readonly double[] s_along = [0.5, 0.25, 0.75, 0.05, 0.95, 0.15, 0.85, 0.1, 0.9], s_alongClear = [0.5, 0.25, 0.75, 0.1, 0.9];

    private readonly List<(int Lane, LaneRect Rect)> _lanes = [];
    private readonly List<LaneRect> _placed = [];
    private readonly List<LabelRun> _labelRuns = [], _ranked = [];
    /// <summary>The runs of all routes as the labels are placed, upright and level ones by where they lie, and those that are neither.</summary>
    private readonly List<LabelWall> _upright = [], _level = [], _skew = [];

    private readonly record struct LabelWall(double At, LanePoint A, LanePoint B, int Edge);

    /// <summary>A run a label may sit on, from point <see cref="Index"/> of the route.</summary>
    private readonly record struct LabelRun(int Index, double Length, bool Level);

    /// <summary>
    /// <c>anchorLabelsToPolyline</c>: every label goes on its route, on a run between two turns along the label where there is
    /// one, off the boxes, the other routes, the labels placed before it, and its own arrowheads and turns, inside a lane.
    /// Where nothing is free it keeps less and less of that, and last stays where it was. Out of steps, one that is on its route
    /// stays there, and any other goes to the middle of its best run.
    /// </summary>
    private void PlaceLabels() {
        NoteBoxes();
        NoteWalls();
        _lanes.Clear();
        _placed.Clear();
        for (int i = 0; i < _nodeCount; i++) {
            if (_nodes[i].Group && _nodes[i].Parent < 0 && _nodes[i].HasSize)
                _lanes.Add((i, _nodes[i].Rect));
        }

        for (int e = 0; e < _edgeCount; e++) {
            int label = _edges[e].Label;
            if (label < 0 || !_nodes[label].HasSize)
                continue;
            WithoutJoins(_routes[e].Span(), _points);
            if (_points.Count < 2)
                continue;
            double width = _nodes[label].Width, height = _nodes[label].Height;
            _labelRuns.Clear();
            for (int i = 0; i < _points.Count - 1; i++) {
                double dx = Math.Abs(_points[i].X - _points[i + 1].X), dy = Math.Abs(_points[i].Y - _points[i + 1].Y);
                if ((dx < Epsilon) != (dy < Epsilon))
                    _labelRuns.Add(new(i, dx + dy, dx >= Epsilon));
            }
            if (_labelRuns.Count == 0)
                continue;
            if (LaneWork.IsDrained) {
                if (!RunsThrough(_points.Span(), _nodes[label].Rect)) {
                    LabelRun longest = _labelRuns[0];
                    foreach (LabelRun run in _labelRuns) {
                        if (run.Length > longest.Length)
                            longest = run;
                    }

                    LanePoint a = _points[longest.Index], b = _points[longest.Index + 1];
                    (_nodes[label].X, _nodes[label].Y) = ((a.X + b.X) / 2, (a.Y + b.Y) / 2);
                }
            }
            else if (Choose(e, width, height) is (int lane, LanePoint at)) {
                (_nodes[label].X, _nodes[label].Y, _nodes[label].Parent) = (at.X, at.Y, lane);
            }

            _placed.Add(_nodes[label].Rect);
        }
    }

    /// <summary>The route without the points it goes straight on through.</summary>
    private void WithoutJoins(ReadOnlySpan<LanePoint> route, List<LanePoint> into) {
        Dedupe(route, _scratch);
        into.Clear();
        for (int i = 0; i < _scratch.Count; i++) {
            if (i > 0 && i < _scratch.Count - 1) {
                LanePoint a = _scratch[i - 1], b = _scratch[i], c = _scratch[i + 1];
                double x1 = b.X - a.X, y1 = b.Y - a.Y, x2 = c.X - b.X, y2 = c.Y - b.Y;
                if ((x1 * x2) + (y1 * y2) > 0 && Math.Abs((x1 * y2) - (y1 * x2)) < Epsilon * Length(c.X - a.X, c.Y - a.Y))
                    continue;
            }
            into.Add(_scratch[i]);
        }
    }

    private (int Lane, LanePoint At)? Choose(int edge, double width, double height) {
        LabelRun first = _labelRuns[0], last = _labelRuns[^1];
        Span<double> clear = stackalloc double[5];
        Span<double> loose = stackalloc double[4];
        // The runs between two turns, then all of them.
        for (int pool = _labelRuns.Count >= 3 ? 0 : 1; pool < 2; pool++) {
            Rank(pool == 0 ? _labelRuns.Span()[1..^1] : _labelRuns.Span());
            foreach (LabelRun run in _ranked) {
                foreach (double t in s_along) {
                    if (Try(run, t, true, true, true) is { } place)
                        return place;
                }

                int count = ClearRange(run, Half(run) + LabelEndRoom, s_alongClear, clear);
                foreach (double t in clear[..count]) {
                    if (Try(run, t, true, true, true) is { } place)
                        return place;
                }
            }
        }
        Rank(_labelRuns.Span());
        for (int step = 0; step < 4; step++) {
            foreach (LabelRun run in _ranked) {
                loose[0] = double.NaN;
                int count = 1 + (step == 3 ? ClearRange(run, 0, [0.5, 0, 1], loose[1..]) : 0);
                foreach (double t in loose[..count]) {
                    if (Try(run, t, step == 0, step != 2, false) is { } place)
                        return place;
                }
            }
        }
        return null;

        double Half(LabelRun run) {
            return run.Level ? width / 2 : height / 2;
        }

        // Along the label's long side first, then those it fits on, then the longer.
        void Rank(ReadOnlySpan<LabelRun> pool) {
            _ranked.Clear();
            foreach (LabelRun run in pool) {
                int at = _ranked.Count;
                while (at > 0 && Better(run, _ranked[at - 1]))
                    at--;
                _ranked.Insert(at, run);
            }
        }

        bool Better(LabelRun a, LabelRun b) {
            bool level = width >= height;
            if (a.Level != b.Level)
                return a.Level == level;
            bool fitsA = a.Length >= (a.Level ? width : height) + 2, fitsB = b.Length >= (b.Level ? width : height) + 2;
            return fitsA != fitsB ? fitsA : a.Length > b.Length;
        }

        // The places along a run that keep the room to its ends and turns.
        int ClearRange(LabelRun run, double endRoom, ReadOnlySpan<double> fractions, Span<double> into) {
            double turnRoom = Half(run) + s_labelTurnRoom;
            double low = (run == first ? endRoom : turnRoom) / run.Length, high = 1 - ((run == last ? endRoom : turnRoom) / run.Length);
            if (low > high + Epsilon)
                return 0;
            if (high - low <= Epsilon) {
                into[0] = (low + high) / 2;
                return 1;
            }
            for (int i = 0; i < fractions.Length; i++)
                into[i] = low + ((high - low) * fractions[i]);
            return fractions.Length;
        }

        // `t` along a run, NaN for its middle; `strict` in the order of the first tries, which look at the arrowheads later.
        (int, LanePoint)? Try(LabelRun run, double t, bool clearEnds, bool clearRoutes, bool strict) {
            LanePoint a = _points[run.Index], b = _points[run.Index + 1];
            LanePoint at = double.IsNaN(t) ? new((a.X + b.X) / 2, (a.Y + b.Y) / 2) : new(a.X + ((b.X - a.X) * t), a.Y + ((b.Y - a.Y) * t));
            if (InLane(at, width, height) is not (int lane, LanePoint placed))
                return null;
            double half = Half(run);
            if ((clearEnds && ((run == first && Along(run, placed, a) + Epsilon < half + LabelEndRoom) || (run == last && Along(run, placed, b) + Epsilon < half + LabelEndRoom)))
                || (run != first && Along(run, placed, a) + Epsilon < half + s_labelTurnRoom) || (run != last && Along(run, placed, b) + Epsilon < half + s_labelTurnRoom)) {
                return null;
            }

            var rect = LaneRect.Around(placed.X, placed.Y, width, height);
            if (OnArrowhead(rect, true) || OnArrowhead(rect, false))
                return null;
            LaneWork.Spend(_placed.Count + _solid.Count);
            foreach (LaneRect other in _placed) {
                if (rect.Overlaps(other))
                    return null;
            }

            LaneRect room = rect.Grown(LabelRoom);
            foreach ((_, LaneRect solid) in _solid) {
                if (room.Overlaps(solid))
                    return null;
            }

            return clearRoutes && OnOtherRoute(edge, room) ? null : (lane, placed);
        }

        static double Along(LabelRun run, LanePoint at, LanePoint end) {
            return run.Level ? Math.Abs(at.X - end.X) : Math.Abs(at.Y - end.Y);
        }
    }

    private static bool RunsThrough(ReadOnlySpan<LanePoint> route, in LaneRect rect) {
        for (int i = 1; i < route.Length; i++) {
            if (rect.Meets(route[i - 1], route[i]))
                return true;
        }

        return false;
    }

    private void NoteWalls() {
        _upright.Clear();
        _level.Clear();
        _skew.Clear();
        for (int e = 0; e < _edgeCount; e++) {
            ReadOnlySpan<LanePoint> route = _routes[e].Span();
            for (int i = 1; i < route.Length; i++) {
                (LanePoint a, LanePoint b) = (route[i - 1], route[i]);
                if (a.X == b.X)
                    _upright.Add(new(a.X, a, b, e));
                else if (a.Y == b.Y)
                    _level.Add(new(a.Y, a, b, e));
                else
                    _skew.Add(new(0, a, b, e));
            }
        }
        _upright.Span().Sort(static (a, b) => a.At.CompareTo(b.At));
        _level.Span().Sort(static (a, b) => a.At.CompareTo(b.At));
        LaneWork.Spend(_upright.Count + _level.Count + _skew.Count);
    }

    private bool OnOtherRoute(int edge, in LaneRect room) =>
        Meets(_upright.Span(), room.Left, room.Right, edge, room) || Meets(_level.Span(), room.Top, room.Bottom, edge, room) || Meets(_skew.Span(), 0, 0, edge, room);

    // Whether a run of another edge that lies from one place to another meets a label's room.
    private static bool Meets(ReadOnlySpan<LabelWall> walls, double from, double to, int edge, in LaneRect room) {
        (int low, int high) = (0, walls.Length);
        while (low < high) {
            int middle = (low + high) >>> 1;
            if (walls[middle].At < from - Epsilon)
                low = middle + 1;
            else
                high = middle;
        }
        int at = low;
        while (at < walls.Length && walls[at].At <= to + Epsilon && !(walls[at].Edge != edge && room.Meets(walls[at].A, walls[at].B)))
            at++;
        LaneWork.Spend(1 + at - low);
        return at < walls.Length && walls[at].At <= to + Epsilon;
    }

    /// <summary>The lane a label at a point stands in, moved into it where it sticks out by less than half of itself.</summary>
    private (int Lane, LanePoint At)? InLane(LanePoint at, double width, double height) {
        var rect = LaneRect.Around(at.X, at.Y, width, height);
        foreach ((int lane, LaneRect lanes) in _lanes) {
            if (lanes.Holds(rect))
                return (lane, at);
        }

        foreach ((int lane, LaneRect lanes) in _lanes) {
            if (!Within(at, lanes))
                continue;
            double left = lanes.Left + (width / 2) + LabelLaneRoom, right = lanes.Right - (width / 2) - LabelLaneRoom;
            double top = lanes.Top + (height / 2) + LabelLaneRoom, bottom = lanes.Bottom - (height / 2) - LabelLaneRoom;
            if (left > right || top > bottom)
                return null;
            LanePoint moved = new(Math.Min(right, Math.Max(left, at.X)), Math.Min(bottom, Math.Max(top, at.Y)));
            return Within(at, LaneRect.Around(moved.X, moved.Y, width, height)) ? (lane, moved) : null;
        }
        return null;

        static bool Within(LanePoint p, in LaneRect r) {
            return p.X >= r.Left - Epsilon && p.X <= r.Right + Epsilon && p.Y >= r.Top - Epsilon && p.Y <= r.Bottom + Epsilon;
        }
    }

    /// <summary>Whether a label covers its edge's arrowhead: 10 px of the route from its end, 7 to either side.</summary>
    private bool OnArrowhead(in LaneRect rect, bool start) {
        const double Reach = 10, Half = 7;
        LanePoint tip = start ? _points[0] : _points[^1], inner = start ? _points[1] : _points[^2];
        double dx = inner.X - tip.X, dy = inner.Y - tip.Y;
        if (Math.Abs(dx) + Math.Abs(dy) < Epsilon)
            return false;
        LaneRect head;
        if (Math.Abs(dy) <= Epsilon) {
            double x = tip.X + (Math.Sign(dx) * Reach);
            head = new(Math.Min(tip.X, x), tip.Y - Half, Math.Max(tip.X, x), tip.Y + Half);
        }
        else if (Math.Abs(dx) <= Epsilon) {
            double y = tip.Y + (Math.Sign(dy) * Reach);
            head = new(tip.X - Half, Math.Min(tip.Y, y), tip.X + Half, Math.Max(tip.Y, y));
        }
        else {
            head = new(Math.Min(tip.X, inner.X), Math.Min(tip.Y, inner.Y), Math.Max(tip.X, inner.X), Math.Max(tip.Y, inner.Y));
        }
        return rect.Overlaps(head);
    }
}
