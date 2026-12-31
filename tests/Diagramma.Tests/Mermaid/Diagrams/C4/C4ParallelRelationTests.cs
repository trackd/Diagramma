using System.Numerics;
using System.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4ParallelRelationTests {
    [Theory]
    [InlineData(false, false, 3)]
    [InlineData(true, false, 3)]
    [InlineData(false, true, 3)]
    [InlineData(true, true, 3)]
    [InlineData(false, false, 5)]
    [InlineData(true, false, 5)]
    [InlineData(false, true, 5)]
    [InlineData(true, true, 5)]
    public void AutomaticParallelRelations_KeepStraightDistinctRoutesAndDisjointLabels(bool modern, bool vertical, int count) {
        var source = new StringBuilder("%%{init:{'c4':{'c4ShapeInRow':2}}}%%\nC4Context\n");
        if (vertical)
            source.AppendLine("direction LR");
        source.AppendLine("System(a,\"A\")\nSystem(b,\"B\")");
        for (int i = 0; i < count; i++)
            source.Append("Rel(").Append(i % 2 == 0 ? "a,b" : "b,a").Append(",\"Relation ").Append(i).AppendLine("\")");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source.ToString());
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, ref title));
        Assert.Equal(count, graph.Lines.Count);
        for (int i = 0; i < count; i++) {
            LayeredGraph.Edge edge = graph.Graph.Edges[i];
            Vector2 half = new((edge.LabelWidth / 2) + 1.99f, (edge.LabelHeight / 2) + 1.99f); // Labels stand 4 px apart.
            Vector2 min = edge.Label - half, max = edge.Label + half;
            for (int prior = 0; prior < i; prior++) {
                LayeredGraph.Edge other = graph.Graph.Edges[prior];
                Vector2 otherHalf = new((other.LabelWidth / 2) + 1.99f, (other.LabelHeight / 2) + 1.99f);
                Assert.False(Overlap(min, max, other.Label - otherHalf, other.Label + otherHalf), "Parallel relationship labels overlap.");
            }
            foreach (LayeredGraph.Item box in graph.Graph.Items)
                Assert.False(Overlap(min, max, new(box.Left, box.Top), new(box.Right, box.Bottom)), "A relationship label overlaps a node.");
            Assert.StartsWith("Rel(", document.Text(graph.Lines[i].SourceSpan!.Value).ToString());
        }
        var drawing = new PixelSceneBuilder();
        graph.Draw(drawing, null, keep: true);
        Assert.Equal(count, graph.Drawn.Count);
        Assert.All(graph.Drawn, item => {
            Assert.Equal(2, item.Route.Length);
            Assert.True(MathF.Abs(vertical ? item.Route[0].X - item.Route[1].X : item.Route[0].Y - item.Route[1].Y) < 0.01f);
        });
        Assert.Empty(document.Diagnostics.ToArray());
    }

    /// <summary>Mermaid 13's canvas for relations between the same two boxes: their labels stand beside the lines and widen no gap.</summary>
    [Theory]
    [InlineData("Person(a, \"Customer\")\nSystem(b, \"Bank\")\nRel(a, b, \"Uses\", \"HTTPS\")\nRel(b, a, \"Sends mail to\")\nUpdateLayoutConfig($c4ShapeInRow=\"1\")", 316, 407)]
    [InlineData("Person(a, \"Customer\")\nSystem(b, \"Bank\")\nRel(b, a, \"Sends mail to\")\nRel(a, b, \"Uses\", \"HTTPS\")\nRel_Back(a, b, \"Back\")", 723, 236)]
    [InlineData("Person(a, \"A\")\nPerson(b, \"B\")\nRel(a, b, \"Rel\")\nBiRel(a, b, \"BiRel\")\nRel_Up(a, b, \"Rel_Up\")\nRel_U(a, b, \"Rel_U\")\nRel_Down(a, b, \"Rel_Down\")\nRel_D(a, b, \"Rel_D\")\nRel_Left(a, b, \"Rel_Left\")\nRel_L(a, b, \"Rel_L\")\nRel_Right(a, b, \"Rel_Right\")\nRel_R(a, b, \"Rel_R\")\nRel_Back(a, b, \"Rel_Back\")", 638, 279)]
    public void Canvas_IsMermaids(string body, int width, int height) {
        using var context = new MermaidParserContext();
        PixelScene? scene = OrNull.Arrange(context.ParseReused("C4Context\n" + body), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.Equal((width, height), Assert.IsType<PixelScene>(scene).GetSize());
    }

    private static bool Overlap(Vector2 min, Vector2 max, Vector2 otherMin, Vector2 otherMax) =>
        min.X < otherMax.X && max.X > otherMin.X && min.Y < otherMax.Y && max.Y > otherMin.Y;
}
