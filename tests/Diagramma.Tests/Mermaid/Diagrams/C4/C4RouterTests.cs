using System.Numerics;
using System.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

/// <summary>C4 relation routes keep off the elements and titles they do not join, within the router's work budget.</summary>
/// <remarks>Runs alone with the other wall-clock tests: the big grid's time limit failed under the parallel suite.</remarks>
[Collection(Limits.HostileInput.Name)]
public sealed class C4RouterTests {
    [Theory]
    [InlineData("Rel(b, s6, \"uses\")")]
    [InlineData("Rel(s6, b, \"uses\")")]
    [InlineData("Rel(b, s1, \"uses\")\nRel(b, s6, \"uses\")\nRel(b, s7, \"uses\")\nRel(s11, b, \"uses\")")]
    public void BoundaryToItsOwnContent_CrossesNoSiblingAndNotItsTitle(string relations) {
        var source = new StringBuilder("C4Context\nBoundary(b, \"Boundary B\") {\n");
        for (int i = 1; i <= 12; i++)
            source.Append("System(s").Append(i).Append(", \"System ").Append(i).Append("\")\n");
        source.Append("}\n").Append(relations);
        PixelGraph graph = Arrange(source.ToString());
        AssertRoutesClear(graph);
    }

    public static TheoryData<int, int> Crowded {
        get {
            var data = new TheoryData<int, int>();
            foreach (int margin in new[] { 10, 16 }) {
                for (int seed = 0; seed < 40; seed++)
                    data.Add(margin, seed);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Crowded))]
    public void CrowdedGrid_RoutesLeaveAndReachTheirEndsFromOutside(int margin, int seed) {
        var random = new Random(seed);
        StringBuilder source = new StringBuilder("%%{init:{'c4':{'c4ShapeMargin':").Append(margin).Append("}}}%%\nC4Context\n");
        for (int i = 0; i < 9; i++)
            source.Append("System(s").Append(i).Append(", \"S").Append(i).Append("\")\n");
        for (int i = 0; i < 8 + (seed % 3 * 4); i++) {
            int from = random.Next(9), to = random.Next(9);
            if (from != to)
                source.Append("Rel(s").Append(from).Append(", s").Append(to).Append(", \"r").Append(i).Append("\")\n");
        }
        PixelGraph graph = Arrange(source.ToString());
        AssertRoutesClear(graph);
    }

    [Theory]
    [InlineData("s0", "s4 s7 s5 s8")]
    [InlineData("s0", "s7 s4 s8 s5")]
    [InlineData("s0", "s4 s7 s8 s5 s3 s6")]
    [InlineData("s2", "s4 s7 s3 s6")]
    [InlineData("s8", "s4 s1 s3 s0")]
    public void FanOutThroughOneNarrowGap_LeavesItsElementFromOutside(string from, string targets) {
        var source = new StringBuilder("%%{init:{'c4':{'c4ShapeMargin':10}}}%%\nC4Context\n");
        for (int i = 0; i < 9; i++)
            source.Append("System(s").Append(i).Append(", \"S").Append(i).Append("\")\n");
        foreach (string to in targets.Split(' '))
            source.Append("Rel(").Append(from).Append(", ").Append(to).Append(", \"to ").Append(to).Append("\")\n");
        AssertRoutesClear(Arrange(source.ToString()));
    }

    [Fact]
    public void SettledChannel_StaysOutOfItsEnds() {
        // Two diagonal boxes, a narrow gap, an element in it, and the lanes there taken: the path goes through the channels,
        // and moving its stretch off the taken lanes must not carry it into either end.
        C4Router.Box a = new(0, new(0, 0), new(100, 50), 0), b = new(1, new(120, 70), new(220, 120), 70), c = new(2, new(95, 52), new(108, 58), 52);
        C4Router.Box d = new(3, new(0, 52), new(94, 66), 52), e = new(4, new(126, 44), new(220, 66), 44);
        var router = new C4Router([a, b, c, d, e], [false, false, false, false, false], []);
        foreach (float x in (ReadOnlySpan<float>)[110, 103])
            router.Take([new(x, -100), new(x, 300)]);
        foreach (float y in (ReadOnlySpan<float>)[60, 67, 53])
            router.Take([new(-100, y), new(300, y)]);
        List<Vector2> points = router.Route(0, 1, 0).Points;
        Assert.True(points.Count > 2);
        foreach (C4Router.Box end in (ReadOnlySpan<C4Router.Box>)[a, b]) {
            for (int p = 1; p + 1 < points.Count; p++)
                Assert.False(points[p].X > end.Min.X && points[p].X < end.Max.X && points[p].Y > end.Min.Y && points[p].Y < end.Max.Y, $"corner {p} {points[p]} inside {end.Item}");
        }

        Assert.True(OnBorder(a, points[0]) && OnBorder(b, points[^1]), $"{points[0]} {points[^1]}");

        static bool OnBorder(in C4Router.Box box, Vector2 point) {
            return ((MathF.Abs(point.X - box.Min.X) < 0.5f || MathF.Abs(point.X - box.Max.X) < 0.5f) && point.Y >= box.Min.Y - 0.5f && point.Y <= box.Max.Y + 0.5f)
            || ((MathF.Abs(point.Y - box.Min.Y) < 0.5f || MathF.Abs(point.Y - box.Max.Y) < 0.5f) && point.X >= box.Min.X - 0.5f && point.X <= box.Max.X + 0.5f);
        }
    }

    [Theory]
    [InlineData(60)]
    [InlineData(128)]
    public void BigGrid_IsRoutedInTimeRoundItsElements(int relations) {
        // Ten by ten systems and sixty relations between far-apart ones: more blocked routes than the budget searches for.
        var source = new StringBuilder("C4Context\nUpdateLayoutConfig($c4ShapeInRow=\"10\")\n");
        for (int i = 0; i < 100; i++)
            source.Append("System(s").Append(i).Append(", \"System ").Append(i).Append("\")\n");
        for (int i = 0; i < relations; i++)
            source.Append("Rel(s").Append(i < 50 ? i : i < 60 ? (i - 50) * 10 : i * 13 % 100).Append(", s").Append(i < 50 ? 99 - (i * 7 % 100) : i < 60 ? ((i - 50) * 10) + 9 : ((i * 13) + 47) % 100).Append(", \"Relation ").Append(i).Append("\")\n");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source.ToString());
        string? title = null;
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxNodes = 10_000, MaxEdges = 10_000 };
        var watch = System.Diagnostics.Stopwatch.StartNew();
        PixelGraph graph = Assert.IsType<PixelGraph>(C4Layout.Arrange(document, options, ref title));
        TimeSpan elapsed = watch.Elapsed;
        AssertRoutesClear(graph);
        AssertLabelsApart(graph);
        Assert.True(elapsed < TimeSpan.FromSeconds(3), elapsed.ToString());
    }

    /// <summary>The lane in the middle of the gap runs along the side of an element in it, which counts as crossing it.</summary>
    [Fact]
    public void Elbow_DoesNotRunAlongTheSideOfAnElement() {
        C4Router.Box a = new(0, new(0, 0), new(200, 50), 0), b = new(1, new(400, 800), new(600, 850), 800), beside = new(2, new(100, 300), new(300, 350), 300), other = new(3, new(340, 500), new(600, 550), 500);
        var router = new C4Router([a, b, beside, other], [false, false, false, false], []);
        List<Vector2> points = router.Route(0, 1, 0).Points;
        for (int p = 1; p < points.Count; p++)
            Assert.False(PixelRoutes.Crosses(points[p - 1], points[p], beside.Min - new Vector2(1), beside.Max + new Vector2(1)), $"{points[p - 1]} {points[p]}");
    }

    [Fact]
    public void SpentBudget_StillRoutesRoundTheElementsInTheWay() {
        C4Router.Box a = new(0, new(0, 0), new(100, 50), 0), b = new(1, new(300, 200), new(400, 250), 200), c = new(2, new(150, 80), new(250, 170), 80);
        var router = new C4Router([a, b, c], [false, false, false], []);
        router.Charge(int.MaxValue);
        Assert.True(router.Spent);
        List<Vector2> points = router.Route(0, 1, 0).Points;
        for (int p = 1; p < points.Count; p++)
            Assert.False(PixelRoutes.Crosses(points[p - 1], points[p], c.Min, c.Max), string.Join(" ", points));
        // Upright and level lines take the lane round as well.
        C4Router.Box d = new(3, new(0, 200), new(100, 250), 200), e = new(4, new(150, 190), new(250, 260), 190);
        router = new C4Router([d, b, e], [false, false, false], []);
        router.Charge(int.MaxValue);
        points = router.Route(0, 1, 0).Points;
        for (int p = 1; p < points.Count; p++)
            Assert.False(PixelRoutes.Crosses(points[p - 1], points[p], e.Min, e.Max), string.Join(" ", points));
    }

    [Fact]
    public void Loop_HoldsItsPortsOnTheSide() {
        // A box with a loop on its right side, and an elbow from that side round a bar in the way of the straight line.
        C4Router.Box a = new(0, new(0, 0), new(100, 80), 0), b = new(1, new(200, 120), new(300, 200), 120), bar = new(2, new(110, 85), new(150, 115), 85);
        var router = new C4Router([a, b, bar], [false, false, false], []);
        List<Vector2> loop = router.Loop(0, 0, 1).Points;
        List<Vector2> points = router.Route(0, 1, 0).Points;
        Assert.Equal(a.Max.X, points[0].X, 2);
        Assert.True(MathF.Abs(points[0].Y - loop[0].Y) >= 12 && MathF.Abs(points[0].Y - loop[^1].Y) >= 12, $"{points[0]} beside the loop's {loop[0]} and {loop[^1]}");
    }

    internal static void AssertLabelsApart(PixelGraph graph) {
        ReadOnlySpan<LayeredGraph.Edge> edges = graph.Graph.Edges;
        for (int i = 0; i < edges.Length; i++) {
            (Vector2 Min, Vector2 Max) label = Label(edges[i]);
            for (int box = 0; box < graph.Boxes.Count; box++)
                Assert.False(Overlap(label, graph.Boxes[box].IsCluster ? Title(graph, box) : Bounds(graph.Graph.Items[box])), $"label {i} covers {graph.Boxes[box].Id}");
            for (int other = 0; other < i; other++)
                Assert.False(Overlap(label, Label(edges[other])), $"labels {other} and {i}");
        }
    }

    private static (Vector2 Min, Vector2 Max) Label(in LayeredGraph.Edge edge) {
        Vector2 half = new Vector2(edge.LabelWidth, edge.LabelHeight) / 2;
        return (edge.Label - half, edge.Label + half);
    }

    private static bool Overlap((Vector2 Min, Vector2 Max) a, (Vector2 Min, Vector2 Max) b) =>
        MathF.Min(a.Max.X, b.Max.X) - MathF.Max(a.Min.X, b.Min.X) > 0.5f && MathF.Min(a.Max.Y, b.Max.Y) - MathF.Max(a.Min.Y, b.Min.Y) > 0.5f;

    internal static void AssertRoutesClear(PixelGraph graph) {
        for (int edge = 0; edge < graph.Graph.Edges.Length; edge++) {
            ReadOnlySpan<Vector2> route = graph.Graph.Route(edge);
            int from = graph.Graph.Edges[edge].From, to = graph.Graph.Edges[edge].To;
            // A route leaves its own elements at once: no corner of it lies inside either.
            foreach (int end in (ReadOnlySpan<int>)[from, to]) {
                (Vector2 low, Vector2 high) = Bounds(graph.Graph.Items[end]);
                for (int p = 1; p + 1 < route.Length && !graph.Boxes[end].IsCluster && from != to; p++) {
                    Assert.False(route[p].X > low.X + 1 && route[p].X < high.X - 1 && route[p].Y > low.Y + 1 && route[p].Y < high.Y - 1,
                        $"relation {edge} has corner {p} {route[p]} inside {graph.Boxes[end].Id}");
                }
            }
            for (int box = 0; box < graph.Boxes.Count; box++) {
                (Vector2 min, Vector2 max) = graph.Boxes[box].IsCluster ? Title(graph, box) : Bounds(graph.Graph.Items[box]);
                if (!graph.Boxes[box].IsCluster && (box == from || box == to))
                    continue;
                for (int p = 1; p < route.Length; p++) {
                    Assert.False(PixelRoutes.Crosses(route[p - 1], route[p], min + new Vector2(1), max - new Vector2(1)),
                        $"relation {edge} ({graph.Boxes[from].Id} to {graph.Boxes[to].Id}) crosses {graph.Boxes[box].Id}{(graph.Boxes[box].IsCluster ? "'s title" : "")} at {route[p - 1]} {route[p]}");
                }
            }
        }
    }

    internal static (Vector2 Min, Vector2 Max) Bounds(in LayeredGraph.Item item) => (new(item.Left, item.Top), new(item.Right, item.Bottom));

    internal static (Vector2 Min, Vector2 Max) Title(PixelGraph graph, int box) {
        Vector2 size = graph.Boxes[box].LabelSize;
        Vector2 min = new(graph.Graph.Items[box].Center.X - (size.X / 2), graph.Graph.Items[box].Top + 8);
        return (min, min + size);
    }

    internal static PixelGraph Arrange(string source, float? width = null) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        return Assert.IsType<PixelGraph>(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width }, ref title));
    }
}
