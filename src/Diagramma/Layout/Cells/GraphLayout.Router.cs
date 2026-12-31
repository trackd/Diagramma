using System.Diagnostics;
using Canvas = Diagramma.Rendering.Cells.CellCanvas;

namespace Diagramma.Layout.Cells;

internal static partial class GraphLayout {
    /// <summary>An edge's ends on the router's grid, its cells in the shared list, and its label: in a gap on the route, or -1 to place beside it.</summary>
    internal struct RoutedEdge {
        internal int X1, Y1, Start, X2, Y2, End;
        internal int First, Count;
        internal int GapFirst, GapCount, LabelX, LabelY;
    }

    /// <summary>The cells an edge label wraps at, as Mermaid 13's text profile does (<c>edgeWrap</c>).</summary>
    internal const int EdgeWrap = 25;

    /// <summary>
    /// An edge label's size once wrapped at <see cref="EdgeWrap"/> cells (and at its line breaks): its widest row, and its rows. A word
    /// wider than a row is split, as Mermaid 13 splits one in cells.
    /// </summary>
    internal static (int Width, int Rows) EdgeLabelSize(string label) {
        int width = 0, rows = 0;
        foreach (Range line in label.AsSpan().Split('\n')) {
            ReadOnlySpan<char> remaining = label.AsSpan()[line];
            do {
                int length = EdgeLabelRow(remaining, out int consumed);
                width = Math.Max(width, TerminalCells.Measure(remaining[..length]));
                rows++;
                remaining = remaining[consumed..];
            }
            while (!remaining.IsEmpty);
        }
        return (width, rows);
    }

    /// <summary>The next row of an edge label: at least one grapheme, so a label always wraps.</summary>
    private static int EdgeLabelRow(ReadOnlySpan<char> text, out int consumed) {
        int length = TerminalCells.WrapLength(text, EdgeWrap, out consumed);
        if (consumed == 0 && !text.IsEmpty)
            length = consumed = Math.Max(1, TerminalCells.NextClusterLength(text));
        return length;
    }

    /// <summary>Draws an edge label's rows from (<paramref name="x"/>, <paramref name="y"/>), each centred in the label's width.</summary>
    internal static void DrawEdgeLabel(Canvas canvas, int x, int y, string label) {
        (int width, int rows) = EdgeLabelSize(label);
        if (rows == 1 && !label.Contains('\n')) {
            canvas.Label(x, y, label);
            return;
        }
        int row = 0;
        foreach (Range line in label.AsSpan().Split('\n')) {
            ReadOnlySpan<char> remaining = label.AsSpan()[line];
            do {
                int length = EdgeLabelRow(remaining, out int consumed);
                if (length > 0)
                    canvas.Label(x + ((width - TerminalCells.Measure(remaining[..length])) / 2), y + row, remaining[..length].ToString());
                row++;
                remaining = remaining[consumed..];
            }
            while (!remaining.IsEmpty);
        }
    }

    /// <summary>
    /// Gives every edge end a port of its own: the cell outside its box on the side the layout's direction leaves or enters by,
    /// spread along that side in the order of the other ends, so routes do not cross where they need not. A long edge's end is
    /// ordered by where it passes the next rank (from <c>near</c>, at 2 × edge for its from end and 2 × edge + 1 for its to end).
    /// <c>boxes</c> holds each box's width and height (at 2 × node and 2 × node + 1).
    /// </summary>
    private static void Ports(List<Node> nodes, List<Edge> edges, RoutedEdge[] routes, ReadOnlySpan<int> boxes, bool horizontal, bool reverse, ReadOnlySpan<int> near = default) {
        WorkWatch.Check();
        // Sides: 0 top, 1 right, 2 bottom, 3 left.
        int leave = horizontal ? (reverse ? 3 : 1) : (reverse ? 0 : 2);
        int enter = (leave + 2) & 3;
        var ends = new List<(int Node, int Side, int Key, int Edge, bool Source)>(edges.Count * 2);
        for (int index = 0; index < edges.Count; index++) {
            Edge edge = edges[index];
            if (IsLoop(edge) || edge.Deferred)
                continue;
            Node from = nodes[edge.From], to = nodes[edge.To];
            int toward = near.IsEmpty || near[2 * index] == int.MinValue ? (horizontal ? to.Y : to.X) : near[2 * index];
            int back = near.IsEmpty || near[(2 * index) + 1] == int.MinValue ? (horizontal ? from.Y : from.X) : near[(2 * index) + 1];
            bool against = Against(nodes, edge);
            ends.Add((edge.From, against ? enter : leave, toward, index, true));
            ends.Add((edge.To, against ? leave : enter, back, index, false));
        }
        ends.Sort(static (a, b) => a.Node != b.Node ? a.Node.CompareTo(b.Node) : a.Side != b.Side ? a.Side.CompareTo(b.Side)
            : a.Key != b.Key ? a.Key.CompareTo(b.Key) : a.Edge != b.Edge ? a.Edge.CompareTo(b.Edge) : b.Source.CompareTo(a.Source));
        Span<bool> alone = edges.Count <= 256 ? stackalloc bool[edges.Count * 2] : new bool[edges.Count * 2];
        for (int first = 0; first < ends.Count;) {
            int last = first;
            while (last + 1 < ends.Count && ends[last + 1].Node == ends[first].Node && ends[last + 1].Side == ends[first].Side)
                last++;
            int count = last - first + 1;
            if (count == 1)
                alone[(ends[first].Edge * 2) + (ends[first].Source ? 0 : 1)] = true;
            Node node = nodes[ends[first].Node];
            int nodeWidth = boxes[2 * ends[first].Node], nodeHeight = boxes[(2 * ends[first].Node) + 1];
            int side = ends[first].Side;
            bool across = side is 1 or 3;
            int length = across ? nodeHeight - 2 : nodeWidth - 2;
            int spacing = length >= (2 * count) - 1 ? 2 : 1;
            int start = count == 1 ? (across ? nodeHeight / 2 : nodeWidth / 2) : 1 + Math.Max(0, (length - 1 - ((count - 1) * spacing)) / 2);
            for (int i = 0; i < count; i++) {
                int offset = Math.Min(start + (i * spacing), (across ? nodeHeight : nodeWidth) - 2);
                // Beside an actor's figure or name, not in the blank rows over and under them, while there are rows enough.
                if (across && node.Figure && count <= node.Lines.Count + FigureRows) {
                    int top = (nodeHeight - node.Lines.Count - FigureRows) / 2;
                    offset = Math.Clamp(offset, top + i, top + node.Lines.Count + FigureRows - count + i);
                }
                // A class box's side is crossed by its compartment rules: an end there moves a row down, onto the compartment, where
                // the ends are two apart and there is room.
                if (across && node.Shape == ShapeKind.Class && (count == 1 || spacing == 2) && offset + 1 < nodeHeight - 1 && OnRule(node, offset))
                    offset++;
                int x = side switch { 1 => node.X + nodeWidth, 3 => node.X - 1, _ => node.X + offset };
                int y = side switch { 0 => node.Y - 1, 2 => node.Y + nodeHeight, _ => node.Y + offset };
                (int _, int _, int _, int index, bool source) = ends[first + i];
                ref RoutedEdge route = ref routes[index];
                if (source) {
                    route.X1 = x;
                    route.Y1 = y;
                    route.Start = side;
                }
                else {
                    route.X2 = x;
                    route.Y2 = y;
                    // Arriving moves toward the box: into its left side moving right, and so on.
                    route.End = (side + 2) & 3;
                }
            }
            first = last + 1;
        }
        // An end alone on its side moves in line with the other end where they are a cell or two apart, so the edge runs straight
        // instead of jogging (a jog leaves no run for a label).
        for (int index = 0; index < edges.Count; index++) {
            if (edges[index].Deferred || IsLoop(edges[index]))
                continue;
            ref RoutedEdge route = ref routes[index];
            int from = horizontal ? route.Y1 : route.X1, to = horizontal ? route.Y2 : route.X2;
            if (Math.Abs(from - to) is 0 or > 2)
                continue;
            if (alone[(index * 2) + 1] && Inside(edges[index].To, from, boxes)) {
                if (horizontal)
                    route.Y2 = from;
                else
                    route.X2 = from;
            }
            else if (alone[index * 2] && Inside(edges[index].From, to, boxes)) {
                if (horizontal)
                    route.Y1 = to;
                else
                    route.X1 = to;
            }
        }

        // Whether row offset of a class box is one of its compartment rules.
        static bool OnRule(Node node, int offset) {
            return (node.HeaderLines > 0 && offset == node.HeaderLines + 1) || (node.MethodLines > 0 && offset == node.MethodLines + 2);
        }

        // A state's start or end mark, or a fork bar, is drawn smaller than its box: its port stays at its middle.
        bool Inside(int index, int along, ReadOnlySpan<int> boxes) {
            return nodes[index].Shape is not (ShapeKind.InitialState or ShapeKind.FinalState or ShapeKind.ForkState or ShapeKind.JoinState)
            && (horizontal ? along > nodes[index].Y && along < nodes[index].Y + boxes[(2 * index) + 1] - 1 : along > nodes[index].X && along < nodes[index].X + boxes[2 * index] - 1)
            && !(horizontal && nodes[index].Shape == ShapeKind.Class && OnRule(nodes[index], along - nodes[index].Y));
        }
    }

    /// <summary>The layout's own route for an edge the router could not place: out, across at the middle, and in.</summary>
    private static void Straight(List<int> cells, int gridWidth, RoutedEdge route) {
        bool across = route.Start is 1 or 3;
        int middle = across ? (route.X1 + route.X2) / 2 : (route.Y1 + route.Y2) / 2;
        int x = route.X1, y = route.Y1;
        cells.Add((y * gridWidth) + x);
        void To(int tx, int ty) {
            while (x != tx || y != ty) {
                if (x != tx)
                    x += Math.Sign(tx - x);
                else
                    y += Math.Sign(ty - y);
                cells.Add((y * gridWidth) + x);
            }
        }
        if (across) {
            To(middle, y);
            To(middle, route.Y2);
        }
        else {
            To(x, middle);
            To(route.X2, middle);
        }
        To(route.X2, route.Y2);
    }

    /// <summary>Draws a route as straight strokes that share their corners, leaving out the gap that holds its label.</summary>
    internal static void Draw(Canvas canvas, List<int> cells, RoutedEdge route, int gridWidth, int minX, int minY, bool dotted, bool thick) {
        int gapEnd = route.GapFirst + route.GapCount;
        int runStart = -1;
        for (int i = 0; i < route.Count; i++) {
            bool gap = route.GapCount > 0 && i >= route.GapFirst && i < gapEnd;
            if (gap) {
                if (runStart >= 0)
                    Run(runStart, i - 1);
                runStart = -1;
                continue;
            }
            if (runStart < 0) {
                runStart = i;
                continue;
            }
            bool next = i + 1 < route.Count && !(route.GapCount > 0 && i + 1 >= route.GapFirst && i + 1 < gapEnd);
            if (next && Router.Axis(cells[route.First + i - 1], cells[route.First + i]) != Router.Axis(cells[route.First + i], cells[route.First + i + 1])) {
                Run(runStart, i);
                runStart = i;
            }
        }
        if (runStart >= 0)
            Run(runStart, route.Count - 1);

        void Run(int from, int to) {
            if (from == to && route.Count > 1)
                return;
            int a = cells[route.First + from], b = cells[route.First + to];
            canvas.Line((a % gridWidth) - minX, (a / gridWidth) - minY, (b % gridWidth) - minX, (b / gridWidth) - minY, dotted, thick);
        }
    }

    /// <summary>
    /// Routes a graph's edges over cells once its boxes are placed, as Mermaid 13's text output repairs its routes: an A* search
    /// with a turn penalty, edge by edge in model order. Boxes and placed labels are walls; another edge is crossed only straight
    /// through, never turned in or run along, so sibling edges stay apart; each edge leaves and enters its box at a port of its
    /// own; each label sits in a gap on its own edge. The search keeps to a window around the two ends before it tries the whole
    /// grid, and all searches share an expansion budget: past it, an edge keeps the straight route the layout gives.
    /// </summary>
    internal sealed partial class Router {
        private const byte Horizontal = 1, Vertical = 2, Fixed = 4, WallBit = 8, HaloBit = 16, Lines = Horizontal | Vertical | Fixed;
        // Kept on each cell so the search need not look round it: a cell beside it is on a route, or is a route's corner or end.
        private const byte NearLine = 32, NearFixed = 64, Neighbours = NearLine | NearFixed;
        // Set on the goals' cells while a search runs.
        private const byte GoalBit = 128;

        /// <summary>A search state: a cell entered in a direction.</summary>
        private struct Step {
            internal int Cost, Parent, Stamp, Late;
        }
        private const int TurnCost = 3, CrossCost = 6, NearCost = 4, Window = 6;
        // Up, right, down, left.
        private static readonly int[] s_dx = [0, 1, 0, -1];
        private static readonly int[] s_dy = [-1, 0, 1, 0];

        private readonly int _width, _height;
        // From the pool: the cell flags and the owner of a port cell.
        private readonly byte[] _cells;
        private readonly int[] _owner;
        // The search states, kept for the thread with the count of searches it has run: a state counts only when stamped by the search
        // that reads it, so the array need not be cleared for each router. It is cleared when the count wraps, and an array stamped
        // before that (by a router that outlived it) is dropped.
        [ThreadStatic]
        private static Step[]? t_steps;
        [ThreadStatic]
        private static int t_generation, t_epoch;
        private readonly Step[] _steps;
        private int _epoch;
        // The open states: a four-way heap by priority, as PriorityQueue keeps one, so equal priorities come out in the same order, but
        // without its comparer. Kept for the thread: a render routes many edges, and the storage grows to fit them once.
        [ThreadStatic]
        private static (int State, int Priority)[]? t_heap;
        private (int State, int Priority)[] _heap;
        private int _open;
        // The cells as the boxes alone mark them, for a router kept over a drawing's edges (Snapshot): a cell an edge changes is marked
        // again from these and what the drawing then holds, as a new router would mark it.
        // Kept for the thread, not pooled: the pool hands an array of one type and size out once, and _cells has it.
        [ThreadStatic]
        private static byte[]? t_base;
        private byte[]? _base;
        private long _budget;
        // What this router was given and has not yet counted for the render.
        private long _given;
        [ThreadStatic]
        private static long t_spent;
        [ThreadStatic]
        private static int t_renders;

        /// <summary>
        /// The search steps one render may take, over every layout it tries and every link it routes. Each router's own budget is large
        /// enough for a hard drawing, and a render may lay a drawing out dozens of times. The corpus drawing with the most steps
        /// takes 72,184 (a C4 example); a hard one that still draws took 12,770,000. Past it no search runs: a link takes a straight route, with
        /// <see cref="DiagnosticCode.StraightRoutes"/>. Steps, not time, so that a drawing is the same everywhere.
        /// </summary>
        internal const long RenderSteps = 13_000_000;

        /// <summary>The search steps of a render under a <see cref="SecurityProfile"/> with a <see cref="SecurityProfile.Deadline"/>, as Strict and Stricter have.</summary>
        internal const long StrictRenderSteps = 4_000_000;

        /// <summary>The steps this thread's renders may take, when it is not <see cref="RenderSteps"/> (0).</summary>
        [ThreadStatic]
        internal static long t_renderSteps;

        /// <summary>The most steps this render takes, over every layout it tries.</summary>
        internal static long RenderLimit => t_renderSteps > 0 ? t_renderSteps : RenderSteps;

        /// <summary>
        /// The steps of them held back for the last layout, with plain links (<see cref="t_plain"/>): it draws what it can with a quarter of
        /// that too, and with many times as many only a few links more find a way.
        /// </summary>
        internal static long PlainSteps => RenderLimit / 25;

        /// <summary>The steps the layouts may take until now: before that last one, all but what is held back for it.</summary>
        internal static long StepLimit => t_plain ? RenderLimit : Math.Min(RenderLimit - Math.Max(PlainSteps, t_held), t_narrowLimit > 0 ? t_narrowLimit : long.MaxValue);

        // What the layouts at the width asked for may take until, while more columns are still to be tried; 0 for no such limit.
        [ThreadStatic]
        private static long t_narrowLimit;

        /// <summary>
        /// Starts the layouts at the width asked for: they take at most three quarters of the steps left, so that a wider drawing with every link
        /// routed is still found where that width has room for all but a few. <see cref="EndNarrow"/> ends it.
        /// </summary>
        internal static void StartNarrow() {
            if (!t_plain)
                t_narrowLimit = t_spent + Math.Max(1, (StepLimit - t_spent) * 3 / 4);
        }

        /// <inheritdoc cref="StartNarrow"/>
        internal static void EndNarrow() => t_narrowLimit = 0;

        // What is held back beyond PlainSteps.
        [ThreadStatic]
        private static long t_held;

        /// <summary>
        /// Holds back as many steps as a layout took that failed, up to a third of the render's: the layout with plain links finds most
        /// links the way they had there, where <see cref="PlainSteps"/> alone would leave a large drawing hardly any.
        /// </summary>
        internal static void Hold(long steps) => t_held = Math.Max(t_held, Math.Min(steps, RenderLimit / 3));

        /// <summary>
        /// How many times its even part of the steps left one link's searches may take, of a layout's links across frames: most take far
        /// less than that part, and one that floods a large drawing would leave the others nothing.
        /// </summary>
        private const int LinkShare = 8;

        /// <summary>The links across frames that the layout at hand has still to route, with the one now routed.</summary>
        [ThreadStatic]
        internal static int t_linksLeft;

        /// <summary>
        /// Whether the steps are gone before the layout with plain links, so that no layout with links across frames is tried until then:
        /// each would be drawn as far as its first long link.
        /// </summary>
        internal static bool OutOfSteps() {
            if (t_plain || t_spent < StepLimit)
                return false;
            Mermaid.Diagrams.MermaidLimits.t_unrouted = true;
            return true;
        }

        /// <summary>Whether this router may search no more.</summary>
        internal bool Exhausted => _budget <= 0;

        /// <summary>The search steps of this thread's render so far, over every layout it tried and every link it routed.</summary>
        internal static long Spent => t_spent;

        /// <summary>Starts a render's count, and ends it; a render inside another (an embedded diagram) counts with it.</summary>
        /// <summary>
        /// The work one render may put into laying out subgraphs, counted in cells: a scope nested in others is laid out in each width that
        /// they may leave it, and those multiply with the levels. A render past it draws nothing.
        /// </summary>
        internal const long ScopeLimit = 200_000_000;
        [ThreadStatic] internal static long t_scopeWork;
        internal static bool OutOfScopes => t_scopeWork >= ScopeLimit;

        internal static void StartRender() {
            if (t_renders++ == 0) {
                t_spent = t_held = t_scopeWork = 0;
                t_cutShort = false;
            }
        }

        /// <inheritdoc cref="StartRender"/>
        internal static void EndRender() {
            if (--t_renders > 0)
                return;
            t_routed = null;
            t_shutPlans = null;
            // The states of a very large drawing are not kept: 16 bytes each, four for a cell.
            if (t_steps?.Length > KeptSteps)
                t_steps = null;
            if (t_base?.Length > KeptSteps / 4)
                t_base = null;
        }

        /// <summary>Starts the layout of a render whose links may take a plain route: a plan that failed before draws now.</summary>
        internal static void StartPlain() {
            t_plain = true;
            t_wasted = t_chosen = 0;
            t_cutShort = false;
            t_shutPlans = null;
        }

        /// <summary>Whether this thread draws one render, and none inside it.</summary>
        internal static bool Outermost => t_renders == 1;

        /// <summary>The search states a thread keeps from one render to the next: those of a drawing within the size limit of most types.</summary>
        private const int KeptSteps = 1 << 19;

        private void Charge() {
            t_spent += _given - Math.Max(0, _budget);
            _given = Math.Max(0, _budget);
        }

        /// <summary>A smaller search budget for this thread's routers, for tests; 0 for the usual one.</summary>
        [ThreadStatic]
        internal static long t_budget;

        internal Router(int width, int height, int edges, bool dense = false) {
            _width = width;
            _height = height;
            _heap = t_heap ?? new (int, int)[256];
            t_heap = null;
            // Every cell index below is y * width + x of a cell on the grid. The arrays may be longer than the grid, as the pool rents
            // them, so an index past it would go unnoticed: the callers keep boxes and ports on the grid (Box and Use assert it), and
            // the search takes no step off it.
            int cells = width * height;
            _cells = ArrayPool<byte>.Shared.Rent(cells);
            _owner = ArrayPool<int>.Shared.Rent(cells);
            _steps = t_steps is { } kept && kept.Length >= cells * 4 ? kept : new Step[Math.Max(cells * 4, Math.Min(2 * (t_steps?.Length ?? 0), 1 << 20))];
            t_steps = null;
            _epoch = t_epoch;
            Array.Clear(_cells, 0, cells);
            Array.Clear(_owner, 0, cells);
            _dense = dense;
            Budget(edges);
            _keepPorts = edges <= KeepPortsEdges;
        }

        /// <summary>
        /// The most edges for which a label beside its route keeps off the ports kept for other edges. In a denser graph that
        /// leaves labels too little room, and moving them only spends the search budget; the edge then keeps its straight route.
        /// </summary>
        private const int KeepPortsEdges = 32;
        private readonly bool _keepPorts;

        /// <summary>
        /// The searches of the whole grid that a dense graph (<see cref="Dense"/>) down the page has in all: no way of drawing it keeps its
        /// lines apart, and the rows its tracks take make each search long.
        /// </summary>
        private const long DenseSearches = 14;
        private readonly bool _dense;

        /// <summary>Sets the search budget afresh for <paramref name="edges"/> more edges.</summary>
        internal void Budget(int edges) {
            long cells = (long)_width * _height;
            // Near linear in edges times grid: each edge may search the grid a few times over, and no more than that in all.
            Charge();
            _budget = t_budget > 0 ? t_budget : _dense ? DenseSearches * cells : Math.Min(4L * cells * Math.Max(1, edges), 4_000_000L) + (16L * cells);
            // Half of what is held back for plain links is for choosing their routes, not for searches.
            long left = Math.Max(0, StepLimit - t_spent - (t_plain ? PlainSteps / 2 : 0));
            // One link across a frame leaves the ones after it their steps too.
            if (edges == 1 && t_linksLeft > LinkShare)
                left = left / t_linksLeft * LinkShare;
            else if (t_plain)
                left /= edges > 1 ? 2 : LinkShare;
            _given = _budget = Math.Min(_budget, left);
        }

        internal void Release() {
            Charge();
            _open = 0;
            t_heap = _heap;
            if (_base is not null && _base.Length > (t_base?.Length ?? 0))
                t_base = _base;
            ArrayPool<byte>.Shared.Return(_cells);
            ArrayPool<int>.Shared.Return(_owner);
            if (_epoch == t_epoch && _steps.Length > (t_steps?.Length ?? 0))
                t_steps = _steps;
        }

        internal static int Dx(int direction) => s_dx[direction];
        internal static int Dy(int direction) => s_dy[direction];

        // As an unsigned number a negative one is past any size.
        internal bool Inside(int x, int y) => unchecked((uint)x < (uint)_width && (uint)y < (uint)_height);

        /// <summary>A box: its cells are walls, and the ring around it costly, so routes keep off its sides but at their ports.</summary>
        internal void Box(int x, int y, int width, int height) {
            Debug.Assert(x >= 0 && y >= 0 && x + width <= _width && y + height <= _height, "A box off the grid.");
            for (int row = Math.Max(0, y - 1); row < Math.Min(_height, y + height + 1); row++) {
                foreach (ref byte cell in _cells.AsSpan((row * _width) + Math.Max(0, x - 1), Math.Max(0, Math.Min(_width, x + width + 1) - Math.Max(0, x - 1))))
                    cell |= HaloBit;
            }

            Wall(x, y, width, height);
        }

        internal void Wall(int x, int y, int width, int height) {
            for (int row = Math.Max(0, y); row < Math.Min(_height, y + height); row++) {
                foreach (ref byte cell in _cells.AsSpan((row * _width) + Math.Max(0, x), Math.Max(0, Math.Min(_width, x + width) - Math.Max(0, x))))
                    cell |= WallBit;
            }
        }

        /// <summary>A label already written: a wall, and a line in the blank each side of it costs, as beside a box, for it would run into the text.</summary>
        internal void Written(int x, int y, int width) {
            Wall(x, y, width, 1);
            if (Inside(x - 1, y))
                _cells[(y * _width) + x - 1] |= HaloBit;
            if (Inside(x + width, y))
                _cells[(y * _width) + x + width] |= HaloBit;
        }

        /// <summary>Keeps a port's outside cell for one edge (numbered from 1).</summary>
        internal void Reserve(int x, int y, int edge) {
            if (Inside(x, y) && _owner[(y * _width) + x] == 0)
                _owner[(y * _width) + x] = edge;
        }

        /// <summary>The heading a boundary edge leaves and enters its boxes by, along the flow, or -1 for any: another costs more than the turn it saves.</summary>
        internal int Flow { get; set; } = -1;

        private int Sideways(int state) => Flow < 0 || (state & 3) == Flow ? 0 : 2 * TurnCost;

        /// <summary>Whether a search may cross a drawn line where it ends at a box: for an edge that has no other way.</summary>
        internal bool OverEnds { get; set; }

        /// <summary>A line already drawn: crossed straight across its axis, never run along or turned in; anything else drawn is a wall.</summary>
        internal void Drawn(int cell, int arms, char glyph) {
            byte added = DrawnBits(arms, glyph);
            _cells[cell] |= added;
            if ((added & Lines) != 0)
                Mark(cell, added);
        }

        private static byte DrawnBits(int arms, char glyph) => arms switch {
            0 => glyph switch {
                '\0' or ' ' => 0,
                '─' or '┄' or '━' or '═' or '┅' => Horizontal,
                '│' or '┆' or '┃' or '║' or '┇' => Vertical,
                >= '\u2500' and <= '\u257f' => Fixed,
                _ => WallBit
            },
            10 => Horizontal,
            5 => Vertical,
            // The end of a line at a box: a line across it reads as a joint. Kept off, but for an edge that has no other way.
            2 or 8 => Horizontal | Fixed,
            1 or 4 => Vertical | Fixed,
            _ => Fixed
        };

        /// <summary>Keeps the boxes' marks, before any line is drawn: <see cref="Refresh"/> marks a cell again from them.</summary>
        internal void Snapshot() {
            int cells = _width * _height;
            if (_base is null) {
                _base = t_base is { } kept && kept.Length >= cells ? kept : new byte[cells];
                t_base = null;
            }
            Array.Copy(_cells, _base, cells);
        }

        /// <summary>
        /// Marks a cell again, as a new router would: the boxes' marks, what the drawing holds there, and a wall where a label or a
        /// head now is. A route's own marks (its gap, the blank round its label) go.
        /// </summary>
        internal void Refresh(int cell, int arms, char glyph, bool wall, bool beside) {
            byte before = _cells[cell];
            byte value = (byte)(_base![cell] | DrawnBits(arms, glyph) | (wall ? WallBit : 0) | (beside ? HaloBit : 0));
            _cells[cell] = (byte)((value & ~Neighbours) | (before & Neighbours));
            if (((before ^ value) & Lines) == 0)
                return;
            int x = cell % _width, y = cell / _width;
            for (int d = 0; d < 4; d++) {
                int nx = x + s_dx[d], ny = y + s_dy[d];
                if (Inside(nx, ny))
                    Look(nx, ny);
            }
        }

        /// <summary>Sets a cell's note of the lines beside it from them.</summary>
        private void Look(int x, int y) {
            byte flags = 0;
            for (int d = 0; d < 4; d++) {
                int nx = x + s_dx[d], ny = y + s_dy[d];
                if (!Inside(nx, ny))
                    continue;
                byte lines = (byte)(_cells[(ny * _width) + nx] & Lines);
                flags |= (byte)((lines != 0 ? NearLine : 0) | ((lines & Fixed) != 0 ? NearFixed : 0));
            }
            ref byte cell = ref _cells[(y * _width) + x];
            cell = (byte)((cell & ~Neighbours) | flags);
        }

        /// <summary>Notes on the cells beside one that it now holds a line, and a corner or end when it does.</summary>
        private void Mark(int cell, byte lines) {
            byte flags = (byte)(NearLine | ((lines & Fixed) != 0 ? NearFixed : 0));
            int x = cell % _width, y = cell / _width;
            if (y > 0)
                _cells[cell - _width] |= flags;
            if (x < _width - 1)
                _cells[cell + 1] |= flags;
            if (y < _height - 1)
                _cells[cell + _width] |= flags;
            if (x > 0)
                _cells[cell - 1] |= flags;
        }

        internal bool Free(int x, int y) => Inside(x, y) && (_cells[(y * _width) + x] & WallBit) == 0 && (_cells[(y * _width) + x] & Lines) == 0;

        /// <summary>
        /// Searches a route from (<paramref name="x1"/>, <paramref name="y1"/>), leaving in <paramref name="start"/>, to
        /// (<paramref name="x2"/>, <paramref name="y2"/>), arriving in <paramref name="end"/>, and adds its cells to
        /// <paramref name="cells"/>. False when there is none, or the budget is spent.
        /// </summary>
        /// <summary>
        /// As the search below, with <paramref name="turnAt"/> the row (or with <paramref name="turnAcross"/> false, the column) the
        /// route should run across the flow on, or -1: of routes that cost the same, the one whose cells across the flow lie nearest it
        /// wins, so siblings turn early and on rows of their own.
        /// </summary>
        internal bool TryRoute(int edge, int x1, int y1, int start, int x2, int y2, int end, List<int> cells, int turnAt = -1, bool turnAcross = true) {
            _turnAt = turnAt;
            _turnAcross = turnAcross;
            try {
                return RouteBetween(edge, x1, y1, start, x2, y2, end, cells);
            }
            finally {
                _turnAt = -1;
            }
        }

        private int _turnAt = -1;
        private bool _turnAcross;

        private bool RouteBetween(int edge, int x1, int y1, int start, int x2, int y2, int end, List<int> cells) {
            if (!Inside(x1, y1) || !Inside(x2, y2))
                return false;
            ReadOnlySpan<int> starts = [(((y1 * _width) + x1) * 4) + start];
            ReadOnlySpan<int> goals = [(((y2 * _width) + x2) * 4) + end];
            return TryRoute(edge, starts, goals, cells);
        }

        /// <summary>
        /// For a link the budget has no search left for: a route of three pieces or two from a start to a goal, the first that no box,
        /// label or line along it stops, crossing other lines straight only, as a search would.
        /// </summary>
        internal bool TryStraight(int edge, ReadOnlySpan<int> starts, ReadOnlySpan<int> goals, List<int> cells) {
            int first = cells.Count;
            foreach (int start in starts) {
                foreach (int goal in goals) {
                    int x1 = (start >> 2) % _width, y1 = (start >> 2) / _width, x2 = (goal >> 2) % _width, y2 = (goal >> 2) / _width;
                    bool across = (start & 1) == 1, turned = ((start ^ goal) & 1) == 1;
                    int from = across ? x1 : y1, to = across ? x2 : y2;
                    // Where it turns off its first piece: at the goal's line, or half way.
                    int turn = turned ? to : (from + to) / 2;
                    (int bx, int by) = across ? (turn, y1) : (x1, turn);
                    (int cx, int cy) = turned ? (x2, y2) : across ? (turn, y2) : (x2, turn);
                    cells.Add(start >> 2);
                    if (Enterable(edge, start >> 2, start & 3) && Piece(edge, x1, y1, bx, by, start & 3, cells) && Piece(edge, bx, by, cx, cy, -1, cells) && Piece(edge, cx, cy, x2, y2, goal & 3, cells)
                        && cells.Count - first > 1 && Direction(cells[^2], cells[^1]) == (goal & 3) && Direction(cells[first], cells[first + 1]) == (start & 3)) {
                        return true;
                    }

                    cells.RemoveRange(first, cells.Count - first);
                }
            }
            return false;
        }

        /// <summary>
        /// The route Mermaid 13 draws with an edge's tracks (<see cref="RankGaps"/>): from its start straight to <paramref name="turn"/>,
        /// across there to <paramref name="via"/>, on to <paramref name="lastTurn"/>, across to its end's line and to its end; with no
        /// <paramref name="via"/> (<see cref="int.MinValue"/>), across at <paramref name="turn"/> to its end's line. False, with nothing
        /// added, when a box, a label or a line along it stops it, or it would touch a label: a search then finds another.
        /// </summary>
        internal bool TryTracks(int edge, RoutedEdge route, bool horizontal, int turn, int via, int lastTurn, List<int> cells) {
            int first = cells.Count, start = (route.Y1 * _width) + route.X1;
            int from = horizontal ? route.Y1 : route.X1, to = horizontal ? route.Y2 : route.X2, end = horizontal ? route.X2 : route.Y2;
            if (route.Start != route.End || (turn < 0 && from != to) || (via != int.MinValue && (turn < 0 || lastTurn < 0)) || !Enterable(edge, start, route.Start))
                return false;
            cells.Add(start);
            int along = horizontal ? route.X1 : route.Y1, across = from;
            bool drawn = (via == int.MinValue || (Line(turn, across) && Line(turn, via) && Line(turn = lastTurn, via))) && ((from == to && via == int.MinValue) || (Line(turn, across) && Line(turn, to))) && Line(end, to);
            for (int i = first; i < cells.Count && drawn; i++)
                drawn = (_cells[cells[i]] & HaloBit) == 0 || _owner[cells[i]] == edge;
            if (drawn && cells.Count - first > 1)
                return true;
            cells.RemoveRange(first, cells.Count - first);
            return false;

            // On from the last cell to a place along and across the flow; along it only the way it goes.
            bool Line(int nextAlong, int nextAcross) {
                (int x1, int y1) = horizontal ? (along, across) : (across, along);
                (int x2, int y2) = horizontal ? (nextAlong, nextAcross) : (nextAcross, nextAlong);
                int heading = nextAlong != along ? route.Start : -1;
                (along, across) = (nextAlong, nextAcross);
                return Piece(edge, x1, y1, x2, y2, heading, cells);
            }
        }

        private int Direction(int from, int to) => to == from - _width ? 0 : to == from + 1 ? 1 : to == from + _width ? 2 : 3;

        /// <summary>Adds the cells after the first of a straight piece; false when one cannot be entered, it does not run in <paramref name="heading"/> (-1 for any), or it turns on a line.</summary>
        private bool Piece(int edge, int x1, int y1, int x2, int y2, int heading, List<int> cells) {
            if (x1 == x2 && y1 == y2)
                return true;
            int direction = x1 == x2 ? (y2 < y1 ? 0 : 2) : x2 > x1 ? 1 : 3;
            if ((heading >= 0 && direction != heading) || (_cells[(y1 * _width) + x1] & Lines) != 0)
                return false;
            for (int x = x1, y = y1; x != x2 || y != y2;) {
                x += s_dx[direction];
                y += s_dy[direction];
                int cell = (y * _width) + x;
                if (!Enterable(edge, cell, direction))
                    return false;
                cells.Add(cell);
            }
            return true;
        }

        /// <summary>
        /// Routes from whichever start state (cell times four plus heading) reaches whichever goal state first, in one search: a
        /// boundary edge may leave and enter by any side, and searching the pairs one by one would sweep the grid once per pair
        /// that cannot connect. With <paramref name="widen"/>, a search that finds nothing in its window tries a wider one before the
        /// whole grid: a boundary edge goes round a subgraph's frame, seldom across the drawing.
        /// </summary>
        internal bool TryRoute(int edge, ReadOnlySpan<int> starts, ReadOnlySpan<int> goals, List<int> cells, bool widen = false) {
            int left = _width, right = -1, top = _height, bottom = -1;
            for (int i = 0; i < starts.Length + goals.Length; i++) {
                int cell = (i < starts.Length ? starts[i] : goals[i - starts.Length]) >> 2;
                left = Math.Min(left, cell % _width);
                right = Math.Max(right, cell % _width);
                top = Math.Min(top, cell / _width);
                bottom = Math.Max(bottom, cell / _width);
            }
            if (right < 0)
                return false;
            left -= Window;
            top -= Window;
            right += Window;
            bottom += Window;
            if (Search(edge, starts, goals, left, top, right, bottom, cells))
                return true;
            if (_shut)
                return false;
            if (widen && (left > 0 || top > 0 || right < _width - 1 || bottom < _height - 1)) {
                left -= 3 * Window;
                top -= 3 * Window;
                right += 3 * Window;
                bottom += 3 * Window;
                if (Search(edge, starts, goals, left, top, right, bottom, cells))
                    return true;
                if (_shut)
                    return false;
            }
            return (left > 0 || top > 0 || right < _width - 1 || bottom < _height - 1)
                && Search(edge, starts, goals, 0, 0, _width - 1, _height - 1, cells);
        }

        private bool Search(int edge, ReadOnlySpan<int> starts, ReadOnlySpan<int> goals, int left, int top, int right, int bottom, List<int> cells) {
            _shut = false;
            if (_budget <= 0)
                return false;
            if (++t_generation == int.MaxValue || _epoch != t_epoch) {
                Array.Clear(_steps);
                t_generation = 1;
                _epoch = ++t_epoch;
            }

            _open = 0;
            int open = 0;
            foreach (int goal in goals) {
                if (Enterable(edge, goal >> 2, goal & 3))
                    open++;
            }
            if (open == 0)
                return false;
            // The goals' cells and columns and rows, worked out once: the distance left is asked for at every step.
            Span<int> goalCells = goals.Length <= 8 ? stackalloc int[8] : new int[goals.Length];
            Span<int> goalX = goals.Length <= 8 ? stackalloc int[8] : new int[goals.Length];
            Span<int> goalY = goals.Length <= 8 ? stackalloc int[8] : new int[goals.Length];
            for (int i = 0; i < goals.Length; i++) {
                goalCells[i] = goals[i] >> 2;
                goalX[i] = goalCells[i] % _width;
                goalY[i] = goalCells[i] / _width;
            }
            goalCells = goalCells[..goals.Length];
            goalX = goalX[..goals.Length];
            goalY = goalY[..goals.Length];
            left = Math.Max(left, 0);
            top = Math.Max(top, 0);
            right = Math.Min(right, _width - 1);
            bottom = Math.Min(bottom, _height - 1);
            // An edge that may enter anywhere along a large subgraph has a goal for each cell of its sides.
            if (goals.Length > 8 && TableSteps(left, top, right, bottom) > _budget) {
                _budget = 0;
                return false;
            }
            ReadOnlySpan<int> distance = goals.Length > 8 ? Distances(goalCells, left, top, right, bottom) : default;
            foreach (int goal in goalCells)
                _cells[goal] |= GoalBit;
            try {
                return Search(edge, starts, goals, left, top, right, bottom, goalX, goalY, distance, cells);
            }
            finally {
                foreach (int goal in goalCells)
                    _cells[goal] &= unchecked((byte)~GoalBit);
            }
        }

        /// <summary>What <see cref="Distances"/> counts for: two passes over the window are about as much work as a step for every sixteen cells.</summary>
        private static int TableSteps(int left, int top, int right, int bottom) => (right - left + 1) * (bottom - top + 1) / 16;

        // The distances of the last search with many goals, kept for the thread.
        [ThreadStatic]
        private static int[]? t_distances;

        /// <summary>
        /// Each cell's distance to the nearest goal, as <see cref="Remaining"/> gives it, by cell, over a window that holds every goal:
        /// two passes over the window, where measuring to each goal at every step costs the steps times the goals.
        /// </summary>
        internal ReadOnlySpan<int> Distances(ReadOnlySpan<int> goals, int left, int top, int right, int bottom) {
            int width = _width;
            _budget -= TableSteps(left, top, right, bottom);
            int[] distance = t_distances is { } kept && kept.Length >= width * _height ? kept : t_distances = new int[width * _height];
            for (int y = top; y <= bottom; y++)
                distance.AsSpan((y * width) + left, right - left + 1).Fill(int.MaxValue / 2);
            foreach (int goal in goals)
                distance[goal] = 0;
            for (int y = top; y <= bottom; y++) {
                for (int x = left, cell = (y * width) + left; x <= right; x++, cell++) {
                    if (y > top)
                        distance[cell] = Math.Min(distance[cell], distance[cell - width] + 1);
                    if (x > left)
                        distance[cell] = Math.Min(distance[cell], distance[cell - 1] + 1);
                }
            }
            for (int y = bottom; y >= top; y--) {
                for (int x = right, cell = (y * width) + right; x >= left; x--, cell--) {
                    if (y < bottom)
                        distance[cell] = Math.Min(distance[cell], distance[cell + width] + 1);
                    if (x < right)
                        distance[cell] = Math.Min(distance[cell], distance[cell + 1] + 1);
                }
            }
            return distance;
        }

        private bool Search(int edge, ReadOnlySpan<int> starts, ReadOnlySpan<int> goals, int left, int top, int right, int bottom, ReadOnlySpan<int> goalX, ReadOnlySpan<int> goalY, ReadOnlySpan<int> distance, List<int> cells) {
            byte[] grid = _cells;
            int generation = t_generation;
            int[] owner = _owner;
            Step[] steps = _steps;
            int width = _width;
            foreach (int begin in starts) {
                if (!Enterable(edge, begin >> 2, begin & 3) || goals.Contains(begin))
                    continue;
                steps[begin].Stamp = generation;
                steps[begin].Cost = Sideways(begin);
                steps[begin].Parent = -1;
                steps[begin].Late = 0;
                Enqueue(begin, Key((distance.IsEmpty ? Remaining((begin >> 2) % _width, (begin >> 2) / _width, goalX, goalY) : distance[begin >> 2]) + Sideways(begin), 0));
            }
            // A search that takes long may have no way at all: from time to time it looks back from the goals too.
            bool clipped = false;
            int taken = 0, first = t_firstLook > 0 ? t_firstLook : FirstLook, look = first;
            while (_open > 0) {
                (int state, int priority) = Dequeue();
                if (--_budget < 0)
                    return false;
                WorkWatch.Check(++taken);
                if (taken == look) {
                    if (look == first)
                        StartLookBack(edge, goals, left, top, right, bottom);
                    Back back = LookBack(edge, starts, goals, left, top, right, bottom, look);
                    if (back == Back.Shut)
                        return false;
                    look = back == Back.Reached ? int.MaxValue : look * 2;
                }
                int cell = state >> 2, direction = state & 3;
                byte here = grid[cell];
                if ((here & GoalBit) != 0 && goals.Contains(state)) {
                    Collect(state, cells);
                    return true;
                }
                int cx = cell % width, cy = cell / width;
                int cost = steps[state].Cost;
                if (priority > Key(cost + (distance.IsEmpty ? Remaining(cx, cy, goalX, goalY) : distance[cell]), steps[state].Late))
                    continue;
                int late = steps[state].Late;
                // A cell another edge runs through is crossed straight, never turned in; a route leaves its port straight, as a turn
                // there would not meet the box.
                bool straight = (here & Lines) != 0 || steps[state].Parent < 0;
                for (int next = 0; next < 4; next++) {
                    if (next == ((direction + 2) & 3) || (straight && next != direction))
                        continue;
                    int x = cx + s_dx[next], y = cy + s_dy[next];
                    if (x < left || x > right || y < top || y > bottom) {
                        clipped |= Inside(x, y);
                        continue;
                    }
                    int target = (y * width) + x;
                    byte there = grid[target];
                    int lines = there & Lines;
                    if (OverEnds && lines is (Horizontal | Fixed) or (Vertical | Fixed))
                        lines &= ~Fixed;
                    // Never a wall or another edge's port; across one other line straight, never along it, and never through a corner or
                    // an end (as Enterable).
                    if ((there & WallBit) != 0 || (owner[target] != 0 && owner[target] != edge) || (lines != 0 && lines != ((next & 1) == 0 ? Horizontal : Vertical)))
                        continue;
                    // Corners side by side read as joined: keep a cell between a turn and another route.
                    int step = cost + 1 + (next != direction ? TurnCost + ((here & NearLine) != 0 ? NearCost : 0) : 0) + (lines != 0 ? CrossCost : 0)
                        + ((lines == 0 && (there & NearFixed) != 0) ? NearCost : 0)
                        + ((there & HaloBit) != 0 && owner[target] != edge ? 2 * NearCost : 0);
                    int key = (target * 4) + next;
                    // A goal is entered toward its box, and nothing turns there.
                    if ((there & GoalBit) != 0 && !goals.Contains(key))
                        continue;
                    if ((there & GoalBit) != 0)
                        step += Sideways(key);
                    // Of equal routes, the one across the flow nearest the row (or column) to turn at.
                    int later = late + (_turnAt < 0 ? 0 : _turnAcross ? ((next & 1) == 1 ? Math.Abs(y - _turnAt) : 0) : ((next & 1) == 0 ? Math.Abs(x - _turnAt) : 0));
                    if (steps[key].Stamp == generation && (steps[key].Cost < step || (steps[key].Cost == step && steps[key].Late <= later)))
                        continue;
                    steps[key].Stamp = generation;
                    steps[key].Cost = step;
                    steps[key].Late = later;
                    steps[key].Parent = state;
                    Enqueue(key, Key(step + (distance.IsEmpty ? Remaining(x, y, goalX, goalY) : distance[target]), later));
                }
            }
            _shut = !clipped;
            return false;
        }

        /// <summary>The order states are searched in: the least estimate first, and of equal ones the least late (to 63).</summary>
        private static int Key(int estimate, int late) => (estimate << 6) + Math.Min(late, 63);

        private void Enqueue(int state, int priority) {
            if (_open == _heap.Length)
                Array.Resize(ref _heap, _heap.Length * 2);
            (int State, int Priority)[] heap = _heap;
            int index = _open++;
            while (index > 0) {
                int parent = (index - 1) >> 2;
                if (priority >= heap[parent].Priority)
                    break;
                heap[index] = heap[parent];
                index = parent;
            }
            heap[index] = (state, priority);
        }

        private (int State, int Priority) Dequeue() {
            (int State, int Priority)[] heap = _heap;
            (int State, int Priority) root = heap[0];
            int size = --_open;
            if (size > 0) {
                (int State, int Priority) last = heap[size];
                int index = 0, child;
                while ((child = (index << 2) + 1) < size) {
                    int least = child, bound = Math.Min(child + 4, size);
                    while (++child < bound) {
                        if (heap[child].Priority < heap[least].Priority)
                            least = child;
                    }
                    if (last.Priority <= heap[least].Priority)
                        break;
                    heap[index] = heap[least];
                    index = least;
                }
                heap[index] = last;
            }
            return root;
        }

        /// <summary>The distance left to the nearest goal: never more than the route still costs.</summary>
        private static int Remaining(int x, int y, ReadOnlySpan<int> goalX, ReadOnlySpan<int> goalY) {
            if (goalX.Length == 1)
                return Math.Abs(x - goalX[0]) + Math.Abs(y - goalY[0]);
            int best = int.MaxValue;
            for (int i = 0; i < goalX.Length; i++)
                best = Math.Min(best, Math.Abs(x - goalX[i]) + Math.Abs(y - goalY[i]));
            return best;
        }

        private bool Enterable(int edge, int cell, int direction) {
            if ((_cells[cell] & WallBit) != 0 || (_owner[cell] != 0 && _owner[cell] != edge))
                return false;
            int used = _cells[cell] & Lines;
            // Straight across one other line; never along it, and never through a corner or an end.
            return used == 0 || (used == (direction is 0 or 2 ? Horizontal : Vertical));
        }

        private void Collect(int goal, List<int> cells) {
            int from = cells.Count;
            for (int state = goal; state >= 0; state = _steps[state].Parent)
                cells.Add(state >> 2);
            cells.Reverse(from, cells.Count - from);
        }

        /// <summary>Marks a placed route: straight cells by their axis, corners and ends as taken.</summary>
        internal void Use(List<int> cells, int from, int count) {
            for (int i = from; i < from + count; i++) {
                int cell = cells[i];
                Debug.Assert((uint)cell < (uint)(_width * _height), "A route off the grid.");
                bool before = i > from, after = i < from + count - 1;
                byte axis = !before || !after ? Fixed
                    : Axis(cells[i - 1], cell) == Axis(cell, cells[i + 1]) ? Axis(cell, cells[i + 1]) : Fixed;
                byte lines = (byte)((_cells[cell] & Lines) == 0 ? axis : (_cells[cell] & Lines) | Fixed);
                _cells[cell] = (byte)((_cells[cell] & ~Lines) | lines);
                Mark(cell, lines);
            }
        }


        /// <summary>
        /// Finds a gap on a placed route for its label of <paramref name="rows"/> rows, each <paramref name="length"/> cells or less: on
        /// a straight run across, with a line cell and a blank on each side, the middle row on the line and the others on free cells
        /// above and below; or in as many rows of a run down, the text centred on the line in free cells. The <paramref name="ends"/>
        /// cells at each end stay clear for marks (an entity relationship's cardinality). The nearest to the route's middle wins, or the
        /// nearest to <paramref name="along"/>, the row (column with <paramref name="horizontal"/>) in the middle of its gap's labels,
        /// where Mermaid 13 has every label of the gap; its cells become walls. <see cref="RoutedEdge.LabelY"/> is the label's top row.
        /// </summary>
        internal void Label(List<int> cells, int first, int count, int length, int rows, int ends, ref RoutedEdge route, int along = -1, bool horizontal = false) {
            int best = int.MaxValue;
            int middle = count / 2;
            // The rows above the line in a gap across, as Mermaid 13 centres a label on its edge.
            int above = (rows - 1) / 2;
            // Across: the gap is the label and a blank each side, inside the route, with two line cells before it and the end after.
            for (int start = 3 + ends; start + length + 2 + ends <= count - 1; start++) {
                int a = cells[first + start - 1];
                bool fits = true;
                for (int i = start - 1; i <= start + length && fits; i++) {
                    fits = cells[first + i] / _width == a / _width && (_cells[cells[first + i]] & Lines) == Horizontal
                        && (i == start - 1 || Math.Abs(cells[first + i] - cells[first + i - 1]) == 1);
                }

                fits &= Axis(cells[first + start - 2], a) == Horizontal && Axis(cells[first + start - 3], cells[first + start - 2]) == Horizontal
                    && Axis(cells[first + start + length], cells[first + start + length + 1]) == Horizontal
                    && Axis(cells[first + start + length + 1], cells[first + start + length + 2]) == Horizontal
                    && Plain(cells[first + start - 2], Horizontal) && Plain(cells[first + start + length + 1], Horizontal);
                int score = along < 0 ? Math.Abs(start + (length / 2) - middle) * 2
                    : horizontal ? Math.Abs((cells[first + start] % _width) + (cells[first + start + length - 1] % _width) - (2 * along) - ((length - 1) & 1))
                    : 4 + (2 * Math.Abs((a / _width) - along));
                if (!fits || score >= best)
                    continue;
                int x0 = Math.Min(cells[first + start] % _width, cells[first + start + length - 1] % _width), top = (a / _width) - above;
                if ((rows > 1 && !RowsFree(x0, top, length, rows, above, -1, ends > 0)) || (ends > 0 && !Apart(x0, top, length, rows)))
                    continue;
                score += Crowded(x0, top, length, rows, ends, along);
                if (score >= best)
                    continue;
                best = score;
                route.GapFirst = start - 1;
                route.GapCount = length + 2;
                route.LabelX = x0;
                route.LabelY = top;
            }
            // Down: as many rows of a vertical run as the label has, two line cells above and below; between an entity
            // relationship's marks and its label one line cell is enough, as Mermaid 13 draws it.
            int plain = ends > 0 ? 1 : 2;
            for (int m = plain + ends; m + rows + plain - 1 <= count - 1 - ends; m++) {
                bool fits = Plain(cells[first + m - 1], Vertical) && Plain(cells[first + m + rows], Vertical);
                for (int i = m - 2; i <= m + rows && fits; i++)
                    fits = Axis(cells[first + i], cells[first + i + 1]) == Vertical;
                for (int i = m; i < m + rows && fits; i++)
                    fits = (_cells[cells[first + i]] & Lines) == Vertical;
                if (!fits)
                    continue;
                int cell = cells[first + m], last = cells[first + m + rows - 1];
                int x0 = (cell % _width) - ((length - 1) / 2), y = Math.Min(cell, last) / _width;
                int score = (along < 0 ? (Math.Abs(m + (rows / 2) - middle) * 2) + 1 : horizontal ? 5 + (2 * Math.Abs((cell % _width) - along)) : 2 * Math.Abs(y + ((rows - 1) / 2) - along)) + Crowded(x0, y, length, rows, ends, along);
                if (x0 - 1 >= 0 && x0 + length < _width && score < best && RowsFree(x0, y, length, rows, -1, cell % _width, ends > 0) && (ends == 0 || Apart(x0, y, length, rows))) {
                    best = score;
                    route.GapFirst = m;
                    route.GapCount = rows;
                    route.LabelX = x0;
                    route.LabelY = y;
                }
            }
            // Beside the route, nearest its middle and a blank from its line: right or left of a run down, above or below a run across;
            // clear of other labels and boxes where it can be.
            // An edge across a frame, or one with no room for its label in a gap, goes there too when its own line has only a place against
            // another label.
            RoutedEdge against = route;
            if (along < 0 && ends == 0 && route.LabelX >= 0 && Crowded(route.LabelX, route.LabelY, length, rows, ends, along) > 0)
                route.LabelX = -1;
            else
                against.LabelX = -1;
            for (int pass = 0; pass < (against.LabelX >= 0 ? 1 : 2) && ends == 0 && route.LabelX < 0; pass++) {
                for (int step = 0; step < 2 * count && route.LabelX < 0; step++) {
                    int m = middle + ((step & 1) == 0 ? step / 2 : -((step + 1) / 2));
                    if (m < 1 || m >= count - 1)
                        continue;
                    int cell = cells[first + m], x = cell % _width, y = cell / _width;
                    bool down = Axis(cells[first + m - 1], cell) == Vertical;
                    for (int side = 0; side < 2; side++) {
                        int lx = !down ? x - (length / 2) : side == 0 ? x + 2 : x - 1 - length;
                        int ly = down ? y : side == 0 ? y - rows : y + 1;
                        if (!RowsFree(lx, ly, length, rows, -1, -1, _keepPorts || ends > 0) || (pass == 0 && !Apart(lx, ly, length, rows)))
                            continue;
                        route.GapCount = 0;
                        route.LabelX = lx;
                        route.LabelY = ly;
                        break;
                    }
                }
            }
            if (route.LabelX < 0 && against.LabelX >= 0)
                route = against;
            // An entity relationship's label, beside it one blank from its line: right of a run down, above a run across. It
            // may go left of a run down too, and keeps two more blanks clear past it, so that it reads as no other line's.
            for (int m = 1 + ends; m < count - 1 - ends && route.LabelX < 0; m++) {
                int cell = cells[first + m];
                int x = cell % _width, y = cell / _width;
                bool down = Axis(cells[first + m - 1], cell) == Vertical;
                int lx = down ? x + 2 : x - (length / 2), ly = down ? y : y - rows;
                if (RowsFree(lx, ly, length, rows, -1, -1, _keepPorts || ends > 0) && (ends == 0 || !down || (Clear(lx + length + 1, ly, rows) && Open(lx, ly, length, rows)))) {
                    route.GapCount = 0;
                    route.LabelX = lx;
                    route.LabelY = ly;
                }
                else if (ends > 0 && down && RowsFree(x - 1 - length, y, length, rows, -1, -1, _keepPorts || ends > 0) && Clear(x - length - 4, y, rows) && Open(x - 1 - length, y, length, rows)) {
                    route.GapCount = 0;
                    route.LabelX = x - 1 - length;
                    route.LabelY = y;
                }
            }
            // Near the route's middle: first on free cells a row or two away, right of it or left of it; then, as the last resort,
            // right of it up to twelve rows away on any cell that is not a box or another label.
            if (route.LabelX < 0 && count > 0) {
                int mid = cells[first + middle], mx = mid % _width, my = mid / _width;
                for (int distance = 0; distance <= 2 && route.LabelX < 0; distance++) {
                    for (int option = 0; option < 4 && route.LabelX < 0; option++) {
                        int ly = my + ((option & 1) == 0 ? distance : -distance);
                        int lx = option < 2 ? mx + 2 : mx - length - 1;
                        if (RowsFree(lx, ly, length, rows, -1, -1, _keepPorts || ends > 0)) {
                            route.GapCount = 0;
                            route.LabelX = lx;
                            route.LabelY = ly;
                        }
                    }
                }
                for (int distance = 0; distance <= 12 && route.LabelX < 0; distance++) {
                    for (int side = 0; side < (distance == 0 ? 1 : 2) && route.LabelX < 0; side++) {
                        int ly = my + (side == 0 ? distance : -distance);
                        bool fits = mx + 1 + length <= _width && ly >= 0 && ly + rows <= _height;
                        for (int row = ly; row < ly + rows && fits; row++) {
                            for (int i = mx + 1; i < mx + 1 + length && fits; i++)
                                fits = (_cells[(row * _width) + i] & WallBit) == 0;
                        }
                        if (fits) {
                            route.GapCount = 0;
                            route.LabelX = mx + 1;
                            route.LabelY = ly;
                        }
                    }
                }
            }
            if (route.LabelX < 0)
                return;
            for (int y = route.LabelY; y < route.LabelY + rows; y++) {
                for (int x = route.LabelX - 1; x <= route.LabelX + length; x++)
                    WallCell(x, y);
            }
        }

        /// <summary>Places a label at (<paramref name="x"/>, <paramref name="y"/>) beside its route, when those cells and a blank each side are free.</summary>
        internal bool LabelAt(int x, int y, int length, int rows, ref RoutedEdge route) {
            if (!RowsFree(x, y, length, rows, -1, -1, _keepPorts))
                return false;
            route.GapCount = 0;
            route.LabelX = x;
            route.LabelY = y;
            for (int row = y; row < y + rows; row++) {
                for (int i = x - 1; i <= x + length; i++)
                    WallCell(i, row);
            }
            return true;
        }

        /// <summary>
        /// Whether <paramref name="rows"/> rows from (<paramref name="x"/>, <paramref name="y"/>), <paramref name="length"/> cells and a
        /// blank each side, are free; but row <paramref name="skipRow"/> and column <paramref name="lineX"/>, the route's own line. With
        /// <paramref name="ports"/>, a cell kept for another edge's port is not free either.
        /// </summary>
        private bool RowsFree(int x, int y, int length, int rows, int skipRow, int lineX, bool ports = false) {
            if (x - 1 < 0 || x + length >= _width || y < 0 || y + rows > _height)
                return false;
            for (int row = 0; row < rows; row++) {
                if (row == skipRow)
                    continue;
                for (int i = x - 1; i <= x + length; i++) {
                    // Beside the route, nor a cell kept for an edge's port, which its route has yet to leave by.
                    if (i != lineX && (!Free(i, y + row) || (ports && _owner[((y + row) * _width) + i] != 0)))
                        return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Whether the rows right above and below a label's are clear of another label (or box) over its width: an entity
        /// relationship's label on the row next to another's would read as one label of two lines.
        /// </summary>
        private bool Apart(int x, int y, int length, int rows) {
            for (int i = x; i < x + length; i++) {
                if ((Inside(i, y - 1) && (_cells[((y - 1) * _width) + i] & WallBit) != 0) || (Inside(i, y + rows) && (_cells[((y + rows) * _width) + i] & WallBit) != 0))
                    return false;
            }
            return true;
        }

        /// <summary>
        /// What a place right above or below another label (or a box), or one blank beside it, costs, against one further along the route:
        /// the two would read as one label of two lines, or as one line. An entity relationship's label takes no place above or below
        /// another at all (<see cref="Apart"/>); labels in their gap's row (<paramref name="along"/>) are placed apart.
        /// </summary>
        private int Crowded(int x, int y, int length, int rows, int ends, int along) =>
            (ends == 0 && !Apart(x, y, length, rows)) || (along < 0 && (Beside(x - 2, y, rows) || Beside(x + length + 1, y, rows))) ? 24 : 0;

        private bool Beside(int x, int y, int rows) {
            for (int row = y; row < y + rows; row++) {
                if (Inside(x, row) && (_cells[(row * _width) + x] & WallBit) != 0)
                    return true;
            }
            return false;
        }

        /// <summary>Whether two cells from <paramref name="x"/> on <paramref name="rows"/> rows hold no line, box or label; off the grid is clear.</summary>
        private bool Clear(int x, int y, int rows) {
            for (int row = y; row < y + rows; row++) {
                for (int i = x; i < x + 2; i++) {
                    if (Inside(i, row) && !Free(i, row))
                        return false;
                }
            }
            return true;
        }

        /// <summary>Whether the rows right above and below a label beside its line hold no line, box or label over its width.</summary>
        private bool Open(int x, int y, int length, int rows) {
            for (int i = x; i < x + length; i++) {
                if ((Inside(i, y - 1) && !Free(i, y - 1)) || (Inside(i, y + rows) && !Free(i, y + rows)))
                    return false;
            }
            return true;
        }

        /// <summary>A line cell of this route alone (or its end): a crossing right next to the gap would lose an arm and read as a junction.</summary>
        private bool Plain(int cell, byte axis) => (_cells[cell] & Lines) is var lines && (lines == axis || lines == Fixed);

        internal static byte Axis(int a, int b) => Math.Abs(a - b) == 1 ? Horizontal : Vertical;

        internal void WallCell(int x, int y) {
            if (Inside(x, y))
                _cells[(y * _width) + x] |= WallBit;
        }

        internal bool Crossed(int cell) => (_cells[cell] & Lines & (Horizontal | Vertical)) == (Horizontal | Vertical) || (_cells[cell] & Lines) == Fixed;
    }
}
