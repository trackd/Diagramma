
namespace Diagramma.Tests.Mermaid.Diagrams.Class;

/// <summary>Unconnected classes sit side by side, as dagre places them in Mermaid, whatever the host's width.</summary>
public sealed class ClassComponentLayoutTests {
    [Theory]
    [InlineData(800f)]
    [InlineData(null)]
    public void UnconnectedPairs_KeepTheirDirectionInOneRow(float? width) {
        // docs/syntax/classDiagram.md #11: eight pairs, each drawn top to bottom in Mermaid.
        var source = new System.Text.StringBuilder("classDiagram\n");
        for (char from = 'A'; from < 'P'; from += (char)2)
            source.Append("class").Append(from).Append(" --> class").Append((char)(from + 1)).Append(" : Link\n");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source.ToString());
        PixelGraph graph = Assert.IsType<PixelGraph>(ClassLayout.Arrange(document, new PixelLayoutOptions { Width = width }));
        for (int i = 0; i < 16; i += 2)
            Assert.True(graph.Graph.Items[i].Bottom < graph.Graph.Items[i + 1].Top, $"pair {i / 2} is not top to bottom");
        Assert.True(graph.Graph.Width > graph.Graph.Height);
    }

    [Fact]
    public void Components_ArePackedAtTheNodeSpacing() {
        // e2e classDiagram-v2.spec.js #1: four parts; the last two followed the first ones after a wide gap.
        const string source = """
            classDiagram-v2
              Class01 "1" <|--|> "*" AveryLongClass : Cool
              Class03 "1" *-- "*" Class04
              Class05 "1" o-- "many" Class06
              Class07 "1" .. "*" Class08
              Class09 "1" --> "*" C2 : Where am i?
              Class09 "*" --* "*" C3
              Class09 "1" --|> "1" Class07
              Class08 "1" <--> "*" C2: Cool label
              class Class10
            """;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Assert.IsType<PixelGraph>(ClassLayout.Arrange(document, new PixelLayoutOptions { Width = 800 }));
        float aspect = graph.Graph.Width / graph.Graph.Height;
        Assert.InRange(aspect, 0.7f, 1.6f);
        // Across the top rank no two neighbouring classes are further apart than 13.0.0 puts them: its widest gap is 139.4 px
        // (Class05 to Class09, rendered in Node, lane/layered), where "Where am i?" sits beside C3.
        var top = new List<(float Left, float Right)>();
        for (int index = 0; index < graph.Boxes.Count; index++) {
            if (graph.Boxes[index].Id is "Class01" or "Class03" or "Class05" or "Class09" or "Class10")
                top.Add((graph.Graph.Items[index].Left, graph.Graph.Items[index].Right));
        }
        top.Sort();
        Assert.Equal(5, top.Count);
        for (int i = 1; i < top.Count; i++)
            Assert.InRange(top[i].Left - top[i - 1].Right, 0, 140);
    }

    [Fact]
    public void ChainBesideANamespace_KeepsTheRankSpacing() {
        // Dagre gives a namespace ranks of its own: a part beside it starts on the namespace's last inner rank (C level with
        // B) and steps down one rank spacing, where it hung from the namespace's middle with a gap of three spacings.
        const string source = "classDiagram\nnamespace N {\n class A\n class B\n}\nA --> B\nC --> D\nclass E\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Assert.IsType<PixelGraph>(ClassLayout.Arrange(document, new PixelLayoutOptions()));
        int Find(string id) {
            for (int index = 0; index < graph.Boxes.Count; index++) {
                if (graph.Boxes[index].Id == id)
                    return index;
            }
            throw new InvalidOperationException(id);
        }
        LayeredGraph.Item a = graph.Graph.Items[Find("A")];
        LayeredGraph.Item b = graph.Graph.Items[Find("B")];
        LayeredGraph.Item c = graph.Graph.Items[Find("C")];
        LayeredGraph.Item d = graph.Graph.Items[Find("D")];
        LayeredGraph.Item e = graph.Graph.Items[Find("E")];
        Assert.InRange(d.Top - c.Bottom, b.Top - a.Bottom - 1, b.Top - a.Bottom + 1);
        // A and B are placed inside N, so their centres are N's; C, D and E share N's frame.
        LayeredGraph.Item n = graph.Graph.Items[Enumerable.Range(0, graph.Boxes.Count).Single(index => graph.Boxes[index].IsCluster)];
        Assert.True(c.Top > n.Y, "C sits on the namespace's last inner rank, not its middle.");
        Assert.InRange(c.Bottom, n.Bottom - 20, n.Bottom);
        // No box of the rank receives a relation, so the whole rank stands on one line, E too, as in Mermaid 13.0.0.
        Assert.Equal(c.Bottom, e.Bottom, 1);
        Assert.Equal(n.Bottom, e.Bottom, 1);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
