namespace Diagramma.Tests.Layout.Cells;

/// <summary>
/// Cycles in the cell layout: like Mermaid, a cycle is broken by turning its back edges around, so the nodes still
/// follow the flow direction instead of sharing one rank.
/// </summary>
public sealed class TerminalCycleLayoutTests {
    [Fact]
    public void FindBackEdges_TurnsTheEdgesIntoTheOpenPathAndSelfLoops() {
        GraphConnection[] connections = [new(0, 1), new(1, 2), new(2, 0), new(2, 1), new(1, 1)];
        bool[] reversed = new bool[connections.Length];
        int[] finished = new int[3];
        LayeredLayout.FindBackEdges(3, connections, reversed, finished);
        Assert.Equal([false, false, true, true, true], reversed);
        Assert.Equal([2, 1, 0], finished);
    }

    [Fact]
    public void RankAcyclic_FollowsTheFlowThroughACycle() {
        GraphConnection[] connections = [new(0, 1), new(1, 2), new(2, 0)];
        bool[] reversed = new bool[connections.Length];
        Assert.Equal([0, 1, 2], LayeredLayout.RankAcyclic(3, connections, reversed).Ranks.ToArray());
        Assert.Equal([false, false, true], reversed);
    }

    [Fact]
    public void RankAcyclic_LeavesAcyclicGraphsAsRank() {
        GraphConnection[] connections = [new(0, 1), new(0, 2), new(1, 3), new(2, 3), new(3, 4)];
        bool[] reversed = new bool[connections.Length];
        Assert.Equal(LayeredLayout.Rank(5, connections).Ranks.ToArray(), LayeredLayout.RankAcyclic(5, connections, reversed).Ranks.ToArray());
        Assert.DoesNotContain(true, reversed);
    }

    [Fact]
    public void LeftToRightCycle_KeepsTheNodesInARow() {
        // As Mermaid 13 draws it: A and C level, B beside the back edge's bend and sharing a row with them.
        Dictionary<string, SceneShape> boxes = Boxes(Render("graph LR\nA --> B --> C --> A"));
        Assert.Equal(boxes["A"].Y, boxes["C"].Y);
        Assert.True(boxes["B"].Y <= boxes["A"].Y + boxes["A"].Height - 1 && boxes["A"].Y <= boxes["B"].Y + boxes["B"].Height - 1);
        Assert.True(boxes["A"].X < boxes["B"].X && boxes["B"].X < boxes["C"].X);
    }

    [Fact]
    public void TopDownCycle_KeepsTheNodesInAColumn() {
        // As Mermaid 13 draws it: each rank under the last, the back edges' bends and labels right of them, so B steps left of A
        // and C comes back between them.
        Dictionary<string, SceneShape> boxes = Boxes(Render("graph TD\nA-->B\nB-->C\nC-->|back1|A\nC-->|back2|B"));
        Assert.True(boxes["A"].Y < boxes["B"].Y && boxes["B"].Y < boxes["C"].Y);
        Assert.True(boxes["B"].X < boxes["C"].X && boxes["C"].X < boxes["A"].X);
    }

    [Fact]
    public void SelfLoop_DoesNotMoveTheNode() {
        TextScene scene = Render("graph LR\nA --> A\nA --> B");
        Dictionary<string, SceneShape> boxes = Boxes(scene);
        Assert.Equal(boxes["A"].Y, boxes["B"].Y);
        Assert.True(boxes["A"].X < boxes["B"].X);
        Assert.Equal(2, scene.Links.Length);
    }

    [Theory]
    [InlineData("LR")]
    [InlineData("TD")]
    public void TwoNodeBidirectional_PutsTheNodesInFlowOrder(string direction) {
        TextScene scene = Render($"graph {direction}\nA -->|workload exits| B\nB -->|run| A");
        Dictionary<string, SceneShape> boxes = Boxes(scene);
        if (direction == "LR")
            Assert.True(boxes["A"].Y == boxes["B"].Y && boxes["A"].X < boxes["B"].X);
        else
            Assert.True(boxes["A"].X == boxes["B"].X && boxes["A"].Y < boxes["B"].Y);
        Assert.Equal(2, scene.Links.Length);
        // No line runs through an edge label.
        foreach (SceneLabel label in scene.Labels.Span) {
            if (label.Text is not ("workload exits" or "run"))
                continue;
            foreach (SceneStroke stroke in scene.Strokes.Span) {
                if (stroke.X1 != stroke.X2)
                    continue;
                bool crosses = stroke.X1 >= label.X && stroke.X1 < label.X + label.Text.Length
                    && label.Y > Math.Min(stroke.Y1, stroke.Y2) && label.Y < Math.Max(stroke.Y1, stroke.Y2);
                Assert.False(crosses, $"'{label.Text}' is drawn over a line:\n{scene.ToText()}");
            }
        }
    }

    private static TextScene Render(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        return OrNull.ArrangeText(document, new TextLayoutOptions { Width = 160 }) ?? throw new InvalidOperationException("No scene.");
    }

    private static Dictionary<string, SceneShape> Boxes(TextScene scene) {
        var boxes = new Dictionary<string, SceneShape>(StringComparer.Ordinal);
        foreach (SceneShape shape in scene.Shapes.Span)
            boxes[shape.Id] = shape;
        return boxes;
    }
}
