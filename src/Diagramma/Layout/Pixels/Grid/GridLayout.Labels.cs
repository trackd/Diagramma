namespace Diagramma.Layout.Pixels.Grid;

internal sealed partial class GridLayout {
    // ---- labels.ts ----

    /// <summary>Between a label and the line or box beside it.</summary>
    private const double LabelClear = 4;
    /// <summary>v12's px default for how far an end label sits off its line.</summary>
    private const double EndAcross = 6;
    /// <summary>What a run needs beyond a label's length to carry it.</summary>
    private const double CarryRoom = 12;
    /// <summary>How far a middle label keeps from an end of its route.</summary>
    private const double Marker = 12;
    /// <summary>The least and most places tried on each side of the middle of a run.</summary>
    private const int SlideSteps = 8, MostSlideSteps = 32;
    /// <summary>How often routes are moved off labels and the labels placed again (avoid.ts <c>PASSES</c>).</summary>
    private const int Passes = 2;
    /// <summary>Room kept around a label when it is painted on the lattice (avoid.ts <c>ROOM</c>).</summary>
    private const double PaintRoom = 4;

    private (double X, double Y)?[] _labels = [], _startLabels = [], _endLabels = [];

    private static GridRect RectAt((double X, double Y) p, double width, double height) => GridRect.At(p.X, p.Y, width, height);

    // Strict, so a label of no width inside a box still overlaps it.
    private static bool Overlaps(in GridRect a, in GridRect b) => !(a.X1 <= b.X0 || b.X1 <= a.X0 || a.Y1 <= b.Y0 || b.Y1 <= a.Y0);

    /// <summary>The first of the first <paramref name="count"/> walls a label at <paramref name="p"/> would cover, or -1; -1 too once the work budget is spent.</summary>
    private int Hit(Walls walls, int count, (double X, double Y) p, double width, double height) {
        if (_work > _workLimit) {
            _unchecked = true;
            return -1;
        }
        int hit = walls.First(RectAt(p, width, height), count, out int looked);
        Spend(looked);
        return hit;
    }

    // Past the budget nothing is looked up any more, so nothing is added.
    private void AddWall(Walls walls, in GridRect rect) {
        if (_work <= _workLimit)
            Spend(walls.Add(rect));
    }

    // Set where a label takes a place without a look at what is there, as the work budget is spent.
    private bool _unchecked;
    private readonly List<int> _uncheckedLabels = [];

    /// <summary>Notes that the label of <paramref name="edge"/> stands where it was first tried, whatever is there.</summary>
    private void NoteUnchecked(int edge) {
        if (_unchecked && (_uncheckedLabels.Count == 0 || _uncheckedLabels[^1] != edge))
            _uncheckedLabels.Add(edge);
        _unchecked = false;
    }

    private static bool Upright((double X, double Y) a, (double X, double Y) b) => Math.Abs(a.X - b.X) < 0.01;

    private static (double X, double Y) Along((double X, double Y) a, (double X, double Y) b, double t) => (a.X + ((b.X - a.X) * t), a.Y + ((b.Y - a.Y) * t));

    private static double Length((double X, double Y) a, (double X, double Y) b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

    private static ReadOnlySpan<double> Fractions => [1.0 / 2, 1.0 / 4, 3.0 / 4, 1.0 / 8, 7.0 / 8];

    /// <summary>The first clear place on a run of <paramref name="points"/> or beside it, longest run first.</summary>
    private (double X, double Y)? OnRuns(ReadOnlySpan<(double X, double Y)> points, double width, double height, Walls walls, int count) {
        int runs = points.Length - 1;
        if (runs <= 0)
            return null;
        int[] order = new int[runs];
        double[] lengths = new double[runs];
        for (int k = 0; k < runs; k++) {
            order[k] = k;
            lengths[k] = Length(points[k], points[k + 1]);
        }
        Array.Sort(order, (a, b) => lengths[a] != lengths[b] ? lengths[b].CompareTo(lengths[a]) : a.CompareTo(b));
        foreach (int k in order) {
            (double X, double Y) a = points[k], b = points[k + 1];
            bool up = Upright(a, b);
            double off = ((up ? width : height) / 2) + LabelClear;
            foreach (double t in Fractions) {
                (double X, double Y) c = Along(a, b, t);
                foreach (int side in (ReadOnlySpan<int>)[0, 1, -1]) {
                    (double X, double Y) spot = up ? (c.X + (side * off), c.Y) : (c.X, c.Y + (side * off));
                    if (Hit(walls, count, spot, width, height) < 0)
                        return spot;
                }
            }
        }
        return null;
    }

    /// <summary>A clear place for a label that would sit at <paramref name="at"/>: there, on or beside a run, or moved across past each wall.</summary>
    private (double X, double Y) ClearOf(ReadOnlySpan<(double X, double Y)> points, (double X, double Y) at, bool up, double width, double height, Walls walls, int count) {
        int first = Hit(walls, count, at, width, height);
        if (first < 0)
            return at;
        if (OnRuns(points, width, height, walls, count) is { } spot)
            return spot;
        (double X, double Y) p = at;
        GridRect f = walls[first];
        bool forward = up ? p.X >= (f.X0 + f.X1) / 2 : p.Y >= (f.Y0 + f.Y1) / 2;
        for (int w = first; w >= 0; w = Hit(walls, count, p, width, height)) {
            GridRect r = walls[w];
            if (up)
                p.X = forward ? r.X1 + (width / 2) + LabelClear : r.X0 - (width / 2) - LabelClear;
            else
                p.Y = forward ? r.Y1 + (height / 2) + LabelClear : r.Y0 - (height / 2) - LabelClear;
        }
        return p;
    }

    /// <summary>The point half way along <paramref name="points"/>, and whether its run is upright.</summary>
    private static ((double X, double Y) At, bool Up) Halfway(ReadOnlySpan<(double X, double Y)> points) {
        double left = 0;
        for (int k = 0; k + 1 < points.Length; k++)
            left += Length(points[k], points[k + 1]);
        left /= 2;
        for (int k = 0; k + 1 < points.Length; k++) {
            (double X, double Y) a = points[k], b = points[k + 1];
            double run = Length(a, b);
            if (left <= run || k + 2 == points.Length)
                return (Along(a, b, run > 0 ? Math.Min(1, left / run) : 0), Upright(a, b));
            left -= run;
        }
        return (points[0], true);
    }

    /// <summary>A middle label's place on <paramref name="points"/> (labels.ts <c>middle</c>, <c>carriers</c>).</summary>
    private (double X, double Y) Middle(ReadOnlySpan<(double X, double Y)> points, double width, double height, bool slides, Walls walls, int nodes) {
        double total = 0;
        for (int k = 0; k + 1 < points.Length; k++)
            total += Length(points[k], points[k + 1]);
        var spots = new List<((double X, double Y) At, double Off, int K)>();
        double before = 0;
        for (int k = 0; k + 1 < points.Length; k++) {
            (double X, double Y) a = points[k], b = points[k + 1];
            double run = Length(a, b);
            double lo = k == 0 ? Marker : 0, hi = run - (k + 2 == points.Length ? Marker : 0);
            double need = (Upright(a, b) ? height : width) + CarryRoom;
            if (run > 0 && hi - lo >= need) {
                double mid = (lo + hi) / 2;
                spots.Add((Along(a, b, mid / run), Math.Abs(before + mid - (total / 2)), k));
            }
            before += run;
        }
        spots.Sort((x, y) => x.Off != y.Off ? x.Off.CompareTo(y.Off) : x.K.CompareTo(y.K));
        foreach (((double X, double Y) at, _, _) in spots) {
            if (Hit(walls, walls.Count, at, width, height) < 0)
                return at;
        }
        // Another label is there, and the frame leaves few runs to choose from: along the run, before one covers the other.
        for (int spot = 0; slides && spot < spots.Count; spot++) {
            int k = spots[spot].K;
            (double X, double Y) a = points[k], b = points[k + 1];
            double run = Length(a, b), reach = (Upright(a, b) ? height : width) / 2;
            double lo = reach + (k == 0 ? Marker : 0), hi = run - reach - (k + 2 == points.Length ? Marker : 0);
            int steps = Math.Clamp((int)((hi - lo) / reach), SlideSteps, MostSlideSteps);
            for (int step = 1; step <= 2 * steps; step++) {
                double to = ((lo + hi) / 2) + ((hi - lo) / 2 * ((step + 1) / 2) / steps * ((step & 1) == 1 ? 1 : -1));
                (double X, double Y) at = Along(a, b, to / run);
                if (Hit(walls, walls.Count, at, width, height) < 0)
                    return at;
            }
        }
        foreach (((double X, double Y) at, _, _) in spots) {
            if (Hit(walls, nodes, at, width, height) < 0)
                return at;
        }
        ((double X, double Y) half, bool up) = Halfway(points);
        return ClearOf(points, half, up, width, height, walls, nodes);
    }

    private static (double X, double Y) Out(GridSide side) => side switch {
        GridSide.Top => (0, -1),
        GridSide.Bottom => (0, 1),
        GridSide.Left => (-1, 0),
        _ => (1, 0),
    };

    /// <summary>Where an end label goes before it is cleared: beside the run that leaves the end through <paramref name="side"/>.</summary>
    private static (double X, double Y) BesideEnd(ReadOnlySpan<(double X, double Y)> points, GridSide side, double width, double height, double room) {
        (double X, double Y) p = points[0];
        (double dx, double dy) = Out(side);
        double deep = dx != 0 ? width : height, wide = dx != 0 ? height : width;
        double lean = 1;
        foreach ((double X, double Y) q in points) {
            if (dx != 0 ? q.Y != p.Y : q.X != p.X) {
                lean = Math.Sign(dx != 0 ? q.Y - p.Y : q.X - p.X);
                break;
            }
        }
        double across = -lean * (EndAcross + (wide / 2)), reach = room + (deep / 2);
        return dx != 0 ? (p.X + (dx * reach), p.Y + across) : (p.X + across, p.Y + (dy * reach));
    }

    /// <summary>labels.ts <c>placeLabels</c>: every edge's labels, on the routes as they are.</summary>
    private void PlaceLabels() {
        int edges = _in.Edges.Length;
        if (_labels.Length != edges) {
            _labels = new (double, double)?[edges];
            _startLabels = new (double, double)?[edges];
            _endLabels = new (double, double)?[edges];
        }
        GridRect area = Nowhere;
        for (int n = 0; n < _in.Nodes; n++)
            area = Around(area, GridRect.At(_x[n], _y[n], _in.Width[n], _in.Height[n]));
        _uncheckedLabels.Clear();
        var all = new Walls(area, _in.Nodes + edges);
        for (int n = 0; n < _in.Nodes; n++)
            AddWall(all, GridRect.At(_x[n], _y[n], _in.Width[n], _in.Height[n]));
        int nodes = all.Count;
        for (int g = 0; g < _in.Groups.Length; g++) {
            ref readonly GridGroup group = ref _in.Groups[g];
            if (group.HasTitle)
                AddWall(all, RectAt(_out.Titles[g], group.TitleWidth, group.TitleHeight));
        }
        int titles = all.Count - nodes;
        for (int e = 0; e < edges; e++) {
            ref readonly GridEdge edge = ref _in.Edges[e];
            if (!edge.HasLabel)
                continue;
            EdgeRoute route = _routes[e]!;
            (double X, double Y) at = _loopLabels[e] is { } loop
                ? ClearOf(route.Points, loop, route.Source is GridSide.Left or GridSide.Right, edge.LabelWidth, edge.LabelHeight, all, nodes)
                : Middle(route.Points, edge.LabelWidth, edge.LabelHeight, edge.Own, all, nodes);
            _labels[e] = at;
            NoteUnchecked(e);
            AddWall(all, RectAt(at, edge.LabelWidth, edge.LabelHeight));
        }
        // An end label clears the nodes and every label, but not a title: it sits at its box.
        all.Remove(nodes, nodes + titles);
        PlaceEndLabels(all);
    }

    private void PlaceEndLabels(Walls taken) {
        double room = _in.EndLabelAlong, head = _in.HeadRoom;
        (double X, double Y)[] reversed = [];
        for (int e = 0; e < _in.Edges.Length; e++) {
            ref readonly GridEdge edge = ref _in.Edges[e];
            EdgeRoute route = _routes[e]!;
            if (edge.HasStartLabel) {
                (double X, double Y) at = BesideEnd(route.Points, route.Source, edge.StartWidth, edge.StartHeight, room);
                (double X, double Y) spot = ClearOf(route.Points, at, Upright(route.Points[0], route.Points[1]), edge.StartWidth, edge.StartHeight, taken, taken.Count);
                _startLabels[e] = spot;
                NoteUnchecked(e);
                AddWall(taken, RectAt(spot, edge.StartWidth, edge.StartHeight));
            }
            if (edge.HasEndLabel) {
                if (reversed.Length < route.Points.Length)
                    reversed = new (double, double)[route.Points.Length];
                Span<(double X, double Y)> back = reversed.AsSpan(0, route.Points.Length);
                route.Points.CopyTo(back);
                back.Reverse();
                (double X, double Y) at = BesideEnd(back, route.Target, edge.EndWidth, edge.EndHeight, room + head);
                (double X, double Y) spot = ClearOf(back, at, Upright(back[0], back[1]), edge.EndWidth, edge.EndHeight, taken, taken.Count);
                _endLabels[e] = spot;
                NoteUnchecked(e);
                AddWall(taken, RectAt(spot, edge.EndWidth, edge.EndHeight));
            }
        }
    }

    // ---- avoid.ts ----

    private void PaintLabels() {
        Lattice l = _l!;
        Array.Clear(l.LabelH);
        Array.Clear(l.LabelV);
        for (int e = 0; e < _in.Edges.Length; e++) {
            ref readonly GridEdge edge = ref _in.Edges[e];
            Paint(l, _labels[e], edge.HasLabel, edge.LabelWidth, edge.LabelHeight, e + 1);
            Paint(l, _startLabels[e], edge.HasStartLabel, edge.StartWidth, edge.StartHeight, e + 1);
            Paint(l, _endLabels[e], edge.HasEndLabel, edge.EndWidth, edge.EndHeight, e + 1);
        }

        static void Paint(Lattice l, (double X, double Y)? at, bool has, double width, double height, int value) {
            if (!has || at is not { } p)
                return;
            GridRect b = RectAt(p, width, height);
            PaintLabel(l, new GridRect(b.X0 - PaintRoom, b.Y0 - PaintRoom, b.X1 + PaintRoom, b.Y1 + PaintRoom), value);
        }
    }

    private bool CrossesLabel(Plan p) {
        Lattice l = _l!;
        if (p.Path is not { } path)
            return false;
        for (int k = 0; k + 1 < path.Count; k++) {
            int a = path[k], b = path[k + 1];
            int label = (IsLevel(l, a, b) ? l.LabelH : l.LabelV)[ArcOf(l, a, b)];
            if (label != 0 && label != p.Edge + 1)
                return true;
        }
        return false;
    }

    /// <summary>avoid.ts <c>avoidLabels</c>: moves routes off the labels of other edges, in at most <see cref="Passes"/> passes.</summary>
    private void AvoidLabels() {
        if (_l is null)
            return;
        var moved = new List<Plan>();
        for (int pass = 0; ; pass++) {
            PaintLabels();
            moved.Clear();
            foreach (Plan p in _order) {
                if (CrossesLabel(p))
                    moved.Add(p);
            }
            if (moved.Count == 0)
                return;
            if (pass == Passes) {
                int more = moved.Count - 1;
                Warn(GridDiagnostic.RouteThroughLabel, string.Concat(
                    "The grid layout found no way around a label: edge \"", EdgeId(moved[0].Edge), "\"",
                    more > 0 ? string.Concat(" and ", more.ToString(CultureInfo.InvariantCulture), " more") : "",
                    " runs through the label of another edge."));
                return;
            }
            foreach (Plan p in moved) {
                Withdrawn old = Withdraw(p);
                if (!RoutePlan(p))
                    Reinstate(p, old);
            }
            PlaceLabels();
        }
    }

    // ---- grid.ts frameDrawing ----

    /// <summary>Moves the drawing so it starts at the padding, sizes it to hold every box, route and label, and writes the result.</summary>
    private void FrameDrawing() {
        int nodes = _in.Nodes, groups = _in.Groups.Length, edges = _in.Edges.Length;
        double pad = _in.Padding;
        double x0 = double.PositiveInfinity, y0 = double.PositiveInfinity, x1 = double.NegativeInfinity, y1 = double.NegativeInfinity;
        void Take(in GridRect r) {
            x0 = Math.Min(x0, r.X0);
            y0 = Math.Min(y0, r.Y0);
            x1 = Math.Max(x1, r.X1);
            y1 = Math.Max(y1, r.Y1);
        }
        for (int n = 0; n < nodes; n++)
            Take(GridRect.At(_x[n], _y[n], _in.Width[n], _in.Height[n]));
        for (int g = 0; g < groups; g++)
            Take(_out.GroupBoxes[g]);
        for (int g = 0; g < groups; g++) {
            if (_in.Groups[g].HasTitle)
                Take(RectAt(_out.Titles[g], _in.Groups[g].TitleWidth, _in.Groups[g].TitleHeight));
        }
        for (int e = 0; e < edges; e++) {
            ref readonly GridEdge edge = ref _in.Edges[e];
            foreach ((double X, double Y) p in _routes[e]!.Points)
                Take(new GridRect(p.X, p.Y, p.X, p.Y));
            if (edge.HasLabel && _labels[e] is { } l)
                Take(RectAt(l, edge.LabelWidth, edge.LabelHeight));
            if (edge.HasStartLabel && _startLabels[e] is { } s)
                Take(RectAt(s, edge.StartWidth, edge.StartHeight));
            if (edge.HasEndLabel && _endLabels[e] is { } t)
                Take(RectAt(t, edge.EndWidth, edge.EndHeight));
        }
        double dx = 0, dy = 0;
        if (x0 > x1) {
            _out.Width = _out.Height = 2 * pad;
        }
        else {
            dx = pad - x0;
            dy = pad - y0;
            _out.Width = x1 - x0 + (2 * pad);
            _out.Height = y1 - y0 + (2 * pad);
        }
        int items = _in.Items;
        _out.X = new double[items];
        _out.Y = new double[items];
        for (int i = 0; i < items; i++) {
            _out.X[i] = _x[i] + dx;
            _out.Y[i] = _y[i] + dy;
        }
        for (int g = 0; g < groups; g++) {
            GridRect b = _out.GroupBoxes[g];
            _out.GroupBoxes[g] = new GridRect(b.X0 + dx, b.Y0 + dy, b.X1 + dx, b.Y1 + dy);
            _out.Titles[g] = (_out.Titles[g].X + dx, _out.Titles[g].Y + dy);
        }
        _out.RouteStart = new int[edges];
        _out.RouteCount = new int[edges];
        _out.SourceSide = new GridSide[edges];
        _out.TargetSide = new GridSide[edges];
        _out.Labels = new (double, double)?[edges];
        _out.StartLabels = new (double, double)?[edges];
        _out.EndLabels = new (double, double)?[edges];
        static (double X, double Y)? Move((double X, double Y)? p, double dx, double dy) {
            return p is { } q ? (q.X + dx, q.Y + dy) : null;
        }

        for (int e = 0; e < edges; e++) {
            EdgeRoute route = _routes[e]!;
            _out.RouteStart[e] = _out.Points.Count;
            _out.RouteCount[e] = route.Points.Length;
            foreach ((double X, double Y) p in route.Points)
                _out.Points.Add((p.X + dx, p.Y + dy));
            _out.SourceSide[e] = route.Source;
            _out.TargetSide[e] = route.Target;
            if (_labels.Length > 0) {
                _out.Labels[e] = Move(_labels[e], dx, dy);
                _out.StartLabels[e] = Move(_startLabels[e], dx, dy);
                _out.EndLabels[e] = Move(_endLabels[e], dx, dy);
            }
        }
    }

    // ---- check.ts ----

    private static void NonNegative(double value, string label) {
        if (!double.IsFinite(value) || value < 0)
            throw new ArgumentOutOfRangeException(nameof(value), value, string.Concat("layout: ", label, " must be a finite number >= 0, got ", value.ToString(CultureInfo.InvariantCulture)));
    }

    /// <summary>check.ts <c>checkGridGraph</c>, for what an input by index can get wrong.</summary>
    private static void Check(GridInput input) {
        int items = input.Items;
        if (input.Width.Length < input.Nodes || input.Height.Length < input.Nodes || input.Parent.Length < items)
            throw new ArgumentException("layout: the grid input's arrays are shorter than its items", nameof(input));
        for (int n = 0; n < input.Nodes; n++) {
            NonNegative(input.Width[n], "width of a node");
            NonNegative(input.Height[n], "height of a node");
        }
        for (int i = 0; i < items; i++) {
            if (input.Parent[i] < -1 || input.Parent[i] >= input.Groups.Length)
                throw new ArgumentException("layout: an item's parent is no group", nameof(input));
        }
        foreach (GridGroup g in input.Groups) {
            NonNegative(g.PadLeft, "padding of a group");
            NonNegative(g.PadTop, "padding of a group");
            NonNegative(g.PadRight, "padding of a group");
            NonNegative(g.PadBottom, "padding of a group");
            if (g.HasTitle) {
                NonNegative(g.TitleWidth, "title width of a group");
                NonNegative(g.TitleHeight, "title height of a group");
            }
        }
        foreach (GridEdge e in input.Edges) {
            if ((uint)e.Source >= (uint)items || (uint)e.Target >= (uint)items)
                throw new ArgumentException("layout: an edge has an unknown end", nameof(input));
            if (e.HasLabel) {
                NonNegative(e.LabelWidth, "label width of an edge");
                NonNegative(e.LabelHeight, "label height of an edge");
            }
            if (e.HasStartLabel) {
                NonNegative(e.StartWidth, "label width of an edge");
                NonNegative(e.StartHeight, "label height of an edge");
            }
            if (e.HasEndLabel) {
                NonNegative(e.EndWidth, "label width of an edge");
                NonNegative(e.EndHeight, "label height of an edge");
            }
        }
        NonNegative(input.Padding, "diagramPadding");
        NonNegative(input.HeadRoom, "headRoom");
    }

    // ---- curve.ts ----

    /// <summary>v12's <c>grid.edgeCornerRadius</c> default.</summary>
    internal const double DefaultCornerRadius = 5;

    /// <summary>
    /// The curve <c>grid.curve</c> names (curve.ts <c>gridCurve</c>): rounded when it is unset; any other name draws rounded and
    /// sets <paramref name="unknown"/>, for <c>CURVE_UNKNOWN</c>.
    /// </summary>
    internal static EdgeCurve CurveOf(ReadOnlySpan<char> name, bool set, out bool unknown) {
        unknown = false;
        if (!set)
            return EdgeCurve.RoundedStep;
        if (name is "rounded")
            return EdgeCurve.RoundedStep;
        if (ThemeReader.ParseCurve(name) is { } curve)
            // A route may pass boxes of other rows: its crossing stays in the gap it was given.
            return PixelEdges.IsStep(curve) ? EdgeCurve.Step : curve;
        unknown = true;
        return EdgeCurve.RoundedStep;
    }

    /// <summary><c>grid.edgeCornerRadius</c>: a finite length of at least 0, else v12's 5.</summary>
    internal static double CornerRadiusOf(double? value) => value is { } v && double.IsFinite(v) && v >= 0 ? v : DefaultCornerRadius;
}
