namespace Diagramma.Tests.Mermaid.Families;

public sealed class BlockAndGitSourceNavigationTests {
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void BlockDeclarationsAndEdges_RetainTheirSourceAndVisibleOwnership(bool modern, bool crlf) {
        string source = "block-beta\ncolumns 3\nblock:group:2\nA[\"First\"] B[\"Second\"]\nend\nC[\"End\"]\nA -- \"Connect\" --> C";
        if (crlf)
            source = source.ReplaceLineEndings("\r\n");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Arrange(document, modern);
        Assert.Equal(5, scene.Parts.Count);
        ScenePart group = Assert.Single(scene.Parts, part => part.Id == "group");
        Assert.Equal(ScenePartKind.Group, group.Kind);
        Assert.StartsWith("block:group:2", document.Text(group.SourceSpan!.Value).ToString());
        Assert.EndsWith("end", document.Text(group.SourceSpan!.Value).ToString());
        foreach ((string, string) expected in new[] { ("A", "First"), ("B", "Second"), ("C", "End") }) {
            int index = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Id == expected.Item1);
            Assert.Equal(expected.Item1 + "[\"" + expected.Item2 + "\"]", document.Text(scene.Parts[index].SourceSpan!.Value).ToString());
            (System.Numerics.Vector2 min, System.Numerics.Vector2 max) = scene.PartBounds(index);
            Assert.Equal(index, scene.HitTest((min + max) / 2, 0));
        }
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("A -- \"Connect\" --> C", document.Text(edge.SourceSpan!.Value).ToString());
        Assert.Equal("A", scene.Parts[edge.From].Id);
        Assert.Equal("C", scene.Parts[edge.To].Id);
        Assert.Equal("Connect", edge.Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void BlockReferences_DoNotReplaceTheWinningLabelDeclaration() {
        const string source = "block-beta\ncolumns 2\nA --> B\nA[\"Old\"]\nB[\"Target\"]\nA[\"Latest\"]\nA\nA --> B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Arrange(document, true);
        ScenePart a = Assert.Single(scene.Parts, part => part.Id == "A");
        ScenePart b = Assert.Single(scene.Parts, part => part.Id == "B");
        Assert.Equal("Latest", a.Text);
        Assert.Equal("A[\"Latest\"]", document.Text(a.SourceSpan!.Value).ToString());
        Assert.Equal("B[\"Target\"]", document.Text(b.SourceSpan!.Value).ToString());
        ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(2, edges.Length);
        Assert.Equal(source.IndexOf("A --> B", StringComparison.Ordinal), edges[0].SourceSpan!.Value.Start);
        Assert.Equal(source.LastIndexOf("A --> B", StringComparison.Ordinal), edges[1].SourceSpan!.Value.Start);
        Assert.Empty(document.Diagnostics.ToArray());
        SourceSpan owner = a.SourceSpan.Value;
        context.ParseReused("block-beta\nDifferent");
        Assert.Equal(owner, a.SourceSpan);
        Assert.Equal("Latest", a.Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void Tildes_AreABlockAsInMermaid13() {
        // Mermaid's block has no invisible link: its id rule takes `~~~` as a block.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("block-beta\nA[\"First\"] B[\"Second\"]\nA ~~~ B");
        PixelScene scene = Arrange(document, true);
        Assert.Equal(3, scene.Parts.Count);
        Assert.Contains(scene.Parts, part => part.Text == "~~~");
        Assert.All(scene.Parts, part => Assert.Equal(ScenePartKind.Node, part.Kind));
        Assert.All(scene.Parts, part => Assert.NotNull(part.SourceSpan));
        Assert.Contains("~~~", document.SourceText, StringComparison.Ordinal);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void AnonymousBlocksAndArrows_MapAuthoredStatementsWhileSpacersStayInvisible() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("block-beta\ncolumns 3\nblock\narrow<[\"Go\"]>(right) A\nend\nspace B");
        PixelScene scene = Arrange(document, true);
        Assert.Equal(4, scene.Parts.Count);
        ScenePart group = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group);
        Assert.Equal(string.Empty, group.Id);
        Assert.StartsWith("block\n", document.Text(group.SourceSpan!.Value).ToString());
        ScenePart arrow = Assert.Single(scene.Parts, part => part.Id == "arrow");
        Assert.Equal("Go", arrow.Text);
        Assert.Equal("arrow<[\"Go\"]>(right)", document.Text(arrow.SourceSpan!.Value).ToString());
        Assert.All(scene.Parts, part => Assert.NotNull(part.SourceSpan));
        Assert.DoesNotContain(scene.Parts, part => part.Text == "space");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("LR")]
    [InlineData("TB")]
    [InlineData("BT")]
    public void GitBranchHeaders_KeepTheirCreatingStatementAcrossLaneOrderingAndCheckout(string direction) {
        string source = "gitGraph " + direction + ":\r\ncommit id: \"root\"\r\nbranch slow order: 2\r\ncommit id: \"slow\"\r\ncheckout main\r\nbranch fast order: 1\r\ncommit id: \"fast\"\r\ncheckout slow\r\ncommit id: \"later\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Arrange(document, true);
        ScenePart[] groups = scene.Parts.Where(part => part.Kind == ScenePartKind.Group).ToArray();
        Assert.Equal(3, groups.Length);
        Assert.Null(Assert.Single(groups, part => part.Id == "main").SourceSpan);
        foreach (string branch in new[] { "slow", "fast" }) {
            ScenePart part = Assert.Single(groups, part => part.Id == branch);
            Assert.Equal("branch " + branch + " order: " + (branch == "slow" ? "2" : "1"), document.Text(part.SourceSpan!.Value).ToString());
        }
        Assert.Equal(4, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Empty(document.Diagnostics.ToArray());
        SourceSpan? branchSpan = groups[1].SourceSpan;
        context.ParseReused("gitGraph\ncommit");
        Assert.Equal(branchSpan, groups[1].SourceSpan);
        Assert.Equal("slow", groups[1].Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void QuotedGitBranches_KeepRawDeclarationSpansAndDecodedNames() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("gitGraph\ncommit\nbranch \"feature branch\"\ncommit\ncheckout main\ncommit");
        PixelScene scene = Arrange(document, true);
        ScenePart branch = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group && part.Id == "feature branch");
        Assert.Equal("feature branch", branch.Text);
        Assert.Equal("branch \"feature branch\"", document.Text(branch.SourceSpan!.Value).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static PixelScene Arrange(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(
        OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
}
