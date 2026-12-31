namespace Diagramma.Tests.Mermaid;

/// <summary>A parsed document is drawn or refused as its text is: with the same exception, and with <c>TryArrange</c> for none.</summary>
public sealed class ArrangeDocumentTests {
    public static TheoryData<string> Refused => [
        "flowchart LR\nA[Start --> B", "flowchart LR\nA --> B --> C --> D", "", "nonsense", "sequenceDiagram\nA->>", "pie\n\"a\" : -1",
        "---\nconfig:\n  layout: nobody\n  themeVariables:\n    background: nonsense\n---\nflowchart LR\nA --> B --> C --> D",
    ];

    [Theory]
    [MemberData(nameof(Refused))]
    public void ADocument_IsRefusedWithTheMistakeOfItsText(string source) {
        var layout = new PixelLayoutOptions { MaxNodes = 3 };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Same(Assert.Throws<MermaidException>(() => MermaidDiagram.Arrange(source, layout)), Assert.Throws<MermaidException>(() => MermaidDiagram.Arrange(document, layout)));
        Assert.False(MermaidDiagram.TryArrange(document, out PixelScene? scene, layout));
        Assert.Null(scene);
        Assert.True(document.HasErrors);
    }

    [Theory]
    [InlineData("flowchart LR\nA[Start --> B")]
    [InlineData("nonsense")]
    [InlineData("sequenceDiagram\nA->>")]
    public void ADocument_IsRefusedAsTextToo(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Same(Assert.Throws<MermaidException>(() => MermaidDiagram.ArrangeText(source)), Assert.Throws<MermaidException>(() => MermaidDiagram.ArrangeText(document)));
        Assert.False(MermaidDiagram.TryArrangeText(document, out TextScene? scene));
        Assert.Null(scene);
    }

    [Fact]
    public void ADocumentThatCanBeDrawn_IsDrawnAsItsText() {
        const string source = "flowchart LR\nA --> B --> C --> D";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        // A refusal leaves nothing behind for the next drawing.
        Assert.Equal("LIMIT", Assert.Throws<MermaidException>(() => MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxNodes = 3 })).Code);
        Assert.True(document.HasErrors);
        var renderer = new ImageRenderer();
        Assert.Equal(MermaidDiagram.ToSvg(source), renderer.RenderSvg(MermaidDiagram.Arrange(document)));
        Assert.False(document.HasErrors);
        Assert.True(MermaidDiagram.TryArrange(document, out PixelScene? scene));
        Assert.Equal(MermaidDiagram.ToSvg(source), renderer.RenderSvg(scene));
        Assert.Equal(MermaidDiagram.ToText(source), MermaidDiagram.ArrangeText(document).ToText());
        Assert.True(MermaidDiagram.TryArrangeText(document, out TextScene? text));
        Assert.Equal(MermaidDiagram.ToText(source), text.ToText());
    }

    [Fact]
    public void ADocumentDrawnOnSeveralThreads_TellsEachItsOwnMistake() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\nA --> B --> C --> D");
        Parallel.For(0, 400, turn => {
            int most = 1 + (turn % 3);
            MermaidException refusal = Assert.Throws<MermaidException>(() => MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxNodes = most }));
            Assert.Contains($"At most {most} node", refusal.ShortMessage, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void NoDocument_IsAnArgumentException() {
        MermaidDocument none = null!;
        Assert.Throws<ArgumentNullException>("document", () => MermaidDiagram.Arrange(none));
        Assert.Throws<ArgumentNullException>("document", () => MermaidDiagram.ArrangeText(none));
        Assert.Throws<ArgumentNullException>("document", () => MermaidDiagram.TryArrange(none, out _));
        Assert.Throws<ArgumentNullException>("document", () => MermaidDiagram.TryArrangeText(none, out _));
    }

    private static void Same(MermaidException expected, MermaidException actual) {
        Assert.Equal((expected.Code, expected.Message, expected.ShortMessage, expected.Line, expected.Column), (actual.Code, actual.Message, actual.ShortMessage, actual.Line, actual.Column));
        Assert.Equal(expected.Diagnostics.ToArray(), actual.Diagnostics.ToArray());
    }
}
