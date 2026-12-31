using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlCaptionBudgetTests {
    [Theory]
    [InlineData("// Read", "Read", 4)]
    [InlineData("// Read\n// Write", "Read\nWrite", 10)]
    [InlineData("// Read\r\n// Write", "Read\nWrite", 10)]
    [InlineData("//   Read\r//\tWrite", "  Read\n\tWrite", 13)]
    public void CommentBudget_CountsRetainedTextAndLocatesTheOriginalComment(string comment, string expected, int limit) {
        string source = "zenuml\n" + comment + "\nApi.x()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        SourceSpan span = default;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            span = statement.CommentSpan;
            Assert.Equal(expected, statement.GetCommentText());
        }
        Assert.Equal(source.IndexOf("//", StringComparison.Ordinal), span.Start);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = limit });
        Assert.NotNull(scene);
        ScenePart note = Assert.Single(scene!.Parts, part => part.Kind == ScenePartKind.Note);
        // Mermaid reads a comment as Markdown, which collapses the spaces around a tab.
        Assert.Equal(expected.Contains('\t') ? " Read\nWrite" : expected, note.Text);
        Assert.Equal(span, Assert.IsType<SourceSpan>(note.SourceSpan));
        document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = limit - 1 }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, diagnostic.Code);
        Assert.Equal(span, diagnostic.Span);
        Assert.Contains(comment.TrimEnd(), document.Text(diagnostic.Span).ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ref(\"\\R\\e\\a\\d\",Api)", "\\R\\e\\a\\d", 4)]
    [InlineData("loop \"\\R\\e\\a\\d\" {Api.x()}", "\\R\\e\\a\\d", 4)]
    [InlineData("ref(\"Read\"\"only\",Api)", "Read\"\"only", 9)]
    [InlineData("loop \"Read\"\"only\" {Api.x()}", "Read\"\"only", 9)]
    public void QuotedCaptionBudget_CountsDecodedTextAndKeepsItsRawDiagnostic(string body, string raw, int limit) {
        string source = "zenuml\nApi\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxLabelLength = limit }));
        document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = limit - 1 }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, diagnostic.Code);
        Assert.Equal(raw, document.Text(diagnostic.Span).ToString());
        Assert.Equal(source.IndexOf(raw, StringComparison.Ordinal), diagnostic.Span.Start);
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlCaptionBudgetAllocationTests {
    [Theory]
    [InlineData("// Read\r\n// Write", "Read\nWrite")]
    [InlineData("//\n// Read\n//\n// Write\n//", "\nRead\n\nWrite\n")]
    [InlineData("// e\u0301 🚀", "e\u0301 🚀")]
    [InlineData("// \t \r\n//", "\t \n")]
    public void CommentCounting_AllocatesNothingAndMaterializationOwnsOnlyItsResult(string source, string expected) {
        int length = -1;
        Assert.Equal(0, Allocations.Measure(() => length = ZenUmlText.CommentLength(source), warmup: 256));
        Assert.Equal(expected.Length, length);
        string value = string.Empty;
        long baseline = Allocations.Measure(() => value = new string('x', expected.Length), warmup: 256);
        long actual = Allocations.Measure(() => value = ZenUmlText.Comment(source), warmup: 256);
        Assert.Equal(baseline, actual);
        Assert.Equal(expected, value);
    }
}
