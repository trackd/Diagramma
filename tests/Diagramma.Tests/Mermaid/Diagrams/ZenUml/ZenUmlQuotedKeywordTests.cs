using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlQuotedKeywordTests {
    [Theory]
    [InlineData("if")]
    [InlineData("group")]
    [InlineData("return")]
    [InlineData("ref")]
    [InlineData("new")]
    [InlineData("const")]
    [InlineData("await")]
    public void QuotedKeywordIdentity_RetainsAliasesEndpointsAndExactOriginalRanges(string keyword) {
        string source = "zenuml\n\"" + keyword + "\" as \"Readable keyword\"\nClient->\"" + keyword + "\": Read\n\"" + keyword + "\".fetch(){\"" + keyword + "\"->Worker: Nested}\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int identities = 0;
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (!participant.IsCanonical || !participant.Name.SequenceEqual(keyword))
                continue;
            identities++;
            Assert.Equal("Readable keyword", participant.GetLabelText());
            Assert.Equal(source.IndexOf('"') + 1, participant.NameSpan.Start);
            Assert.Equal(keyword.Length, participant.NameSpan.Length);
            Assert.Equal('"', source[participant.NameSpan.Start - 1]);
            Assert.Equal('"', source[participant.NameSpan.End]);
            Assert.Equal("\"" + keyword + "\" as \"Readable keyword\"", document.Text(participant.Node.Span).ToString());
        }
        Assert.Equal(1, identities);
        int nested = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            Assert.NotEqual(ZenUmlStatementKind.Create, statement.Kind);
            Assert.NotEqual(ZenUmlStatementKind.Fragment, statement.Kind);
            if (statement.Kind == ZenUmlStatementKind.Async && document.Text(statement.LabelSpan).SequenceEqual("Nested")) {
                nested++;
                Assert.Equal(keyword, statement.From.GetNameText());
                Assert.Equal("Worker", statement.To.GetNameText());
                Assert.Equal("\"" + keyword + "\"->Worker: Nested", document.Text(statement.Node.Span).ToString());
                Assert.Equal("fetch", statement.Node.Parent.As<ZenUmlStatement>().GetMethodText());
            }
        }
        Assert.Equal(1, nested);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Contains(scene.Parts, part => part.Id == keyword && part.Text == "Readable keyword");
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text.Contains("Nested", StringComparison.Ordinal)
            && scene.Parts[part.From].Id == keyword && scene.Parts[part.To].Id == "Worker");
    }

    [Fact]
    public void QuotedBranchNames_DoNotBecomeSectionsOfThePreviousFrame() {
        const string source = "zenuml\nif(ready){Api.read()}\n\"else\".read()\ntry{Store.load()}\n\"catch\".read()\n\"finally\".read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        var roots = new List<string>();
        foreach (ZenUmlDiagram diagram in document.Root.Children<ZenUmlDiagram>()) {
            foreach (ZenUmlStatement statement in diagram.Statements) {
                if (statement.Kind == ZenUmlStatementKind.Fragment) {
                    roots.Add(statement.Fragment.ToString());
                    int sections = 0;
                    foreach (ZenUmlSection section in statement.Sections)
                        sections++;
                    Assert.Equal(1, sections);
                }
                else {
                    roots.Add(statement.To.GetNameText());
                    Assert.Equal("\"" + statement.To.GetNameText() + "\".read()", document.Text(statement.Node.Span).ToString());
                }
            }
        }

        Assert.Equal(["Alt", "else", "Try", "catch", "finally"], roots);
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlQuotedKeywordAllocationTests {
    [Fact]
    public void WarmedQuotedKeywordParsingAndIdentityTraversal_AllocatesNoTokens() {
        const string source = "zenuml\n\"new\" as Factory\n\"if\" as Choice\nClient->\"new\": Read\nresult=\"if\".read(){\"new\"->Worker: Nested}\ntry{Api.read()}\n\"catch\".read()";
        using var context = new MermaidParserContext();
        int checksum = 0;
        void Parse() {
            MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
            if (document.HasErrors)
                throw new InvalidOperationException("Quoted keywords must remain identifiers.");
            foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
                if (participant.IsCanonical)
                    checksum += participant.NameSpan.Length;
            }

            foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
                checksum += statement.Node.Span.Length;
        }
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
        Assert.True(checksum > 0);
    }
}
