using System.Text;

namespace Diagramma.Tests.Mermaid.Parsing;

/// <summary>
/// One more front matter block after the first: Mermaid 13 finds the diagram past it and reads none of its keys (core
/// preprocess/diagram-start.ts), so the types whose grammar hides the block draw, and the others refuse it.
/// </summary>
public sealed class SecondFrontMatterTests {
    private const string First = "---\ntitle: First\n---\n", Second = "---\ntitle: Second\nconfig:\n  theme: forest\n---\n", Pie = "pie\n\"a\" : 1\n\"b\" : 2\n";

    [Theory]
    [InlineData("architecture-beta\nservice s(server)[a]")]
    [InlineData("cynefin-beta\ncomplex\n\"a\"")]
    [InlineData("eventmodeling\ntf 01 ui A")]
    [InlineData("gitGraph\ncommit")]
    [InlineData("info")]
    [InlineData("packet-beta\n0-7: \"a\"")]
    [InlineData("pie\n\"a\" : 1")]
    [InlineData("radar-beta\naxis a,b,c\ncurve x{1,2,3}")]
    [InlineData("railroad-beta\nrule = terminal(\"a\") ;")]
    [InlineData("wardley-beta\ncomponent A [0.5, 0.5]")]
    public void TypesThatHideIt_Draw_WithTheFirstBlocksKeysAlone(string body) {
        foreach (string between in new[] { "", "%% note\n", "%%{init: {\"look\": \"classic\"}}%%\n\n" }) {
            string source = First + between + Second + "%% more\n" + body;
            MermaidDocument document = SceneParser.Parse(source);
            Assert.False(document.HasErrors);
            Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray(), static item => item.Code == DiagnosticCode.InvalidFrontMatter);
            Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
            Assert.Equal((First + between).Length, diagnostic.Span.Start);
            Assert.True(document.TryGetTitle(out SourceSpan title));
            Assert.Equal("First", document.Text(title).ToString());
            Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        }
    }

    [Theory]
    [InlineData("flowchart TB\nA-->B")]
    [InlineData("sequenceDiagram\nA->>B: x")]
    [InlineData("classDiagram\nclass A")]
    [InlineData("treemap-beta\n\"a\": 1")]
    [InlineData("json-beta\n{}")]
    public void OtherTypes_RefuseIt_AndSayWhy(string body) {
        MermaidDocument document = SceneParser.Parse(First + "%% note\n" + Second + body);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCode.ExpectedHeader), (diagnostic.Severity, diagnostic.Code));
        Assert.Equal((First + "%% note\n").Length, diagnostic.Span.Start);
        Assert.Contains("Another front matter block", diagnostic.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(First + Second + First + Pie, false)] // a third
    [InlineData(First + "---\n" + Pie, false)] // never closed
    [InlineData(First + "  ---\n  title: x\n  ---\n" + Pie, false)] // closed only at its indent
    [InlineData(First + "  ---\n  title: x\n---\n" + Pie, true)]
    public void Block_ClosesAtTheStartOfALine_AndIsOne(string source, bool drawn) =>
        Assert.Equal(drawn, !SceneParser.Parse(source).HasErrors);

    // Each two blocks were read one level deeper: 20,000 ended the process. The number of blocks past the second changed the error too.
    [Theory]
    [InlineData(Pie, "")]
    [InlineData(Pie, "%% note\n")]
    [InlineData(Pie, "%%{init: {}}%%\n\n")]
    [InlineData("flowchart TB\nA-->B", "")]
    [InlineData("flowchart TB\nA-->B", "%% note\n")]
    [InlineData("flowchart TB\nA-->B", "%%{init: {}}%%\n\n")]
    public void AnyNumberOfFurtherBlocks_IsOneError_AtTheThird(string body, string between) {
        foreach (int count in new[] { 2, 3, 4, 5, 100, 100_000 }) {
            var source = new StringBuilder(First);
            for (int i = 0; i < count; i++)
                source.Append(between).Append("---\n---\n");
            MermaidDocument document = SceneParser.Parse(source.Append(body).ToString());
            Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal((DiagnosticSeverity.Error, DiagnosticCode.ExpectedHeader), (diagnostic.Severity, diagnostic.Code));
            Assert.Equal((First + between + "---\n---\n" + between).Length, diagnostic.Span.Start);
            Assert.Contains("Another front matter block", diagnostic.Message, StringComparison.Ordinal);
        }
    }
}
