using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlCommentTriviaTests {
    [Theory]
    [InlineData("\n;// Third", "First\nThird")]
    [InlineData("\n;; // Third", "First\nThird")]
    [InlineData("\n/* ignored *///\n// Third", "First\n\nThird")]
    [InlineData("\n/* ignored\n// hidden\n*/ // Third", "First\nThird")]
    [InlineData("\r\n;/* ignored */ // Third", "First\nThird")]
    [InlineData("\r;/* ignored */ // Third", "First\nThird")]
    public void CommentTrivia_PreservesEveryAuthoredNoteLineWithoutIncludingBlockComments(string between, string expected) {
        string source = "zenuml\n// First" + between + "\nClient->Api: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        var statements = new List<ZenUmlStatement>();
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
            statements.Add(statement);
        ZenUmlStatement call = Assert.Single(statements);
        Assert.Equal(expected, call.GetCommentText());
        string raw = "// First" + between;
        Assert.Equal(raw, document.Text(call.CommentSpan).ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        ScenePart note = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note);
        // A drawing has no blank line where a comment line is empty, as in Mermaid 13.
        Assert.Equal(expected.Replace("\n\n", "\n", StringComparison.Ordinal), note.Text);
        Assert.Equal(raw, document.Text(note.SourceSpan!.Value).ToString());
        Assert.Equal("Client", scene.Parts[note.From].Id);
    }

    [Theory]
    [InlineData("\n; // Third")]
    [InlineData("\n/* a long hidden block\n// this text must not consume the note budget\n*/ // Third")]
    public void CommentBudget_CountsAllVisibleLinesAndExcludesHiddenTrivia(string between) {
        string source = "zenuml\n// First" + between + "\nClient->Api: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 11 });
        Assert.NotNull(scene);
        Assert.Equal("First\nThird", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note).Text);
        document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 10 }));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, error.Code);
        Assert.Equal("// First" + between, document.Text(error.Span).ToString());
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlCommentTriviaAllocationTests {
    [Fact]
    public void TriviaSeparatedNotes_CountWithoutAllocatingAndOwnOnlyTheirJoinedText() {
        const string source = "zenuml\n// First\n;/* ignored\n// hidden\n*/ // Third\nClient->Api: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        SourceSpan span = default;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
            span = statement.CommentSpan;
        int length = -1;
        Assert.Equal(0, Allocations.Measure(() => length = ZenUmlText.CommentLength(document.Text(span)), warmup: 256));
        Assert.Equal("First\nThird".Length, length);
        string value = string.Empty;
        long baseline = Allocations.Measure(() => value = new string('x', length), warmup: 256);
        Assert.Equal(baseline, Allocations.Measure(() => value = ZenUmlText.Comment(document.Text(span)), warmup: 256));
        Assert.Equal("First\nThird", value);
        Assert.Equal(0, Allocations.Measure(() => document = context.ParseReused(source, ZenUmlParser.Instance), warmup: 256));
    }
}
