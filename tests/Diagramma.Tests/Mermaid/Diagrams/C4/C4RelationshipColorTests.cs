namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4RelationshipColorTests {
    private const string Nodes = "C4Context\nSystem(a,\"A\")\nSystem(b,\"B\")\n";

    [Theory]
    [InlineData("UpdateRelStyle(a,b,\"\",\"\")", false, false)]
    [InlineData("UpdateRelStyle(a,b,\"\")", false, true)]
    [InlineData("UpdateRelStyle(a,b,$textColor=\"red\",\"\")", true, false)]
    public void EmptyPositionalColors_ResetOnlyTheirAssignedFields(string reset, bool redText, bool blueStroke) {
        foreach (bool modern in new[] { false, true }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(Nodes + "Rel(a,b,\"Target\")\nUpdateRelStyle(a,b,\"red\",\"blue\")\n" + reset);
            PixelGraph.Line line = Assert.Single(Arrange(document, modern).Lines);
            Assert.Equal(redText ? 0xff0000 : DefaultInk(modern), line.Color);
            Assert.Equal(blueStroke ? 0x0000ff : DefaultInk(modern), line.Stroke);
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeclaredRelationshipColors_ApplyAndLaterEmptyStylesRestorePalette(bool modern) {
        using var context = new MermaidParserContext();
        const string body = "Rel(a,b,\"Target\",$textColor=\"lime\",$lineColor=\"red\")";
        MermaidDocument declared = context.ParseReused(Nodes + body);
        PixelGraph.Line original = Assert.Single(Arrange(declared, modern).Lines);
        Assert.Equal(0x00ff00, original.Color);
        Assert.Equal(0xff0000, original.Stroke);
        Assert.Empty(declared.Diagnostics.ToArray());
        MermaidDocument reset = context.ParseReused(Nodes + body + "\nUpdateRelStyle(a,b,\"\",\"\")");
        PixelGraph.Line line = Assert.Single(Arrange(reset, modern).Lines);
        Assert.Equal(DefaultInk(modern), line.Color);
        Assert.Equal(DefaultInk(modern), line.Stroke);
        Assert.Empty(reset.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvalidFinalColor_ResetsThatFieldAndKeepsItsValueSpan(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Nodes + "Rel(a,b,\"Target\")\nUpdateRelStyle(a,b,\"red\",\"blue\")\nUpdateRelStyle(a,b,$lineColor=\"bad-color\")");
        PixelGraph.Line line = Assert.Single(Arrange(document, modern).Lines);
        Assert.Equal(0xff0000, line.Color);
        Assert.Equal(DefaultInk(modern), line.Stroke);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.Equal("bad-color", document.Text(warning.Span).ToString());
        Assert.False(document.HasErrors);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StyleTextFields_ChangeEarlierRelationshipsWithoutLosingTheirDeclarationSpan(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Nodes + "Rel(a,b,\"Before\",\"HTTP\",\"Original\")\nUpdateRelStyle(a,b,$label=\"Changed\",$techn=\"JSON\",$descr=\"Updated\")\nRel(a,b,\"Later\")");
        PixelGraph graph = Arrange(document, modern);
        Assert.Equal(2, graph.Lines.Count);
        Assert.Equal("Changed [JSON]", graph.Lines[0].Label); // a relation's description is not drawn
        Assert.Contains("Before", document.Text(graph.Lines[0].SourceSpan!.Value).ToString());
        Assert.Equal("Later", graph.Lines[1].Label);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ColorValues_CannotInjectOtherRelationshipStyleDeclarations() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Nodes + "Rel(a,b,\"Target\")\nUpdateRelStyle(a,b,$textColor=\"red,stroke:white\")");
        PixelGraph.Line line = Assert.Single(Arrange(document, true).Lines);
        Assert.Equal(DefaultInk(true), line.Color);
        Assert.Equal(DefaultInk(true), line.Stroke);
        Assert.Equal("red,stroke:white", document.Text(Assert.Single(document.Diagnostics.ToArray()).Span).ToString());
    }

    // Mermaid 13 inks a relation with the page's textColor in every theme (diagram-c4 theme/table.ts `c4RelationColor`, D714).
    private static int DefaultInk(bool modern) => (modern ? DiagramTheme.Default : DiagramTheme.Classic).Text.Rgb;

    private static PixelGraph Arrange(MermaidDocument document, bool modern) {
        string? title = null;
        return Assert.IsType<PixelGraph>(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, ref title));
    }
}
