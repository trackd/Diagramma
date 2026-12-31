using Diagramma.Mermaid;
using System.Globalization;
namespace Diagramma.Tests.Mermaid.Limits;

/// <summary>Renderer limits are layout diagnostics: the tree accepts the source, and only rendering reports a 3xx code.</summary>
public sealed class RenderLimitTests {
    private static DiagnosticCode[] Codes(MermaidDocument document) => [.. document.Diagnostics.ToArray().Select(diagnostic => diagnostic.Code)];

    [Theory]
    [InlineData("flowchart TD\nA[{0}]", DiagnosticCode.TextTooLong)]
    [InlineData("flowchart TD\nA -->|{0}| B", DiagnosticCode.TextTooLong)]
    [InlineData("flowchart TD\nA@{{ label: \"{0}\" }}", DiagnosticCode.TextTooLong)]
    [InlineData("flowchart TD\n{0}", DiagnosticCode.IdentifierTooLong)]
    [InlineData("flowchart TD\nA:::{0}", DiagnosticCode.IdentifierTooLong)]
    [InlineData("block\n{0}", DiagnosticCode.IdentifierTooLong)]
    [InlineData("block\na[\"{0}\"]", DiagnosticCode.TextTooLong)]
    public void LongTextAndIdentifiers_ParseButDoNotRender(string format, DiagnosticCode code) {
        // Identifiers keep 512 characters; labels take the shared label limit.
        int limit = code == DiagnosticCode.IdentifierTooLong ? 512 : Diagramma.Mermaid.Diagrams.MermaidLimits.MaxLabelLength;
        string source = string.Format(CultureInfo.InvariantCulture, format, new string('a', limit + 1));
        Limit(source, code);
        using var context = new MermaidParserContext();
        MermaidDocument under = context.ParseReused(string.Format(CultureInfo.InvariantCulture, format, new string('a', limit)));
        OrNull.ArrangeText(under, new TextLayoutOptions { Width = 100 });
        Assert.DoesNotContain(code, Codes(under));
    }

    [Theory]
    [InlineData("block\ncolumns 65\na", DiagnosticCode.ValueOutOfRange)]
    [InlineData("C4Context\nPerson(u, a, b, c, d, e, f, g, h, i, j, k, l)", DiagnosticCode.TooManyArguments)]
    public void ValuesOutsideTheRendererRange_ParseButDoNotRender(string source, DiagnosticCode code) => Limit(source, code);

    [Theory]
    [InlineData("block\na:65")]
    [InlineData("block\nblock:g:65\na\nend")]
    [InlineData("block\n  columns 2\n  a:5000 b")]
    public void WideBlockSpans_AreCutWithAWarning(string source) {
        // Mermaid 13 draws spans up to 1,000 columns; the layouts cut at 64, as they cut a spacer. (64 cells across do not fit
        // 80 terminal columns, so only the two-column row draws as cells.)
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        if (source.Contains("columns", StringComparison.Ordinal))
            Assert.NotNull(MermaidDiagram.ArrangeText(document));
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.False(document.HasErrors);
        Assert.Contains(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.ValueOutOfRange && d.Severity == DiagnosticSeverity.Warning);
    }

    [Fact]
    public void WideBlockSpacers_AreCutWithAWarning() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("block\n  columns 3\n  a space:100001 b");
        Assert.NotNull(MermaidDiagram.ArrangeText(document));
        Assert.Contains(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.ValueOutOfRange && d.Severity == DiagnosticSeverity.Warning);
    }

    [Theory]
    [InlineData("packet\n0-4096: \"a\"")]
    [InlineData("packet\n0-99999999999999999999: \"a\"")]
    [InlineData("packet\n0-15: \"a\"\n+99999999999999999999: \"b\"\n+1: \"c\"")]
    public void PacketBitsPastTheRendererRange_AreCutWithAWarning(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        // The pixel scene draws the bits up to the cap; the terminal grid has no room for 4096 of them.
        Assert.NotNull(MermaidDiagram.Arrange(source));
        OrNull.ArrangeText(document);
        Assert.Single(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.ValueOutOfRange && d.Severity == DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Render_LowersAParsedDocumentWithoutReparsing() {
        const string source = "---\ntitle: Caption\n---\nflowchart LR\naccTitle: Access\nA --> B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        TextScene scene = MermaidDiagram.ArrangeText(document);
        TextScene expected = MermaidDiagram.ArrangeText(source)!;
        Assert.Equal(expected.ToText(), scene.ToText());
        Assert.Equal(expected.AccessibleTitle, scene.AccessibleTitle);
    }

    [Fact]
    public void Render_ReturnsNullForADocumentWithErrors() {
        using var context = new MermaidParserContext();
        Assert.Null(OrNull.ArrangeText(context.ParseReused("nothing here")));
    }

    [Theory]
    [InlineData("blockquote")]
    [InlineData("mindmapper")]
    [InlineData("kanbanboard")]
    [InlineData("C4Other")]
    [InlineData("gitGraphs")]
    [InlineData("requirementDiagrams")]
    [InlineData("architecture-betas")]
    public void Headers_MatchWholeWords(string header) {
        using var context = new MermaidParserContext();
        Assert.Equal([DiagnosticCode.ExpectedHeader], Codes(context.ParseReused(header + "\n")));
    }

    [Theory]
    [InlineData("gitGraph:\ncommit")]
    [InlineData("gitGraph LR:\ncommit")]
    [InlineData("C4Container\nPerson(u, \"User\")")]
    [InlineData("block-beta\na")]
    public void Headers_StillMatchTheirForms(string source) {
        using var context = new MermaidParserContext();
        Assert.False(context.ParseReused(source).HasErrors);
    }

    private static void Limit(string source, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(Codes(document));
        Assert.Null(OrNull.ArrangeText(document, new TextLayoutOptions { Width = 100 }));
        Assert.Equal([code], Codes(document));
        Assert.True((int)code is >= 300 and < 400);
        Assert.False(MermaidDiagram.TryArrangeText(source, out _, new TextLayoutOptions { Width = 100 }));
    }
}
