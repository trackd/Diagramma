namespace Diagramma.Layout.Pixels.Grid;

internal sealed partial class GridLayout {
    // ---- scene.ts ----

    private enum BoxKind : byte { Node, Group, Title }

    private struct SceneBox {
        internal GridRect R;
        internal BoxKind Kind;
        /// <summary>The scene index of the group around it, or -1; a title's is its own group.</summary>
        internal int Parent;
        internal int Item;
    }

    /// <summary>The room a route keeps from a group's title (scene.ts <c>TITLE_ROOM</c>).</summary>
    private const double TitleRoom = 6;

    private SceneBox[] _boxes = [];
    /// <summary>An item's scene index.</summary>
    private int[] _at = [];
    /// <summary>A titled group's title, by the group's scene index, or -1.</summary>
    private int[] _titleOf = [];
    /// <summary>The scene indices directly in each group (by scene index), and at the top level (the last list).</summary>
    private List<int>[] _sceneChildren = [];

    private void BuildScene() {
        int groups = _in.Groups.Length, nodes = _in.Nodes;
        var boxes = new List<SceneBox>((groups * 2) + nodes);
        _at = new int[_in.Items];
        int[] outer = new int[groups];
        StableByDepth(outer, descending: false);
        int Up(int item) {
            return Container(item) is int g and >= 0 ? _at[nodes + g] : -1;
        }

        var top = new List<int>();
        var children = new Dictionary<int, List<int>>();
        void Child(int up, int index) {
            if (up < 0)
                top.Add(index);
            else
                children[up].Add(index);
        }
        foreach (int g in outer) {
            int item = nodes + g;
            int up = Up(item);
            _at[item] = boxes.Count;
            Child(up, boxes.Count);
            children[boxes.Count] = [];
            boxes.Add(new SceneBox { R = GridRect.At(_x[item], _y[item], _sizeW[item], _sizeH[item]), Kind = BoxKind.Group, Parent = up, Item = item });
        }
        var titles = new List<(int Group, int Title)>();
        foreach (int g in outer) {
            ref readonly GridGroup group = ref _in.Groups[g];
            if (!group.HasTitle)
                continue;
            int at = _at[nodes + g];
            GridRect gb = boxes[at].R;
            var t = GridRect.At(_out.Titles[g].X, _out.Titles[g].Y, group.TitleWidth, group.TitleHeight);
            var wall = new GridRect(Math.Max(gb.X0, t.X0 - TitleRoom), Math.Max(gb.Y0, t.Y0 - TitleRoom), Math.Min(gb.X1, t.X1 + TitleRoom), Math.Min(gb.Y1, t.Y1 + TitleRoom));
            titles.Add((at, boxes.Count));
            boxes.Add(new SceneBox { R = wall, Kind = BoxKind.Title, Parent = at, Item = nodes + g });
        }
        for (int n = 0; n < nodes; n++) {
            int up = Up(n);
            _at[n] = boxes.Count;
            Child(up, boxes.Count);
            boxes.Add(new SceneBox { R = GridRect.At(_x[n], _y[n], _in.Width[n], _in.Height[n]), Kind = BoxKind.Node, Parent = up, Item = n });
        }
        _boxes = boxes.ToArray();
        _titleOf = new int[_boxes.Length];
        Array.Fill(_titleOf, -1);
        foreach ((int g, int t) in titles)
            _titleOf[g] = t;
        _sceneChildren = new List<int>[_boxes.Length + 1];
        foreach ((int key, List<int> list) in children)
            _sceneChildren[key] = list;
        _sceneChildren[_boxes.Length] = top;
    }

    /// <summary>Whether group <paramref name="group"/> is around scene box <paramref name="i"/>.</summary>
    private bool IsAround(int group, int i) {
        for (int p = _boxes[i].Parent; p >= 0; p = _boxes[p].Parent) {
            if (p == group)
                return true;
        }
        return false;
    }

    // ---- lines.ts ----

    internal const double Corner = 6, Clear = 22, Stub = 18, Lane = 12, Slot = 8, Apart = 24, Near = 2;
    private const int Outer = 2;

    private struct Track {
        internal bool Upright, Solid, Rays;
        internal double At, Lo, Hi;
    }

    private sealed class Demand {
        internal int Degree;
        internal readonly List<double> Offsets = [];
        internal readonly List<double> Xs = [], Ys = [];
    }

    private static List<(double Lo, double Hi)> Merged(List<(double Lo, double Hi)> spans) {
        WorkWatch.Check();
        spans.Sort((a, b) => a.Lo != b.Lo ? a.Lo.CompareTo(b.Lo) : a.Hi.CompareTo(b.Hi));
        var output = new List<(double, double)>(spans.Count);
        foreach ((double lo, double hi) in spans) {
            if (output.Count > 0 && lo <= output[^1].Item2)
                output[^1] = (output[^1].Item1, Math.Max(output[^1].Item2, hi));
            else
                output.Add((lo, hi));
        }
        return output;
    }

    private static void Lanes(double lo, double hi, bool coarse, List<double> output) {
        double half = (hi - lo) / 2;
        if (half <= 0)
            return;
        double off = Math.Min(Lane, half - Clear);
        if (!coarse && off >= Slot) {
            output.Add(lo + half - off);
            output.Add(lo + half);
            output.Add(lo + half + off);
        }
        else {
            output.Add(lo + half);
        }
    }

    private static void OuterLanes(double edge, int dir, double? limit, int count, List<double> output) {
        double bound = limit is { } l ? ((l - edge) * dir) - Corner : double.PositiveInfinity;
        for (int k = 0; k < count; k++) {
            double off = Clear + (k * Lane);
            if (off <= bound)
                output.Add(edge + (dir * off));
            else if (k == 0 && bound >= Lane)
                output.Add(edge + (dir * bound));
        }
    }

    private static (double Lo, double Hi) SpanOf(in GridRect r, bool x) => x ? (r.X0, r.X1) : (r.Y0, r.Y1);

    private void GapLanes(List<int> items, bool x, (double Lo, double Hi)? limit, (double Lo, double Hi) along, bool coarse, List<Track> output) {
        var spans = new List<(double, double)>(items.Count);
        foreach (int i in items)
            spans.Add(SpanOf(_boxes[i].R, x));
        List<(double Lo, double Hi)> m = Merged(spans);
        if (m.Count == 0)
            return;
        var at = new List<double>();
        for (int i = 1; i < m.Count; i++)
            Lanes(m[i - 1].Hi, m[i].Lo, coarse, at);
        int count = coarse ? 1 : Outer;
        OuterLanes(m[0].Lo, -1, limit?.Lo, count, at);
        OuterLanes(m[^1].Hi, 1, limit?.Hi, count, at);
        foreach (double v in at)
            output.Add(new Track { Upright = x, At = v, Lo = along.Lo, Hi = along.Hi, Solid = true });
    }

    private void BandLanes(List<int> items, bool x, bool coarse, List<Track> output) {
        var sorted = new List<int>(items);
        sorted.Sort((a, b) => SpanOf(_boxes[a].R, !x).Lo.CompareTo(SpanOf(_boxes[b].R, !x).Lo));
        var band = new List<(double, double)>();
        double start = 0, end = double.NegativeInfinity;
        var at = new List<double>();
        void Flush() {
            List<(double Lo, double Hi)> m = Merged(band);
            for (int i = 1; i < m.Count; i++) {
                at.Clear();
                Lanes(m[i - 1].Hi, m[i].Lo, coarse, at);
                foreach (double v in at)
                    output.Add(new Track { Upright = x, At = v, Lo = start, Hi = end, Solid = true, Rays = true });
            }
        }
        foreach (int i in sorted) {
            (double lo, double hi) = SpanOf(_boxes[i].R, !x);
            if (lo > end) {
                Flush();
                band.Clear();
                start = lo;
            }
            band.Add(SpanOf(_boxes[i].R, x));
            end = Math.Max(end, hi);
        }
        Flush();
    }

    private static void Slots(double lo, double hi, Demand demand, List<double> more, bool coarse, List<double> output) {
        double mid = (lo + hi) / 2, room = ((hi - lo) / 2) - Corner;
        output.Add(mid);
        output.AddRange(more);
        if (!coarse && demand.Degree > 1 && room >= Slot) {
            double o = room >= Apart ? Apart : Slot;
            output.Add(mid - o);
            output.Add(mid + o);
            if (demand.Degree > 3 && room >= 2 * o) {
                output.Add(mid - (2 * o));
                output.Add(mid + (2 * o));
            }
        }
        foreach (double o in demand.Offsets) {
            if (Math.Abs(o) <= room)
                output.Add(mid + o);
        }
    }

    private static double[] OrderedLines(List<double> must, List<double> may) {
        var all = new List<(double V, bool Needed)>(must.Count + may.Count);
        foreach (double v in must)
            all.Add((v, true));
        foreach (double v in may)
            all.Add((v, false));
        all.Sort((a, b) => a.V != b.V ? a.V.CompareTo(b.V) : b.Needed.CompareTo(a.Needed));
        var output = new List<double>(all.Count);
        var kept = new List<bool>(all.Count);
        foreach ((double v, bool needed) in all) {
            int last = output.Count - 1;
            if (needed) {
                if (last >= 0 && output[last] == v)
                    continue;
                if (last >= 0 && !kept[last] && v - output[last] < Near) {
                    output.RemoveAt(last);
                    kept.RemoveAt(last);
                }
            }
            else if (last >= 0 && v - output[last] < Near) {
                continue;
            }

            output.Add(v);
            kept.Add(needed);
        }
        return output.ToArray();
    }

    /// <summary>lines.ts <c>lineOf</c>: the line of sorted <paramref name="a"/> that stands for <paramref name="v"/>, or -1.</summary>
    private static int LineOf(double[] a, double v) {
        int i = LowerBound(a, v);
        if (i < a.Length && a[i] == v)
            return i;
        int before = i > 0 && v - a[i - 1] < Near ? i - 1 : -1;
        int after = i < a.Length && a[i] - v < Near ? i : -1;
        if (before >= 0 && after >= 0)
            return v - a[before] <= a[after] - v ? before : after;
        return Math.Max(before, after);
    }

    private static int LowerBound(ReadOnlySpan<double> a, double v) {
        int lo = 0, hi = a.Length;
        while (lo < hi) {
            int mid = (lo + hi) >> 1;
            if (a[mid] < v)
                lo = mid + 1;
            else
                hi = mid;
        }
        return lo;
    }

    private (double[] Xs, double[] Ys, List<Track> Tracks) LatticeLines(Dictionary<int, Demand> demands, bool coarse) {
        var tracks = new List<Track>();
        var mustX = new List<double>();
        var mustY = new List<double>();
        var slots = new List<double>();
        foreach ((int i, Demand demand) in demands) {
            GridRect b = _boxes[i].R;
            bool solid = _boxes[i].Kind == BoxKind.Group;
            slots.Clear();
            Slots(b.X0, b.X1, demand, demand.Xs, coarse, slots);
            foreach (double at in slots) {
                tracks.Add(new Track { Upright = true, At = at, Lo = b.Y0, Hi = b.Y1, Solid = solid, Rays = true });
                mustX.Add(at);
            }
            slots.Clear();
            Slots(b.Y0, b.Y1, demand, demand.Ys, coarse, slots);
            foreach (double at in slots) {
                tracks.Add(new Track { Upright = false, At = at, Lo = b.X0, Hi = b.X1, Solid = solid, Rays = true });
                mustY.Add(at);
            }
        }
        int fixedCount = tracks.Count;
        // titleLanes
        for (int g = 0; g < _boxes.Length; g++) {
            if (_titleOf[g] < 0)
                continue;
            GridRect gb = _boxes[g].R, t = _boxes[_titleOf[g]].R;
            foreach (double at in (ReadOnlySpan<double>)[t.X0 - Near, t.X1 + Near]) {
                if (at < gb.X0 + Corner || at > gb.X1 - Corner)
                    continue;
                tracks.Add(new Track { Upright = true, At = at, Lo = gb.Y0, Hi = gb.Y1, Solid = true, Rays = true });
            }
        }
        for (int c = 0; c < _sceneChildren.Length; c++) {
            if (_sceneChildren[c] is not { } items)
                continue;
            bool own = c < _boxes.Length;
            foreach (bool x in (ReadOnlySpan<bool>)[true, false]) {
                (double, double) along = own ? SpanOf(_boxes[c].R, !x) : (double.NegativeInfinity, double.PositiveInfinity);
                GapLanes(items, x, own ? SpanOf(_boxes[c].R, x) : null, along, coarse, tracks);
                BandLanes(items, x, coarse, tracks);
            }
        }
        var mayX = new List<double>();
        var mayY = new List<double>();
        for (int k = fixedCount; k < tracks.Count; k++)
            (tracks[k].Upright ? mayX : mayY).Add(tracks[k].At);
        return (OrderedLines(mustX, mayX), OrderedLines(mustY, mayY), tracks);
    }

    // ---- lattice.ts ----

    private struct Wall {
        internal double Lo, Hi, From, To;
        internal int Owner;
    }

    private sealed class Line {
        internal double At;
        internal List<(double Lo, double Hi)> Spans = [];
        internal List<Wall> Groups = [];
    }

    internal sealed class Lattice {
        internal int Count;
        internal double[] X = [], Y = [];
        internal int[] Next = [];
        internal int[] BoxH = [], BoxV = [], LabelH = [], LabelV = [];
        internal ushort[] UsedH = [], UsedV = [], LevelAt = [], UprightAt = [];
        internal double[] RowAt = [], ColumnAt = [];
        internal int[][] RowOn = [], ColumnOn = [];
    }

    private static Wall WallOf(in SceneBox b, int i, bool upright) => upright
        ? new Wall { Lo = b.R.Y0, Hi = b.R.Y1, From = b.R.X0, To = b.R.X1, Owner = i + 1 }
        : new Wall { Lo = b.R.X0, Hi = b.R.X1, From = b.R.Y0, To = b.R.Y1, Owner = i + 1 };

    /// <summary>The open lines of one direction, or null when they cost more work than is left.</summary>
    private List<Line>? OpenLines(double[] at, List<Track> all, bool upright, (double Lo, double Hi) extent) {
        WorkWatch.Check();
        var tracks = new List<Track>?[at.Length];
        foreach (Track t in all) {
            int k = t.Upright == upright ? LineOf(at, t.At) : -1;
            if (k >= 0)
                (tracks[k] ??= []).Add(t);
        }
        // Solids and groups by where they start across the lines, swept once in line order.
        var solids = new List<Wall>();
        var groups = new List<Wall>();
        for (int i = 0; i < _boxes.Length; i++)
            (_boxes[i].Kind == BoxKind.Group ? groups : solids).Add(WallOf(_boxes[i], i, upright));
        solids.Sort((a, b) => a.From.CompareTo(b.From));
        groups.Sort((a, b) => a.From.CompareTo(b.From));
        var activeSolids = new List<Wall>();
        var activeGroups = new List<Wall>();
        int nextSolid = 0, nextGroup = 0;
        var lines = new List<Line>(at.Length);
        var blocked = new List<Wall>();
        var spans = new List<(double, double)>();
        for (int k = 0; k < at.Length; k++) {
            double v = at[k];
            while (nextSolid < solids.Count && solids[nextSolid].From <= v)
                activeSolids.Add(solids[nextSolid++]);
            while (nextGroup < groups.Count && groups[nextGroup].From <= v)
                activeGroups.Add(groups[nextGroup++]);
            activeSolids.RemoveAll(w => w.To < v);
            activeGroups.RemoveAll(w => w.To < v);
            if (!Spend(activeSolids.Count + activeGroups.Count + 1))
                return null;
            blocked.Clear();
            blocked.AddRange(activeSolids);
            // The walls in the order they were given, then by where they start along the line (stable, as lattice.ts sorts).
            blocked.Sort((a, b) => a.Lo != b.Lo ? a.Lo.CompareTo(b.Lo) : a.Owner.CompareTo(b.Owner));
            spans.Clear();
            if (tracks[k] is { } list) {
                if (!Spend((long)list.Count * (blocked.Count + 1)))
                    return null;
                foreach (Track t in list) {
                    if (t.Solid)
                        Outside(Math.Max(t.Lo, extent.Lo), Math.Min(t.Hi, extent.Hi), blocked, spans);
                    if (t.Rays)
                        Rays(t, blocked, extent, spans);
                }
            }
            var line = new Line { At = v };
            foreach ((double lo, double hi) in Merged(spans)) {
                if (hi > lo)
                    line.Spans.Add((lo, hi));
            }
            line.Groups.AddRange(activeGroups);
            line.Groups.Sort((a, b) => a.Owner.CompareTo(b.Owner));
            lines.Add(line);
        }
        return lines;
    }

    private static void Outside(double lo, double hi, List<Wall> solids, List<(double, double)> output) {
        double from = lo;
        foreach (Wall s in solids) {
            if (s.Hi <= from || s.Hi <= s.Lo)
                continue;
            if (s.Lo >= hi)
                break;
            if (s.Lo > from)
                output.Add((from, s.Lo));
            from = s.Hi;
        }
        if (hi > from)
            output.Add((from, hi));
    }

    private static void Rays(in Track t, List<Wall> solids, (double Lo, double Hi) extent, List<(double, double)> output) {
        double up = extent.Hi, down = extent.Lo;
        foreach (Wall s in solids) {
            if (s.Hi <= s.Lo)
                continue;
            if (s.Hi > t.Hi)
                up = Math.Min(up, Math.Max(t.Hi, s.Lo));
            if (s.Lo < t.Lo)
                down = Math.Max(down, Math.Min(t.Lo, s.Hi));
        }
        output.Add((t.Hi, up));
        output.Add((down, t.Lo));
    }

    private static int SpanAt(List<(double Lo, double Hi)> spans, double v) {
        int lo = 0, hi = spans.Count - 1;
        while (lo <= hi) {
            int mid = (lo + hi) >> 1;
            if (v < spans[mid].Lo)
                hi = mid - 1;
            else if (v > spans[mid].Hi)
                lo = mid + 1;
            else
                return mid;
        }
        return -1;
    }

    private sealed class Crossings {
        internal readonly List<double> X = [], Y = [];
        internal readonly Dictionary<(double, double), int> Ids = [];
        internal List<int>[] Rows = [], Columns = [];
        /// <summary>Lists for <see cref="Rows"/> and <see cref="Columns"/>, kept with their capacity for the next lattice.</summary>
        private readonly List<List<int>> _lists = [];

        /// <summary>Empty, with <paramref name="rows"/> and <paramref name="columns"/> empty lists; capacities stay from the last lattice.</summary>
        internal void Reset(int rows, int columns) {
            X.Clear();
            Y.Clear();
            Ids.Clear();
            while (_lists.Count < rows + columns)
                _lists.Add([]);
            Rows = new List<int>[rows];
            Columns = new List<int>[columns];
            for (int k = 0; k < rows + columns; k++) {
                _lists[k].Clear();
                (k < rows ? Rows : Columns)[k < rows ? k : k - rows] = _lists[k];
            }
        }

        internal int At(double x, double y) {
            if (!Ids.TryGetValue((y, x), out int id)) {
                id = X.Count;
                Ids.Add((y, x), id);
                X.Add(x);
                Y.Add(y);
            }
            return id;
        }
    }

    private static void OwnCrossings(Crossings c, Line line, bool upright, List<int> list) {
        void Add(double v) {
            list.Add(upright ? c.At(line.At, v) : c.At(v, line.At));
        }

        foreach ((double lo, double hi) in line.Spans) {
            Add(lo);
            Add(hi);
            foreach (Wall g in line.Groups) {
                if (g.Lo > lo && g.Lo < hi)
                    Add(g.Lo);
                if (g.Hi > lo && g.Hi < hi)
                    Add(g.Hi);
            }
        }
    }

    private bool Meet(Crossings c, List<Line> rows, List<Line> columns, int most) {
        double[] ys = new double[rows.Count];
        for (int j = 0; j < rows.Count; j++)
            ys[j] = rows[j].At;
        for (int i = 0; i < columns.Count; i++) {
            if (c.X.Count > most)
                continue;
            Line column = columns[i];
            foreach ((double lo, double hi) in column.Spans) {
                int j = LowerBound(ys, lo);
                for (; j < rows.Count && ys[j] <= hi; j++) {
                    if (!Spend(1))
                        return false;
                    if (SpanAt(rows[j].Spans, column.At) < 0)
                        continue;
                    int id = c.At(column.At, ys[j]);
                    c.Rows[j].Add(id);
                    c.Columns[i].Add(id);
                }
            }
        }
        return true;
    }

    private static int OwnerAt(Line line, double v) {
        int owner = 0;
        foreach (Wall g in line.Groups) {
            if (g.Lo <= v && v <= g.Hi)
                owner = g.Owner;
        }
        return owner;
    }

    private static (double[] At, int[][] On) Link(Lattice l, List<Line> lines, List<int>[] lists, int forward) {
        double[] along = forward == 0 ? l.X : l.Y;
        int[] box = forward == 0 ? l.BoxH : l.BoxV;
        int[][] on = new int[lines.Count][];
        double[] at = new double[lines.Count];
        var seen = new HashSet<int>();
        for (int k = 0; k < lines.Count; k++) {
            Line line = lines[k];
            at[k] = line.At;
            seen.Clear();
            var ids = new List<int>(lists[k].Count);
            foreach (int id in lists[k]) {
                if (seen.Add(id))
                    ids.Add(id);
            }
            // Stable by position, as a typed array's sort of the insertion order.
            int[] sorted = ids.ToArray();
            int[] keys = new int[sorted.Length];
            for (int i = 0; i < keys.Length; i++)
                keys[i] = i;
            Array.Sort(keys, (a, b) => along[sorted[a]] != along[sorted[b]] ? along[sorted[a]].CompareTo(along[sorted[b]]) : a.CompareTo(b));
            int[] ordered = new int[sorted.Length];
            for (int i = 0; i < keys.Length; i++)
                ordered[i] = sorted[keys[i]];
            for (int i = 0; i + 1 < ordered.Length; i++) {
                int a = ordered[i], b = ordered[i + 1];
                int s = SpanAt(line.Spans, along[a]);
                if (s < 0 || line.Spans[s].Hi < along[b])
                    continue;
                l.Next[(a * 4) + forward] = b;
                l.Next[(b * 4) + forward + 2] = a;
                box[a] = OwnerAt(line, (along[a] + along[b]) / 2);
            }
            on[k] = ordered;
        }
        return (at, on);
    }

    [ThreadStatic]
    private static Crossings? t_crossings;

    /// <summary>The lattice on the lines, or null when it would have more than <paramref name="most"/> crossings or cost too much work.</summary>
    private Lattice? BuildLattice((double[] Xs, double[] Ys, List<Track> Tracks) lines, int most) {
        (double Lo, double Hi) ex = (lines.Xs.Length > 0 ? lines.Xs[0] : 0, lines.Xs.Length > 0 ? lines.Xs[^1] : 0);
        (double Lo, double Hi) ey = (lines.Ys.Length > 0 ? lines.Ys[0] : 0, lines.Ys.Length > 0 ? lines.Ys[^1] : 0);
        foreach (SceneBox b in _boxes) {
            ex = (Math.Min(ex.Lo, b.R.X0), Math.Max(ex.Hi, b.R.X1));
            ey = (Math.Min(ey.Lo, b.R.Y0), Math.Max(ey.Hi, b.R.Y1));
        }
        if (OpenLines(lines.Xs, lines.Tracks, true, ey) is not { } columns || OpenLines(lines.Ys, lines.Tracks, false, ex) is not { } rows)
            return null;
        // One per thread, reused: the crossing table grows to the largest lattice once rather than on every lattice.
        Crossings c = t_crossings ??= new Crossings();
        c.Reset(rows.Count, columns.Count);
        for (int k = 0; k < rows.Count; k++)
            OwnCrossings(c, rows[k], false, c.Rows[k]);
        for (int k = 0; k < columns.Count; k++)
            OwnCrossings(c, columns[k], true, c.Columns[k]);
        if (!Meet(c, rows, columns, most))
            return null;
        int count = c.X.Count;
        if (count > most)
            return null;
        var l = new Lattice {
            Count = count,
            X = c.X.ToArray(),
            Y = c.Y.ToArray(),
            Next = new int[count * 4],
            BoxH = new int[count],
            BoxV = new int[count],
            LabelH = new int[count],
            LabelV = new int[count],
            UsedH = new ushort[count],
            UsedV = new ushort[count],
            LevelAt = new ushort[count],
            UprightAt = new ushort[count],
        };
        Array.Fill(l.Next, -1);
        (l.RowAt, l.RowOn) = Link(l, rows, c.Rows, 0);
        (l.ColumnAt, l.ColumnOn) = Link(l, columns, c.Columns, 1);
        return l;
    }

    private static bool IsLevel(Lattice l, int a, int b) => l.Y[a] == l.Y[b];

    private static int ArcOf(Lattice l, int a, int b) => l.X[a] < l.X[b] || l.Y[a] < l.Y[b] ? a : b;

    private static void PaintLines(Lattice l, bool rows, double acrossLo, double acrossHi, double alongLo, double alongHi, int value) {
        double[] index = rows ? l.RowAt : l.ColumnAt;
        int[][] on = rows ? l.RowOn : l.ColumnOn;
        int forward = rows ? 0 : 1;
        double[] along = rows ? l.X : l.Y;
        int[] label = rows ? l.LabelH : l.LabelV;
        for (int k = LowerBound(index, acrossLo); k < index.Length && index[k] <= acrossHi; k++) {
            foreach (int v in on[k]) {
                int to = l.Next[(v * 4) + forward];
                if (to >= 0 && along[v] < alongHi && along[to] > alongLo)
                    label[v] = value;
            }
        }
    }

    private static void PaintLabel(Lattice l, in GridRect r, int value) {
        PaintLines(l, true, r.Y0, r.Y1, r.X0, r.X1, value);
        PaintLines(l, false, r.X0, r.X1, r.Y0, r.Y1, value);
    }

    private static int CrossingOn(Lattice l, bool rows, int k, double v) {
        double[] along = rows ? l.X : l.Y;
        int[] ids = rows ? l.RowOn[k] : l.ColumnOn[k];
        int lo = 0, hi = ids.Length;
        while (lo < hi) {
            int mid = (lo + hi) >> 1;
            if (along[ids[mid]] < v)
                lo = mid + 1;
            else
                hi = mid;
        }
        return lo < ids.Length && along[ids[lo]] == v ? ids[lo] : -1;
    }

    private static void Mark(Lattice l, List<int> path, int by) {
        for (int k = 0; k + 1 < path.Count; k++) {
            int a = path[k], b = path[k + 1];
            bool level = IsLevel(l, a, b);
            ushort[] used = level ? l.UsedH : l.UsedV;
            ushort[] at = level ? l.LevelAt : l.UprightAt;
            used[ArcOf(l, a, b)] = (ushort)(used[ArcOf(l, a, b)] + by);
            at[a] = (ushort)(at[a] + by);
            at[b] = (ushort)(at[b] + by);
        }
    }
}
