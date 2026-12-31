using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlReferenceTitleTests {
    [Fact]
    public void Text_DrawsAReferenceWithNoParticipants() {
        // fixtures/ZenUml/reference-title-first.json#ref-only-title: Mermaid 13's text draws the frame alone; the text crashed.
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\nref(\"Review\")", ZenUmlParser.Instance);
        string text = Assert.IsType<TextScene>(OrNull.ArrangeText(document)).ToText(CellCharset.Unicode);
        Assert.Contains("Review", text, StringComparison.Ordinal);
        Assert.Contains("ref", text, StringComparison.Ordinal);
    }

    [Fact]
    public void FirstArgument_IsTheTitleAndRetainsItsOriginalSpan() {
        const string source = "zenuml\nref(\"Read\\norders\", \"A,B\", Store)\nEnd.read()";
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int frames = 0, references = 0, participants = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.Kind != ZenUmlStatementKind.Reference)
                continue;
            frames++;
            Assert.Equal("Read\norders", statement.GetLabelText());
            Assert.Equal(new SourceSpan(source.IndexOf("Read", StringComparison.Ordinal), 12), statement.LabelSpan);
            Assert.Equal("ref(\"Read\\norders\", \"A,B\", Store)", statement.Node.Text.ToString());
        }
        foreach (ZenUmlReference reference in document.Descendants<ZenUmlReference>()) {
            string expected = references++ == 0 ? "A,B" : "Store";
            Assert.Equal(expected, document.Text(reference.NameSpan).ToString());
            Assert.Equal(source.IndexOf(expected, StringComparison.Ordinal), reference.NameSpan.Start);
            Assert.Equal(expected, reference.Participant.GetNameText());
        }
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (participant.IsCanonical) {
                participants++;
                Assert.DoesNotContain("Read", participant.GetNameText(), StringComparison.Ordinal);
            }
        }

        Assert.Equal(1, frames);
        Assert.Equal(2, references);
        Assert.Equal(3, participants);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.True(document.SourceText.SequenceEqual(source));
    }

    [Theory]
    [InlineData("ref(\"Review\")", false)]
    [InlineData("ref(\"\", Api)", false)]
    [InlineData("ref()", true)]
    [InlineData("ref([rocket] Review, Api)", true)]
    [InlineData("ref(\"Review\", [rocket] Api)", true)]
    public void TitleGrammar_RetainsTheFollowingCall(string body, bool errors) {
        using var parser = new MermaidParserContext();
        string source = "zenuml\n" + body + "\r\nEnd.read()";
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.Equal(errors, document.HasErrors);
        int calls = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.Kind == ZenUmlStatementKind.Sync && statement.To.GetNameText() == "End")
                calls++;
        }

        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData("End.read()")]
    [InlineData("\"End\".read()")]
    [InlineData("End /* gap */ .read()")]
    public void SameLineCall_IsNotConsumedAsATrailingCaption(string call) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\nref(\"Review\", Api) " + call, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int calls = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.Kind == ZenUmlStatementKind.Reference)
                Assert.Equal("Review", statement.GetLabelText());
            else if (statement.To.GetNameText() == "End")
                calls++;
        }
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData("ref(\"Review\", Api, Api)")]
    [InlineData("Owner.read(){ref(\"Review\", Owner, Store)}\nEnd.read()")]
    [InlineData("ref(\"Read\\norders\", \"A,B\", Store) End.read()")]
    public void TitleFirstParsing_ReusesPooledStorage(string body) {
        string source = "zenuml\n" + body;
        using var parser = new MermaidParserContext();
        void Parse() {
            if (parser.ParseReused(source, ZenUmlParser.Instance).HasErrors)
                throw new InvalidOperationException("Reference parsing failed.");
        }
        Parse();
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
    }
}
