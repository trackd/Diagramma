using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlMessageSpacingTests {
    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 10)]
    [InlineData(false, 150)]
    [InlineData(true, 0)]
    [InlineData(true, 10)]
    [InlineData(true, 150)]
    public void AuthoredSpacing_RemainsTheRequestedGap(bool sourceSetting, int spacing) {
        string source = sourceSetting
            ? $"%%{{init:{{'zenuml':{{'actorMargin':{spacing}}}}}}}%%\nzenuml\nApi.readCurrentAccount(id)"
            : "zenuml\nApi.readCurrentAccount(id)";
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = 600, NodeSpacing = sourceSetting ? 50 : spacing }));
        int from = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Text == "External caller");
        int to = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == "Api");
        var (_, fromMax) = scene.PartBounds(from);
        var (toMin, _) = scene.PartBounds(to);
        if (sourceSetting && spacing < 100) // Mermaid 13's actorMargin is the least distance: a longer text parts the participants
            Assert.InRange(toMin.X - fromMax.X, 100, 130);
        else
            Assert.Equal(spacing, toMin.X - fromMax.X, precision: 2);
    }

    [Fact]
    public void MonospaceCaption_UsesHostFontMetrics() {
        const string expected = "readCurrentAccount(id)";
        using var context = new MermaidParserContext();
        var document = context.ParseReused("zenuml\nApi." + expected, ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal,
            Width = 600, WrapWidth = 400, Font = new LabelFont { Kind = LabelFontKind.Monospace, Size = 20 },
        }, null, out var drawing, out var size));
        var label = Assert.Single(drawing.Labels, label => label.Value == expected);
        Assert.Equal(expected.Length * 0.6f * label.FontSize, label.Width, precision: 2);
        Assert.Equal(ZenUmlFonts.Message(modern: false, 20), label.FontSize);
        Assert.InRange(size.X, 1, 600);
    }

    [Fact]
    public void NaturalWidth_ReservesAReadableSingleLineCaption() {
        using var context = new MermaidParserContext();
        var document = context.ParseReused("zenuml\nApi.readCurrentAccount(id)", ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out var drawing, out _));
        Assert.Contains(drawing.Labels, label => label.Value == "readCurrentAccount(id)");
    }

    [Theory]
    [InlineData("Api.readCurrentAccount(id)", "readCurrentAccount(id)")]
    [InlineData("Api.read(// argument context\nid)\nNext.x()", "read(// argument context")]
    [InlineData("Api\nClient\nClient->Api: Read current account", "Read current account")]
    [InlineData("%%{init:{'zenuml':{'showSequenceNumbers':true}}}%%\nzenuml\nApi.readCurrentAccount(id)", "readCurrentAccount(id)")]
    public void PlainCallCaptions_UseAvailableEndpointRoomBeforeWrapping(string body, string expectedLine) {
        string source = body.StartsWith("%%", StringComparison.Ordinal) ? body : "zenuml\n" + body;
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = 600 }, null, out var drawing, out var size));
        Assert.Contains(drawing.Labels, label => label.Value == expectedLine);
        Assert.InRange(size.X, 1, 600);
        var scene = drawing.Build(size.X, size.Y);
        foreach (var edge in scene.Parts.Where(part => part.Kind == ScenePartKind.Edge)) {
            SourceSpan provider = Assert.IsType<SourceSpan>(edge.SourceSpan);
            Assert.InRange(provider.Start, 0, source.Length);
            Assert.InRange(provider.End, provider.Start, source.Length);
        }
    }

    [Fact]
    public void MultilineCallCaption_PreservesAuthoredLineBreaksAndItsSource() {
        const string source = "zenuml\nApi.read(// argument context\nid)\nNext.x()";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = 600 }, null, out var drawing, out var size));
        var first = Assert.Single(drawing.Labels, label => label.Value == "read(// argument context");
        var second = Assert.Single(drawing.Labels, label => label.Value == "id)");
        Assert.True(first.Y < second.Y);
        var scene = drawing.Build(size.X, size.Y);
        var edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text.Contains("argument", StringComparison.Ordinal));
        Assert.Equal("Api.read(// argument context\nid)", document.Text(edge.SourceSpan!.Value).ToString());
    }
}
