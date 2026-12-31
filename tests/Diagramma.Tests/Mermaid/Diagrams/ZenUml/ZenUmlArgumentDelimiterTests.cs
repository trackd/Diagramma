using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlArgumentDelimiterTests {
    [Theory]
    [InlineData("'")]
    [InlineData("`")]
    public void LiteralQuoteCharacters_DoNotHideStructuralParenthesesOrCaptureFollowingBodies(string quote) {
        string source = "zenuml\nApi.read(" + quote + "a) b" + quote + ", c) {Store.load()}\r\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        int calls = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            calls++;
            Assert.True(statement.To.Name.SequenceEqual("Api") || statement.To.Name.SequenceEqual("End"));
            if (statement.To.Name.SequenceEqual("Api")) {
                Assert.Equal(quote + "a", statement.Arguments.ToString());
                Assert.Equal(source.IndexOf('(') + 1, statement.ArgumentsSpan.Start);
                Assert.Equal(source.IndexOf(')'), statement.ArgumentsSpan.End);
                Assert.Equal("Api.read(" + quote + "a)", document.Text(statement.Node.Span).ToString());
            }
            else {
                Assert.Equal("End.read()", document.Text(statement.Node.Span).ToString());
            }
        }
        Assert.Equal(2, calls);
    }

    [Fact]
    public void DoubleQuotedParentheses_RetainTheirOriginalArgumentsAndNestedInvocation() {
        const string source = "zenuml\nApi.read(\"a) b\", c){Store.load()}\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int nested = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.To.Name.SequenceEqual("Api"))
                Assert.Equal("\"a) b\", c", statement.Arguments.ToString());
            if (statement.To.Name.SequenceEqual("Store")) {
                nested++;
                Assert.Equal("Api", statement.From.Name.ToString());
                Assert.Equal("Store.load()", document.Text(statement.Node.Span).ToString());
            }
        }
        Assert.Equal(1, nested);
    }
}
