namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4RelationshipStyleScopeTests {
    private const string Nodes = "C4Context\nSystem(a,\"A\")\nSystem(b,\"B\")\n";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RelationshipStyles_OnlyAffectEarlierAuthoredDirectedPairs(bool modern) {
        const string body = "Rel(a,b,\"Earlier\")\nRel(b,a,\"Reverse\")\nUpdateRelStyle(a,b,$textColor=\"#123456\",$lineColor=\"#abcdef\")\nRel(a,b,\"Later\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Nodes + body);
        PixelGraph graph = Arrange(document, modern);
        Assert.Equal(3, graph.Lines.Count);
        AssertStyle(graph, "Earlier", 0x123456, 0xabcdef);
        AssertStyle(graph, "Reverse", DefaultInk(modern), DefaultInk(modern));
        AssertStyle(graph, "Later", DefaultInk(modern), DefaultInk(modern));
        var drawing = new PixelSceneBuilder();
        graph.Draw(drawing, null);
        Assert.Equal(0x123456, Assert.Single(drawing.Labels, label => label.Value == "Earlier").Color);
        Assert.Equal(DefaultInk(modern), Assert.Single(drawing.Labels, label => label.Value == "Later").Color);
        foreach (PixelGraph.Line line in graph.Lines)
            Assert.StartsWith("Rel(", document.Text(line.SourceSpan!.Value).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("Rel_Back", false, true)]
    [InlineData("Rel_Back", true, false)]
    [InlineData("BiRel", false, true)]
    [InlineData("BiRel", true, false)]
    public void AuthoredPairIdentity_IsIndependentOfArrowDirection(string macro, bool reverseStyle, bool styled) {
        foreach (bool modern in new[] { false, true }) {
            using var context = new MermaidParserContext();
            string pair = reverseStyle ? "b,a" : "a,b";
            MermaidDocument document = context.ParseReused(Nodes + macro + "(a,b,\"Target\")\nUpdateRelStyle(" + pair + ",$textColor=\"#123456\",$lineColor=\"#abcdef\")");
            PixelGraph graph = Arrange(document, modern);
            Assert.Single(graph.Lines);
            AssertStyle(graph, "Target", styled ? 0x123456 : DefaultInk(modern), styled ? 0xabcdef : DefaultInk(modern));
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RepeatedStyles_UpdateEveryEarlierDuplicateAndKeepSelfPairsSeparate(bool modern) {
        const string body = "Rel(a,b,\"First\")\nRel(a,b,\"Second\")\nRel(a,a,\"Self\")\nUpdateRelStyle(a,b,$textColor=\"red\")\nUpdateRelStyle(a,b,$textColor=\"#123456\",$lineColor=\"#abcdef\")\nUpdateRelStyle(a,a,$textColor=\"#654321\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Nodes + body);
        PixelGraph graph = Arrange(document, modern);
        Assert.Equal(3, graph.Lines.Count);
        AssertStyle(graph, "First", 0x123456, 0xabcdef);
        AssertStyle(graph, "Second", 0x123456, 0xabcdef);
        AssertStyle(graph, "Self", 0x654321, DefaultInk(modern));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("a,b")]
    [InlineData("missing,b")]
    public void StylesWithoutAnEarlierPair_AreNoopsAndDoNotColorFutureRelations(string pair) {
        foreach (bool modern in new[] { false, true }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(Nodes + "UpdateRelStyle(" + pair + ",$textColor=\"#123456\")\nRel(a,b,\"Later\")");
            PixelGraph graph = Arrange(document, modern);
            Assert.Single(graph.Lines);
            AssertStyle(graph, "Later", DefaultInk(modern), DefaultInk(modern));
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    private static PixelGraph Arrange(MermaidDocument document, bool modern) {
        string? title = null;
        return Assert.IsType<PixelGraph>(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, ref title));
    }

    // Mermaid 13 inks a relation with the page's textColor in every theme (diagram-c4 theme/table.ts `c4RelationColor`, D714).
    private static int DefaultInk(bool modern) => (modern ? DiagramTheme.Default : DiagramTheme.Classic).Text.Rgb;

    private static void AssertStyle(PixelGraph graph, string label, int text, int stroke) {
        PixelGraph.Line line = Assert.Single(graph.Lines, line => line.Label == label);
        Assert.Equal(text, line.Color);
        Assert.Equal(stroke, line.Stroke);
    }
}
