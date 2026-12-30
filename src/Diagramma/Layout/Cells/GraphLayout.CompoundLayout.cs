using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Layout.Cells;

internal static partial class GraphLayout {
    /// <summary>
    /// Lays out a scope with content (subgraphs), or with ports, in columns as wide as they need. At the top level of a graph with
    /// subgraphs each gap between columns takes the room of its own labels, as Mermaid 13 gives each edge label a node in the rank
    /// between its ends; when the routes do not fit that, each gap takes the widest label's room, as before. Concurrent state regions
    /// are drawn without frames, between dashed dividers; when they do not fit so, they are framed, as before.
    /// </summary>
    private static bool LayoutVariable(List<Node> nodes, List<Edge> edges, ReadOnlyMemory<char> direction, ReadOnlyMemory<char> source, int width,
        out TextScene? scene, List<BoundaryEdge>? boundaries) {
        scene = null;
        if (t_boxRoom == BoxRoom.Shut)
            return false;
        int straight = t_straightRoutes;
        bool regions = nodes.Count > 1 && edges.Count == 0 && nodes.TrueForAll(static node => node.Region && node.Content is not null);
        if (LayoutVariableIn(nodes, edges, direction, source, width, out scene, boundaries, boundaries is not null, regions, out bool narrower))
            return true;
        if (!narrower && !regions)
            return false;
        t_straightRoutes = straight;
        return LayoutVariableIn(nodes, edges, direction, source, width, out scene, boundaries, false, false, out _);
    }

    /// <summary>The room of each gap between the columns of <see cref="LayoutVariableIn"/>, kept for the thread.</summary>
    [ThreadStatic]
    private static int[]? t_gaps;

    /// <summary>
    /// The room of each gap between <paramref name="columns"/> columns into <paramref name="gaps"/>: <paramref name="least"/>, or the
    /// widest label in it with <paramref name="room"/> (and 2 more for an edge with a head at its start). A label is in the gap in the
    /// middle of its edge's, where Mermaid 13's layered layout puts its label node; a self-loop's is in the gap after its column (before
    /// the last). Returns their sum.
    /// </summary>
    private static int GapRoom(List<Edge> edges, ReadOnlySpan<int> column, int columns, int least, int room, Span<int> gaps) {
        gaps.Fill(least);
        if (columns < 2)
            return 0;
        foreach (Edge edge in edges) {
            if (edge.Label.Length == 0)
                continue;
            int low = Math.Min(column[edge.From], column[edge.To]), high = Math.Max(column[edge.From], column[edge.To]);
            int at = high > low ? low + ((high - low - 1) / 2) : Math.Min(low, columns - 2);
            gaps[at] = Math.Max(gaps[at], EdgeLabelSize(edge.Label).Width + room + (edge.FromArrow ? 2 : 0));
        }
        int sum = 0;
        for (int i = 0; i < columns - 1; i++)
            sum += gaps[i];
        return sum;
    }

    private static bool LayoutVariableIn(List<Node> nodes, List<Edge> edges, ReadOnlyMemory<char> direction, ReadOnlyMemory<char> source, int width,
        out TextScene? scene, List<BoundaryEdge>? boundaries, bool perGap, bool regions, out bool narrower) {
        scene = null;
        narrower = false;
        bool horizontal = direction.Span.SequenceEqual("LR") || direction.Span.SequenceEqual("RL");
        bool reverse = direction.Span.SequenceEqual("RL") || direction.Span.SequenceEqual("BT");
        var connections = new GraphConnection[edges.Count];
        for (int i = 0; i < edges.Count; i++)
            connections[i] = edges[i].ReverseRanking ? new(edges[i].To, edges[i].From) : new(edges[i].From, edges[i].To);
        Span<bool> reversed = edges.Count <= 512 ? stackalloc bool[edges.Count] : new bool[edges.Count];
        LayerRanking ranking = LayeredLayout.RankAcyclic(nodes.Count, connections, reversed);
        int ranks = 1;
        foreach (int rank in ranking.Ranks.Span)
            ranks = Math.Max(ranks, rank + 1);
        int[] counts = new int[ranks];
        foreach (int rank in ranking.Ranks.Span)
            counts[rank]++;
        int slots = Folds.Max(counts);
        int columns = horizontal ? ranks : slots;
        int rows = horizontal ? slots : ranks;
        int[] nodeColumns = new int[nodes.Count];
        int[] nodeRows = new int[nodes.Count];
        int[] minimum = new int[columns];
        int[] desired = new int[columns];
        int[] heights = new int[rows];
        int[] nodeHeights = new int[nodes.Count];
        Array.Fill(minimum, 5);
        Array.Fill(desired, 5);
        Array.Clear(counts);
        // A tight layout (t_tight) is a cell closer each way, as Mermaid 13's tight layout scales its spacing; group padding, a cell, stays
        // a cell (TightPad).
        int less = t_tight ? 1 : 0;
        // Regions sit the node spacing and their own invisible frames apart, as in Mermaid 13, a divider half way: no margin across, and a
        // row above and below for the dividers to reach the frame round them (its top padding is left out: Node.Split).
        int margin = regions ? 1 : 2;
        // A group's padding, inside its frame: TIGHT_PAD in a tight layout, which on the grid keeps the one cell.
        int pad = t_tight ? TightPad(GroupPad) : GroupPad;
        Span<int> tableColumns = stackalloc int[TableColumns];
        for (int i = 0; i < nodes.Count; i++) {
            Node node = nodes[i];
            node.Rank = ranking.Ranks.Span[i];
            int rank = reverse ? ranks - node.Rank - 1 : node.Rank;
            int slot = counts[node.Rank]++;
            int column = horizontal ? rank : slot;
            nodeColumns[i] = column;
            nodeRows[i] = horizontal ? slot : rank;
            // A region's content has its padding round it and no frame.
            int fixedWidth = node.Content is { } child ? child.Width + (2 * pad) + (regions ? 0 : 2) : 5;
            // Its links' ends along the side the flow leaves by, a cell apart.
            if (!horizontal && t_crossingPorts)
                fixedWidth = Math.Max(fixedWidth, (2 * PortsOf(node, 0, 0)) + 1);
            minimum[column] = Math.Max(minimum[column], fixedWidth);
            int labelWidth = 5;
            foreach (Range line in node.Label.AsSpan().Split('\n'))
                labelWidth = Math.Max(labelWidth, (node.WrapWidth > 0 ? WrappedWidth(node.Label.AsSpan()[line], node.WrapWidth) : TerminalCells.Measure(node.Label.AsSpan()[line])) + ShapePadding(node.Shape));
            desired[column] = Math.Max(desired[column], TitleWidth(node, horizontal, Math.Max(fixedWidth, Math.Min(28, labelWidth))));
            // At least the longest word, so a label wraps only between words.
            if (node.Shape != ShapeKind.Cluster && !IsTable(node)) {
                minimum[column] = KeepWords(minimum[column], Math.Min(WordWidth(node, ShapePadding(node.Shape)), width));
                desired[column] = Math.Max(desired[column], minimum[column]);
            }
            // An entity table is as wide as its columns, which never wrap.
            if (IsTable(node)) {
                int table = TableWidths(node, TableHeaderWidth(node), tableColumns);
                minimum[column] = Math.Max(minimum[column], table);
                desired[column] = Math.Max(desired[column], table);
            }
        }
        // The gaps between columns: across an LR graph each as wide as the labels need, at the top level of a graph with subgraphs only
        // those in it (perGap), elsewhere the widest of all; the node spacing down a TB graph's ranks.
        int[] gaps = t_gaps is { } kept && kept.Length >= columns ? kept : t_gaps = new int[Math.Max(columns, 16)];
        int gapSum;
        if (!horizontal) {
            gaps.AsSpan(0, columns).Fill(4 - less);
            gapSum = (columns - 1) * (4 - less);
        }
        else {
            int widest = 5 - less;
            foreach (Edge edge in edges)
                widest = Math.Max(widest, edge.Label.Length == 0 ? 0 : EdgeLabelSize(edge.Label).Width + (edge.FromArrow ? 8 : 6) - (2 * less));
            gaps.AsSpan(0, columns).Fill(widest);
            gapSum = (columns - 1) * widest;
            if (perGap) {
                int each = GapRoom(edges, nodeColumns, columns, 5 - less, 6 - (2 * less), gaps.AsSpan(0, columns));
                narrower = each < gapSum;
                gapSum = each;
            }
        }
        int required = Folds.Sum(minimum);
        // The margin to route round in, across: narrower, down to none, when the drawing fits the columns only so. Mermaid 13 trims
        // the blank margin off its text drawing (`finish` in shared/ascii/diagram.ts), so it never keeps a drawing from fitting.
        int marginX = Math.Clamp((width - gapSum - required) / 2, 0, regions ? 0 : boundaries is null ? margin : margin + t_edgeRoom);
        int budget = width - (marginX * 2) - gapSum;
        if (required > budget)
            return false;
        int[] widths = minimum;
        for (int extra = budget - required; extra > 0;) {
            bool changed = false;
            for (int i = 0; i < columns && extra > 0; i++) {
                if (widths[i] >= desired[i])
                    continue;
                widths[i]++;
                extra--;
                changed = true;
            }
            if (!changed)
                break;
        }
        // What the columns leave is room beside them for the labels of the edges that cross a subgraph's frame, and trimmed where none stands.
        int labelRoom = BoundaryRoom(boundaries, width - Folds.Sum(widths) - gapSum - (marginX * 2));
        marginX += labelRoom;
        for (int i = 0; i < nodes.Count; i++) {
            Node node = nodes[i];
            node.Lines.Clear();
            int labelWidth = widths[nodeColumns[i]] - ShapePadding(node.Shape);
            if (node.Shape == ShapeKind.Decision)
                labelWidth = (widths[nodeColumns[i]] - 3) / 2;
            // An untitled embedded diagram has no title rows over it.
            bool untitled = node.Content is not null && (regions || (node.Shape != ShapeKind.Cluster && node.Label.Length == 0));
            bool table = IsTable(node);
            if (!untitled && (labelWidth < 1 || !Wrap(table ? TableHeader(node) : node.Label, labelWidth, node.Lines)))
                return false;
            int height = node.Lines.Count + 2 + BlankRows(node);
            // A class box's rules, under its name and above its methods, take rows of their own, as in the layered layout.
            if (node.Shape == ShapeKind.Class && !ClassRules(node, labelWidth))
                return false;
            height += RuleRows(node);
            if (table) {
                node.HeaderLines = node.Lines.Count;
                height = node.Lines.Count + node.Table!.Count + 3;
            }
            if (node.Content is { } child)
                height = child.Height + (regions ? node.Lines.Count : TitleRows(node)) + (regions ? 2 * pad : 2 + (node.Split ? 0 : pad));
            else if (node.Shape == ShapeKind.Decision)
                height = (node.Lines.Count * 3) + 2;
            else if (node.Shape is ShapeKind.Circle or ShapeKind.DoubleCircle)
                height = Math.Max(height, (widths[nodeColumns[i]] + 1) / 2);
            nodeHeights[i] = Math.Max(horizontal && t_crossingPorts ? (2 * PortsOf(node, 0, 0)) + 1 : 3, Math.Max(3, height));
            heights[nodeRows[i]] = Math.Max(heights[nodeRows[i]], nodeHeights[i]);
        }
        int labelRows = 0;
        foreach (Edge edge in edges) {
            if (edge.Label.Length > 0)
                labelRows = Math.Max(labelRows, EdgeLabelSize(edge.Label).Rows);
        }
        int rowGap = (regions ? 4 : !horizontal && labelRows > 0 ? 6 + labelRows : 5) - less;
        int canvasWidth = Folds.Sum(widths) + gapSum + (marginX * 2);
        int canvasHeight = Folds.Sum(heights) + ((rows - 1) * rowGap) + (margin * 2);
        if (!Mermaid.Diagrams.MermaidLimits.FitsGraph(canvasWidth, canvasHeight, width))
            return false;
        int[] xPositions = new int[columns];
        int[] yPositions = new int[rows];
        int x = marginX;
        int y = margin;
        for (int i = 0; i < columns; i++) {
            xPositions[i] = x;
            x += widths[i] + gaps[i];
        }
        for (int i = 0; i < rows; i++) {
            yPositions[i] = y;
            y += heights[i] + rowGap;
        }
        // The links go in model order, those across this scope's frames last; one that the others shut in goes before them, on a new
        // canvas, twice at most.
        ClassRelationEnds?[]? classEnds = t_boundaryClasses is { } aside && ReferenceEquals(aside.Edges, boundaries) ? aside.Ends : null;
        // Where each box goes, for the plan's key; the canvas below sets them again.
        for (int i = 0; i < nodes.Count; i++)
            (nodes[i].X, nodes[i].Y) = (xPositions[nodeColumns[i]], yPositions[nodeRows[i]]);
        var plan = new PlanKey();
        plan.Add([2, Mermaid.Diagrams.MermaidLimits.t_largeText ? 1 : 0, t_frames is null ? 1 : 0, regions ? 1 : 0, horizontal ? 1 : 0, boundaries?.Count ?? 0, canvasWidth, canvasHeight, pad]);
        plan.Add(nodeHeights);
        plan.Add(widths);
        plan.Add(nodes, default, contents: false);
        plan.AddContents(nodes);
        plan.Add(edges);
        if (t_shutPlans?.Contains(plan.Hash) == true) {
            t_reused++;
            return false;
        }
        int crossing = boundaries?.Count ?? 0;
        foreach (Edge edge in edges)
            crossing += edge.Deferred ? 0 : 1;
        if (crossing > 0 && Router.OutOfSteps())
            return false;
        long stepsBefore = Router.Spent;
        CellCanvas canvas;
        for (int first = -1, second = -1, shut; ; (first, second) = (shut, first)) {
            canvas = new CellCanvas(canvasWidth, canvasHeight) { Flows = !regions, Across = horizontal };
            for (int i = 0; i < nodes.Count; i++) {
                Node node = nodes[i];
                node.X = xPositions[nodeColumns[i]];
                node.Y = yPositions[nodeRows[i]];
                if (StateCircle(node)) {
                    // Its own size, in the middle of its column.
                    node.X += (widths[nodeColumns[i]] - 3) / 2;
                    canvas.Node(node, 3, 3);
                    continue;
                }
                canvas.Node(node, widths[nodeColumns[i]], nodeHeights[i]);
            }
            foreach (Node node in nodes) {
                if (node.Content is { } child)
                    canvas.Include(child, node.X + (regions ? pad : 1 + pad), node.Y + (regions ? node.Lines.Count : TitleRows(node)) + (regions ? pad : 1 + (node.Split ? 0 : pad)));
            }
            // A dashed divider half way between two regions, border to border, as Mermaid 13 draws one (`stretchRegions` in diagram-state's
            // layout/layout.ts, rounded as there): down between columns, across between rows.
            for (int i = 0; regions && i < columns - 1; i++) {
                int at = (xPositions[i] + widths[i] + xPositions[i + 1] + 1) / 2;
                for (int row = 0; row < canvasHeight; row++)
                    canvas.Put(at, row, '┆');
            }
            for (int i = 0; regions && i < rows - 1; i++) {
                int at = (yPositions[i] + heights[i] + yPositions[i + 1] + 1) / 2;
                for (int column = 0; column < canvasWidth; column++)
                    canvas.Put(column, at, '┄');
            }
            shut = -1;
            Router.t_linksLeft = crossing;
            for (int i = -2; i < edges.Count + (boundaries?.Count ?? 0) && shut < 0; i++) {
                int index = i == -2 ? first : i == -1 ? second : i == first || i == second ? -1 : i;
                if (index >= 0 && !Link(canvas, index))
                    shut = index;
                else if (index >= edges.Count || (index >= 0 && !edges[index].Deferred))
                    Router.t_linksLeft--;
            }
            if (shut < 0)
                break;
            if (second >= 0 || shut == first) {
                Failed(plan.Hash, Router.Spent - stepsBefore);
                return false;
            }
        }
        if (boundaries is not null && !Titled(canvas))
            return false;
        if (labelRoom > 0)
            canvas.Crop();
        if (!canvas.TryBuild(out string cells))
            return false;
        scene = canvas.Scene(source, cells);
        return true;

        bool Link(CellCanvas canvas, int index) {
            if (index >= edges.Count)
                return canvas.RouteBoundary(boundaries![index - edges.Count], ends: classEnds?[index - edges.Count]);
            Edge edge = edges[index];
            return edge.Deferred || canvas.RouteBoundary(new(nodes[edge.From].Id, nodes[edge.To].Id, edge.Label, edge.Arrow, edge.Dotted) {
                FromPort = edge.FromPort,
                ToPort = edge.ToPort,
                FromArrow = edge.FromArrow,
                Thick = edge.Thick,
                Invisible = edge.Invisible,
                ToMark = edge.ToMark,
                FromMark = edge.FromMark
            }, edge);
        }
    }

    /// <summary>Where a class box's rules go among its lines wrapped at <paramref name="labelWidth"/>; false when a line does not wrap.</summary>
    private static bool ClassRules(Node node, int labelWidth) {
        int header = HeaderSourceLines(node), sourceLine = 0, wrapped = 0;
        node.HeaderLines = 0;
        node.MethodLines = 0;
        foreach (Range line in node.Label.AsSpan().Split('\n')) {
            ReadOnlySpan<char> remaining = node.Label.AsSpan()[line];
            do {
                TerminalCells.WrapLength(remaining, labelWidth, out int consumed);
                if (consumed == 0 && !remaining.IsEmpty)
                    return false;
                remaining = remaining[consumed..];
                wrapped++;
            }
            while (!remaining.IsEmpty);
            sourceLine++;
            if (sourceLine == header && node.Label.Contains('\n'))
                node.HeaderLines = wrapped;
            if (sourceLine == node.MethodSource)
                node.MethodLines = (ushort)wrapped;
        }
        return true;
    }
}
