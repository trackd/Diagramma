using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

[Collection(SerialAllocations.Name)]
public sealed class ClassNamespaceIdentityTests {
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void DottedAndNestedDeclarations_ReuseTheSameLogicalContainers(bool dottedFirst, bool literal) {
        string path = literal ? "`A.B`" : "A.B";
        string first = dottedFirst ? "namespace " + path + " {\nclass X\n}" : "namespace A {\nnamespace B {\nclass X\n}\n}";
        string second = dottedFirst ? "namespace A {\nnamespace B {\nclass Y\n}\n}" : "namespace " + path + " {\nclass Y\n}";
        string source = "classDiagram\n" + first + "\n" + second;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        List<ClassNamespace> declarations = Groups(document);
        Assert.Equal(3, declarations.Count);
        Assert.Equal(source, document.SourceText);
        foreach (bool modern in new[] { false, true }) {
            PixelGraph graph = Graph(document, modern, 4);
            Assert.Equal(4, graph.Boxes.Count);
            int root = Index(graph, "A"), leaf = Index(graph, "B");
            Assert.Equal(-1, graph.Boxes[root].Parent);
            Assert.Equal(root, graph.Boxes[leaf].Parent);
            Assert.Equal(leaf, Assert.Single(graph.Boxes, box => box.Id == "X").Parent);
            Assert.Equal(leaf, Assert.Single(graph.Boxes, box => box.Id == "Y").Parent);
            PixelScene scene = Scene(document, modern);
            Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
            Assert.Equal(source.IndexOf("class X", StringComparison.Ordinal) + 6, Assert.Single(scene.Parts, part => part.Id == "X").SourceSpan!.Value.Start);
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(null, "First", true)]
    [InlineData("\"Last\"", "Last", false)]
    [InlineData("\"<i>Last</i>\"", "Last", true)]
    public void ReopeningCaptions_PreserveOrReplaceTextRunsAndSourceOwnership(string? replacement, string expected, bool styled) {
        const string first = "namespace N[\"<b>First</b>\"] {\nclass X\n}";
        string second = "namespace N" + (replacement is null ? "" : "[" + replacement + "]") + " {\nclass Y\n}";
        string source = "classDiagram\n" + first + "\n" + second;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(2, Groups(document).Count);
        foreach (bool modern in new[] { false, true }) {
            Assert.True(ClassLayout.Arrange(document, Options(modern) with { MaxNodes = 3 }, null, out PixelSceneBuilder? builder, out Vector2 size));
            PixelScene scene = builder.Build(size.X, size.Y);
            ScenePart group = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group);
            Assert.Equal(expected, group.Text);
            Assert.Equal(replacement is null ? first : second, document.Text(group.SourceSpan!.Value).ToString());
            GeometryLabel label = Assert.Single(builder.Labels, label => label.Value == expected);
            Assert.Equal(styled, (label.Decoration & (LabelDecoration.Bold | LabelDecoration.Italic)) != 0);
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ImplicitParents_UpgradeToExplicitCaptionAndDeclarationSpan() {
        const string later = "namespace A[\"Parent\"] {\nclass Y\n}";
        const string source = "classDiagram\nnamespace A.B {\nclass X\n}\n" + later;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Graph(document, true, 4);
        int parent = Index(graph, "Parent"), child = Index(graph, "B");
        Assert.Equal(parent, graph.Boxes[child].Parent);
        Assert.Equal(parent, Assert.Single(graph.Boxes, box => box.Id == "Y").Parent);
        PixelScene scene = Scene(document, true);
        Assert.Equal(later, document.Text(Assert.Single(scene.Parts, part => part.Text == "Parent").SourceSpan!.Value).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("A B", "AB", 1)]
    [InlineData("`AB`", "A B", 1)]
    [InlineData("`A B`", "AB", 2)]
    [InlineData("A", "a", 2)]
    public void NamespaceIdentity_UsesNativeWhitespaceLiteralAndCaseRules(string first, string second, int groups) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nnamespace " + first + " {\nclass X\n}\nnamespace " + second + " {\nclass Y\n}");
        PixelGraph graph = Graph(document, false, 4);
        Assert.Equal(groups, graph.Boxes.Count(box => box.IsCluster));
        Assert.Equal(groups == 1, Assert.Single(graph.Boxes, box => box.Id == "X").Parent == Assert.Single(graph.Boxes, box => box.Id == "Y").Parent);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void EqualLeafNames_UnderDifferentParentsRemainDistinct() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nnamespace A.Child {\nclass X\n}\nnamespace B.Child {\nclass Y\n}");
        PixelGraph graph = Graph(document, false, 6);
        Assert.Equal(4, graph.Boxes.Count(box => box.IsCluster));
        int x = Assert.Single(graph.Boxes, box => box.Id == "X").Parent, y = Assert.Single(graph.Boxes, box => box.Id == "Y").Parent;
        Assert.NotEqual(x, y);
        Assert.Equal("Child", graph.Boxes[x].Label);
        Assert.Equal("Child", graph.Boxes[y].Label);
        Assert.NotEqual(graph.Boxes[x].Parent, graph.Boxes[y].Parent);
    }

    [Theory]
    [InlineData("`A..B`", 3, "B")]
    [InlineData("`A . B`", 2, " B")]
    public void BacktickPaths_PreserveEmptyAndSpacedSegmentsLikeNativeModels(string path, int count, string leaf) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nnamespace " + path + " {\nclass X\n}");
        PixelGraph graph = Graph(document, false, count + 1);
        Assert.Equal(count, graph.Boxes.Count(box => box.IsCluster));
        Assert.Equal(leaf, graph.Boxes[Assert.Single(graph.Boxes, box => box.Id == "X").Parent].Label);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ImpliedAndExplicitGroups_KeepAuthoredSourceRanges() {
        const string statement = "namespace A.B.C[\"Leaf\"] {\nclass X\n}";
        const string source = "classDiagram\n" + statement;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        ClassNamespace declared = Assert.Single(Groups(document));
        Assert.Equal("A.B.C", declared.Name.ToString());
        Assert.Equal(statement, declared.Node.Text.ToString());
        PixelScene scene = Scene(document, false);
        foreach (string name in new[] { "A", "B" }) {
            ScenePart part = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group && part.Text == name);
            Assert.Equal(name, document.Text(part.SourceSpan!.Value).ToString());
        }
        Assert.Equal(statement, document.Text(Assert.Single(scene.Parts, part => part.Text == "Leaf").SourceSpan!.Value).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ReopenedGroups_ConsumeTheNodeBudgetOnlyOnce() {
        const string source = "classDiagram\nnamespace N {\nclass X\n}\nnamespace N {\nclass Y\n}\nnamespace N {\nclass X\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(3, Graph(document, false, 3).Boxes.Count);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LogicalDepthAndNodeBudgets_ReportTheExcessSegmentAndPermitRetries(bool nodes) {
        const string source = "classDiagram\nnamespace A.B.C {\nclass X\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelLayoutOptions limited = nodes ? Options(false) with { MaxNodes = 2 } : Options(false) with { MaxDepth = 2 };
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(OrNull.Arrange(document, limited));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(nodes ? DiagnosticCode.TooManyNodes : DiagnosticCode.NestingTooDeep, error.Code);
            Assert.Equal("C", document.Text(error.Span).ToString());
        }
        Assert.Equal(4, Graph(document, false, 4).Boxes.Count);
        Assert.Equal(source, document.SourceText);
    }

    // Mermaid 13 fails at the token after the valid part of the path: the `.`, the `{` after a trailing dot, or a `..`.
    [Theory]
    [InlineData(".A", ".A")]
    [InlineData("A.", "{")]
    [InlineData("A..B", "..B")]
    public void InvalidUnquotedPaths_PreserveRecoveryAndAvoidPhantomNamespaces(string path, string reported) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nnamespace " + path + " {\nclass Actual");
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidIdentifier, error.Code);
        Assert.Equal(reported, document.Text(error.Span).ToString());
        Assert.Empty(Groups(document));
    }

    [Fact]
    public void ReusedPathParsingAndAlternateSourceKeyLookup_DoNotAllocate() {
        const string source = "classDiagram\nnamespace A B.Child {\nclass X\n}\nnamespace AB.Child {\nclass Y\n}";
        using var context = new MermaidParserContext();
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        MermaidDocument document = context.ParseReused(source);
        List<ClassNamespace> groups = Groups(document);
        var first = new ClassNamespaceKey(-1, new(groups[0].NameSpan.Start, 3), false);
        var second = new ClassNamespaceKey(-1, new(groups[1].NameSpan.Start, 2), false);
        var comparer = new ClassNamespaceComparer(document);
        var lookup = new Dictionary<ClassNamespaceKey, int>(comparer) { [first] = 17 };
        int found = 0;
        Assert.Equal(comparer.GetHashCode(first), comparer.GetHashCode(second));
        Assert.Equal(0, Allocations.Measure(() => lookup.TryGetValue(second, out found)));
        Assert.Equal(17, found);
        Assert.False(comparer.Equals(first, second with { Parent = 1 }));
    }

    [Fact]
    public void DottedCellRendering_NestsAGroupPerPart() {
        // As in pixels and Mermaid 13's text: A.B is B's group inside A's.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nnamespace A.B {\nclass X\n}");
        Assert.True(ClassLayout.Arrange(document, 80, out TextScene? scene));
        Assert.Empty(document.Diagnostics.ToArray());
        string[] rows = scene!.ToText(CellCharset.Unicode).Split('\n');
        Assert.Matches("^┌─+ A ─+┐$", rows[0]);
        Assert.Contains(rows, row => row.Contains(" B ", StringComparison.Ordinal) && row.Contains('┌') && row.StartsWith("│ ", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("namespace N[\"First\"] {\nclass A\n}\nnamespace N[\"Last\"] {\nclass B\n}", "Last", "First")]
    [InlineData("namespace N[\"First\"] {\nclass A\n}\nnamespace N {\nclass B\n}", "First", "│N ")]
    public void ReopenedCellNamespaces_AreOneGroup(string body, string title, string gone) {
        // As in pixels and Mermaid 13's text: a namespace written again is the group it named, with its last label.
        string text = MermaidDiagram.ArrangeText("classDiagram\n" + body)!.ToText(CellCharset.Unicode);
        Assert.Equal(1, text.Split('\n')[0].Count(c => c == '┌'));
        Assert.Contains(title, text, StringComparison.Ordinal);
        Assert.DoesNotContain(gone, text, StringComparison.Ordinal);
    }

    [Fact]
    public void CaptionCollisions_DoNotMergeDifferentNamespaceIdentities() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nnamespace A[\"Same\"] {\nclass X\n}\nnamespace B[\"Same\"] {\nclass Y\n}");
        PixelGraph graph = Graph(document, true, 4);
        Assert.Equal(2, graph.Boxes.Count(box => box.IsCluster));
        Assert.NotEqual(Assert.Single(graph.Boxes, box => box.Id == "X").Parent, Assert.Single(graph.Boxes, box => box.Id == "Y").Parent);
    }

    [Fact]
    public void ReopenedCaptionBudget_PreservesTheReplacementSpanAndAllowsRetry() {
        const string authored = "\"Long caption\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nnamespace N[\"One\"] {\nclass X\n}\nnamespace N[" + authored + "] {\nclass Y\n}");
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 4 }));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TextTooLong, error.Code);
            Assert.Equal(authored, document.Text(error.Span).ToString());
        }
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 12 }));
    }

    [Fact]
    public void Notes_KeepTheirAuthoredNamespaceWhenClassesMoveAndPathsReopen() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nnamespace A.B {\nclass X\nnote for X \"Details\"\nnote \"First\"\n}\nnamespace A {\nnamespace B {\nclass Y\nnote \"Second\"\n}\n}\nnamespace Other {\nclass X\nclass Z\n}");
        PixelGraph graph = Graph(document, true, 10);
        int scope = Index(graph, "B"), other = Index(graph, "Other");
        Assert.Equal(other, Assert.Single(graph.Boxes, box => box.Id == "X").Parent);
        PixelGraph.Box[] notes = graph.Boxes.Where(box => box.IsNote).ToArray();
        Assert.Equal(3, notes.Length);
        Assert.All(notes, note => Assert.Equal(scope, note.Parent));
        PixelScene scene = Scene(document, true);
        Assert.Equal(3, scene.Parts.Count(part => part.Kind == ScenePartKind.Note));
        foreach (ScenePart? note in scene.Parts.Where(part => part.Kind == ScenePartKind.Note))
            Assert.Contains(note.Text, document.Text(note.SourceSpan!.Value).ToString(), StringComparison.Ordinal);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    internal static PixelGraph Graph(MermaidDocument document, bool modern, int maximum) => Assert.IsType<PixelGraph>(ClassLayout.Arrange(document, Options(modern) with { MaxNodes = maximum }));
    private static PixelScene Scene(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(modern)));
    private static PixelLayoutOptions Options(bool modern) => new() { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
    private static int Index(PixelGraph graph, string label) => Enumerable.Range(0, graph.Boxes.Count).Single(index => graph.Boxes[index].IsCluster && graph.Boxes[index].Label == label);
    private static List<ClassNamespace> Groups(MermaidDocument document) {
        var result = new List<ClassNamespace>();
        foreach (ClassNamespace group in document.Descendants<ClassNamespace>())
            result.Add(group);
        return result;
    }

    [Theory]
    [InlineData("classDiagram\nclass A\nnote \"free note\"", "free note")]
    [InlineData("classDiagram\nnote \"a b\"", "a b")]
    public void FloatingNotes_AreDrawnAsText(string source, string note) {
        // As Mermaid 13's text draws them: a note box linked to nothing; text refused them (NotRendered).
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        TextScene scene = Assert.IsType<TextScene>(OrNull.ArrangeText(document));
        Assert.False(document.HasErrors);
        Assert.Contains("│ " + note + " │", scene.ToText(CellCharset.Unicode), StringComparison.Ordinal);
    }
}
