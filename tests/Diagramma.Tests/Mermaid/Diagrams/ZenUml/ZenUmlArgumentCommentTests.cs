using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlArgumentCommentTests {
    [Theory]
    [InlineData("call")]
    [InlineData("create")]
    [InlineData("frame")]
    public void UnclosedArgumentComment_ConsumesToEofWithoutPhantomFollowingCalls(string kind) {
        string head = kind switch { "call" => "Api.read", "create" => "new Entry", _ => "if" };
        string source = "zenuml\n" + head + "(value /* unfinished) {Store.load()}\r\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        // Mermaid 13 draws it: the open list takes the rest of the text, and an `if` left so has an empty frame.
        Assert.False(document.HasErrors);
        int commentStart = source.IndexOf("/*", StringComparison.Ordinal);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Span.Start == commentStart && diagnostic.Span.End == source.Length);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.UnbalancedBracket
            && diagnostic.Severity == DiagnosticSeverity.Warning && diagnostic.Span.Start == source.IndexOf('(') && diagnostic.Span.Length == 1);
        int statements = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            statements++;
            if (kind == "frame") {
                Assert.Equal(ZenUmlStatementKind.Fragment, statement.Kind);
                Assert.Equal(source.IndexOf('(') + 1, statement.LabelSpan.Start);
                Assert.Equal(source.Length, statement.LabelSpan.End);
                continue;
            }
            Assert.Equal(kind == "call" ? ZenUmlStatementKind.Sync : ZenUmlStatementKind.Create, statement.Kind);
            Assert.Equal(source.IndexOf('(') + 1, statement.ArgumentsSpan.Start);
            Assert.Equal(source.Length, statement.ArgumentsSpan.End);
            Assert.Equal(source.AsSpan(statement.ArgumentsSpan.Start).ToString(), statement.Arguments.ToString());
            Assert.Equal(source.AsSpan("zenuml\n".Length).ToString(), document.Text(statement.Node.Span).ToString());
        }
        Assert.Equal(1, statements);
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>())
            Assert.False(participant.Name.SequenceEqual("Store") || participant.Name.SequenceEqual("End"));
    }

    [Fact]
    public void ClosedAndQuotedCommentMarkers_PreserveNestedCallOwnershipAndRanges() {
        const string source = "zenuml\nApi.read(value /* inner ) ( */ , \"/* literal )\"){Store.load()}\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int nested = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.To.Name.SequenceEqual("Store")) {
                nested++;
                Assert.Equal("Api", statement.From.Name.ToString());
                Assert.Equal("read", statement.Node.Parent.As<ZenUmlStatement>().GetMethodText());
                Assert.Equal("Store.load()", document.Text(statement.Node.Span).ToString());
            }
            if (statement.To.Name.SequenceEqual("Api"))
                Assert.Equal("value /* inner ) ( */ , \"/* literal )\"", statement.Arguments.ToString());
        }
        Assert.Equal(1, nested);
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlArgumentCommentAllocationTests {
    [Fact]
    public void WarmedUnclosedArgumentComments_AllocateNoTokenOrDiagnosticStrings() {
        const string source = "zenuml\nApi.read(value /* unfinished) {Store.load()}\nEnd.read()";
        using var context = new MermaidParserContext();
        int errors = 0;
        void Parse() {
            MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
            if (document.HasErrors || document.Diagnostics.IsEmpty)
                throw new InvalidOperationException("The unclosed comment and argument list must be drawn with their warnings.");
            foreach (Diagnostic diagnostic in document.Diagnostics)
                errors += diagnostic.Span.Length;
        }
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
        Assert.True(errors > 0);
    }
}
