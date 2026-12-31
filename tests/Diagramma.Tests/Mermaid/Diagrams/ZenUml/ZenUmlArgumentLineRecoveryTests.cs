using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlArgumentLineRecoveryTests {
    [Theory]
    [InlineData("Api.read(value", false)]
    [InlineData("Api.read(", false)]
    [InlineData("new Entry(value", false)]
    [InlineData("Api.read(value", true)]
    public void MissingArgumentCloser_PreservesTheNextCallNoteAndCaller(string header, bool nested) {
        foreach (string newline in new[] { "\n", "\r\n", "\r" }) {
            string prefix = "zenuml" + newline + (nested ? "Owner.run(){" : "");
            string source = prefix + header + newline + "// Retained" + newline + "End.read()"
                + (nested ? "}" + newline + "After.read()" : "");
            using var parser = new MermaidParserContext();
            MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
            Assert.True(document.HasErrors);
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.UnbalancedBracket, error.Code);
            Assert.Equal(new SourceSpan(prefix.Length + header.IndexOf('('), 1), error.Span);
            int calls = 0;
            foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
                calls++;
                string target = statement.To.GetNameText();
                if (target == "End") {
                    Assert.Equal("End.read()", statement.Node.Text.ToString());
                    Assert.Equal("Retained", statement.GetCommentText());
                    Assert.Equal("// Retained", document.Text(statement.CommentSpan).ToString());
                    if (nested)
                        Assert.Equal("Owner", statement.From.GetNameText());
                    else
                        Assert.True(statement.From.Node.IsDefault);
                }
                else if (target == "After") {
                    Assert.True(statement.From.Node.IsDefault);
                }
                else if (target is "Api" or "Entry") {
                    Assert.Equal(header, statement.Node.Text.ToString());
                    Assert.Equal(header[(header.IndexOf('(') + 1)..], statement.Arguments.ToString());
                    Assert.Equal(prefix.Length + header.Length, statement.ArgumentsSpan.End);
                }
            }
            Assert.Equal(nested ? 4 : 2, calls);
            Assert.Null(OrNull.Arrange(document));
            Assert.True(document.SourceText.SequenceEqual(source));
        }
    }

    [Theory]
    [InlineData("value /* one\n two */")]
    [InlineData("\"line\",\n\"value\"")]
    [InlineData("\nvalue\n")]
    public void CompleteMultilineArguments_PreserveTheirRawRangesAndBody(string arguments) {
        string source = "zenuml\nApi.read(" + arguments + "){Store.load()}\nEnd.read()";
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int calls = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            calls++;
            if (statement.To.GetNameText() == "Api") {
                Assert.Equal(arguments, document.Text(statement.ArgumentsSpan).ToString());
                Assert.Equal(arguments.Trim(), statement.Arguments.ToString());
            }
            if (statement.To.GetNameText() == "Store")
                Assert.Equal("Api", statement.From.GetNameText());
        }
        Assert.Equal(3, calls);
    }

    [Fact]
    public void MissingArgumentCloser_DoesNotLeaveTheFollowingArrowInArgumentMode() {
        const string source = "zenuml\nApi.run(\nClient->Store: Recover the order";
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        Assert.Single(document.Diagnostics.ToArray());
        int calls = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            calls++;
            if (statement.Kind != ZenUmlStatementKind.Async)
                continue;
            Assert.Equal("Client", statement.From.GetNameText());
            Assert.Equal("Store", statement.To.GetNameText());
            Assert.Equal("Recover the order", document.Text(statement.LabelSpan).ToString());
            Assert.Equal("Client->Store: Recover the order", statement.Node.Text.ToString());
        }
        Assert.Equal(2, calls);
        Assert.True(document.SourceText.SequenceEqual(source));
    }

    [Fact]
    public void UnfinishedCommentAfterANewline_DoesNotExposeHiddenCalls() {
        const string source = "zenuml\nApi.read(value\n/* unfinished)\nEnd.read()";
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        int calls = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            calls++;
            Assert.Equal("Api", statement.To.GetNameText());
            Assert.Equal(source.Length, statement.ArgumentsSpan.End);
        }
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData("Api.read(value\r\nEnd.read()")]
    [InlineData("Owner.run(){new Entry(value\rEnd.read()}\rAfter.read()")]
    public void ArgumentRecovery_ReusesPooledStorageWithoutAllocating(string body) {
        string source = "zenuml\n" + body;
        using var parser = new MermaidParserContext();
        void Parse() {
            MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
            if (!document.HasErrors)
                throw new InvalidOperationException("Missing argument closer must remain an error.");
        }
        Parse();
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
    }
}
