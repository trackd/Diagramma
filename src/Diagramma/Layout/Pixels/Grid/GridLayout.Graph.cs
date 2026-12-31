using System.Numerics;

namespace Diagramma.Layout.Pixels.Grid;

/// <summary>
/// One render's <c>grid</c> engine: the <c>grid</c> config section as read (settings, <c>grid.placements</c>, curve and corner
/// radius) and the document its warnings and errors go to, as Mermaid 13's <c>LayoutContext.warn</c> and the error it throws.
/// </summary>
internal sealed class GridRun {
    internal required MermaidDocument Document { get; init; }
    /// <summary>Where the <c>layout</c> value is: the diagnostics point there, as Mermaid's point at no range of their own.</summary>
    internal SourceSpan Span { get; init; }
    internal GridSettings Settings { get; init; } = GridSettings.Defaults;
    internal IReadOnlyList<GridPlacementEntry>? Placements { get; init; }
    /// <summary>The curve <c>grid.curve</c> names (<see cref="GridLayout.CurveOf"/>), and its value as shown when it names none.</summary>
    internal EdgeCurve Curve { get; init; } = EdgeCurve.RoundedStep;
    internal string? UnknownCurve { get; init; }
    internal SourceSpan CurveSpan { get; init; }
    internal float CornerRadius { get; init; } = (float)GridLayout.DefaultCornerRadius;

    /// <summary>
    /// The last layout of this run and the input it was given, kept between <see cref="Remember"/> and <see cref="Forget"/>: a
    /// candidate laid out again from the same input (a tighter spacing, which the grid does not read) takes it rather than
    /// routing every edge again.
    /// </summary>
    internal (GridInput Input, GridResult Result)? Last { get; set; }
    internal bool Remembers { get; private set; }

    /// <summary>Keeps <see cref="Last"/> while a caller lays out candidates.</summary>
    internal void Remember() => Remembers = true;

    /// <summary>Drops <see cref="Last"/> once the candidates are laid out, so the run keeps no routes.</summary>
    internal void Forget() => (Remembers, Last) = (false, null);

    /// <summary>The curve an edge is drawn with: <c>rounded</c> rounds the corners of the grid's own right angles.</summary>
    internal EdgeCurve DrawnCurve => Curve == EdgeCurve.RoundedStep ? EdgeCurve.RoundedOrthogonal : Curve;

    internal static DiagnosticCode CodeOf(GridDiagnostic code) => code switch {
        GridDiagnostic.InvalidCoordinate => DiagnosticCode.GridInvalidCoordinate,
        GridDiagnostic.CellAlignmentConflict => DiagnosticCode.GridCellAlignmentConflict,
        GridDiagnostic.RouteNotFound => DiagnosticCode.GridRouteNotFound,
        GridDiagnostic.RouteBudgetExhausted => DiagnosticCode.GridRouteBudgetExhausted,
        GridDiagnostic.RouteThroughLabel => DiagnosticCode.GridRouteThroughLabel,
        GridDiagnostic.PlacementUnknownId => DiagnosticCode.GridPlacementUnknownId,
        _ => DiagnosticCode.GridPlacementExtra,
    };

    /// <summary>Reports a diagnostic once: a layout tried again (a tighter candidate) warns as the first did.</summary>
    internal void Report(DiagnosticSeverity severity, DiagnosticCode code, string message) {
        SourceSpan span = code == DiagnosticCode.CurveUnknown ? CurveSpan : Span;
        foreach (Diagnostic diagnostic in Document.Diagnostics) {
            if (diagnostic.Code == code && diagnostic.Span == span && diagnostic.SpecificMessage == message)
                return;
        }
        Document.Report(severity, span, code, message, default);
    }
}

internal sealed partial class GridLayout {
    /// <summary>
    /// The room around a group's content for the links between the group and a box in it: their marks and labels must fit between that
    /// box and the frame. Mermaid 13's grid leaves 44 px, less than an ER end's two marks and a label. The room is kept for a label's
    /// height; with <paramref name="level"/> beside the content for its width, for a link that runs level. False without such links.
    /// </summary>
    private static bool MakeOwnRoom(LayeredGraph graph, GridGroup[] groups, int[] map, int nodes, bool level) {
        ReadOnlySpan<LayeredGraph.Edge> edges = graph.Edges;
        (int Count, double Height, double Width)[]? labels = null;
        for (int e = 0; e < edges.Length; e++) {
            ref readonly LayeredGraph.Edge edge = ref edges[e];
            int around = graph.GroupAround(edge);
            if (around < 0)
                continue;
            labels ??= new (int, double, double)[map.Length];
            if (!edge.HasLabel)
                continue;
            ref (int Count, double Height, double Width) own = ref labels[edge.To == around ? edge.From : edge.To];
            own = (own.Count + 1, Math.Max(own.Height, edge.LabelHeight + LabelClear), Math.Max(own.Width, edge.LabelWidth + LabelClear));
        }
        if (labels is null)
            return false;
        for (int e = 0; e < edges.Length; e++) {
            ref readonly LayeredGraph.Edge edge = ref edges[e];
            int around = graph.GroupAround(edge);
            if (around < 0)
                continue;
            int member = edge.To == around ? edge.From : edge.To;
            double stack = labels[member].Height * LabelRows(labels[member].Count, labels[member].Width, graph.Items[member].Width);
            ref GridGroup group = ref groups[map[around] - nodes];
            double ends = (2 * Math.Max(Marker, Math.Max(edge.TailMark, edge.HeadMark))) - Gutter;
            double down = ends + (stack > 0 ? stack + CarryRoom : 0), across = edge.HasLabel && (level || labels[member].Count > FewRows) ? Math.Max(down, ends + edge.LabelWidth + CarryRoom) : down;
            (group.PadLeft, group.PadRight) = (Math.Max(group.PadLeft, across), Math.Max(group.PadRight, across));
            (group.PadTop, group.PadBottom) = (Math.Max(group.PadTop, down + graph.Items[around].TitleBand), Math.Max(group.PadBottom, down));
        }
        return true;
    }

    /// <summary>
    /// How many labels of one box's links stand one below another on a side of it. A few may all take one side; the first takes the
    /// middle, so two need the room of three. More of them spread over the four sides, and there beside each other.
    /// </summary>
    private static double LabelRows(int count, double width, double box) =>
        count < 2 ? count : Math.Min(count + 1, Math.Clamp(Math.Ceiling(count / 4.0) * width / Math.Max(box, 1), FewRows, MostRows));

    /// <summary>The rows for a few labels on one side, and the most rows kept however many there are.</summary>
    private const int FewRows = 4, MostRows = 12;

    /// <summary>Whether a link between a group and a box in it runs level and is too short for its label.</summary>
    private static bool LacksRoom(LayeredGraph graph, GridResult result) {
        ReadOnlySpan<LayeredGraph.Edge> edges = graph.Edges;
        for (int e = 0; e < edges.Length; e++) {
            if (!edges[e].HasLabel || result.RouteCount[e] != 2 || graph.GroupAround(edges[e]) < 0)
                continue;
            (double X, double Y) a = result.Points[result.RouteStart[e]], b = result.Points[result.RouteStart[e] + 1];
            if (a.Y == b.Y && Math.Abs(a.X - b.X) < (2 * Math.Max(Marker, Math.Max(edges[e].TailMark, edges[e].HeadMark))) + edges[e].LabelWidth + CarryRoom)
                return true;
        }
        return false;
    }

    /// <summary>Whether <paramref name="graph"/> has only boxes and clusters: the grid has no ports.</summary>
    internal static bool Supports(LayeredGraph graph) => TidyTree.Supports(graph);

    /// <summary>The run that lays <paramref name="graph"/> out on the grid, or null where another engine does.</summary>
    internal static GridRun? RunOf(in LayoutSettings options, LayeredGraph graph) =>
        options.Engine == GraphEngine.Grid && options.Grid is { } run && Supports(graph) ? run : null;

    /// <summary>
    /// Lays a sized <see cref="LayeredGraph"/> out with the grid, as Mermaid 13 runs <c>@mermaid-js/layout-grid</c>: its clusters
    /// are the groups, a cluster's insets their padding and its minimum width the title's room. <paramref name="ids"/> are the
    /// items' ids as the author wrote them, by item, which key <c>grid.placements</c> and order ties as Mermaid's ids do. The
    /// places, cluster sizes, routes and label centres go back into the graph. False when the grid rejects the layout (its error
    /// is reported) or the routes exceed <see cref="LayeredSpacing.MaxVertices"/>. <paramref name="own"/> are the items' own
    /// placements, by item, as a flowchart's <c>@{ row, column }</c> copies them (shared/layout/placement.ts <c>copyPlacement</c>).
    /// </summary>
    internal static bool Arrange(LayeredGraph graph, in LayeredSpacing spacing, GridRun? run, ReadOnlyMemory<char>[]? ids, GridRawPlacement[]? own = null) {
        ReadOnlySpan<LayeredGraph.Item> items = graph.Items;
        ReadOnlySpan<LayeredGraph.Edge> edges = graph.Edges;
        if (!LayoutBudget.Fits(items.Length + edges.Length, spacing.MaxVertices))
            return false;
        // Item index to grid item: node i, or group g as Nodes + g.
        int[] map = new int[items.Length];
        int nodes = 0, groups = 0;
        foreach (ref readonly LayeredGraph.Item item in items) {
            if (item.Kind != LayeredGraph.ItemKind.Cluster)
                nodes++;
        }
        for (int i = 0; i < items.Length; i++)
            map[i] = items[i].Kind == LayeredGraph.ItemKind.Cluster ? nodes + groups++ : i - groups;
        var input = new GridInput {
            Nodes = nodes,
            Width = new double[nodes + groups],
            Height = new double[nodes + groups],
            Parent = new int[nodes + groups],
            Groups = new GridGroup[groups],
            Edges = new GridEdge[edges.Length],
            Settings = run?.Settings ?? GridSettings.Defaults,
        };
        if (ids is not null && ids.Length == items.Length) {
            input.Ids = new ReadOnlyMemory<char>[items.Length];
            for (int i = 0; i < items.Length; i++)
                input.Ids[map[i]] = ids[i];
            input.EdgeIds = EdgeIds(edges, ids);
        }
        for (int i = 0; i < items.Length; i++) {
            ref readonly LayeredGraph.Item item = ref items[i];
            input.Parent[map[i]] = item.Parent >= 0 && item.Parent < items.Length && items[item.Parent].Kind == LayeredGraph.ItemKind.Cluster ? map[item.Parent] - nodes : -1;
            if (item.Kind != LayeredGraph.ItemKind.Cluster) {
                input.Width[map[i]] = item.Width;
                input.Height[map[i]] = item.Height;
                continue;
            }
            // The cluster's top inset already holds its title; the grid keeps only the title's width.
            Layered.Insets insets = item.Insets;
            double title = Math.Max(0, item.MinWidth - insets.Left - insets.Right);
            input.Groups[map[i] - nodes] = new GridGroup {
                PadLeft = insets.Left,
                PadTop = insets.Top,
                PadRight = insets.Right,
                PadBottom = insets.Bottom,
                TitleWidth = title,
                HasTitle = title > 0,
            };
        }
        for (int e = 0; e < edges.Length; e++) {
            ref readonly LayeredGraph.Edge edge = ref edges[e];
            input.Edges[e] = new GridEdge {
                Own = graph.GroupAround(edges[e]) >= 0,
                Source = map[edge.From],
                Target = map[edge.To],
                LabelWidth = edge.LabelWidth,
                LabelHeight = edge.LabelHeight,
                HasLabel = edge.HasLabel,
                StartWidth = edge.TailEnd.X,
                StartHeight = edge.TailEnd.Y,
                HasStartLabel = edge.TailEnd.X > 0,
                EndWidth = edge.HeadEnd.X,
                EndHeight = edge.HeadEnd.Y,
                HasEndLabel = edge.HeadEnd.X > 0,
            };
        }

        bool within = MakeOwnRoom(graph, input.Groups, map, nodes, level: false);
        GridResult result;
        try {
            var warnings = new List<(GridDiagnostic Code, string Message)>();
            GridRawPlacement[]? mine = null;
            if (own is not null && own.Length == items.Length) {
                mine = new GridRawPlacement[items.Length];
                for (int i = 0; i < items.Length; i++)
                    mine[map[i]] = own[i];
            }
            if (run?.Placements is { Count: > 0 } || mine is not null)
                ResolvePlacements(input, run?.Placements, mine, null, warnings);
            // The grid is a function of its input: a candidate that gives it the same input again takes the same layout.
            if (run?.Last is { } last && Same(last.Input, input)) {
                result = last.Result;
            }
            else {
                result = Layout(input);
                if (within && LacksRoom(graph, result) && MakeOwnRoom(graph, input.Groups, map, nodes, level: true))
                    result = Layout(input);
                if (run is { Remembers: true })
                    run.Last = (input, result);
            }
            if (run is not null) {
                foreach ((GridDiagnostic code, string message) in warnings)
                    run.Report(DiagnosticSeverity.Warning, GridRun.CodeOf(code), message);
                foreach ((GridDiagnostic code, string message) in result.Warnings)
                    run.Report(DiagnosticSeverity.Warning, GridRun.CodeOf(code), message);
                if (run.UnknownCurve is { } shown) {
                    run.Report(DiagnosticSeverity.Warning, DiagnosticCode.CurveUnknown, string.Concat(
                        "Unknown curve \"", shown, "\" in grid.curve: edges are drawn with the default curve (curve: rounded)"));
                }
            }
        }
        catch (GridLayoutException error) {
            run?.Report(DiagnosticSeverity.Error, GridRun.CodeOf(error.Code), error.Message);
            return false;
        }

        var centers = new Vector2[items.Length];
        for (int i = 0; i < items.Length; i++) {
            int at = map[i];
            if (at < nodes) {
                centers[i] = new((float)result.X[at], (float)result.Y[at]);
                continue;
            }
            GridRect box = result.GroupBoxes[at - nodes];
            graph.SetSize(i, new Vector2((float)(box.X1 - box.X0), (float)(box.Y1 - box.Y0)));
            centers[i] = new((float)box.CenterX, (float)box.CenterY);
        }
        graph.PlaceNodes(centers, spacing.Margin);
        // PlaceNodes moved the boxes; the routes and labels move with them.
        Vector2 shift = items.Length > 0 ? graph.Items[0].Center - centers[0] : Vector2.Zero;
        var routes = new List<List<Vector2>>(edges.Length);
        var labels = new List<Vector2>(edges.Length);
        for (int e = 0; e < edges.Length; e++) {
            var route = new List<Vector2>(result.RouteCount[e]);
            for (int p = 0; p < result.RouteCount[e]; p++) {
                (double x, double y) = result.Points[result.RouteStart[e] + p];
                route.Add(new Vector2((float)x, (float)y) + shift);
            }
            routes.Add(route);
            labels.Add(result.Labels[e] is { } label
                ? new Vector2((float)label.X, (float)label.Y) + shift
                : route.Count > 0 ? (route[0] + route[^1]) / 2 : Vector2.Zero);
        }
        return graph.PlaceFlatRoutes(routes, spacing.Margin, spacing.MaxVertices, labels);
    }

    /// <summary>Whether two inputs are the same, bit for bit in their numbers: the layout of one is the layout of the other.</summary>
    private static bool Same(GridInput a, GridInput b) {
        if (a.Nodes != b.Nodes || !Bits(a.Padding, b.Padding) || !Bits(a.EndLabelAlong, b.EndLabelAlong) || !Bits(a.HeadRoom, b.HeadRoom)
            || !SameSettings(a.Settings, b.Settings)
            || !SameBits(a.Width, b.Width) || !SameBits(a.Height, b.Height) || !a.Parent.AsSpan().SequenceEqual(b.Parent)
            || a.Groups.Length != b.Groups.Length || a.Edges.Length != b.Edges.Length
            || !SameIds(a.Ids, b.Ids) || !SameIds(a.EdgeIds, b.EdgeIds)
            || (a.Order is null) != (b.Order is null) || (a.Order is not null && !a.Order.AsSpan().SequenceEqual(b.Order))
            || (a.Placements is null) != (b.Placements is null)) {
            return false;
        }

        for (int g = 0; g < a.Groups.Length; g++) {
            ref readonly GridGroup x = ref a.Groups[g], y = ref b.Groups[g];
            if (!Bits(x.PadLeft, y.PadLeft) || !Bits(x.PadTop, y.PadTop) || !Bits(x.PadRight, y.PadRight) || !Bits(x.PadBottom, y.PadBottom)
                || !Bits(x.TitleWidth, y.TitleWidth) || !Bits(x.TitleHeight, y.TitleHeight)
                || x.HasTitle != y.HasTitle || x.TitleBottom != y.TitleBottom || x.TitleSide != y.TitleSide) {
                return false;
            }
        }
        for (int e = 0; e < a.Edges.Length; e++) {
            ref readonly GridEdge x = ref a.Edges[e], y = ref b.Edges[e];
            if (x.Source != y.Source || x.Target != y.Target || x.HasLabel != y.HasLabel || x.HasStartLabel != y.HasStartLabel || x.HasEndLabel != y.HasEndLabel
                || !Bits(x.LabelWidth, y.LabelWidth) || !Bits(x.LabelHeight, y.LabelHeight)
                || !Bits(x.StartWidth, y.StartWidth) || !Bits(x.StartHeight, y.StartHeight) || !Bits(x.EndWidth, y.EndWidth) || !Bits(x.EndHeight, y.EndHeight)) {
                return false;
            }
        }
        if (a.Placements is { } pa) {
            GridPlacement[] pb = b.Placements!;
            if (pa.Length != pb.Length)
                return false;
            for (int i = 0; i < pa.Length; i++) {
                if (pa[i].Row != pb[i].Row || pa[i].Column != pb[i].Column
                    || pa[i].HorizontalAlign != pb[i].HorizontalAlign || pa[i].VerticalAlign != pb[i].VerticalAlign) {
                    return false;
                }
            }
        }
        return true;

        static bool Bits(double x, double y) {
            return BitConverter.DoubleToInt64Bits(x) == BitConverter.DoubleToInt64Bits(y);
        }

        static bool SameBits(double[] x, double[] y) {
            return System.Runtime.InteropServices.MemoryMarshal.AsBytes(x.AsSpan()).SequenceEqual(System.Runtime.InteropServices.MemoryMarshal.AsBytes(y.AsSpan()));
        }

        static bool SameSettings(in GridSettings x, in GridSettings y) {
            return x.Columns == y.Columns && Bits(x.RowGap, y.RowGap) && Bits(x.ColumnGap, y.ColumnGap) && Bits(x.CellGap, y.CellGap)
                    && Bits(x.ContainerPadding, y.ContainerPadding) && Bits(x.TitleGap, y.TitleGap)
                    && x.HorizontalAlign == y.HorizontalAlign && x.VerticalAlign == y.VerticalAlign;
        }

        static bool SameIds(ReadOnlyMemory<char>[]? x, ReadOnlyMemory<char>[]? y) {
            if (x is null || y is null)
                return x is null && y is null;
            if (x.Length != y.Length)
                return false;
            for (int i = 0; i < x.Length; i++) {
                if (!x[i].Span.SequenceEqual(y[i].Span))
                    return false;
            }
            return true;
        }
    }

    /// <summary>Mermaid 13's edge ids (core/src/parser-kit/ast.ts <c>AstIds.edge</c>): <c>e:from&gt;to</c>, then <c>#2</c>, <c>#3</c>, … for parallel edges.</summary>
    private static ReadOnlyMemory<char>[] EdgeIds(ReadOnlySpan<LayeredGraph.Edge> edges, ReadOnlyMemory<char>[] ids) {
        var result = new ReadOnlyMemory<char>[edges.Length];
        var seen = new Dictionary<(int, int), int>();
        for (int e = 0; e < edges.Length; e++) {
            (int from, int to) = (edges[e].From, edges[e].To);
            if (ids[from].IsEmpty || ids[to].IsEmpty)
                continue;
            int n = seen.GetValueOrDefault((from, to)) + 1;
            seen[(from, to)] = n;
            string id = string.Concat("e:", ids[from].Span, ">", ids[to].Span);
            result[e] = (n == 1 ? id : string.Concat(id, "#", n.ToString(CultureInfo.InvariantCulture))).AsMemory();
        }
        return result;
    }
}
