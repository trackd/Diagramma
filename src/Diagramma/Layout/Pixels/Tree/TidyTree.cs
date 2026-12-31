using System.Numerics;

namespace Diagramma.Layout.Pixels.Tree;

/// <summary>The four tree directions of Mermaid 13's layout model (<c>Dir</c>).</summary>
internal enum TreeDirection : byte { TB, BT, LR, RL }

/// <summary><c>tidyTree.orientation</c>: <c>auto</c> follows the diagram (two-sided for mindmap), else forced.</summary>
internal enum TidyTreeOrientation : byte { Auto, TwoSided, TB, BT, LR, RL }

/// <summary>How the diagram draws its edges (Mermaid 13's <c>LayoutGraph.routing</c>).</summary>
internal enum TreeRouting : byte { Curved, Stepped, Straight }

/// <summary>A box by its corners.</summary>
internal struct TreeRect {
    internal double X0, Y0, X1, Y1;
    internal TreeRect(double x0, double y0, double x1, double y1) {
        (X0, Y0, X1, Y1) = (x0, y0, x1, y1);
    }

    internal readonly double CenterX => (X0 + X1) / 2;
    internal readonly double CenterY => (Y0 + Y1) / 2;
    internal readonly TreeRect Offset(double dx, double dy) => new(X0 + dx, Y0 + dy, X1 + dx, Y1 + dy);
    internal void Merge(in TreeRect other) {
        X0 = Math.Min(X0, other.X0);
        Y0 = Math.Min(Y0, other.Y0);
        X1 = Math.Max(X1, other.X1);
        Y1 = Math.Max(Y1, other.Y1);
    }
}

/// <summary>A group of the tree model: its padding, its title's width and where the title sits.</summary>
internal struct TreeGroup {
    internal double PadLeft, PadTop, PadRight, PadBottom, TitleWidth;
    /// <summary>The width of the title as drawn, and where it ends below the frame's top.</summary>
    internal double TitleSpan, Header;
    /// <summary>The group's parent group, or -1.</summary>
    internal int Parent;
    internal bool TitleBottom;
    /// <summary>-1 left, 0 centre, 1 right.</summary>
    internal sbyte TitleAlign;
}

/// <summary>An edge of the tree model. Ends are items: node <c>i</c>, or group <c>g</c> as <c>NodeCount + g</c>.</summary>
internal struct TreeEdge {
    internal int Source, Target;
    internal double LabelWidth, LabelHeight, StartWidth, StartHeight, EndWidth, EndHeight;
    /// <summary>How far past the parent a trunk this edge is on splits, and how far the mark at its child reaches; neither is in Mermaid 13's graph.</summary>
    internal double Stem, Mark;
    /// <summary>What an arrowhead or mark takes of a link between a box and a group around it, at its source and its target.</summary>
    internal double OwnTail, OwnHead;
    internal double StartMarkerLength, StartMarkerWidth, EndMarkerLength, EndMarkerWidth;
    internal readonly bool HasLabel => LabelWidth > 0 || LabelHeight > 0;
    internal readonly bool HasStart => StartWidth > 0 || StartHeight > 0;
    internal readonly bool HasEnd => EndWidth > 0 || EndHeight > 0;
}

/// <summary>
/// The input of <see cref="TidyTree"/>: Mermaid 13's <c>LayoutGraph</c> as the tidy-tree engine reads it, without ids.
/// </summary>
internal sealed class TidyTreeGraph {
    internal int NodeCount;
    internal double[] Width = [], Height = [];
    /// <summary>Each node's group, or -1.</summary>
    internal int[] NodeParent = [];
    internal TreeGroup[] Groups = [];
    internal TreeEdge[] Edges = [];
    internal double NodeSpacing, RankSpacing, Padding, HeadRoom;
    internal TreeDirection Direction;
    internal bool TwoSided;
    internal TreeRouting Routing;
    internal int GroupCount => Groups.Length;
}

/// <summary>What <see cref="TidyTree.Layout"/> places, shifted so the drawing starts at the padding.</summary>
internal sealed class TidyTreeResult {
    internal double Width, Height;
    internal double[] X = [], Y = [];
    internal TreeRect[] GroupBoxes = [];
    internal (double X, double Y)[] TitlePoints = [];
    /// <summary>Each edge's points: <see cref="RouteStart"/> and <see cref="RouteCount"/> index <see cref="Points"/>.</summary>
    internal (double X, double Y)[] Points = [];
    internal int[] RouteStart = [], RouteCount = [];
    internal (double X, double Y)?[] Labels = [], StartLabels = [], EndLabels = [];
    internal TreeDirection Direction;
    /// <summary>The box tests the group separation and the label placement spent, each bounded by its own work budget.</summary>
    internal long GroupWork, LabelWork;
}

/// <summary>
/// Mermaid 13's <c>@mermaid-js/layout-tidy-tree</c> (MIT, packages/layout-tidy-tree/src): Atze van der Ploeg's (2014) non-layered
/// tidy tree, in the four directions and two-sided, over the spanning forest of the graph's first incoming edges. Groups wrap
/// their members and are pushed apart; tree edges run port to port, the others straight between box borders; labels take the
/// first clear place. Linear in the tree; the group and label passes are quadratic and stop at a fixed work budget.
/// </summary>
internal sealed partial class TidyTree {
    /// <summary>The box tests the group separation and the label placement may each spend before they keep what they have.</summary>
    internal const long WorkBudget = 40_000_000;
    private const int Virtual = -2;

    private readonly TidyTreeGraph _graph;
    private readonly Forest _forest;
    private readonly Hierarchy _hierarchy;
    // The tidy nodes of the subtree being laid out; children are contiguous in _kids.
    private TidyNode[] _pool;
    private int _poolCount;
    private int[] _kids;
    private int _kidCount;
    private BoundList _bounds;
    // BuildSubtree's scratch, one slot per node: it is not reentrant.
    private readonly int[] _tidyOf, _order, _stack, _scratch;
    private readonly double[] _orderY, _stackY;

    /// <summary>By node, how far below it the trunk of its links splits; 0 for midway, as Mermaid 13 draws it.</summary>
    private readonly double[] _split;

    /// <summary>By node, the breadth of the labels on the links between it and its parent, side by side; 0 with fewer than two links. Null for none.</summary>
    private double[]? _abreast;

    /// <summary>By edge, where a link from a box to itself runs; null without any.</summary>
    private SelfLoop[]? _loops;

    /// <summary>By item, the room its links to itself take past its near and its far side across the flow; null without any.</summary>
    private (double Near, double Far)[]? _loopRoom;

    /// <summary>How far such a link runs past its box, on which side, and how far from the middle of that side it meets the box.</summary>
    private readonly record struct SelfLoop(double Outside, double Along, bool Near);

    private TidyTree(TidyTreeGraph graph) {
        _graph = graph;
        _forest = new Forest(graph);
        _hierarchy = new Hierarchy(graph);
        int capacity = Math.Max(4, (graph.NodeCount * 2) + 2);
        _pool = new TidyNode[capacity];
        _kids = new int[capacity];
        int n = Math.Max(1, graph.NodeCount);
        (_tidyOf, _order, _stack, _scratch) = (new int[n], new int[n], new int[n], new int[n]);
        (_orderY, _stackY, _split) = (new double[n * 2], new double[n], new double[n]);
        _bounds = new BoundList(16);
    }

    /// <summary>Measures the labels of links that will lie side by side (<see cref="SideBySide"/>), so that their neighbours keep clear.</summary>
    private void MeasureAbreast(bool horizontal) {
        TreeEdge[] edges = _graph.Edges;
        int[]? links = null;
        for (int e = 0; e < edges.Length; e++) {
            (int from, int to) = (edges[e].Source, edges[e].Target);
            if (from >= _graph.NodeCount || to >= _graph.NodeCount || from == to || _forest.Via[to] == e)
                continue;
            int child = _forest.Parent[to] == from ? to : _forest.Parent[from] == to ? from : -1;
            if (child < 0)
                continue;
            links ??= new int[_graph.NodeCount];
            _abreast ??= new double[_graph.NodeCount];
            if (links[child]++ == 0)
                _abreast[child] = LabelPlacer.LabelBreadth(edges[_forest.Via[child]], horizontal);
            _abreast[child] += LabelPlacer.LabelBreadth(edges[e], horizontal) + LinkLabels.Gap;
        }
    }

    /// <summary>
    /// Gives each link from a box to itself a place of its own, as Mermaid 13's layered engine does: beside the box across the flow,
    /// where no link of the tree runs, on alternating sides and past the one before with its label. Its tidy-tree plugin draws
    /// them all on one line, at the right (routes.ts <c>routeNonTreeEdge</c>), which runs over the links of a tree that goes that way.
    /// </summary>
    private void PlaceLoops(bool horizontal) {
        TreeEdge[] edges = _graph.Edges;
        int[]? count = null;
        double reach = Math.Max(_graph.RankSpacing / 2, 10);
        for (int e = 0; e < edges.Length; e++) {
            int item = edges[e].Source;
            if (item != edges[e].Target)
                continue;
            count ??= new int[_graph.NodeCount + _graph.GroupCount];
            _loops ??= new SelfLoop[edges.Length];
            _loopRoom ??= new (double, double)[count.Length];
            int nth = count[item]++;
            bool near = (nth & 1) == 1;
            ref (double Near, double Far) room = ref _loopRoom[item];
            double outside = (near ? room.Near : room.Far) + reach, breadth = LabelPlacer.LabelBreadth(edges[e], horizontal);
            _loops[e] = new(outside, 0.5 - (0.25 / ((nth >> 1) + 1)), near);
            double taken = outside + (breadth > 0 ? breadth + (2 * LabelPlacer.Gap) : 0);
            room = near ? (taken, room.Far) : (room.Near, taken);
        }
    }

    /// <summary>A node's breadth with its links to itself, as wide on either side so that it stays in line with its parent.</summary>
    private double Breadth(int node, bool horizontal) => (horizontal ? _graph.Height[node] : _graph.Width[node])
        + (_loopRoom is null ? 0 : 2 * Math.Max(_loopRoom[node].Near, _loopRoom[node].Far));

    /// <summary>Has the nodes' boxes take their links to themselves in, for the groups round them, or leaves them out again.</summary>
    private void WidenForLoops(TreeRect[] boxes, bool horizontal, int sign) {
        for (int i = 0; _loopRoom is not null && i < _graph.NodeCount; i++) {
            (double near, double far) = (sign * _loopRoom[i].Near, sign * _loopRoom[i].Far);
            ref TreeRect box = ref boxes[i];
            box = horizontal ? new(box.X0, box.Y0 - near, box.X1, box.Y1 + far) : new(box.X0 - near, box.Y0, box.X1 + far, box.Y1);
        }
    }

    /// <summary>Lays <paramref name="graph"/> out, in <paramref name="orientation"/> (<c>tidyTree.orientation</c>).</summary>
    internal static TidyTreeResult Layout(TidyTreeGraph graph, TidyTreeOrientation orientation) {
        bool twoSided = orientation == TidyTreeOrientation.TwoSided || (orientation == TidyTreeOrientation.Auto && graph.TwoSided);
        TreeDirection direction = orientation switch {
            TidyTreeOrientation.TB => TreeDirection.TB,
            TidyTreeOrientation.BT => TreeDirection.BT,
            TidyTreeOrientation.LR => TreeDirection.LR,
            TidyTreeOrientation.RL => TreeDirection.RL,
            _ => graph.Direction,
        };
        double pad = graph.Padding;
        if (graph.NodeCount == 0 && graph.GroupCount == 0)
            return new TidyTreeResult { Width = 2 * pad, Height = 2 * pad, Direction = direction };
        return new TidyTree(graph).Run(twoSided, direction);
    }

    private TidyTreeResult Run(bool twoSided, TreeDirection direction) {
        TidyTreeGraph graph = _graph;
        int n = graph.NodeCount, g = graph.GroupCount;
        var centers = new (double X, double Y)[n];
        var boxes = new TreeRect[n + g];
        bool[] hasBox = new bool[n + g];
        sbyte[]? side = null;
        bool acrossY = twoSided || Horizontal(direction);
        MeasureAbreast(acrossY);
        PlaceLoops(acrossY);
        if (!twoSided)
            PlaceOwn(direction);
        if (twoSided)
            side = LayoutTwoSided(centers, boxes);
        else
            LayoutDirectional(direction, centers, boxes);
        for (int i = 0; i < n; i++)
            hasBox[i] = true;

        WidenForLoops(boxes, acrossY, 1);
        var groups = new GroupState(this, centers, boxes, hasBox, acrossY, WidenModes(twoSided, direction, side));
        groups.Separate(twoSided, direction, side);
        groups.PopulateAll();
        WidenForLoops(boxes, acrossY, -1);

        // Routes.
        var routed = new RoutedEdge[graph.Edges.Length];
        var points = new List<(double X, double Y)>(graph.Edges.Length * 2);
        for (int e = 0; e < graph.Edges.Length; e++) {
            ref readonly TreeEdge edge = ref graph.Edges[e];
            int target = edge.Target;
            bool isTree = target < n && _forest.Via[target] == e;
            int start = points.Count;
            if (isTree) {
                TreeDirection treeDir = side is null ? direction : side[target] == -1 ? TreeDirection.RL : TreeDirection.LR;
                RouteTreeEdge(treeDir, boxes[edge.Source], boxes[edge.Target], graph.Routing, edge.Source < n ? _split[edge.Source] : 0, points, out TreeSide from, out TreeSide to);
                routed[e] = new RoutedEdge(start, points.Count - start, from, to, treeDir, IsTree: true, SelfLoop: false, Split: edge.Source < n ? _split[edge.Source] : 0);
            }
            else {
                bool loop = edge.Source == edge.Target;
                TreeSide from, to;
                if (loop)
                    from = to = RouteLoop(boxes[edge.Source], _loops![e], acrossY, points);
                else if (_own?[e] is not { } own || !RouteOwn(own, edge.Target == n + own.Group, boxes, hasBox, points, out from, out to))
                    RouteNonTreeEdge(boxes[edge.Source], boxes[edge.Target], points, out from, out to);
                routed[e] = new RoutedEdge(start, points.Count - start, from, to, default, IsTree: false, SelfLoop: loop, Own: _own?[e] is not null, Crowded: _own?[e]?.Many ?? false);
            }
        }

        var result = new TidyTreeResult {
            Labels = new (double, double)?[graph.Edges.Length],
            StartLabels = new (double, double)?[graph.Edges.Length],
            EndLabels = new (double, double)?[graph.Edges.Length],
            Direction = direction,
        };
        var labels = new LabelPlacer(graph, routed, points, boxes);
        labels.PlaceAll(result, SideBySide(routed, points, boxes));
        (result.GroupWork, result.LabelWork) = (groups.Work, labels.Work);

        // Bounds over boxes (nodes and groups with one), routes and labels.
        TreeRect all = new(double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity);
        for (int i = 0; i < n + g; i++) {
            if (hasBox[i])
                all.Merge(boxes[i]);
        }
        foreach ((double X, double Y) point in points)
            all.Merge(new TreeRect(point.X, point.Y, point.X, point.Y));
        for (int e = 0; e < graph.Edges.Length; e++) {
            ref readonly TreeEdge edge = ref graph.Edges[e];
            Include(ref all, result.Labels[e], edge.LabelWidth, edge.LabelHeight);
            Include(ref all, result.StartLabels[e], edge.StartWidth, edge.StartHeight);
            Include(ref all, result.EndLabels[e], edge.EndWidth, edge.EndHeight);
        }
        if (all.X0 > all.X1)
            all = default;
        double pad = graph.Padding;
        double dx = pad - all.X0, dy = pad - all.Y0;
        result.Width = all.X1 - all.X0 + (2 * pad);
        result.Height = all.Y1 - all.Y0 + (2 * pad);
        result.X = new double[n];
        result.Y = new double[n];
        for (int i = 0; i < n; i++) {
            result.X[i] = centers[i].X + dx;
            result.Y[i] = centers[i].Y + dy;
        }
        result.Points = new (double, double)[points.Count];
        for (int p = 0; p < points.Count; p++)
            result.Points[p] = (points[p].X + dx, points[p].Y + dy);
        result.RouteStart = new int[routed.Length];
        result.RouteCount = new int[routed.Length];
        for (int e = 0; e < routed.Length; e++) {
            result.RouteStart[e] = routed[e].Start;
            result.RouteCount[e] = routed[e].Count;
            Shift(ref result.Labels[e], dx, dy);
            Shift(ref result.StartLabels[e], dx, dy);
            Shift(ref result.EndLabels[e], dx, dy);
        }
        result.GroupBoxes = new TreeRect[g];
        result.TitlePoints = new (double, double)[g];
        for (int k = 0; k < g; k++) {
            TreeRect box = boxes[n + k].Offset(dx, dy);
            result.GroupBoxes[k] = box;
            result.TitlePoints[k] = TitlePoint(graph.Groups[k], box);
        }
        return result;

        static void Include(ref TreeRect all, (double X, double Y)? at, double width, double height) {
            if (at is { } p)
                all.Merge(new TreeRect(p.X - (width / 2), p.Y - (height / 2), p.X + (width / 2), p.Y + (height / 2)));
        }

        static void Shift(ref (double X, double Y)? at, double dx, double dy) {
            if (at is { } p)
                at = (p.X + dx, p.Y + dy);
        }
    }

    /// <summary>Where a group's title sits (groups.ts <c>groupTitlePoint</c>).</summary>
    internal static (double X, double Y) TitlePoint(in TreeGroup group, in TreeRect rect) {
        double drop = (group.TitleBottom ? group.PadBottom : group.PadTop) / 2;
        double inset = group.TitleAlign < 0 ? group.PadLeft : group.PadRight;
        double reach = ((rect.X1 - rect.X0) / 2) - inset - (group.TitleWidth / 2);
        return (((rect.X0 + rect.X1) / 2) + (group.TitleAlign * reach), group.TitleBottom ? rect.Y1 - drop : rect.Y0 + drop);
    }

    internal static bool Horizontal(TreeDirection direction) => direction is TreeDirection.LR or TreeDirection.RL;

    private static int Sign(TreeDirection direction) => direction is TreeDirection.BT or TreeDirection.RL ? -1 : 1;

    // ---- The forest (forest.ts) ----

    /// <summary>The spanning forest: each node's first incoming edge from another node, cycles cut at their earliest node.</summary>
    private sealed class Forest {
        internal readonly int[] Via, Parent, ChildStart, ChildCount, Children;
        internal readonly int[] Roots;

        internal Forest(TidyTreeGraph graph) {
            int count = graph.NodeCount;
            Via = new int[count];
            Parent = new int[count];
            Array.Fill(Via, -1);
            Array.Fill(Parent, -1);
            TreeEdge[] edges = graph.Edges;
            for (int e = 0; e < edges.Length; e++) {
                int source = edges[e].Source, target = edges[e].Target;
                if (source >= count || target >= count || source == target || Via[target] != -1)
                    continue;
                Parent[target] = source;
                Via[target] = e;
            }
            int[] mark = ArrayPool<int>.Shared.Rent(count);
            try {
                Array.Clear(mark, 0, count);
                for (int i = 0; i < count; i++) {
                    if (mark[i] == 0)
                        DetachCycle(i, mark, i + 1);
                }
            }
            finally {
                ArrayPool<int>.Shared.Return(mark);
            }
            ChildStart = new int[count];
            ChildCount = new int[count];
            Children = new int[count];
            int roots = 0;
            for (int i = 0; i < count; i++) {
                if (Via[i] == -1)
                    roots++;
                else
                    ChildCount[Parent[i]]++;
            }
            Roots = new int[roots];
            roots = 0;
            int at = 0;
            for (int i = 0; i < count; i++) {
                ChildStart[i] = at;
                at += ChildCount[i];
                ChildCount[i] = 0;
                if (Via[i] == -1)
                    Roots[roots++] = i;
            }
            // Children in edge order (childByEdge).
            int[] childByEdge = new int[edges.Length];
            Array.Fill(childByEdge, -1);
            for (int i = 0; i < count; i++) {
                if (Via[i] != -1)
                    childByEdge[Via[i]] = i;
            }
            foreach (int child in childByEdge) {
                if (child == -1)
                    continue;
                int parent = Parent[child];
                Children[ChildStart[parent] + ChildCount[parent]++] = child;
            }
        }

        internal ReadOnlySpan<int> Of(int node) => Children.AsSpan(ChildStart[node], ChildCount[node]);

        private void DetachCycle(int start, int[] mark, int generation) {
            int cursor = start;
            while (cursor != -1 && mark[cursor] == 0) {
                mark[cursor] = generation;
                cursor = Parent[cursor];
            }
            if (cursor == -1 || mark[cursor] != generation)
                return;
            int earliest = cursor;
            for (int member = Parent[cursor]; member != cursor; member = Parent[member])
                earliest = Math.Min(earliest, member);
            Parent[earliest] = -1;
            Via[earliest] = -1;
        }
    }

    // ---- The contour algorithm (algorithm.ts) ----

    private struct TidyNode {
        internal int Index;
        internal double Width, Height, Y;
        internal int ChildStart, ChildCount;
        internal double X, Preliminary, Modifier, Shift, Change, ModSumLeft, ModSumRight, Acc;
        internal int LeftThread, RightThread, ExtremeLeft, ExtremeRight;
        internal readonly double Bottom => Y + Height;
    }

    /// <summary>The (lowY, index) list of separate's sibling bounds, reused by every parent.</summary>
    private struct BoundList {
        internal double[] LowY;
        internal int[] Index, Next;
        internal int Count;
        internal BoundList(int capacity) {
            (LowY, Index, Next, Count) = (new double[capacity], new int[capacity], new int[capacity], 0);
        }

        internal int Push(double minY, int index, int head) {
            int cur = head;
            while (cur != -1 && minY >= LowY[cur])
                cur = Next[cur];
            if (Count == LowY.Length) {
                Array.Resize(ref LowY, Count * 2);
                Array.Resize(ref Index, Count * 2);
                Array.Resize(ref Next, Count * 2);
            }
            LowY[Count] = minY;
            Index[Count] = index;
            Next[Count] = cur;
            return Count++;
        }
    }

    private int NewNode(int index, double width, double height, double y, ReadOnlySpan<int> children) {
        if (_poolCount == _pool.Length)
            Array.Resize(ref _pool, _pool.Length * 2);
        if (_kidCount + children.Length > _kids.Length)
            Array.Resize(ref _kids, Math.Max(_kids.Length * 2, _kidCount + children.Length));
        children.CopyTo(_kids.AsSpan(_kidCount));
        _pool[_poolCount] = new TidyNode {
            Index = index,
            Width = width,
            Height = height,
            Y = y,
            ChildStart = _kidCount,
            ChildCount = children.Length,
            LeftThread = -1,
            RightThread = -1,
            ExtremeLeft = -1,
            ExtremeRight = -1,
        };
        _kidCount += children.Length;
        return _poolCount++;
    }

    private int Child(in TidyNode node, int i) => _kids[node.ChildStart + i];

    private int NextLeft(int v) => _pool[v].ChildCount == 0 ? _pool[v].LeftThread : Child(_pool[v], 0);

    private int NextRight(int v) => _pool[v].ChildCount == 0 ? _pool[v].RightThread : Child(_pool[v], _pool[v].ChildCount - 1);

    private void SetExtremes(int v) {
        ref TidyNode node = ref _pool[v];
        if (node.ChildCount == 0) {
            node.ExtremeLeft = node.ExtremeRight = v;
            node.ModSumLeft = node.ModSumRight = 0;
            return;
        }
        ref TidyNode first = ref _pool[Child(node, 0)];
        ref TidyNode last = ref _pool[Child(node, node.ChildCount - 1)];
        node.ExtremeLeft = first.ExtremeLeft;
        node.ModSumLeft = first.ModSumLeft;
        node.ExtremeRight = last.ExtremeRight;
        node.ModSumRight = last.ModSumRight;
    }

    private void MoveSubtree(int parent, int i, int sibling, double distance) {
        ref TidyNode child = ref _pool[Child(_pool[parent], i)];
        child.Modifier += distance;
        child.ModSumLeft += distance;
        child.ModSumRight += distance;
        if (sibling == i - 1)
            return;
        double step = distance / (i - sibling);
        _pool[Child(_pool[parent], sibling + 1)].Shift += step;
        child.Shift -= step;
        child.Change -= distance - step;
    }

    private void Separate(int parent, int i, int head) {
        int bound = head;
        int sr = Child(_pool[parent], i - 1), cl = Child(_pool[parent], i);
        double modSumSr = _pool[sr].Modifier, modSumCl = _pool[cl].Modifier;
        while (sr != -1 && cl != -1) {
            double srBottom = _pool[sr].Bottom;
            while (_bounds.Next[bound] != -1 && srBottom > _bounds.LowY[bound])
                bound = _bounds.Next[bound];
            double distance = modSumSr + _pool[sr].Preliminary + _pool[sr].Width - (modSumCl + _pool[cl].Preliminary);
            if (distance > 0) {
                modSumCl += distance;
                MoveSubtree(parent, i, _bounds.Index[bound], distance);
            }
            double sy = _pool[sr].Bottom, cy = _pool[cl].Bottom;
            if (sy <= cy) {
                sr = NextRight(sr);
                if (sr != -1)
                    modSumSr += _pool[sr].Modifier;
            }
            if (sy >= cy) {
                cl = NextLeft(cl);
                if (cl != -1)
                    modSumCl += _pool[cl].Modifier;
            }
        }
        if (sr == -1 && cl != -1) {
            // setLeftThread
            int first = Child(_pool[parent], 0), cur = Child(_pool[parent], i);
            ref TidyNode li = ref _pool[_pool[first].ExtremeLeft];
            li.LeftThread = cl;
            double diff = modSumCl - _pool[cl].Modifier - _pool[first].ModSumLeft;
            li.Modifier += diff;
            li.Preliminary -= diff;
            _pool[first].ExtremeLeft = _pool[cur].ExtremeLeft;
            _pool[first].ModSumLeft = _pool[cur].ModSumLeft;
        }
        else if (sr != -1 && cl == -1) {
            // setRightThread
            int prev = Child(_pool[parent], i - 1), cur = Child(_pool[parent], i);
            ref TidyNode ri = ref _pool[_pool[cur].ExtremeRight];
            ri.RightThread = sr;
            double diff = modSumSr - _pool[sr].Modifier - _pool[cur].ModSumRight;
            ri.Modifier += diff;
            ri.Preliminary -= diff;
            _pool[cur].ExtremeRight = _pool[prev].ExtremeRight;
            _pool[cur].ModSumRight = _pool[prev].ModSumRight;
        }
    }

    /// <summary>
    /// Lays out the tidy nodes <paramref name="start"/> up to the root at <c>_poolCount - 1</c>, which were made children
    /// first: the first walk runs in that order, the second from the root down.
    /// </summary>
    private void LayoutContour(int start) {
        int end = _poolCount;
        for (int v = start; v < end; v++) {
            int count = _pool[v].ChildCount;
            if (count == 0) {
                SetExtremes(v);
                continue;
            }
            _bounds.Count = 0;
            int bound = _bounds.Push(_pool[_pool[Child(_pool[v], 0)].ExtremeLeft].Bottom, 0, -1);
            for (int i = 1; i < count; i++) {
                double minY = _pool[_pool[Child(_pool[v], i)].ExtremeRight].Bottom;
                Separate(v, i, bound);
                bound = _bounds.Push(minY, i, bound);
            }
            ref TidyNode node = ref _pool[v];
            ref TidyNode first = ref _pool[Child(node, 0)];
            ref TidyNode last = ref _pool[Child(node, count - 1)];
            node.Preliminary = ((first.Preliminary + first.Modifier + last.Preliminary + last.Modifier + last.Width) / 2) - (node.Width / 2);
            SetExtremes(v);
        }
        _pool[end - 1].Acc = 0;
        for (int v = end - 1; v >= start; v--) {
            ref TidyNode node = ref _pool[v];
            double next = node.Acc + node.Modifier;
            node.X = node.Preliminary + next;
            double d = 0, modSumDelta = 0;
            for (int i = 0; i < node.ChildCount; i++) {
                ref TidyNode child = ref _pool[Child(node, i)];
                d += child.Shift;
                modSumDelta += d + child.Change;
                child.Modifier += modSumDelta;
                child.Acc = next;
            }
        }
    }

    /// <summary>
    /// Moves links between the same two boxes apart where they lie on one straight line and one has a label
    /// (<see cref="LinkLabels.Separate"/>): a tree edge and a link back, which Mermaid 13 draws over each other. The moved links'
    /// label places, by edge, or null when none moved.
    /// </summary>
    private Vector2?[]? SideBySide(RoutedEdge[] routed, List<(double X, double Y)> points, TreeRect[] boxes) {
        TreeEdge[] edges = _graph.Edges;
        // Only an edge outside the tree that joins a node and its parent: two such edges between other nodes slant, or run alone.
        if (_abreast is null)
            return null;
        var routes = new List<List<Vector2>>(edges.Length);
        List<Vector2> none = [];
        var ends = new (int From, int To)[edges.Length];
        var sizes = new Vector2[edges.Length];
        for (int e = 0; e < edges.Length; e++) {
            ends[e] = (edges[e].Source, edges[e].Target);
            if (!Abreast(ends[e].From, ends[e].To) && !Abreast(ends[e].To, ends[e].From)) {
                routes.Add(none);
                continue;
            }
            var route = new List<Vector2>(routed[e].Count);
            for (int p = 0; p < routed[e].Count; p++)
                route.Add(new((float)points[routed[e].Start + p].X, (float)points[routed[e].Start + p].Y));
            routes.Add(route);
            sizes[e] = edges[e].HasLabel ? new((float)edges[e].LabelWidth, (float)edges[e].LabelHeight) : Vector2.Zero;
        }
        var rects = new (Vector2 Min, Vector2 Max)[boxes.Length];
        for (int i = 0; i < _graph.NodeCount; i++)
            rects[i] = (new((float)boxes[i].X0, (float)boxes[i].Y0), new((float)boxes[i].X1, (float)boxes[i].Y1));
        var places = new Vector2?[edges.Length];
        LinkLabels.Separate(routes, ends, sizes, rects, places);
        for (int e = 0; e < edges.Length; e++) {
            if (places[e] is null)
                continue;
            // As many points as before: the ends, and the turns of a straight tree edge between them.
            for (int p = 0; p < routed[e].Count; p++) {
                Vector2 at = p == 0 ? routes[e][0] : p == routed[e].Count - 1 ? routes[e][^1] : (routes[e][0] + routes[e][^1]) / 2;
                points[routed[e].Start + p] = (at.X, at.Y);
            }
        }
        return places;

        bool Abreast(int parent, int child) {
            return child < _graph.NodeCount && _abreast[child] > 0 && _forest.Parent[child] == parent;
        }
    }

    // ---- Subtrees (engine.ts) ----

    private double ParentDepthGap(TreeDirection direction, int parent, ReadOnlySpan<int> children) {
        bool horizontal = Horizontal(direction);
        double gap = _graph.RankSpacing;
        // A trunk that passes a labelled link's child on its way to others splits near the parent, and the labels go below the split.
        double split = 0;
        if (children.Length > 2 && _graph.Routing == TreeRouting.Stepped) {
            bool labelled = false;
            for (int i = 0; i < children.Length; i++) {
                int e = _forest.Via[children[i]];
                if (e < 0)
                    continue;
                // The trunk goes past every child but the first and the last, whose labels sit on its ends.
                labelled |= _graph.Edges[e].HasLabel && i > 0 && i < children.Length - 1;
                split = Math.Max(split, _graph.Edges[e].Stem);
            }
            _split[parent] = split = labelled ? Math.Max(split, _split[parent]) : 0;
        }
        foreach (int child in children) {
            int e = _forest.Via[child];
            if (e >= 0 && split > 0)
                gap = Math.Max(gap, LabelPlacer.OwnDepth(_graph.Edges[e], horizontal, _graph.HeadRoom, split));
            else if (e >= 0)
                gap = Math.Max(gap, LabelPlacer.LabelDepth(_graph.Edges[e], horizontal, _graph.HeadRoom, _graph.Routing == TreeRouting.Stepped));
            if (_graph.GroupCount > 0)
                gap = Math.Max(gap, _hierarchy.BoundaryDepthGap(_graph, parent, child, direction, _graph.NodeSpacing));
        }
        return gap;
    }

    /// <summary>The child's tidy node, or a virtual one over it that holds its edge's label (wrapChildWithLabel).</summary>
    private int WrapChild(TreeDirection direction, int child, int childNode, double labelY, double gap, out bool wrapped) {
        wrapped = false;
        int e = _forest.Via[child];
        if (e < 0)
            return childNode;
        bool horizontal = Horizontal(direction);
        double breadth = Math.Max(LabelPlacer.LabelBreadth(_graph.Edges[e], horizontal), _abreast is null ? 0 : _abreast[child]);
        if (breadth <= 0)
            return childNode;
        double childBreadth = Breadth(child, horizontal);
        wrapped = true;
        return NewNode(Virtual, Math.Max(breadth, childBreadth) + _graph.NodeSpacing, gap, labelY, [childNode]);
    }

    /// <summary>Builds the tidy nodes of the tree under <paramref name="root"/>, children first, and returns the root's.</summary>
    private int BuildSubtree(TreeDirection direction, int root, double startY) {
        bool horizontal = Horizontal(direction);
        int[] order = _order, stack = _stack, children = _scratch;
        double[] orderY = _orderY, stackY = _stackY;
        // Pre-order, with each node's y and the gap below it.
        int count = 0, top = 1;
        stack[0] = root;
        stackY[0] = startY;
        while (top > 0) {
            top--;
            int index = stack[top];
            double y = stackY[top];
            double depth = horizontal ? _graph.Width[index] : _graph.Height[index];
            ReadOnlySpan<int> kids = _forest.Of(index);
            double gap = ParentDepthGap(direction, index, kids);
            order[count] = index;
            orderY[count * 2] = y;
            orderY[(count * 2) + 1] = gap;
            count++;
            double childY = y + depth + gap;
            for (int i = kids.Length - 1; i >= 0; i--) {
                stack[top] = kids[i];
                stackY[top] = childY;
                top++;
            }
        }
        for (int k = count - 1; k >= 0; k--) {
            int index = order[k];
            double y = orderY[k * 2], gap = orderY[(k * 2) + 1];
            double breadth = Breadth(index, horizontal);
            double depth = horizontal ? _graph.Width[index] : _graph.Height[index];
            ReadOnlySpan<int> kids = _forest.Of(index);
            bool hasVirtual = false;
            for (int i = 0; i < kids.Length; i++) {
                children[i] = WrapChild(direction, kids[i], _tidyOf[kids[i]], y + depth, gap, out bool wrapped);
                hasVirtual |= wrapped;
            }
            _tidyOf[index] = NewNode(index, breadth + _graph.NodeSpacing, hasVirtual ? depth : depth + gap, y, children.AsSpan(0, kids.Length));
        }
        return _tidyOf[root];
    }

    /// <summary>The unpadded breadth extent of the tidy nodes from <paramref name="start"/> (subtreeBreadthSpan).</summary>
    private (double Min, double Max) BreadthSpan(int start) {
        double half = _graph.NodeSpacing / 2;
        double min = double.PositiveInfinity, max = double.NegativeInfinity;
        for (int v = start; v < _poolCount; v++) {
            min = Math.Min(min, _pool[v].X + half);
            max = Math.Max(max, _pool[v].X + _pool[v].Width - half);
        }
        return (min, max);
    }

    private void Reset() => _poolCount = _kidCount = 0;

    private void LayoutDirectional(TreeDirection direction, (double X, double Y)[] centers, TreeRect[] boxes) {
        bool horizontal = Horizontal(direction);
        int sign = Sign(direction);
        double cursor = 0;
        for (int t = 0; t < _forest.Roots.Length; t++) {
            Reset();
            BuildSubtree(direction, _forest.Roots[t], 0);
            LayoutContour(0);
            (double minB, double maxB) = BreadthSpan(0);
            double shiftB = t == 0 ? 0 : cursor - minB;
            for (int v = 0; v < _poolCount; v++) {
                ref TidyNode tidy = ref _pool[v];
                if (tidy.Index < 0)
                    continue;
                int i = tidy.Index;
                double width = _graph.Width[i], height = _graph.Height[i];
                double across = tidy.X + shiftB + (tidy.Width / 2), along = tidy.Y + ((horizontal ? width : height) / 2);
                (double x, double y) = horizontal ? (sign * along, across) : (across, sign * along);
                centers[i] = (x, y);
                boxes[i] = new TreeRect(x - (width / 2), y - (height / 2), x + (width / 2), y + (height / 2));
            }
            cursor = maxB + shiftB + _graph.NodeSpacing;
        }
    }

    private sbyte[] LayoutTwoSided((double X, double Y)[] centers, TreeRect[] boxes) {
        int n = _graph.NodeCount;
        sbyte[] side = new sbyte[n];
        var placed = new List<(int Index, double X, double Y)>();
        double cursor = 0;
        for (int t = 0; t < _forest.Roots.Length; t++) {
            int root = _forest.Roots[t];
            ReadOnlySpan<int> kids = _forest.Of(root);
            // D283: a contiguous, height-balanced cut; the first branches go right.
            int cut = kids.Length;
            if (kids.Length > 1) {
                double[] heights = new double[kids.Length];
                double total = 0;
                for (int k = 0; k < kids.Length; k++) {
                    Reset();
                    BuildSubtree(TreeDirection.LR, kids[k], 0);
                    LayoutContour(0);
                    (double min, double max) = BreadthSpan(0);
                    heights[k] = max - min;
                    total += heights[k];
                }
                double best = double.PositiveInfinity, right = 0;
                cut = 1;
                for (int k = 1; k < kids.Length; k++) {
                    right += heights[k - 1];
                    double diff = Math.Abs((2 * right) - total + (((2 * k) - kids.Length) * _graph.NodeSpacing));
                    if (diff < best) {
                        best = diff;
                        cut = k;
                    }
                }
            }
            placed.Clear();
            placed.Add((root, 0, 0));
            PlaceHalf(root, kids[..cut], 1, placed, side);
            PlaceHalf(root, kids[cut..], -1, placed, side);
            double minY = double.PositiveInfinity, maxY = double.NegativeInfinity;
            foreach ((int index, _, double y) in placed) {
                double hh = _graph.Height[index] / 2;
                minY = Math.Min(minY, y - hh);
                maxY = Math.Max(maxY, y + hh);
            }
            double shiftY = t == 0 ? 0 : cursor - minY;
            foreach ((int index, double x, double y0) in placed) {
                double y = y0 + shiftY, hw = _graph.Width[index] / 2, hh = _graph.Height[index] / 2;
                centers[index] = (x, y);
                boxes[index] = new TreeRect(x - hw, y - hh, x + hw, y + hh);
            }
            cursor = maxY + shiftY + _graph.NodeSpacing;
        }
        return side;
    }

    private void PlaceHalf(int root, ReadOnlySpan<int> kids, int sign, List<(int Index, double X, double Y)> placed, sbyte[] side) {
        if (kids.IsEmpty)
            return;
        TreeDirection direction = sign == 1 ? TreeDirection.LR : TreeDirection.RL;
        double rootWidth = _graph.Width[root], rootHeight = _graph.Height[root];
        double rootGap = ParentDepthGap(direction, root, kids);
        double startY = rootWidth + rootGap;
        Reset();
        int[] roots = new int[kids.Length];
        bool hasVirtual = false;
        for (int k = 0; k < kids.Length; k++) {
            int sub = BuildSubtree(direction, kids[k], startY);
            roots[k] = WrapChild(direction, kids[k], sub, rootWidth, rootGap, out bool wrapped);
            hasVirtual |= wrapped;
        }
        int sideRoot = NewNode(root, rootHeight + _graph.NodeSpacing, hasVirtual ? rootWidth : rootWidth + rootGap, 0, roots);
        LayoutContour(0);
        double rootCenter = _pool[sideRoot].X + (_pool[sideRoot].Width / 2);
        for (int v = 0; v < sideRoot; v++) {
            ref TidyNode tidy = ref _pool[v];
            if (tidy.Index < 0)
                continue;
            side[tidy.Index] = (sbyte)sign;
            placed.Add((tidy.Index, sign * (tidy.Y + (_graph.Width[tidy.Index] / 2) - (rootWidth / 2)), tidy.X + (tidy.Width / 2) - rootCenter));
        }
    }
}
