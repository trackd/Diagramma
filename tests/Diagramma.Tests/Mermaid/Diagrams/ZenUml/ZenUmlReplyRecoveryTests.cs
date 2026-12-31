using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlReplyRecoveryTests {
    [Theory]
    [InlineData("@return A", "", 9)]
    [InlineData("@reply A\nEnd.x()", "\n", 8)]
    [InlineData("@return A.read()\nEnd.x()", ".", 9)]
    [InlineData("@return A = B.read()\nEnd.x()", "=", 10)]
    [InlineData("Api.run(){@return B} End.x()", "}", 19)]
    public void MissingArrow_PreservesSenderAndLocatesTheUnexpectedToken(string body, string unexpected, int offset) {
        string source = "zenuml\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidMessage, diagnostic.Code);
        Assert.Equal(new SourceSpan(7 + offset, unexpected.Length), diagnostic.Span);
        Assert.Equal(unexpected, document.Text(diagnostic.Span).ToString());
        SyntaxDescendants<ZenUmlParticipant> participants = document.Descendants<ZenUmlParticipant>();
        int senders = 0;
        foreach (ZenUmlParticipant participant in participants) {
            if (participant.GetNameText() == (body.StartsWith("Api", StringComparison.Ordinal) ? "B" : "A")) {
                Assert.False(participant.IsExplicit);
                senders++;
            }
        }

        Assert.Equal(1, senders);
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
            Assert.NotEqual(ZenUmlStatementKind.Return, statement.Kind);
    }
}
