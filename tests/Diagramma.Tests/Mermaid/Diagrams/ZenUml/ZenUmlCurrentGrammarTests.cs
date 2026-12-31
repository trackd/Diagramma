using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

/// <summary>Forms Mermaid 13.0.0 reads differently from its pre-releases.</summary>
public sealed class ZenUmlCurrentGrammarTests {
    [Theory]
    [InlineData("value = Client->new Entry(id)")]
    [InlineData("Record value = Client->new Entry(id)")]
    [InlineData("value = await Client->new Entry(id)")]
    public void AssignedCreationFromASender_NamesTheInstance(string body) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\n" + body + "\n\"value:Entry\".done()", ZenUmlParser.Instance);
        Assert.Empty(document.Diagnostics.ToArray());
        var names = new List<string>();
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (participant.IsCanonical)
                names.Add(participant.GetNameText());
        }

        Assert.Equal(["Client", "value:Entry"], names);
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            Assert.Equal("value:Entry", statement.To.GetNameText());
            if (statement.Kind == ZenUmlStatementKind.Create)
                Assert.Equal("Client", statement.From.GetNameText());
        }
    }

    [Theory]
    [InlineData("title")]
    [InlineData("title  ")]
    [InlineData("title\nApi.read()")]
    public void BareTitle_IsEmptyAndNotAParticipant(string body) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("---\ntitle: Front\n---\nzenuml\n" + body, ZenUmlParser.Instance);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.True(document.TryGetTitle(out SourceSpan title));
        Assert.True(title.IsEmpty);
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>())
            Assert.Equal("Api", participant.GetNameText());
    }

    [Theory]
    [InlineData("\"Read result\"", "Read result")]
    [InlineData("\"a \\\"b\\\" \"\"c\"\"\"", "a \"b\" \"c\"")]
    [InlineData("\"\"", "")]
    [InlineData("\"a\" + \"b\"", "\"a\" + \"b\"")]
    [InlineData("value", "value")]
    public void ReturnOfOneQuotedString_IsShownWithoutQuotes(string value, string expected) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\nApi.read() { return " + value + " }", ZenUmlParser.Instance);
        Assert.Empty(document.Diagnostics.ToArray());
        int returns = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.Kind == ZenUmlStatementKind.Return) {
                returns++;
                Assert.Equal(expected, statement.GetLabelText());
            }
        }

        Assert.Equal(1, returns);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text == expected);
    }

    [Fact]
    public void WordRightAfterAQuotedCall_IsNotLost() {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\nApi.read()\n\"first call\"second", ZenUmlParser.Instance);
        Assert.Empty(document.Diagnostics.ToArray());
        var methods = new List<string>();
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
            methods.Add(statement.GetMethodText());
        Assert.Equal(["read", "first call", "second"], methods);
    }
}
