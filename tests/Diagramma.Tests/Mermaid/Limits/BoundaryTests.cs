using Diagramma.Mermaid;


namespace Diagramma.Tests.Mermaid.Limits;

public sealed class BoundaryTests {
    [Theory]
    [InlineData("TD")]
    [InlineData("BT")]
    [InlineData("LR")]
    [InlineData("RL")]
    public void BoundaryEdges_RetainMemberEndpointsAndAvoidNodesAndLabels(string direction) {
        string source = "flowchart " + direction + "\nsubgraph g [First]\nA --> B\nend\nsubgraph h [Second]\nC --> D\nend\nB -.->|send| C";
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 100 })!;
        Assert.NotNull(scene);
        SceneShape[] shapes = scene.Shapes.ToArray();
        Link link = scene.Links.ToArray().Single(item => item.Label == "send");
        Assert.Equal("B", shapes[link.From].Id);
        Assert.Equal("C", shapes[link.To].Id);
        Assert.True(link.Dotted);
        Assert.True(link.Directed);
        Assert.InRange(link.StrokeCount, 1, 100);
        foreach (SceneStroke stroke in scene.Strokes.Span.Slice(link.FirstStroke, link.StrokeCount)) {
            Assert.True(stroke.X1 == stroke.X2 || stroke.Y1 == stroke.Y2);
            int length = Math.Abs(stroke.X2 - stroke.X1) + Math.Abs(stroke.Y2 - stroke.Y1);
            for (int i = 0; i <= length; i++) {
                int x = stroke.X1 + (Math.Sign(stroke.X2 - stroke.X1) * i);
                int y = stroke.Y1 + (Math.Sign(stroke.Y2 - stroke.Y1) * i);
                Assert.InRange(x, 0, scene.Width - 1);
                Assert.InRange(y, 0, scene.Height - 1);
                Assert.DoesNotContain(shapes, shape => shape.Kind != ShapeKind.Cluster && x >= shape.X && x < shape.X + shape.Width && y >= shape.Y && y < shape.Y + shape.Height);
                Assert.DoesNotContain(scene.Labels.ToArray(), label => label.Text != "send" && y == label.Y && x >= label.X && x < label.X + TerminalCells.Measure(label.Text));
            }
        }
        Assert.Equal(3, scene.Links.Length);
        Assert.Contains("send", scene.ToText());
    }

    [Fact]
    public void ExternalMemberLinks_OverrideGroupDirectionWithParentDirection() {
        TextScene scene = MermaidDiagram.ArrangeText("flowchart TD\nsubgraph g\ndirection LR\nA --> B\nend\nB --> C")!;
        Assert.NotNull(scene);
        SceneShape a = scene.Shapes.ToArray().Single(shape => shape.Id == "A");
        SceneShape b = scene.Shapes.ToArray().Single(shape => shape.Id == "B");
        Assert.Equal(a.X, b.X);
        Assert.True(a.Y < b.Y);
        Assert.Equal(2, scene.Links.Length);
    }

    [Fact]
    public void NestedBoundaryEdges_ConnectActualMembersAfterComposition() {
        TextScene scene = MermaidDiagram.ArrangeText("flowchart TD\nsubgraph outer\nsubgraph inner\nA --> B\nend\nC\nend\nB --> C")!;
        Assert.NotNull(scene);
        SceneShape[] shapes = scene.Shapes.ToArray();
        Assert.Contains(scene.Links.ToArray(), link => shapes[link.From].Id == "B" && shapes[link.To].Id == "C");
        Assert.Equal(2, scene.Links.Length);
    }
}
