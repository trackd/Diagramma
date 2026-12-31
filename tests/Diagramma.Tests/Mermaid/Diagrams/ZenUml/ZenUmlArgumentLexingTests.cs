using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlArgumentLexingTests {
    [Theory]
    [InlineData("Api.read", "\n")]
    [InlineData("Api.read", "\r\n")]
    [InlineData("Api.read", "\r")]
    [InlineData("new Entry", "\n")]
    [InlineData("new Entry", "\r\n")]
    [InlineData("new Entry", "\r")]
    public void UnterminatedArgumentString_StopsAtItsOriginalLineAndRetainsFollowingCalls(string head, string newline) {
        string arguments = "\"bad" + newline + "value";
        string source = "zenuml\n" + head + "(" + arguments + "){Store.load()}\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.UnterminatedString);
        Assert.Equal(source.IndexOf('"'), diagnostic.Span.Start);
        Assert.Equal("\"bad", document.Text(diagnostic.Span).ToString());
        int outer = 0, nested = 0, following = 0;
        string target = head == "Api.read" ? "Api" : "Entry";
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.To.Name.SequenceEqual(target)) {
                outer++;
                Assert.Equal(arguments, document.Text(statement.ArgumentsSpan).ToString());
                Assert.Equal(head + "(" + arguments + "){Store.load()}", document.Text(statement.Node.Span).ToString());
            }
            else if (statement.To.Name.SequenceEqual("Store")) {
                nested++;
                Assert.Equal(target, statement.From.Name.ToString());
                Assert.Equal("Store.load()", document.Text(statement.Node.Span).ToString());
            }
            else if (statement.To.Name.SequenceEqual("End")) {
                following++;
                Assert.Equal("End.read()", document.Text(statement.Node.Span).ToString());
            }
        }
        Assert.Equal(1, outer);
        Assert.Equal(1, nested);
        Assert.Equal(1, following);
    }

    [Fact]
    public void ArgumentComments_DoNotBecomeNotesOnNestedOrFollowingStatements() {
        const string source = "zenuml\n// Before\nApi.read(value // Inside\n, other){Store.load()}\n// After\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            string expected = statement.To.Name.SequenceEqual("Api") ? "Before" : statement.To.Name.SequenceEqual("End") ? "After" : string.Empty;
            Assert.Equal(expected, statement.GetCommentText());
        }
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlArgumentLexingAllocationTests {
    [Theory]
    [InlineData("zenuml\nApi.read(\"bad\nvalue){Store.load()}\nEnd.read()", true)]
    [InlineData("zenuml\nApi.read(value %% ignored )\n, other){Store.load()}\nEnd.read()", false)]
    [InlineData("zenuml\nApi.read(value %%{init: {\"theme\":\"dark\"}}%%, other){Store.load()}", false)]
    public void WarmedArgumentLexing_ReusesTokenCursorWithoutAllocating(string source, bool errors) {
        using var context = new MermaidParserContext();
        int calls = 0;
        void Parse() {
            MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
            if (document.HasErrors != errors)
                throw new InvalidOperationException("Argument recovery changed error state.");
            foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
                calls += statement.ArgumentsSpan.Length;
        }
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
        Assert.True(calls > 0);
    }
}
