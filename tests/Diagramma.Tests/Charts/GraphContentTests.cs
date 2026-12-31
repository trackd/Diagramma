using System.Numerics;
using System.Xml.Linq;
using Diagramma.Charts;
using Diagramma.Imaging;

namespace Diagramma.Tests.Charts;

/// <summary>Flowcharts and networks from nodes and edges.</summary>
[Collection(SerialImaging.Name)]
public sealed class GraphContentTests {
    private static GraphContent Graph(GraphStyle style, int nodes, params (int From, int To)[] edges) {
        var graph = new GraphContent { Style = style };
        for (int i = 0; i < nodes; i++)
            graph.Nodes.Add(new GraphNode("node " + i));
        foreach ((int from, int to) in edges)
            graph.Edges.Add(new GraphEdge(from, to));
        return graph;
    }

    private static ChartView Arrange(GraphContent graph, ChartSettings? options = null) => new ChartModel { Content = graph }.Arrange(options ?? new ChartSettings());

    private static string Svg(ChartView view) {
        string svg = SvgEncoder.EncodeToString(view.Scene, new RasterOptions());
        Assert.DoesNotContain("NaN", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("Infinity", svg, StringComparison.Ordinal);
        return svg;
    }

    private static List<string> Labels(ChartView view) => [.. XDocument.Parse(Svg(view)).Descendants().Where(static e => e.Name.LocalName == "text").Select(static e => e.Value)];

    /// <summary>Everything found over the drawing, and the middle of where it was.</summary>
    private static Dictionary<(int Series, int Index), (ChartHit Hit, Vector2 Middle)> Sweep(ChartView view, int step = 2) {
        (int width, int height) = view.Scene.GetSize();
        var sums = new Dictionary<(int, int), (ChartHit Hit, Vector2 Sum, int Count)>();
        for (int y = 0; y < height; y += step) {
            for (int x = 0; x < width; x += step) {
                if (view.HitTest(new Vector2(x, y)) is { } hit) {
                    sums.TryGetValue((hit.Series, hit.Index), out (ChartHit Hit, Vector2 Sum, int Count) old);
                    sums[(hit.Series, hit.Index)] = (hit, old.Sum + new Vector2(x, y), old.Count + 1);
                }
            }
        }
        return sums.ToDictionary(static s => s.Key, static s => (s.Value.Hit, s.Value.Sum / s.Value.Count));
    }

    [Theory]
    [InlineData(GraphStyle.Layered)]
    [InlineData(GraphStyle.Network)]
    public void NodesAndEdges_AreFound(object styleCase) {
        var style = (GraphStyle)styleCase;
        // Parallel edges, both directions, and two loops on one node.
        GraphContent graph = Graph(style, 4, (0, 1), (0, 1), (1, 0), (1, 2), (2, 2), (2, 2), (2, 3));
        graph.Edges[3] = new GraphEdge(1, 2, "why", false);
        ChartView view = Arrange(graph);
        Dictionary<(int Series, int Index), (ChartHit Hit, Vector2 Middle)> found = Sweep(view, 1);
        Assert.Equal(4, found.Keys.Count(static k => k.Series == 0));
        Assert.Equal(7, found.Keys.Count(static k => k.Series == 1));
        Assert.Equal("node 0", view.DescribeX(found[(0, 0)].Hit));
        Assert.Equal("node 0 → node 1", view.DescribeX(found[(1, 0)].Hit));
        Assert.Equal("node 1 – node 2: why", view.DescribeX(found[(1, 3)].Hit));
        Assert.Equal(3, found[(0, 0)].Hit.Y);
        Assert.Equal(6, found[(0, 2)].Hit.Y);
        Assert.Equal(["node 0", "node 1", "node 2", "node 3", "why"], Labels(view).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(GraphStyle.Layered)]
    [InlineData(GraphStyle.Network)]
    public void Loops_GoAroundTheOnesBeforeThem(object styleCase) {
        var style = (GraphStyle)styleCase;
        GraphContent graph = Graph(style, 1);
        foreach (string label in new[] { "first", "second", "third" })
            graph.Edges.Add(new GraphEdge(0, 0, label));
        ChartView view = Arrange(graph);
        List<XElement> texts = [.. XDocument.Parse(Svg(view)).Descendants().Where(static e => e.Name.LocalName == "text")];
        static float X(XElement e) {
            return float.Parse(e.Attribute("x")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        float node = X(texts.Single(static e => e.Value == "node 0"));
        List<float> places = [.. texts.Where(static e => e.Value != "node 0").Select(X)];
        Assert.Equal(3, places.Count);
        // A loop goes round the ones before it on its side: Mermaid 13's layered layout puts every other loop on the far side.
        for (int i = 0; i < places.Count; i++) {
            for (int j = i + 1; j < places.Count; j++) {
                if (MathF.Sign(places[i] - node) == MathF.Sign(places[j] - node))
                    Assert.True(MathF.Abs(places[j] - node) - MathF.Abs(places[i] - node) > 30);
            }
        }
        if (style == GraphStyle.Layered)
            Assert.True(places[0] > node && places[1] < node && places[2] > places[0]);
        Assert.Equal(3, Sweep(view, 1).Keys.Count(static k => k.Series == 1));
    }

    [Fact]
    public void Views_KeepTheirNames() {
        GraphContent graph = Graph(GraphStyle.Layered, 2, (0, 1));
        ChartView view = Arrange(graph);
        Dictionary<(int Series, int Index), (ChartHit Hit, Vector2 Middle)> found = Sweep(view);
        graph.Nodes.Clear();
        graph.Edges.Clear();
        Assert.Equal("node 1", view.DescribeX(found[(0, 1)].Hit));
        Assert.Equal("node 0 → node 1", view.DescribeX(found[(1, 0)].Hit));
    }

    [Theory]
    [InlineData(DiagramDirection.TopToBottom, 0, 1)]
    [InlineData(DiagramDirection.BottomToTop, 0, -1)]
    [InlineData(DiagramDirection.LeftToRight, 1, 0)]
    [InlineData(DiagramDirection.RightToLeft, -1, 0)]
    public void Layers_GoTheirWay(DiagramDirection direction, float x, float y) {
        GraphContent graph = Graph(GraphStyle.Layered, 3, (0, 1), (1, 2));
        graph.Direction = direction;
        Dictionary<(int Series, int Index), (ChartHit Hit, Vector2 Middle)> found = Sweep(Arrange(graph));
        for (int i = 0; i < 2; i++)
            Assert.True(Vector2.Dot(found[(0, i + 1)].Middle - found[(0, i)].Middle, new(x, y)) > 20);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(30)]
    [InlineData(120)]
    public void Networks_DoNotOverlap_AndAreTheSameEveryTime(int count) {
        GraphContent graph = Graph(GraphStyle.Network, count, [.. Enumerable.Range(1, count - 1).Select(static i => (i, i / 3))]);
        ChartView view = Arrange(graph);
        Assert.Equal(Svg(view), Svg(Arrange(graph)));
        Dictionary<(int Series, int Index), (ChartHit Hit, Vector2 Middle)> found = Sweep(view, 4);
        Assert.Equal(count, found.Keys.Count(static k => k.Series == 0));
        // Each node is hit at its own middle, so none is under another.
        foreach (((int series, int index), (_, Vector2 middle)) in found) {
            if (series == 0)
                Assert.Equal((0, index), view.HitTest(middle) is { } hit ? (hit.Series, hit.Index) : (-1, -1));
        }
    }

    [Theory]
    [InlineData(GraphStyle.Layered)]
    [InlineData(GraphStyle.Network)]
    public void SetSizes_AreKept(object styleCase) {
        var style = (GraphStyle)styleCase;
        GraphContent graph = Graph(style, 6, (0, 1), (0, 2), (1, 3), (2, 3), (3, 4), (4, 5), (5, 0));
        foreach ((int width, int height, bool written) in new[] { (600, 600, true), (220, 330, true), (60, 40, false), (1, 1, false) }) {
            ChartView view = Arrange(graph, new ChartSettings { Width = width, Height = height });
            Assert.Equal((width, height), view.Scene.GetSize());
            Assert.Equal(written ? 6 : 0, Labels(view).Count);
            if (written)
                Assert.Equal(6, Sweep(view, 1).Keys.Count(static k => k.Series == 0));
        }
    }

    [Theory]
    [InlineData(GraphStyle.Layered)]
    [InlineData(GraphStyle.Network)]
    public void ShapesColorsDashesAndHighlights_AreDrawn(object styleCase) {
        var style = (GraphStyle)styleCase;
        GraphContent graph = Graph(style, 3, (0, 1), (1, 2));
        string plain = Svg(Arrange(graph));
        Assert.NotEqual(plain, Svg(Arrange(graph, new ChartSettings { Highlight = (0, 1) })));
        Assert.NotEqual(plain, Svg(Arrange(graph, new ChartSettings { Highlight = (1, 1) })));
        Assert.Equal(plain, Svg(Arrange(graph, new ChartSettings { Highlight = (1, 2) })));
        Assert.Equal(plain, Svg(Arrange(graph, new ChartSettings { Highlight = (2, 0) })));
        Assert.NotEqual(plain, Svg(Arrange(graph, new ChartSettings { Theme = DiagramTheme.ClassicDark })));
        graph.Edges[0] = graph.Edges[0] with { Dashed = true, Color = 0x123456 };
        Assert.Contains("#123456", Svg(Arrange(graph)), StringComparison.OrdinalIgnoreCase);
        graph.Nodes[0] = new GraphNode("node 0", GraphNodeShape.Decision, 0x654321);
        Assert.Contains("#654321", Svg(Arrange(graph)), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(GraphStyle.Layered)]
    [InlineData(GraphStyle.Network)]
    public void SmallAndUnjoinedGraphs_AreDrawn(object styleCase) {
        var style = (GraphStyle)styleCase;
        Svg(Arrange(Graph(style, 0)));
        Svg(Arrange(Graph(style, 0), new ChartSettings { Width = 50, Height = 50 }));
        Assert.Single(Sweep(Arrange(Graph(style, 1))));
        Assert.Equal(5, Sweep(Arrange(Graph(style, 5))).Count);
        GraphContent unnamed = Graph(style, 1);
        unnamed.Nodes[0] = new GraphNode(string.Empty);
        Svg(Arrange(unnamed));
    }

    [Fact]
    public void WrongGraphs_AreRefused() {
        GraphContent nameless = Graph(GraphStyle.Network, 1);
        nameless.Nodes.Add(new GraphNode(null!));
        GraphContent missing = Graph(GraphStyle.Network, 1);
        missing.Edges.Add(null!);
        foreach (GraphContent graph in new[] {
            Graph(GraphStyle.Layered, 2, (0, 2)), Graph(GraphStyle.Network, 2, (-1, 0)), Graph((GraphStyle)9, 1),
            Graph(GraphStyle.Network, GraphContent.MaxNetworkNodes + 1), Graph(GraphStyle.Layered, 2001),
            Graph(GraphStyle.Layered, 1, new (int, int)[8001]), new GraphContent { Direction = (DiagramDirection)99 }, nameless, missing,
        }) {
            Assert.Throws<InvalidOperationException>(() => Arrange(graph));
        }
    }

    /// <summary>However tangled.</summary>
    [Fact]
    public void TangledGraphs_AreDrawn() {
        var random = new Random(7);
        for (int round = 0; round < 60; round++) {
            int nodes = random.Next(1, 25);
            GraphContent graph = Graph((GraphStyle)(round % 2), nodes, [.. Enumerable.Range(0, random.Next(0, 60)).Select(_ => (random.Next(nodes), random.Next(nodes)))]);
            graph.Direction = (DiagramDirection)random.Next(4);
            Svg(Arrange(graph, round % 3 == 0 ? new ChartSettings { Width = random.Next(1, 500), Height = random.Next(1, 500) } : null));
        }
    }

    [Fact]
    public void Hovering_AllocatesNothing() {
        ChartView[] views = [Arrange(Graph(GraphStyle.Layered, 3, (0, 1), (1, 2))), Arrange(Graph(GraphStyle.Network, 3, (0, 1), (1, 2)))];
        Assert.Equal(0, Allocations.Measure(() => {
            foreach (ChartView view in views) {
                for (int i = 0; i < 100; i++)
                    view.HitTest(new Vector2(i, i));
            }
        }));
    }
}
