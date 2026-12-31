using Diagramma.Mermaid;


namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

public sealed class SubgraphTests {
    [Theory]
    [InlineData("TD")]
    [InlineData("TB")]
    [InlineData("BT")]
    [InlineData("LR")]
    [InlineData("RL")]
    public void Groups_ContainTheirNodesAndPreserveSemanticEdgeIndices(string direction) {
        string source = "flowchart " + direction + "\nsubgraph left [First]\nA --> B\nend\nsubgraph right [Second]\nC --> D\nend\nleft -->|next| right";
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 100 })!;
        Assert.NotNull(scene);
        Assert.Equal(source, scene.Source);
        Assert.Equal(6, scene.Shapes.Length);
        Assert.Equal(3, scene.Links.Length);
        SceneShape[] shapes = scene.Shapes.ToArray();
        Inside(Find("left"), Find("A"));
        Inside(Find("left"), Find("B"));
        Inside(Find("right"), Find("C"));
        Inside(Find("right"), Find("D"));
        Assert.Contains(scene.Links.ToArray(), link => shapes[link.From].Id == "left" && shapes[link.To].Id == "right" && link.Label == "next");
        Assert.Contains(scene.Links.ToArray(), link => shapes[link.From].Id == "A" && shapes[link.To].Id == "B");
        Assert.Contains(scene.Links.ToArray(), link => shapes[link.From].Id == "C" && shapes[link.To].Id == "D");
        foreach (Link link in scene.Links.Span) {
            Assert.InRange(link.FirstStroke, 0, scene.Strokes.Length - 1);
            Assert.InRange(link.StrokeCount, 1, scene.Strokes.Length - link.FirstStroke);
        }
        Assert.All(scene.ToText().Split('\n'), row => Assert.InRange(TerminalCells.Measure(row), 0, scene.Width));
        SceneShape Find(string id) {
            return shapes.Single(shape => shape.Id == id);
        }
    }

    [Fact]
    public void NestedGroups_RespectLocalDirectionAndRetainUnicodeLabels() {
        const string source = "flowchart TD\nsubgraph outer [Outer]\ndirection RL\nsubgraph inner [漢字 👩‍💻]\ndirection LR\nA[Left] --> B[Right]\nend\nend";
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 60 })!;
        Assert.NotNull(scene);
        SceneShape[] shapes = scene.Shapes.ToArray();
        SceneShape outer = shapes.Single(shape => shape.Id == "outer");
        SceneShape inner = shapes.Single(shape => shape.Id == "inner");
        SceneShape a = shapes.Single(shape => shape.Id == "A");
        SceneShape b = shapes.Single(shape => shape.Id == "B");
        Inside(outer, inner);
        Inside(inner, a);
        Inside(inner, b);
        Assert.True(a.X < b.X);
        Assert.Equal(a.Y, b.Y);
        Assert.Contains("漢字 👩‍💻", scene.ToText());
        Assert.All(scene.ToText().Split('\n'), row => Assert.InRange(TerminalCells.Measure(row), 0, scene.Width));
        Raster raster = scene.Rasterize(4, 8);
        Assert.Contains((byte)1, raster.Pixels.ToArray());
        foreach (SceneLabel label in scene.Labels.Span) {
            for (int y = label.Y * 8; y < (label.Y + 1) * 8; y++) {
                for (int x = label.X * 4; x < (label.X + TerminalCells.Measure(label.Text)) * 4; x++)
                    Assert.Equal(0, raster.Pixels.Span[(y * raster.Width) + x]);
            }
        }
    }

    [Fact]
    public void ForwardGroupReferences_KeepTheDeclaredMembership() {
        TextScene scene = MermaidDiagram.ArrangeText("flowchart TD\nfirst --> second\nsubgraph first\nA --> B\nend\nsubgraph second\nC\nend")!;
        Assert.NotNull(scene);
        Assert.Equal(5, scene.Shapes.Length);
        Assert.Equal(2, scene.Links.Length);
    }

    [Theory]
    [InlineData("TD")]
    [InlineData("TB")]
    [InlineData("BT")]
    [InlineData("LR")]
    [InlineData("RL")]
    public void NestedGroups_InheritTheParentDirection(string direction) {
        TextScene scene = MermaidDiagram.ArrangeText("flowchart " + direction + "\nsubgraph outer\nsubgraph inner\nA --> B\nend\nend")!;
        Assert.NotNull(scene);
        SceneShape a = scene.Shapes.ToArray().Single(shape => shape.Id == "A");
        SceneShape b = scene.Shapes.ToArray().Single(shape => shape.Id == "B");
        if (direction is "LR" or "RL") {
            Assert.Equal(a.Y, b.Y);
            Assert.Equal(direction == "LR", a.X < b.X);
        }
        else {
            Assert.Equal(a.X, b.X);
            Assert.Equal(direction != "BT", a.Y < b.Y);
        }
    }

    [Theory]
    [InlineData("subgraph g\nA --> B")]
    [InlineData("end\nA")]
    [InlineData("subgraph g\ndirection invalid\nA\nend")]
    public void UnsupportedOrMalformedGroups_RetainCodeWithoutPartialScene(string body) => Assert.False(MermaidDiagram.TryArrangeText("flowchart TD\n" + body, out _));

    [Fact]
    public void Groups_BoundDepthAndFallBackWhenTheContentsCannotFit() {
        foreach (int depth in new[] { 8, 9 }) {
            string supported = string.Concat(Enumerable.Range(0, depth).Select(i => "subgraph g" + i + "\n")) + "A\n" + string.Concat(Enumerable.Repeat("end\n", depth));
            Assert.NotNull(MermaidDiagram.ArrangeText("flowchart TD\n" + supported, new TextLayoutOptions { Width = 100 }));
        }
        const int Deep = FlowchartTextLayout.MaxSubgraphDepth + 1;
        string nested = string.Concat(Enumerable.Range(0, Deep).Select(i => "subgraph g" + i + "\n")) + "A\n" + string.Concat(Enumerable.Repeat("end\n", Deep));
        Assert.False(MermaidDiagram.TryArrangeText("flowchart TD\n" + nested, out _, new TextLayoutOptions { Width = 100 }));
        // Too wide for 8 columns: drawn anyway, as Mermaid 13 does (CellsTooWide).
        Assert.True(MermaidDiagram.TryArrangeText("flowchart TD\nsubgraph g\nA --> B\nend", out TextScene? narrow, new TextLayoutOptions { Width = 8 }));
        Assert.True(narrow!.Width > 8);
    }

    private static void Inside(SceneShape parent, SceneShape child) {
        Assert.Equal(ShapeKind.Cluster, parent.Kind);
        Assert.True(child.X > parent.X);
        Assert.True(child.Y > parent.Y);
        Assert.True(child.X + child.Width < parent.X + parent.Width);
        Assert.True(child.Y + child.Height < parent.Y + parent.Height);
    }
}
