using System.Numerics;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Layout.Pixels.Swimlanes;

/// <summary>
/// The <c>swimlane</c> engine on a graph of its own, as any graph type gives it one (core/src/layout/swimlane, D531 to D536):
/// topmost clusters are lanes beside each other across the flow, loose nodes share a default lane before them, a lane holds one
/// node a rank, and edges run at right angles.
/// </summary>
public sealed class LaneLayoutTests {
    private static readonly LayeredSpacing Spacing = new(20, 40, 10, 8, 100_000);

    // With the work budget of a render.
    private static bool Arrange(LayeredGraph graph, FlowDirection direction) {
        (long Left, bool Armed, long Allowance, long Beyond, int Plain, int Links) saved = LaneWork.Begin(true);
        try {
            return GraphEngines.Arrange(graph, direction, Spacing, new LayoutSettings { Engine = GraphEngine.Swimlane });
        }
        finally {
            LaneWork.End(saved);
        }
    }

    private static bool Orthogonal(ReadOnlySpan<Vector2> route) {
        for (int i = 1; i < route.Length; i++) {
            if (MathF.Abs(route[i].X - route[i - 1].X) > 0.01f && MathF.Abs(route[i].Y - route[i - 1].Y) > 0.01f)
                return false;
        }

        return true;
    }

    private static (Vector2 Min, Vector2 Max) Box(LayeredGraph graph, int i) =>
        (new(graph.Items[i].Left, graph.Items[i].Top), new(graph.Items[i].Right, graph.Items[i].Bottom));

    private static bool Inside(LayeredGraph graph, int node, int cluster) {
        (Vector2 a, Vector2 b) = Box(graph, node);
        (Vector2 c, Vector2 d) = Box(graph, cluster);
        return a.X >= c.X - 0.01f && a.Y >= c.Y - 0.01f && b.X <= d.X + 0.01f && b.Y <= d.Y + 0.01f;
    }

    /// <summary>Two lanes, a loose node, an edge in each lane, one between them and one from the loose node.</summary>
    private static (LayeredGraph Graph, int Sales, int Ops, int[] Nodes) Lanes() {
        var graph = new LayeredGraph();
        int sales = graph.AddCluster(new Insets(8, 30, 8, 8), minWidth: 60);
        int a = graph.AddNode(60, 30, sales), b = graph.AddNode(60, 30, sales);
        int ops = graph.AddCluster(new Insets(8, 30, 8, 8), minWidth: 60);
        int c = graph.AddNode(80, 30, ops), d = graph.AddNode(60, 30, ops);
        int x = graph.AddNode(40, 30);
        graph.AddEdge(a, b);
        graph.AddEdge(c, d);
        graph.AddEdge(b, c, labelWidth: 50, labelHeight: 16);
        graph.AddEdge(x, a);
        return (graph, sales, ops, [a, b, c, d, x]);
    }

    [Theory]
    [InlineData(FlowDirection.Down)]
    [InlineData(FlowDirection.Up)]
    [InlineData(FlowDirection.Right)]
    [InlineData(FlowDirection.Left)]
    internal void Lanes_SitBesideEachOther_SpanEveryRank_AndHoldTheirNodes(FlowDirection direction) {
        (LayeredGraph graph, int sales, int ops, int[] nodes) = Lanes();
        Assert.True(Arrange(graph, direction));
        bool across = direction is FlowDirection.Left or FlowDirection.Right;
        (Vector2 s0, Vector2 s1) = Box(graph, sales);
        (Vector2 o0, Vector2 o1) = Box(graph, ops);
        // Beside each other across the flow, and the same length along it.
        Assert.True(across ? s1.Y <= o0.Y : s1.X <= o0.X);
        Assert.Equal(across ? (s0.X, s1.X) : (s0.Y, s1.Y), across ? (o0.X, o1.X) : (o0.Y, o1.Y));
        Assert.True(Inside(graph, nodes[0], sales) && Inside(graph, nodes[1], sales));
        Assert.True(Inside(graph, nodes[2], ops) && Inside(graph, nodes[3], ops));
        // The loose node is in the default lane, before the lanes, in no box.
        Vector2 loose = graph.Items[nodes[4]].Center;
        Assert.True(across ? loose.Y < s0.Y : loose.X < s0.X);
        for (int e = 0; e < graph.Edges.Length; e++)
            Assert.True(Orthogonal(graph.Route(e)), $"edge {e}");
    }

    [Fact]
    public void Ranks_HoldOneNodeOfALane_InSourceOrder() {
        var graph = new LayeredGraph();
        int a = graph.AddNode(40, 20), b = graph.AddNode(40, 20), c = graph.AddNode(40, 20);
        graph.AddEdge(a, b);
        graph.AddEdge(a, c);
        Assert.True(Arrange(graph, FlowDirection.Down));
        // Mermaid stacks a lane's nodes: siblings in one lane take a rank each, in the order written, in one column.
        Assert.True(graph.Items[a].Y < graph.Items[b].Y && graph.Items[b].Y < graph.Items[c].Y);
        Assert.Equal(graph.Items[a].X, graph.Items[c].X);
    }

    [Fact]
    public void NestedCluster_IsDrawnRoundItsNodes_InTheLane() {
        var graph = new LayeredGraph();
        int lane = graph.AddCluster(new Insets(8, 30, 8, 8));
        int inner = graph.AddCluster(new Insets(8, 24, 8, 8), parent: lane);
        int a = graph.AddNode(50, 20, inner), b = graph.AddNode(50, 20, inner), c = graph.AddNode(50, 20, lane);
        graph.AddEdge(a, b);
        graph.AddEdge(c, a);
        Assert.True(Arrange(graph, FlowDirection.Down));
        Assert.True(Inside(graph, a, inner) && Inside(graph, b, inner) && Inside(graph, inner, lane) && Inside(graph, c, lane));
        Assert.False(Inside(graph, c, inner));
    }

    /// <summary>
    /// Mermaid 13 stacks a lane's nodes in one column, those of nested groups too, and draws each nested group round its members
    /// (core/src/layout/swimlane/helpers.ts <c>applyNestedGroupBounds</c>): two groups in a lane follow each other along the flow.
    /// </summary>
    [Theory]
    [InlineData(FlowDirection.Down)]
    [InlineData(FlowDirection.Up)]
    [InlineData(FlowDirection.Right)]
    [InlineData(FlowDirection.Left)]
    internal void NestedGroups_StackAlongTheFlow_InOneColumn(FlowDirection direction) {
        var graph = new LayeredGraph();
        int lane = graph.AddCluster(new Insets(8, 30, 8, 8));
        int one = graph.AddCluster(new Insets(8, 24, 8, 8), parent: lane);
        int two = graph.AddCluster(new Insets(8, 24, 8, 8), parent: lane);
        int a = graph.AddNode(50, 20, one), b = graph.AddNode(50, 20, one);
        int c = graph.AddNode(70, 20, two), d = graph.AddNode(50, 20, two), e = graph.AddNode(50, 20, lane);
        int other = graph.AddCluster(new Insets(8, 30, 8, 8));
        int f = graph.AddNode(50, 20, other);
        graph.AddEdge(a, b);
        graph.AddEdge(c, d);
        graph.AddEdge(e, a);
        graph.AddEdge(b, f);
        Assert.True(Arrange(graph, direction));
        bool across = direction is FlowDirection.Left or FlowDirection.Right;
        foreach (int node in (ReadOnlySpan<int>)[a, b])
            Assert.True(Inside(graph, node, one));
        foreach (int node in (ReadOnlySpan<int>)[c, d])
            Assert.True(Inside(graph, node, two));
        foreach (int group in (ReadOnlySpan<int>)[one, two])
            Assert.True(Inside(graph, group, lane));
        Assert.False(Inside(graph, e, one) || Inside(graph, e, two));
        (Vector2 o0, Vector2 o1) = Box(graph, one);
        (Vector2 t0, Vector2 t1) = Box(graph, two);
        // Apart along the flow, together across it.
        Assert.True(across ? o1.X <= t0.X || t1.X <= o0.X : o1.Y <= t0.Y || t1.Y <= o0.Y);
        Assert.True(across ? o0.Y < t1.Y && t0.Y < o1.Y : o0.X < t1.X && t0.X < o1.X);
        // One column: every node of the lane on one line along the flow.
        foreach (int node in (ReadOnlySpan<int>)[b, c, d, e])
            Assert.Equal(across ? graph.Items[a].Y : graph.Items[a].X, across ? graph.Items[node].Y : graph.Items[node].X, 0.01f);
    }

    /// <summary>A lane of five in a chain, with edges over one, two and three of them.</summary>
    private static LayeredGraph Chain(bool lane) {
        var graph = new LayeredGraph();
        int cluster = lane ? graph.AddCluster(new Insets(8, 30, 8, 8)) : -1;
        int a = graph.AddNode(40, 60, cluster), b = graph.AddNode(40, 60, cluster), c = graph.AddNode(40, 60, cluster);
        int d = graph.AddNode(40, 60, cluster), e = graph.AddNode(40, 60, cluster);
        graph.AddEdge(a, b);
        graph.AddEdge(b, c);
        graph.AddEdge(c, d);
        graph.AddEdge(d, e);
        graph.AddEdge(a, c);
        graph.AddEdge(a, d);
        graph.AddEdge(b, d);
        graph.AddEdge(a, e);
        graph.AddEdge(b, e);
        return graph;
    }

    /// <summary>A long edge in a lane goes round the nodes between its ends.</summary>
    [Theory]
    [InlineData(FlowDirection.Down, true)]
    [InlineData(FlowDirection.Down, false)]
    [InlineData(FlowDirection.Up, true)]
    [InlineData(FlowDirection.Right, true)]
    [InlineData(FlowDirection.Left, false)]
    internal void LongEdgesInALane_GoRoundTheNodesBetween(FlowDirection direction, bool lane) {
        LayeredGraph graph = Chain(lane);
        Assert.True(Arrange(graph, direction));
        AssertClearOfNodes(graph, direction.ToString());
    }

    /// <summary>
    /// Graphs drawn at random: lanes, a default lane, a nested group, labels, every direction. Seeds 3 and 6 have so
    /// many links that the way round for one through boxes is found only beside the boxes, not beside every other link too.
    /// </summary>
    [Fact]
    public void RandomLanes_NoEdgeRunsThroughANode() {
        for (int seed = 0; seed < 24; seed++) {
            var random = new Random(seed);
            var graph = new LayeredGraph();
            int lanes = random.Next(1, 5);
            int[] clusters = new int[lanes];
            for (int l = 0; l < lanes; l++) {
                clusters[l] = l == 0 && random.Next(2) == 0 ? -1
                    : l == 2 && clusters[1] >= 0 && random.Next(2) == 0 ? graph.AddCluster(new Insets(8, 30, 8, 8), parent: clusters[1])
                    : graph.AddCluster(new Insets(8, 30, 8, 8));
            }

            int count = random.Next(4, 40);
            int[] nodes = new int[count];
            for (int i = 0; i < count; i++)
                nodes[i] = graph.AddNode(random.Next(30, 120), random.Next(20, 60), clusters[random.Next(lanes)]);
            int edges = random.Next(count, count * 2);
            for (int k = 0; k < edges; k++) {
                int a = random.Next(count), b = random.Next(count);
                if (a == b)
                    continue;
                if (random.Next(3) == 0)
                    graph.AddEdge(nodes[Math.Min(a, b)], nodes[Math.Max(a, b)], labelWidth: 40, labelHeight: 16);
                else
                    graph.AddEdge(nodes[Math.Min(a, b)], nodes[Math.Max(a, b)]);
            }
            var direction = (FlowDirection)random.Next(4);
            string what = $"seed {seed}, {direction}, {graph.Items.Length} boxes, {graph.Edges.Length} links";
            Assert.True(Arrange(graph, direction), $"{what}: no layout");
            AssertClearOfNodes(graph, what);
        }
    }

    private static void AssertClearOfNodes(LayeredGraph graph, string what) {
        for (int e = 0; e < graph.Edges.Length; e++) {
            ReadOnlySpan<Vector2> route = graph.Route(e);
            Assert.True(Orthogonal(route), $"{what}: edge {e}");
            for (int i = 0; i < graph.Items.Length; i++) {
                if (graph.Items[i].Kind == LayeredGraph.ItemKind.Cluster || i == graph.Edges[e].From || i == graph.Edges[e].To)
                    continue;
                (Vector2 min, Vector2 max) = Box(graph, i);
                for (int p = 1; p < route.Length; p++) {
                    Vector2 low = Vector2.Min(route[p - 1], route[p]), high = Vector2.Max(route[p - 1], route[p]);
                    Assert.False(low.X < max.X - 1 && high.X > min.X + 1 && low.Y < max.Y - 1 && high.Y > min.Y + 1,
                        $"{what}: edge {e} runs through node {i}");
                }
            }
        }
    }

    /// <summary>Labels stand on their routes: on the line, off every node.</summary>
    [Fact]
    public void Labels_SitOnTheirRoutes_ClearOfNodes() {
        var graph = new LayeredGraph();
        int sales = graph.AddCluster(new Insets(8, 30, 8, 8));
        int a = graph.AddNode(60, 30, sales), b = graph.AddNode(60, 30, sales), c = graph.AddNode(60, 30, sales);
        int ops = graph.AddCluster(new Insets(8, 30, 8, 8));
        int d = graph.AddNode(60, 30, ops);
        graph.AddEdge(a, b, labelWidth: 40, labelHeight: 16);
        graph.AddEdge(b, c);
        graph.AddEdge(b, d, labelWidth: 50, labelHeight: 16);
        Assert.True(Arrange(graph, FlowDirection.Down));
        for (int e = 0; e < graph.Edges.Length; e++) {
            LayeredGraph.Edge edge = graph.Edges[e];
            if (edge.LabelWidth == 0)
                continue;
            ReadOnlySpan<Vector2> route = graph.Route(e);
            bool on = false;
            for (int p = 1; p < route.Length; p++) {
                Vector2 low = Vector2.Min(route[p - 1], route[p]), high = Vector2.Max(route[p - 1], route[p]);
                on |= edge.Label.X >= low.X - 0.5f && edge.Label.X <= high.X + 0.5f && edge.Label.Y >= low.Y - 0.5f && edge.Label.Y <= high.Y + 0.5f;
            }
            Assert.True(on, $"label {e} is off its route");
            foreach (int node in (ReadOnlySpan<int>)[a, b, c, d]) {
                (Vector2 min, Vector2 max) = Box(graph, node);
                Vector2 half = new(edge.LabelWidth / 2, edge.LabelHeight / 2);
                Assert.False(edge.Label.X - half.X < max.X && edge.Label.X + half.X > min.X && edge.Label.Y - half.Y < max.Y && edge.Label.Y + half.Y > min.Y,
                    $"label {e} covers node {node}");
            }
        }
    }

    /// <summary>The label of a loop with links on every side moves out past them, and no link crosses it.</summary>
    [Fact]
    public void LoopLabels_StandClearOfTheOtherLinks() {
        var graph = new LayeredGraph();
        int[] nodes = new int[3];
        for (int i = 0; i < 3; i++) {
            nodes[i] = graph.AddNode(56, 40, graph.AddCluster(new Insets(8, 30, 8, 8)));
        }
        foreach ((int from, int to) in ((int, int)[])[(2, 0), (1, 0), (0, 1), (1, 1), (1, 1), (2, 2)])
            graph.AddEdge(nodes[from], nodes[to], labelWidth: 20, labelHeight: 18);
        Assert.True(Arrange(graph, FlowDirection.Down));
        AssertClearOfNodes(graph, "loops");
        for (int e = 0; e < graph.Edges.Length; e++) {
            if (graph.Edges[e].From != graph.Edges[e].To)
                continue;
            for (int other = 0; other < graph.Edges.Length; other++) {
                ReadOnlySpan<Vector2> route = graph.Route(other);
                for (int i = 1; i < route.Length && other != e; i++) {
                    Vector2 low = Vector2.Min(route[i - 1], route[i]), high = Vector2.Max(route[i - 1], route[i]), label = graph.Edges[e].Label;
                    Assert.False(low.X < label.X + 10 && high.X > label.X - 10 && low.Y < label.Y + 9 && high.Y > label.Y - 9, $"link {other} crosses the label of loop {e}");
                }
            }
        }
    }

    private static string Svg(string source, GraphEngine engine) {
        using MermaidDocument document = SceneParser.Parse(source);
        PixelScene? scene = SceneParser.Arrange(document, new LayoutSettings { Engine = engine });
        Assert.NotNull(scene);
        return new ImageRenderer().RenderSvg(scene);
    }

    /// <summary>On a page that is too narrow the grid is tried again; where the second try asks for the same grid the drawing stays as it was.</summary>
    [Fact]
    public void Grid_OnANarrowPage_StaysAsItIs() {
        Assert.Equal(Drawn(null), Drawn(150));

        static string Drawn(float? available) {
            using MermaidDocument document = SceneParser.Parse("---\nconfig:\n  layout: grid\n---\nflowchart TB\n  a[One] -->|first| b[Two]\n  b --> c[Three]\n  c -->|back| a\n  c --> d[Four]\n");
            PixelScene? scene = SceneParser.Arrange(document, new PixelLayoutOptions { Width = available });
            Assert.NotNull(scene);
            return new ImageRenderer().RenderSvg(scene);
        }
    }

    public static TheoryData<string> GraphTypes => new() {
        "classDiagram\n  namespace Shop {\n    class Order\n    class Line\n  }\n  namespace Bank {\n    class Account\n  }\n  class Customer\n  Customer --> Order : places\n  Order *-- Line\n  Order --> Account : pays\n",
        "stateDiagram-v2\n  [*] --> Idle\n  state Busy {\n    [*] --> Work\n    Work --> Check\n  }\n  Idle --> Busy : start\n  Busy --> Done\n  Done --> [*]\n",
        "erDiagram\n  CUSTOMER ||--o{ ORDER : places\n  ORDER ||--|{ LINE : contains\n  CUSTOMER }|..|{ ADDRESS : uses\n",
        "requirementDiagram\n  requirement r1 {\n    id: 1\n    text: the thing\n  }\n  element e1 {\n    type: sim\n  }\n  e1 - satisfies -> r1\n",
        "flowchart LR\n  subgraph A [Lane A]\n    a1 --> a2\n  end\n  subgraph B [Lane B]\n    b1 --> b2\n  end\n  a2 --> b1\n",
        "mindmap\n  root\n    A\n      A1\n    B\n",
        "usecase-beta\nactor User\nsystemBoundary Shop\n  Login(\"Sign in\")\n  Reset[Reset password]\nend\nUser --> Login\nUser --> Reset\n",
    };

    [Theory]
    [MemberData(nameof(GraphTypes))]
    public void EveryGraphType_DrawsInLanes_WithoutNaN_AndUnlikeLayered(string source) {
        string swimlane = Svg(source, GraphEngine.Swimlane);
        Assert.DoesNotContain("NaN", swimlane, StringComparison.Ordinal);
        Assert.DoesNotContain("Infinity", swimlane, StringComparison.Ordinal);
        Assert.NotEqual(Svg(source, GraphEngine.Default), swimlane);
    }
}
