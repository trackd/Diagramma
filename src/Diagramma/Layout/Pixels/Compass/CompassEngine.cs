using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Compass;

/// <summary>
/// Mermaid 13's <c>compass</c> engine (core/src/layout/compass, D326, D327, D501) for a graph type other than architecture, at
/// the <see cref="GraphEngines.Arrange"/> seam. These types name no sides, so every edge takes them from the direction (D327:
/// <c>TB</c> leaves the source's bottom for the target's top, <c>LR</c> its right for the left): each container, every cluster
/// innermost first and then the drawing, places its children on a grid by architecture's placement
/// (<see cref="CompassGrid"/>), a finished cluster being one block in its parent, with cells as wide and tall as their largest
/// box and gaps of Mermaid's 60 px, widened for edge labels. Edges leave and enter the middles of their sides and are routed by
/// architecture's compass router (<see cref="CompassRoutes"/>); a route that would cross a box goes round by the grid router.
/// </summary>
internal static class CompassEngine {
    /// <summary>Mermaid 13's compass metrics: the gap between cells, and an empty group's cell.</summary>
    private const float Gap = 60, EmptyWidth = 80, EmptyHeight = 40;

    /// <summary>Whether the engine can lay <paramref name="graph"/> out: it has only boxes and clusters, no ports.</summary>
    internal static bool Supports(LayeredGraph graph) => TidyTree.Supports(graph);

    /// <summary>One item's place on its container's grid, and its box within the container, then in the drawing.</summary>
    private struct Cell {
        internal int Column, Row;
        /// <summary>Which of its container's children it is.</summary>
        internal int Slot;
        internal bool Placed;
        internal Vector2 Min, Size;
    }

    private readonly struct Cells(Cell[] cells, List<int> children) : ICompassCells {
        public ref int Column(int sibling) => ref cells[children[sibling]].Column;
        public ref int Row(int sibling) => ref cells[children[sibling]].Row;
        public ref bool Placed(int sibling) => ref cells[children[sibling]].Placed;
    }

    /// <summary>
    /// Lays a sized <see cref="LayeredGraph"/> out on the compass grid in <paramref name="direction"/>: places, cluster sizes,
    /// routes and label centres go back into the graph; a <paramref name="parentFirst"/> graph's edges run from their earlier node.
    /// False when the routes exceed <see cref="LayeredSpacing.MaxVertices"/>, or no <see cref="CompassWork"/> is left.
    /// </summary>
    internal static bool Arrange(LayeredGraph graph, FlowDirection direction, in LayeredSpacing spacing, bool parentFirst = false) {
        ReadOnlySpan<LayeredGraph.Item> items = graph.Items;
        int count = items.Length;
        if (!LayoutBudget.Fits(count + graph.Edges.Length, spacing.MaxVertices))
            return false;
        // A second arrangement with no search left for it would only draw the first one's edges across its boxes.
        if (CompassWork.Left.Spent)
            return false;
        Vector2 step = direction switch {
            FlowDirection.Up => new(0, -1),
            FlowDirection.Right => new(1, 0),
            FlowDirection.Left => new(-1, 0),
            _ => new(0, 1),
        };
        var children = new List<int>[count + 1];
        for (int i = 0; i <= count; i++)
            children[i] = [];
        for (int i = 0; i < count; i++)
            children[ContainerSlot(items[i].Parent, count)].Add(i);
        var cells = new Cell[count];
        for (int c = 0; c <= count; c++) {
            for (int i = 0; i < children[c].Count; i++)
                cells[children[c][i]].Slot = i;
        }

        Trunks trunks = new(graph, step, parentFirst);
        Lay(new(graph, children, Links.Of(graph, parentFirst), cells, step, [], [], parentFirst, trunks), -1);
        // Into the drawing: each child's box is within its container's.
        Absolute(-1, Vector2.Zero);
        var centers = new Vector2[count];
        for (int i = 0; i < count; i++) {
            centers[i] = cells[i].Min + (cells[i].Size / 2);
            if (items[i].Kind == LayeredGraph.ItemKind.Cluster)
                graph.SetSize(i, cells[i].Size);
        }
        List<List<Vector2>> routes = Route(graph, cells, step, parentFirst, trunks, out Vector2[] labels, out float[] titles);
        graph.PlaceNodes(centers, spacing.Margin);
        Vector2 shift = count > 0 ? graph.Items[0].Center - centers[0] : Vector2.Zero;
        foreach (List<Vector2> route in routes) {
            for (int p = 0; p < route.Count; p++)
                route[p] += shift;
        }

        for (int e = 0; e < labels.Length; e++)
            labels[e] += shift;
        foreach (ref float title in titles.AsSpan())
            title += shift.X;
        graph.SideTitles = titles;
        return graph.PlaceFlatRoutes(routes, spacing.Margin, spacing.MaxVertices, labels.Length > 0 ? labels : null);

        void Absolute(int container, Vector2 at) {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            foreach (int child in children[ContainerSlot(container, count)]) {
                cells[child].Min += at;
                if (graph.Items[child].Kind == LayeredGraph.ItemKind.Cluster)
                    Absolute(child, cells[child].Min);
            }
        }
    }

    private static int ContainerSlot(int container, int count) => container < 0 ? count : container;

    /// <summary>What <see cref="Lay"/> hands down to every container; <c>Taken</c> and <c>Joined</c> are scratch.</summary>
    private sealed record Plan(LayeredGraph Graph, List<int>[] Children, Links Links, Cell[] Cells, Vector2 Step, HashSet<(int, int)> Taken,
        List<(int From, int To, Vector2 Step)> Joined, bool ParentFirst, Trunks Trunks);

    /// <summary>
    /// The links each container lays its children out by, in their order: those whose ends are in two of its children, and those
    /// from one of its children to itself. A link between a cluster and what it holds is no container's.
    /// </summary>
    private sealed class Links {
        // By container slot, where its links start.
        private readonly int[] _first;
        private readonly (int Edge, int From, int To)[] _links;

        private Links(int[] first, (int Edge, int From, int To)[] links) {
            (_first, _links) = (first, links);
        }

        /// <summary>The edges of a container, with the two of its children each runs between.</summary>
        internal ReadOnlySpan<(int Edge, int From, int To)> this[int slot] => _links.AsSpan(_first[slot].._first[slot + 1]);

        internal static Links Of(LayeredGraph graph, bool parentFirst) {
            ReadOnlySpan<LayeredGraph.Item> items = graph.Items;
            ReadOnlySpan<LayeredGraph.Edge> edges = graph.Edges;
            int[] first = new int[items.Length + 2];
            var met = new (int Slot, int From, int To)[edges.Length];
            for (int e = 0; e < edges.Length; e++) {
                (int from, int to) = LaneRanks.Ends(edges[e], parentFirst);
                met[e] = Meet(items, from, to);
                if (met[e].Slot >= 0)
                    first[met[e].Slot + 1]++;
            }
            for (int slot = 0; slot <= items.Length; slot++)
                first[slot + 1] += first[slot];
            var links = new (int, int, int)[first[^1]];
            int[] next = first.AsSpan(0, items.Length + 1).ToArray();
            for (int e = 0; e < edges.Length; e++) {
                if (met[e].Slot >= 0)
                    links[next[met[e].Slot]++] = (e, met[e].From, met[e].To);
            }

            return new(first, links);
        }

        /// <summary>The innermost container that holds both ends, by its slot, and which of its children each is in; -1 where one end holds the other.</summary>
        private static (int Slot, int From, int To) Meet(ReadOnlySpan<LayeredGraph.Item> items, int from, int to) {
            int above = Depth(items, from), below = Depth(items, to);
            bool loop = from == to;
            for (; above > below; above--)
                from = items[from].Parent;
            for (; below > above; below--)
                to = items[to].Parent;
            if (from == to && !loop)
                return (-1, from, to);
            while (items[from].Parent != items[to].Parent)
                (from, to) = (items[from].Parent, items[to].Parent);
            return (ContainerSlot(items[from].Parent, items.Length), from, to);
        }

        private static int Depth(ReadOnlySpan<LayeredGraph.Item> items, int item) {
            int depth = 0;
            for (int at = items[item].Parent; at >= 0; at = items[at].Parent)
                depth++;
            return depth;
        }
    }

    /// <summary>The trunks: by box, how many links leave by its far side and come in by its near one, and how far from it they may split.</summary>
    private sealed class Trunks {
        private readonly int[] _leaving, _arriving;
        internal readonly float[] Leaving, Arriving;

        /// <summary>Whether any link has a label.</summary>
        internal readonly bool Any;

        /// <summary>By link, how far beside the middle of its boxes a labelled link back runs, or 0 for where the compass route takes it.</summary>
        internal readonly float[] Lanes = [];

        internal Trunks(LayeredGraph graph, Vector2 step, bool parentFirst) {
            int count = graph.Items.Length;
            (_leaving, _arriving, Leaving, Arriving) = (new int[count], new int[count], new float[count], new float[count]);
            foreach (ref readonly LayeredGraph.Edge edge in graph.Edges) {
                (int from, int to) = LaneRanks.Ends(edge, parentFirst);
                Any |= edge.HasLabel;
                _leaving[from]++;
                _arriving[to]++;
                Leaving[from] = MathF.Max(Leaving[from], LinkLabels.Stem(edge, tail: from == edge.From, step.X != 0));
                Arriving[to] = MathF.Max(Arriving[to], LinkLabels.Stem(edge, tail: from != edge.From, step.X != 0));
            }
            if (Any)
                Lanes = new float[graph.Edges.Length];
        }

        /// <summary>The gap a labelled link on a trunk needs: the stem, its label beyond the split, and what it has at its other end.</summary>
        internal float Room(in LayeredGraph.Edge edge, int from, int to, bool sideways) =>
            !edge.HasLabel || (_leaving[from] < 2 && _arriving[to] < 2) ? 0
                : Leaving[from] + Arriving[to] + (sideways ? edge.LabelWidth : edge.LabelHeight) + PixelRouter.Clear;
    }

    /// <summary>Lays a container's children out on its grid, innermost clusters first; its size, with its insets.</summary>
    private static Vector2 Lay(Plan plan, int container) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        (LayeredGraph graph, _, _, Cell[] cells, Vector2 step, _, List<(int From, int To, Vector2 Step)> joined, _, Trunks trunks) = plan;
        ReadOnlySpan<LayeredGraph.Item> items = graph.Items;
        int slot = ContainerSlot(container, items.Length);
        List<int> mine = plan.Children[slot];
        foreach (int child in mine)
            cells[child].Size = items[child].Kind == LayeredGraph.ItemKind.Cluster ? Lay(plan, child) : new(items[child].Width, items[child].Height);
        bool sideways = step.X != 0;
        var gap = new Vector2(Gap);
        joined.Clear();
        ReadOnlySpan<LayeredGraph.Edge> edges = graph.Edges;
        foreach ((int e, int from, int to) in plan.Links[slot]) {
            if (from == to)
                continue;
            (int source, int target) = LaneRanks.Ends(edges[e], plan.ParentFirst);
            if (edges[e].HasLabel)
                gap = Vector2.Max(gap, new Vector2(edges[e].LabelWidth, edges[e].LabelHeight) + new Vector2(PixelRouter.Clear * 4));
            gap = Vector2.Max(gap, Vector2.Abs(step) * trunks.Room(edges[e], source, target, sideways));
            joined.Add((cells[from].Slot, cells[to].Slot, step));
        }
        CompassGrid.Place(mine.Count, joined, new Cells(cells, mine), plan.Taken);
        int columns = 0, rows = 0;
        foreach (int child in mine)
            (columns, rows) = (Math.Max(columns, cells[child].Column + 1), Math.Max(rows, cells[child].Row + 1));
        float[] widths = new float[columns];
        float[] heights = new float[rows];
        foreach (int child in mine) {
            widths[cells[child].Column] = MathF.Max(widths[cells[child].Column], cells[child].Size.X);
            heights[cells[child].Row] = MathF.Max(heights[cells[child].Row], cells[child].Size.Y);
        }
        Insets pad = container < 0 ? default : items[container].Insets;
        // What the links back and their labels take on either side of a column, or of a row where the flow runs across.
        (float[] before, float[] after) = trunks.Any ? Beside(plan, container, sideways ? heights : widths, gap, pad) : ([], []);
        float width = Folds.Sum(widths) + (Math.Max(0, columns - 1) * gap.X), height = Folds.Sum(heights) + (Math.Max(0, rows - 1) * gap.Y);
        if (sideways)
            height += Folds.Sum(before) + Folds.Sum(after);
        else
            width += Folds.Sum(before) + Folds.Sum(after);
        // Where each column and each row starts.
        float[] lefts = new float[columns];
        float[] tops = new float[rows];
        float x = pad.Left, y = pad.Top;
        for (int c = 0; c < columns; c++)
            (lefts[c], x) = (x, x + (widths[c] + gap.X));
        for (int r = 0; r < rows; r++)
            (tops[r], y) = (y, y + (heights[r] + gap.Y));
        float[] starts = sideways ? tops : lefts;
        for (int at = 0; at < before.Length; at++) {
            for (int i = at; i >= 0; i--)
                starts[at] += before[i] + (i > 0 ? after[i - 1] : 0);
        }

        foreach (int child in mine) {
            ref Cell cell = ref cells[child];
            cell.Min = new(lefts[cell.Column] + ((widths[cell.Column] - cell.Size.X) / 2), tops[cell.Row] + ((heights[cell.Row] - cell.Size.Y) / 2));
        }
        if (container < 0)
            return new(width, height);
        if (mine.Count == 0)
            (width, height) = (EmptyWidth, EmptyHeight);
        var size = new Vector2(width + pad.Left + pad.Right, height + pad.Top + pad.Bottom);
        if (size.X < items[container].MinWidth) {
            float grow = items[container].MinWidth - size.X;
            foreach (int child in mine)
                cells[child].Min.X += grow / 2;
            size.X = items[container].MinWidth;
        }
        return size;
    }

    /// <summary>
    /// The room beside each column (or row, where the flow runs across) of a container for the labelled links back between two
    /// boxes in it and from a box to itself, so that both stay inside the container and off the label of the link they return.
    /// Mermaid 13 runs every link back 12 px beside the boxes, where its label covers that one and leaves the group. Sets the
    /// links' <see cref="Trunks.Lanes"/>.
    /// </summary>
    private static (float[] Before, float[] After) Beside(Plan plan, int container, float[] breadths, Vector2 gaps, in Insets pad) {
        // More links back than this between two boxes would make the container mostly labels: the rest go where they went.
        const int Most = 3;
        (LayeredGraph graph, _, _, Cell[] cells, Vector2 step, _, _, bool parentFirst, Trunks trunks) = plan;
        bool sideways = step.X != 0;
        (float gap, float space) = sideways ? (gaps.Y, gaps.X) : (gaps.X, gaps.Y);
        ReadOnlySpan<LayeredGraph.Item> items = graph.Items;
        ReadOnlySpan<LayeredGraph.Edge> edges = graph.Edges;
        Dictionary<(int, int), (float Along, float Reach, int Back)>? pairs = null;
        float[] before = [], after = [];
        for (int pass = 0; pass < 2; pass++) {
            foreach ((int e, _, _) in plan.Links[ContainerSlot(container, items.Length)]) {
                (int from, int to) = LaneRanks.Ends(edges[e], parentFirst);
                if (!edges[e].HasLabel || items[from].Parent != container || items[to].Parent != container)
                    continue;
                int at = sideways ? cells[from].Row : cells[from].Column;
                if (at != (sideways ? cells[to].Row : cells[to].Column))
                    continue;
                float ahead = Vector2.Dot(new(cells[to].Column - cells[from].Column, cells[to].Row - cells[from].Row), step);
                (int, int) pair = (Math.Min(from, to), Math.Max(from, to));
                float label = sideways ? edges[e].LabelHeight : edges[e].LabelWidth;
                (float Along, float Reach, int Back) taken = pairs is not null && pairs.TryGetValue(pair, out (float Along, float Reach, int Back) found) ? found : default;
                if (pass == 0) {
                    if (ahead > 0)
                        (pairs ??= [])[pair] = (taken.Along + label + (taken.Along > 0 ? LinkLabels.Gap : 0), 0, 0);
                    continue;
                }
                if (ahead > 0 || taken.Back == Most)
                    continue;
                float half = MathF.Max(Half(from), Half(to));
                // What its label has to clear: the box it goes round or the longer of its two, beside which the middle of the link is,
                // unless that is in the gap between them; then the label of the link there, and that of the last one back.
                float past = 0;
                if (from == to || ahead != -1 || ((MathF.Abs(Length(from) - Length(to)) + (sideways ? edges[e].LabelWidth : edges[e].LabelHeight)) / 2) + LinkLabels.Gap > space / 2)
                    past = half;
                if (taken.Along > 0)
                    past = MathF.Max(past, taken.Along / 2);
                if (taken.Back > 0)
                    past = MathF.Max(past, taken.Reach);
                float lane = MathF.Max(half + CompassRoutes.Stub, past > 0 ? past + LinkLabels.Gap + (label / 2) : 0);
                if (from != to)
                    trunks.Lanes[e] = lane;
                (pairs ??= [])[pair] = (taken.Along, lane + (label / 2), taken.Back + 1);
            }
            if (pairs is null && pass > 0)
                return (before, after);
        }
        (before, after) = (new float[breadths.Length], new float[breadths.Length]);
        foreach (((int one, _), (float along, float reach, _)) in pairs!) {
            int at = sideways ? cells[one].Row : cells[one].Column;
            // The drawing itself has no border to stay inside.
            float half = breadths[at] / 2, near = at > 0 ? gap / 2 : container < 0 ? float.PositiveInfinity : sideways ? pad.Top : pad.Left,
                far = at < breadths.Length - 1 ? gap / 2 : container < 0 ? float.PositiveInfinity : sideways ? pad.Bottom : pad.Right;
            before[at] = MathF.Max(before[at], (along / 2) + LinkLabels.Gap - half - near);
            after[at] = MathF.Max(after[at], MathF.Max(along / 2, reach) + LinkLabels.Gap - half - far);
        }
        return (before, after);

        float Half(int item) {
            return (sideways ? cells[item].Size.Y : cells[item].Size.X) / 2;
        }

        float Length(int item) {
            return sideways ? cells[item].Size.X : cells[item].Size.Y;
        }
    }

    /// <summary>
    /// Each edge from the middle of its source's side to the middle of its target's (Mermaid 13's compass ports, where the ends on
    /// one side share its middle), by the compass route; one that would cross another box, or a cluster holding neither end, by the
    /// grid router round them. Where links share a side and one of them has a label, their trunk splits near that side, so that
    /// the label has a part of its own link to sit on (<see cref="LinkLabels"/>).
    /// </summary>
    private static List<List<Vector2>> Route(LayeredGraph graph, Cell[] cells, Vector2 step, bool parentFirst, Trunks trunks, out Vector2[] labels, out float[] titles) {
        ReadOnlySpan<LayeredGraph.Item> items = graph.Items;
        ReadOnlySpan<LayeredGraph.Edge> edges = graph.Edges;
        PixelRouter.SearchWork work = CompassWork.Left;
        var router = new PixelRouter { Work = work };
        var obstacles = new List<(Vector2 Min, Vector2 Max, int Node, bool Area)>(items.Length);
        for (int i = 0; i < items.Length; i++) {
            Vector2 min = cells[i].Min, max = min + cells[i].Size;
            bool area = items[i].Kind == LayeredGraph.ItemKind.Cluster;
            if (area)
                router.AddArea(min, max);
            else
                router.AddBox(min, max);
            obstacles.Add((min, max, i, area));
        }
        var places = new List<(Vector2 Min, Vector2 Max)>(items.Length);
        foreach ((Vector2 min, Vector2 max, _, _) in obstacles)
            places.Add((min, max));
        var index = new CompassRoutes.Obstacles(places);
        var routes = new List<List<Vector2>>(edges.Length);
        bool any = trunks.Any;
        bool[] fromStart = any ? new bool[edges.Length] : [], leaving = new bool[items.Length], arriving = new bool[items.Length];
        if (any) {
            // How far the links on each side reach either way across the flow, then whether a trunk goes past a labelled one.
            var spread = new (float Low, float High)[items.Length * 2];
            for (int pass = 0; pass < 2; pass++) {
                foreach (LayeredGraph.Edge edge in edges) {
                    (int from, int to) = LaneRanks.Ends(edge, parentFirst);
                    Vector2 across = Side(to, -step) - Side(from, step);
                    float offset = step.X != 0 ? across.Y : across.X;
                    if (pass == 0) {
                        spread[from] = (MathF.Min(spread[from].Low, offset), MathF.Max(spread[from].High, offset));
                        spread[items.Length + to] = (MathF.Min(spread[items.Length + to].Low, -offset), MathF.Max(spread[items.Length + to].High, -offset));
                        continue;
                    }
                    leaving[from] |= edge.HasLabel && Passed(spread[from], offset);
                    arriving[to] |= edge.HasLabel && Passed(spread[items.Length + to], -offset);
                }
            }
        }
        Span<Vector2> points = stackalloc Vector2[6];
        int[] loops = new int[items.Length];
        // Labels whose place is settled with their route.
        Vector2?[] apart = any ? new Vector2?[edges.Length] : [];
        for (int e = 0; e < edges.Length; e++) {
            (int from, int to) = LaneRanks.Ends(edges[e], parentFirst);
            bool turned = from != edges[e].From;
            Vector2 start = Side(from, step), finish = Side(to, -step);
            var s = new CompassRoutes.Port(start, step, cells[from].Min, cells[from].Min + cells[from].Size);
            var t = new CompassRoutes.Port(finish, -step, cells[to].Min, cells[to].Min + cells[to].Size);
            int length = CompassRoutes.Route(in s, in t, points);
            // A link from a box to itself goes round its right side, or below it; each further one goes round the last.
            if (from == to && length == 6) {
                float further = CompassRoutes.Stub * loops[from]++;
                Vector2 aside = Vector2.Normalize(points[2] - points[1]) * further;
                (points[1], points[2]) = (points[1] + (step * further), points[2] + (step * further) + aside);
                (points[3], points[4]) = (points[3] - (step * further) + aside, points[4] - (step * further));
            }
            // A labelled link back runs where its container has made room for it.
            else if (length == 6 && any && trunks.Lanes[e] > 0) {
                float lane = (step.X != 0 ? start.Y : start.X) + trunks.Lanes[e];
                points[2] = step.X != 0 ? new(points[2].X, lane) : new(lane, points[2].Y);
                points[3] = step.X != 0 ? new(points[3].X, lane) : new(lane, points[3].Y);
                apart[e] = (points[2] + points[3]) / 2;
            }
            // A turn between two facing sides, midway: move it to the end the link shares.
            bool splits = leaving[from], joins = arriving[to];
            float stem = trunks.Leaving[from], before = trunks.Arriving[to];
            if (any)
                fromStart[e] = (joins && !splits) != turned;
            if (length == 4 && splits != joins && Vector2.Dot(finish - start, step) > stem + before) {
                Vector2 turn = splits ? start + (step * stem) : finish - (step * before);
                points[1] = step.X != 0 ? new(turn.X, start.Y) : new(start.X, turn.Y);
                points[2] = step.X != 0 ? new(turn.X, finish.Y) : new(finish.X, turn.Y);
            }
            if (CompassRoutes.Clear(points[..length], obstacles, index, start, from, finish, to)) {
                routes.Add([.. points[..length]]);
                if (turned)
                    routes[^1].Reverse();
                continue;
            }
            if (!router.TryRoute(start, step, finish, -step, PixelRouter.Clear, out List<Vector2> round)) {
                round = [.. points[..length]];
                graph.StraightRoutes++;
            }
            routes.Add(round);
            if (any)
                apart[e] = null;
            if (turned)
                routes[^1].Reverse();
        }
        Untangle();
        bool looped = false;
        foreach (LayeredGraph.Edge edge in edges)
            looped |= edge.IsLoop && edge.HasLabel;
        if (!any) {
            labels = looped ? new Vector2[edges.Length] : [];
            for (int e = 0; e < labels.Length; e++)
                labels[e] = PixelRouter.Middle(routes[e]);
            if (looped)
                PlaceLoopLabels(graph, routes, labels, obstacles);
            titles = PlaceTitles(items, places, routes);
            Enter();
            return routes;
        }
        var sizes = new Vector2[edges.Length];
        for (int e = 0; e < edges.Length; e++)
            sizes[e] = edges[e].HasLabel ? new(edges[e].LabelWidth, edges[e].LabelHeight) : Vector2.Zero;
        var boxes = new List<(Vector2 Min, Vector2 Max)>(items.Length);
        foreach ((Vector2 min, Vector2 max, _, bool area) in obstacles) {
            if (!area)
                boxes.Add((min, max));
        }

        var pairs = new (int From, int To)[edges.Length];
        for (int e = 0; e < edges.Length; e++)
            pairs[e] = (edges[e].From, edges[e].To);
        var rects = new (Vector2 Min, Vector2 Max)[items.Length];
        for (int i = 0; i < items.Length; i++)
            rects[i] = (obstacles[i].Min, obstacles[i].Max);
        LinkLabels.Separate(routes, pairs, sizes, rects, apart, stacked: true);
        // A loop stays where it nests in the next one: its label has its place first, and the others keep off it.
        Vector2[] own = looped ? new Vector2[edges.Length] : [];
        if (looped)
            PlaceLoopLabels(graph, routes, own, obstacles);
        for (int e = 0; e < own.Length; e++) {
            if (!OnLoop(edges[e], routes[e], obstacles))
                continue;
            boxes.Add((own[e] - (sizes[e] / 2), own[e] + (sizes[e] / 2)));
            sizes[e] = Vector2.Zero;
        }
        LinkLabels.Detach(routes, sizes, boxes, apart);
        titles = PlaceTitles(items, places, routes);
        // A label keeps off the groups' titles too; a line may cross them.
        for (int i = 0; i < items.Length; i++) {
            float title = TitleWidth(items[i]);
            if (title <= 0)
                continue;
            float top = rects[i].Min.Y;
            boxes.Add((new(titles[i] - (title / 2), top), new(titles[i] + (title / 2), top + items[i].Insets.Top)));
        }
        labels = LinkLabels.Place(routes, sizes, boxes, fromStart, apart, out _);
        for (int e = 0; e < own.Length; e++) {
            if (OnLoop(edges[e], routes[e], obstacles))
                labels[e] = own[e];
        }

        Enter();
        return routes;

        // Lines on or close beside each other are taken apart, now that all are known.
        void Untangle() {
            var tangles = new CompassRoutes.Tangles(routes, obstacles, index);
            // First where that takes no bend more: of two on one track either may move.
            for (int i = 0; i < routes.Count * 2 && !tangles.Spent; i++) {
                int e = i % routes.Count;
                ref readonly LayeredGraph.Edge edge = ref graph.Edges[e];
                if (edge.From == edge.To || (any && apart[e] is not null) || !tangles.Tangled(e))
                    continue;
                // A route runs from its edge's first end, which a parent-first graph may have on the near side.
                Vector2 way = LaneRanks.Ends(edge, parentFirst).From == edge.From ? step : -step;
                CompassRoutes.Port s = Port(edge.From, way), t = Port(edge.To, -way);
                tangles.Part(e, edge.From, edge.To, in s, in t, Face(edge.From, in s), Face(edge.To, in t), bend: i >= routes.Count);
            }
            // An end that has moved and is alone on its side goes back to the middle where that costs nothing.
            Dictionary<(int Item, bool Leaving), int>? ends = null;
            for (int e = 0; e < routes.Count && !tangles.Spent; e++) {
                ref readonly LayeredGraph.Edge edge = ref graph.Edges[e];
                if (edge.From == edge.To || (any && apart[e] is not null))
                    continue;
                bool ahead = LaneRanks.Ends(edge, parentFirst).From == edge.From;
                Vector2 way = ahead ? step : -step;
                for (int end = 0; end < 2; end++) {
                    (int item, Vector2 side) = end == 0 ? (edge.From, Side(edge.From, way)) : (edge.To, Side(edge.To, -way));
                    if (Vector2.DistanceSquared(end == 0 ? routes[e][0] : routes[e][^1], side) < 0.25f)
                        continue;
                    if ((ends ??= Ends())[(item, ahead == (end == 0))] == 1)
                        tangles.Center(e, edge.From, edge.To, end == 0, side);
                }
            }
        }

        // How many links meet each box on the side the flow leaves by, and on the one it comes in by.
        Dictionary<(int Item, bool Leaving), int> Ends() {
            var ends = new Dictionary<(int, bool), int>(graph.Items.Length * 2);
            foreach (LayeredGraph.Edge edge in graph.Edges) {
                (int from, int to) = LaneRanks.Ends(edge, parentFirst);
                CollectionsMarshal.GetValueRefOrAddDefault(ends, (from, true), out _)++;
                CollectionsMarshal.GetValueRefOrAddDefault(ends, (to, false), out _)++;
            }
            return ends;
        }

        CompassRoutes.Port Port(int item, Vector2 way) {
            return new(Side(item, way), way, cells[item].Min, cells[item].Min + cells[item].Size);
        }

        // Where an end may move to (compass.ts face): along a group's whole side, on a box as far to either side as it is high over its middle, and
        // no farther than the middle two thirds of its side: near a diamond's corner a line seems to meet the next side.
        CompassRoutes.Port Face(int item, in CompassRoutes.Port port) {
            if (graph.Items[item].Kind != LayeredGraph.ItemKind.Node)
                return port;
            Vector2 middle = (port.Min + port.Max) / 2, size = port.Max - port.Min;
            // A box so low that two thirds of its side leave no room for two lines beside each other takes all of it.
            Vector2 half = new(MathF.Min(size.Y / 2, size.X / 3), size.Y / (size.Y < CompassRoutes.Stub * 4 ? 2 : 3));
            return port with { Min = middle - half, Max = middle + half };
        }

        // An end moved off the middle of its box's side may face a slope or a curve, which starts farther in than the box: it runs on to the
        // middle of the box, and the drawing cuts it where it meets the outline.
        void Enter() {
            for (int e = 0; e < routes.Count; e++) {
                ref readonly LayeredGraph.Edge edge = ref graph.Edges[e];
                if (edge.From == edge.To)
                    continue;
                List<Vector2> route = routes[e];
                route[0] = Inside(edge.From, route[0]);
                route[^1] = Inside(edge.To, route[^1]);
            }
        }

        Vector2 Inside(int item, Vector2 end) {
            Vector2 middle = cells[item].Min + (cells[item].Size / 2);
            bool flat = step.X != 0;
            if (graph.Items[item].Kind != LayeredGraph.ItemKind.Node || MathF.Abs(flat ? end.Y - middle.Y : end.X - middle.X) < 0.5f)
                return end;
            return flat ? new(middle.X, end.Y) : new(end.X, middle.Y);
        }

        static bool Passed((float Low, float High) spread, float offset) {
            return (offset > -0.5f && spread.High > offset + 0.5f) || (offset < 0.5f && spread.Low < offset - 0.5f);
        }

        Vector2 Side(int item, Vector2 way) {
            return cells[item].Min + (cells[item].Size / 2) + (way * cells[item].Size / 2);
        }
    }

    /// <summary>How far in from its group's left border a title starts, and the room it keeps from a line that comes down there and from the right border (metrics.ts).</summary>
    private const float TitleLeft = 10, TitleClear = 6, TitleRight = 4;

    /// <summary>The width of a group's title; 0 where it has none.</summary>
    private static float TitleWidth(in LayeredGraph.Item item) => item.Kind == LayeredGraph.ItemKind.Cluster ? item.Title ?? (item.MinWidth - item.Insets.Left - item.Insets.Right) : 0;

    /// <summary>
    /// The middle of each group's title across: at the group's left, or after the lines that come down there where it has the
    /// room (compass.ts <c>groupBox</c>). Not a number for a group without a title.
    /// </summary>
    private static float[] PlaceTitles(ReadOnlySpan<LayeredGraph.Item> items, List<(Vector2 Min, Vector2 Max)> rects, List<List<Vector2>> routes) {
        float[] titles = new float[items.Length];
        titles.AsSpan().Fill(float.NaN);
        bool any = false;
        foreach (ref readonly LayeredGraph.Item item in items)
            any |= TitleWidth(item) > 0;
        if (!any)
            return titles;
        // The runs that go up or down, by where they are across.
        List<(float X, float Top, float Bottom)> runs = [];
        foreach (List<Vector2> route in routes) {
            for (int p = 1; p < route.Count; p++) {
                (Vector2 a, Vector2 b) = (route[p - 1], route[p]);
                if (a.Y != b.Y)
                    runs.Add((a.X, MathF.Min(a.Y, b.Y), MathF.Max(a.Y, b.Y)));
            }
        }
        Span<(float X, float Top, float Bottom)> sorted = CollectionsMarshal.AsSpan(runs);
        sorted.Sort(static (a, b) => a.X.CompareTo(b.X));
        for (int i = 0; i < titles.Length; i++) {
            float width = TitleWidth(items[i]);
            if (width <= 0)
                continue;
            (Vector2 min, Vector2 max) = rects[i];
            float low = min.Y + items[i].Insets.Top, start = min.X + TitleLeft;
            for (int r = After(sorted, min.X); r < sorted.Length && sorted[r].X < max.X && sorted[r].X - TitleClear - start < width; r++) {
                if (sorted[r].Top < low && sorted[r].Bottom > min.Y)
                    start = MathF.Max(start, sorted[r].X + TitleClear);
            }
            if (start + width > max.X - TitleRight)
                start = min.X + TitleLeft;
            titles[i] = start + (width / 2);
        }
        return titles;

        // The first run right of a place.
        static int After(ReadOnlySpan<(float X, float Top, float Bottom)> runs, float x) {
            int first = 0, count = runs.Length;
            while (count > 0) {
                int half = count / 2;
                (first, count) = runs[first + half].X <= x ? (first + half + 1, count - half - 1) : (first, half);
            }
            return first;
        }
    }

    /// <summary>Whether a link is a labelled one from a box, not a group, to itself, drawn round its side.</summary>
    private static bool OnLoop(in LayeredGraph.Edge edge, List<Vector2> route, List<(Vector2 Min, Vector2 Max, int Node, bool Area)> obstacles) =>
        edge.IsLoop && edge.HasLabel && route.Count == 6 && !obstacles[edge.From].Area;

    /// <summary>
    /// Places the labels of links from a box to itself: in the middle of the longest level run where that holds the label, as
    /// Mermaid 13 does (core layout/compass/compass.ts <c>placeLabel</c>), and off any box. Where another label or line is there, as
    /// with a second link of the same box, on the side, or past the line; Mermaid 13 draws one label over the other.
    /// </summary>
    private static void PlaceLoopLabels(LayeredGraph graph, List<List<Vector2>> routes, Vector2[] labels, List<(Vector2 Min, Vector2 Max, int Node, bool Area)> obstacles) {
        ReadOnlySpan<LayeredGraph.Edge> edges = graph.Edges;
        var places = new Vector2[4];
        // Each try looks at every box and line; past this many, labels go where Mermaid 13 puts them.
        long work = 20_000_000;
        for (int e = 0; e < edges.Length; e++) {
            ref readonly LayeredGraph.Edge edge = ref edges[e];
            if (!OnLoop(edge, routes[e], obstacles))
                continue;
            (Vector2 min, Vector2 max, _, _) = obstacles[edge.From];
            List<Vector2> route = routes[e];
            Vector2 half = new Vector2(edge.LabelWidth, edge.LabelHeight) / 2, gap = new(CompassRoutes.Stub / 2);
            int count = 0, level = -1;
            for (int i = 1; i < route.Count; i++) {
                if (MathF.Abs(route[i].Y - route[i - 1].Y) < 0.01f && (level < 0 || Length(i) > Length(level) + 0.01f))
                    level = i;
            }

            Vector2 run = (route[2] + route[3]) / 2;
            if (level > 0 && Length(level) >= edge.LabelWidth + 8) {
                Vector2 middle = (route[level] + route[level - 1]) / 2;
                bool below = middle.Y > (min.Y + max.Y) / 2;
                places[count++] = OffBox(middle, below);
                places[count++] = middle with { Y = below ? middle.Y + half.Y + gap.Y : middle.Y - half.Y - gap.Y };
            }
            bool upright = MathF.Abs(route[2].X - route[3].X) < 0.01f;
            places[count++] = upright ? run with { X = MathF.Max(run.X, max.X + half.X + gap.X) } : OffBox(run, below: true);
            places[count++] = upright ? run with { X = MathF.Max(run.X, max.X) + half.X + gap.X } : run with { Y = MathF.Max(run.Y, max.Y) + half.Y + gap.Y };
            // Clear of all, else clear of the boxes and labels, else as Mermaid 13.
            labels[e] = places[0];
            for (int at = 0; at < count * 2 && work > 0; at++) {
                Vector2 place = places[at % count];
                if (Free(place - half, place + half, e, lines: at < count)) {
                    labels[e] = place;
                    break;
                }
            }

            float Length(int i) {
                return MathF.Abs(route[i].X - route[i - 1].X) + MathF.Abs(route[i].Y - route[i - 1].Y);
            }

            Vector2 OffBox(Vector2 place, bool below) {
                return place with { Y = below ? MathF.Max(place.Y, max.Y + half.Y + (gap.Y / 2)) : MathF.Min(place.Y, min.Y - half.Y - (gap.Y / 2)) };
            }
        }

        bool Free(Vector2 low, Vector2 high, int e, bool lines) {
            ReadOnlySpan<LayeredGraph.Edge> all = graph.Edges;
            work -= obstacles.Count + (all.Length * 6);
            foreach ((Vector2 min, Vector2 max, _, bool area) in obstacles) {
                if (!area && Meets(low, high, min, max))
                    return false;
            }

            for (int i = 0; i < all.Length; i++) {
                if (i == e)
                    continue;
                // The other labels have no place yet.
                Vector2 other = new Vector2(all[i].LabelWidth, all[i].LabelHeight) / 2;
                if (i < e && OnLoop(all[i], routes[i], obstacles) && Meets(low, high, labels[i] - other, labels[i] + other))
                    return false;
                for (int k = 1; lines && k < routes[i].Count; k++) {
                    if (Meets(low, high, Vector2.Min(routes[i][k - 1], routes[i][k]), Vector2.Max(routes[i][k - 1], routes[i][k])))
                        return false;
                }
            }
            return true;
        }

        static bool Meets(Vector2 low, Vector2 high, Vector2 min, Vector2 max) {
            return low.X < max.X && high.X > min.X && low.Y < max.Y && high.Y > min.Y;
        }
    }
}
