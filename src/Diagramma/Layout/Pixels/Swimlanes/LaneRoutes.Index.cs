using static Diagramma.Layout.Pixels.Swimlanes.LaneGeometry;

namespace Diagramma.Layout.Pixels.Swimlanes;

// All routes at once, for the passes that weigh a change against the rest (crossingIndex.ts, `indexRoutes`).
internal sealed partial class LaneRoutes {
    /// <summary>A run of a route, with where it lies and reaches and its place in <see cref="_allRuns"/>.</summary>
    private readonly record struct IndexedRun(double At, double Low, double High, int Edge, int Place, LaneRun Run);

    private readonly List<LanePoint> _allPoints = [];
    private readonly List<LaneRun> _allRuns = [];
    /// <summary>Each edge's stretch of <see cref="_allPoints"/> and of <see cref="_allRuns"/>, its turns and its crossings.</summary>
    private readonly List<IndexedRoute> _indexed = [];
    /// <summary>The runs of each direction, by where they lie.</summary>
    private readonly List<IndexedRun> _levels = [], _uprights = [];
    private int _totalCrossings, _totalBends;

    private struct IndexedRoute {
        internal int FirstPoint, PointCount, FirstRun, RunCount, Bends, Crossings;
    }

    private ReadOnlySpan<LanePoint> PointsOf(int edge) => _allPoints.Span().Slice(_indexed[edge].FirstPoint, _indexed[edge].PointCount);
    private ReadOnlySpan<LaneRun> RunsOf(int edge) => _allRuns.Span().Slice(_indexed[edge].FirstRun, _indexed[edge].RunCount);

    /// <summary>Notes every route as it is now, without repeated points.</summary>
    private void Index() {
        _allPoints.Clear();
        _allRuns.Clear();
        _indexed.Clear();
        _levels.Clear();
        _uprights.Clear();
        (_totalCrossings, _totalBends) = (0, 0);
        for (int e = 0; e < _edgeCount; e++) {
            Dedupe(_routes[e].Span(), _scratch);
            Runs(_scratch.Span(), _otherRuns);
            var route = new IndexedRoute { FirstPoint = _allPoints.Count, PointCount = _scratch.Count, FirstRun = _allRuns.Count, RunCount = _otherRuns.Count, Bends = Bends(_scratch.Span()) };
            _allPoints.AddRange(_scratch.Span());
            foreach (ref readonly LaneRun run in _otherRuns.Span()) {
                (run.Level ? _levels : _uprights).Add(new(run.At, run.Low, run.High, e, _allRuns.Count, run));
                _allRuns.Add(run);
            }
            _totalBends += route.Bends;
            _indexed.Add(route);
        }
        _levels.Span().Sort(static (a, b) => a.At.CompareTo(b.At));
        _uprights.Span().Sort(static (a, b) => a.At.CompareTo(b.At));
        LaneWork.Spend(_allRuns.Count);
        _levelStabs.Note(_levels.Span());
        _uprightStabs.Note(_uprights.Span());
        for (int e = 0; e < _edgeCount; e++) {
            int crossings = CrossingsWithOthers(RunsOf(e), e);
            _indexed.Span()[e].Crossings = crossings;
            _totalCrossings += crossings;
        }
        _totalCrossings /= 2;
    }

    private static int FirstAt(ReadOnlySpan<IndexedRun> runs, double at) {
        int low = 0, high = runs.Length;
        while (low < high) {
            int middle = (low + high) >>> 1;
            if (runs[middle].At < at)
                low = middle + 1;
            else
                high = middle;
        }
        return low;
    }

    /// <summary>How often runs cross the noted routes, but for two edges' own; past <paramref name="limit"/> it stops counting.</summary>
    private int CrossingsWithOthers(ReadOnlySpan<LaneRun> runs, int except, int other = -1, int limit = int.MaxValue) {
        int count = 0;
        foreach (ref readonly LaneRun run in runs) {
            ReadOnlySpan<IndexedRun> across = (run.Level ? _uprights : _levels).Span();
            double low = run.Low + Epsilon, high = run.High - Epsilon, at = run.At;
            int i = FirstAt(across, low), first = i;
            // A run across most of a large drawing passes too many others to look at each.
            if (across.Length - first > Stabs.Block && across[first + Stabs.Block].At < high) {
                count += (run.Level ? _uprightStabs : _levelStabs).Count(low, high, at) - (except >= 0 ? OwnCrossings(run, except) : 0) - (other >= 0 ? OwnCrossings(run, other) : 0);
                if (count > limit)
                    return count;
                continue;
            }
            for (; i < across.Length && across[i].At < high; i++) {
                ref readonly IndexedRun crossed = ref across[i];
                if (at > crossed.Low + Epsilon && at < crossed.High - Epsilon && crossed.At > low && crossed.Edge != except && crossed.Edge != other)
                    count++;
            }
            LaneWork.Spend(1 + i - first);
            if (count > limit)
                return count;
        }
        return count;
    }

    private int OwnCrossings(in LaneRun run, int edge) {
        int count = 0;
        foreach (ref readonly LaneRun own in RunsOf(edge)) {
            if (Cross(run, own))
                count++;
        }

        return count;
    }

    private readonly Stabs _levelStabs = new(), _uprightStabs = new();

    /// <summary>
    /// Counts the runs of one direction a line across them passes, without looking at each: of every block of runs, by where
    /// they lie, and of every pair of blocks, pair of pairs and so on, it holds where they begin and where they end, sorted. A
    /// run is passed when it begins before the line and does not end before it. Built when first asked.
    /// </summary>
    private sealed class Stabs {
        /// <summary>The runs of a block, and the fewest worth counting this way.</summary>
        internal const int Block = 32;
        private readonly List<double> _at = [], _from = [], _to = [];
        private readonly List<int> _tiers = [];
        private int _count;
        private bool _built;

        internal void Note(ReadOnlySpan<IndexedRun> runs) {
            _at.Clear();
            _from.Clear();
            _to.Clear();
            _built = false;
            foreach (ref readonly IndexedRun run in runs) {
                double from = run.Low + Epsilon, to = run.High - Epsilon;
                if (from >= to)
                    continue;
                _at.Add(run.At);
                _from.Add(from);
                _to.Add(to);
            }
            _count = _at.Count;
        }

        private void Build() {
            _built = true;
            _tiers.Clear();
            for (int size = Block; size <= _count; size *= 2) {
                int start = _from.Count;
                _tiers.Add(start);
                _from.AddRange(_from.Span()[.._count]);
                _to.AddRange(_to.Span()[.._count]);
                for (int i = 0; i < _count; i += size) {
                    _from.Span().Slice(start + i, Math.Min(size, _count - i)).Sort();
                    _to.Span().Slice(start + i, Math.Min(size, _count - i)).Sort();
                }
                LaneWork.Spend(_count * 8L);
            }
        }

        /// <summary>How many runs that lie between two places a line at <paramref name="line"/> passes.</summary>
        internal int Count(double after, double before, double line) {
            if (!_built)
                Build();
            int first = Below(_at.Span()[.._count], after, true), last = Below(_at.Span()[.._count], before, false), count = 0, steps = 1;
            for (int i = first; i < last; steps++) {
                int tier = -1;
                if (i % Block == 0) {
                    while (tier + 1 < _tiers.Count && i % (Block << (tier + 1)) == 0 && i + (Block << (tier + 1)) <= last)
                        tier++;
                }

                if (tier < 0) {
                    if (_from[i] < line && line < _to[i])
                        count++;
                    i++;
                    continue;
                }
                int size = Block << tier;
                count += Below(_from.Span().Slice(_tiers[tier] + i, size), line, false) - Below(_to.Span().Slice(_tiers[tier] + i, size), line, true);
                i += size;
            }
            LaneWork.Spend(steps);
            return count;
        }

        private static int Below(ReadOnlySpan<double> sorted, double limit, bool orAt) {
            int low = 0, high = sorted.Length;
            while (low < high) {
                int middle = (low + high) >>> 1;
                if (sorted[middle] < limit || (orAt && sorted[middle] == limit))
                    low = middle + 1;
                else
                    high = middle;
            }
            return low;
        }
    }

    /// <summary>Whether a run lies on one of another edge's (within half a pixel, 8 px or more), but for two edges'.</summary>
    private bool OnOtherTrack(in LaneRun run, int except, int other = -1) {
        ReadOnlySpan<IndexedRun> along = (run.Level ? _levels : _uprights).Span();
        int i = FirstAt(along, run.At - 1), first = i;
        for (; i < along.Length && along[i].At <= run.At + 1; i++) {
            if (along[i].Edge != except && along[i].Edge != other && Shared(run, along[i].Run, 0.5) >= LeastShared)
                break;
        }

        LaneWork.Spend(1 + i - first);
        return i < along.Length && along[i].At <= run.At + 1;
    }

    private static bool OnOneTrack(ReadOnlySpan<LaneRun> first, ReadOnlySpan<LaneRun> second) {
        foreach (ref readonly LaneRun a in first) {
            foreach (ref readonly LaneRun b in second) {
                if (Shared(a, b, 0.5) >= LeastShared)
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// <c>swapDestinationTerminalTailsToReduceCrossings</c>: two edges into one box change places there where that crosses less;
    /// the pair that saves most first, four times at most.
    /// </summary>
    private void SwapTails() {
        const int MostRounds = 4;
        NoteBoxes();
        List<LanePoint> first = _candidate, second = _points;
        for (int round = 0; round < MostRounds; round++) {
            Index();
            if (_totalCrossings == 0)
                return;
            int least = _totalCrossings, bends = _totalBends, bestFirst = -1, bestSecond = -1;
            for (int start = 0; start < _edgeCount; start++) {
                // The boxes in the order of their first edge.
                if (_indexed[start].PointCount < 4 || !StartsBox(start))
                    continue;
                int box = _edges[start].To;
                for (int i = start; i < _edgeCount; i++) {
                    if (_edges[i].To != box || _indexed[i].PointCount < 4)
                        continue;
                    LaneWork.Spend(_edgeCount - i);
                    for (int j = i + 1; j < _edgeCount; j++) {
                        if (_edges[j].To != box || _indexed[j].PointCount < 4 || !WithTail(i, j, first) || !WithTail(j, i, second))
                            continue;
                        Runs(first.Span(), _runs);
                        Runs(second.Span(), _bestRuns);
                        if (HitsBox(i, _runs) || HitsBox(j, _bestRuns) || OnOneTrack(_runs.Span(), _bestRuns.Span()) || OnTrack(_runs, i, j) || OnTrack(_bestRuns, i, j))
                            continue;
                        int crossings = _totalCrossings - (_indexed[i].Crossings + _indexed[j].Crossings) + Crossings(RunsOf(i), RunsOf(j))
                            + CrossingsWithOthers(_runs.Span(), i, j) + CrossingsWithOthers(_bestRuns.Span(), i, j) + Crossings(_runs.Span(), _bestRuns.Span());
                        int turns = _totalBends - _indexed[i].Bends - _indexed[j].Bends + Bends(first.Span()) + Bends(second.Span());
                        if (crossings >= _totalCrossings || crossings > least || (crossings == least && turns >= bends))
                            continue;
                        (least, bends, bestFirst, bestSecond) = (crossings, turns, i, j);
                    }
                }
            }
            if (bestFirst < 0)
                return;
            WithTail(bestFirst, bestSecond, first);
            WithTail(bestSecond, bestFirst, second);
            SetRoute(bestFirst, first);
            SetRoute(bestSecond, second);
        }

        bool StartsBox(int edge) {
            for (int e = 0; e < edge; e++) {
                if (_edges[e].To == _edges[edge].To && _indexed[e].PointCount >= 4)
                    return false;
            }

            return true;
        }

        // An edge's start and first turn, then the other edge's last run.
        bool WithTail(int edge, int other, List<LanePoint> into) {
            ReadOnlySpan<LanePoint> own = PointsOf(edge), tail = PointsOf(other)[^2..];
            into.Clear();
            bool level = IsLevel(own[0], own[1]);
            if ((!level && !IsUpright(own[0], own[1])) || (!IsLevel(tail[0], tail[1]) && !IsUpright(tail[0], tail[1])))
                return false;
            into.Append([own[0], own[1], level ? new(own[1].X, tail[0].Y) : new(tail[0].X, own[1].Y), tail[0], tail[1]]);
            Dedupe(into);
            Simplify(into);
            return Runs(into.Span(), _otherRuns);
        }

        bool HitsBox(int edge, List<LaneRun> runs) {
            for (int i = 0; i < runs.Count; i++) {
                if (HitsSolid(runs[i].A, runs[i].B, BoxRoom, _edges[edge].From, _edges[edge].To)
                    || (i < runs.Count - 1 && IsSolid(_edges[edge].To) && _nodes[_edges[edge].To].Rect.Meets(runs[i].A, runs[i].B, BoxRoom))) {
                    return true;
                }
            }
            return false;
        }

        bool OnTrack(List<LaneRun> runs, int edge, int other) {
            foreach (ref readonly LaneRun run in runs.Span()) {
                if (OnOtherTrack(run, edge, other))
                    return true;
            }

            return false;
        }
    }

    /// <summary>
    /// <c>shortcutRedundantOrthogonalJogs</c>: a run out and back becomes one corner, where the route then turns less, or as
    /// often and is shorter, and crosses nothing more; the best such change in all routes first, eight times at most.
    /// </summary>
    private void CutJogs() {
        const int MostRounds = 8;
        NoteBoxes();
        for (int round = 0; round < MostRounds; round++) {
            Index();
            int bestEdge = -1, bestCrossings = _totalCrossings, bestBends = int.MaxValue;
            double bestLength = double.PositiveInfinity;
            for (int e = 0; e < _edgeCount; e++) {
                int count = _indexed[e].PointCount;
                double length = RunLength(RunsOf(e));
                for (int at = 0; at <= count - 4; at++) {
                    ReadOnlySpan<LanePoint> points = PointsOf(e);
                    (LanePoint a, LanePoint b, LanePoint c, LanePoint d) = (points[at], points[at + 1], points[at + 2], points[at + 3]);
                    bool level = IsLevel(a, b) && IsUpright(b, c) && IsLevel(c, d);
                    if ((!level && !(IsUpright(a, b) && IsLevel(b, c) && IsUpright(c, d)))
                        || (level ? Math.Sign(b.X - a.X) == Math.Sign(d.X - c.X) : Math.Sign(b.Y - a.Y) == Math.Sign(d.Y - c.Y))) {
                        continue;
                    }

                    bool inLine = Near(a.X, d.X) || Near(a.Y, d.Y);
                    for (int corner = 0; corner < (inLine ? 1 : 2); corner++) {
                        _candidate.Clear();
                        _candidate.AddRange(points[..(at + 1)]);
                        if (!inLine)
                            _candidate.Add(corner == 0 ? new(a.X, d.Y) : new(d.X, a.Y));
                        _candidate.AddRange(points[(at + 3)..]);
                        Dedupe(_candidate);
                        Simplify(_candidate);
                        if (!Runs(_candidate.Span(), _runs) || !Passes(_candidate, d))
                            continue;
                        int bends = Bends(_candidate.Span());
                        double run = RunLength(_runs.Span());
                        if ((bends >= _indexed[e].Bends && (bends != _indexed[e].Bends || run >= length - Epsilon)) || !IsSafe(e))
                            continue;
                        int crossings = _totalCrossings - _indexed[e].Crossings + CrossingsWithOthers(_runs.Span(), e);
                        if (crossings > _totalCrossings || crossings > bestCrossings
                            || (crossings == bestCrossings && (bends > bestBends || (bends == bestBends && run >= bestLength)))) {
                            continue;
                        }

                        (bestEdge, bestCrossings, bestBends, bestLength) = (e, crossings, bends, run);
                        _best.Clear();
                        _best.AddRange(_candidate.Span());
                    }
                }
            }
            if (bestEdge < 0)
                return;
            SetRoute(bestEdge, _best);
        }

        static bool Passes(List<LanePoint> points, LanePoint at) {
            foreach (LanePoint point in points) {
                if (SamePoint(point, at))
                    return true;
            }

            return false;
        }

        static double RunLength(ReadOnlySpan<LaneRun> runs) {
            double length = 0;
            foreach (ref readonly LaneRun run in runs)
                length += Length(run.A.X - run.B.X, run.A.Y - run.B.Y);
            return length;
        }

        bool IsSafe(int e) {
            LaneEdge edge = _edges[e];
            foreach (int end in (ReadOnlySpan<int>)[edge.From, edge.To]) {
                if (_nodes[end].HasSize && !Enters(RunsOf(e), _nodes[end].Rect) && Enters(_runs.Span(), _nodes[end].Rect))
                    return false;
            }

            foreach (ref readonly LaneRun run in _runs.Span()) {
                if (HitsSolid(run.A, run.B, BoxRoom, edge.From, edge.To) || Hits(_labels, run.A, run.B, BoxRoom) || OnOtherTrack(run, e)
                    || ((OnBorder(run, edge.From) || OnBorder(run, edge.To)) && !WasThere(run, e))) {
                    return false;
                }
            }
            return true;
        }

        static bool Enters(ReadOnlySpan<LaneRun> runs, in LaneRect box) {
            foreach (ref readonly LaneRun run in runs) {
                if (box.Meets(run.A, run.B, -BoxRoom))
                    return true;
            }

            return false;
        }

        bool OnBorder(in LaneRun run, int node) {
            if (!_nodes[node].HasSize)
                return false;
            LaneRect box = _nodes[node].Rect;
            return run.Level ? (Math.Abs(run.At - box.Top) < 1 || Math.Abs(run.At - box.Bottom) < 1) && Overlap(run.Low, run.High, box.Left, box.Right) >= LeastShared
                : (Math.Abs(run.At - box.Left) < 1 || Math.Abs(run.At - box.Right) < 1) && Overlap(run.Low, run.High, box.Top, box.Bottom) >= LeastShared;
        }

        bool WasThere(in LaneRun run, int e) {
            foreach (ref readonly LaneRun now in RunsOf(e)) {
                if (now.Level == run.Level && Near(now.At, run.At) && run.Low >= now.Low - Epsilon && run.High <= now.High + Epsilon)
                    return true;
            }

            return false;
        }
    }
}
