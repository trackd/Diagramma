namespace Diagramma.Tests.Mermaid.Diagrams.Git;

public sealed class GitDuplicateCommitTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SurvivingCommitsAndEdges_MapToTheirOwningSourceStatements(bool crlf) {
        string source = "gitGraph\ncommit id: \"a\" tag: \"old\"\ncommit id: \"b\"\ncommit id: \"a\" tag: \"new\"\ncommit id: \"c\"";
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Scene(document, true);
        foreach (ScenePart? part in scene.Parts.Where(part => part.Kind == ScenePartKind.Node)) {
            string expected = part.Id == "a" ? "commit id: \"a\" tag: \"new\"" : "commit id: \"" + part.Id + "\"";
            Assert.Equal(expected, document.Text(part.SourceSpan!.Value).ToString());
        }
        foreach (ScenePart? edge in scene.Parts.Where(part => part.Kind == ScenePartKind.Edge))
            Assert.Equal(scene.Parts[edge.To].SourceSpan, edge.SourceSpan);
    }

    [Fact]
    public void RepeatedId_ReplacesEarlierPaintButKeepsBothSourceStatements() {
        const string source = "gitGraph\ncommit id: \"a\" tag: \"old\"\ncommit id: \"a\" tag: \"new\" type: HIGHLIGHT";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        for (int retry = 0; retry < 2; retry++) {
            PixelScene scene = Scene(document, true);
            ScenePart node = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node);
            Assert.Equal(("a", "a\nnew"), (node.Id, node.Text));
            Assert.DoesNotContain(scene.Parts, part => part.Kind == ScenePartKind.Edge);
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCode.GitCommitReplaced), (warning.Severity, warning.Code));
            Assert.Equal(source.LastIndexOf("a\"", StringComparison.Ordinal), warning.Span.Start);
            Assert.Equal("a", document.Text(warning.Span).ToString());
            Assert.False(document.HasErrors);
        }
        int statements = 0;
        foreach (GitCommit commit in document.Descendants<GitCommit>())
            statements++;
        Assert.Equal(2, statements);
        Assert.Equal(source, document.SourceText);
    }

    [Fact]
    public void Replacement_KeepsSequenceAndRetargetsExistingParents() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("gitGraph\ncommit id: \"a\"\ncommit id: \"b\"\ncommit id: \"a\" tag: \"last\"\ncommit id: \"c\"");
        PixelScene scene = Scene(document, true);
        ScenePart[] nodes = scene.Parts.Where(part => part.Kind == ScenePartKind.Node).ToArray();
        Assert.Equal(new[] { "b", "a", "c" }, nodes.Select(part => part.Id));
        (string, string)[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge)
            .Select(part => (scene.Parts[part.From].Id, scene.Parts[part.To].Id)).ToArray();
        Assert.Contains(("a", "b"), edges);
        Assert.Contains(("b", "a"), edges);
        Assert.Contains(("a", "c"), edges);
        Assert.Equal(3, edges.Length);
        Assert.False(document.HasErrors);
    }

    [Fact]
    public void MergeDuplicateId_RemainsAnError() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("gitGraph\ncommit id: \"a\"\nbranch dev\ncommit id: \"b\"\ncheckout main\nmerge dev id: \"a\"");
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCode.DuplicateIdentifier), (diagnostic.Severity, diagnostic.Code));
        Assert.Equal("\"a\"", document.Text(diagnostic.Span).ToString()); // the string, quotes and all, as Mermaid reports it
    }

    private static PixelScene Scene(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(
        OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
}
