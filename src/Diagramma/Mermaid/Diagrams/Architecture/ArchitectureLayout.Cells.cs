using System.Numerics;
using static Diagramma.Layout.Cells.GraphLayout;

namespace Diagramma.Mermaid.Diagrams.Architecture;

internal static partial class ArchitectureLayout {
    /// <summary>What is left between two rows or columns that no caption needs more of (core/src/layout/compass/metrics.ts <c>gap</c>).</summary>
    private const float CellGap = 60;

    /// <summary>
    /// Mermaid 13's compass places and sizes (core/src/layout/compass/compass.ts <c>Pixels</c>, metrics.ts): one grid for the whole
    /// drawing (<see cref="CompassPlacer"/>), a column as wide as its widest service and a row as tall as its icons and labels need,
    /// 60 px between them or the room an edge's label takes there, and round every group its padding, more on top for its title.
    /// A group whose ends are spread along a side is widened for them. The boxes are left in the drawing, from (0, 0).
    /// </summary>
    private static void Arrange(PixelChart chart, Unit root, List<Node> nodes, List<Edge> edges, Unit[] units, List<(bool Row, List<int> Nodes)> aligned, Dictionary<int, PixelText>? richLabels, EdgePlacement[] routes) {
        const float EmptyWidth = 80, EmptyHeight = 40;
        foreach (Unit unit in units)
            Measure(chart, unit, nodes, edges, richLabels, routes);
        CompassPlacer grid = Grid(nodes, edges, aligned, out List<int> items, out int leaves);
        var order = new List<Unit>(items.Count);
        for (int i = 0; i < items.Count; i++) {
            Unit unit = units[items[i]];
            order.Add(unit);
            (unit.Column, unit.Row) = grid.Cell(i);
            (unit.LastColumn, unit.LastRow) = i < leaves ? (unit.Column, unit.Row) : (unit.Column + grid.Columns(i - leaves) - 1, unit.Row + grid.Rows(i - leaves) - 1);
        }

        // The grid lines in use: a row or column nothing stands in takes no room.
        int[] columns = Lines(order, leaves, false), rows = Lines(order, leaves, true);
        foreach (Unit unit in order) {
            (unit.LastColumn, unit.LastRow) = (Array.BinarySearch(columns, unit.LastColumn), Array.BinarySearch(rows, unit.LastRow));
            (unit.Column, unit.Row) = (Array.BinarySearch(columns, unit.Column), Array.BinarySearch(rows, unit.Row));
        }
        // By column its width, the gap after it, the insets of the groups that start and end at it, and where it starts; by row
        // its height, with the part over the middle of the icons, and the same.
        float[] widths = new float[columns.Length], gapsX = new float[columns.Length], before = new float[columns.Length], after = new float[columns.Length], lefts = new float[columns.Length];
        float[] above = new float[rows.Length], heights = new float[rows.Length], gapsY = new float[rows.Length], over = new float[rows.Length], under = new float[rows.Length], tops = new float[rows.Length];
        gapsX.AsSpan().Fill(CellGap);
        gapsY.AsSpan().Fill(CellGap);
        for (int i = 0; i < leaves; i++) {
            Vector2 cell = CellSize(order[i]);
            widths[order[i].Column] = MathF.Max(widths[order[i].Column], cell.X);
            above[order[i].Row] = MathF.Max(above[order[i].Row], Middle(order[i], cell.Y));
        }
        for (int i = 0; i < leaves; i++) {
            float cell = CellSize(order[i]).Y;
            heights[order[i].Row] = MathF.Max(heights[order[i].Row], above[order[i].Row] + cell - Middle(order[i], cell));
        }
        for (int i = leaves; i < order.Count; i++) {
            if (order[i].Children.Count > 0)
                continue;
            widths[order[i].Column] = MathF.Max(widths[order[i].Column], EmptyWidth);
            heights[order[i].Row] = MathF.Max(heights[order[i].Row], EmptyHeight);
        }
        LabelGaps();
        // Widening a group for its ends moves what is in it, so what they need is asked again of the wider drawing.
        for (int pass = 0; pass < 3; pass++) {
            Inset();
            Position();
            if (!Widen())
                break;
        }

        // A junction takes an icon's square, though it is drawn as a point.
        Vector2 CellSize(Unit unit) {
            return nodes[unit.Node].Shape == ShapeKind.InitialState ? Vector2.Max(new(unit.IconSize), unit.Size) : unit.Size;
        }

        float Middle(Unit unit, float height) {
            return nodes[unit.Node].Shape == ShapeKind.InitialState ? height / 2 : unit.BodySize.Y / 2;
        }

        // An edge's label widens the gap its edge crosses, or its column when it runs up or down in one. That of a straight level line
        // widens nothing: it is wrapped to the line and hangs under it (diagram-architecture layout/layout.ts laidOut). With other captions
        // at the same side, wrapped lines would lie on the next edge, so there it does widen the gap.
        void LabelGaps() {
            HashSet<(int, char)>? ends = null, shared = null;
            for (int i = 0; i < edges.Count; i++) {
                if (routes[i].Text is not { Size.X: > CellGap } || !StraightAcross(edges[i]))
                    continue;
                ends ??= [];
                foreach ((int, char) end in (ReadOnlySpan<(int, char)>)[(End(edges[i].From, edges[i].FromGroup).Node, edges[i].FromPort), (End(edges[i].To, edges[i].ToGroup).Node, edges[i].ToPort)]) {
                    if (!ends.Add(end))
                        (shared ??= []).Add(end);
                }
            }
            for (int i = 0; i < edges.Count; i++) {
                if (routes[i].Text is not { Size: { X: > 0 } size })
                    continue;
                Unit a = End(edges[i].From, edges[i].FromGroup), b = End(edges[i].To, edges[i].ToGroup);
                if (StraightAcross(edges[i]) && (shared is null || !(shared.Contains((a.Node, edges[i].FromPort)) || shared.Contains((b.Node, edges[i].ToPort)))))
                    continue;
                float wide = MathF.Ceiling(size.X) + 28, tall = MathF.Ceiling(size.Y) + 24;
                int column = a.LastColumn < b.Column ? a.LastColumn : b.LastColumn < a.Column ? b.LastColumn : -1;
                if (column >= 0) {
                    gapsX[column] = MathF.Max(gapsX[column], wide);
                    continue;
                }
                if (a.Children.Count == 0 && b.Children.Count == 0)
                    widths[a.Column] = MathF.Max(widths[a.Column], (2 * MathF.Ceiling(size.X / 2)) + 8);
                int row = a.LastRow < b.Row ? a.LastRow : b.LastRow < a.Row ? b.LastRow : -1;
                if (row >= 0)
                    gapsY[row] = MathF.Max(gapsY[row], tall);
            }
        }

        Unit End(int node, bool group) {
            return units[group && nodes[node].Parent >= 0 ? nodes[node].Parent : node];
        }

        // Between a right side and a left one after it, at one height: services and junctions of one row have the middles of their icons
        // in line, and the end on a group's side is in line with the other. Which row a service is in does not depend on any label.
        bool StraightAcross(Edge edge) {
            if ((edge.FromPort, edge.ToPort) is not (('R', 'L') or ('L', 'R')))
                return false;
            Unit from = End(edge.From, edge.FromGroup), to = End(edge.To, edge.ToGroup);
            if (edge.FromPort == 'R' ? from.LastColumn >= to.Column : to.LastColumn >= from.Column)
                return false;
            return (from.Row >= to.Row && from.LastRow <= to.LastRow) || (to.Row >= from.Row && to.LastRow <= from.LastRow && to.Children.Count == 0);
        }

        // The room round each group, kept on the rows and columns at its edges. A group that shares an edge with one inside it
        // stands that much further out; every group comes after the one it is in, so backwards each is settled before its own.
        void Inset() {
            foreach (float[] line in (ReadOnlySpan<float[]>)[before, after, over, under])
                line.AsSpan().Clear();
            for (int i = leaves; i < order.Count; i++)
                (order[i].Min, order[i].Size) = (default, default);
            for (int i = order.Count - 1; i >= leaves; i--) {
                Unit unit = order[i];
                float pad = unit.Padding ?? 40;
                Vector2 title = TitleSize(unit), low = unit.Min + new Vector2(pad) + (unit.Extra / 2), high = unit.Size + new Vector2(pad) + (unit.Extra / 2);
                if (title.Y > 0) {
                    float band = MathF.Max(pad, title.Y + 12), clearance = 0;
                    foreach (Unit child in unit.Children) {
                        if (child.Row == unit.Row && nodes[child.Node].Shape != ShapeKind.InitialState)
                            clearance = MathF.Max(clearance, UpperPortClearance(child.Node, nodes, edges, routes));
                    }

                    if (clearance > 0)
                        band = MathF.Max(band, unit.TitleOffset.Y + title.Y + (clearance * 1.5f) + 2);
                    low.Y += band - pad;
                }
                if (title.X > 0) {
                    float inner = low.X + high.X;
                    for (int c = unit.Column; c <= unit.LastColumn; c++)
                        inner += widths[c] + (c < unit.LastColumn ? after[c] + gapsX[c] + before[c + 1] : 0);
                    if (title.X + 20 > inner)
                        high.X += MathF.Ceiling(title.X + 20 - inner);
                }
                // Until it has its place, a group's box holds its insets.
                (unit.Min, unit.Size) = (low, high);
                before[unit.Column] = MathF.Max(before[unit.Column], low.X);
                after[unit.LastColumn] = MathF.Max(after[unit.LastColumn], high.X);
                over[unit.Row] = MathF.Max(over[unit.Row], low.Y);
                under[unit.LastRow] = MathF.Max(under[unit.LastRow], high.Y);
                if (nodes[unit.Node].Parent < 0)
                    continue;
                Unit parent = units[nodes[unit.Node].Parent];
                parent.Min = Vector2.Max(parent.Min, new(parent.Column == unit.Column ? low.X : 0, parent.Row == unit.Row ? low.Y : 0));
                parent.Size = Vector2.Max(parent.Size, new(parent.LastColumn == unit.LastColumn ? high.X : 0, parent.LastRow == unit.LastRow ? high.Y : 0));
            }
        }

        void Position() {
            root.Min = default;
            root.Size = new(Run(lefts, widths, gapsX, before, after), Run(tops, heights, gapsY, over, under));
            for (int i = 0; i < order.Count; i++) {
                Unit unit = order[i];
                if (i < leaves) {
                    float middle = nodes[unit.Node].Shape == ShapeKind.InitialState ? unit.Size.Y / 2 : unit.BodySize.Y / 2;
                    unit.Min = new(lefts[unit.Column] + ((widths[unit.Column] - unit.Size.X) / 2), tops[unit.Row] + above[unit.Row] - middle);
                    continue;
                }
                Vector2 low = new Vector2(lefts[unit.Column], tops[unit.Row]) - unit.Min;
                Vector2 high = new Vector2(lefts[unit.LastColumn] + widths[unit.LastColumn], tops[unit.LastRow] + heights[unit.LastRow]) + unit.Size;
                (unit.Min, unit.Size) = (low, high - low);
            }

            static float Run(float[] starts, float[] sizes, float[] gaps, float[] before, float[] after) {
                float at = 0;
                for (int i = 0; i < starts.Length; i++) {
                    starts[i] = at + before[i];
                    at = starts[i] + sizes[i] + after[i] + (i + 1 < starts.Length ? gaps[i] : 0);
                }
                return at;
            }
        }

        // The room the ends on a group's sides need, about the middle of the member each belongs to.
        bool Widen() {
            bool widened = false;
            for (int i = leaves; i < order.Count; i++) {
                Unit unit = order[i];
                Vector2 required = PortReserve(unit.Node, nodes, edges, routes), bias = default;
                if (required == Vector2.Zero)
                    continue;
                foreach (Edge edge in edges) {
                    bias = Vector2.Max(bias, Bias(unit, edge.From, edge.FromPort, edge.FromGroup));
                    bias = Vector2.Max(bias, Bias(unit, edge.To, edge.ToPort, edge.ToGroup));
                }
                var grow = Vector2.Max(Vector2.Zero, required + bias - unit.Size);
                if (grow.X < 0.5f && grow.Y < 0.5f)
                    continue;
                unit.Extra += grow;
                widened = true;
            }
            return widened;
        }

        Vector2 Bias(Unit unit, int node, char port, bool group) {
            if (!group || nodes[node].Parent != unit.Node)
                return default;
            Unit child = units[node];
            float middle = nodes[node].Shape is ShapeKind.Cluster or ShapeKind.InitialState ? child.Size.Y / 2 : child.BodySize.Y / 2;
            return port is 'L' or 'R' ? new(0, MathF.Abs(((child.Min.Y + middle - unit.Min.Y) * 2) - unit.Size.Y)) : new(MathF.Abs(((child.Center.X - unit.Min.X) * 2) - unit.Size.X), 0);
        }
    }

    /// <summary>
    /// Mermaid 13's one grid for the whole drawing, which its SVG and its text share. <paramref name="order"/> holds the node of each of
    /// its items: the services in the order written and the junctions, <paramref name="leaves"/> of them, then every group after the one it is in.
    /// </summary>
    private static CompassPlacer Grid(List<Node> nodes, List<Edge> edges, List<(bool Row, List<int> Nodes)> aligned, out List<int> order, out int leaves) {
        int[] item = new int[nodes.Count];
        item.AsSpan().Fill(-1);
        List<int> items = order = new List<int>(nodes.Count);
        for (int i = 0; i < nodes.Count; i++) {
            if (nodes[i].Shape is not (ShapeKind.Cluster or ShapeKind.InitialState))
                Add(i);
        }

        for (int i = 0; i < nodes.Count; i++) {
            if (nodes[i].Shape == ShapeKind.InitialState)
                Add(i);
        }

        leaves = items.Count;
        for (int i = 0; i < nodes.Count; i++) {
            if (nodes[i].Shape == ShapeKind.Cluster)
                AddGroup(i);
        }

        int[] parents = new int[items.Count];
        for (int i = 0; i < parents.Length; i++)
            parents[i] = nodes[items[i]].Parent is >= 0 and var parent ? item[parent] - leaves : -1;
        var links = new (int, int, int, int)[edges.Count];
        for (int i = 0; i < links.Length; i++)
            links[i] = (item[edges[i].From], item[edges[i].To], Side(edges[i].FromPort), Side(edges[i].ToPort));
        var placer = new CompassPlacer(parents.AsSpan(0, leaves), parents.AsSpan(leaves), links.Length);
        foreach ((bool inRow, List<int> line) in aligned) {
            for (int i = 1; i < line.Count; i++)
                placer.Align(item[line[i - 1]], item[line[i]], inRow);
        }

        placer.Place(links);
        return placer;

        void Add(int node) {
            item[node] = items.Count;
            items.Add(node);
        }

        void AddGroup(int node) {
            if (item[node] >= 0)
                return;
            if (nodes[node].Parent >= 0)
                AddGroup(nodes[node].Parent);
            Add(node);
        }

        static int Side(char port) {
            return port switch { 'L' => CompassPlacer.Left, 'R' => CompassPlacer.Right, 'T' => CompassPlacer.Top, _ => CompassPlacer.Bottom };
        }
    }

    /// <summary>The rows or columns that hold a service, a junction or an empty group, in order.</summary>
    private static int[] Lines(List<Unit> order, int leaves, bool rows) {
        int[] lines = new int[order.Count];
        int count = 0, distinct = 0;
        for (int i = 0; i < order.Count; i++) {
            if (i < leaves || order[i].Children.Count == 0)
                lines[count++] = rows ? order[i].Row : order[i].Column;
        }

        lines.AsSpan(0, count).Sort();
        for (int i = 0; i < count; i++) {
            if (distinct == 0 || lines[distinct - 1] != lines[i])
                lines[distinct++] = lines[i];
        }

        return lines[..distinct];
    }

    /// <summary>A service's size with its label, a junction's with the loops round it, and the text of a group's title.</summary>
    private static void Measure(PixelChart chart, Unit unit, List<Node> nodes, List<Edge> edges, Dictionary<int, PixelText>? richLabels, EdgePlacement[] routes) {
        Node node = nodes[unit.Node];
        unit.Text = LabelText(chart, unit, node, NodeLabelWidth(node.Shape == ShapeKind.Cluster, unit.IconSize), richLabels);
        if (node.Shape == ShapeKind.Cluster)
            return;
        if (node.Shape == ShapeKind.InitialState) {
            unit.Size = new(8);
            for (int index = 0; index < edges.Count; index++) {
                if (edges[index].From != unit.Node || edges[index].To != unit.Node)
                    continue;
                Vector2 caption = routes[index].Text?.Size ?? default;
                unit.Size = Vector2.Max(unit.Size, new Vector2((JunctionRadius(index, edges, routes) * 2) + 8) + caption);
            }
            return;
        }
        unit.BodySize = Vector2.Max(new(unit.IconSize), PortReserve(unit.Node, nodes, edges, routes));
        if (unit.Framed) {
            unit.BodySize = Vector2.Max(unit.BodySize, new(MathF.Max(unit.IconSize, unit.Text?.Size.X ?? 0) + 12, unit.IconSize + unit.CaptionHeight + 12));
            unit.Size = unit.BodySize;
        }
        else {
            unit.Size = new(MathF.Max(unit.BodySize.X, unit.Text?.Size.X ?? 0), unit.BodySize.Y + unit.CaptionHeight);
        }
    }

    /// <summary>
    /// Puts each group's title at its left, or after the lines that come through there where there is room (compass.ts
    /// <c>groupBox</c>); whether every title then stands clear of the lines and their labels.
    /// </summary>
    private static bool PlaceTitles(Unit[] units, List<Node> nodes, EdgePlacement[] routes) {
        bool clear = true;
        List<(float Low, float High)>? crossings = null;
        foreach (Unit unit in units) {
            if (nodes[unit.Node].Shape != ShapeKind.Cluster || TitleSize(unit) is not { X: > 0 } size)
                continue;
            unit.TitleCrossed = false;
            crossings ??= [];
            crossings.Clear();
            Vector2 low = unit.Min, high = new(unit.Max.X, unit.Min.Y + size.Y + 12);
            float top = low.Y + unit.TitleOffset.Y;
            foreach (EdgePlacement route in routes) {
                List<Vector2> points = route.Points!;
                for (int i = 1; i < points.Count; i++) {
                    Vector2 from = Vector2.Min(points[i - 1], points[i]), to = Vector2.Max(points[i - 1], points[i]);
                    bool level = to.Y - from.Y < 0.01f;
                    if (from.X < high.X && to.X > low.X && (level ? from.Y > top - 2 && from.Y < top + size.Y + 2 : from.Y < high.Y && to.Y > low.Y))
                        crossings.Add((from.X, to.X));
                }
                if (route.Text is { } text) {
                    Vector2 from = route.Caption - (text.Size / 2), to = route.Caption + (text.Size / 2);
                    if (from.X < high.X && to.X > low.X && from.Y < top + size.Y && to.Y > top)
                        crossings.Add((from.X, to.X));
                }
            }
            if (crossings.Count == 0)
                continue;
            crossings.Sort();
            float start = low.X + 10;
            foreach ((float from, float to) in crossings) {
                if (from - 6 - start >= size.X)
                    break;
                start = MathF.Max(start, to + 6);
            }
            if (start + size.X > high.X - 4)
                start = low.X + 10;
            unit.TitleOffset.X = start - low.X;
            foreach ((float from, float to) in crossings)
                unit.TitleCrossed |= to > start && from < start + size.X;
            clear &= !unit.TitleCrossed;
        }
        return clear;
    }
}
