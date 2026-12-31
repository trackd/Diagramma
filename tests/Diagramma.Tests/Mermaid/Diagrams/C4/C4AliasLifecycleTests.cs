using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialAllocations.Name)]
public sealed class C4AliasLifecycleTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RenamedAlias_ResolvesRelationshipsWithoutChangingOriginalSyntax(bool modern) {
        const string source = "C4Context\naccTitle: Alias example\nSystem(a,\"A\")\nSystem(b,\"B\")\nUpdateElementStyle(a,$alias=\"later\")\nRel(later,b,\"Uses\")";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        var scene = Arrange(document, modern);
        Assert.Equal(new[] { "later", "b" }, Nodes(scene).Select(part => part.Id));
        var edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("later", scene.Parts[edge.From].Id);
        Assert.Equal("b", scene.Parts[edge.To].Id);
        var aliases = new List<string>();
        foreach (var element in document.Descendants<C4Element>())
            aliases.Add(element.Alias.ToString());
        Assert.Equal(new[] { "a", "b" }, aliases);
        Assert.Contains("System(a,\"A\")", document.Text(Nodes(scene)[0].SourceSpan!.Value).ToString());
        Assert.Equal("Alias example", scene.AccessibleTitle);
        Assert.Equal(source, document.SourceText);
        _ = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeclarationAfterRename_UpdatesOneIdentityAndKeepsEffectiveFieldOrder(bool modern) {
        const string source = "C4Container\nPerson(a,\"First\",\"Inherited description\")\nSystem(b,\"B\")\nUpdateElementStyle(a,$alias=\"later\",$bgColor=\"red\")\nContainer(later,\"Final\",\"Tech\")\nRel(later,b,\"Uses\")";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        var scene = Arrange(document, modern);
        var nodes = Nodes(scene);
        Assert.Equal(new[] { "later", "b" }, nodes.Select(part => part.Id));
        Assert.Equal("Final\n[Container: Tech]\nInherited description", nodes[0].Text);
        Assert.Contains("Container(later,\"Final\",\"Tech\")", document.Text(nodes[0].SourceSpan!.Value).ToString());
        string? title = null;
        var graph = Assert.IsType<Diagramma.Layout.Pixels.Drawing.PixelGraph>(C4Layout.Arrange(document, Options(modern), ref title));
        Assert.Equal(0xff0000, Assert.Single(graph.Boxes, box => box.Id == "later").Fill);
        int declarations = 0;
        foreach (var element in document.Descendants<C4Element>())
            declarations++;
        Assert.Equal(3, declarations);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReusingTheOldAlias_CreatesANewIdentityWithSeparateStyles(bool modern) {
        const string source = "C4Context\nSystem(a,\"Original\")\nSystem(b,\"B\")\nUpdateElementStyle(a,$alias=\"later\",$bgColor=\"red\")\nSystem(a,\"New\")\nUpdateElementStyle(a,$bgColor=\"blue\")\nRel(later,a,\"Different identities\")";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        string? title = null;
        var graph = Assert.IsType<Diagramma.Layout.Pixels.Drawing.PixelGraph>(C4Layout.Arrange(document, Options(modern), ref title));
        Assert.Equal(new[] { "later", "b", "a" }, graph.Boxes.Select(box => box.Id));
        Assert.Equal("Original\n[Software System]", graph.Boxes[0].Label);
        Assert.Equal(0xff0000, graph.Boxes[0].Fill);
        Assert.Equal("New\n[Software System]", graph.Boxes[2].Label);
        Assert.Equal(0x0000ff, graph.Boxes[2].Fill);
        var scene = Arrange(document, modern);
        var edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("later", scene.Parts[edge.From].Id);
        Assert.Equal("a", scene.Parts[edge.To].Id);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void RenameChains_SelfRenamesAndMissingStyleTargetsPreserveSourceOrder() {
        const string source = "C4Context\nUpdateElementStyle(a,$alias=\"ignored\")\nSystem(a,\"Original\")\nUpdateElementStyle(a,$alias=\"second\")\nUpdateElementStyle(a,$label=\"Wrong old target\")\nUpdateElementStyle(second,$alias=\"last\")\nUpdateElementStyle(last,$alias=\"last\",$label=\"Final\")";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        var node = Assert.Single(Nodes(Arrange(document, true)));
        Assert.Equal("last", node.Id);
        Assert.Equal("Final\n[Software System]", node.Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void OldAliasWithoutRedeclaration_IsRejectedAtTheWrittenRelationship() {
        const string source = "C4Context\nSystem(a,\"A\")\nSystem(b,\"B\")\nUpdateElementStyle(a,$alias=\"later\")\nRel(a,b,\"Old name\")";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        Assert.True(document.HasErrors);
        Assert.Null(OrNull.Arrange(document, Options(true)));
        var error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidEdge, error.Code);
        Assert.Equal("Rel(a,b,\"Old name\")", document.Text(error.Span).ToString());
        Assert.Equal(source, document.SourceText);
    }

    [Fact]
    public void ForwardRelationships_UseTheFinalAliasButFutureStyleTargetsRemainNoops() {
        const string source = "C4Context\nRel(later,b,\"Ahead\")\nUpdateElementStyle(later,$label=\"Too early\")\nSystem(a,\"Original\")\nUpdateElementStyle(a,$alias=\"later\")\nSystem(b,\"B\")";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        var scene = Arrange(document, true);
        var edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("later", scene.Parts[edge.From].Id);
        Assert.Equal("Original\n[Software System]", scene.Parts[edge.From].Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void RenamingDoesNotConsumeAnotherNodeBudget_WhileOldNameReuseDoes() {
        const string body = "C4Context\nSystem(a,\"Original\")\nUpdateElementStyle(a,$alias=\"later\")\nSystem(later,\"Final\")";
        using var context = new MermaidParserContext();
        var options = Options(true) with { MaxNodes = 1 };
        var document = context.ParseReused(body);
        var scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.Equal("Final\n[Software System]", Assert.Single(Nodes(scene)).Text);
        var reused = context.ParseReused(body + "\nSystem(a,\"New\")");
        Assert.Null(OrNull.Arrange(reused, options));
        var error = Assert.Single(reused.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TooManyNodes, error.Code);
        Assert.Equal("System(a,\"New\")", reused.Text(error.Span).ToString());
    }

    [Fact]
    public void ReusingParserContext_DoesNotCarryAliasesIntoTheNextDocument() {
        using var context = new MermaidParserContext();
        var first = Arrange(context.ParseReused("C4Context\nSystem(a,\"First\")\nUpdateElementStyle(a,$alias=\"later\")"), true);
        var next = Arrange(context.ParseReused("C4Context\nSystem(a,\"Next\")"), true);
        Assert.Equal("later", Assert.Single(Nodes(first)).Id);
        Assert.Equal("a", Assert.Single(Nodes(next)).Id);
        Assert.Equal("First\n[Software System]", Assert.Single(Nodes(first)).Text);
        Assert.Equal("Next\n[Software System]", Assert.Single(Nodes(next)).Text);
    }

    [Fact]
    public void AliasCollision_UsesTheEarliestIdentityWithoutDeletingEitherNode() {
        const string source = "C4Context\nSystem(a,\"Original A\")\nSystem(b,\"Original B\")\nSystem(target,\"Target\")\nUpdateElementStyle(a,$alias=\"b\")\nRel(b,target,\"Winner\")";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        var scene = Arrange(document, true);
        Assert.Equal(new[] { "b", "b", "target" }, Nodes(scene).Select(part => part.Id));
        var edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("Original A\n[Software System]", scene.Parts[edge.From].Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void RenamingAwayFromCollision_DoesNotRestoreTheDisplacedBinding() {
        const string source = "C4Context\nSystem(a,\"Original A\")\nSystem(b,\"Original B\")\nUpdateElementStyle(a,$alias=\"b\")\nUpdateElementStyle(b,$alias=\"c\")\nUpdateElementStyle(b,$label=\"Wrong restored target\")\nSystem(b,\"New B\")\nRel(b,c,\"New identity\")";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        var scene = Arrange(document, true);
        Assert.Equal(new[] { "c", "b", "b" }, Nodes(scene).Select(part => part.Id));
        Assert.Equal(new[] { "Original A\n[Software System]", "Original B\n[Software System]", "New B\n[Software System]" }, Nodes(scene).Select(part => part.Text));
        var edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("New B\n[Software System]", scene.Parts[edge.From].Text);
        Assert.Equal("Original A\n[Software System]", scene.Parts[edge.To].Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void MultipleAliasArguments_KeepTheirIntermediateBindingEffectsAndOneStyleTarget() {
        const string source = "C4Context\nSystem(a,\"Original A\")\nSystem(b,\"Original B\")\nUpdateElementStyle(a,$alias=\"b\",$alias=\"c\",$label=\"Final A\")\nUpdateElementStyle(b,$label=\"Wrong recovered B\")";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        var nodes = Nodes(Arrange(document, true));
        Assert.Equal(new[] { "c", "b" }, nodes.Select(part => part.Id));
        Assert.Equal("Final A\n[Software System]", nodes[0].Text);
        Assert.Equal("Original B\n[Software System]", nodes[1].Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void LaterCollisionOwner_DoesNotStealTheEarlierBinding() {
        const string source = "C4Context\nSystem(a,\"Original A\")\nSystem(b,\"Original B\")\nUpdateElementStyle(b,$alias=\"a\")\nUpdateElementStyle(a,$label=\"Winner\")";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        var nodes = Nodes(Arrange(document, true));
        Assert.Equal(new[] { "a", "a" }, nodes.Select(part => part.Id));
        Assert.Equal("Winner\n[Software System]", nodes[0].Text);
        Assert.Equal("Original B\n[Software System]", nodes[1].Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void EmptyNamedAlias_IsRejectedByGrammarAtTheClosingQuote() {
        const string source = "C4Context\nSystem(a,\"A\")\nSystem(b,\"B\")\nUpdateElementStyle(a,$alias=\"\")\nRel(\"\",b,\"Empty alias\")";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        Assert.True(document.HasErrors);
        var error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidArguments, error.Code);
        Assert.Equal(new SourceSpan(source.IndexOf("$alias=", StringComparison.Ordinal) + 8, 1), error.Span); // at the closing quote
        Assert.Null(OrNull.Arrange(document, Options(true)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BoundaryRename_KeepsChildrenAttachedAndNewEndpointsResolvable(bool modern) {
        const string source = "C4Context\nSystem_Boundary(group,\"Group\") {\nSystem(a,\"A\")\n}\nSystem(target,\"Target\")\nUpdateElementStyle(group,$alias=\"panel\")\nRel(panel,target,\"Group connection\")";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        var scene = Arrange(document, modern);
        int group = scene.Parts.ToList().FindIndex(part => part.Id == "panel");
        int child = scene.Parts.ToList().FindIndex(part => part.Id == "a");
        Assert.True(group >= 0 && child >= 0);
        Assert.Equal(ScenePartKind.Group, scene.Parts[group].Kind);
        var bounds = scene.PartBounds(group);
        var leaf = scene.PartBounds(child);
        Assert.Equal(leaf.Min, System.Numerics.Vector2.Clamp(leaf.Min, bounds.Min, bounds.Max));
        Assert.Equal(leaf.Max, System.Numerics.Vector2.Clamp(leaf.Max, bounds.Min, bounds.Max));
        var edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("panel", scene.Parts[edge.From].Id);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void WarmedStructuralBindings_ReusePooledBuffersAndKeepOriginalAliasSpans() {
        const string source = "C4Context\nSystem(a,\"A\")\nUpdateElementStyle(a,$alias=\"later\")\nSystem(later,\"Final\")";
        using var context = new MermaidParserContext();
        SourceSpan alias = default;
        int last = -1;
        bool valid = false;
        void Read() {
            var document = context.ParseReused(source);
            using var structure = C4Structure.Create(document, true, 10, out valid);
            last = structure.Endpoint(document, new SourceSpan(source.IndexOf("later", StringComparison.Ordinal), 5));
            alias = structure.Alias(last);
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.True(valid);
        Assert.True(last > 0);
        Assert.Equal(source.LastIndexOf("later", StringComparison.Ordinal), alias.Start);
        Assert.Equal(5, alias.Length);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReusingAnOldBoundaryAlias_CreatesASeparateGroupWithoutMovingItsChildren(bool modern) {
        const string source = "C4Context\nSystem_Boundary(group,\"Original group\") {\nSystem(a,\"A\")\n}\nUpdateElementStyle(group,$alias=\"panel\")\nSystem_Boundary(group,\"New group\") {\nSystem(b,\"B\")\n}";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        var scene = Arrange(document, modern);
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
        AssertInside(scene, "a", "panel");
        AssertInside(scene, "b", "group");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BoundaryRedeclarations_MergeMembershipAndKeepTheirOriginalSyntaxRows(bool modern) {
        const string source = "C4Context\nSystem_Boundary(group,\"Original group\") {\nSystem(a,\"A\")\n}\nSystem_Boundary(group,\"Final group\") {\nSystem(b,\"B\")\n}";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        var scene = Arrange(document, modern);
        Assert.Equal("Final group\n[SYSTEM]", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group).Text);
        AssertInside(scene, "a", "group");
        AssertInside(scene, "b", "group");
        int boundaries = 0;
        foreach (var boundary in document.Descendants<C4Boundary>()) {
            boundaries++;
            Assert.True(boundary.IsClosed);
        }
        Assert.Equal(2, boundaries);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ElementAndBoundaryNamespaces_CanShareAnAliasAndKeepElementLookupPriority() {
        const string source = "C4Context\nSystem(shared,\"First element\")\nSystem(shared,\"Final element\")\nSystem_Boundary(shared,\"Group\") {\nSystem(child,\"Child\")\n}\nUpdateElementStyle(shared,$label=\"Styled element\")\nRel(shared,child,\"Uses\")";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        var scene = Arrange(document, true);
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group && part.Id == "shared");
        var edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("Styled element\n[Software System]", scene.Parts[edge.From].Text);
        var effective = new List<bool>();
        foreach (var element in document.Descendants<C4Element>())
            if (element.Alias is "shared")
                effective.Add(element.IsEffective);
        Assert.Equal(new[] { false, true }, effective);
        foreach (var diagram in document.Descendants<C4Diagram>()) {
            Assert.True(diagram.TryFindElement("shared", out var found));
            Assert.Equal(SyntaxKind.C4Element, found.Kind);
            Assert.Contains("Final element", found.Text.ToString());
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BoundaryRedeclarations_InheritDescriptionButRestoreTheirMacroType(bool modern) {
        const string source = "C4Deployment\nNode(group,\"Original\",\"Custom\",\"Inherited description\") {\nSystem(a,\"A\")\n}\nSystem_Boundary(group,\"Final\") {\nSystem(b,\"B\")\n}";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        var scene = Arrange(document, modern);
        Assert.Equal("Final\n[SYSTEM]\nInherited description", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group).Text);
        AssertInside(scene, "a", "group");
        AssertInside(scene, "b", "group");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void RenamedBoundary_KeepsItsLexicalDirectionWhenTheOldAliasIsReused() {
        const string source = "C4Context\nSystem_Boundary(group,\"Original\") {\ndirection LR\nSystem(a,\"A\")\nSystem(b,\"B\")\n}\nUpdateElementStyle(group,$alias=\"panel\")\nSystem_Boundary(group,\"New\") {\ndirection TB\nSystem(c,\"C\")\nSystem(d,\"D\")\n}";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        string? caption = null;
        var graph = Assert.IsType<PixelGraph>(C4Layout.Arrange(document, Options(true), ref caption));
        Assert.Equal(new[] { "panel", "a", "b", "group", "c", "d" }, graph.Boxes.Select(box => box.Id));
        var a = graph.Graph.Items[1];
        var b = graph.Graph.Items[2];
        var c = graph.Graph.Items[4];
        var d = graph.Graph.Items[5];
        Assert.Equal(a.X, b.X, 3);
        Assert.True(b.Y > a.Y);
        Assert.Equal(c.Y, d.Y, 3);
        Assert.True(d.X > c.X);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static void AssertInside(PixelScene scene, string child, string parent) {
        int leafIndex = scene.Parts.ToList().FindIndex(part => part.Kind == ScenePartKind.Node && part.Id == child);
        int groupIndex = scene.Parts.ToList().FindIndex(part => part.Kind == ScenePartKind.Group && part.Id == parent);
        Assert.True(leafIndex >= 0 && groupIndex >= 0);
        var leaf = scene.PartBounds(leafIndex);
        var group = scene.PartBounds(groupIndex);
        Assert.Equal(leaf.Min, System.Numerics.Vector2.Clamp(leaf.Min, group.Min, group.Max));
        Assert.Equal(leaf.Max, System.Numerics.Vector2.Clamp(leaf.Max, group.Min, group.Max));
    }

    private static ScenePart[] Nodes(PixelScene scene) => scene.Parts.Where(part => part.Kind == ScenePartKind.Node).ToArray();
    private static PixelLayoutOptions Options(bool modern) => new() { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
    private static PixelScene Arrange(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(modern)));
}
