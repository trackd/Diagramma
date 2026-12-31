using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Swimlanes;

/// <summary>
/// What the lane layout asks of an item besides its size: a group's room round its members and its title's size, and a node's outline.
/// <paramref name="Header"/> is how far down a lane's title goes where the type draws it at the top in every direction, null for a lane's own band.
/// </summary>
internal readonly record struct LaneItem(Insets Padding, Vector2 Title, LaneShape Shape, bool DrawsBox, float? Header = null, bool Region = false);

/// <summary>A graph laid out in lanes, from its top left corner on.</summary>
internal sealed class LaneDrawing {
    /// <summary>The middle and the size of every item.</summary>
    internal required Vector2[] At { get; init; }
    internal required Vector2[] Sizes { get; init; }
    /// <summary>A lane's title band, and where a nested group's title goes.</summary>
    internal required (Vector2 Min, Vector2 Max)?[] Titles { get; init; }
    /// <summary>The middle of each edge's label.</summary>
    internal required Vector2[] Labels { get; init; }
    internal required List<List<Vector2>> Routes { get; init; }
    /// <summary>The lane of the nodes in no group, if there are any.</summary>
    internal required (Vector2 Min, Vector2 Max, Vector2 TitleEnd)? Loose { get; init; }
    /// <summary>The lanes as drawn from the first on, -1 for the one of the nodes in no group.</summary>
    internal required int[] Lanes { get; init; }
    internal required Vector2 Size { get; init; }
}

internal sealed partial class LaneLayout {
    /// <summary>
    /// Lays a graph out in lanes, its topmost clusters, as Mermaid 13 does (core/src/layout/swimlane/adapter.ts and swimlane.ts):
    /// from floats to double and back only here. <paramref name="names"/> gives a lane's name, which the search for a lane order
    /// reads, and <paramref name="byName"/> compares two items' names, which decides between equal nodes. Sideways and <paramref name="tight"/>, ranks lie no further apart than their boxes need, where Mermaid lets them
    /// grow with how much wider than tall the boxes are. <paramref name="labelSizes"/> stand for the sizes of the edges' labels, zero for none.
    /// The groups in the lanes of <paramref name="whole"/> stay together: those where a group's frame would hold what is not in it, as one does in Mermaid.
    /// <paramref name="spread"/> puts the lanes so far apart that each holds all of its groups' frames,
    /// and <paramref name="loops"/> keeps room between two groups for the loops at their boxes.
    /// </summary>
    internal static LaneDrawing Arrange(LayeredGraph graph, ReadOnlySpan<LaneItem> facts, FlowDirection direction, float nodeGap, float rankGap,
        LaneTuning tuning, Func<int, string> names, Comparison<int> byName, bool parentFirst = false, bool tight = false, Vector2[]? labelSizes = null, SortedSet<int>? whole = null, bool spread = false, bool loops = false) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        int count = graph.Items.Length, edgeCount = graph.Edges.Length;
        bool sideways = direction is FlowDirection.Right or FlowDirection.Left;
        bool[] holds = new bool[count];
        foreach (LayeredGraph.Item item in graph.Items) {
            if (item.Parent >= 0)
                holds[item.Parent] = true;
        }
        // A nested group with nothing in it takes part as a node the size of its room and title.
        LayeredGraph ranked = graph;
        for (int i = 0; i < count; i++) {
            if (IsHollow(graph, i, holds)) {
                ranked = WithNodesFor(graph, facts, holds);
                break;
            }
        }

        int[] itemRanks = LaneRanks.Compute(ranked, count, edgeCount, out bool[] closing, parentFirst, (tuning & LaneTuning.CrossLaneRanks) != 0, direction == FlowDirection.Right, byName);
        if (graph.LaneRanks is { } given)
            itemRanks = given;
        LaneRegions.Stack(ranked, facts, itemRanks, closing, whole);
        int[] lanes = Lanes(ranked, edgeCount, (tuning & LaneTuning.AutomaticOrder) != 0, names, out bool loose);

        // Mermaid's order: the groups from the last and innermost to the first, the nodes, the lane of the loose ones, the labels.
        int[] depths = new int[count];
        var order = new List<int>(count);
        for (int i = 0; i < count; i++) {
            for (int p = graph.Items[i].Parent; p >= 0; p = graph.Items[p].Parent)
                depths[i]++;
            LaneWork.Spend(depths[i]);
            if (IsGroup(ranked, i))
                order.Add(i);
        }
        LaneGeometry.Span(order).Sort((a, b) => depths[a] != depths[b] ? depths[b].CompareTo(depths[a]) : b.CompareTo(a));
        for (int i = 0; i < count; i++) {
            if (!IsGroup(ranked, i))
                order.Add(i);
        }

        int[] placeOf = new int[count];
        for (int i = 0; i < count; i++)
            placeOf[order[i]] = i;
        // An empty lane has no place while the others are laid out and the links are routed. One that a link leads to gets a member
        // that is not drawn, or the link would end somewhere in another lane, as Mermaid's does.
        var linked = new HashSet<int>();
        foreach (ref readonly LayeredGraph.Edge edge in graph.Edges) {
            if (edge.From == edge.To)
                continue;
            if (IsEmptyLane(edge.From))
                linked.Add(placeOf[edge.From]);
            if (IsEmptyLane(edge.To))
                linked.Add(placeOf[edge.To]);
        }
        int looseAt = loose ? count : -1, member = count + (loose ? 1 : 0), nodeCount = member + linked.Count, labels = 0;
        for (int e = 0; e < edgeCount; e++)
            labels += LabelSize(e) != Vector2.Zero ? 1 : 0;
        var nodes = new LaneNode[nodeCount + labels];
        int[] ranks = new int[nodes.Length];
        for (int i = 0; i < count; i++) {
            LayeredGraph.Item item = ranked.Items[order[i]];
            LaneItem fact = facts[order[i]];
            bool group = IsGroup(ranked, order[i]);
            Insets pad = fact.Padding;
            nodes[i] = new() {
                Group = group,
                Width = group ? 0 : Exact(item.Width),
                Height = group ? 0 : Exact(item.Height),
                Parent = item.Parent >= 0 ? placeOf[item.Parent] : group ? -1 : looseAt,
                Shape = fact.Shape,
                DrawsBox = fact.DrawsBox,
                Padding = Exact(Math.Max(pad.Left, pad.Right)),
                Inset = group ? new(Exact(pad.Left), Exact(pad.Top), Exact(pad.Right), Exact(pad.Bottom)) : null,
                TitleSize = group && fact.Title != Vector2.Zero ? (Exact(fact.Title.X), Exact(fact.Title.Y)) : null,
            };
            ranks[i] = itemRanks[order[i]];
        }
        if (loose)
            nodes[looseAt] = new() { Group = true, Parent = -1, Padding = 20 };
        foreach (int lane in linked)
            nodes[member++] = new() { Parent = lane, Width = 1, Height = 1, DrawsBox = true };
        for (int i = 0; i < nodeCount; i++)
            nodes[i].Lane = nodes[i].Parent < 0 ? i : nodes[i].Parent;
        // Outer groups come later in the order, the loose nodes' lane last: from the back each parent knows its lane already.
        for (int i = nodeCount - 1; i >= 0; i--) {
            if (nodes[i].Group && nodes[i].Parent >= 0)
                nodes[i].Lane = nodes[nodes[i].Parent].Lane;
        }

        for (int i = 0; i < nodeCount; i++) {
            if (!nodes[i].Group)
                nodes[i].Lane = nodes[nodes[i].Parent].Lane;
        }

        var edges = new LaneEdge[edgeCount];
        var routes = new List<LanePoint>[edgeCount];
        for (int e = 0, next = nodeCount; e < edgeCount; e++) {
            ref readonly LayeredGraph.Edge edge = ref graph.Edges[e];
            int from = placeOf[edge.From], to = placeOf[edge.To], label = -1;
            if (LabelSize(e) is var size && size != Vector2.Zero) {
                label = next++;
                int parent = Container(nodes, Container(nodes, from) != Container(nodes, to) ? to : from);
                // The label of a link that enters a region or a whole group from outside is in none, or it would stretch that one over the next.
                for (int g = parent; g >= 0; g = nodes[g].Parent) {
                    if (g < count && (facts[order[g]].Region || (nodes[g].Parent >= 0 && whole?.Contains(order[nodes[g].Lane]) == true)) && !IsIn(from, g))
                        parent = nodes[g].Parent;
                }

                nodes[label] = new() { Label = true, Width = Exact(size.X), Height = Exact(size.Y), Parent = parent, Lane = nodes[parent].Lane };
            }
            edges[e] = new(from, to, label);
            routes[e] = [];
        }
        int[] laneNodes = new int[lanes.Length];
        for (int i = 0; i < lanes.Length; i++)
            laneNodes[i] = lanes[i] < 0 ? looseAt : placeOf[lanes[i]];

        // One layout serves a thread's ordinary drawings; what a large one grew it to is not kept.
        LaneLayout layout = t_layout ?? new();
        t_layout = null;
        (layout._placer.KeepApart, layout._passes.KeepApart, layout._placer.Spread, layout._placer.RoomForLoops, layout._placer.MostStretch) = (true, true, spread, loops, tight ? TightStretch(nodes, rankGap) : double.PositiveInfinity);
        layout._finish.KeepApart = true;
        long steps = LaneWork.Spent;
        bool apart = layout.Run(nodes, nodes.Length, edges, edgeCount, ranks, laneNodes, Keys(nodes, nodeCount, edges, ranks, laneNodes, closing), closing,
            Exact(nodeGap), Exact(rankGap), direction, routes, (placed, routed) => {
                if (routed) {
                    if (loops || !LaneWork.Affords(LaneWork.Spent - steps))
                        return true;
                    NoteMixed(placed, count, static _ => true, _ => loops = true);
                    return !loops;
                }
                // A whole lane stays so, and spread ones too: in the second go only something else can be found, for the third all is set.
                SortedSet<int> mixed = [];
                NoteMixed(placed, count, node => whole?.Contains(order[node]) != true, lane => mixed.Add(order[lane]));
                bool wide = !spread && !AreWithin(placed, count);
                if (mixed.Count == 0 && !wide)
                    return true;
                if (whole is not null || spread) {
                    wide = true;
                    for (int i = 0; i < count; i++) {
                        if (IsGroup(ranked, i) && ranked.Items[i].Parent < 0)
                            mixed.Add(i);
                    }
                }
                if (mixed.Count > 0)
                    whole = mixed;
                spread |= wide;
                return false;
            });
        if (nodes.Length + edgeCount <= MostKept)
            t_layout = layout;
        if (!apart)
            return Arrange(graph, facts, direction, nodeGap, rankGap, tuning, names, byName, parentFirst, tight, labelSizes, whole, spread, loops);
        PlaceEmptyLanes(nodes, laneNodes, routes, sideways);
        for (int e = 0; e < edgeCount; e++)
            RouteUnrouted(nodes, edges[e], routes[e], !sideways);
        if (labelSizes is not null)
            TrimLanes(graph, nodes, edges, routes, laneNodes, labelSizes, sideways);
        for (int e = 0; e < edgeCount; e++) {
            LaneRect? label = edges[e].Label >= 0 ? nodes[edges[e].Label].Rect : null;
            StopAtTitle(routes[e], nodes[edges[e].To], label, facts[graph.Edges[e].To].Header);
            if (!nodes[edges[e].From].Group)
                continue;
            routes[e].Reverse();
            StopAtTitle(routes[e], nodes[edges[e].From], label, facts[graph.Edges[e].From].Header);
            routes[e].Reverse();
            if (edges[e].From == edges[e].To)
                RoomForArrow(nodes, edges[e], routes[e]);
        }
        return Drawing(nodes, edges, routes, placeOf, lanes, looseAt);

        bool IsIn(int node, int group) {
            LaneWork.Spend(1);
            while (node >= 0 && node != group)
                node = nodes[node].Parent;
            return node >= 0;
        }

        bool IsEmptyLane(int item) {
            return ranked.Items[item].Parent < 0 && !holds[item] && IsGroup(ranked, item);
        }

        Vector2 LabelSize(int edge) {
            return labelSizes is not null ? labelSizes[edge] : graph.Edges[edge].HasLabel ? new(graph.Edges[edge].LabelWidth, graph.Edges[edge].LabelHeight) : default;
        }
    }

    /// <summary>Whether every box and nested group lies in its own lane.</summary>
    private static bool AreWithin(LaneNode[] nodes, int count) {
        for (int i = 0; i < count; i++) {
            if (nodes[i].Parent < 0 || !nodes[i].HasSize)
                continue;
            (LaneRect box, LaneRect lane) = (nodes[i].Rect, nodes[nodes[i].Lane].Rect);
            if (box.Left < lane.Left - 1 || box.Right > lane.Right + 1 || box.Top < lane.Top - 1 || box.Bottom > lane.Bottom + 1)
                return false;
        }
        return true;
    }

    /// <summary>Notes each lane, of those asked for, where a nested group's frame covers a box or a group that is not in it.</summary>
    private static void NoteMixed(LaneNode[] nodes, int count, Func<int, bool> asked, Action<int> note) {
        // By lane, the nested groups and then the boxes. Mermaid's order has the groups first.
        var lanes = new Dictionary<int, List<int>>();
        for (int i = 0; i < count; i++) {
            if (nodes[i].Group && nodes[i].Parent >= 0 && asked(nodes[i].Lane))
                (CollectionsMarshal.GetValueRefOrAddDefault(lanes, nodes[i].Lane, out _) ??= []).Add(i);
        }

        if (lanes.Count == 0)
            return;
        var groups = new Dictionary<int, int>();
        foreach ((int lane, List<int> nested) in lanes)
            groups[lane] = nested.Count;
        for (int i = 0; i < count; i++) {
            if (!nodes[i].Group && lanes.TryGetValue(nodes[i].Lane, out List<int>? there))
                there.Add(i);
        }
        // The items in order from each group on, all in it right after it, so that a look at two places tells what is in what. Groups
        // come before those they are in, and after them the boxes.
        (int[]? sizes, int[]? places) = (new int[nodes.Length], new int[nodes.Length]);
        for (int i = count - 1; i >= 0; i--) {
            if (!nodes[i].Group && nodes[i].Parent >= 0)
                sizes[nodes[i].Parent]++;
        }

        for (int i = 0; i < count; i++) {
            if (nodes[i].Group && nodes[i].Parent >= 0)
                sizes[nodes[i].Parent] += sizes[i] + 1;
        }

        int[] free = new int[nodes.Length];
        for (int i = count - 1, next = 0; i >= 0; i--) {
            if (nodes[i].Group)
                Place(i, ref nodes[i].Parent >= 0 ? ref free[nodes[i].Parent] : ref next);
        }

        for (int i = 0; i < count; i++) {
            if (!nodes[i].Group && nodes[i].Parent >= 0)
                Place(i, ref free[nodes[i].Parent]);
        }

        foreach ((int lane, List<int> all) in lanes) {
            bool mixed = false;
            for (int i = 0; i < groups[lane] && !mixed; i++) {
                LaneWork.Spend(all.Count - i);
                LaneRect frame = nodes[all[i]].Rect;
                for (int j = i + 1; j < all.Count && !mixed; j++) {
                    LaneRect box = nodes[all[j]].Rect;
                    mixed = box.Left < frame.Right - 1 && box.Right > frame.Left + 1 && box.Top < frame.Bottom - 1 && box.Bottom > frame.Top + 1
                        && !IsWithin(all[j], all[i]) && !IsWithin(all[i], all[j]);
                }
            }
            if (mixed)
                note(lane);
        }

        void Place(int item, ref int next) {
            places[item] = next;
            next += sizes[item] + 1;
            free[item] = places[item] + 1;
        }

        bool IsWithin(int node, int group) {
            LaneWork.Spend(1);
            return places[node] >= places[group] && places[node] <= places[group] + sizes[group];
        }
    }

    /// <summary>A size as it was before it became a float, so that what Mermaid finds equal, or on a line, is so here: 40.1, not 40.09999847.</summary>
    private static double Exact(float size) => Math.Round(size, 4);

    [ThreadStatic]
    private static LaneLayout? t_layout;

    private const int MostKept = 256;

    /// <summary>The stretch that leaves the rank gap between boxes that are all as wide as they are on the average.</summary>
    private static double TightStretch(LaneNode[] nodes, double rankGap) {
        double width = 0;
        int steps = 0;
        foreach (ref readonly LaneNode node in nodes.AsSpan()) {
            if (!node.Group && !node.Label)
                (width, steps) = (width + node.Width, steps + 1);
        }

        return width > 0 ? 1 + (rankGap * steps / width) : 1;
    }

    private static bool IsGroup(LayeredGraph graph, int item) => graph.Items[item].Kind == LayeredGraph.ItemKind.Cluster;

    private static bool IsHollow(LayeredGraph graph, int item, bool[] holds) => IsGroup(graph, item) && graph.Items[item].Parent >= 0 && !holds[item];

    private static int Container(LaneNode[] nodes, int node) => nodes[node].Parent >= 0 ? nodes[node].Parent : node;

    private static LayeredGraph WithNodesFor(LayeredGraph graph, ReadOnlySpan<LaneItem> facts, bool[] holds) {
        var copy = new LayeredGraph();
        for (int i = 0; i < graph.Items.Length; i++) {
            LayeredGraph.Item item = graph.Items[i];
            Insets pad = facts[i].Padding;
            if (IsHollow(graph, i, holds))
                copy.AddNode(pad.Left + pad.Right + facts[i].Title.X, MathF.Max(pad.Top, facts[i].Title.Y) + pad.Bottom, item.Parent);
            else if (item.Kind == LayeredGraph.ItemKind.Cluster)
                copy.AddCluster(item.Insets, item.MinWidth, item.Direction, item.Parent);
            else
                copy.AddNode(item.Width, item.Height, item.Parent);
        }
        foreach (LayeredGraph.Edge edge in graph.Edges)
            copy.AddEdge(edge.From, edge.To, edge.LabelWidth, edge.LabelHeight, edge.Length);
        return copy;
    }

    /// <summary>The lanes as written, the one of the nodes in no group first; or in <see cref="LaneOrdering"/>'s order.</summary>
    private static int[] Lanes(LayeredGraph graph, int edgeCount, bool ordered, Func<int, string> names, out bool loose) {
        loose = false;
        var lanes = new List<int>();
        var holds = new HashSet<int>();
        for (int i = 0; i < graph.Items.Length; i++) {
            if (IsGroup(graph, i)) {
                if (graph.Items[i].Parent < 0)
                    lanes.Add(i);
            }
            else if (LaneRanks.Lane(graph.Items, i) is >= 0 and int lane) {
                holds.Add(lane);
            }
            else {
                loose = true;
            }
        }
        if (loose)
            lanes.Insert(0, -1);
        int[] written = [.. lanes];
        if (!ordered)
            return written;
        bool[] empty = new bool[written.Length];
        string[] texts = new string[written.Length];
        for (int i = 0; i < written.Length; i++)
            (empty[i], texts[i]) = written[i] < 0 ? (false, LaneOrdering.DefaultLane) : (!holds.Contains(written[i]), names(written[i]));
        if (LaneOrdering.Order(graph, edgeCount, written, empty, texts) is not { } order)
            return written;
        for (int i = 0; i < order.Length; i++)
            lanes[i] = written[order[i]];
        return [.. lanes];
    }

    /// <summary>
    /// The order of the nodes that share a rank and lane, as they only do under <see cref="LaneTuning.CrossLaneRanks"/>: by where
    /// the nodes that lead to them stand, rank after rank. Simpler than Mermaid's ordering, which sweeps back and forth.
    /// </summary>
    private static int[] Keys(LaneNode[] nodes, int nodeCount, LaneEdge[] edges, int[] ranks, ReadOnlySpan<int> lanes, bool[] closing) {
        int[] keys = new int[nodes.Length];
        for (int i = 0; i < keys.Length; i++)
            keys[i] = i;
        int[] column = new int[nodes.Length];
        for (int i = 0; i < lanes.Length; i++)
            column[lanes[i]] = i;
        var steps = new List<int>();
        for (int i = 0; i < nodeCount; i++) {
            if (!nodes[i].Group)
                steps.Add(i);
        }

        Span<int> sorted = LaneGeometry.Span(steps);
        sorted.Sort((a, b) => ranks[a] != ranks[b] ? ranks[a].CompareTo(ranks[b]) : nodes[a].Lane != nodes[b].Lane ? column[nodes[a].Lane].CompareTo(column[nodes[b].Lane]) : a.CompareTo(b));
        bool shared = false;
        for (int i = 1; i < sorted.Length && !shared; i++)
            shared = ranks[sorted[i]] == ranks[sorted[i - 1]] && nodes[sorted[i]].Lane == nodes[sorted[i - 1]].Lane;
        if (!shared)
            return keys;
        var pulls = new (double Sum, int Count)[nodes.Length];
        var leaving = new List<int>?[nodes.Length];
        for (int e = 0; e < edges.Length; e++) {
            if (!closing[e])
                (leaving[edges[e].From] ??= []).Add(edges[e].To);
        }

        for (int first = 0, next; first < sorted.Length; first = next) {
            for (next = first + 1; next < sorted.Length && ranks[sorted[next]] == ranks[sorted[first]] && nodes[sorted[next]].Lane == nodes[sorted[first]].Lane; next++) { }
            Span<int> row = sorted[first..next];
            row.Sort((a, b) => Pull(a) is var x && Pull(b) is var y && x != y ? x.CompareTo(y) : a.CompareTo(b));
            for (int i = 0; i < row.Length; i++) {
                keys[row[i]] = i;
                double at = column[nodes[row[i]].Lane] + ((i + 1.0) / (row.Length + 1));
                foreach (int to in leaving[row[i]] ?? [])
                    pulls[to] = (pulls[to].Sum + at, pulls[to].Count + 1);
            }
        }
        return keys;

        double Pull(int node) {
            return pulls[node].Count == 0 ? column[nodes[node].Lane] : pulls[node].Sum / pulls[node].Count;
        }
    }

    /// <summary><c>placeEmptyLanes</c>: lanes with nothing in them stand between their neighbours, as wide as their titles.</summary>
    private static void PlaceEmptyLanes(LaneNode[] nodes, ReadOnlySpan<int> lanes, List<LanePoint>[] routes, bool sideways) {
        int placed = -1;
        double band = 36;
        bool all = true;
        foreach (int lane in lanes) {
            if (nodes[lane].HasSize)
                placed = placed < 0 ? lane : placed;
            else
                all = false;
            if (nodes[lane].TitleSize is { } title)
                band = Math.Max(band, Math.Max(21, title.Height) + 15);
        }
        if (all)
            return;
        // Along the flow, and the border the next lane begins at.
        double length = placed < 0 ? 72 + (sideways ? band : 0) : sideways ? nodes[placed].Width : nodes[placed].Height;
        double middle = placed < 0 ? length / 2 : sideways ? nodes[placed].X : nodes[placed].Y;
        double at = placed < 0 ? 0 : sideways ? nodes[placed].Rect.Top : nodes[placed].Rect.Left;
        foreach (int lane in lanes) {
            if (nodes[lane].HasSize) {
                at = sideways ? nodes[lane].Rect.Bottom : nodes[lane].Rect.Right;
                continue;
            }
            double pad = Math.Max(nodes[lane].Padding, 20), size = (nodes[lane].TitleSize?.Width ?? 0) + (2 * pad);
            LaneWork.Spend(nodes.Length + routes.Length);
            LaneFinish.ShiftBeyond(nodes, routes, !sideways, at, size);
            ref LaneNode node = ref nodes[lane];
            (node.X, node.Y, node.Width, node.Height) = sideways ? (middle, at + (size / 2), length, size) : (at + (size / 2), middle, size, length);
            LaneRect box = node.Rect;
            node.Title = sideways ? box with { Right = box.Left + band } : box with { Bottom = box.Top + Math.Max(21, node.TitleSize?.Height ?? 0) };
            at += size;
        }
    }

    /// <summary>A plain line for an edge the router leaves out: one between a group and what is in it, or at an empty lane (placeholderRoutes.ts).</summary>
    private static void RouteUnrouted(LaneNode[] nodes, LaneEdge edge, List<LanePoint> route, bool upright) {
        (int from, int to, _) = edge;
        if (route.Count >= 2 && !Holds(from, to) && !Holds(to, from))
            return;
        route.Clear();
        LaneRect a = nodes[from].Rect, b = nodes[to].Rect;
        (double ax, double ay, double bx, double by) = (nodes[from].X, nodes[from].Y, nodes[to].X, nodes[to].Y);
        if (from == to) {
            double quarter = nodes[from].Height / 4;
            route.Append([new(a.Right, ay - quarter), new(a.Right + 10, ay - quarter), new(a.Right + 10, ay + quarter), new(a.Right, ay + quarter)]);
            return;
        }
        bool apartY = b.Top >= a.Bottom || a.Top >= b.Bottom, apartX = b.Left >= a.Right || a.Left >= b.Right;
        if (apartY && (upright || !apartX)) {
            (double start, double end) = b.Top >= a.Bottom ? (a.Bottom, b.Top) : (a.Top, b.Bottom);
            double middle = (start + end) / 2;
            route.Add(new(ax, start));
            if (Math.Abs(ax - bx) >= 0.5)
                route.Append([new(ax, middle), new(bx, middle)]);
            route.Add(new(Math.Abs(ax - bx) < 0.5 ? ax : bx, end));
            return;
        }
        if (apartX) {
            (double start, double end) = b.Left >= a.Right ? (a.Right, b.Left) : (a.Left, b.Right);
            double middle = (start + end) / 2;
            route.Add(new(start, ay));
            if (Math.Abs(ay - by) >= 0.5)
                route.Append([new(middle, ay), new(middle, by)]);
            route.Add(new(end, Math.Abs(ay - by) < 0.5 ? ay : by));
            return;
        }
        // Up out of the inner box to the outer one's border.
        bool inner = nodes[from].Width * nodes[from].Height <= nodes[to].Width * nodes[to].Height;
        (double outer, double own) = (Math.Min(a.Top, b.Top), Math.Max(a.Top, b.Top));
        double x = inner ? ax : bx;
        route.Append(inner ? [new(x, own), new(x, outer)] : [new(x, outer), new(x, own)]);

        bool Holds(int group, int node) {
            for (int p = nodes[node].Parent; p >= 0; p = nodes[p].Parent) {
                if (p == group)
                    return true;
            }

            return false;
        }
    }

    /// <summary>A lane's loop that ends before the title goes as far out as its arrowhead needs, its label with it.</summary>
    private static void RoomForArrow(LaneNode[] nodes, LaneEdge edge, List<LanePoint> loop) {
        if (loop.Count != 4 || nodes[edge.To].Parent >= 0)
            return;
        LanePoint leg = loop[2] with { X = loop[2].X - loop[3].X, Y = loop[2].Y - loop[3].Y };
        double room = Math.Max(Math.Abs(leg.X), Math.Abs(leg.Y)), more = LoopLeg - room;
        if (room == 0 || more <= 0 || !IsInside(nodes[edge.To].Rect))
            return;
        LanePoint by = new(leg.X / room * more, leg.Y / room * more);
        loop[1] = new(loop[1].X + by.X, loop[1].Y + by.Y);
        loop[2] = new(loop[2].X + by.X, loop[2].Y + by.Y);
        if (edge.Label >= 0)
            (nodes[edge.Label].X, nodes[edge.Label].Y) = (nodes[edge.Label].X + by.X, nodes[edge.Label].Y + by.Y);

        // Only one that was cut: the others end at the border, as in Mermaid.
        bool IsInside(LaneRect box) {
            return loop[3].X > box.Left + 0.5 && loop[3].X < box.Right - 0.5 && loop[3].Y > box.Top + 0.5 && loop[3].Y < box.Bottom - 0.5;
        }
    }

    /// <summary>The least run that has room for an arrowhead.</summary>
    private const double Arrow = 14;
    /// <summary>What a loop cut at a title goes out of it: an arrowhead, its gap and a piece of line.</summary>
    private const double LoopLeg = 18;

    /// <summary>
    /// A line that ends at a lane's border behind its title, through which Mermaid's goes, ends where it comes in at the lane's
    /// side, or before the title.
    /// </summary>
    private static void StopAtTitle(List<LanePoint> route, in LaneNode lane, LaneRect? label, float? header) {
        if (lane is not { Group: true, Parent: < 0, Title: { } title })
            return;
        LaneRect box = lane.Rect;
        if (header is { } height)
            title = box with { Bottom = box.Top + height };
        // 13 ends some routes inside the lane, where nothing is: those end at its side too, if they come from outside.
        int last = route.Count - 1;
        while (last > 1 && route[last] == route[last - 1])
            last--;
        if (last < 1)
            return;
        bool titled = title.Holds(route[last], -0.5) && !title.Holds(route[last - 1], -0.5);
        if (!titled && (!box.Holds(route[last], 0.5) || title.Holds(route[last], -0.5)))
            return;
        route.RemoveRange(last + 1, route.Count - last - 1);
        (LanePoint before, LanePoint end) = (route[^2], route[^1]);
        bool upright = before.X == end.X;
        if (!upright && before.Y != end.Y)
            return;
        if (route.Count > 2 && label?.Meets(before, end) != true) {
            LanePoint first = route[^3];
            double at = upright ? first.X : first.Y, low = upright ? box.Left : box.Top, high = upright ? box.Right : box.Bottom;
            double? side = at <= low - Arrow ? low : at >= high + Arrow ? high : null;
            if (side is { } border && (upright ? first.Y == before.Y : first.X == before.X)
                && (upright ? before with { X = border } : before with { Y = border }) is var enters && label?.Meets(enters, before) != true) {
                route.RemoveAt(route.Count - 1);
                route[^1] = enters;
                return;
            }
        }
        if (titled)
            route[^1] = upright ? end with { Y = before.Y > title.Bottom ? title.Bottom : title.Top } : end with { X = before.X > title.Right ? title.Right : title.Left };
    }

    /// <summary>
    /// Takes the empty room outside the first and the last lane's content away. Lanes meet halfway between their middles and lie
    /// evenly round those, as Mermaid's do; where links between them got room for all their labels, that room would stand on
    /// their far sides once more, with nothing in it.
    /// </summary>
    private static void TrimLanes(LayeredGraph graph, LaneNode[] nodes, LaneEdge[] edges, List<LanePoint>[] routes, int[] lanes, Vector2[] labelSizes, bool sideways) {
        double low = double.PositiveInfinity, high = double.NegativeInfinity, beside = 20;
        for (int e = 0; e < edges.Length; e++) {
            foreach (LanePoint point in routes[e])
                Take(sideways ? point.Y : point.X, 0);
            // A size that stands for all labels of two boxes has done its work: those labels go on their links.
            Vector2 own = new(graph.Edges[e].LabelWidth, graph.Edges[e].LabelHeight);
            if (!graph.Edges[e].HasLabel || labelSizes[e] == own)
                continue;
            beside = Math.Max(beside, ((sideways ? own.Y : own.X) / 2) + 8);
            if (edges[e].Label >= 0) {
                ref LaneNode label = ref nodes[edges[e].Label];
                (label.X, label.Y, label.Width, label.Height) = (nodes[edges[e].From].X, nodes[edges[e].From].Y, 0, 0);
            }
        }
        foreach (ref readonly LaneNode node in nodes.AsSpan()) {
            if ((!node.Group || node.Parent >= 0) && node.HasSize)
                Take(sideways ? node.Y : node.X, (sideways ? node.Height : node.Width) / 2);
        }

        LaneWork.Spend(nodes.Length + edges.Length);
        int first = -1, last = -1;
        foreach (int lane in lanes) {
            if (!nodes[lane].HasSize)
                continue;
            first = first < 0 || At(lane) < At(first) ? lane : first;
            last = last < 0 || At(lane) > At(last) ? lane : last;
        }
        if (first == last || high < low)
            return;
        Trim(ref nodes[first], low - beside, true);
        Trim(ref nodes[last], high + beside, false);

        double At(int lane) {
            return sideways ? nodes[lane].Y : nodes[lane].X;
        }

        void Take(double at, double half) {
            (low, high) = (Math.Min(low, at - half), Math.Max(high, at + half));
        }

        void Trim(ref LaneNode lane, double to, bool start) {
            LaneRect box = lane.Rect;
            (double from, double until) = sideways ? (box.Top, box.Bottom) : (box.Left, box.Right);
            double least = (lane.TitleSize?.Width ?? 0) + 40;
            if (start)
                from = Math.Max(from, Math.Min(to, until - least));
            else
                until = Math.Min(until, Math.Max(to, from + least));
            if (sideways)
                (lane.Y, lane.Height) = ((from + until) / 2, until - from);
            else
                (lane.X, lane.Width) = ((from + until) / 2, until - from);
            if (lane.Title is { } title)
                lane.Title = sideways ? title with { Top = from, Bottom = until } : title with { Left = from, Right = until };
        }
    }

    private static LaneDrawing Drawing(LaneNode[] nodes, LaneEdge[] edges, List<LanePoint>[] routes, int[] placeOf, int[] lanes, int looseAt) {
        (double left, double top, double right, double bottom) = (double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity);
        foreach (ref readonly LaneNode node in nodes.AsSpan())
            Take(node.Rect);
        foreach (List<LanePoint> route in routes) {
            foreach (LanePoint point in route)
                Take(new(point.X, point.Y, point.X, point.Y));
        }

        if (double.IsInfinity(left))
            (left, top, right, bottom) = (0, 0, 0, 0);
        var at = new Vector2[placeOf.Length];
        var sizes = new Vector2[placeOf.Length];
        var titles = new (Vector2, Vector2)?[placeOf.Length];
        for (int i = 0; i < at.Length; i++) {
            ref readonly LaneNode node = ref nodes[placeOf[i]];
            (at[i], sizes[i]) = (Point(node.X, node.Y), new((float)node.Width, (float)node.Height));
            titles[i] = node.Title is { } title ? (Point(title.Left, title.Top), Point(title.Right, title.Bottom)) : null;
        }
        var labels = new Vector2[edges.Length];
        var drawn = new List<List<Vector2>>(edges.Length);
        for (int e = 0; e < edges.Length; e++) {
            var route = new List<Vector2>(routes[e].Count);
            foreach (LanePoint point in routes[e]) {
                Vector2 next = Point(point.X, point.Y);
                if (route.Count == 0 || route[^1] != next)
                    route.Add(next);
            }
            drawn.Add(route);
            labels[e] = edges[e].Label >= 0 ? Point(nodes[edges[e].Label].X, nodes[edges[e].Label].Y) : default;
        }
        (Vector2, Vector2, Vector2)? loose = null;
        if (looseAt >= 0) {
            LaneRect box = nodes[looseAt].Rect, title = nodes[looseAt].Title ?? box;
            loose = (Point(box.Left, box.Top), Point(box.Right, box.Bottom), Point(title.Right, title.Bottom));
        }
        return new() { At = at, Sizes = sizes, Titles = titles, Labels = labels, Routes = drawn, Loose = loose, Lanes = lanes, Size = Point(right, bottom) };

        void Take(in LaneRect box) {
            (left, top, right, bottom) = (Math.Min(left, box.Left), Math.Min(top, box.Top), Math.Max(right, box.Right), Math.Max(bottom, box.Bottom));
        }

        Vector2 Point(double x, double y) {
            return new((float)(x - left), (float)(y - top));
        }
    }
}
