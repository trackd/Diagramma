using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlWrapperNoteTests {
    [Theory]
    [InlineData("@startuml")]
    [InlineData("@enduml")]
    [InlineData("@startzenuml")]
    [InlineData("@endzenuml")]
    [InlineData("@STARTUML")]
    [InlineData("@EndZenUml")]
    [InlineData(";@startuml @endzenuml")]
    [InlineData("/* hidden */@startuml")]
    public void AdjacentWrapperNote_PreservesItsTextSourceAndInteractionSubject(string wrapper) {
        string raw = "// Before\n" + wrapper + "// After";
        string source = "zenuml\n" + raw + "\nApi.x()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int calls = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            calls++;
            Assert.Equal("Before\nAfter", statement.GetCommentText());
            Assert.Equal(raw, document.Text(statement.CommentSpan).ToString());
        }
        Assert.Equal(1, calls);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        ScenePart note = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note);
        Assert.Equal("Before\nAfter", note.Text);
        Assert.Equal(raw, document.Text(note.SourceSpan!.Value).ToString());
        Assert.Equal("External caller", scene.Parts[note.From].Text);
    }

    [Fact]
    public void WrapperNoteBudget_IncludesTheAdjacentNoteLine() {
        const string source = "zenuml\n// Before\n@startuml// After\nApi.x()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 12 }));
        document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 11 }));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, error.Code);
        Assert.Equal("// Before\n@startuml// After", document.Text(error.Span).ToString());
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlWrapperNoteAllocationTests {
    [Fact]
    public void AdjacentWrapperNote_CountsWithoutAllocatingAndOwnsOnlyItsJoinedText() {
        const string source = "zenuml\n// Before\n@startuml// After\nApi.x()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        SourceSpan span = default;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
            span = statement.CommentSpan;
        int length = -1;
        Assert.Equal(0, Allocations.Measure(() => length = ZenUmlText.CommentLength(document.Text(span)), warmup: 256));
        Assert.Equal(12, length);
        string value = string.Empty;
        long baseline = Allocations.Measure(() => value = new string('x', length), warmup: 256);
        Assert.Equal(baseline, Allocations.Measure(() => value = ZenUmlText.Comment(document.Text(span)), warmup: 256));
        Assert.Equal("Before\nAfter", value);
        Assert.Equal(0, Allocations.Measure(() => document = context.ParseReused(source, ZenUmlParser.Instance), warmup: 256));
    }
}
