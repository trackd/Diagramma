using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlCommentBoundaryTests {
    [Theory]
    [InlineData("@(d// Note\nNext.x()")]
    [InlineData("@(;@d// Note\nNext.x()")]
    [InlineData("@(\n;result = d e// Note\nNext.x()")]
    [InlineData("@(;d.// Note\nNext.x()")]
    [InlineData("@(;@return d// Note\nNext.x()")]
    public void FailedStatement_DoesNotPromoteTextAfterItsComment(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
            Assert.Fail("Text inside a failed statement must not become a subsequent call.");
    }

    [Theory]
    [InlineData("@(;d//\n(")]
    [InlineData("@(;d// Note\n(")]
    [InlineData("(;d//\n(")]
    public void CommentAfterRecovery_PreservesTheDeclarationInsteadOfInventingACall(string body) {
        string source = "zenuml\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        int participants = 0;
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            participants++;
            Assert.True(participant.IsExplicit);
            Assert.Equal("d", participant.GetNameText());
            Assert.Equal(new SourceSpan(source.IndexOf('d'), 1), participant.NameSpan);
            Assert.Equal("d", document.Text(participant.Node.Span).ToString());
        }
        Assert.Equal(1, participants);
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
            Assert.Fail("Recovery must not turn a declaration into an invocation.");
    }

    [Fact]
    public void CommentBoundary_PreservesTheFollowingCallAndItsProvider() {
        const string source = "zenuml\n@(;d// Note\nNext.x()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        int calls = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            calls++;
            Assert.Equal("Next", statement.To.GetNameText());
            Assert.Equal("x", statement.GetMethodText());
            Assert.Equal("Note", statement.GetCommentText());
            Assert.Equal("// Note", document.Text(statement.CommentSpan).ToString());
            Assert.Equal("Next.x()", document.Text(statement.Node.Span).ToString());
        }
        Assert.Equal(1, calls);
        document = context.ParseReused("zenuml\nEnd.x()", ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
            Assert.Equal(string.Empty, statement.GetCommentText());
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlCommentBoundaryAllocationTests {
    [Theory]
    [InlineData("@(;d//\n(")]
    [InlineData("@(;d// Note\nNext.x()")]
    [InlineData("Api.read(id // context\n)\nNext.x()")]
    [InlineData("@(;d.// Note\nNext.x()")]
    public void CommentBoundaries_ReparseWithoutAllocating(string body) {
        string source = "zenuml\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Equal(0, Allocations.Measure(() => document = context.ParseReused(source, ZenUmlParser.Instance), warmup: 256));
    }
}
