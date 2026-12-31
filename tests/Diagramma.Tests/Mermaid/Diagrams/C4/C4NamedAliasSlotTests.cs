namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialAllocations.Name)]
public sealed class C4NamedAliasSlotTests {
    [Fact]
    public void NamedAliasAndLabel_RenderWithTheirOriginalArgumentSpans() {
        const string source = "C4Context\nSystem($alias=\"a\",$label=\"A\")\nSystem(b,\"B\")\nRel(a,b,\"Uses\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        PixelScene scene = Scene(document, true);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("a", scene.Parts[edge.From].Id);
        Assert.Equal("A\n[Software System]", scene.Parts[edge.From].Text);
        Assert.Equal("System($alias=\"a\",$label=\"A\")", document.Text(scene.Parts[edge.From].SourceSpan!.Value).ToString());
        foreach (C4Element element in document.Descendants<C4Element>()) {
            if (element.Node.Text.StartsWith("System($alias")) {
                Assert.Empty(element.Alias.ToString());
                Assert.True(element.AliasSpan.IsEmpty);
                Assert.False(element.HasAlias);
                Assert.True(element.IsEffective);
            }
            else {
                Assert.True(element.HasAlias);
                Assert.Equal("b", element.Alias.ToString());
            }
        }

        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void NamedBoundaryAlias_KeepsItsChildrenAndGroupEndpoints() {
        const string source = "C4Context\nSystem_Boundary($alias=\"group\",$label=\"Group\") {\nSystem($alias=\"a\",$label=\"A\")\n}\nSystem(b,\"B\")\nRel(group,b,\"Group connection\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Arrange(document, true);
        Assert.Equal(new[] { "group", "a", "b" }, graph.Boxes.Select(box => box.Id));
        Assert.Equal(0, graph.Boxes[1].Parent);
        PixelScene scene = Scene(document, true);
        Assert.Equal("group", scene.Parts[Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge).From].Id);
        foreach (C4Boundary boundary in document.Descendants<C4Boundary>()) {
            Assert.Empty(boundary.Alias.ToString());
            Assert.True(boundary.AliasSpan.IsEmpty);
            Assert.False(boundary.HasAlias);
            Assert.True(boundary.IsClosed);
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void AnonymousElements_StayDistinctAndTheirPositionalLabelsWin() {
        const string source = "C4Context\nSystem($label=\"Ignored first label\",\"First\")\nSystem($label=\"Ignored second label\",\"Second\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Arrange(document, true);
        Assert.Equal(new[] { "", "" }, graph.Boxes.Select(box => box.Id));
        Assert.Equal(new[] { "First\n[Software System]", "Second\n[Software System]" }, graph.Boxes.Select(box => box.Label));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void AnonymousBoundaries_KeepSeparateMembershipDespiteTheirEmptyRawAliases() {
        const string source = "C4Context\nSystem_Boundary($label=\"Ignored\",\"First\") {\nSystem(a,\"A\")\n}\nSystem_Boundary($label=\"Ignored\",\"Second\") {\nSystem(b,\"B\")\n}\nRel(a,b,\"Separate groups\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Arrange(document, true);
        Assert.Equal(new[] { "", "a", "", "b" }, graph.Boxes.Select(box => box.Id));
        Assert.Equal(0, graph.Boxes[1].Parent);
        Assert.Equal(2, graph.Boxes[3].Parent);
        Assert.Equal("First\n[SYSTEM]", graph.Boxes[0].Label);
        Assert.Equal("Second\n[SYSTEM]", graph.Boxes[2].Label);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NamedFirstDeclarations_CreateFreshIdentitiesBeforeAliasCollisionLookup(bool modern) {
        const string source = "C4Context\nSystem($alias=\"a\",$label=\"First\")\nSystem($alias=\"a\",$label=\"Second\")\nSystem(a,\"Final first\")\nUpdateElementStyle(a,$bgColor=\"red\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Arrange(document, modern);
        Assert.Equal(new[] { "a", "a" }, graph.Boxes.Select(box => box.Id));
        Assert.Equal(new[] { "Final first\n[Software System]", "Second\n[Software System]" }, graph.Boxes.Select(box => box.Label));
        Assert.Equal(0xff0000, graph.Boxes[0].Fill);
        Assert.Equal(C4Palette.Fill(modern, "system", false), graph.Boxes[1].Fill);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnonymousDeclaration_CanAcquireAnAliasAndInheritFieldsIntoALaterDeclaration(bool modern) {
        const string source = "C4Context\nSystem($bgColor=\"red\",\"Original\",$alias=\"a\")\nSystem(a,\"Final\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph.Box box = Assert.Single(Arrange(document, modern).Boxes);
        Assert.Equal("a", box.Id);
        Assert.Equal("Final\n[Software System]", box.Label);
        Assert.Equal(0xff0000, box.Fill);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void AnonymousAliases_AreNotEmptyEndpointBindings() {
        const string source = "C4Context\nSystem($label=\"Ignored\",\"Anonymous\")\nSystem(b,\"B\")\nRel(\"\",b,\"Missing binding\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(document.HasErrors);
        Assert.Null(OrNull.Arrange(document, Options(true)));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidEdge, error.Code);
        Assert.StartsWith("Rel(", document.Text(error.Span).ToString());
    }

    [Fact]
    public void NamedFirstDeclarations_ConsumeTheBudgetAsDistinctNodes() {
        const string source = "C4Context\nSystem($alias=\"a\",$label=\"First\")\nSystem($alias=\"a\",$label=\"Second\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Null(OrNull.Arrange(document, Options(true) with { MaxNodes = 1 }));
        Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(document.Diagnostics.ToArray()).Code);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true) with { MaxNodes = 2 }));
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
    }

    [Fact]
    public void WarmedNamedAliasSlots_KeepSpansWithoutAllocating() {
        const string source = "C4Context\nSystem($alias=\"a\",$label=\"A\")";
        using var context = new MermaidParserContext();
        SourceSpan alias = default;
        bool valid = false;
        void Read() {
            MermaidDocument document = context.ParseReused(source);
            using var structure = C4Structure.Create(document, C4Structure.HasUpdates(document), 10, out valid);
            int row = structure.Endpoint(document, new SourceSpan(source.IndexOf("\"a\"", StringComparison.Ordinal) + 1, 1));
            alias = structure.Alias(row);
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.True(valid);
        Assert.Equal(source.IndexOf("\"a\"", StringComparison.Ordinal) + 1, alias.Start);
        Assert.Equal(1, alias.Length);
    }

    [Fact]
    public void NamedAliasSlots_AreReadInTextAsInPixels() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\nSystem($alias=\"a\",$label=\"A\")");
        Assert.False(document.HasErrors);
        // Mermaid 13's text draws the element by its named label; the text refused named slots (NotRendered).
        Assert.True(C4Layout.Arrange(document, 80, out TextScene? cells));
        Assert.Contains("A", Assert.IsType<TextScene>(cells).ToText(CellCharset.Unicode), StringComparison.Ordinal);
        Assert.Empty(document.Diagnostics.ToArray());
        PixelScene scene = Scene(document, true);
        Assert.Equal("a", Assert.Single(scene.Parts).Id);
    }

    [Fact]
    public void ReusingParserContext_DoesNotCarryAnonymousOwnersOrPresenceFlagsForward() {
        using var context = new MermaidParserContext();
        PixelScene first = Scene(context.ParseReused("C4Context\nSystem($label=\"Ignored\",\"Anonymous\")"), true);
        MermaidDocument next = context.ParseReused("C4Context\nSystem(a,\"Next\")");
        Assert.False(C4Structure.HasUpdates(next));
        PixelScene second = Scene(next, true);
        Assert.Equal("", Assert.Single(first.Parts).Id);
        Assert.Equal("Anonymous\n[Software System]", Assert.Single(first.Parts).Text);
        Assert.Equal("a", Assert.Single(second.Parts).Id);
        Assert.Equal("Next\n[Software System]", Assert.Single(second.Parts).Text);
        Assert.Empty(next.Diagnostics.ToArray());
    }

    private static PixelLayoutOptions Options(bool modern) => new() { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
    private static PixelScene Scene(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(modern)));
    private static PixelGraph Arrange(MermaidDocument document, bool modern) {
        string? title = null;
        return Assert.IsType<PixelGraph>(C4Layout.Arrange(document, Options(modern), ref title));
    }

    [Fact]
    public void Text_ReadsAliasesAndParentBoundaryUpdates() {
        // c4-cases named-alias and named-parent-boundary: Mermaid 13's text follows `$alias` and `$parentBoundary` as the SVG does;
        // the text refused any structural update (NotRendered).
        using var context = new MermaidParserContext();
        MermaidDocument aliased = context.ParseReused("C4Context\nPerson(a, \"A\", $alias=\"q\")\nPerson(b, \"B\")\nRel(q, b, \"x\")");
        Assert.True(C4Layout.Arrange(aliased, 80, out TextScene? drawn));
        string text = Assert.IsType<TextScene>(drawn).ToText(CellCharset.Unicode);
        Assert.Contains("x", text, StringComparison.Ordinal);
        Assert.Contains("▼", text, StringComparison.Ordinal);
        MermaidDocument moved = context.ParseReused("C4Context\nBoundary(b, \"B\") {\nPerson(a, \"A\")\n}\nPerson(c, \"C\")\nUpdateElementStyle(c, $parentBoundary=\"b\")");
        Assert.True(C4Layout.Arrange(moved, 80, out drawn));
        string[] lines = Assert.IsType<TextScene>(drawn).ToText(CellCharset.Unicode).Split('\n');
        // C sits inside B's frame, on A's row.
        string row = Assert.Single(lines, line => line.Contains("👤 C", StringComparison.Ordinal));
        Assert.Contains("👤 A", row, StringComparison.Ordinal);
        Assert.StartsWith("│", row.TrimStart(), StringComparison.Ordinal);
    }
}
