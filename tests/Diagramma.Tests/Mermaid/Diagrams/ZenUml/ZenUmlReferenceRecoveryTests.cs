using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlReferenceRecoveryTests {
    [Theory]
    [InlineData("ref(\"Review\", Api, =)\nEnd.read()")]
    [InlineData("ref(\"Review\", Api,, Store)\nEnd.read()")]
    [InlineData("ref(\"Review\", // gap\nApi)\nEnd.read()")]
    [InlineData("ref(\"Review\", Api\nEnd.read()")]
    public void InvalidLists_DoNotCreateTitleOrPartialParticipantLifelines(string body) {
        foreach (string newline in new[] { "\n", "\r\n", "\r" }) {
            string source = "zenuml" + newline + body.Replace("\n", newline, StringComparison.Ordinal);
            using var parser = new MermaidParserContext();
            MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
            Assert.True(document.HasErrors);
            int calls = 0;
            foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
                Assert.NotEqual(ZenUmlStatementKind.Reference, statement.Kind);
                if (statement.To.GetNameText() == "End") {
                    calls++;
                    Assert.Equal("End.read()", statement.Node.Text.ToString());
                    Assert.True(statement.From.Node.IsDefault);
                }
            }
            foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>())
                Assert.Equal("End", participant.GetNameText());
            Assert.Equal(1, calls);
            Assert.True(document.SourceText.SequenceEqual(source));
        }
    }

    [Fact]
    public void MissingClose_PreservesTheCallerAndEnclosingCloser() {
        const string source = "zenuml\nOwner.read(){ref(\"Review\", Api\nStore.read()}\nEnd.read()";
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        int store = 0, end = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.To.GetNameText() == "Store") {
                store++;
                Assert.Equal("Owner", statement.From.GetNameText());
                Assert.Equal("Store.read()", statement.Node.Text.ToString());
            }
            if (statement.To.GetNameText() == "End") {
                end++;
                Assert.True(statement.From.Node.IsDefault);
            }
        }
        Assert.Equal(1, store);
        Assert.Equal(1, end);
    }

    [Fact]
    public void UnfinishedComments_DoNotExposeCallsWithinTheComment() {
        const string source = "zenuml\nref(\"Review\", Api /* unfinished\nEnd.read()";
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.ZenUmlUnterminatedComment);
        int participants = 0;
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>())
            participants++;
        Assert.Equal(0, participants);
    }

    [Theory]
    [InlineData("ref(\"Review\", Api) Continue")]
    [InlineData("ref(\"Review\", Api, =)\nEnd.read()")]
    [InlineData("Owner.read(){ref(\"Review\", Api\r\nStore.read()}\r\nEnd.read()")]
    public void WarmedReferences_ReusePooledStorage(string body) {
        string source = "zenuml\n" + body;
        using var parser = new MermaidParserContext();
        parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.Equal(0, Allocations.Measure(() => parser.ParseReused(source, ZenUmlParser.Instance), warmup: 256));
    }
}
