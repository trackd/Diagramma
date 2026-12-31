namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4DirectionTests {
    public static TheoryData<bool, string> Directions() {
        var data = new TheoryData<bool, string>();
        foreach (bool modern in new[] { false, true }) {
            foreach (string direction in new[] { "TB", "BT", "LR", "RL" })
                data.Add(modern, direction);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Directions))]
    public void RootDirections_OrderDefaultRowsInBothAppearances(bool modern, string direction) {
        string source = "C4Context\ndirection " + direction + "\n" + Nodes;
        PixelGraph graph = Render(source, modern);
        CheckOrder(graph, "a", "e", direction);
    }

    [Theory]
    [MemberData(nameof(Directions))]
    public void ScopedDirections_OrderChildrenWithoutExtraGridConfiguration(bool modern, string direction) {
        string source = "C4Context\nSystem_Boundary(g,\"Scope\") {\ndirection " + direction + "\n" + Nodes + "\n}";
        PixelGraph graph = Render(source, modern);
        CheckOrder(graph, "a", "e", direction);
        int group = Index(graph, "g");
        foreach (LayeredGraph.Item item in graph.Graph.Items) {
            if (item.Kind == LayeredGraph.ItemKind.Node)
                Assert.Equal(group, item.Parent);
        }
    }

    [Theory]
    [MemberData(nameof(Directions))]
    public void SelfLoop_KeepsTheAuthoredGridDirection(bool modern, string direction) {
        string source = "C4Context\ndirection " + direction + "\n" + Nodes + "\nRel(a,b,\"Calls\")\nRel(a,a,\"Refreshes\")";
        PixelGraph graph = Render(source, modern);
        CheckOrder(graph, "a", "e", direction);
        Assert.Equal(2, graph.Graph.Edges.Length);
        bool self = false;
        foreach (LayeredGraph.Edge edge in graph.Graph.Edges)
            self |= edge.From == edge.To;
        Assert.True(self);
    }

    [Theory]
    [MemberData(nameof(Directions))]
    public void ScopedSelfLoop_KeepsItsContainerDirection(bool modern, string direction) {
        string source = "C4Context\nSystem_Boundary(g,\"Scope\") {\ndirection " + direction
            + "\n" + Nodes + "\nRel(a,b,\"Calls\")\nRel(a,a,\"Refreshes\")\n}";
        PixelGraph graph = Render(source, modern);
        CheckOrder(graph, "a", "e", direction);
    }

    [Fact]
    public void ReusedParserContext_ResetsTheDirectionPresenceFlag() {
        using var context = new MermaidParserContext();
        MermaidDocument first = context.ParseReused("C4Context\ndirection LR\nSystem(a,\"Alpha\")");
        Assert.True(first.Table<C4DiagramData>().Items[0].HasDirections);
        MermaidDocument second = context.ParseReused("C4Context\nSystem(a,\"Alpha\")");
        Assert.False(second.Table<C4DiagramData>().Items[0].HasDirections);
    }

    private const string Nodes = "System(a,\"Alpha\")\nSystem(b,\"Beta\")\nSystem(c,\"Gamma\")\nSystem(d,\"Delta\")\nSystem(e,\"Epsilon\")";
    private static int Index(PixelGraph graph, string id) => Enumerable.Range(0, graph.Boxes.Count).Single(index => graph.Boxes[index].Id == id);
    private static void CheckOrder(PixelGraph graph, string from, string to, string direction) {
        LayeredGraph.Item a = graph.Graph.Items[Index(graph, from)];
        LayeredGraph.Item b = graph.Graph.Items[Index(graph, to)];
        Assert.True(direction switch {
            "TB" => b.Top > a.Bottom,
            "BT" => b.Bottom < a.Top,
            "LR" => b.Left > a.Right,
            _ => b.Right < a.Left,
        }, "Authored " + direction + " order was not retained.");
    }
    private static PixelGraph Render(string source, bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, ref title));
        Assert.Empty(document.Diagnostics.ToArray());
        int directives = 0;
        for (int row = 1; row < document.NodeCount; row++) {
            if (document.Row(row).Kind == SyntaxKind.Setting) {
                directives++;
                Assert.StartsWith("direction ", document.Text(document.Row(row).Span).ToString());
            }
        }

        Assert.Equal(1, directives);
        return graph;
    }
}
