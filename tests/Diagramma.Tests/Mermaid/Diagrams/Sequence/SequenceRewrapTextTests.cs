using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

public sealed class SequenceRewrapTextTests {
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public void Wrapping_PreservesNormalizedTabsAndOriginalSource(bool modern, bool note, bool longText) {
        string text = "First\tSecond" + (longText ? " with several additional words explaining this operation and its result" : string.Empty);
        string statement = (note ? "Note over A,B: " : "A->>B: ") + text;
        string source = "%%{init:{'sequence':{'wrap':true}}}%%\nsequenceDiagram\nparticipant A\nparticipant B\n" + statement;
        using var context = new MermaidParserContext();
        using var normalizedContext = new MermaidParserContext();
        var document = context.Parse(source);
        var normalized = normalizedContext.Parse(source.Replace('\t', ' '));
        Assert.False(document.HasErrors);
        Assert.False(normalized.HasErrors);
        var options = new PixelLayoutOptions { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic, AvailableWidth = 600 };
        var actual = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options));
        var expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(normalized, options));
        var renderer = new ImageRenderer();
        Assert.Equal(renderer.RenderSvg(expected), renderer.RenderSvg(actual));
        var part = Assert.Single(actual.Parts, part => part.Kind == (note ? ScenePartKind.Note : ScenePartKind.Edge));
        Assert.Equal(statement, document.Text(part.SourceSpan!.Value).ToString());
        Assert.Contains('\t', document.Text(part.SourceSpan.Value).ToString());
        Assert.DoesNotContain('\t', part.Text);
    }
}
