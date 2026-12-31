using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialAllocations.Name)]
public sealed class C4BoundaryParentTests {
    private const string Groups = "C4Context\nSystem_Boundary(left,\"Left\") {\nSystem(a,\"A\")\n}\nSystem_Boundary(right,\"Right\") {\nSystem(b,\"B\")\n}\n";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KnownParent_MovesTheElementAndItsRelationshipWithoutChangingSyntax(bool modern) {
        const string source = Groups + "UpdateElementStyle(a,$parentBoundary=\"right\")\nRel(a,b,\"Same group\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Arrange(document, modern);
        AssertParent(graph, "a", "right");
        AssertParent(graph, "b", "right");
        for (int row = 1; row < document.NodeCount; row++) {
            if (document.Row(row).Kind == SyntaxKind.C4Element && document.Text(document.Table<C4CallData>().Items[document.Row(row).Payload].Id) is "a")
                Assert.Equal("left", document.Text(document.Table<C4CallData>().Items[document.Row(document.Row(row).Parent).Payload].Id).ToString());
        }

        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(modern)));
        AssertInside(scene, "a", "right");
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("a", scene.Parts[edge.From].Id);
        Assert.Equal("b", scene.Parts[edge.To].Id);
        Assert.Equal("Rel(a,b,\"Same group\")", document.Text(edge.SourceSpan!.Value).ToString());
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BoundaryParent_MovesTheWholeSubtreeAndKeepsChildIdentity(bool modern) {
        const string source = "C4Context\nSystem_Boundary(left,\"Left\") {\nSystem_Boundary(inner,\"Inner\") {\nSystem(a,\"A\")\n}\n}\nSystem_Boundary(right,\"Right\") {\nSystem(b,\"B\")\n}\nUpdateElementStyle(inner,$parentBoundary=\"right\")\nRel(a,b,\"Moved subtree\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Arrange(document, modern);
        AssertParent(graph, "inner", "right");
        AssertParent(graph, "a", "inner");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(modern)));
        AssertInside(scene, "inner", "right");
        AssertInside(scene, "a", "inner");
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal(3, scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void GlobalParent_MovesAnElementBackToTheRoot() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Groups + "UpdateElementStyle(a,$parentBoundary=\"global\")");
        PixelGraph graph = Arrange(document, true);
        AssertParent(graph, "a", null);
        AssertParent(graph, "b", "right");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void NamedGlobalBoundary_TakesPrecedenceOverTheRootSentinel() {
        const string source = "C4Context\nSystem_Boundary(global,\"Named global\") {\nSystem(a,\"A\")\n}\nSystem(b,\"B\")\nUpdateElementStyle(b,$parentBoundary=\"global\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Arrange(document, true);
        AssertParent(graph, "b", "global");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("RIGHT")]
    [InlineData("later")]
    public void UnknownOrFutureParent_KeepsMembershipAndWarnsAtTheWrittenValue(string parent) {
        string source = Groups + "UpdateElementStyle(a,$parentBoundary=\"" + parent + "\")\nSystem_Boundary(later,\"Later\") {\nSystem(c,\"C\")\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        AssertParent(Arrange(document, true), "a", "left");
        AssertParent(Arrange(document, true), "a", "left");
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.Equal(parent, document.Text(warning.Span).ToString());
        Assert.Equal(source.IndexOf("\"" + parent + "\"", StringComparison.Ordinal) + 1, warning.Span.Start);
        Assert.False(document.HasErrors);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LaterDeclaration_RestoresLexicalParentButInheritsOrdinaryFields(bool modern) {
        const string source = Groups + "UpdateElementStyle(a,$parentBoundary=\"right\",$bgColor=\"red\")\nSystem(a,\"Final at root\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Arrange(document, modern);
        AssertParent(graph, "a", null);
        PixelGraph.Box box = Assert.Single(graph.Boxes, item => item.Id == "a");
        Assert.Equal(0xff0000, box.Fill);
        Assert.Equal("Final at root\n[Software System]", box.Label);
        Assert.Equal(4, graph.Boxes.Count);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void RenamingAParent_KeepsMovedChildrenAttachedWhenTheOldAliasIsReused() {
        const string source = Groups + "UpdateElementStyle(a,$parentBoundary=\"right\")\nUpdateElementStyle(right,$alias=\"panel\")\nSystem_Boundary(right,\"New right\") {\nSystem(c,\"C\")\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Arrange(document, true);
        AssertParent(graph, "a", "panel");
        AssertParent(graph, "b", "panel");
        AssertParent(graph, "c", "right");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void MissingStyleTarget_DoesNotApplyParentUpdatesToAFutureDeclaration() {
        const string source = Groups + "UpdateElementStyle(future,$parentBoundary=\"right\")\nSystem(future,\"Future\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        AssertParent(Arrange(document, true), "future", null);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("self")]
    [InlineData("ancestor")]
    public void CyclicFinalParents_ReturnASourceDiagnosticInsteadOfEnteringLayout(string mode) {
        string source = mode == "self" ? Groups + "UpdateElementStyle(left,$parentBoundary=\"left\")"
            : "C4Context\nSystem_Boundary(outer,\"Outer\") {\nSystem_Boundary(inner,\"Inner\") {\nSystem(a,\"A\")\n}\n}\nUpdateElementStyle(outer,$parentBoundary=\"inner\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Null(OrNull.Arrange(document, Options(true)));
        Assert.Null(OrNull.Arrange(document, Options(true)));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.CyclicContainment, error.Code);
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.Equal(mode == "self" ? "left" : "inner", document.Text(error.Span).ToString());
        Assert.Equal(source.LastIndexOf('$') + "$parentBoundary=\"".Length, error.Span.Start);
    }

    [Fact]
    public void EffectiveDepthBudget_AllowsMovingALexicallyDeepBoundaryToTheRoot() {
        const string source = "C4Context\nSystem_Boundary(outer,\"Outer\") {\nSystem_Boundary(inner,\"Inner\") {\nSystem(a,\"A\")\n}\n}\nUpdateElementStyle(inner,$parentBoundary=\"global\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4Layout.Arrange(document, Options(true) with { MaxDepth = 1 }, ref title));
        AssertParent(graph, "inner", null);
        AssertParent(graph, "a", "inner");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EffectiveDepthBudget_RejectsADeeperMoveAndAllowsALargerBudgetWithoutReparsing(bool modern) {
        const string source = "C4Context\nSystem_Boundary(outer,\"Outer\") {\nSystem_Boundary(inner,\"Inner\") {\nSystem(a,\"A\")\n}\n}\nSystem_Boundary(moved,\"Moved\") {\nSystem(b,\"B\")\n}\nUpdateElementStyle(moved,$parentBoundary=\"inner\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelLayoutOptions options = Options(modern) with { MaxDepth = 2 };
        Assert.Null(OrNull.Arrange(document, options));
        Assert.Null(OrNull.Arrange(document, options));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NestingTooDeep, error.Code);
        Assert.Equal("inner", document.Text(error.Span).ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options with { MaxDepth = 3 }));
        AssertInside(scene, "moved", "inner");
        AssertInside(scene, "b", "moved");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void TemporaryCycle_CanBeRepairedByALaterUpdateOrDeclaration() {
        using var context = new MermaidParserContext();
        MermaidDocument updated = context.ParseReused(Groups + "UpdateElementStyle(left,$parentBoundary=\"left\")\nUpdateElementStyle(left,$parentBoundary=\"right\")");
        AssertParent(Arrange(updated, true), "left", "right");
        Assert.Empty(updated.Diagnostics.ToArray());
        MermaidDocument declared = context.ParseReused(Groups + "UpdateElementStyle(left,$parentBoundary=\"left\")\nSystem_Boundary(left,\"Restored root\") {\nSystem(c,\"C\")\n}");
        PixelGraph graph = Arrange(declared, true);
        AssertParent(graph, "left", null);
        AssertParent(graph, "a", "left");
        AssertParent(graph, "c", "left");
        Assert.Empty(declared.Diagnostics.ToArray());
    }

    [Fact]
    public void EveryParentArgument_RunsInOrderOnTheInitiallyBoundTarget() {
        const string source = Groups + "UpdateElementStyle(a,$parentBoundary=\"missing\",$alias=\"moved\",$parentBoundary=\"right\",$label=\"Final\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Arrange(document, true);
        AssertParent(graph, "moved", "right");
        Assert.Equal("Final\n[Software System]", Assert.Single(graph.Boxes, box => box.Id == "moved").Label);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal("missing", document.Text(warning.Span).ToString());
    }

    [Fact]
    public void ParentLookup_ObservesAnEarlierAliasArgumentWithinTheSameCall() {
        using var context = new MermaidParserContext();
        MermaidDocument unknownFirst = context.ParseReused(Groups + "UpdateElementStyle(left,$parentBoundary=\"panel\",$alias=\"panel\")");
        AssertParent(Arrange(unknownFirst, true), "panel", null);
        Assert.Equal("panel", unknownFirst.Text(Assert.Single(unknownFirst.Diagnostics.ToArray()).Span).ToString());
        MermaidDocument knownFirst = context.ParseReused(Groups + "UpdateElementStyle(left,$alias=\"panel\",$parentBoundary=\"panel\")");
        Assert.Null(OrNull.Arrange(knownFirst, Options(true)));
        Assert.Equal(DiagnosticCode.CyclicContainment, Assert.Single(knownFirst.Diagnostics.ToArray()).Code);
    }

    [Fact]
    public void WarmedParentBindings_KeepSourceSpansWithoutAllocating() {
        const string source = Groups + "UpdateElementStyle(a,$parentBoundary=\"right\")";
        using var context = new MermaidParserContext();
        bool valid = false;
        int parent = -1;
        void Read() {
            MermaidDocument document = context.ParseReused(source);
            using var structure = C4Structure.Create(document, true, 10, out valid);
            int row = structure.Endpoint(document, new SourceSpan(source.IndexOf("a,", StringComparison.Ordinal), 1));
            parent = structure.Parent(row);
            valid &= structure.Validate(document, 10);
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.True(valid);
        MermaidDocument parsed = context.ParseReused(source);
        Assert.Equal("right", parsed.Text(parsed.Table<C4CallData>().Items[parsed.Row(parent).Payload].Id).ToString());
        Assert.Empty(parsed.Diagnostics.ToArray());
    }

    private static void AssertParent(PixelGraph graph, string child, string? parent) {
        PixelGraph.Box box = Assert.Single(graph.Boxes, item => item.Id == child);
        Assert.Equal(parent, box.Parent < 0 ? null : graph.Boxes[box.Parent].Id);
    }

    private static void AssertInside(PixelScene scene, string child, string parent) {
        ScenePart[] parts = scene.Parts.ToArray();
        int leaf = Array.FindIndex(parts, item => item.Id == child);
        int group = Array.FindIndex(parts, item => item.Id == parent);
        Assert.True(leaf >= 0 && group >= 0);
        (Vector2 Min, Vector2 Max) inner = scene.PartBounds(leaf);
        (Vector2 Min, Vector2 Max) outer = scene.PartBounds(group);
        Assert.Equal(inner.Min, Vector2.Clamp(inner.Min, outer.Min, outer.Max));
        Assert.Equal(inner.Max, Vector2.Clamp(inner.Max, outer.Min, outer.Max));
    }

    private static PixelLayoutOptions Options(bool modern) => new() { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
    private static PixelGraph Arrange(MermaidDocument document, bool modern) {
        string? title = null;
        return Assert.IsType<PixelGraph>(C4Layout.Arrange(document, Options(modern), ref title));
    }
}
