namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialAllocations.Name)]
public sealed class C4DeclarationStructureTests {
    [Fact]
    public void DeclarationAlias_ResolvesNewEndpointsAndRetainsTheAuthoredAlias() {
        const string source = "C4Context\nSystem(a,\"Original\",$alias=\"renamed\")\nSystem(b,\"B\")\nRel(renamed,b,\"Uses\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true)));
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("renamed", scene.Parts[edge.From].Id);
        Assert.Equal("Original\n[Software System]", scene.Parts[edge.From].Text);
        Assert.Equal("System(a,\"Original\",$alias=\"renamed\")", document.Text(scene.Parts[edge.From].SourceSpan!.Value).ToString());
        foreach (C4Element element in document.Descendants<C4Element>()) {
            if (element.Alias is "a")
                Assert.Contains("$alias", element.Node.Text.ToString());
        }

        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ReusingADeclarationAliasName_UpdatesOneIdentityWhileTheOldNameCreatesAnother() {
        const string source = "C4Context\nPerson(a,\"Original\",\"Inherited\",$alias=\"renamed\")\nSystem(renamed,\"Final\")\nSystem(a,\"New old name\")\nRel(renamed,a,\"Distinct\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Arrange(document, true);
        Assert.Equal(new[] { "renamed", "a" }, graph.Boxes.Select(box => box.Id));
        Assert.Equal("Final\n[Software System]\nInherited", graph.Boxes[0].Label);
        Assert.Equal("New old name\n[Software System]", graph.Boxes[1].Label);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void BoundaryDeclarationAlias_KeepsChildrenAndLaterDeclarationsOnItsIdentity() {
        const string source = "C4Context\nSystem_Boundary(group,\"Original group\",$alias=\"panel\") {\nSystem(a,\"A\")\n}\nSystem_Boundary(panel,\"Final group\") {\nSystem(b,\"B\")\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Arrange(document, true);
        Assert.Equal(new[] { "panel", "a", "b" }, graph.Boxes.Select(box => box.Id));
        Assert.Equal("Final group\n[SYSTEM]", graph.Boxes[0].Label);
        Assert.Equal(0, graph.Boxes[1].Parent);
        Assert.Equal(0, graph.Boxes[2].Parent);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void DeclarationAliasCollision_ExecutesEveryIntermediateRename() {
        const string source = "C4Context\nSystem(a,\"A\")\nSystem(b,\"B\")\nSystem(a,\"Final A\",$alias=\"b\",$alias=\"c\")\nUpdateElementStyle(b,$label=\"Wrong recovered B\")\nSystem(b,\"New B\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Arrange(document, true);
        Assert.Equal(new[] { "c", "b", "b" }, graph.Boxes.Select(box => box.Id));
        Assert.Equal(new[] { "Final A\n[Software System]", "B\n[Software System]", "New B\n[Software System]" }, graph.Boxes.Select(box => box.Label));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeclarationStructureResets_KeepLexicalParentAndMacroKind(bool modern) {
        const string source = "C4Context\nSystem_Boundary(group,\"Group\") {\nSystem(b,\"B\")\n}\nSystem(a,\"A\",$parentBoundary=\"group\",$typeC4Shape=\"person\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Arrange(document, modern);
        PixelGraph.Box box = Assert.Single(graph.Boxes, item => item.Id == "a");
        Assert.Equal(-1, box.Parent);
        Assert.Equal("A\n[Software System]", box.Label);
        Assert.Equal(PixelShapes.C4Box, box.Shape);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("Node(group,\"Group\",\"Type\",\"Description\",$alias=\"ignored\") {\nSystem(a,\"A\")\n}", "group")]
    [InlineData("System(a,\"A\",\"\",\"\",\"\",\"\",$alias=\"ignored\")", "a")]
    [InlineData("System(a,\"A\")\nUpdateElementStyle(a,\"\",\"\",\"\",\"\",\"\",\"\",\"\",\"\",\"\",$alias=\"ignored\")", "a")]
    public void IgnoredConsumerSlots_DoNotRenameOrReportUnsupportedAliases(string body, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Deployment\n" + body);
        PixelGraph graph = Arrange(document, true);
        Assert.Equal(expected, graph.Boxes[0].Id);
        Assert.DoesNotContain(graph.Boxes, box => box.Id == "ignored");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("Node(group,\"Original\",\"Type\",\"Description\",$label=\"Ignored\") {\nSystem(a,\"A\")\n}", "Original\n[Type]\nDescription")]
    [InlineData("System(a,\"Original\",\"\",\"\",\"\",\"\",$label=\"Ignored\")", "Original\n[Software System]")]
    [InlineData("System(a,\"Original\")\nUpdateElementStyle(a,\"\",\"\",\"\",\"\",\"\",\"\",\"\",\"\",\"\",$label=\"Ignored\")", "Original\n[Software System]")]
    public void IgnoredConsumerSlots_DoNotOverrideVisibleLabels(string body, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Deployment\n" + body);
        Assert.Equal(expected, Arrange(document, true).Boxes[0].Label);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void WarmedDeclarationAliases_ReusePooledSourceBackedBindings() {
        const string source = "C4Context\nSystem(a,\"A\",$alias=\"renamed\")\nSystem(renamed,\"Final\")";
        using var context = new MermaidParserContext();
        SourceSpan alias = default;
        bool valid = false;
        void Read() {
            MermaidDocument document = context.ParseReused(source);
            using var structure = C4Structure.Create(document, C4Structure.HasUpdates(document), 10, out valid);
            int row = structure.Endpoint(document, new SourceSpan(source.LastIndexOf("renamed", StringComparison.Ordinal), 7));
            alias = structure.Alias(row);
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.True(valid);
        Assert.Equal(source.LastIndexOf("renamed", StringComparison.Ordinal), alias.Start);
        Assert.Equal(7, alias.Length);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void MissingDeclarationLabel_ResetsTheEarlierLabelWithAndWithoutStyleReplay(bool modern, bool styled) {
        string source = "C4Context\nSystem(a,\"Original\",\"Inherited description\")\nSystem(a)"
            + (styled ? "\nUpdateElementStyle(a,$bgColor=\"red\")" : "");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph.Box box = Assert.Single(Arrange(document, modern).Boxes);
        Assert.Equal("\n[Software System]\nInherited description", box.Label);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void AliasInTheLabelSlot_RenamesTheIdentityAndClearsThePreviousLabel() {
        const string source = "C4Context\nSystem(a,\"Original\")\nSystem(a,$alias=\"renamed\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph.Box box = Assert.Single(Arrange(document, true).Boxes);
        Assert.Equal("renamed", box.Id);
        Assert.Equal("\n[Software System]", box.Label);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("System", 5, false)]
    [InlineData("Container", 6, false)]
    [InlineData("Component", 6, false)]
    [InlineData("Boundary", 4, true)]
    [InlineData("System_Boundary", 3, true)]
    [InlineData("Node", 6, true)]
    [InlineData("Node_L", 6, true)]
    public void DeclarationAlias_LastConsumedAndFirstIgnoredSlotsHaveDistinctEffects(string macro, int last, bool boundary) {
        using var context = new MermaidParserContext();
        foreach (bool consumed in new[] { true, false }) {
            var arguments = new List<string> { "a", "\"A\"" };
            while (arguments.Count < last + (consumed ? 0 : 1))
                arguments.Add("\"\"");
            arguments.Add("$alias=\"renamed\"");
            string source = "C4Deployment\n" + macro + "(" + string.Join(',', arguments) + ")" + (boundary ? " {\nSystem(child,\"Child\")\n}" : "");
            MermaidDocument document = context.ParseReused(source);
            PixelGraph graph = Arrange(document, true);
            Assert.Equal(consumed ? "renamed" : "a", graph.Boxes[0].Id);
            Assert.Equal(boundary ? 2 : 1, graph.Boxes.Count);
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Fact]
    public void StyleAlias_LastConsumedSlotAppliesAndFollowingSlotIsIgnored() {
        using var context = new MermaidParserContext();
        foreach (int slot in new[] { 9, 10 }) {
            var arguments = new List<string> { "a" };
            while (arguments.Count < slot)
                arguments.Add("\"\"");
            arguments.Add("$alias=\"renamed\"");
            MermaidDocument document = context.ParseReused("C4Context\nSystem(a,\"A\")\nUpdateElementStyle(" + string.Join(',', arguments) + ")");
            Assert.Equal(slot == 9 ? "renamed" : "a", Assert.Single(Arrange(document, true).Boxes).Id);
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    private static PixelLayoutOptions Options(bool modern) => new() { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
    private static PixelGraph Arrange(MermaidDocument document, bool modern) {
        string? title = null;
        return Assert.IsType<PixelGraph>(C4Layout.Arrange(document, Options(modern), ref title));
    }
}
