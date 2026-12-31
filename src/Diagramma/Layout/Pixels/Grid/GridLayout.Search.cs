namespace Diagramma.Layout.Pixels.Grid;

/// <summary>A side of a box, in the order ports are listed (ports.ts <c>SIDES</c>): each one's value is the direction that leaves it.</summary>
internal enum GridSide : byte { Right, Bottom, Left, Top }

internal sealed partial class GridLayout {
    // ---- search.ts: A* over the lattice; a state is a crossing and the direction the route runs there ----

    /// <summary>What a route pays for, in px of length (search.ts <c>COST</c>).</summary>
    private const double CostTurn = 30, CostStub = 120, CostTouch = 20, CostCross = 20, CostShare = 150, CostSharePx = 3, CostLabel = 400;

    private const byte FlagClosed = 1, FlagFirst = 2, FlagGoal = 4, FlagStart = 8;

    /// <summary>A place a route may start or end: a crossing, the direction it runs there (0 right, 1 down, 2 left, 3 up), and its price.</summary>
    private struct Port {
        internal int At, Dir;
        internal double Cost;
    }

    private sealed class Query {
        internal readonly List<Port> From = [], To = [];
        /// <summary>The target's box, which the search steers by.</summary>
        internal GridRect Goal;
        /// <summary>The route ends on the inside of <see cref="Goal"/>.</summary>
        internal bool Inside;
        /// <summary>1 + the edge's index: the label it may run through.</summary>
        internal int Self;
        /// <summary>Where the route may turn, when not everywhere.</summary>
        internal GridRect[]? Turns;
    }

    /// <summary>The work a layout may still do, in expanded states, and the most one search may do.</summary>
    private sealed class Budget {
        internal long Total;
        internal int Search, Enough;
    }

    /// <summary>Arrays over every state, kept for all the searches of one layout.</summary>
    private sealed class Workspace(int states, int boxes) {
        internal readonly double[] Cost = GC.AllocateUninitializedArray<double>(states);
        internal readonly int[] Parent = GC.AllocateUninitializedArray<int>(states);
        internal readonly uint[] Epoch = new uint[states];
        internal readonly float[] Run = GC.AllocateUninitializedArray<float>(states);
        internal readonly byte[] Flags = GC.AllocateUninitializedArray<byte>(states);
        internal uint Now;
        /// <summary>For each box (by 1 + its index), the search that may run through it.</summary>
        internal readonly uint[] Open = new uint[boxes + 1];
        /// <summary>For each crossing, the search with a goal state there: most steps are on no goal, and skip the lookup.</summary>
        internal readonly uint[] GoalAt = new uint[states / 4];
    }

    private struct HeapEntry {
        internal double F, H;
        internal int N, S;
    }

    /// <summary>A binary heap of states by estimated cost, then by distance left, then first in first out.</summary>
    private sealed class Heap {
        private HeapEntry[] _a = new HeapEntry[256];
        private int _count;
        internal int Size { get; private set; }

        internal void Clear() => Size = _count = 0;

        private static bool Less(in HeapEntry a, in HeapEntry b) => a.F != b.F ? a.F < b.F : a.H != b.H ? a.H < b.H : a.N < b.N;

        internal void Push(double f, double h, int state) {
            if (Size == _a.Length)
                Array.Resize(ref _a, _a.Length * 2);
            var e = new HeapEntry { F = f, H = h, N = _count++, S = state };
            int i = Size++;
            while (i > 0) {
                int up = (i - 1) >> 1;
                if (!Less(e, _a[up]))
                    break;
                _a[i] = _a[up];
                i = up;
            }
            _a[i] = e;
        }

        internal int Pop() {
            int top = _a[0].S;
            int last = --Size;
            HeapEntry e = _a[last];
            int i = 0;
            for (; ; ) {
                int a = (2 * i) + 1;
                if (a >= last)
                    break;
                int least = a + 1 < last && Less(_a[a + 1], _a[a]) ? a + 1 : a;
                if (!Less(_a[least], e))
                    break;
                _a[i] = _a[least];
                i = least;
            }
            _a[i] = e;
            return top;
        }
    }

    private enum Found : byte { Route, None, Budget }

    private readonly Heap _heap = new();
    private readonly Dictionary<int, double> _goals = [];
    private Query _q = new();
    private int _best;

    /// <summary>The least a route running <paramref name="dir"/> at crossing <paramref name="v"/> still costs to the goal box.</summary>
    private double Left(int v, int dir) {
        Query q = _q;
        if (q.Inside)
            return 0;
        Lattice l = _l!;
        GridRect g = q.Goal;
        double x = l.X[v], y = l.Y[v];
        double dx = Math.Max(Math.Max(g.X0 - x, 0), x - g.X1);
        double dy = Math.Max(Math.Max(g.Y0 - y, 0), y - g.Y1);
        bool level = (dir & 1) == 0, forward = dir < 2;
        (double at, double lo, double hi, double across) = level ? (x, g.X0, g.X1, dy) : (y, g.Y0, g.Y1, dx);
        bool behind = forward ? at > hi : at < lo;
        int turns = 2;
        if (across == 0)
            turns = behind ? 2 : 0;
        else if (!behind)
            turns = 1;
        return dx + dy + (turns * CostTurn);
    }

    /// <summary>Whether a line crosses a run in direction <paramref name="dir"/> at crossing <paramref name="v"/>.</summary>
    private bool Crossed(int v, int dir) => _l!.Next[(v * 4) + ((dir + 1) & 3)] >= 0 || _l.Next[(v * 4) + ((dir + 3) & 3)] >= 0;

    // Where the goals of this search are, from the first to the last along each way.
    private GridRect _goalArea;
    // Where the run being followed may turn, along it: the areas of the query it passes through.
    private readonly double[] _turnFrom = new double[4], _turnTo = new double[4];
    private int _turnCount;
    private long _walked;

    /// <summary>
    /// Finds where a run through crossing <paramref name="v"/> may turn, and how far along it a turn or a goal can be at most: no step
    /// beyond that does anything.
    /// </summary>
    private double Reaching(int v, bool level, bool forward) {
        if (_q.Turns is not { } turns)
            return forward ? double.PositiveInfinity : double.NegativeInfinity;
        double at = level ? _l!.Y[v] : _l!.X[v];
        double far = forward ? double.NegativeInfinity : double.PositiveInfinity;
        _turnCount = 0;
        foreach (GridRect t in turns) {
            (double from, double to, double lo, double hi) = level ? (t.X0, t.X1, t.Y0, t.Y1) : (t.Y0, t.Y1, t.X0, t.X1);
            if (at < lo || at > hi)
                continue;
            (_turnFrom[_turnCount], _turnTo[_turnCount]) = (from, to);
            _turnCount++;
            far = forward ? Math.Max(far, to) : Math.Min(far, from);
        }
        GridRect g = _goalArea;
        if (level ? at >= g.Y0 && at <= g.Y1 : at >= g.X0 && at <= g.X1)
            far = forward ? Math.Max(far, level ? g.X1 : g.Y1) : Math.Min(far, level ? g.X0 : g.Y0);
        return far;
    }

    private bool MayTurn(double along) {
        if (_q.Turns is null)
            return true;
        for (int i = 0; i < _turnCount; i++) {
            if (along >= _turnFrom[i] && along <= _turnTo[i])
                return true;
        }
        return false;
    }

    private void Reach(int target, int from, double cost, double run, byte flags) {
        Workspace ws = _ws!;
        if (ws.Epoch[target] == ws.Now && ((ws.Flags[target] & FlagClosed) != 0 || ws.Cost[target] <= cost))
            return;
        ws.Epoch[target] = ws.Now;
        ws.Cost[target] = cost;
        ws.Parent[target] = from;
        ws.Run[target] = (float)run;
        ws.Flags[target] = flags;
        if ((flags & FlagGoal) != 0 && (_best < 0 || cost < ws.Cost[_best]))
            _best = target;
        double h = (flags & FlagGoal) != 0 ? 0 : Left(target >> 2, target & 3);
        _heap.Push(cost + h, h, target);
    }

    private double TurnCostAt(int state) {
        Lattice l = _l!;
        int at = state >> 2;
        double cost = CostTurn;
        if ((_ws!.Flags[state] & FlagFirst) != 0 && _ws.Run[state] < Stub)
            cost += CostStub;
        if (l.LevelAt[at] > 0 || l.UprightAt[at] > 0)
            cost += CostTouch;
        return cost;
    }

    private bool Arrive(int state, int target, double along, double cost, double run, byte flags) {
        if (_ws!.GoalAt[target >> 2] == _ws.Now && _goals.TryGetValue(target, out double goal)) {
            Reach(target, state, cost + goal + (run < Stub ? CostStub : 0), run, FlagGoal);
            return true;
        }
        if (!MayTurn(along) || !Crossed(target >> 2, target & 3))
            return false;
        Reach(target, state, cost, run, flags);
        return true;
    }

    /// <summary>Follows the run out of <paramref name="state"/> in direction <paramref name="dir"/> to where the route can end or turn.</summary>
    private void Follow(int state, int dir) {
        WorkWatch.Check();
        Lattice l = _l!;
        Workspace ws = _ws!;
        bool turn = dir != (state & 3), level = (dir & 1) == 0, forward = dir < 2;
        byte flags = turn ? (byte)0 : (byte)(ws.Flags[state] & FlagFirst);
        int at = state >> 2;
        double cost = ws.Cost[state] + (turn ? TurnCostAt(state) : 0);
        double run = turn ? 0 : ws.Run[state];
        double far = Reaching(at, level, forward);
        // The arrays of this direction, read once: as Passable and Traffic read them, step by step.
        int[] next = l.Next, owners = level ? l.BoxH : l.BoxV, labels = level ? l.LabelH : l.LabelV;
        double[] along = level ? l.X : l.Y;
        ushort[] used = level ? l.UsedH : l.UsedV, across = level ? l.UprightAt : l.LevelAt;
        uint[] open = ws.Open;
        uint now = ws.Now;
        int self = _q.Self;
        while (forward ? along[at] < far : along[at] > far) {
            int to = next[(at * 4) + dir];
            if (to < 0)
                return;
            _walked++;
            int arc = forward ? at : to;
            int owner = owners[arc];
            if (owner != 0 && open[owner] != now)
                return;
            double length = Math.Abs(along[to] - along[at]);
            at = to;
            double traffic = 0;
            if (used[arc] > 0)
                traffic += CostShare + (CostSharePx * length);
            int label = labels[arc];
            if (label != 0 && label != self)
                traffic += CostLabel;
            if (across[at] > 0)
                traffic += CostCross;
            cost += length + traffic;
            run += length;
            if (Arrive(state, (at * 4) + dir, along[at], cost, run, flags))
                return;
        }
    }

    private void Expand(int state) {
        int dir = state & 3;
        bool start = (_ws!.Flags[state] & FlagStart) != 0;
        for (int next = 0; next < 4; next++) {
            if (next == (dir ^ 2) || (start && next != dir))
                continue;
            Follow(state, next);
        }
    }

    /// <summary>The crossings from the port the route left to <paramref name="state"/>, one per arc.</summary>
    private void Trace(int state, List<int> path) {
        Lattice l = _l!;
        Workspace ws = _ws!;
        path.Clear();
        path.Add(state >> 2);
        for (int s = state; ws.Parent[s] >= 0; s = ws.Parent[s]) {
            int to = ws.Parent[s] >> 2, back = (s & 3) ^ 2;
            for (int v = s >> 2; v != to;) {
                v = l.Next[(v * 4) + back];
                path.Add(v);
            }
        }
        path.Reverse();
    }

    private void Seed() {
        Workspace ws = _ws!;
        foreach (Port p in _q.From) {
            int state = (p.At * 4) + p.Dir;
            if (ws.Epoch[state] == ws.Now && ws.Cost[state] <= p.Cost)
                continue;
            ws.Epoch[state] = ws.Now;
            ws.Cost[state] = p.Cost;
            ws.Parent[state] = -1;
            ws.Run[state] = 0;
            ws.Flags[state] = FlagFirst | FlagStart;
            double h = Left(p.At, p.Dir);
            _heap.Push(p.Cost + h, h, state);
        }
    }

    /// <summary>
    /// search.ts <c>search</c>: the cheapest route for <paramref name="q"/> into <paramref name="path"/>. The caller sets
    /// <see cref="Workspace.Open"/> for the boxes the edge may run through, to <c>Now + 1</c>.
    /// </summary>
    private Found SearchRoute(Query q, List<int> path) {
        WorkWatch.Check();
        Workspace ws = _ws!;
        Budget budget = _budget;
        ws.Now++;
        _q = q;
        _heap.Clear();
        _goals.Clear();
        _best = -1;
        _goalArea = Nowhere;
        foreach (Port p in q.To) {
            _goals[(p.At * 4) + p.Dir] = p.Cost;
            ws.GoalAt[p.At] = ws.Now;
            _goalArea = Around(_goalArea, new GridRect(_l!.X[p.At], _l.Y[p.At], _l.X[p.At], _l.Y[p.At]));
        }
        Seed();
        for (int expanded = 0; _heap.Size > 0;) {
            int state = _heap.Pop();
            byte flags = ws.Flags[state];
            if ((flags & FlagClosed) != 0)
                continue;
            if ((flags & FlagGoal) != 0) {
                Trace(state, path);
                return Found.Route;
            }
            expanded++;
            // A route that is there is taken once the search has done enough: it may not be the cheapest.
            if (_best >= 0 && (expanded > budget.Enough || budget.Total <= 0)) {
                Trace(_best, path);
                return Found.Route;
            }
            if (expanded > budget.Search || budget.Total <= 0)
                return Found.Budget;
            budget.Total--;
            ws.Flags[state] = (byte)(flags | FlagClosed);
            Expand(state);
        }
        return Found.None;
    }

    // ---- ports.ts ----

    private const double PriceOff = 0.5, PriceNear = 60, PriceTaken = 300, PriceTitle = 200;

    /// <summary>A port an edge has taken on a box.</summary>
    private struct TakenPort {
        internal GridSide Side;
        internal double At;
        internal long Pair;
    }

    /// <summary>One end of an edge.</summary>
    private struct End {
        internal GridRect Box;
        internal bool Inside;
        internal double WantX, WantY;
        internal long Pair;
        internal int Own;
        internal bool HasTitle;
        internal GridRect Title;
    }

    private bool Crowding(in End end, GridSide side, double at, out double cost) {
        cost = 0;
        if (_places[end.Own] is not { } places)
            return true;
        if (!Spend(places.Count))
            return false;
        foreach (TakenPlace place in places) {
            if (place.Side != side || place.Count == 0)
                continue;
            double d = Math.Abs(place.At - at);
            if (d < 0.5) {
                cost = Math.Max(cost, PriceTaken);
            }
            // Ports of the same pair may be closer to each other than to those of others.
            else if (cost < PriceNear && d < Apart - 0.5
                && (d < Slot - 0.5 || place.Count > _pairsAt.GetValueOrDefault((end.Own, side, place.At, end.Pair)))) {
                cost = PriceNear;
            }
        }
        return true;
    }

    private static bool AtTitle(in End end, GridSide side, double at) {
        if (!end.HasTitle || side is GridSide.Left or GridSide.Right)
            return false;
        GridRect t = end.Title;
        bool low = t.Y0 - end.Box.Y0 > end.Box.Y1 - t.Y1;
        return side == GridSide.Bottom == low && at >= t.X0 && at <= t.X1;
    }

    /// <summary>ports.ts <c>portsOf</c>; false when the work budget is spent.</summary>
    private bool PortsOf(in End end, bool leaving, List<Port> output) {
        output.Clear();
        for (int side = 0; side < 4; side++) {
            if (!SidePorts(end, (GridSide)side, leaving != end.Inside ? side : side ^ 2, leaving, output))
                return false;
        }
        return true;
    }

    private bool SidePorts(in End end, GridSide side, int dir, bool leaving, List<Port> output) {
        Lattice l = _l!;
        GridRect b = end.Box;
        bool level = side is GridSide.Top or GridSide.Bottom;
        double[] index = level ? l.ColumnAt : l.RowAt;
        (double lo, double hi) = level ? (b.X0, b.X1) : (b.Y0, b.Y1);
        double where = side switch { GridSide.Left => b.X0, GridSide.Right => b.X1, GridSide.Top => b.Y0, _ => b.Y1 };
        double clear = Math.Min(Corner, (hi - lo) / 2);
        double want = level ? end.WantX : end.WantY;
        for (int k = LowerBound(index, lo + clear - 1e-9); k < index.Length; k++) {
            double at = index[k];
            if (at > hi - clear + 1e-9)
                break;
            int v = CrossingOn(l, !level, k, where);
            if (v < 0 || l.Next[(v * 4) + (leaving ? dir : dir ^ 2)] < 0)
                continue;
            if (!Crowding(end, side, at, out double crowd))
                return false;
            output.Add(new Port { At = v, Dir = dir, Cost = (PriceOff * Math.Abs(at - want)) + crowd + (AtTitle(end, side, at) ? PriceTitle : 0) });
        }
        return true;
    }

    private static GridSide SideOf(in End end, int dir, bool leaving) => (GridSide)(leaving != end.Inside ? dir : dir ^ 2);

    // ---- edges.ts: the direct route ----

    private static ((double X, double Y)[] Points, GridSide Source, GridSide Target) Direct(in GridRect s, in GridRect t) {
        double x0 = Math.Max(s.X0, t.X0), x1 = Math.Min(s.X1, t.X1), y0 = Math.Max(s.Y0, t.Y0), y1 = Math.Min(s.Y1, t.Y1);
        bool acrossX = x0 <= x1, acrossY = y0 <= y1;
        if (acrossX && acrossY) {
            // One box holds the other (a group and its member): down to the bottom of the outer box.
            double x = (x0 + x1) / 2;
            return ([(x, s.Y1), (x, t.Y1)], GridSide.Bottom, GridSide.Bottom);
        }
        if (acrossX) {
            double x = (x0 + x1) / 2;
            return t.Y0 >= s.Y1 ? ([(x, s.Y1), (x, t.Y0)], GridSide.Bottom, GridSide.Top) : ([(x, s.Y0), (x, t.Y1)], GridSide.Top, GridSide.Bottom);
        }
        if (acrossY) {
            double y = (y0 + y1) / 2;
            return t.X0 >= s.X1 ? ([(s.X1, y), (t.X0, y)], GridSide.Right, GridSide.Left) : ([(s.X0, y), (t.X1, y)], GridSide.Left, GridSide.Right);
        }
        bool right = t.X0 >= s.X1, down = t.Y0 >= s.Y1;
        double gapX = right ? t.X0 - s.X1 : s.X0 - t.X1, gapY = down ? t.Y0 - s.Y1 : s.Y0 - t.Y1;
        if (gapY >= gapX) {
            (double from, double to) = down ? (s.Y1, t.Y0) : (s.Y0, t.Y1);
            double y = (from + to) / 2;
            return ([(s.CenterX, from), (s.CenterX, y), (t.CenterX, y), (t.CenterX, to)], down ? GridSide.Bottom : GridSide.Top, down ? GridSide.Top : GridSide.Bottom);
        }
        (double fx, double tx) = right ? (s.X1, t.X0) : (s.X0, t.X1);
        double mx = (fx + tx) / 2;
        return ([(fx, s.CenterY), (mx, s.CenterY), (mx, t.CenterY), (tx, t.CenterY)], right ? GridSide.Right : GridSide.Left, right ? GridSide.Left : GridSide.Right);
    }
}
