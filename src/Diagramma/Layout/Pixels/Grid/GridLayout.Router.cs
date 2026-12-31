namespace Diagramma.Layout.Pixels.Grid;

internal sealed partial class GridLayout {
    // ---- router.ts ----

    /// <summary>The most edges for which every search may turn anywhere.</summary>
    private const int Many = 64;
    /// <summary>The most crossings a lattice of every line may have; a larger diagram gets coarse lines.</summary>
    private const int Fine = 50_000;
    /// <summary>How far beside a box's row or column a route of a large diagram may turn.</summary>
    private const double Band = 64;
    /// <summary>What a plain loop's two ports need of a side.</summary>
    private const double LoopRoom = 26;
    /// <summary>The most levels a mast is tried at, each way.</summary>
    private const int Levels = 6;

    /// <summary>One edge as the router sees it.</summary>
    private sealed class Plan {
        internal int Edge, S, T;
        internal long Pair;
        internal double Lane;
        internal List<int>? Path;
        internal TakenPort From, To;
    }

    /// <summary>An edge's route: its corners, and the sides of its two boxes it leaves and reaches.</summary>
    private sealed class EdgeRoute {
        internal (double X, double Y)[] Points = [];
        internal GridSide Source, Target;
    }

    private Plan[] _plans = [];
    /// <summary>The plans that are not self-loops, in routing order.</summary>
    private Plan[] _order = [];
    private Lattice? _l;
    private Workspace? _ws;
    private Budget _budget = new();
    private List<TakenPort>?[] _taken = [];
    /// <summary>How many loops each side of each box has, by scene index * 4 + side.</summary>
    private int[] _loops = [];
    private readonly List<int> _direct = [];
    private (double X, double Y)?[] _loopLabels = [];
    private EdgeRoute?[] _routes = [];
    private readonly Query _query = new();

    private static double? Shared(double a0, double a1, double b0, double b1) {
        double lo = Math.Max(a0, b0), hi = Math.Min(a1, b1);
        return lo < hi ? (lo + hi) / 2 : null;
    }

    private void PlansOf() {
        GridEdge[] edges = _in.Edges;
        _plans = new Plan[edges.Length];
        int bundled = 0;
        for (int e = 0; e < edges.Length; e++) {
            int s = _at[edges[e].Source], t = _at[edges[e].Target];
            _plans[e] = new Plan { Edge = e, S = s, T = t, Pair = ((long)Math.Min(s, t) << 32) | (uint)Math.Max(s, t) };
            if (s != t)
                bundled++;
        }
        // Bundles by pair; in each, one way first, then the other, each by id.
        int[] keys = new int[bundled];
        int n = 0;
        foreach (Plan p in _plans) {
            if (p.S != p.T)
                keys[n++] = p.Edge;
        }
        Array.Sort(keys, (a, b) => {
            Plan pa = _plans[a], pb = _plans[b];
            int c = pa.Pair.CompareTo(pb.Pair);
            if (c == 0)
                c = (pa.S > pa.T ? 1 : 0) - (pb.S > pb.T ? 1 : 0);
            if (c == 0)
                c = CompareEdges(a, b);
            return c != 0 ? c : a.CompareTo(b);
        });
        for (int i = 0; i < keys.Length;) {
            int j = i;
            while (j < keys.Length && _plans[keys[j]].Pair == _plans[keys[i]].Pair)
                j++;
            for (int k = i; k < j; k++)
                _plans[keys[k]].Lane = (k - i - ((j - i - 1) / 2.0)) * Slot;
            i = j;
        }
    }

    private bool Facing(Plan p) {
        GridRect a = _boxes[p.S].R, b = _boxes[p.T].R;
        return Shared(a.X0, a.X1, b.X0, b.X1) is not null || Shared(a.Y0, a.Y1, b.Y0, b.Y1) is not null;
    }

    private void Ordered() {
        int count = 0;
        foreach (Plan p in _plans) {
            if (p.S != p.T)
                count++;
        }
        var order = new Plan[count];
        bool[] facing = new bool[_plans.Length];
        double[] length = new double[_plans.Length];
        count = 0;
        foreach (Plan p in _plans) {
            if (p.S == p.T)
                continue;
            order[count++] = p;
            facing[p.Edge] = Facing(p);
            GridRect a = _boxes[p.S].R, b = _boxes[p.T].R;
            length[p.Edge] = Math.Abs(a.CenterX - b.CenterX) + Math.Abs(a.CenterY - b.CenterY);
        }
        Array.Sort(order, (a, b) => {
            int c = facing[b.Edge].CompareTo(facing[a.Edge]);
            if (c == 0)
                c = length[a.Edge].CompareTo(length[b.Edge]);
            if (c == 0)
                c = CompareItems(_in.Edges[a.Edge].Source, _in.Edges[b.Edge].Source);
            if (c == 0)
                c = CompareItems(_in.Edges[a.Edge].Target, _in.Edges[b.Edge].Target);
            if (c == 0)
                c = CompareEdges(a.Edge, b.Edge);
            return c != 0 ? c : a.Edge.CompareTo(b.Edge);
        });
        _order = order;
    }

    /// <summary>Where <paramref name="p"/> wants its ports: the middle of what its boxes share on an axis.</summary>
    private (double? X, double? Y) Wants(Plan p) {
        GridRect a = _boxes[p.S].R, b = _boxes[p.T].R;
        double? x = Shared(a.X0, a.X1, b.X0, b.X1), y = Shared(a.Y0, a.Y1, b.Y0, b.Y1);
        // A group and a box in it share both; neither then says where the edge should run.
        return x is not null && y is not null ? (null, null) : (x, y);
    }

    private Dictionary<int, Demand> DemandsOf() {
        var demands = new Dictionary<int, Demand>();
        foreach (Plan p in _plans) {
            (double? x, double? y) = p.S == p.T ? (null, null) : Wants(p);
            foreach (int box in (ReadOnlySpan<int>)[p.S, p.T]) {
                if (!demands.TryGetValue(box, out Demand? d))
                    demands.Add(box, d = new Demand());
                d.Degree++;
                if (p.Lane != 0 && !d.Offsets.Contains(p.Lane))
                    d.Offsets.Add(p.Lane);
                if (x is { } wx)
                    d.Xs.Add(wx + p.Lane);
                if (y is { } wy)
                    d.Ys.Add(wy + p.Lane);
            }
        }
        return demands;
    }

    /// <summary>router.ts <c>startRouting</c>.</summary>
    private void StartRouting(in GridLimits limits) {
        PlansOf();
        Ordered();
        _budget = new Budget { Total = limits.Total, Search = limits.Search, Enough = limits.Enough };
        _taken = new List<TakenPort>?[_boxes.Length];
        _places = new List<TakenPlace>?[_boxes.Length];
        _loops = new int[_boxes.Length * 4];
        _loopLabels = new (double, double)?[_in.Edges.Length];
        _routes = new EdgeRoute?[_in.Edges.Length];
        if (_order.Length == 0)
            return;
        Dictionary<int, Demand> demands = DemandsOf();
        _l = BuildLattice(LatticeLines(demands, false), Math.Min(Fine, limits.Vertices)) ?? BuildLattice(LatticeLines(demands, true), limits.Vertices);
        if (_l is not null)
            _ws = new Workspace(_l.Count * 4, _boxes.Length);
    }

    private End EndOf(Plan p, bool leaving) {
        (int own, int other) = leaving ? (p.S, p.T) : (p.T, p.S);
        GridRect box = _boxes[own].R;
        (double? x, double? y) = Wants(p);
        int title = _titleOf[own];
        return new End {
            Box = box,
            Inside = IsAround(own, other),
            Pair = p.Pair,
            Own = own,
            WantX = (x ?? box.CenterX) + p.Lane,
            WantY = (y ?? box.CenterY) + p.Lane,
            HasTitle = title >= 0,
            Title = title >= 0 ? _boxes[title].R : default,
        };
    }

    private GridLayoutException NotFound(int edge, string why) {
        GridEdge e = _in.Edges[edge];
        return new(GridDiagnostic.RouteNotFound, string.Concat(
            "No route for edge \"", EdgeId(edge), "\" from \"", Id(e.Source), "\" to \"", Id(e.Target), "\": ", why,
            ". Give the boxes more room with grid.rowGap, grid.columnGap or grid.cellGap, or place them in other cells."));
    }

    /// <summary>The crossings of <paramref name="path"/> where it turns, and its two ends.</summary>
    private static (double X, double Y)[] TurnsOf(Lattice l, List<int> path) {
        int count = 0;
        for (int k = 0; k < path.Count; k++) {
            if (k == 0 || k == path.Count - 1 || IsLevel(l, path[k - 1], path[k]) != IsLevel(l, path[k], path[k + 1]))
                count++;
        }
        var output = new (double X, double Y)[count];
        count = 0;
        for (int k = 0; k < path.Count; k++) {
            int v = path[k];
            if (k == 0 || k == path.Count - 1 || IsLevel(l, path[k - 1], v) != IsLevel(l, v, path[k + 1]))
                output[count++] = (l.X[v], l.Y[v]);
        }
        return output;
    }

    private static int Heading(Lattice l, int a, int b) => IsLevel(l, a, b) ? (l.X[b] > l.X[a] ? 0 : 2) : (l.Y[b] > l.Y[a] ? 1 : 3);

    private void Take(int box, TakenPort t) {
        (_taken[box] ??= []).Add(t);
        Occupy(box, t, 1);
    }

    private void Release(int box, TakenPort t) {
        List<TakenPort> list = _taken[box]!;
        for (int i = 0; i < list.Count; i++) {
            if (list[i].Side == t.Side && list[i].At == t.At && list[i].Pair == t.Pair) {
                list.RemoveAt(i);
                Occupy(box, t, -1);
                return;
            }
        }
    }

    private void Commit(Plan p, List<int> path, in End source, in End target) {
        Lattice l = _l!;
        Mark(l, path, 1);
        int last = path.Count - 1;
        GridSide from = SideOf(source, Heading(l, path[0], path[1]), true), to = SideOf(target, Heading(l, path[last - 1], path[last]), false);
        p.Path = [.. path];
        p.From = new TakenPort { Side = from, At = from is GridSide.Left or GridSide.Right ? l.Y[path[0]] : l.X[path[0]], Pair = p.Pair };
        p.To = new TakenPort { Side = to, At = to is GridSide.Left or GridSide.Right ? l.Y[path[last]] : l.X[path[last]], Pair = p.Pair };
        Take(p.S, p.From);
        Take(p.T, p.To);
        _routes[p.Edge] = new EdgeRoute { Points = TurnsOf(l, path), Source = from, Target = to };
    }

    private readonly record struct Withdrawn(List<int> Path, TakenPort From, TakenPort To, EdgeRoute? Route);

    private Withdrawn Withdraw(Plan p) {
        var old = new Withdrawn(p.Path!, p.From, p.To, _routes[p.Edge]);
        Mark(_l!, old.Path, -1);
        Release(p.S, old.From);
        Release(p.T, old.To);
        return old;
    }

    private void Reinstate(Plan p, in Withdrawn old) {
        Mark(_l!, old.Path, 1);
        Take(p.S, old.From);
        Take(p.T, old.To);
        p.Path = old.Path;
        p.From = old.From;
        p.To = old.To;
        _routes[p.Edge] = old.Route;
    }

    private GridRect[][] TurnZones(Plan p) {
        GridRect sa = _boxes[p.S].R, sb = _boxes[p.T].R;
        var a = new GridRect(sa.X0 - Band, sa.Y0 - Band, sa.X1 + Band, sa.Y1 + Band);
        var b = new GridRect(sb.X0 - Band, sb.Y0 - Band, sb.X1 + Band, sb.Y1 + Band);
        static GridRect Row(GridRect r) {
            return new(double.NegativeInfinity, r.Y0, double.PositiveInfinity, r.Y1);
        }

        static GridRect Column(GridRect r) {
            return new(r.X0, double.NegativeInfinity, r.X1, double.PositiveInfinity);
        }

        return [
            [a, b, new GridRect(a.X0, b.Y0, a.X1, b.Y1), new GridRect(b.X0, a.Y0, b.X1, a.Y1)],
            [Row(a), Column(a), Row(b), Column(b)],
        ];
    }

    private void OpenAround(Plan p) {
        Workspace ws = _ws!;
        for (int g = _boxes[p.S].Parent; g >= 0; g = _boxes[g].Parent)
            ws.Open[g + 1] = ws.Now + 1;
        for (int g = _boxes[p.T].Parent; g >= 0; g = _boxes[g].Parent)
            ws.Open[g + 1] = ws.Now + 1;
    }

    private Found Find(Plan p, in End source, in End target, List<int> path) {
        if (_l is null || _ws is null || _budget.Total <= 0)
            return Found.Budget;
        Query q = _query;
        if (!PortsOf(source, true, q.From) || !PortsOf(target, false, q.To))
            return Found.Budget;
        q.Goal = target.Box;
        q.Inside = target.Inside;
        q.Self = p.Edge + 1;
        q.Turns = null;
        // In a large diagram a route first tries to turn only where a short route would.
        if (_order.Length > Many) {
            foreach (GridRect[] turns in TurnZones(p)) {
                OpenAround(p);
                q.Turns = turns;
                Found near = SearchRoute(q, path);
                if (near != Found.None)
                    return near;
            }
            q.Turns = null;
        }
        OpenAround(p);
        return SearchRoute(q, path);
    }

    private void RouteDirect(Plan p) {
        _direct.Add(p.Edge);
        ((double X, double Y)[] points, GridSide source, GridSide target) = Direct(_boxes[p.S].R, _boxes[p.T].R);
        _routes[p.Edge] = new EdgeRoute { Points = points, Source = source, Target = target };
    }

    private readonly List<int> _path = [];

    /// <summary>Routes <paramref name="p"/>, again when it has a route: false when the search ran out of budget.</summary>
    private bool RoutePlan(Plan p) {
        WorkWatch.Check();
        End source = EndOf(p, true), target = EndOf(p, false);
        switch (Find(p, source, target, _path)) {
            case Found.None:
                throw NotFound(p.Edge, "other boxes shut one of its ends in on every side");
            case Found.Budget:
                return false;
        }
        Commit(p, _path, source, target);
        return true;
    }

    /// <summary>router.ts <c>routeAll</c>.</summary>
    private void RouteAll() {
        foreach (Plan p in _order) {
            if (!RoutePlan(p))
                RouteDirect(p);
        }
        int loopCount = 0;
        foreach (Plan p in _plans) {
            if (p.S == p.T)
                loopCount++;
        }
        if (loopCount > 0) {
            int[] loops = new int[loopCount];
            loopCount = 0;
            foreach (Plan p in _plans) {
                if (p.S == p.T)
                    loops[loopCount++] = p.Edge;
            }
            Array.Sort(loops, (a, b) => CompareEdges(a, b) is var c and not 0 ? c : a.CompareTo(b));
            IndexScene();
            var tries = new List<LoopTry>();
            foreach (int e in loops)
                RouteLoop(_plans[e], tries);
            WarnSpent(_uncheckedLoops, "the loop of edge", "may cross another box");
        }
        if (_direct.Count > 0) {
            int more = _direct.Count - 1;
            Warn(GridDiagnostic.RouteBudgetExhausted, string.Concat(
                "The grid layout spent its routing budget: edge \"", EdgeId(_direct[0]), "\"",
                more > 0 ? string.Concat(" and ", more.ToString(CultureInfo.InvariantCulture), " more") : "",
                " is drawn straight between its boxes and may cross other boxes."));
        }
    }

    private readonly List<int> _uncheckedLoops = [];

    /// <summary>Warns once of the edges in <paramref name="edges"/> that no work was left to check.</summary>
    private void WarnSpent(List<int> edges, string what, string may) {
        if (edges.Count == 0)
            return;
        int more = edges.Count - 1;
        Warn(GridDiagnostic.RouteBudgetExhausted, string.Concat(
            string.Concat("The grid layout spent its work budget: ", what, " \"", EdgeId(edges[0])), "\"",
            more > 0 ? string.Concat(" and ", more.ToString(CultureInfo.InvariantCulture), " more ") : " ", string.Concat(may, ".")));
    }

    private void Warn(GridDiagnostic code, string message) => _out.Warnings.Add((code, message));

    // ---- loops (router.ts routeLoop, loops.ts) ----

    private const double LoopPortGap = 18, LoopApproach = 14, LoopTrack = 18, LoopStep = 4, LoopCorner = 4, LoopShoulder = 20, LoopClear = 6, LoopMargin = 2;

    private struct Loop {
        internal (double X, double Y)[] Points;
        internal (double X, double Y) Label;
        internal GridRect B0, B1;
        internal bool TwoBounds;
    }

    private struct LoopTry {
        internal GridSide Side;
        internal Loop Loop;
        internal bool Labelled;
    }

    private static GridRect Around((double X, double Y) a, (double X, double Y) b) => new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));

    private static GridRect Around((double X, double Y) a, (double X, double Y) b, (double X, double Y) c) {
        GridRect r = Around(a, b);
        return new(Math.Min(r.X0, c.X), Math.Min(r.Y0, c.Y), Math.Max(r.X1, c.X), Math.Max(r.Y1, c.Y));
    }

    /// <summary>loops.ts <c>loopOn</c>: the <paramref name="index"/>-th loop on <paramref name="side"/> of <paramref name="b"/>.</summary>
    private static Loop LoopOn(in GridRect b, GridSide side, int index, bool hasLabel, double labelWidth, double labelHeight, double? at, bool tight) {
        bool upright = side is GridSide.Left or GridSide.Right;
        (double lo, double hi) = upright ? (b.Y0, b.Y1) : (b.X0, b.X1);
        double mid = at ?? ((lo + hi) / 2);
        (double w, double h) = hasLabel ? (labelWidth, labelHeight) : (0, 0);
        (double along, double across) = upright ? (h, w) : (w, h);
        double half = Math.Min(Math.Min((LoopPortGap / 2) + (index * LoopStep), mid - lo), hi - mid);
        double wide = hasLabel ? Math.Max(half, (along + (2 * LoopClear) + LoopMargin) / 2) : half;
        double depth = (LoopApproach + ((index + 1) * LoopTrack)) / (tight ? 2 : 1);
        if (hasLabel)
            depth = Math.Max(depth, (across / 2) + LoopClear);
        double sign = side is GridSide.Left or GridSide.Top ? -1 : 1;
        double edge = side switch { GridSide.Left => b.X0, GridSide.Right => b.X1, GridSide.Top => b.Y0, _ => b.Y1 };
        (double X, double Y) World(double u, double o) {
            return upright ? (edge + (sign * o), u) : (u, edge + (sign * o));
        }

        (double X, double Y)[] points;
        if (wide <= half || Math.Min(mid - wide - lo, hi - mid - wide) >= LoopCorner) {
            points = [World(mid - wide, 0), World(mid - wide, depth), World(mid + wide, depth), World(mid + wide, 0)];
        }
        else {
            depth = Math.Max(depth, LoopShoulder + (across / 2) + LoopClear);
            points = [
                World(mid - half, 0), World(mid - half, LoopShoulder), World(mid - wide, LoopShoulder), World(mid - wide, depth),
                World(mid + wide, depth), World(mid + wide, LoopShoulder), World(mid + half, LoopShoulder), World(mid + half, 0),
            ];
        }
        double reach = Math.Max(wide, along / 2);
        return new Loop { Points = points, Label = World(mid, depth), B0 = Around(World(mid - reach, 0), World(mid + reach, 0), World(mid, depth + (across / 2))) };
    }

    /// <summary>loops.ts <c>mastOn</c>: a loop on the left or right side that carries its label on a run of its own, above or below the box.</summary>
    private static Loop MastOn(in GridRect b, GridSide side, double labelWidth, double labelHeight, double at, double room, double level, bool up, bool away) {
        double d = up ? -1 : 1;
        double half = Math.Min(LoopPortGap / 2, room / 4);
        double inner = at + (d * half), outer = at - (d * half);
        double o1 = LoopApproach, o2 = LoopApproach + (2 * half);
        double far = level + (d * ((labelHeight / 2) + LoopClear));
        double length = labelWidth + (2 * LoopClear) + LoopMargin;
        (double from, double end) = away ? (o1, o2 + length) : (o2, o1 - length);
        double sign = side == GridSide.Left ? -1 : 1;
        double edge = side == GridSide.Left ? b.X0 : b.X1;
        (double X, double Y) World(double u, double o) {
            return (edge + (sign * o), u);
        }

        double first = away ? inner : outer, second = away ? outer : inner;
        return new Loop {
            Points = [
                World(first, 0), World(first, from), World(far, from), World(far, end),
                World(level, end), World(level, o1 + o2 - from), World(second, o1 + o2 - from), World(second, 0),
            ],
            Label = World(far, (from + end) / 2),
            B0 = Around(World(outer, 0), World(level, o2)),
            B1 = Around(World(level, from), World(far + (d * labelHeight / 2), end)),
            TwoBounds = true,
        };
    }

    private static bool Within(in GridRect a, in GridRect b) => a.X0 >= b.X0 && a.X1 <= b.X1 && a.Y0 >= b.Y0 && a.Y1 <= b.Y1;

    private int Load(int box, GridSide side) {
        int load = _loops[(box * 4) + (int)side];
        if (_taken[box] is { } taken) {
            foreach (TakenPort t in taken) {
                if (t.Side == side)
                    load++;
            }
        }
        return load;
    }

    /// <summary>The sides each self-loop of the box of <paramref name="p"/> is tried on: the least used first, never a title's side.</summary>
    private int LoopSides(Plan p, Span<GridSide> sides) {
        int title = _titleOf[p.S];
        var shut = (GridSide)255;
        if (title >= 0) {
            GridRect box = _boxes[p.S].R, t = _boxes[title].R;
            shut = t.Y0 - box.Y0 > box.Y1 - t.Y1 ? GridSide.Bottom : GridSide.Top;
        }
        int n = 0;
        foreach (GridSide side in (ReadOnlySpan<GridSide>)[GridSide.Left, GridSide.Right, GridSide.Top, GridSide.Bottom]) {
            if (side != shut)
                sides[n++] = side;
        }
        // Stable insertion sort by load.
        Span<int> load = stackalloc int[4];
        for (int i = 0; i < n; i++)
            load[i] = Load(p.S, sides[i]);
        for (int i = 1; i < n; i++) {
            for (int j = i; j > 0 && load[j - 1] > load[j]; j--) {
                (load[j - 1], load[j]) = (load[j], load[j - 1]);
                (sides[j - 1], sides[j]) = (sides[j], sides[j - 1]);
            }
        }
        return n;
    }

    /// <summary>The middle of the widest stretch of <paramref name="side"/> of box <paramref name="i"/> that no port is on, and its length.</summary>
    private (double At, double Length) FreeStretch(int i, GridSide side) {
        GridRect b = _boxes[i].R;
        (double lo, double hi) = side is GridSide.Left or GridSide.Right ? (b.Y0, b.Y1) : (b.X0, b.X1);
        var stops = new List<double> { lo };
        if (_taken[i] is { } taken) {
            foreach (TakenPort t in taken) {
                if (t.Side == side)
                    stops.Add(t.At);
            }
        }
        stops.Sort(1, stops.Count - 1, null);
        stops.Add(hi);
        (double At, double Length) best = ((lo + hi) / 2, 0);
        for (int k = 1; k < stops.Count; k++) {
            double length = stops[k] - stops[k - 1];
            if (length > best.Length)
                best = ((stops[k] + stops[k - 1]) / 2, length);
        }
        return best;
    }

    private bool HasPortOn(int box, GridSide side) {
        if (_taken[box] is { } taken) {
            foreach (TakenPort t in taken) {
                if (t.Side == side)
                    return true;
            }
        }
        return false;
    }

    private void Masts(Plan p, ReadOnlySpan<GridSide> sides, List<LoopTry> tries) {
        SceneBox sb = _boxes[p.S];
        GridRect box = sb.R;
        GridEdge e = _in.Edges[p.Edge];
        bool hasParent = sb.Parent >= 0;
        GridRect parent = hasParent ? _boxes[sb.Parent].R : default;
        List<double> up = LevelsOf(true), down = LevelsOf(false);
        foreach (GridSide side in sides) {
            if (side is not (GridSide.Left or GridSide.Right))
                continue;
            (double at, double room) = FreeStretch(p.S, side);
            foreach ((List<double> levels, bool isUp) in (ReadOnlySpan<(List<double>, bool)>)[(up, true), (down, false)]) {
                foreach (double level in levels) {
                    foreach (bool away in (ReadOnlySpan<bool>)[true, false]) {
                        Loop loop = MastOn(box, side, e.LabelWidth, e.LabelHeight, at, room, level, isUp, away);
                        if (!hasParent || (Within(loop.B0, parent) && Within(loop.B1, parent)))
                            tries.Add(new LoopTry { Side = side, Loop = loop, Labelled = true });
                    }
                }
            }
        }

        List<double> LevelsOf(bool isUp) {
            var values = new List<double>(Levels);
            NearLevels(p.S, isUp, values);
            for (int i = 0; i < values.Count; i++)
                values[i] += (isUp ? -1 : 1) * (Corner + 1);
            return values;
        }
    }

    private void LoopTries(Plan p, List<LoopTry> tries) {
        GridRect box = _boxes[p.S].R;
        GridEdge e = _in.Edges[p.Edge];
        Span<GridSide> sides = stackalloc GridSide[4];
        int n = LoopSides(p, sides);
        sides = sides[..n];
        if (e.HasLabel) {
            foreach (GridSide side in sides) {
                double? at = HasPortOn(p.S, side) ? FreeStretch(p.S, side).At : null;
                tries.Add(new LoopTry { Side = side, Loop = LoopOn(box, side, _loops[(p.S * 4) + (int)side], true, e.LabelWidth, e.LabelHeight, at, false), Labelled = true });
            }
            Masts(p, sides, tries);
        }
        // The sides whose widest stretch holds the loop's two ports first, stably.
        Span<GridSide> roomy = stackalloc GridSide[4];
        int r = 0;
        foreach (bool cramped in (ReadOnlySpan<bool>)[false, true]) {
            foreach (GridSide side in sides) {
                if ((FreeStretch(p.S, side).Length < LoopRoom + (2 * Slot * _loops[(p.S * 4) + (int)side])) == cramped)
                    roomy[r++] = side;
            }
        }
        foreach (GridSide side in roomy[..r]) {
            double at = FreeStretch(p.S, side).At;
            foreach (bool tight in (ReadOnlySpan<bool>)[false, true])
                tries.Add(new LoopTry { Side = side, Loop = LoopOn(box, side, _loops[(p.S * 4) + (int)side], false, 0, 0, at, tight) });
        }
    }

    /// <summary>router.ts <c>routeLoop</c>: the first of the loops of <paramref name="p"/> that is clear of every other box.</summary>
    private void RouteLoop(Plan p, List<LoopTry> tries) {
        tries.Clear();
        LoopTries(p, tries);
        int hit = -1;
        for (int k = 0; k < tries.Count && hit < 0; k++) {
            // Past the work budget, a loop is no longer checked against the boxes: the first one left is taken, with a warning.
            if (!Spend(0)) {
                _uncheckedLoops.Add(p.Edge);
                hit = k;
                break;
            }
            Loop loop = tries[k].Loop;
            if (!Blocked(loop.B0, p.S) && !(loop.TwoBounds && Blocked(loop.B1, p.S)))
                hit = k;
        }
        if (hit < 0)
            throw NotFound(p.Edge, "no side of the box has room for the loop");
        LoopTry chosen = tries[hit];
        _loops[(p.S * 4) + (int)chosen.Side]++;
        if (chosen.Labelled)
            _loopLabels[p.Edge] = chosen.Loop.Label;
        _routes[p.Edge] = new EdgeRoute { Points = chosen.Loop.Points, Source = chosen.Side, Target = chosen.Side };
    }
}
