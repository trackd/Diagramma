using System.Numerics;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Layout.Pixels.Layered;

/// <summary>
/// A stepped edge runs straight where its two ends can meet on a free line, a deliberate difference from Mermaid 13.0.0,
/// which lays out a group's inside first and leaves two bends on the way in.
/// </summary>
public sealed class LayeredStraightTests {
    private static readonly LayeredSpacing Spacing = new(50, 50, 20, 8, 4000);

    /// <summary>A over X and over B, X over B, with B in a frame: 13.0.0 bends both lines into B.</summary>
    private static LayeredGraph IntoGroup(bool stepped, float width) {
        var graph = new LayeredGraph { Stepped = stepped };
        int a = graph.AddNode(150, 46), x = graph.AddNode(150, 46);
        int group = graph.AddCluster(new Insets(20, 52, 20, 20));
        int b = graph.AddNode(width, 46, group);
        graph.AddEdge(a, x);
        graph.AddEdge(a, b);
        graph.AddEdge(x, b);
        Assert.True(graph.Arrange(FlowDirection.Down, Spacing));
        return graph;
    }

    [Fact]
    public void LinesIntoAGroup_RunStraightWhereTheBoxHasRoom() {
        LayeredGraph graph = IntoGroup(true, 250);
        for (int e = 0; e < 3; e++) {
            ReadOnlySpan<Vector2> route = graph.Route(e);
            Assert.Equal(2, route.Length);
            Assert.Equal(route[0].X, route[^1].X, 0.01f);
        }
        // The two ends on B keep their room.
        Assert.True(MathF.Abs(graph.Route(1)[^1].X - graph.Route(2)[^1].X) >= 16 - 0.01f);
    }

    [Fact]
    public void ANarrowBox_KeepsItsBends() {
        LayeredGraph graph = IntoGroup(true, 40);
        LayeredGraph.Item box = graph.Items[3];
        int bent = 0;
        for (int e = 1; e < 3; e++) {
            ReadOnlySpan<Vector2> route = graph.Route(e);
            bent += route.Length > 2 ? 1 : 0;
            // However it runs, it ends on the box.
            Assert.InRange(route[^1].X, box.Left, box.Right);
        }
        Assert.NotEqual(0, bent);
    }

    [Theory]
    [InlineData(500, true)]
    [InlineData(501, false)]
    public void OnlyGraphsOfALimitedSize_AreStraightened(int edges, bool straight) {
        var graph = new LayeredGraph { Stepped = true };
        int a = graph.AddNode(150, 46), x = graph.AddNode(150, 46);
        int group = graph.AddCluster(new Insets(20, 52, 20, 20));
        int b = graph.AddNode(250, 46, group);
        graph.AddEdge(a, x);
        graph.AddEdge(a, b);
        graph.AddEdge(x, b);
        for (int e = 3; e < edges; e++)
            graph.AddEdge(graph.AddNode(20, 20), graph.AddNode(20, 20));
        Assert.True(graph.Arrange(FlowDirection.Down, Spacing));
        Assert.Equal(straight, graph.Route(1).Length == 2 && graph.Route(2).Length == 2);
    }
}
