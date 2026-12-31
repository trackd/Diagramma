using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid;

public sealed class ReferenceExceptionTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnquotedClassWords_JoinIdentityWhileRetainingTheWrittenSource(bool crlf) {
        string source = "classDiagram\nA --wat B\nclass Recovered";
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        var names = new List<string>();
        foreach (ClassNode node in document.Descendants<ClassNode>())
            names.Add(node.Id.ToString());
        Assert.Contains("Recovered", names);
        Assert.Contains("wat B", names);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal(("A", "watB"), (scene.Parts[edge.From].Id, scene.Parts[edge.To].Id));
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void SpacedClassNames_UseEscapedIdentifiersOrExplicitLabels(bool explicitLabel, bool crlf) {
        string source = "classDiagram\n" + (explicitLabel ? "class B[\"Readable class\"]\nA --> B" : "A --> `Readable class`");
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("A", scene.Parts[edge.From].Id);
        Assert.Equal(explicitLabel ? "B" : "Readable class", scene.Parts[edge.To].Id);
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Readable class");
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DuplicateGitIds_ReportTheSecondSourceAndRetainBothCommits(bool crlf) {
        string source = "gitGraph\ncommit id: \"A\"\ncommit id: \"A\"\ncommit id: \"Recovered\"";
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        // Mermaid's builder warns as it reads the second `A`.
        Assert.Single(document.Diagnostics.ToArray());
        var commits = new List<GitCommit>();
        foreach (GitCommit commit in document.Descendants<GitCommit>())
            commits.Add(commit);
        Assert.Equal(3, commits.Count);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(new[] { "A", "Recovered" }, scene.Parts.Where(part => part.Kind == ScenePartKind.Node).Select(part => part.Id));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCode.GitCommitReplaced), (diagnostic.Severity, diagnostic.Code));
        Assert.Equal(commits[1].IdSpan, diagnostic.Span);
        Assert.Equal("Recovered", commits[2].Id.ToString());
        Assert.Equal(source, document.SourceText);
    }

    [Fact]
    public void UniqueGitIds_KeepBothCommitsAndTheirConnection() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("gitGraph\ncommit id: \"First\"\ncommit id: \"Second\"");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        ScenePart[] commits = scene.Parts.Where(part => part.Kind == ScenePartKind.Node).ToArray();
        Assert.Equal(new[] { "First", "Second" }, commits.Select(part => part.Id));
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("First", scene.Parts[edge.From].Id);
        Assert.Equal("Second", scene.Parts[edge.To].Id);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
