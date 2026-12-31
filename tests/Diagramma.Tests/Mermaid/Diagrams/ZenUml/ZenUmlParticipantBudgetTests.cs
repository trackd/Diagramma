using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlParticipantBudgetTests {
    [Theory]
    [InlineData("\"\\R\\e\\a\\d\"", "Read", 4)]
    [InlineData("\"Read\"\"only\"", "Read\"only", 9)]
    [InlineData("Read", "Read", 4)]
    public void ParticipantBudget_CountsDecodedSourceEscapesAndRetainsRawLabelSpans(string literal, string expected, int limit) {
        string source = "zenuml\nApi as " + literal;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = limit });
        Assert.NotNull(scene);
        ScenePart part = Assert.Single(scene!.Parts, part => part.Kind == ScenePartKind.Node);
        Assert.Equal(expected, part.Text);
        int participants = 0;
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            participants++;
            Assert.Equal(expected, participant.GetLabelText());
            Assert.Equal(literal[0] == '"' ? literal[1..^1] : literal, document.Text(participant.LabelSpan).ToString());
            Assert.Equal(source.IndexOf(literal, StringComparison.Ordinal) + (literal[0] == '"' ? 1 : 0), participant.LabelSpan.Start);
        }
        Assert.Equal(1, participants);
        document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = limit - 1 }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, diagnostic.Code);
        Assert.Equal(literal[0] == '"' ? literal[1..^1] : literal, document.Text(diagnostic.Span).ToString());
        Assert.NotNull(MermaidDiagram.Arrange(context.ParseReused(source, ZenUmlParser.Instance), new PixelLayoutOptions { MaxLabelLength = limit }));
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlParticipantBudgetAllocationTests {
    [Theory]
    [InlineData("\"\\R\\e\\a\\d\"", 4)]
    [InlineData("\"Read\"\"only\"", 9)]
    [InlineData("Read", 4)]
    public void WarmedParticipantLabelLength_AllocatesNoDecodedString(string literal, int expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\nApi as " + literal, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        SourceSpan span = default;
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>())
            span = participant.LabelSpan;
        Assert.False(span.IsEmpty);
        int length = -1;
        Assert.Equal(0, Allocations.Measure(() => length = ZenUmlText.LabelLength(document, span), warmup: 256));
        Assert.Equal(expected, length);
    }
}
