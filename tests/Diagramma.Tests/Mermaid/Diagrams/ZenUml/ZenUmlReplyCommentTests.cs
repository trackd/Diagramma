using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlReplyCommentTests {
    private static (string Body, string Text) Case(string name) => name switch {
        "after" => ("@return\n// Result\nA->B: Done", "Result"),
        "both" => ("// Before\n@return\n// After\nA->B: Done", "Before\nAfter"),
        "before" => ("// Before\n@return\nA->B: Done", "Before"),
        "empty-before" => ("//\n@return\n// After\nA->B: Done", "\nAfter"),
        "empty-after" => ("// Before\n@return\n//\nA->B: Done", "Before\n"),
        "empty-both" => ("//\n@return\n//\nA->B: Done", "\n"),
        "blank-lines" => ("// Before\n//\n@return\n//\n// After\nA->B: Done", "Before\n\n\nAfter"),
        "crlf" => ("// Before\r\n@reply;\r\n// After\r\nA-->B: Done", "Before\nAfter"),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    [Theory]
    [InlineData("after")]
    [InlineData("both")]
    [InlineData("before")]
    [InlineData("empty-before")]
    [InlineData("empty-after")]
    [InlineData("empty-both")]
    [InlineData("blank-lines")]
    [InlineData("crlf")]
    public void ReplyComments_PreserveBothBlocksAndEmptyLines(string name) {
        (string Body, string Text) item = Case(name);
        string source = "zenuml\n" + item.Body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        ZenUmlStatement statement = default;
        int count = 0;
        foreach (ZenUmlStatement itemStatement in document.Descendants<ZenUmlStatement>()) {
            statement = itemStatement;
            count++;
        }
        Assert.Equal(1, count);
        Assert.Equal(ZenUmlStatementKind.Return, statement.Kind);
        Assert.Equal(item.Text, statement.GetCommentText());
        Assert.Equal("A", statement.From.GetNameText());
        Assert.Equal("B", statement.To.GetNameText());
        Assert.DoesNotContain("@", document.Text(statement.CommentSpan).ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CombinedCommentBudget_CountsItsJoinAndPreservesTheNote(bool modern) {
        const string source = "zenuml\n// Before\n@return\n// After\nA->B: Done";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        DiagramTheme theme = modern ? DiagramTheme.Default : DiagramTheme.Classic;
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme, MaxLabelLength = 12 });
        Assert.NotNull(scene);
        Assert.Equal("Before\nAfter", Assert.Single(scene!.Parts, part => part.Kind == ScenePartKind.Note).Text);
        document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme, MaxLabelLength = 11 }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, diagnostic.Code);
        Assert.Equal("// After", document.Text(diagnostic.Span).ToString());
    }

    [Fact]
    public void SeparateCommentProviders_ExcludeTheAnnotationAndCoverTheRenderedNote() {
        const string source = "zenuml\n// Before\n@return\n// After\nA->B: Done";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        SourceSpan first = default, second = default;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            first = statement.CommentSpan;
            second = statement.AdditionalCommentSpan;
        }
        Assert.Equal(new SourceSpan(source.IndexOf("// Before", StringComparison.Ordinal), 9), first);
        Assert.Equal(new SourceSpan(source.IndexOf("// After", StringComparison.Ordinal), 8), second);
        PixelScene? scene = OrNull.Arrange(document);
        Assert.NotNull(scene);
        ScenePart note = Assert.Single(scene!.Parts, part => part.Kind == ScenePartKind.Note);
        Assert.Equal(SourceSpan.FromBounds(first.Start, second.End), Assert.IsType<SourceSpan>(note.SourceSpan));
    }

    [Fact]
    public void InvalidAdditionalComment_ReportsItsOwnSourceBlock() {
        const string source = "zenuml\n// Before\n@return\n// After\0\nA->B: Done";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Null(OrNull.Arrange(document));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidLabelText, diagnostic.Code);
        Assert.Equal("// After\0", document.Text(diagnostic.Span).ToString());
    }

    [Fact]
    public void FirstCommentOverflow_KeepsTheFirstProvider() {
        const string source = "zenuml\n// Before\n@return\n// After\nA->B: Done";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 5 }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, diagnostic.Code);
        Assert.Equal("// Before", document.Text(diagnostic.Span).ToString());
    }

    [Fact]
    public void RejectedReplyAndContextReuse_DoNotLeakEitherCommentBlock() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\n// Before\n@return\n// After\nA\n// Next\nStore.read()", ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        int calls = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            calls++;
            Assert.Equal("Next", statement.GetCommentText());
            Assert.True(statement.AdditionalCommentSpan.IsEmpty);
        }
        Assert.Equal(1, calls);
        document = context.ParseReused("zenuml\nApi.read()", ZenUmlParser.Instance);
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            Assert.Equal(string.Empty, statement.GetCommentText());
            Assert.True(statement.CommentSpan.IsEmpty);
            Assert.True(statement.AdditionalCommentSpan.IsEmpty);
        }
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlReplyCommentAllocationTests {
    [Theory]
    [InlineData("Before", "After")]
    [InlineData("", "")]
    [InlineData("", "After")]
    public void SplitComments_ReparseWithoutAllocatingAndMaterializeOnlyTheOwnedResult(string before, string after) {
        string source = "zenuml\n// " + before + "\n@return\n// " + after + "\nA->B: Done";
        string expected = before + "\n" + after;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Equal(0, Allocations.Measure(() => document = context.ParseReused(source, ZenUmlParser.Instance), warmup: 256));
        ZenUmlStatement statement = default;
        foreach (ZenUmlStatement item in document.Descendants<ZenUmlStatement>())
            statement = item;
        string result = string.Empty;
        long baseline = Allocations.Measure(() => result = new string('x', expected.Length), warmup: 256);
        Assert.Equal(baseline, Allocations.Measure(() => result = statement.GetCommentText(), warmup: 256));
        Assert.Equal(expected, result);
    }
}
