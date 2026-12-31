using System.Numerics;

namespace Diagramma.Tests.Layout.Pixels.Layered;

public sealed class LayeredGraphTests {
    [Fact]
    public void ClearLongConnections_DoNotInventBends() {
        LayeredGraph graph = Graph(3);
        graph.AddEdge(0, 1, length: 3);
        graph.AddEdge(0, 2, length: 3);
        Assert.True(graph.Arrange(FlowDirection.Down, Spacing));
        Assert.Equal(2, graph.Route(0).Length);
        Assert.Equal(2, graph.Route(1).Length);
        CheckRoutes(graph);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NestedClearConnections_UseTheSameStraightPolicy(bool labeled) {
        var graph = new LayeredGraph();
        int group = graph.AddCluster(ClusterInsets, 300);
        int a = graph.AddNode(60, 40, group), b = graph.AddNode(80, 40, group), c = graph.AddNode(100, 40, group);
        graph.AddEdge(a, b, labeled ? 30 : 0, labeled ? 18 : 0);
        graph.AddEdge(a, c, labeled ? 30 : 0, labeled ? 18 : 0);
        Assert.True(graph.Arrange(FlowDirection.Down, Spacing));
        for (int edge = 0; edge < 2; edge++) {
            ReadOnlySpan<Vector2> route = graph.Route(edge);
            Assert.Equal(2, route.Length);
            if (labeled)
                Assert.Equal((route[0] + route[^1]) / 2, graph.Edges[edge].Label);
        }
        CheckBoxes(graph);
        CheckRoutes(graph);
    }
    [Fact]
    public void ClearLabeledConnections_AreStraightWithLabelsOnTheirLines() {
        LayeredGraph graph = Graph(3);
        graph.AddEdge(0, 1, 30, 18);
        graph.AddEdge(0, 2, 30, 18);
        Assert.True(graph.Arrange(FlowDirection.Down, Spacing));
        for (int edge = 0; edge < 2; edge++) {
            ReadOnlySpan<Vector2> route = graph.Route(edge);
            Assert.Equal(2, route.Length);
            Assert.Equal((route[0] + route[^1]) / 2, graph.Edges[edge].Label);
        }
        CheckRoutes(graph);
    }
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ClearAdjacentConnections_AreStraightInEveryDirection(int direction) {
        LayeredGraph graph = Graph(3, (0, 1), (0, 2));
        Assert.True(graph.Arrange((FlowDirection)direction, Spacing));
        for (int edge = 0; edge < 2; edge++) {
            ReadOnlySpan<Vector2> route = graph.Route(edge);
            Vector2 delta = route[^1] - route[0];
            foreach (Vector2 point in route) {
                Vector2 relative = point - route[0];
                Assert.InRange(MathF.Abs((delta.X * relative.Y) - (delta.Y * relative.X)), 0, 0.01f);
            }
        }
    }
    private static readonly LayeredSpacing Spacing = new(50, 50, 10, 8, 100_000);
    private static readonly Insets ClusterInsets = new(12, 36, 12, 12);

    public static TheoryData<int> Seeds() => [.. Enumerable.Range(0, 40)];

    public static TheoryData<int> Directions() => [0, 1, 2, 3];

    private static LayeredGraph Graph(int nodes, params (int From, int To)[] edges) {
        var graph = new LayeredGraph();
        for (int i = 0; i < nodes; i++)
            graph.AddNode(60 + (i % 3 * 20), 40);
        foreach ((int from, int to) in edges)
            graph.AddEdge(from, to);
        return graph;
    }

    /// <summary>A repeatable arbitrary graph: nested clusters, cycles, loops, labels, edges to clusters, mixed directions.</summary>
    private static LayeredGraph Arbitrary(int seed, out FlowDirection direction) {
        var random = new Random(seed);
        var graph = new LayeredGraph();
        var clusters = new List<int>();
        for (int i = random.Next(5); i > 0; i--) {
            clusters.Add(graph.AddCluster(ClusterInsets, random.Next(200), random.Next(3) == 0 ? (FlowDirection)random.Next(4) : null,
                clusters.Count > 0 && random.Next(2) == 0 ? clusters[random.Next(clusters.Count)] : -1));
        }
        int nodes = 3 + random.Next(25);
        for (int i = 0; i < nodes; i++)
            graph.AddNode(20 + random.Next(150), 20 + random.Next(80), clusters.Count > 0 && random.Next(3) > 0 ? clusters[random.Next(clusters.Count)] : -1);
        int items = clusters.Count + nodes;
        for (int i = nodes + random.Next(nodes); i > 0; i--) {
            bool label = random.Next(3) == 0;
            graph.AddEdge(random.Next(items), random.Next(items), label ? 20 + random.Next(90) : 0, label ? 24 : 0);
        }
        direction = (FlowDirection)random.Next(4);
        return graph;
    }

    internal static void CheckBoxes(LayeredGraph graph) {
        ReadOnlySpan<LayeredGraph.Item> items = graph.Items;
        for (int i = 0; i < items.Length; i++) {
            LayeredGraph.Item item = items[i];
            Assert.True(float.IsFinite(item.X + item.Y));
            if (item.Kind == LayeredGraph.ItemKind.Port)
                continue;
            float left = 0, top = 0, right = graph.Width, bottom = graph.Height, room = 4;
            if (item.Parent >= 0) {
                (left, top, right, bottom) = (items[item.Parent].Left, items[item.Parent].Top, items[item.Parent].Right, items[item.Parent].Bottom);
                // The regions of a state fill it to its border.
                if (items[item.Parent].Insets is { Left: 0, Right: 0, Bottom: 0 })
                    room = -0.01f;
            }
            Assert.True(item.Left >= left + room && item.Top >= top + room && item.Right <= right - room && item.Bottom <= bottom - room, $"item {i} leaves its parent");
            for (int j = 0; j < i; j++) {
                if (items[j].Kind != LayeredGraph.ItemKind.Port && items[j].Parent == item.Parent)
                    Assert.False(Overlap(item, items[j]), $"items {i} and {j} overlap");
            }
        }
    }

    private static bool Overlap(in LayeredGraph.Item a, in LayeredGraph.Item b) =>
        a.Left < b.Right - 0.01f && b.Left < a.Right - 0.01f && a.Top < b.Bottom - 0.01f && b.Top < a.Bottom - 0.01f;

    private static bool Inside(in LayeredGraph.Item box, Vector2 point, float slack = 0.05f) =>
        point.X >= box.Left - slack && point.X <= box.Right + slack && point.Y >= box.Top - slack && point.Y <= box.Bottom + slack;

    private static bool HasAncestor(ReadOnlySpan<LayeredGraph.Item> items, int item, int ancestor) {
        for (; item >= 0; item = items[item].Parent) {
            if (item == ancestor)
                return true;
        }
        return false;
    }

    /// <summary>Routes start and end in their boxes and, sampled densely, enter no other box; labels touch no node.</summary>
    internal static void CheckRoutes(LayeredGraph graph) {
        ReadOnlySpan<LayeredGraph.Item> items = graph.Items;
        for (int e = 0; e < graph.Edges.Length; e++) {
            LayeredGraph.Edge edge = graph.Edges[e];
            ReadOnlySpan<Vector2> route = graph.Route(e);
            if (edge.Skipped) {
                Assert.True(route.IsEmpty);
                continue;
            }
            Assert.True(Inside(items[edge.From], route[0]), $"edge {e} starts outside its box");
            Assert.True(Inside(items[edge.To], route[^1]), $"edge {e} ends outside its box");
            for (int i = 0; i < items.Length; i++) {
                LayeredGraph.Item item = items[i];
                if (item.Kind == LayeredGraph.ItemKind.Port || HasAncestor(items, edge.From, i) || HasAncestor(items, edge.To, i)
                    || HasAncestor(items, i, edge.From) || HasAncestor(items, i, edge.To)) {
                    continue;
                }

                for (int p = 1; p < route.Length; p++) {
                    for (int step = 0; step <= 16; step++) {
                        if (Inside(item, Vector2.Lerp(route[p - 1], route[p], step / 16f), -0.5f))
                            Assert.Fail($"edge {e} ({edge.From}-{edge.To}) crosses item {i} ({item.Kind})");
                    }
                }
                if (edge.HasLabel) {
                    var label = new LayeredGraph.Item { X = edge.Label.X, Y = edge.Label.Y, Width = edge.LabelWidth, Height = edge.LabelHeight };
                    Assert.False(Overlap(label, item), $"label of edge {e} overlaps item {i}");
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void ArbitraryGraphs_KeepEveryInvariant(int seed) {
        LayeredGraph graph = Arbitrary(seed, out FlowDirection direction);
        Assert.True(graph.Arrange(direction, Spacing));
        CheckBoxes(graph);
        CheckRoutes(graph);
        ReadOnlySpan<LayeredGraph.Edge> edges = graph.Edges;
        for (int a = 0; a < edges.Length; a++) {
            for (int b = 0; b < a; b++) {
                if (!edges[a].HasLabel || !edges[b].HasLabel || edges[a].Skipped || edges[b].Skipped || edges[a].IsLoop || edges[b].IsLoop)
                    continue;
                bool apart = Math.Abs(edges[a].Label.X - edges[b].Label.X) >= ((edges[a].LabelWidth + edges[b].LabelWidth) / 2) - 0.01f
                    || Math.Abs(edges[a].Label.Y - edges[b].Label.Y) >= ((edges[a].LabelHeight + edges[b].LabelHeight) / 2) - 0.01f;
                Assert.True(apart, $"labels of edges {a} and {b} overlap");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Directions))]
    public void Ranks_FollowTheDirection(int value) {
        var direction = (FlowDirection)value;
        (int, int)[] edges = [(0, 1), (0, 2), (1, 3), (2, 3), (0, 3), (3, 4), (1, 4)];
        LayeredGraph graph = Graph(5, edges);
        Assert.True(graph.Arrange(direction, Spacing));
        foreach ((int from, int to) in edges) {
            LayeredGraph.Item a = graph.Items[from], b = graph.Items[to];
            float gap = direction switch {
                FlowDirection.Down => b.Top - a.Bottom,
                FlowDirection.Up => a.Top - b.Bottom,
                FlowDirection.Right => b.Left - a.Right,
                _ => a.Left - b.Right,
            };
            Assert.True(gap >= Spacing.Rank - 0.01f, $"{from} to {to}: {gap}");
        }
    }

    [Fact]
    public void Chain_IsStraight_AndParentsAreCentered() {
        LayeredGraph chain = Graph(3, (0, 1), (1, 2));
        Assert.True(chain.Arrange(FlowDirection.Down, Spacing));
        Assert.Equal(chain.Items[0].X, chain.Items[1].X, 1);
        Assert.Equal(chain.Items[1].X, chain.Items[2].X, 1);

        LayeredGraph tree = Graph(3, (0, 1), (0, 2));
        Assert.True(tree.Arrange(FlowDirection.Down, Spacing));
        Assert.Equal(tree.Items[0].X, (tree.Items[1].X + tree.Items[2].X) / 2, 1);
        float gap = Math.Max(tree.Items[1].Left, tree.Items[2].Left) - Math.Min(tree.Items[1].Right, tree.Items[2].Right);
        Assert.Equal(Spacing.Node, gap, 1);
    }

    [Fact]
    public void OneToOneRuns_AreStraight_WhereverTheyHang() {
        // Three runs of different lengths and widths under one root.
        LayeredGraph graph = Graph(11, (0, 1), (1, 2), (2, 3), (0, 4), (4, 5), (5, 6), (0, 7), (7, 8), (8, 9), (9, 10));
        Assert.True(graph.Arrange(FlowDirection.Down, Spacing));
        foreach ((int a, int b) in ((int, int)[])[(1, 2), (2, 3), (4, 5), (5, 6), (7, 8), (8, 9), (9, 10)])
            Assert.Equal(graph.Items[a].X, graph.Items[b].X, 1);
        for (int e = 0; e < graph.Edges.Length; e++) {
            if (graph.Edges[e].From != 0)
                Assert.All(graph.Route(e).ToArray(), point => Assert.Equal(graph.Items[graph.Edges[e].From].X, point.X, 1));
        }
    }

    [Fact]
    public void EdgesSharingASide_LeaveApartInOrder() {
        LayeredGraph graph = Graph(6, (0, 1), (0, 2), (0, 3), (4, 0), (5, 0));
        Assert.True(graph.Arrange(FlowDirection.Down, Spacing));
        (float Start, float Target)[] ends = [.. Enumerable.Range(0, 3).Select(e => (Border(e, true), graph.Items[graph.Edges[e].To].X)).OrderBy(static end => end.X)];
        for (int i = 1; i < ends.Length; i++)
            Assert.True(ends[i].Start - ends[i - 1].Start >= 10);
        Assert.True(MathF.Abs(Border(3, false) - Border(4, false)) >= 10);

        // Inspect the visible ports, rather than points still inside the source/target boxes.
        float Border(int edgeIndex, bool start) {
            ReadOnlySpan<Vector2> route = graph.Route(edgeIndex);
            Vector2 a = start ? route[0] : route[^1], b = start ? route[1] : route[^2];
            LayeredGraph.Item item = graph.Items[start ? graph.Edges[edgeIndex].From : graph.Edges[edgeIndex].To];
            float y = start ? item.Bottom : item.Top;
            return a.X + ((b.X - a.X) * (y - a.Y) / (b.Y - a.Y));
        }
    }

    [Fact]
    public void PortOrder_CountsAsCrossings() {
        // The targets are declared in the opposite order of their sources inside the cluster.
        var graph = new LayeredGraph();
        int cluster = graph.AddCluster(ClusterInsets);
        int a = graph.AddNode(60, 40, cluster), b = graph.AddNode(60, 40, cluster), d = graph.AddNode(60, 40), c = graph.AddNode(60, 40);
        graph.AddEdge(b, d);
        graph.AddEdge(a, c);
        Assert.True(graph.Arrange(FlowDirection.Down, Spacing));
        Assert.Equal(0, graph.Crossings);
        Assert.Equal(graph.Items[a].X < graph.Items[b].X, graph.Items[c].X < graph.Items[d].X);
    }

    [Fact]
    public void LongEdges_PassARowStraight() {
        LayeredGraph graph = Graph(3, (0, 1), (1, 2), (0, 2));
        Assert.True(graph.Arrange(FlowDirection.Down, Spacing));
        LayeredGraph.Item row = graph.Items[1];
        Vector2[] route = graph.Route(2).ToArray();
        Vector2? crossing = null;
        for (int i = 1; i < route.Length; i++) {
            if (MathF.Max(route[i].Y, route[i - 1].Y) <= row.Top || MathF.Min(route[i].Y, route[i - 1].Y) >= row.Bottom)
                continue;
            var direction = Vector2.Normalize(route[i] - route[i - 1]);
            if (crossing is { } previous)
                Assert.True(Vector2.Dot(previous, direction) > 0.999f);
            crossing = direction;
        }
        Assert.NotNull(crossing);
        CheckRoutes(graph);
    }

    [Fact]
    public void ArbitraryGraphs_CrossNoMoreThanRecorded() {
        int total = 0;
        for (int seed = 0; seed < 200; seed++) {
            LayeredGraph graph = Arbitrary(seed, out FlowDirection direction);
            Assert.True(graph.Arrange(direction, Spacing));
            total += graph.Crossings;
        }
        Assert.True(total <= 3224, $"{total} crossings");
    }

    [Fact]
    public void Cycle_ReversesOneEdge() {
        LayeredGraph graph = Graph(3, (0, 1), (1, 2), (2, 0));
        Assert.True(graph.Arrange(FlowDirection.Down, Spacing));
        Assert.Equal([false, false, true], graph.Edges.ToArray().Select(static edge => edge.Reversed));
        CheckRoutes(graph);
    }

    [Fact]
    public void Crossings_StayAtTheRecordedNumbers() {
        (LayeredGraph Graph, int Expected)[] cases = [
            // Two edges that cross only in source order.
            (Graph(4, (0, 3), (1, 2)), 0),
            // A binary tree is planar.
            (Graph(15, [.. Enumerable.Range(1, 14).Select(static i => ((i - 1) / 2, i))]), 0),
            // K(3,3) in two layers cannot have fewer than nine.
            (Graph(6, [.. Enumerable.Range(0, 9).Select(static i => (i / 3, 3 + (i % 3)))]), 9),
            // K(2,2) cannot avoid one.
            (Graph(4, (0, 2), (0, 3), (1, 2), (1, 3)), 1),
        ];
        foreach ((LayeredGraph graph, int expected) in cases) {
            Assert.True(graph.Arrange(FlowDirection.Down, Spacing));
            Assert.True(graph.Crossings <= expected, $"{graph.Crossings} crossings, expected at most {expected}");
        }
    }

    [Fact]
    public void ClusterDirection_AppliesOnlyWhenNoEdgeCrossesTheBorder() {
        foreach (bool crossed in (bool[])[false, true]) {
            var graph = new LayeredGraph();
            int cluster = graph.AddCluster(ClusterInsets, 0, FlowDirection.Right);
            int a = graph.AddNode(40, 40, cluster), b = graph.AddNode(40, 40, cluster), c = graph.AddNode(40, 40);
            graph.AddEdge(a, b);
            graph.AddEdge(crossed ? b : cluster, c);
            Assert.True(graph.Arrange(FlowDirection.Down, Spacing));
            Assert.Equal(crossed, Math.Abs(graph.Items[a].X - graph.Items[b].X) < 1);
            Assert.Equal(!crossed, Math.Abs(graph.Items[a].Y - graph.Items[b].Y) < 1);
        }
    }

    [Fact]
    public void EmptyClusterAndEmptyGraph_Arrange() {
        var empty = new LayeredGraph();
        Assert.True(empty.Arrange(FlowDirection.Down, Spacing));
        Assert.Equal(16, empty.Width, 2);
        var graph = new LayeredGraph();
        graph.AddCluster(ClusterInsets, 120);
        Assert.True(graph.Arrange(FlowDirection.Right, Spacing));
        Assert.Equal(120, graph.Items[0].Width, 2);
        Assert.Equal(48, graph.Items[0].Height, 2);
    }

    [Fact]
    public void Limit_IsReported() {
        LayeredGraph graph = Graph(4, (0, 1), (1, 2), (2, 3), (0, 3));
        Assert.False(graph.Arrange(FlowDirection.Down, Spacing with { MaxVertices = 3 }));
    }

    [Fact]
    public void LargeGraph_Arranges() {
        LayeredGraph graph = Graph(1000, [.. Enumerable.Range(1, 999).Select(static i => ((i - 1) / 3, i))]);
        Assert.True(graph.Arrange(FlowDirection.Down, Spacing));
        Assert.Equal(0, graph.Crossings);
        CheckBoxes(graph);
    }
}
