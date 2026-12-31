using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

/// <summary>A transition between a composite state and a state inside it: Mermaid 13 draws it from below the title into the member, or back.</summary>
public sealed class StateOwnEdgeTests {
    public static TheoryData<bool, string> Looks() {
        var data = new TheoryData<bool, string>();
        foreach (bool modern in new[] { false, true }) {
            foreach (string direction in new[] { "TB", "BT", "LR", "RL" })
                data.Add(modern, direction);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Looks))]
    public void DrawsTheTransitionsInsideTheCompositeState(bool modern, string direction) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\ndirection " + direction + "\nstate A {\n  B --> C\n}\nA --> B : enter\nB --> A : leave\nA --> C");
        PixelGraph graph = Assert.IsType<PixelGraph>(StateLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null, keep: true);
        PixelScene scene = builder.Build(size.X, size.Y, theme: DiagramTheme.Classic);
        int a = Index(graph, "A"), b = Index(graph, "B"), c = Index(graph, "C");
        LayeredGraph.Item group = graph.Graph.Items[a];
        var labels = new List<(Vector2 Center, Vector2 Half)>();
        foreach ((int from, int to) in new[] { (a, b), (b, a), (a, c) }) {
            int edge = Edge(graph, from, to);
            LayeredGraph.Edge link = graph.Graph.Edges[edge];
            Assert.False(link.Skipped);
            Assert.NotEmpty(graph.Drawn[edge].Curve);
            ReadOnlySpan<Vector2> route = graph.Graph.Route(edge);
            Assert.True(route.Length >= 2);
            foreach (Vector2 point in route)
                Assert.True(Inside(point, group, 0.5f), $"{point} leaves the composite state");
            // The cluster's end is inside its border, below the title when the line enters from the top.
            Vector2 frame = from == a ? route[0] : route[^1];
            if (direction == "TB")
                Assert.True(frame.Y > group.Top + 10, $"{frame} starts on the title");
            LayeredGraph.Item member = graph.Graph.Items[to == a ? from : to];
            Vector2 inner = to == a ? route[0] : route[^1];
            Assert.True(Inside(inner, member, 1), $"{inner} is not at the member");
            if (link.HasLabel) {
                Vector2 half = new(link.LabelWidth / 2, link.LabelHeight / 2);
                Assert.True(Inside(link.Label - half, group, 0.5f) && Inside(link.Label + half, group, 0.5f), "The label leaves the composite state");
                Assert.False(Overlaps(link.Label, half, member.Center, new(member.Width / 2, member.Height / 2)), "The label covers the member");
                labels.Add((link.Label, half));
            }
        }
        Assert.False(Overlaps(labels[0].Center, labels[0].Half, labels[1].Center, labels[1].Half), "The labels cover each other");
        Assert.Equal(4, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text == "enter");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ReachesAStateInANestedComposite() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nstate A {\n  state D {\n    B --> C\n  }\n}\nA --> C : deep");
        PixelGraph graph = Assert.IsType<PixelGraph>(StateLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        int a = Index(graph, "A"), c = Index(graph, "C");
        ReadOnlySpan<Vector2> route = graph.Graph.Route(Edge(graph, a, c));
        Assert.True(Inside(route[0], graph.Graph.Items[a], 0.5f));
        Assert.True(Inside(route[^1], graph.Graph.Items[c], 1));
    }

    private static int Index(PixelGraph graph, string id) {
        for (int i = 0; i < graph.Boxes.Count; i++) {
            if (graph.Boxes[i].Id == id)
                return i;
        }
        throw new InvalidOperationException(id);
    }

    private static int Edge(PixelGraph graph, int from, int to) {
        for (int i = 0; i < graph.Graph.Edges.Length; i++) {
            if (graph.Graph.Edges[i].From == from && graph.Graph.Edges[i].To == to)
                return i;
        }
        throw new InvalidOperationException($"{from} -> {to}");
    }

    private static bool Inside(Vector2 point, LayeredGraph.Item item, float slack) =>
        point.X >= item.Left - slack && point.X <= item.Right + slack && point.Y >= item.Top - slack && point.Y <= item.Bottom + slack;

    private static bool Overlaps(Vector2 a, Vector2 aHalf, Vector2 b, Vector2 bHalf) =>
        MathF.Abs(a.X - b.X) < aHalf.X + bHalf.X - 0.5f && MathF.Abs(a.Y - b.Y) < aHalf.Y + bHalf.Y - 0.5f;
}
