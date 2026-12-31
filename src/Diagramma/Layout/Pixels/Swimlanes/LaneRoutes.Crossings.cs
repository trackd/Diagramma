using static Diagramma.Layout.Pixels.Swimlanes.LaneGeometry;

namespace Diagramma.Layout.Pixels.Swimlanes;

// The routes that cross go another way (`resolveRenderedOrthogonalCrossings`, laneContainment.ts).
internal sealed partial class LaneRoutes {
    /// <summary>How many tracks are tried outside a box or the drawing, and how many ways each edge of a pair has at most.</summary>
    private const int Channels = 3, MostPaired = 48;
    /// <summary>The most points a way round has, and so one more than its runs.</summary>
    private const int MostWayPoints = 6;

    /// <summary>A way an edge could go: its points in <see cref="_wayPoints"/> and its turns.</summary>
    private readonly record struct Way(int First, int Count, int Bends);

    /// <summary>
    /// A way of one edge of a pair, with its runs in <see cref="_pairedRuns"/>. <see cref="Shares"/> is the one edge it shares a
    /// track with: -1 for none, -2 for several.
    /// </summary>
    private struct PairedWay {
        internal int Runs, Crossings, Bends, Shares, Left;
        internal double Length;
    }

    private readonly List<LanePoint> _wayPoints = [];
    private readonly List<Way> _ways = [];
    private readonly List<PairedWay> _paired = [];
    private readonly List<LaneRun> _pairedRuns = [];
    /// <summary>Each edge's stretch of <see cref="_paired"/>, -1 for one not looked at.</summary>
    private readonly List<(int First, int Count)> _pairedOf = [];
    private readonly List<int> _component = [], _stack = [], _componentOf = [], _group = [], _groupStarts = [];
    private readonly List<double> _lengths = [];
    /// <summary>The routes' turns, for finding those near a run: by x and by y.</summary>
    private readonly List<(double At, LanePoint Point, int Edge)> _turnsByX = [], _turnsByY = [];
    private List<LanePoint>[] _before = [];

    /// <summary>
    /// What is known of the runs of one edge's ways: how often each crosses the other routes and whether a box is in its way.
    /// The hundreds of ways of an edge are made of a few dozen runs. A run that finds its place taken is counted afresh.
    /// </summary>
    private readonly RunCost[] _costs = new RunCost[1024];
    private int _costsOf;

    private struct RunCost {
        internal double At, Low, High;
        internal int Stamp, Crossings;
        internal bool Level, Hits;
    }

    /// <summary>A place in a table of a power of two. Coordinates have few digits and so end in zeros, times anything: only the upper bits tell them apart.</summary>
    private static int PlaceOf(ulong key, int places) => (int)(unchecked((key ^ (key >> 32)) * 0x9E3779B97F4A7C15) >> 40) & (places - 1);

    /// <summary>Forgets what is known of runs: another edge is looked at, or the routes have changed.</summary>
    private void ForgetRuns() => _costsOf++;

    private ref readonly RunCost CostOf(int edge, ReadOnlySpan<LaneRun> run) {
        double at = run[0].At, low = run[0].Low, high = run[0].High;
        bool level = run[0].Level;
        ulong key = KeyOf(run[0]);
        ref RunCost cost = ref _costs[PlaceOf(key, _costs.Length)];
        if (cost.Stamp != _costsOf || cost.At != at || cost.Low != low || cost.High != high || cost.Level != level) {
            ref readonly SharedCost all = ref SharedCostOf(run, key);
            cost = new() { At = at, Low = low, High = high, Level = level, Stamp = _costsOf, Crossings = all.Crossings - OwnCrossings(run[0], edge), Hits = IsBlocked(all, run[0], edge) };
        }
        return ref cost;
    }

    private static ulong KeyOf(in LaneRun run) => unchecked((BitConverter.DoubleToUInt64Bits(run.At) * 0x9E3779B97F4A7C15) ^ (BitConverter.DoubleToUInt64Bits(run.Low) * 0xC2B2AE3D27D4EB4F)
        ^ (BitConverter.DoubleToUInt64Bits(run.High) * 0x165667B19E3779F9)); // a hash wraps by design

    /// <summary>
    /// The same for all edges, until a route changes: the edges at a box try the same runs out of it, and all edges the same tracks
    /// outside the boxes. A run crosses so many routes, its own edge's among them, and the first boxes in its way, three at most.
    /// </summary>
    private SharedCost[] _shared = [];
    private int _sharedOf;

    /// <summary>Which edges come within 6 px of a way's turn, by the turn; for as long.</summary>
    private readonly TurnCost[] _turnCosts = new TurnCost[1024];

    private struct TurnCost {
        internal LanePoint At;
        internal int Stamp;
        internal Others Near;
    }

    /// <summary>Up to three edges, each once: enough to tell whether two are left without one of them.</summary>
    private struct Others() {
        internal int A = -1, B = -1, C = -1;

        internal readonly bool IsFull => C >= 0;

        internal void Add(int edge) {
            if (edge == A || edge == B || edge == C)
                return;
            if (A < 0)
                A = edge;
            else if (B < 0)
                B = edge;
            else if (C < 0)
                C = edge;
        }
    }

    private struct SharedCost {
        internal double At, Low, High;
        internal int Stamp, Crossings, Boxes, First, Second;
        internal bool Level, NearKnown;
        /// <summary>The edges it runs along, or whose turns it comes within 6 px of; once <see cref="NearKnown"/>.</summary>
        internal Others Near;
    }

    /// <summary>
    /// How many places of <see cref="_shared"/> this drawing uses: were it all that a larger one left, the steps, and with them where
    /// the budget ends, would hang on what the thread drew before.
    /// </summary>
    private int _sharedPlaces;

    private void BeginShared() {
        const int Least = 1024, Most = 1 << 16;
        int size = Math.Clamp((int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)Math.Min(_solid.Count, Most) * 128), Least, Most);
        if (_shared.Length < size)
            _shared = new SharedCost[size];
        _sharedPlaces = size;
    }

    private ref SharedCost SharedCostOf(ReadOnlySpan<LaneRun> run, ulong key) {
        double at = run[0].At, low = run[0].Low, high = run[0].High;
        ref SharedCost noted = ref _shared[PlaceOf(key, _sharedPlaces)];
        if (noted.Stamp != _sharedOf || noted.At != at || noted.Low != low || noted.High != high || noted.Level != run[0].Level) {
            noted = new() { At = at, Low = low, High = high, Level = run[0].Level, Stamp = _sharedOf, Crossings = CrossingsWithOthers(run, -1) };
            noted.Boxes = BoxesOn(run[0].A, run[0].B, BoxRoom, out noted.First, out noted.Second);
        }
        return ref noted;
    }

    /// <summary>Whether a run comes within 2 px of a box other than its edge's, or runs through one of those.</summary>
    private bool IsBlocked(in SharedCost run, in LaneRun at, int edge) {
        LaneEdge own = _edges[edge];
        return run.Boxes > 2 || (run.Boxes > 0 && InWay(run.First, at)) || (run.Boxes > 1 && InWay(run.Second, at));

        bool InWay(int box, in LaneRun at) {
            return (box != own.From && box != own.To) || _nodes[box].Rect.Meets(at.A, at.B, -1);
        }
    }

    /// <summary>How often a way crosses the other routes: past <paramref name="most"/> something more than that, and also where a box is in its way.</summary>
    private int Cost(int edge, ReadOnlySpan<LaneRun> runs, int most) {
        int crossings = 0;
        for (int i = 0; i < runs.Length && crossings <= most; i++) {
            ref readonly RunCost cost = ref CostOf(edge, runs.Slice(i, 1));
            if (cost.Hits)
                return int.MaxValue;
            crossings += cost.Crossings;
        }
        return crossings;
    }

    private ReadOnlySpan<LanePoint> PointsOf(Way way) => _wayPoints.Span().Slice(way.First, way.Count);

    private static double PathLength(ReadOnlySpan<LanePoint> points) {
        double length = 0;
        for (int i = 1; i < points.Length; i++)
            length = length + Math.Abs(points[i].X - points[i - 1].X) + Math.Abs(points[i].Y - points[i - 1].Y);
        return length;
    }

    /// <summary>
    /// Four times at most: the one edge whose going another way, out of any face and round over tracks outside the boxes, saves
    /// most crossings goes that way; where no single edge saves any, the best two together. Then the edges between two boxes of
    /// one lane go back inside it where they can.
    /// </summary>
    private void ResolveCrossings() {
        const int MostRounds = 4;
        NoteBoxes();
        if (_solid.Count == 0)
            return;
        if (_before.Length < _edgeCount)
            Array.Resize(ref _before, _edgeCount);
        for (int e = 0; e < _edgeCount; e++)
            Dedupe(_routes[e].Span(), _before[e] ??= []);
        LaneRect outside = Outside();
        BeginShared();
        for (int round = 0; round < MostRounds; round++) {
            Index();
            if (_totalCrossings == 0)
                break;
            IndexTurns();
            _sharedOf++;
            if (!RerouteOne(outside) && !ReroutePair(outside))
                break;
            Keep();
        }
        KeepInLanes(outside);
    }

    private readonly List<int> _byCrossings = [];

    /// <summary>The most crossed edges first, those crossed as often in edge order.</summary>
    private void SortByCrossings(Span<int> edges) =>
        edges.Sort((a, b) => _indexed[a].Crossings != _indexed[b].Crossings ? _indexed[b].Crossings.CompareTo(_indexed[a].Crossings) : a.CompareTo(b));

    private bool RerouteOne(in LaneRect outside) {
        int bestEdge = -1, bestCrossings = _totalCrossings, bestBends = int.MaxValue;
        // An edge saves at most the crossings it has: with the most crossed first, the rest need no look once one saves more than
        // they have. Of equal changes the first edge's counts, as in edge order.
        _byCrossings.Clear();
        for (int e = 0; e < _edgeCount; e++) {
            if (_indexed[e].Crossings > 0)
                _byCrossings.Add(e);
        }

        SortByCrossings(_byCrossings.Span());
        foreach (int e in _byCrossings.Span()) {
            int settled = _totalCrossings - _indexed[e].Crossings;
            if (settled > bestCrossings)
                break;
            // A way that crosses as much as the edge does now has to turn less, which none does where that is straight.
            if (!FindWays(e, outside, Math.Min(bestCrossings - settled, _indexed[e].Crossings - (_indexed[e].Bends == 0 ? 1 : 0)), alone: true))
                continue;
            double length = PathLength(PointsOf(e));
            foreach (Way way in _ways) {
                int allowed = (way.Bends < bestBends || (way.Bends == bestBends && e < bestEdge) ? bestCrossings : bestCrossings - 1) - settled;
                if (way.Bends >= _indexed[e].Bends)
                    allowed = Math.Min(allowed, _indexed[e].Crossings - 1);
                if (allowed < 0)
                    continue;
                ReadOnlySpan<LanePoint> points = PointsOf(way);
                Runs(points, _runs);
                int crossings = Cost(e, _runs.Span(), allowed);
                if (crossings > allowed)
                    continue;
                crossings += settled;
                if ((crossings == _totalCrossings && (way.Bends >= _indexed[e].Bends || PathLength(points) > length + Epsilon)) || Shares(e, _runs.Span(), 1) != -1)
                    continue;
                (bestEdge, bestCrossings, bestBends) = (e, crossings, way.Bends);
                _best.Clear();
                _best.AddRange(points);
            }
        }
        if (bestEdge < 0)
            return false;
        SetRoute(bestEdge, _best);
        return true;
    }

    private void IndexTurns() {
        _turnsByX.Clear();
        _turnsByY.Clear();
        for (int e = 0; e < _edgeCount; e++) {
            ReadOnlySpan<LaneRun> runs = RunsOf(e);
            for (int i = 1; i < runs.Length; i++) {
                if (runs[i - 1].Level == runs[i].Level)
                    continue;
                _turnsByX.Add((runs[i].A.X, runs[i].A, e));
                _turnsByY.Add((runs[i].A.Y, runs[i].A, e));
            }
        }
        _turnsByX.Span().Sort(static (a, b) => a.At.CompareTo(b.At));
        _turnsByY.Span().Sort(static (a, b) => a.At.CompareTo(b.At));
    }

    /// <summary>The edge whose route a way lies on or comes within 6 px of at a turn: -1 for none, -2 for <paramref name="limit"/> or more.</summary>
    private int Shares(int edge, ReadOnlySpan<LaneRun> runs, int limit) {
        int found = -1;
        for (int i = 0; i < runs.Length; i++) {
            if (Add(NearRun(runs.Slice(i, 1))))
                return -2;
        }

        for (int i = 1; i < runs.Length; i++) {
            if (runs[i - 1].Level != runs[i].Level && Add(NearTurn(runs[i].A)))
                return -2;
        }

        return found;

        bool Add(in Others others) {
            return AddOne(others.A) || AddOne(others.B) || AddOne(others.C);
        }

        bool AddOne(int other) {
            if (other < 0 || other == edge || other == found)
                return false;
            if (found >= 0 || limit == 1)
                return true;
            found = other;
            return false;
        }
    }

    private Others NearRun(ReadOnlySpan<LaneRun> only) {
        ref SharedCost cost = ref SharedCostOf(only, KeyOf(only[0]));
        if (cost.NearKnown)
            return cost.Near;
        LaneRun run = only[0];
        var near = new Others();
        ReadOnlySpan<IndexedRun> along = (run.Level ? _levels : _uprights).Span();
        int first = FirstAt(along, run.At - 1), at = first;
        for (; at < along.Length && along[at].At <= run.At + 1 && !near.IsFull; at++) {
            if (Shared(run, along[at].Run, 0.5) >= LeastShared)
                near.Add(along[at].Edge);
        }

        LaneWork.Spend(1 + at - first);
        ReadOnlySpan<(double At, LanePoint Point, int Edge)> turns = (run.Level ? _turnsByY : _turnsByX).Span();
        int low = 0, high = turns.Length;
        while (low < high) {
            int middle = (low + high) >>> 1;
            if (turns[middle].At < run.At - TouchDistance)
                low = middle + 1;
            else
                high = middle;
        }
        for (at = low; at < turns.Length && turns[at].At <= run.At + TouchDistance && !near.IsFull; at++) {
            if (Distance(turns[at].Point, run) < TouchDistance)
                near.Add(turns[at].Edge);
        }

        LaneWork.Spend(1 + at - low);
        (cost.Near, cost.NearKnown) = (near, true);
        return near;
    }

    private Others NearTurn(LanePoint turn) {
        ulong key = unchecked((BitConverter.DoubleToUInt64Bits(turn.X) * 0x9E3779B97F4A7C15) ^ (BitConverter.DoubleToUInt64Bits(turn.Y) * 0xC2B2AE3D27D4EB4F));
        ref TurnCost cost = ref _turnCosts[PlaceOf(key, _turnCosts.Length)];
        if (cost.Stamp == _sharedOf && cost.At == turn)
            return cost.Near;
        var near = new Others();
        Look(_levels.Span(), turn.Y);
        Look(_uprights.Span(), turn.X);
        cost = new() { At = turn, Stamp = _sharedOf, Near = near };
        return near;

        void Look(ReadOnlySpan<IndexedRun> lines, double line) {
            int first = FirstAt(lines, line - TouchDistance), at = first;
            for (; at < lines.Length && lines[at].At <= line + TouchDistance && !near.IsFull; at++) {
                if (Distance(turn, lines[at].Run) < TouchDistance)
                    near.Add(lines[at].Edge);
            }

            LaneWork.Spend(1 + at - first);
        }
    }

    /// <summary>
    /// Notes the ways an edge could go: from each face to each, and from its first turn round the outside. Those that cross the
    /// other routes more than <paramref name="most"/> times or run through a box may be left out, and with <paramref name="alone"/>
    /// those on another edge's track.
    /// </summary>
    private bool FindWays(int edge, in LaneRect outside, int most, bool alone = false) {
        ForgetRuns();
        _alone = alone;
        _wayPoints.Clear();
        _ways.Clear();
        AddWays(edge, outside, most);
        LaneWork.Spend(_ways.Count);
        _alone = false;
        return _ways.Count > 0;
    }

    /// <summary>Whether a way whose first or last leg comes too near another edge is of no use, as where one edge alone goes another way.</summary>
    private bool _alone;

    /// <summary>A side of a box and the tracks beyond it.</summary>
    private static double Track(in LaneRect outside, LaneFace side, int channel) => Side(outside, side) + ((side is LaneFace.Top or LaneFace.Left ? -Anchor : Anchor) * channel);

    /// <summary>
    /// What it costs to leave a box: by the face, then the track gone out to, then nothing further (0) or which of the six tracks
    /// across is gone on to (1 to 6).
    /// </summary>
    private void NoteStubs(int edge, int node, in LaneRect outside, Span<long> costs) {
        LaneRect box = _nodes[node].Rect;
        foreach (LaneFace face in s_faces) {
            LanePoint port = FaceMiddle(_nodes[node].X, _nodes[node].Y, box, face);
            bool sideways = IsSideways(face);
            for (int i = 0; i < Channels; i++) {
                double track = Track(outside, face, i);
                LanePoint turn = sideways ? new(track, port.Y) : new(port.X, track);
                Span<long> onward = costs.Slice((((int)face * Channels) + i) * StubTurns, StubTurns);
                onward[0] = _alone && Shares(edge, [new(0, port, turn, IsLevel(port, turn))], 1) != -1 ? int.MaxValue : Of(port, turn);
                for (int k = 0; k < 2 * Channels; k++)
                    onward[k + 1] = onward[0] + Of(turn, sideways ? turn with { Y = Across(outside, true, k) } : turn with { X = Across(outside, false, k) });
            }
        }

        long Of(LanePoint a, LanePoint b) {
            return CostBetween(edge, a, b);
        }
    }

    private long CostBetween(int edge, LanePoint a, LanePoint b) {
        ref readonly RunCost cost = ref CostOf(edge, [new(0, a, b, IsLevel(a, b))]);
        return cost.Hits ? int.MaxValue : cost.Crossings;
    }

    private const int StubTurns = (2 * Channels) + 1;

    /// <summary>One of the six tracks across: above and below the boxes for a way that leaves sideways, else left and right of them.</summary>
    private static double Across(in LaneRect outside, bool sideways, int k) =>
        Track(outside, sideways ? k < Channels ? LaneFace.Top : LaneFace.Bottom : k < Channels ? LaneFace.Left : LaneFace.Right, k % Channels);

    private void AddWays(int edge, in LaneRect outside, int most) {
        (int tail, int head) = (_edges[edge].From, _edges[edge].To);
        if (!IsSolid(tail) || !IsSolid(head))
            return;
        LaneRect from = _nodes[tail].Rect, to = _nodes[head].Rect;
        Span<long> outCosts = stackalloc long[4 * Channels * StubTurns], inCosts = stackalloc long[4 * Channels * StubTurns];
        NoteStubs(edge, tail, outside, outCosts);
        NoteStubs(edge, head, outside, inCosts);
        foreach (LaneFace leave in s_faces) {
            LanePoint a = FaceMiddle(_nodes[tail].X, _nodes[tail].Y, from, leave);
            foreach (LaneFace arrive in s_faces) {
                LanePoint b = FaceMiddle(_nodes[head].X, _nodes[head].Y, to, arrive);
                if (PortPath(a, leave, b, arrive, Anchor, _candidate))
                    Add(_candidate.Span());
                if (leave == arrive) {
                    double near = leave switch {
                        LaneFace.Left => Math.Min(a.X, b.X) - Anchor,
                        LaneFace.Right => Math.Max(a.X, b.X) + Anchor,
                        LaneFace.Top => Math.Min(a.Y, b.Y) - Anchor,
                        _ => Math.Max(a.Y, b.Y) + Anchor,
                    };
                    double outward = leave is LaneFace.Top or LaneFace.Left ? -Anchor : Anchor;
                    foreach (double seed in (ReadOnlySpan<double>)[near, Side(outside, leave)]) {
                        for (int i = 0; i < Channels; i++) {
                            TrackPath(a, leave, b, seed + (outward * i), _candidate);
                            Add(_candidate.Span());
                        }
                    }
                }
                bool sidewaysA = IsSideways(leave), sidewaysB = IsSideways(arrive);
                for (int i = 0; i < Channels; i++) {
                    double out1 = Track(outside, leave, i);
                    ReadOnlySpan<long> leaving = outCosts.Slice((((int)leave * Channels) + i) * StubTurns, StubTurns);
                    if (leaving[0] > most)
                        continue;
                    for (int j = 0; j < Channels; j++) {
                        double out2 = Track(outside, arrive, j);
                        ReadOnlySpan<long> arriving = inCosts.Slice((((int)arrive * Channels) + j) * StubTurns, StubTurns);
                        if (leaving[0] + arriving[0] > most)
                            continue;
                        if (sidewaysA != sidewaysB) {
                            Add(sidewaysA ? [a, new(out1, a.Y), new(out1, out2), new(b.X, out2), b] : [a, new(a.X, out1), new(out2, out1), new(out2, b.Y), b]);
                            continue;
                        }
                        for (int k = 0; k < 2 * Channels; k++) {
                            if (leaving[k + 1] + arriving[k + 1] > most)
                                continue;
                            double across = Across(outside, sidewaysA, k);
                            Add(sidewaysA ? [a, new(out1, a.Y), new(out1, across), new(out2, across), new(out2, b.Y), b]
                                : [a, new(a.X, out1), new(across, out1), new(across, out2), new(b.X, out2), b]);
                        }
                    }
                }
            }
        }
        Dedupe(_routes[edge].Span(), _scratch);
        if (_scratch.Count < 4)
            return;
        (LanePoint start, LanePoint turn) = (_scratch[0], _scratch[1]);
        bool upright = IsUpright(start, turn);
        if (!upright && !IsLevel(start, turn))
            return;
        // What it costs to go from the first turn to each track; nothing is known where the turn lies on it.
        Span<long> onto = stackalloc long[2 * Channels];
        long begun = CostBetween(edge, start, turn);
        for (int k = 0; k < onto.Length; k++) {
            double track = Across(outside, !upright, k);
            onto[k] = Near(upright ? turn.X : turn.Y, track) ? 0 : begun + CostBetween(edge, turn, upright ? turn with { X = track } : turn with { Y = track });
        }
        foreach (LaneFace arrive in s_faces) {
            LanePoint b = FaceMiddle(_nodes[head].X, _nodes[head].Y, to, arrive);
            bool sideways = IsSideways(arrive);
            for (int k = 0; k < 2 * Channels; k++) {
                if (onto[k] > most)
                    continue;
                double track = Across(outside, !upright, k);
                if (upright == sideways)
                    Add(upright ? [start, turn, new(track, turn.Y), new(track, b.Y), b] : [start, turn, new(turn.X, track), new(b.X, track), b]);
                for (int j = 0; j < (upright == sideways ? 2 * Channels : Channels); j++) {
                    double last = upright != sideways ? Track(outside, arrive, j) : Across(outside, upright, j);
                    if (upright != sideways && inCosts[(((int)arrive * Channels) + j) * StubTurns] > most)
                        continue;
                    Add(upright ? [start, turn, new(track, turn.Y), new(track, last), new(b.X, last), b] : [start, turn, new(turn.X, track), new(last, track), new(last, b.Y), b]);
                }
            }
        }

        void Add(ReadOnlySpan<LanePoint> points) {
            // Runs that turn at every point are as short as they get.
            bool turns = IsLevel(points[0], points[1]);
            int straight = 1;
            while (straight < points.Length && (turns ? IsLevel(points[straight - 1], points[straight]) : IsUpright(points[straight - 1], points[straight])))
                (straight, turns) = (straight + 1, !turns);
            if (straight == points.Length) {
                _ways.Add(new(_wayPoints.Count, points.Length, points.Length - 2));
                _wayPoints.AddRange(points);
                return;
            }
            Span<LanePoint> way = stackalloc LanePoint[MostWayPoints];
            points.CopyTo(way);
            way = way[..Dedupe(way[..points.Length])];
            way = way[..Simplify(way)];
            int bends = 0;
            bool last = false;
            for (int i = 1; i < way.Length; i++) {
                bool level = IsLevel(way[i - 1], way[i]);
                if (!level && !IsUpright(way[i - 1], way[i]))
                    return;
                if (i > 1 && level != last)
                    bends++;
                last = level;
            }
            if (way.Length < 2)
                return;
            _ways.Add(new(_wayPoints.Count, way.Length, bends));
            _wayPoints.AddRange(way);
        }
    }

    private bool ReroutePair(in LaneRect outside) {
        FindGroups();
        _paired.Clear();
        _pairedRuns.Clear();
        _pairedOf.Clear();
        _lengths.Clear();
        double lengthNow = 0;
        for (int e = 0; e < _edgeCount; e++) {
            _pairedOf.Add((-1, 0));
            _lengths.Add(PathLength(PointsOf(e)));
            lengthNow += _lengths[e];
        }
        int bestCrossings = _totalCrossings, bestBends = _totalBends, bestFirst = -1, bestSecond = -1, firstWay = 0, secondWay = 0;
        (int Group, int First, int Second) bestPlace = default;
        double bestLength = lengthNow;
        for (int g = 0; g + 1 < _groupStarts.Count; g++) {
            ReadOnlySpan<int> group = _group.Span()[_groupStarts[g].._groupStarts[g + 1]];
            // Two edges save at most the crossings they have between them: the most crossed first, as above. A group is in edge order.
            _byCrossings.Clear();
            _byCrossings.AddRange(group);
            SortByCrossings(_byCrossings.Span());
            for (int i = 0; i < _byCrossings.Count; i++) {
                for (int j = i + 1; j < _byCrossings.Count; j++) {
                    (int one, int two) = (Math.Min(_byCrossings[i], _byCrossings[j]), Math.Max(_byCrossings[i], _byCrossings[j]));
                    if (_indexed[one].Crossings + _indexed[two].Crossings < Math.Max(1, _totalCrossings - bestCrossings))
                        break;
                    if (_pairedOf[one].First < 0)
                        FindPaired(one, outside);
                    if (_pairedOf[two].First < 0)
                        FindPaired(two, outside);
                    if (_pairedOf[one].Count > 0 && _pairedOf[two].Count > 0)
                        TryPair(one, two, (g, one, two));
                }
            }
        }
        if (bestFirst < 0)
            return false;
        SetWay(bestFirst, firstWay);
        SetWay(bestSecond, secondWay);
        return true;

        void TryPair(int one, int two, (int, int, int) place) {
            Span<PairedWay> first = _paired.Span().Slice(_pairedOf[one].First, _pairedOf[one].Count), second = _paired.Span().Slice(_pairedOf[two].First, _pairedOf[two].Count);
            int settled = _totalCrossings - _indexed[one].Crossings - _indexed[two].Crossings + Crossings(RunsOf(one), RunsOf(two));
            int leastFirst = Remaining(first, two), leastSecond = Remaining(second, one);
            if (leastFirst == int.MaxValue || leastSecond == int.MaxValue || settled + leastFirst + leastSecond > Math.Min(bestCrossings, _totalCrossings - 1))
                return;
            for (int i = 0; i < first.Length; i++) {
                ref readonly PairedWay a = ref first[i];
                if (a.Left == int.MaxValue || settled + a.Left + leastSecond > Math.Min(bestCrossings, _totalCrossings - 1))
                    continue;
                LaneWork.Spend(1 + (second.Length / 2));
                for (int j = 0; j < second.Length; j++) {
                    ref readonly PairedWay b = ref second[j];
                    if (b.Left == int.MaxValue)
                        continue;
                    // What they cross in each other is counted only up to what would still be the best.
                    int crossings = settled + a.Left + b.Left, bends = _totalBends - _indexed[one].Bends - _indexed[two].Bends + a.Bends + b.Bends;
                    double length = lengthNow - _lengths[one] - _lengths[two] + a.Length + b.Length;
                    int most = bends < bestBends || (bends == bestBends && (length < bestLength || (length == bestLength && bestFirst >= 0 && place.CompareTo(bestPlace) < 0))) ? Math.Min(bestCrossings, _totalCrossings - 1) : bestCrossings - 1;
                    if (crossings > most)
                        continue;
                    ReadOnlySpan<LaneRun> runsA = RunsOf(a), runsB = RunsOf(b);
                    LaneWork.Spend(runsA.Length);
                    for (int r = 0; r < runsA.Length && crossings <= most; r++)
                        crossings += Crossings(runsA.Slice(r, 1), runsB);
                    if (crossings > most || OnOneTrack(runsA, runsB) || TouchAtTurn(runsA, runsB) || TouchAtTurn(runsB, runsA))
                        continue;
                    (bestCrossings, bestBends, bestLength, bestFirst, bestSecond) = (crossings, bends, length, one, two);
                    bestPlace = place;
                    (firstWay, secondWay) = (_pairedOf[one].First + i, _pairedOf[two].First + j);
                }
            }
        }

        // What each way crosses but for the partner; the least of them.
        int Remaining(Span<PairedWay> ways, int partner) {
            int least = int.MaxValue;
            LaneWork.Spend(ways.Length * _indexed[partner].RunCount);
            foreach (ref PairedWay way in ways) {
                way.Left = way.Shares == -1 || way.Shares == partner ? way.Crossings - Crossings(RunsOf(way), RunsOf(partner)) : int.MaxValue;
                least = Math.Min(least, way.Left);
            }
            return least;
        }

        static bool TouchAtTurn(ReadOnlySpan<LaneRun> turning, ReadOnlySpan<LaneRun> runs) {
            for (int i = 1; i < turning.Length; i++) {
                if (turning[i - 1].Level != turning[i].Level) {
                    foreach (ref readonly LaneRun run in runs) {
                        if (Distance(turning[i].A, run) < TouchDistance)
                            return true;
                    }
                }
            }

            return false;
        }

        void SetWay(int edge, int way) {
            ReadOnlySpan<LaneRun> runs = RunsOf(_paired[way]);
            _routes[edge].Clear();
            foreach (ref readonly LaneRun run in runs)
                _routes[edge].Add(run.A);
            _routes[edge].Add(runs[^1].B);
        }
    }

    private ReadOnlySpan<LaneRun> RunsOf(in PairedWay way) {
        Span<LaneRun> runs = _pairedRuns.Span().Slice(way.Runs, MostWayPoints - 1);
        int count = 1;
        while (count < runs.Length && runs[count].Index == count)
            count++;
        return runs[..count];
    }

    /// <summary>Notes the best ways of an edge, each crossing no more than now: by crossings, turns, length.</summary>
    private void FindPaired(int edge, in LaneRect outside) {
        int start = _paired.Count;
        if (FindWays(edge, outside, _indexed[edge].Crossings)) {
            int most = _indexed[edge].Crossings;
            foreach (Way way in _ways) {
                ReadOnlySpan<LanePoint> points = PointsOf(way);
                Runs(points, _runs);
                int crossings = Cost(edge, _runs.Span(), most);
                if (crossings > most || (_paired.Count - start == MostPaired && crossings == most && way.Bends > _paired[^1].Bends))
                    continue;
                double length = PathLength(points);
                int at = _paired.Count;
                while (at > start && Better(_paired[at - 1]))
                    at--;
                if (at - start >= MostPaired || IsNoted(points, crossings, way.Bends, length))
                    continue;
                int runs;
                if (_paired.Count - start == MostPaired) {
                    runs = _paired[^1].Runs;
                    _paired.RemoveAt(_paired.Count - 1);
                }
                else {
                    runs = _pairedRuns.Count;
                    for (int i = 0; i < MostWayPoints - 1; i++)
                        _pairedRuns.Add(default);
                }
                Span<LaneRun> kept = _pairedRuns.Span().Slice(runs, MostWayPoints - 1);
                kept.Clear();
                _runs.Span().CopyTo(kept);
                _paired.Insert(at, new() { Runs = runs, Crossings = crossings, Bends = way.Bends, Length = length });
                // Once the list is full, one that crosses more than its last has no place in it.
                if (_paired.Count - start == MostPaired)
                    most = _paired[^1].Crossings;

                bool Better(in PairedWay other) {
                    return crossings != other.Crossings ? crossings < other.Crossings : way.Bends != other.Bends ? way.Bends < other.Bends : length < other.Length;
                }
            }
            foreach (ref PairedWay way in _paired.Span()[start..])
                way.Shares = Shares(edge, RunsOf(way), 2);
        }
        _pairedOf[edge] = (start, _paired.Count - start);

        // Whether the same points, to a thousandth, are there already.
        bool IsNoted(ReadOnlySpan<LanePoint> points, int crossings, int bends, double length) {
            for (int i = _paired.Count - 1; i >= start; i--) {
                PairedWay other = _paired[i];
                if (other.Crossings != crossings || other.Bends != bends || Math.Abs(other.Length - length) > 0.01)
                    continue;
                ReadOnlySpan<LaneRun> runs = RunsOf(other);
                if (runs.Length != points.Length - 1 || !Same(points[^1], runs[^1].B))
                    continue;
                int same = 0;
                while (same < runs.Length && Same(points[same], runs[same].A))
                    same++;
                if (same == runs.Length)
                    return true;
            }
            return false;
        }

        static bool Same(LanePoint p, LanePoint q) {
            return LaneSort.Fixed(p.X, 1000) == LaneSort.Fixed(q.X, 1000) && LaneSort.Fixed(p.Y, 1000) == LaneSort.Fixed(q.Y, 1000);
        }
    }

    /// <summary>
    /// Notes the edges that hang together by crossings, each such set with the edges that share a box with it, one after
    /// another in <see cref="_group"/>.
    /// </summary>
    private void FindGroups() {
        _componentOf.Clear();
        for (int e = 0; e < _edgeCount; e++)
            _componentOf.Add(-1);
        _group.Clear();
        _groupStarts.Clear();
        for (int e = 0; e < _edgeCount; e++) {
            if (_componentOf[e] >= 0 || _indexed[e].Crossings == 0)
                continue;
            _component.Clear();
            _component.Add(e);
            _componentOf[e] = e;
            for (int i = 0; i < _component.Count; i++) {
                int current = _component[i];
                LaneWork.Spend(_edgeCount);
                for (int other = 0; other < _edgeCount; other++) {
                    if (_componentOf[other] < 0 && _indexed[other].Crossings > 0 && Crossings(RunsOf(current), RunsOf(other)) > 0) {
                        _componentOf[other] = e;
                        _component.Add(other);
                    }
                }
            }
            _groupStarts.Add(_group.Count);
            _claims.AsSpan(0, _nodeCount).Clear();
            foreach (int member in _component)
                _claims[_edges[member].From] = _claims[_edges[member].To] = 1;
            for (int other = 0; other < _edgeCount; other++) {
                if (_componentOf[other] == e || _claims[_edges[other].From] > 0 || _claims[_edges[other].To] > 0)
                    _group.Add(other);
            }
        }
        _groupStarts.Add(_group.Count);
    }

    /// <summary>How far from an end a hop over another line has to be, and the hop's height.</summary>
    private const double HopRoom = 24.5, HopHeight = 6, LaneSlack = 0.5;

    /// <summary>
    /// <c>keepSameLaneEdgesInside</c>: an edge between two boxes of one lane whose route leaves the lane goes back inside, the
    /// way that crosses, turns and measures least, where one is free and crosses nothing near an arrowhead.
    /// </summary>
    private void KeepInLanes(in LaneRect outside) {
        bool current = false;
        for (int e = 0; e < _edgeCount; e++) {
            LaneEdge edge = _edges[e];
            int lane = _nodes[edge.From].Lane;
            if (lane < 0 || lane != _nodes[edge.To].Lane || !_nodes[lane].HasSize)
                continue;
            LaneRect band = _nodes[lane].Rect.Grown(LaneSlack);
            if (Inside(_routes[e].Span(), band))
                continue;
            if (!current) {
                Index();
                IndexTurns();
                _sharedOf++;
                current = true;
            }
            FindWays(e, outside, int.MaxValue);
            if (TracksOf(band) is { } tracks)
                AddWays(e, tracks, int.MaxValue);
            Simplify(_before[e]);
            _ways.Add(new(_wayPoints.Count, _before[e].Count, Bends(_before[e].Span())));
            _wayPoints.AddRange(_before[e].Span());
            int bestCrossings = int.MaxValue, bestBends = 0;
            double bestLength = 0;
            foreach (Way way in _ways) {
                ReadOnlySpan<LanePoint> points = PointsOf(way);
                if (points.Length < 2 || !Inside(points, band))
                    continue;
                Runs(points, _runs);
                int crossings = Cost(e, _runs.Span(), bestCrossings == int.MaxValue ? int.MaxValue - 1 : bestCrossings);
                double length = PathLength(points);
                if (crossings > bestCrossings || (crossings == bestCrossings && (way.Bends > bestBends || (way.Bends == bestBends && length >= bestLength)))
                    || Enters(edge) || Shares(e, _runs.Span(), 1) != -1 || !HopsFit(e, points, band.Top)) {
                    continue;
                }

                (bestCrossings, bestBends, bestLength) = (crossings, way.Bends, length);
                _best.Clear();
                _best.AddRange(points);
            }
            if (bestCrossings == int.MaxValue)
                continue;
            SetRoute(e, _best);
            current = false;
        }

        static bool Inside(ReadOnlySpan<LanePoint> points, in LaneRect band) {
            foreach (LanePoint p in points) {
                if (!(p.X >= band.Left && p.X <= band.Right && p.Y >= band.Top && p.Y <= band.Bottom))
                    return false;
            }

            return true;
        }

        LaneRect? TracksOf(in LaneRect band) {
            LaneRect all = new(double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity);
            foreach ((int node, LaneRect rect) in _solid) {
                if (Inside([new(_nodes[node].X, _nodes[node].Y)], band))
                    all = new(Math.Min(all.Left, rect.Left), Math.Min(all.Top, rect.Top), Math.Max(all.Right, rect.Right), Math.Max(all.Bottom, rect.Bottom));
            }

            return all.Left <= all.Right ? all.Grown(Anchor) : null;
        }

        bool Enters(LaneEdge edge) {
            foreach (ref readonly LaneRun run in _runs.Span()) {
                if ((IsSolid(edge.From) && _nodes[edge.From].Rect.Meets(run.A, run.B, -BoxRoom)) || (IsSolid(edge.To) && _nodes[edge.To].Rect.Meets(run.A, run.B, -BoxRoom)))
                    return true;
            }

            return false;
        }

        // Whether no hop goes over the lane's top or comes near an end.
        bool HopsFit(int edge, ReadOnlySpan<LanePoint> points, double top) {
            for (int e = 0; e < _edgeCount; e++) {
                if (e == edge)
                    continue;
                ReadOnlySpan<LanePoint> other = PointsOf(e);
                LaneWork.Spend(1 + (points.Length * other.Length));
                for (int i = 1; i < points.Length; i++) {
                    bool level = Math.Abs(points[i - 1].Y - points[i].Y) < LaneSlack, upright = Math.Abs(points[i - 1].X - points[i].X) < LaneSlack;
                    for (int j = 1; j < other.Length; j++) {
                        bool otherLevel = Math.Abs(other[j - 1].Y - other[j].Y) < LaneSlack, otherUpright = Math.Abs(other[j - 1].X - other[j].X) < LaneSlack;
                        LanePoint at;
                        if (level && otherUpright && Between(at = new(other[j - 1].X, points[i - 1].Y), points[i - 1], points[i], other[j - 1], other[j])) {
                            if (at.Y - HopHeight < top)
                                return false;
                        }
                        else if ((level && otherUpright) || !upright || !otherLevel || !Between(at = new(points[i - 1].X, other[j - 1].Y), other[j - 1], other[j], points[i - 1], points[i])) {
                            continue;
                        }
                        if (NearTip(at, points[0]) || NearTip(at, points[^1]) || NearTip(at, other[0]) || NearTip(at, other[^1]))
                            return false;
                    }
                }
            }
            return true;
        }

        static bool Between(LanePoint at, LanePoint levelA, LanePoint levelB, LanePoint uprightA, LanePoint uprightB) {
            return at.X > Math.Min(levelA.X, levelB.X) + LaneSlack && at.X < Math.Max(levelA.X, levelB.X) - LaneSlack
            && at.Y > Math.Min(uprightA.Y, uprightB.Y) + LaneSlack && at.Y < Math.Max(uprightA.Y, uprightB.Y) - LaneSlack;
        }

        static bool NearTip(LanePoint at, LanePoint tip) {
            return Length(tip.X - at.X, tip.Y - at.Y) < HopRoom;
        }
    }
}
