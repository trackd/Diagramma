using System.Diagnostics;
using System.Globalization;

namespace Diagramma.Tests.Layout.Pixels.Tree;

/// <summary>Mermaid 13's own specs of <c>@mermaid-js/layout-tidy-tree</c> (packages/layout-tidy-tree/src/engine.spec.ts), ported.</summary>
public sealed class TidyTreeTests {
    // engine.spec.ts SPACING: node 20, rank 40.
    private static TidyTreeGraph Graph((double W, double H)[] nodes, string edges, TreeDirection direction = TreeDirection.TB, double padding = 0, bool twoSided = false, int[]? parents = null, TreeGroup[]? groups = null) {
        var edgeList = new List<TreeEdge>();
        foreach (string spec in edges.Split(' ', StringSplitOptions.RemoveEmptyEntries)) {
            string[] ends = spec.Split('>');
            edgeList.Add(new TreeEdge { Source = int.Parse(ends[0], CultureInfo.InvariantCulture), Target = int.Parse(ends[1], CultureInfo.InvariantCulture) });
        }
        int[] parent = parents ?? new int[nodes.Length];
        if (parents is null)
            Array.Fill(parent, -1);
        return new TidyTreeGraph {
            NodeCount = nodes.Length,
            Width = [.. nodes.Select(n => n.W)],
            Height = [.. nodes.Select(n => n.H)],
            NodeParent = parent,
            Groups = groups ?? [],
            Edges = [.. edgeList],
            NodeSpacing = 20,
            RankSpacing = 40,
            Padding = padding,
            Direction = direction,
            TwoSided = twoSided,
        };
    }

    private static (double X, double Y, double W, double H) Node(TidyTreeGraph graph, TidyTreeResult result, int i) => (result.X[i], result.Y[i], graph.Width[i], graph.Height[i]);

    private static (double X, double Y)[] Route(TidyTreeResult result, int e) => result.Points.AsSpan(result.RouteStart[e], result.RouteCount[e]).ToArray();

    [Fact]
    public void EmptyGraph_IsOnlyPadding() {
        TidyTreeResult result = TidyTree.Layout(Graph([], "", padding: 12), TidyTreeOrientation.Auto);
        Assert.Equal((24d, 24d), (result.Width, result.Height));
    }

    [Fact]
    public void SingleNode_SitsInsidePadding() {
        TidyTreeResult result = TidyTree.Layout(Graph([(100, 50)], "", padding: 15), TidyTreeOrientation.Auto);
        Assert.Equal((130d, 80d, 65d, 40d), (result.Width, result.Height, result.X[0], result.Y[0]));
    }

    [Fact]
    public void Tb_SeparatesLevelsByRankAndSiblingsByNode_AndRoutesPortToPort() {
        TidyTreeGraph graph = Graph([(80, 40), (60, 30), (100, 30)], "0>1 0>2", padding: 10);
        TidyTreeResult m = TidyTree.Layout(graph, TidyTreeOrientation.Auto);
        ((double X, double Y, double W, double H) r, (double X, double Y, double W, double H) a, (double X, double Y, double W, double H) b) = (Node(graph, m, 0), Node(graph, m, 1), Node(graph, m, 2));
        Assert.Equal(40, a.Y - (a.H / 2) - (r.Y + (r.H / 2)));
        Assert.Equal(40, b.Y - (b.H / 2) - (r.Y + (r.H / 2)));
        Assert.Equal(20, b.X - (b.W / 2) - (a.X + (a.W / 2)));
        Assert.Equal((a.X - (a.W / 2) + b.X + (b.W / 2)) / 2, r.X);
        Assert.Equal([(r.X, r.Y + (r.H / 2)), (a.X, a.Y - (a.H / 2))], Route(m, 0));
        Assert.Equal(TreeDirection.TB, m.Direction);
    }

    [Theory]
    [InlineData(TreeDirection.TB)]
    [InlineData(TreeDirection.BT)]
    [InlineData(TreeDirection.LR)]
    [InlineData(TreeDirection.RL)]
    internal void DisconnectedTrees_SitSideBySide(TreeDirection direction) {
        TidyTreeGraph graph = Graph([(40, 20), (100, 20), (100, 20), (40, 20)], "0>1 0>2", direction);
        TidyTreeResult m = TidyTree.Layout(graph, TidyTreeOrientation.Auto);
        ((double X, double Y, double W, double H) r1, (double X, double Y, double W, double H) a2, (double X, double Y, double W, double H) r2) = (Node(graph, m, 0), Node(graph, m, 2), Node(graph, m, 3));
        if (direction is TreeDirection.TB or TreeDirection.BT) {
            Assert.Equal(r1.Y, r2.Y);
            Assert.Equal(20, r2.X - (r2.W / 2) - (a2.X + (a2.W / 2)));
        }
        else {
            Assert.Equal(r1.X, r2.X);
            Assert.Equal(20, r2.Y - (r2.H / 2) - (a2.Y + (a2.H / 2)));
        }
    }

    [Fact]
    public void TwoSided_SplitsBranchesByD283_AndCentresTheRoot() {
        TidyTreeGraph graph = Graph([(80, 40), (40, 20), (40, 20), (40, 20)], "0>1 0>2 0>3", padding: 10, twoSided: true);
        TidyTreeResult m = TidyTree.Layout(graph, TidyTreeOrientation.Auto);
        ((double X, double Y, double W, double H) r, (double X, double Y, double W, double H) a, (double X, double Y, double W, double H) b, (double X, double Y, double W, double H) c) = (Node(graph, m, 0), Node(graph, m, 1), Node(graph, m, 2), Node(graph, m, 3));
        // A tie between the cut after a and after b: the earlier wins, so a goes right and b, c left.
        Assert.Equal(40, a.X - (a.W / 2) - (r.X + (r.W / 2)));
        Assert.Equal(40, r.X - (r.W / 2) - (b.X + (b.W / 2)));
        Assert.Equal(40, r.X - (r.W / 2) - (c.X + (c.W / 2)));
        Assert.Equal(20, c.Y - (c.H / 2) - (b.Y + (b.H / 2)));
        Assert.Equal(r.Y, a.Y);
        Assert.Equal(r.Y, (b.Y + c.Y) / 2);
        Assert.Equal([(r.X + (r.W / 2), r.Y), (a.X - (a.W / 2), a.Y)], Route(m, 0));
        Assert.Equal([(r.X - (r.W / 2), r.Y), (b.X + (b.W / 2), b.Y)], Route(m, 1));
    }

    [Fact]
    public void Orientation_TwoSided_OverridesADirectionalGraph() {
        TidyTreeGraph graph = Graph([(80, 40), (40, 20), (40, 20)], "0>1 0>2");
        TidyTreeResult m = TidyTree.Layout(graph, TidyTreeOrientation.TwoSided);
        Assert.True(m.X[1] > m.X[0] && m.X[2] < m.X[0]);
    }

    [Fact]
    public void Cycles_BreakAtTheEarliestNode_AndLoopsGoOutTheRight() {
        TidyTreeGraph graph = Graph([(40, 20), (40, 20), (40, 20)], "1>2 2>0 0>1 1>1", padding: 10);
        TidyTreeResult m = TidyTree.Layout(graph, TidyTreeOrientation.Auto);
        ((double X, double Y, double W, double H) a, (double X, double Y, double W, double H) b, (double X, double Y, double W, double H) c) = (Node(graph, m, 0), Node(graph, m, 1), Node(graph, m, 2));
        Assert.Equal(40, b.Y - (b.H / 2) - (a.Y + (a.H / 2)));
        Assert.Equal(40, c.Y - (c.H / 2) - (b.Y + (b.H / 2)));
        Assert.Equal(2, m.RouteCount[1]);
        Assert.Equal(4, m.RouteCount[3]);
        Assert.True(Route(m, 3).All(p => p.X >= b.X + (b.W / 2)));
    }

    // Mermaid 13's plugin draws all loops of a box on one line at its right, over a tree's links that leave there; its layered engine as here.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Loops_StandBesideTheirBoxAcrossTheFlow_EachOnItsOwn(bool down) {
        TidyTreeGraph graph = Graph([(40, 40), (40, 40), (40, 40), (40, 40)], "0>1 0>2 0>3 1>1 2>2 2>2 2>2", down ? TreeDirection.TB : TreeDirection.LR);
        for (int e = 3; e < graph.Edges.Length; e++)
            (graph.Edges[e].LabelWidth, graph.Edges[e].LabelHeight) = (30, 14);
        TidyTreeResult m = TidyTree.Layout(graph, TidyTreeOrientation.Auto);
        // By loop: how far it and its label reach past the middle of its box across the flow.
        var spans = new List<(int Box, double Low, double High)>();
        for (int e = 3; e < graph.Edges.Length; e++) {
            int box = graph.Edges[e].Source;
            (double X, double Y)[] route = Route(m, e);
            Assert.Equal(4, route.Length);
            (double X, double Y) label = m.Labels[e]!.Value;
            double middle = down ? m.X[box] : m.Y[box], turn = down ? route[1].X : route[1].Y, place = down ? label.X : label.Y, half = down ? 15 : 7;
            Assert.Equal(20, Math.Abs((down ? route[0].X : route[0].Y) - middle), 6);
            // The label is past its own line, on the same side.
            Assert.True((place - turn) * (turn - middle) > 0 && Math.Abs(place - turn) > half);
            spans.Add((box, turn < middle ? place - half : middle + 20, turn < middle ? middle - 20 : place + half));
            for (int other = 0; other < 4; other++) {
                if (other != box && other != 0)
                    Assert.False(spans[^1].Low < (down ? m.X[other] : m.Y[other]) + 20 && spans[^1].High > (down ? m.X[other] : m.Y[other]) - 20);
            }
        }
        // The third is on the side of the first, past its label.
        Assert.True(spans[1].Low > spans[2].High);
        Assert.Equal(down ? Route(m, 6)[1].X : Route(m, 6)[1].Y, spans[1].High + 4 + 20, 6);
    }

    [Fact]
    public void Diamond_TakesTheFirstIncomingEdgeAsTheTreeEdge() {
        TidyTreeGraph graph = Graph([(40, 20), (40, 20), (40, 20), (40, 20)], "0>1 0>2 1>3 2>3");
        TidyTreeResult m = TidyTree.Layout(graph, TidyTreeOrientation.Auto);
        Assert.Equal(m.X[1], m.X[3]);
        Assert.Equal(2, m.RouteCount[3]);
    }

    [Fact]
    public void Stepped_RoutesTreeEdgesAsABusAtMidDepth() {
        TidyTreeGraph graph = Graph([(80, 40), (40, 20), (40, 20)], "0>1 0>2");
        graph.Routing = TreeRouting.Stepped;
        TidyTreeResult m = TidyTree.Layout(graph, TidyTreeOrientation.Auto);
        (double X, double Y)[] route = Route(m, 1);
        Assert.Equal(4, route.Length);
        Assert.Equal(route[1].Y, route[2].Y);
        Assert.Equal((route[0].Y + route[3].Y) / 2, route[1].Y);
    }

    [Fact]
    public void Subtrees_SeparateAtTheirClosestLevel() {
        // A deep left subtree beside a shallow right one: non-layered packing lets the right one tuck in under nothing.
        TidyTreeGraph graph = Graph([(40, 20), (40, 20), (200, 20), (40, 20), (40, 20)], "0>1 1>2 0>3 3>4");
        TidyTreeResult m = TidyTree.Layout(graph, TidyTreeOrientation.Auto);
        // The wide grandchild under the first branch pushes the second branch only as far as their own levels need.
        Assert.Equal(20, m.X[4] - 20 - (m.X[2] + 100));
    }

    [Fact]
    public void Group_WrapsItsMembersAndPadding_AndCentresItsTitle() {
        TidyTreeGraph graph = Graph([(40, 20), (40, 20), (40, 20)], "0>1 1>2", TreeDirection.LR, padding: 5, parents: [-1, 0, 0],
            groups: [new TreeGroup { PadTop = 20, PadRight = 6, PadBottom = 8, PadLeft = 10, TitleWidth = 40, Parent = -1 }]);
        TidyTreeResult m = TidyTree.Layout(graph, TidyTreeOrientation.Auto);
        TreeRect box = m.GroupBoxes[0];
        Assert.Equal(m.X[2] + 20 - (m.X[1] - 20) + 16, box.X1 - box.X0);
        Assert.Equal(20 + 28, box.Y1 - box.Y0);
        Assert.Equal((box.CenterX, box.Y0 + 10), m.TitlePoints[0]);
        // The edge into the group crosses its left padding and a node gap more than the rank gap.
        Assert.True(m.X[1] - 20 - (m.X[0] + 20) >= 40);
    }

    [Fact]
    public void EdgeLabel_WidensTheLevelGap() {
        TidyTreeGraph graph = Graph([(40, 20), (40, 20)], "0>1");
        graph.Edges[0].LabelWidth = 30;
        graph.Edges[0].LabelHeight = 70;
        TidyTreeResult m = TidyTree.Layout(graph, TidyTreeOrientation.Auto);
        Assert.Equal(70, m.Y[1] - 10 - (m.Y[0] + 10));
        Assert.NotNull(m.Labels[0]);
    }

    [Fact]
    public void LargestGraphs_StayWithinTheWorkBudget() {
        // Pixel caps: 2,000 nodes and 4,000 edges; a deep chain, a wide star and a labelled, grouped worst case.
        const int N = 2000;
        (double, double)[] nodes = Enumerable.Repeat((40d, 20d), N).ToArray();
        string chain = string.Join(' ', Enumerable.Range(1, N - 1).Select(i => $"{i - 1}>{i}"));
        string star = string.Join(' ', Enumerable.Range(1, N - 1).Select(i => $"0>{i}"));
        foreach (string edges in new[] { chain, star }) {
            var watch = Stopwatch.StartNew();
            TidyTreeResult m = TidyTree.Layout(Graph(nodes, edges), TidyTreeOrientation.Auto);
            Assert.Equal(N, m.X.Length);
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"{watch.Elapsed}");
        }
        int[] parents = [.. Enumerable.Range(0, N).Select(i => i % 50)];
        TreeGroup[] groups = Enumerable.Range(0, 50).Select(_ => new TreeGroup { PadTop = 20, PadLeft = 8, PadRight = 8, PadBottom = 8, Parent = -1 }).ToArray();
        TidyTreeGraph grouped = Graph(nodes, string.Join(' ', Enumerable.Range(1, N - 1).Select(i => $"{i / 3}>{i} {i}>{i * 7 % N}")), parents: parents, groups: groups);
        for (int e = 0; e < grouped.Edges.Length; e++)
            (grouped.Edges[e].LabelWidth, grouped.Edges[e].LabelHeight) = (60, 16);
        var timer = Stopwatch.StartNew();
        TidyTreeResult worst = TidyTree.Layout(grouped, TidyTreeOrientation.TwoSided);
        Assert.Equal(N, worst.X.Length);
        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(10), $"{timer.Elapsed}");
    }

    /// <summary>
    /// A tree whose groups' members interleave (node i in group i % groups): no move parts the groups, and Mermaid 13's own
    /// separation grows the drawing by about its width a move (1.45e9 px for 100 nodes in 5 groups, 7e63 px for 2,000 in 50,
    /// past a float). Once it grows past every box side by side the separation is undone and the groups overlap.
    /// </summary>
    [Theory]
    [InlineData(100, 5)]
    [InlineData(2000, 50)]
    public void InterleavedGroups_KeepTheTreeFiniteAndNarrow(int count, int groupCount) {
        (double, double)[] nodes = Enumerable.Repeat((80d, 100d), count).ToArray();
        int[] parents = [.. Enumerable.Range(0, count).Select(i => i % groupCount)];
        TreeGroup[] groups = Enumerable.Range(0, groupCount).Select(_ => new TreeGroup { PadTop = 60, PadLeft = 40, PadRight = 40, PadBottom = 40, Parent = -1 }).ToArray();
        TidyTreeGraph graph = Graph(nodes, string.Join(' ', Enumerable.Range(1, count - 1).Select(i => $"{(i - 1) / 3}>{i}")), parents: parents, groups: groups);
        TidyTreeResult m = TidyTree.Layout(graph, TidyTreeOrientation.Auto);
        Assert.True(double.IsFinite(m.Width) && double.IsFinite(m.Height));
        Assert.All(m.X, x => Assert.True(double.IsFinite(x)));
        Assert.All(m.Y, y => Assert.True(double.IsFinite(y)));
        // No wider than every node and group side by side.
        Assert.True(m.Width < count * (80 + 50) * 2, $"{m.Width}");
    }

    [Fact]
    public void ManySingleNodeGroups_StayWithinTheWorkBudget() {
        // The worst case at Mermaid's limits: as many one-node groups as 50,000 characters of source hold, side by side as
        // roots, with labelled edges across them. The sibling pass is quadratic in the roots and in the groups each holds.
        const int Groups = 1400, N = 1500;
        (double, double)[] nodes = Enumerable.Repeat((40d, 20d), N).ToArray();
        int[] parents = [.. Enumerable.Range(0, N).Select(i => i < Groups ? i : -1)];
        TreeGroup[] groups = Enumerable.Range(0, Groups).Select(_ => new TreeGroup { PadTop = 20, PadLeft = 8, PadRight = 8, PadBottom = 8, Parent = -1 }).ToArray();
        var random = new Random(5);
        string edges = string.Join(' ', Enumerable.Range(0, 2500).Select(_ => $"{random.Next(N)}>{random.Next(N)}"));
        TidyTreeGraph graph = Graph(nodes, edges, parents: parents, groups: groups);
        for (int e = 0; e < graph.Edges.Length; e++)
            (graph.Edges[e].LabelWidth, graph.Edges[e].LabelHeight) = (60, 16);
        TidyTreeResult? result = null;
        HangGuard(() => result = TidyTree.Layout(graph, TidyTreeOrientation.Auto));
        Assert.Equal(N, result!.X.Length);
        // A budget is checked between steps, so the last step may pass it by at most one sibling or one overlap pass.
        Assert.InRange(result.GroupWork, 1, TidyTree.WorkBudget + ((long)(N + Groups) * (N + Groups)));
        Assert.InRange(result.LabelWork, 0, TidyTree.WorkBudget + ((long)(N + Groups) * 200));
    }

    /// <summary>Groups without content stand under the content of the group they are in, a nested one inside its own (groups.ts placeNestedEmptyGroups).</summary>
    [Fact]
    public void EmptyGroups_StandUnderTheirGroupsContent() {
        static TreeGroup In(int parent) {
            return new() { PadLeft = 10, PadTop = 10, PadRight = 10, PadBottom = 10, Parent = parent };
        }

        TidyTreeGraph graph = Graph([(80, 40), (60, 30)], "0>1", parents: [0, 0], groups: [In(-1), In(0), In(0), In(2)]);
        TidyTreeResult result = TidyTree.Layout(graph, TidyTreeOrientation.Auto);
        TreeRect host = result.GroupBoxes[0], first = result.GroupBoxes[1], second = result.GroupBoxes[2], nested = result.GroupBoxes[3];
        Assert.Equal(result.Y[1] + 15 + 20, first.Y0, 1e-6);
        Assert.Equal(first.Y1 + 20, second.Y0, 1e-6);
        Assert.Equal(10, host.Y1 - second.Y1, 1e-6);
        Assert.True(nested.X0 > second.X0 && nested.Y0 > second.Y0 && nested.X1 < second.X1 && nested.Y1 < second.Y1);
    }

    /// <summary>A label with no clear place within its search goes beyond everything drawn (route.ts clearBeyond).</summary>
    [Fact]
    public void Label_AmongVeryLargeBoxes_GoesBeyondThem() {
        TidyTreeGraph graph = Graph([(40, 20), (20_000, 20_000), (20_000, 20_000), (20_000, 20_000)], "0>1 0>2 0>3 1>3");
        graph.Edges[3].LabelWidth = 30;
        graph.Edges[3].LabelHeight = 15;
        TidyTreeResult result = TidyTree.Layout(graph, TidyTreeOrientation.Auto);
        (double x, double y) = Assert.NotNull(result.Labels[3]);
        for (int i = 0; i < graph.NodeCount; i++) {
            (double cx, double cy, double w, double h) = Node(graph, result, i);
            Assert.False(Math.Abs(x - cx) < (w + 30) / 2 && Math.Abs(y - cy) < (h + 15) / 2, $"on box {i}");
        }
    }

    /// <summary>Fails, rather than hangs, when <paramref name="work"/> is not done in a minute; the work is left behind.</summary>
    internal static void HangGuard(Action work) {
        Exception? thrown = null;
        var thread = new Thread(() => {
            try {
                work();
            }
            catch (Exception exception) {
                thrown = exception;
            }
        }) { IsBackground = true };
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "Not done after 60 seconds.");
        Assert.Null(thrown);
    }
}
