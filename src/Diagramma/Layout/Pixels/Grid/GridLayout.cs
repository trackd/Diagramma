namespace Diagramma.Layout.Pixels.Grid;

/// <summary>A box by its sides.</summary>
internal struct GridRect {
    internal double X0, Y0, X1, Y1;
    internal GridRect(double x0, double y0, double x1, double y1) {
        (X0, Y0, X1, Y1) = (x0, y0, x1, y1);
    }

    internal static GridRect At(double x, double y, double width, double height) => new(x - (width / 2), y - (height / 2), x + (width / 2), y + (height / 2));
    internal readonly double CenterX => (X0 + X1) / 2;
    internal readonly double CenterY => (Y0 + Y1) / 2;
}

/// <summary>An alignment in a cell: left or top, centre, right or bottom; <see cref="Unset"/> takes the setting's.</summary>
internal enum GridAlign : byte { Start, Center, End, Unset }

/// <summary>The <c>grid</c> config section as the engine reads it, with v12's defaults (layout-grid/src/settings.ts).</summary>
internal struct GridSettings {
    internal int Columns;
    internal double RowGap, ColumnGap, CellGap, ContainerPadding, TitleGap;
    internal GridAlign HorizontalAlign, VerticalAlign;
    internal static GridSettings Defaults => new() {
        RowGap = 50,
        ColumnGap = 50,
        CellGap = 20,
        ContainerPadding = 20,
        TitleGap = 8,
        HorizontalAlign = GridAlign.Center,
        VerticalAlign = GridAlign.Center,
    };
}

/// <summary>An item's checked placement (layout-grid/src/placements.ts <c>GridPlacement</c>).</summary>
internal struct GridPlacement {
    internal long? Row, Column;
    internal GridAlign HorizontalAlign, VerticalAlign;
    internal static GridPlacement None => new() { HorizontalAlign = GridAlign.Unset, VerticalAlign = GridAlign.Unset };
    internal readonly bool IsEmpty => Row is null && Column is null && HorizontalAlign == GridAlign.Unset && VerticalAlign == GridAlign.Unset;
}

/// <summary>A group of the grid's input: its padding and its title.</summary>
internal struct GridGroup {
    internal double PadLeft, PadTop, PadRight, PadBottom;
    internal double TitleWidth, TitleHeight;
    internal bool HasTitle, TitleBottom;
    /// <summary>-1 left, 0 centre, 1 right.</summary>
    internal sbyte TitleSide;
}

/// <summary>An edge of the grid's input, between items (nodes, then groups).</summary>
internal struct GridEdge {
    internal int Source, Target;
    internal double LabelWidth, LabelHeight;
    internal bool HasLabel;
    /// <summary>It links a group and a box in it.</summary>
    internal bool Own;
    /// <summary>The labels at its two ends (D102), when it has them.</summary>
    internal double StartWidth, StartHeight, EndWidth, EndHeight;
    internal bool HasStartLabel, HasEndLabel;
}

/// <summary>What the <c>grid</c> engine lays out: v13's <c>LayoutGraph</c> by index. Items are the nodes, then the groups.</summary>
internal sealed class GridInput {
    internal int Nodes;
    internal double[] Width = [], Height = [];
    /// <summary>Per item: the group (0-based, among the groups) it sits in, or -1.</summary>
    internal int[] Parent = [];
    internal GridGroup[] Groups = [];
    internal GridEdge[] Edges = [];
    /// <summary>Per item, the id an author writes; empty ones compare by index.</summary>
    internal ReadOnlyMemory<char>[]? Ids;
    internal ReadOnlyMemory<char>[]? EdgeIds;
    /// <summary>Per item, its resolved placement, or null for none at all.</summary>
    internal GridPlacement[]? Placements;
    /// <summary>Per item, its document order, or -1 for none: siblings with one sit by it, after the groups-then-nodes order.</summary>
    internal int[]? Order;
    internal GridSettings Settings = GridSettings.Defaults;
    /// <summary>Room around the drawing (<c>diagramPadding</c>).</summary>
    internal double Padding;
    /// <summary>How far an end label sits out from its box (<c>metrics.endLabelAlong</c>), and the room an arrowhead takes at a target.</summary>
    internal double EndLabelAlong = 4, HeadRoom;
    internal int Items => Nodes + Groups.Length;
}

/// <summary>Where the <c>grid</c> engine put everything.</summary>
internal sealed class GridResult {
    internal double Width, Height;
    /// <summary>Each item's centre: the nodes, then the groups.</summary>
    internal double[] X = [], Y = [];
    internal GridRect[] GroupBoxes = [];
    /// <summary>Each group's title centre.</summary>
    internal (double X, double Y)[] Titles = [];
    /// <summary>Each edge's corners are <see cref="Points"/>[<see cref="RouteStart"/>[e]..][..<see cref="RouteCount"/>[e]].</summary>
    internal int[] RouteStart = [], RouteCount = [];
    internal List<(double X, double Y)> Points = [];
    internal GridSide[] SourceSide = [], TargetSide = [];
    internal (double X, double Y)?[] Labels = [], StartLabels = [], EndLabels = [];
    internal List<(GridDiagnostic Code, string Message)> Warnings = [];
    /// <summary>The steps spent against <see cref="GridLayout.WorkBudget"/>.</summary>
    internal long Work;
    /// <summary>The crossings the route searches went over.</summary>
    internal long Walked;
}

/// <summary>The <c>grid</c> engine's own warnings and errors, by Mermaid 13's codes.</summary>
internal enum GridDiagnostic : byte {
    InvalidCoordinate, CellAlignmentConflict, RouteNotFound, RouteBudgetExhausted, RouteThroughLabel, PlacementUnknownId, PlacementExtra,
}

/// <summary>A layout the <c>grid</c> engine rejects, as Mermaid 13 throws its <c>MermaidError</c>.</summary>
internal sealed class GridLayoutException(GridDiagnostic code, string message) : Exception(message) {
    internal GridDiagnostic Code { get; } = code;
}

/// <summary>
/// A port of Mermaid 13's <c>@mermaid-js/layout-grid</c> (MIT; packages/layout-grid/src, D877, D879): deterministic row and
/// column placement, each group a grid of its own, and routes at right angles around every box, found by A* over a sparse
/// lattice of lines. Its work is bounded by counts, as Mermaid's, and by <see cref="WorkBudget"/> where Mermaid's is not.
/// </summary>
internal sealed partial class GridLayout {
    /// <summary>Room between a group's padding and its content, on every side, kept for routes (v12's <c>GROUP_ROUTING_GUTTER</c>).</summary>
    private const double Gutter = 24;
    /// <summary>A label's room along its edge beyond its length (frame.ts <c>LABEL_ROOM</c>).</summary>
    private const double LabelRoom = 12 + 12 + 2;
    /// <summary>Steps of the work that Mermaid leaves unbounded (lattice lines, loops, labels) one layout may take.</summary>
    internal const long WorkBudget = 60_000_000;

    private readonly GridInput _in;
    private readonly GridSettings _s;
    private readonly GridResult _out = new();
    private readonly int[] _depth;
    private readonly long _workLimit;
    private long _work;

    private GridLayout(GridInput input, long work = WorkBudget) {
        _in = input;
        _workLimit = work;
        _s = input.Settings;
        _depth = new int[input.Groups.Length];
    }

    /// <summary>Lays <paramref name="input"/> out (layout-grid/src/grid.ts <c>layoutGrid</c>); throws <see cref="GridLayoutException"/>.</summary>
    internal static GridResult Layout(GridInput input, in GridLimits limits) {
        Check(input);
        var grid = new GridLayout(input, limits.Work);
        grid.Nest();
        grid.Containers();
        grid.Place();
        grid.Titles();
        grid.BuildScene();
        grid.StartRouting(limits);
        grid.RouteAll();
        grid.PlaceLabels();
        grid.AvoidLabels();
        grid.WarnSpent(grid._uncheckedLabels, "the label of edge", "may cover a box or another label");
        grid.FrameDrawing();
        grid._out.Work = grid._work;
        grid._out.Walked = grid._walked;
        return grid._out;
    }

    internal static GridResult Layout(GridInput input) => Layout(input, GridLimits.Default);

    /// <summary>Whether the work so far is within its limit (<see cref="WorkBudget"/>), after adding <paramref name="steps"/>.</summary>
    private bool Spend(long steps) => (_work += steps) <= _workLimit;

    private int Group(int item) => item - _in.Nodes;

    /// <summary>The container item <paramref name="item"/> sits in: its parent group's index, or -1.</summary>
    private int Container(int item) => _in.Parent[item];

    private void Nest() {
        int groups = _in.Groups.Length;
        sbyte[] state = new sbyte[groups];
        var path = new List<int>();
        for (int g = 0; g < groups; g++) {
            path.Clear();
            int at = g;
            while (at >= 0 && state[at] != 2) {
                if (state[at] == 1)
                    throw new ArgumentException(string.Concat("layout: group '", Id(_in.Nodes + at), "' is nested inside itself"), nameof(GridInput.Parent));
                state[at] = 1;
                path.Add(at);
                at = Container(_in.Nodes + at);
            }
            int d = at < 0 ? -1 : _depth[at];
            for (int i = path.Count - 1; i >= 0; i--) {
                _depth[path[i]] = ++d;
                state[path[i]] = 2;
            }
        }
    }

    /// <summary>An item's id as the author wrote it, or its index.</summary>
    private string Id(int item) => _in.Ids is { } ids && item < ids.Length && !ids[item].IsEmpty ? ids[item].ToString() : item.ToString(CultureInfo.InvariantCulture);

    private string EdgeId(int edge) => _in.EdgeIds is { } ids && edge < ids.Length && !ids[edge].IsEmpty ? ids[edge].ToString() : string.Concat("e", edge.ToString(CultureInfo.InvariantCulture));

    /// <summary>Compares two items' ids by UTF-16 code units, or by index without ids.</summary>
    private int CompareItems(int a, int b) {
        if (_in.Ids is { } ids && a < ids.Length && b < ids.Length && !ids[a].IsEmpty && !ids[b].IsEmpty)
            return Math.Sign(ids[a].Span.SequenceCompareTo(ids[b].Span));
        return a.CompareTo(b);
    }

    private int CompareEdges(int a, int b) {
        if (_in.EdgeIds is { } ids && a < ids.Length && b < ids.Length && !ids[a].IsEmpty && !ids[b].IsEmpty)
            return Math.Sign(ids[a].Span.SequenceCompareTo(ids[b].Span));
        return a.CompareTo(b);
    }

    private GridPlacement PlacementOf(int item) => _in.Placements is { } p && item < p.Length ? p[item] : GridPlacement.None;

    // ---- containers (grid.ts layoutContainers, cells.ts, frame.ts) ----

    private struct Insets {
        internal double Left, Top, Right, Bottom, MinWidth, PadLeft, PadTop, PadBottom;
    }

    private struct Frame {
        internal double Width, Height;
    }

    /// <summary>Each item's centre from its container's top left.</summary>
    private double[] _localX = [], _localY = [];
    private Frame[] _frames = [];
    private (double X, double Y)[] _titleAt = [];

    private Insets InsetsOf(int g) {
        ref readonly GridGroup group = ref _in.Groups[g];
        double left = Math.Max(group.PadLeft, _s.ContainerPadding), top = Math.Max(group.PadTop, _s.ContainerPadding);
        double right = Math.Max(group.PadRight, _s.ContainerPadding), bottom = Math.Max(group.PadBottom, _s.ContainerPadding);
        double band = group.HasTitle && group.TitleHeight > 0 ? group.TitleHeight + _s.TitleGap : 0;
        return new Insets {
            PadLeft = left,
            PadTop = top,
            PadBottom = bottom,
            Left = left + Gutter,
            Right = right + Gutter,
            Top = top + Gutter + (group.TitleBottom ? 0 : band),
            Bottom = bottom + Gutter + (group.TitleBottom ? band : 0),
            MinWidth = (group.HasTitle ? group.TitleWidth : 0) + left + right,
        };
    }

    private void Containers() {
        int items = _in.Items, groups = _in.Groups.Length;
        _localX = new double[items];
        _localY = new double[items];
        _frames = new Frame[groups + 1];
        _titleAt = new (double, double)[groups];
        // Children per container (groups first, then nodes, each in graph order); container -1 is the last list.
        var children = new List<int>[groups + 1];
        for (int c = 0; c <= groups; c++)
            children[c] = [];
        for (int g = 0; g < groups; g++)
            children[SlotOf(Container(_in.Nodes + g))].Add(_in.Nodes + g);
        for (int n = 0; n < _in.Nodes; n++)
            children[SlotOf(Container(n))].Add(n);
        if (_in.Order is { } order) {
            // Stably by the document order a diagram gives; items without one keep their place after those with one.
            int[] position = new int[items];
            foreach (List<int> list in children) {
                for (int i = 0; i < list.Count; i++)
                    position[list[i]] = i;
                list.Sort((a, b) => {
                    int c = Rank(order, a).CompareTo(Rank(order, b));
                    return c != 0 ? c : position[a].CompareTo(position[b]);
                });
            }
        }
        var labelled = new List<int>[groups + 1];
        for (int e = 0; e < _in.Edges.Length; e++) {
            ref readonly GridEdge edge = ref _in.Edges[e];
            if (!edge.HasLabel || edge.Source == edge.Target || Container(edge.Source) != Container(edge.Target))
                continue;
            (labelled[SlotOf(Container(edge.Source))] ??= []).Add(e);
        }
        double[] w = new double[items];
        double[] h = new double[items];
        Array.Copy(_in.Width, w, _in.Nodes);
        Array.Copy(_in.Height, h, _in.Nodes);
        // Innermost first; stable for equal depth, as JavaScript's sort.
        int[] inner = new int[groups];
        StableByDepth(inner, descending: true);
        foreach (int g in inner) {
            Insets insets = InsetsOf(g);
            Frame frame = Lay(children[g], labelled[g], insets, w, h, string.Concat("group \"", Id(_in.Nodes + g), "\""));
            _frames[g] = frame;
            w[_in.Nodes + g] = frame.Width;
            h[_in.Nodes + g] = frame.Height;
            ref readonly GridGroup group = ref _in.Groups[g];
            double drop = (group.TitleBottom ? insets.PadBottom : insets.PadTop) + ((group.HasTitle ? group.TitleHeight : 0) / 2);
            double reach = (frame.Width / 2) - insets.PadLeft - ((group.HasTitle ? group.TitleWidth : 0) / 2);
            _titleAt[g] = ((frame.Width / 2) + (group.TitleSide * reach), group.TitleBottom ? frame.Height - drop : drop);
        }
        _frames[groups] = Lay(children[groups], labelled[groups], default, w, h, "the diagram");
        _sizeW = w;
        _sizeH = h;
        _children = children;
    }

    private List<int>[] _children = [];

    private static long Rank(int[] order, int item) => item < order.Length && order[item] >= 0 ? order[item] : long.MaxValue;

    private double[] _sizeW = [], _sizeH = [];

    private int SlotOf(int container) => container < 0 ? _in.Groups.Length : container;

    /// <summary>Sorts group indices by depth, stably: deepest first when <paramref name="descending"/>.</summary>
    private void StableByDepth(int[] order, bool descending) {
        for (int i = 0; i < order.Length; i++)
            order[i] = i;
        int[] depth = _depth;
        Array.Sort(order, (a, b) => {
            int c = descending ? depth[b].CompareTo(depth[a]) : depth[a].CompareTo(depth[b]);
            return c != 0 ? c : a.CompareTo(b);
        });
    }

    private sealed class Cell {
        internal long Row, Column;
        internal GridAlign VerticalAlign;
        internal readonly List<(int Item, GridAlign Horizontal)> Items = [];
    }

    private Frame Lay(List<int> items, List<int>? labelled, in Insets insets, double[] w, double[] h, string container) {
        List<Cell> cells = AssignCells(items, container);
        return LayoutFrame(cells, labelled, insets, w, h);
    }

    /// <summary>cells.ts <c>assignCells</c>.</summary>
    private List<Cell> AssignCells(List<int> items, string container) {
        var cells = new Dictionary<(long, long), Cell>();
        var order = new List<Cell>();
        void Take(long row, long column, int item) {
            GridPlacement p = PlacementOf(item);
            GridAlign vertical = p.VerticalAlign != GridAlign.Unset ? p.VerticalAlign : _s.VerticalAlign;
            GridAlign horizontal = p.HorizontalAlign != GridAlign.Unset ? p.HorizontalAlign : _s.HorizontalAlign;
            if (!cells.TryGetValue((row, column), out Cell? cell)) {
                cell = new Cell { Row = row, Column = column, VerticalAlign = vertical };
                cell.Items.Add((item, horizontal));
                cells.Add((row, column), cell);
                order.Add(cell);
                return;
            }
            if (cell.VerticalAlign != vertical) {
                var names = new StringBuilder();
                foreach ((int other, _) in cell.Items)
                    names.Append('"').Append(Id(other)).Append("\", ");
                names.Append('"').Append(Id(item)).Append('"');
                throw new GridLayoutException(GridDiagnostic.CellAlignmentConflict, string.Concat(
                    "Conflicting vertical alignment in cell (", row.ToString(CultureInfo.InvariantCulture), ", ",
                    column.ToString(CultureInfo.InvariantCulture), ") of ", container, ": ", names.ToString(),
                    " ask for \"", AlignName(cell.VerticalAlign, true), "\" and \"", AlignName(vertical, true), "\"."));
            }
            cell.Items.Add((item, horizontal));
        }
        foreach (int item in items) {
            GridPlacement p = PlacementOf(item);
            if (p.Row is { } r && p.Column is { } c)
                Take(r, c, item);
        }
        long width = _s.Columns > 0 ? _s.Columns : Math.Max(1, (long)Math.Ceiling(Math.Sqrt(items.Count)));
        var nextColumn = new Dictionary<long, long>();
        var nextRow = new Dictionary<long, long>();
        long next = 0;
        foreach (int item in items) {
            GridPlacement p = PlacementOf(item);
            if (p.Row is not null && p.Column is not null)
                continue;
            if (p.Row is { } row) {
                long column = nextColumn.GetValueOrDefault(row, 1);
                while (cells.ContainsKey((row, column)))
                    column++;
                nextColumn[row] = column + 1;
                Take(row, column, item);
            }
            else if (p.Column is { } column) {
                long r = nextRow.GetValueOrDefault(column, 1);
                while (cells.ContainsKey((r, column)))
                    r++;
                nextRow[column] = r + 1;
                Take(r, column, item);
            }
            else {
                while (cells.ContainsKey(((next / width) + 1, (next % width) + 1)))
                    next++;
                Take((next / width) + 1, (next % width) + 1, item);
                next++;
            }
        }
        order.Sort((a, b) => a.Row != b.Row ? a.Row.CompareTo(b.Row) : a.Column.CompareTo(b.Column));
        return order;
    }

    internal static string AlignName(GridAlign align, bool vertical) => align switch {
        GridAlign.Start => vertical ? "top" : "left",
        GridAlign.End => vertical ? "bottom" : "right",
        _ => "center",
    };

    private static double Factor(GridAlign align) => align switch { GridAlign.Start => 0, GridAlign.End => 1, _ => 0.5 };

    /// <summary>The distinct tracks of <paramref name="cells"/> on one axis, in order, each the largest of its stacks.</summary>
    private static (long[] Keys, double[] Sizes, Dictionary<long, int> Index) Tracks(List<Cell> cells, bool rows, double[] sizes) {
        var index = new Dictionary<long, int>();
        var keys = new List<long>();
        foreach (Cell c in cells) {
            long k = rows ? c.Row : c.Column;
            if (index.TryAdd(k, 0))
                keys.Add(k);
        }
        keys.Sort();
        for (int i = 0; i < keys.Count; i++)
            index[keys[i]] = i;
        double[] size = new double[keys.Count];
        for (int i = 0; i < cells.Count; i++) {
            int t = index[rows ? cells[i].Row : cells[i].Column];
            size[t] = Math.Max(size[t], sizes[i]);
        }
        return (keys.ToArray(), size, index);
    }

    /// <summary>frame.ts <c>fitsAcross</c>: whether a label <paramref name="cross"/> wide, centred on track <paramref name="t"/>, stays off every other track.</summary>
    private static bool FitsAcross(int t, double cross, double[] sizes, double gap) {
        // Tracks are in order and apart, so a label that reaches any other track reaches a neighbour.
        double start = 0;
        for (int i = 0; i < t; i++)
            start += sizes[i] + gap;
        double mid = start + (sizes[t] / 2);
        if (t > 0) {
            double before = start - gap - sizes[t - 1];
            if (!(mid + (cross / 2) <= before || mid - (cross / 2) >= before + sizes[t - 1]))
                return false;
        }
        if (t + 1 < sizes.Length) {
            double after = start + sizes[t] + gap;
            if (!(mid + (cross / 2) <= after || mid - (cross / 2) >= after + sizes[t + 1]))
                return false;
        }
        return true;
    }

    /// <summary>frame.ts <c>layoutFrame</c>.</summary>
    private Frame LayoutFrame(List<Cell> cells, List<int>? labelled, in Insets insets, double[] w, double[] h) {
        double[] stackW = new double[cells.Count];
        double[] stackH = new double[cells.Count];
        var cellOf = new Dictionary<int, int>();
        for (int i = 0; i < cells.Count; i++) {
            double width = 0, height = 0;
            foreach ((int item, _) in cells[i].Items) {
                width = Math.Max(width, w[item]);
                height += h[item];
                cellOf[item] = i;
            }
            stackW[i] = width;
            stackH[i] = height + (_s.CellGap * (cells[i].Items.Count - 1));
        }
        (long[] Keys, double[] Sizes, Dictionary<long, int> Index) columns = Tracks(cells, rows: false, stackW);
        (long[] Keys, double[] Sizes, Dictionary<long, int> Index) rows = Tracks(cells, rows: true, stackH);
        double[] rowGaps = new double[rows.Keys.Length];
        double[] columnGaps = new double[columns.Keys.Length];
        if (labelled is not null) {
            // Prefix starts make fitsAcross linear in the tracks once, not per edge.
            foreach (int e in labelled) {
                ref readonly GridEdge edge = ref _in.Edges[e];
                if (!cellOf.TryGetValue(edge.Source, out int ai) || !cellOf.TryGetValue(edge.Target, out int bi))
                    continue;
                Cell a = cells[ai], b = cells[bi];
                int ac = columns.Index[a.Column], bc = columns.Index[b.Column], ar = rows.Index[a.Row], br = rows.Index[b.Row];
                bool across = a.Row == b.Row && Math.Abs(ac - bc) == 1;
                bool down = !across && a.Column == b.Column && Math.Abs(ar - br) == 1;
                if (!Spend(rows.Keys.Length + columns.Keys.Length))
                    break;
                if (across && FitsAcross(ar, edge.LabelHeight, rows.Sizes, _s.RowGap))
                    columnGaps[Math.Min(ac, bc)] = Math.Max(columnGaps[Math.Min(ac, bc)], edge.LabelWidth + LabelRoom);
                if (down && FitsAcross(ac, edge.LabelWidth, columns.Sizes, _s.ColumnGap))
                    rowGaps[Math.Min(ar, br)] = Math.Max(rowGaps[Math.Min(ar, br)], edge.LabelHeight + LabelRoom);
            }
        }
        double[] columnAt = Origins(columns.Sizes, columnGaps, _s.ColumnGap, out double contentWidth);
        double[] rowAt = Origins(rows.Sizes, rowGaps, _s.RowGap, out double contentHeight);
        double frameWidth = Math.Max(contentWidth + insets.Left + insets.Right, insets.MinWidth);
        double left = insets.Left + ((frameWidth - insets.Left - insets.Right - contentWidth) / 2);
        for (int i = 0; i < cells.Count; i++) {
            Cell cell = cells[i];
            int ci = columns.Index[cell.Column], ri = rows.Index[cell.Row];
            double x0 = left + columnAt[ci], cw = columns.Sizes[ci];
            double y = insets.Top + rowAt[ri] + ((rows.Sizes[ri] - stackH[i]) * Factor(cell.VerticalAlign));
            foreach ((int item, GridAlign horizontal) in cell.Items) {
                _localX[item] = x0 + ((cw - w[item]) * Factor(horizontal)) + (w[item] / 2);
                _localY[item] = y + (h[item] / 2);
                y += h[item] + _s.CellGap;
            }
        }
        return new Frame { Width = frameWidth, Height = contentHeight + insets.Top + insets.Bottom };
    }

    private static double[] Origins(double[] sizes, double[] wider, double gap, out double end) {
        double[] at = new double[sizes.Length];
        double x = 0;
        for (int i = 0; i < sizes.Length; i++) {
            if (i > 0)
                x += Math.Max(gap, wider[i - 1]);
            at[i] = x;
            x += sizes[i];
        }
        end = x;
        return at;
    }

    // ---- placing (grid.ts place) ----

    private double[] _x = [], _y = [];

    private void Place() {
        int items = _in.Items, groups = _in.Groups.Length;
        _x = new double[items];
        _y = new double[items];
        // Top level first, then groups outermost first; an item's centre is its container's corner plus its local centre.
        int[] outer = new int[groups];
        StableByDepth(outer, descending: false);
        for (int i = 0; i < items; i++) {
            if (Container(i) < 0) {
                _x[i] = _localX[i];
                _y[i] = _localY[i];
            }
        }
        foreach (int g in outer) {
            int item = _in.Nodes + g;
            double cx = _x[item] - (_sizeW[item] / 2), cy = _y[item] - (_sizeH[item] / 2);
            foreach (int i in _children[g]) {
                _x[i] = cx + _localX[i];
                _y[i] = cy + _localY[i];
            }
        }
    }

    /// <summary>Each group's box and its title's centre, from the group's corner.</summary>
    private void Titles() {
        int groups = _in.Groups.Length;
        _out.GroupBoxes = new GridRect[groups];
        _out.Titles = new (double, double)[groups];
        for (int g = 0; g < groups; g++) {
            int item = _in.Nodes + g;
            var box = GridRect.At(_x[item], _y[item], _sizeW[item], _sizeH[item]);
            _out.GroupBoxes[g] = box;
            _out.Titles[g] = (box.X0 + _titleAt[g].X, box.Y0 + _titleAt[g].Y);
        }
    }
}

/// <summary>The bounds of one layout's routing, all counts of work (router.ts <c>Limits</c>), and of the <paramref name="Work"/> Mermaid leaves unbounded.</summary>
internal readonly record struct GridLimits(int Vertices, int Search, int Enough, int Total, long Work = GridLayout.WorkBudget) {
    internal static GridLimits Default => new(300_000, 100_000, 2_000, 2_000_000);
}
