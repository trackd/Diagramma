namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlHostSpacingTests {
    [Theory]
    [InlineData(0, null, false)]
    [InlineData(0, null, true)]
    [InlineData(24, null, false)]
    [InlineData(24, null, true)]
    [InlineData(80, null, false)]
    [InlineData(80, null, true)]
    [InlineData(0, 40, false)]
    [InlineData(0, 40, true)]
    [InlineData(80, 40, false)]
    [InlineData(80, 40, true)]
    [InlineData(80, 0, false)]
    [InlineData(80, 0, true)]
    public void CustomActorGaps_KeepSourcePriorityAndExactHostSpacingInNarrowLayouts(int hostGap, int? sourceGap, bool modern) {
        string source = (sourceGap.HasValue ? "%%{init:{'zenuml':{'actorMargin':" + sourceGap + "}}}%%\n" : string.Empty)
            + "zenuml\nA 170\nA->B: Read\nB->C: Load\nC->D: Finish";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions {
            Width = 300,
            NodeSpacing = hostGap,
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
        }));
        (ScenePart part, int index)[] nodes = scene.Parts.Select((part, index) => (part, index)).Where(item => item.part.Kind == ScenePartKind.Node).ToArray();
        Assert.Equal(new[] { "A", "B", "C", "D" }, nodes.Select(item => item.part.Id));
        (System.Numerics.Vector2 firstMin, System.Numerics.Vector2 firstMax) = scene.PartBounds(nodes[0].index);
        Assert.Equal(170, firstMax.X - firstMin.X, 3);
        float expected = sourceGap is int margin ? Math.Max(10, margin) : hostGap, longer = sourceGap is < 10 ? 4 : 0; // Mermaid 13 keeps 10 px at the least, and more for a longer text
        for (int index = 1; index < nodes.Length; index++) {
            (System.Numerics.Vector2 _, System.Numerics.Vector2 previous) = scene.PartBounds(nodes[index - 1].index);
            (System.Numerics.Vector2 min, System.Numerics.Vector2 _) = scene.PartBounds(nodes[index].index);
            Assert.InRange(min.X - previous.X, expected - 0.001f, expected + longer + 0.001f);
        }
        Assert.Equal(new[] { "Read", "Load", "Finish" }, scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).Select(part => part.Text));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(24)]
    [InlineData(80)]
    public void CustomHostGap_IsAlsoHonoredWithoutAWidthBudget(int gap) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("zenuml\nA->B: Read", new PixelLayoutOptions { NodeSpacing = gap }));
        (ScenePart part, int index)[] nodes = scene.Parts.Select((part, index) => (part, index)).Where(item => item.part.Kind == ScenePartKind.Node).ToArray();
        (System.Numerics.Vector2 _, System.Numerics.Vector2 first) = scene.PartBounds(nodes[0].index);
        (System.Numerics.Vector2 second, System.Numerics.Vector2 _) = scene.PartBounds(nodes[1].index);
        Assert.Equal(gap, second.X - first.X, 3);
        Assert.True(scene.GetSize().Width > 0);
    }
}
