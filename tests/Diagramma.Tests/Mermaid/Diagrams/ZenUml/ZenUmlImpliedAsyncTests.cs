using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlImpliedAsyncTests {
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void ImpliedMessages_PreserveCallerTargetAndOriginalCaption(string newline) {
        const string caption = "Don't retry; {safe}: // literal";
        string source = "zenuml" + newline + "Owner.read(){\"Public API\": " + caption
            + newline + "Store.read()}" + newline + "End.read()";
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int messages = 0, following = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.Kind == ZenUmlStatementKind.Async) {
                messages++;
                Assert.Equal("Owner", statement.From.GetNameText());
                Assert.Equal("Public API", statement.To.GetNameText());
                Assert.Equal(caption, document.Text(statement.LabelSpan).ToString());
                Assert.Equal(new SourceSpan(source.IndexOf(caption, StringComparison.Ordinal), caption.Length), statement.LabelSpan);
                Assert.Equal("\"Public API\": " + caption, statement.Node.Text.ToString());
            }
            if (statement.To.GetNameText() == "Store") {
                following++;
                Assert.Equal("Owner", statement.From.GetNameText());
            }
            if (statement.To.GetNameText() == "End") {
                following++;
                Assert.True(statement.From.Node.IsDefault);
            }
        }
        Assert.Equal(1, messages);
        Assert.Equal(2, following);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.True(document.SourceText.SequenceEqual(source));
    }

    [Theory]
    [InlineData("Api: Read orders", "Read orders")]
    [InlineData("Api:", "")]
    public void RootMessage_UsesTheImplicitStarter(string body, string label) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int count = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            count++;
            Assert.Equal(ZenUmlStatementKind.Async, statement.Kind);
            Assert.True(statement.From.Node.IsDefault);
            Assert.Equal("Api", statement.To.GetNameText());
            Assert.Equal(label, document.Text(statement.LabelSpan).ToString());
        }
        Assert.Equal(1, count);
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    [Theory]
    [InlineData("Api: Read orders")]
    [InlineData("Owner.read(){Api: {ready: true}\nStore.read()}\nEnd.read()")]
    [InlineData("@Starter Client\nApi: Read")]
    public void WarmedParsing_DoesNotAllocate(string body) {
        string source = "zenuml\n" + body;
        using var parser = new MermaidParserContext();
        void Parse() {
            if (parser.ParseReused(source, ZenUmlParser.Instance).HasErrors)
                throw new InvalidOperationException("Implied async parsing failed.");
        }
        Parse();
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
    }
}
