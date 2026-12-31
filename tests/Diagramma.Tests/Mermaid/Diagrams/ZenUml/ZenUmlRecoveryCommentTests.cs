using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlRecoveryCommentTests {
    [Fact]
    public void RejectedStatement_DiscardsItsCommentAndPreservesTheFollowingCommentProvider() {
        const string source = "zenuml\n)// discarded\n// retained\nApi.x()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        int calls = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            calls++;
            Assert.Equal("retained", statement.GetCommentText());
            Assert.Equal(new SourceSpan(source.IndexOf("// retained", StringComparison.Ordinal), 11), statement.CommentSpan);
        }
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData("@return;A->B: Done")]
    [InlineData("@reply;;\n;A-->B: Done")]
    public void ReplyAnnotationSeparators_PreserveReturnKindAndOriginalStatementRange(string body) {
        string source = "zenuml\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int count = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            count++;
            Assert.Equal(ZenUmlStatementKind.Return, statement.Kind);
            Assert.True(statement.HasExplicitArrow);
            Assert.Equal(body, document.Text(statement.Node.Span).ToString());
            Assert.Equal("A", statement.From.GetNameText());
            Assert.Equal("B", statement.To.GetNameText());
        }
        Assert.Equal(1, count);
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlRecoveryCommentAllocationTests {
    [Theory]
    [InlineData(")// discarded\n// retained\nApi.x()")]
    [InlineData("@return;A->B: Done")]
    public void RecoveryAndReplySeparators_ReparseWithoutAllocating(string body) {
        string source = "zenuml\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Equal(0, Allocations.Measure(() => document = context.ParseReused(source, ZenUmlParser.Instance), warmup: 256));
    }
}
