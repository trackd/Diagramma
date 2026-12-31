using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4PersonRowTests {
    public static TheoryData<bool, string, string> Rows() {
        var data = new TheoryData<bool, string, string>();
        foreach (bool modern in new[] { false, true }) {
            foreach (string direction in new[] { "TB", "BT" }) {
                foreach (string relation in new[] { "Rel", "Rel_R" })
                    data.Add(modern, direction, relation);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Rows))]
    public void MixedRows_AlignPersonBodyAndKeepHorizontalConnectors(bool modern, string direction, string relation) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"c4\":{\"c4ShapeInRow\":2}}}%%\nC4Context\ndirection " + direction + "\nPerson(a,\"Person\",\"Details\")\nSystem(b,\"System\")\n" + relation + "(a,b,\"Uses\")");
        PixelGraph graph = Arrange(document, modern);
        LayeredGraph.Item person = graph.Graph.Items[0];
        LayeredGraph.Item system = graph.Graph.Items[1];
        float bodyY = person.Center.Y + PixelShapes.LabelOffset(PixelShapes.C4Person, new(person.Width, person.Height)).Y;
        Assert.Equal(bodyY, system.Center.Y, 3);
        var builder = new PixelSceneBuilder();
        graph.Draw(builder, null, keep: true);
        Vector2[] route = Assert.Single(graph.Drawn).Route;
        Assert.True(route.Length >= 2);
        Assert.All(route, point => Assert.Equal(route[0].Y, point.Y, 3));
        Assert.Equal(person.Right, route[0].X, 2);
        Assert.Equal(system.Left, route[^1].X, 2);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    public void NestedMixedRows_StayInsideBoundariesWithUnequalPersonHeights(string direction) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"c4\":{\"c4ShapeInRow\":2}}}%%\nC4Context\ndirection " + direction + "\nSystem_Boundary(g,\"Group\") {\nPerson(a,\"First\")\nPerson(b,\"Second\",\"A longer description that wraps across several lines and gives this person a taller body with enough detail to exceed the minimum figure height and exercise row sizing and nested containment together\")\nSystem(c,\"Third\")\nPerson(d,\"Fourth\")\nRel(a,b,\"First row\")\nRel(c,d,\"Second row\")\n}");
        PixelGraph graph = Arrange(document, true);
        Assert.NotEqual(graph.Graph.Items[1].Height, graph.Graph.Items[2].Height);
        for (int first = 1; first < graph.Boxes.Count; first += 2) {
            LayeredGraph.Item one = graph.Graph.Items[first];
            LayeredGraph.Item two = graph.Graph.Items[first + 1];
            float oneBody = one.Center.Y + (graph.Boxes[first].Shape == PixelShapes.C4Person ? PixelShapes.LabelOffset(PixelShapes.C4Person, new(one.Width, one.Height)).Y : 0);
            float twoBody = two.Center.Y + (graph.Boxes[first + 1].Shape == PixelShapes.C4Person ? PixelShapes.LabelOffset(PixelShapes.C4Person, new(two.Width, two.Height)).Y : 0);
            Assert.InRange(MathF.Abs(oneBody - twoBody), 0, 0.001f);
        }
        LayeredGraph.Item group = graph.Graph.Items[0];
        for (int i = 1; i < graph.Boxes.Count; i++) {
            LayeredGraph.Item item = graph.Graph.Items[i];
            Assert.True(item.Left >= group.Left && item.Right <= group.Right);
            Assert.True(item.Top >= group.Top && item.Bottom <= group.Bottom);
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static PixelGraph Arrange(MermaidDocument document, bool modern) {
        string? title = null;
        return Assert.IsType<PixelGraph>(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, WrapWidth = 100 }, ref title));
    }
}
