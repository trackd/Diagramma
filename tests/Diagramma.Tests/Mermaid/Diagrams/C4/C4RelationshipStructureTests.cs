namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialAllocations.Name)]
public sealed class C4RelationshipStructureTests {
    private const string Body = "C4Context\nSystem(a,\"A\")\nSystem(b,\"B\")\nSystem(c,\"C\")\n";

    [Fact]
    public void DeclarationEndpoint_ChangesTheConnectionAndPreservesOriginalSyntax() {
        const string source = Body + "Rel(a,b,\"Moved source\",$from=\"c\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Scene(document, true);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("c", scene.Parts[edge.From].Id);
        Assert.Equal("b", scene.Parts[edge.To].Id);
        Assert.Equal("Moved source", edge.Text);
        Assert.Equal("Rel(a,b,\"Moved source\",$from=\"c\")", document.Text(edge.SourceSpan!.Value).ToString());
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetargetedPair_ReceivesLaterNewPairStylesAndIgnoresOldPairStyles(bool modern) {
        const string source = Body + "Rel(a,b,\"Original\")\nUpdateRelStyle(a,b,$to=\"c\")\nUpdateRelStyle(a,c,$label=\"Updated\",$lineColor=\"red\")\nUpdateRelStyle(a,b,$label=\"Wrong old pair\",$lineColor=\"blue\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Scene(document, modern);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("a", scene.Parts[edge.From].Id);
        Assert.Equal("c", scene.Parts[edge.To].Id);
        Assert.Equal("Updated", edge.Text);
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4Layout.Arrange(document, Options(modern), ref title));
        Assert.Equal(0xff0000, Assert.Single(graph.Lines).Stroke);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void Retargeting_UpdatesEveryCapturedPriorRelationAndLeavesFutureRelationsAlone() {
        const string source = Body + "Rel(a,b,\"First\")\nRel(a,b,\"Second\")\nUpdateRelStyle(a,b,$from=\"c\",$to=\"a\")\nUpdateRelStyle(c,a,$label=\"Captured\")\nRel(a,b,\"Future\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Scene(document, true);
        ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(3, edges.Length);
        Assert.Equal(new[] { "Captured", "Captured", "Future" }, edges.Select(edge => edge.Text));
        Assert.Equal(new[] { "c", "c", "a" }, edges.Select(edge => scene.Parts[edge.From].Id));
        Assert.Equal(new[] { "a", "a", "b" }, edges.Select(edge => scene.Parts[edge.To].Id));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void RepeatedEndpointArguments_StayOnOneCapturedRelationshipAndUseTheFinalPair() {
        const string source = Body + "Rel(a,b,\"Original\")\nUpdateRelStyle(a,b,$from=\"b\",$from=\"c\",$to=\"a\",$to=\"c\")\nUpdateRelStyle(c,c,$label=\"Self\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Scene(document, true);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("Self", edge.Text);
        Assert.Equal("c", scene.Parts[edge.From].Id);
        Assert.Equal(edge.From, edge.To);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void NamedEndpointInLabelSlot_LeavesTheLabelEmptyAndMovesTheEndpoint() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body + "Rel(a,b,$from=\"c\")");
        PixelScene scene = Scene(document, true);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("c", scene.Parts[edge.From].Id);
        Assert.Equal("b", scene.Parts[edge.To].Id);
        Assert.Empty(edge.Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void IndexedRelationship_RetainsItsIndexAndSourceAfterRetargeting() {
        const string source = Body + "RelIndex(7,a,b,\"Indexed\",$to=\"c\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Scene(document, true);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("a", scene.Parts[edge.From].Id);
        Assert.Equal("c", scene.Parts[edge.To].Id);
        Assert.Equal("Indexed", edge.Text); // the written index is drawn by no diagram but C4Dynamic, which numbers by order
        Assert.StartsWith("RelIndex(7,a,b", document.Text(edge.SourceSpan!.Value).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void RetargetedAlias_IsValidatedAgainstTheFinalElementBindings() {
        const string source = Body + "Rel(a,b,\"Alias target\")\nUpdateRelStyle(a,b,$to=\"renamed\")\nUpdateElementStyle(c,$alias=\"renamed\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Scene(document, true);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("renamed", scene.Parts[edge.To].Id);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void WarmedRelationshipReplay_PreservesUpdatedEndpointAndLabelSpansWithoutAllocating() {
        const string source = Body + "Rel(a,b,\"Original\")\nUpdateRelStyle(a,b,$to=\"c\")\nUpdateRelStyle(a,c,$label=\"Final\")";
        using var context = new MermaidParserContext();
        SourceSpan endpoint = default, label = default;
        bool valid = false;
        void Read() {
            MermaidDocument document = context.ParseReused(source);
            int row = 1;
            while (document.Row(row).Kind != SyntaxKind.C4Relationship)
                row++;
            Span<SourceSpan> fields = stackalloc SourceSpan[(int)C4Arguments.Role.Count];
            valid = C4Arguments.Read(document, row, fields, out _, out _, includeStyles: true);
            endpoint = fields[(int)C4Arguments.Role.To];
            label = fields[(int)C4Arguments.Role.Label];
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.True(valid);
        MermaidDocument parsed = context.ParseReused(source);
        Assert.Equal("\"c\"", parsed.Text(endpoint).ToString());
        Assert.Equal(source.IndexOf("$to=", StringComparison.Ordinal) + 4, endpoint.Start);
        Assert.Equal("\"Final\"", parsed.Text(label).ToString());
        Assert.Equal(source.IndexOf("$label=", StringComparison.Ordinal) + 7, label.Start);
    }

    public static TheoryData<bool, bool, string, string, bool, string> KindCases() {
        var data = new TheoryData<bool, bool, string, string, bool, string>();
        foreach (bool modern in new[] { false, true }) {
            foreach (bool declaration in new[] { false, true }) {
                foreach ((string, string, bool, string) item in new[] {
                    ("rel", "Rel", false, "a"), ("birel", "BiRel", true, "a"), ("rel_b", "Rel_Back", false, "b"),
                    ("rel_u", "Rel_U", false, "a"), ("rel_d", "Rel_D", false, "a"),
                    ("rel_l", "Rel_L", false, "a"), ("rel_r", "Rel_R", false, "a"),
                    ("unknown", "Rel", false, "a"), ("Rel_R", "Rel", false, "a"),
                }) {
                    data.Add(modern, declaration, item.Item1, item.Item2, item.Item3, item.Item4);
                }
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(KindCases))]
    public void NamedKind_UsesCanonicalArrowsAndTheEquivalentAuthoredMacroPorts(bool modern, bool declaration, string kind, string macro, bool startArrow, string from) {
        string source = Body + (declaration ? "Rel(a,b,\"Kind\",$type=\"" + kind + "\")"
            : "Rel_U(a,b,\"Kind\")\nUpdateRelStyle(a,b,$type=\"" + kind + "\")");
        using var actualContext = new MermaidParserContext();
        using var expectedContext = new MermaidParserContext();
        MermaidDocument document = actualContext.ParseReused(source);
        string? title = null;
        PixelGraph actual = Assert.IsType<PixelGraph>(C4Layout.Arrange(document, Options(modern), ref title));
        PixelGraph expected = Assert.IsType<PixelGraph>(C4Layout.Arrange(expectedContext.ParseReused(Body + macro + "(a,b,\"Kind\")"), Options(modern), ref title));
        PixelGraph.Line line = Assert.Single(actual.Lines);
        Assert.Equal(startArrow ? 2 : 1, (line.Start == EdgeMarker.Arrow ? 1 : 0) + (line.End == EdgeMarker.Arrow ? 1 : 0));
        Assert.Equal(expected.Lines[0].Start, line.Start);
        Assert.Equal(expected.Lines[0].End, line.End);
        Assert.Equal(from, actual.Boxes[line.Reversed ? actual.Graph.Edges[0].To : actual.Graph.Edges[0].From].Id);
        Assert.Equal(expected.Graph.Route(0).ToArray(), actual.Graph.Route(0).ToArray());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("$from")]
    [InlineData("$to")]
    public void UnknownRetargetedEndpoint_ReportsItsOriginalValueOnce(string role) {
        string source = Body + "Rel(a,b,\"Original\")\nUpdateRelStyle(a,b," + role + "=\"missing\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Null(OrNull.Arrange(document, Options(true)));
        Assert.Null(OrNull.Arrange(document, Options(true)));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidEdge, error.Code);
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.Equal("missing", document.Text(error.Span).ToString());
        Assert.Equal(source.LastIndexOf("missing", StringComparison.Ordinal), error.Span.Start);
    }

    [Theory]
    [InlineData(5, "c")]
    [InlineData(6, "b")]
    public void NamedEndpointInOffsetSlots_UsesTheNativeConsumedSlotBoundary(int slot, string target) {
        var arguments = new List<string> { "a", "b" };
        while (arguments.Count < slot)
            arguments.Add(arguments.Count < 4 ? "\"\"" : "\"0\"");
        arguments.Add("$to=\"c\"");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body + "Rel(a,b,\"Original\")\nUpdateRelStyle(" + string.Join(',', arguments) + ")");
        PixelScene scene = Scene(document, true);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal(target, scene.Parts[edge.To].Id);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ReversedSemanticKind_DoesNotChangeWhichWrittenPairReceivesStyles() {
        const string source = Body + "Rel(a,b,\"Original\",$type=\"rel_b\")\nUpdateRelStyle(b,a,$label=\"Wrong drawn pair\")\nUpdateRelStyle(a,b,$label=\"Authored pair\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Scene(document, true);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("b", scene.Parts[edge.From].Id);
        Assert.Equal("a", scene.Parts[edge.To].Id);
        Assert.Equal("Authored pair", edge.Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static PixelLayoutOptions Options(bool modern) => new() { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
    private static PixelScene Scene(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(modern)));

    [Fact]
    public void AnAliasOfAnElementAndABoundary_IsTheElementsInText() {
        const string source = "C4Context\nBoundary(box, \"Outer\") {\nSystem(web, \"Web\")\n}\nSystem(END, \"Mail\")\nRel(web, END, \"Sends\")";
        Assert.Equal(Text("mail"), Text("box"));

        static string Text(string alias) {
            return MermaidDiagram.ArrangeText(source.Replace("END", alias, StringComparison.Ordinal))!.ToText(CellCharset.Unicode);
        }
    }
}
