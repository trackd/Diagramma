using System.Numerics;
using Diagramma.Layout;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Layout.Pixels.Routing;

/// <summary>A title looks only at the routes the index finds near it, and goes where a look at every route would put it.</summary>
public sealed class RouteIndexTests {
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TitlesClearTheRoutesNearThem_AsTheyClearAll(bool down) {
        var random = new Random(3);
        int moved = 0, passed = 0;
        for (int round = 0; round < 10; round++) {
            var graph = new LayeredGraph { Stepped = round % 3 != 0 };
            const int groups = 12, nodes = 30, edges = 80;
            for (int i = 0; i < groups; i++)
                graph.AddCluster(new(8, 24, 8, 8), 60, null, i > 0 && i % 3 == 0 ? random.Next(i) : -1);
            for (int i = 0; i < nodes; i++)
                graph.AddNode(30 + random.Next(80), 30, i < groups ? i : random.Next(-1, groups));
            for (int e = 0; e < edges; e++)
                graph.AddEdge(groups + random.Next(nodes), groups + random.Next(nodes));
            Assert.True(graph.Arrange(down ? FlowDirection.Down : FlowDirection.Left, new(40, 50, 10, 8, 200_000)));
            var index = new RouteIndex(edges);
            for (int e = 0; e < edges; e++)
                index.Add(e, graph.Route(e));
            var found = new List<int>();
            for (int group = 0; group < groups; group++) {
                LayeredGraph.Item frame = graph.Items[group];
                var text = new Vector2(20 + random.Next(60), 16);
                var title = new Vector2(frame.X + random.Next(-20, 21), frame.Top + 12 + random.Next(Math.Max(1, (int)frame.Height - 24)));
                TitleSpans all = TitleSpans.Start(title, text);
                for (int e = 0; e < edges; e++)
                    all.Add(graph, e, graph.Route(e));
                Vector2 expected = all.Clear(frame.X, frame.Width, 8);
                (Vector2 min, Vector2 max) = TitleSpans.Reach(title, text, frame.X, frame.Width, 8);
                RouteIndex.Found near = index.Near(min, max, found);
                TitleSpans some = TitleSpans.Start(title, text);
                int last = -1;
                for (int i = 0; i < near.Count; last = near[i++]) {
                    Assert.True(near[i] > last);
                    some.Add(graph, near[i], graph.Route(near[i]));
                }
                Assert.Equal(expected, some.Clear(frame.X, frame.Width, 8));
                moved += expected != title ? 1 : 0;
                passed += edges - near.Count;
            }
            index.Return();
        }
        Assert.InRange(moved, 4, int.MaxValue);
        Assert.InRange(passed, 2_000, int.MaxValue);
    }
}
