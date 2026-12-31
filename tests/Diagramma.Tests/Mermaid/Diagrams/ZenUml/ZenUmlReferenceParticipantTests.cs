using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlReferenceParticipantTests {
    [Fact]
    public void MultilineList_PreservesQuotedNameSpansCanonicalTargetsAndFrameOwnership() {
        const string source = "zenuml\nref(\n\"Review\",\n\"A,B\",\n\"C)D\",\n)\nEnd.x()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int count = 0;
        foreach (ZenUmlReference reference in document.Descendants<ZenUmlReference>()) {
            string expected = count++ == 0 ? "A,B" : "C)D";
            Assert.Equal(expected, document.Text(reference.NameSpan).ToString());
            Assert.Equal(source.IndexOf(expected, StringComparison.Ordinal), reference.NameSpan.Start);
            Assert.Equal('"' + expected + '"', document.Text(reference.Node.Span).ToString());
            Assert.Equal(expected, reference.Participant.GetNameText());
            Assert.True(reference.Participant.IsCanonical);
            Assert.Equal(SyntaxKind.ZenUmlStatement, reference.Node.Parent.Kind);
            Assert.Equal("Review", new ZenUmlStatement(reference.Node.Parent).GetLabelText());
        }
        Assert.Equal(2, count);
        PixelScene? scene = OrNull.Arrange(document);
        Assert.NotNull(scene);
        ScenePart frame = Assert.Single(scene!.Parts, part => part.Kind == ScenePartKind.Group && part.Text == "Review");
        Assert.Equal("ref(\n\"Review\",\n\"A,B\",\n\"C)D\",\n)", document.Text(Assert.IsType<SourceSpan>(frame.SourceSpan)).ToString());
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlReferenceParticipantAllocationTests {
    [Theory]
    [InlineData("ref(\"Review\",A,\nB\n)\nEnd.x()", false)]
    [InlineData("ref(A,=) Review\nEnd.x()", true)]
    [InlineData("Api.run(){ref(A,=}\nEnd.x()", true)]
    [InlineData("ref(// comment\n) Review\nEnd.x()", true)]
    [InlineData("ref(A // comment\n) Review\nEnd.x()", true)]
    public void ReferenceListParsing_ReusesPooledRowsWithoutAllocating(string body, bool errors) {
        string source = "zenuml\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Equal(errors, document.HasErrors);
        Assert.Equal(0, Allocations.Measure(() => document = context.ParseReused(source, ZenUmlParser.Instance), warmup: 256));
        Assert.Equal(errors, document.HasErrors);
    }
}
