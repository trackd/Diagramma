using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlNameExtentTests {
    [Theory]
    [InlineData("A->\"\\B", "\\B", "\"\\B")]
    [InlineData("@return \"\\A", "\\A", "\"\\A")]
    [InlineData("new \"\\Entry", "\\Entry", "\"\\Entry")]
    [InlineData("\"\\Decl", "\\Decl", "\"\\Decl")]
    [InlineData("A->\"\\B\"", "\\B", "\"\\B\"")]
    public void QuotedOccurrence_PreservesTheCompleteOriginalToken(string body, string raw, string token) {
        string source = "zenuml\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        int matches = 0;
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (participant.Name.SequenceEqual(raw)) {
                matches++;
                Assert.Equal(token, document.Text(participant.Node.Span).ToString());
                Assert.Equal(new SourceSpan(source.IndexOf(token, StringComparison.Ordinal), token.Length), participant.Node.Span);
                Assert.Equal(new SourceSpan(source.IndexOf(token, StringComparison.Ordinal) + 1, raw.Length), participant.NameSpan);
            }
        }

        Assert.Equal(1, matches);
        foreach (ZenUmlReference reference in document.Descendants<ZenUmlReference>())
            Assert.Equal(token, document.Text(reference.Node.Span).ToString());
    }
}
