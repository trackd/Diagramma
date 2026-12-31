namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4StyleFieldTests {
    [Theory]
    [InlineData("UpdateElementStyle(a,$shape=\"person\")", "person")]
    [InlineData("UpdateElementStyle(a,$sprite=\"pipe\")", "queue")]
    [InlineData("UpdateElementStyle(a,$tags=\"unknown, DB, person\")", "database")]
    [InlineData("UpdateElementStyle(a,$shape=\"component\",$sprite=\"person\",$tags=\"queue\")", "component")]
    [InlineData("UpdateElementStyle(a,$shape=\"unknown\",$sprite=\"person\",$tags=\"queue\")", "person")]
    [InlineData("UpdateElementStyle(a,\"\",\"\",\"\",\"\",\"database\")", "database")]
    [InlineData("UpdateElementStyle(a,\"\",\"\",\"\",\"\",\"\",\"queue\")", "queue")]
    [InlineData("UpdateElementStyle(a,$shape=\"person\")\nSystem(a,\"Latest\")", "person")]
    [InlineData("UpdateElementStyle(a,$shape=\"person\")\nUpdateElementStyle(a,\"\",\"\",\"\",\"\",\"\")", "box")]
    [InlineData("UpdateElementStyle(a,$shape=\"person\",$sprite=\"database\")\nUpdateElementStyle(a,\"\",\"\",\"\",\"\",\"\")", "database")]
    public void EffectiveFiniteShapes_FollowFieldPriorityAndSourceOrder(string tail, string expected) {
        foreach (bool modern in new[] { false, true }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused("C4Context\nSystem(a,\"Original\")\n" + tail);
            PixelGraph.Box box = Assert.Single(Arrange(document, modern).Boxes);
            Assert.Equal(Shape(expected), box.Shape);
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EffectiveVisibleFields_UpdateWithoutChangingMacroOrSourceIdentity(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\nSystem(a,\"Original\",\"Before\")\nUpdateElementStyle(a,$label=\"Styled\",$techn=\"HTTP\",$descr=\"After\")\nSystem(a,\"Latest\")");
        PixelGraph.Box box = Assert.Single(Arrange(document, modern).Boxes);
        Assert.Equal("a", box.Id);
        Assert.Equal("Latest\n[Software System: HTTP]\nAfter", box.Label);
        Assert.Equal(PixelShapes.C4Box, box.Shape);
        Assert.Equal("System(a,\"Latest\")", document.Text(box.SourceSpan!.Value).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BoundaryVisibleFields_KeepContainmentAndApplyEffectiveType(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\nSystem_Boundary(g,\"Original\") {\nSystem(a,\"A\")\n}\nUpdateElementStyle(g,$label=\"Styled\",$type=\"Custom\",$descr=\"Details\")");
        PixelGraph graph = Arrange(document, modern);
        PixelGraph.Box group = Assert.Single(graph.Boxes, box => box.Id == "g");
        Assert.Equal("Styled\n[Custom]\nDetails", group.Label);
        Assert.Equal(graph.Boxes.ToList().IndexOf(group), Assert.Single(graph.Boxes, box => box.Id == "a").Parent);
        Assert.Equal(ShapeKind.Cluster, group.Shape);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static ShapeKind Shape(string value) => value switch {
        "person" => PixelShapes.C4Person,
        "queue" => PixelShapes.C4Queue,
        "database" => PixelShapes.Mermaid13Cylinder,
        "component" => ShapeKind.Subroutine,
        _ => PixelShapes.C4Box,
    };

    private static PixelGraph Arrange(MermaidDocument document, bool modern) {
        string? title = null;
        return Assert.IsType<PixelGraph>(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, ref title));
    }
}
