using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlQuoteBoundaryTests {
    [Theory]
    [InlineData("\"A\"\"", false, "A\"\"")]
    [InlineData("\"A\"\"\"", true, "A\"")]
    [InlineData("\"A\"\"\"\"", false, "A\"\"\"\"")]
    [InlineData("\"A\\\"\"", true, "A\"")]
    [InlineData("\"A\"\"B\"", true, "A\"B")]
    public void QuoteCompletion_IsIndependentOfTrailingWhitespaceAndKeepsRawRecovery(string quoted, bool complete, string decoded) {
        using var parser = new MermaidParserContext();
        foreach (bool alias in new[] { false, true }) {
            foreach (string suffix in new[] { string.Empty, " ", "\t", " // note" }) {
                foreach (string ending in new[] { "\n", "\r\n", "\r" }) {
                    string source = "zenuml" + ending + (alias ? "Api as " : string.Empty) + quoted + suffix + ending + "End.read()";
                    MermaidDocument document = parser.ParseReused(source);
                    Assert.Equal(!complete, document.HasErrors);
                    int opening = source.IndexOf('"');
                    if (!complete) {
                        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
                        Assert.Equal(DiagnosticCode.UnterminatedString, error.Code);
                        Assert.Equal(new SourceSpan(opening, quoted.Length + suffix.Length), error.Span);
                        Assert.Null(OrNull.Arrange(document));
                    }
                    else {
                        Assert.Empty(document.Diagnostics.ToArray());
                    }

                    bool found = false;
                    foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
                        if (!participant.IsCanonical || (alias ? participant.LabelSpan.Start : participant.NameSpan.Start) != opening + 1)
                            continue;
                        found = true;
                        string expected = complete ? decoded : decoded + suffix;
                        Assert.Equal(expected, alias ? participant.GetLabelText() : participant.GetNameText());
                        SourceSpan span = alias ? participant.LabelSpan : participant.NameSpan;
                        Assert.Equal(complete, ZenUmlText.ShouldDecodeValue(document, span));
                        Assert.Equal(expected.Length, ZenUmlText.ValueLength(document, span));
                        Assert.Equal(quoted.AsSpan(1, quoted.Length - (complete ? 2 : 1)).ToString() + (complete ? string.Empty : suffix), document.Text(span).ToString());
                    }
                    Assert.True(found);
                    int recovered = 0;
                    foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
                        if (statement.Kind == ZenUmlStatementKind.Sync && statement.To.GetNameText() == "End" && statement.GetMethodText() == "read")
                            recovered++;
                    }

                    Assert.Equal(1, recovered);
                    if (complete)
                        Assert.IsType<PixelScene>(OrNull.Arrange(document));
                    Assert.Equal(0, Allocations.Measure(() => parser.ParseReused(source), warmup: 256));
                }
            }
        }
    }
}
