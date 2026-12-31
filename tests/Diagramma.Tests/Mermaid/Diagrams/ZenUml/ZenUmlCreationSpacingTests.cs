using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlCreationSpacingTests {
    [Fact]
    public void MonospaceCreation_UsesTheMeasuredHostFont() {
        using var context = new MermaidParserContext();
        var document = context.ParseReused("zenuml\nnew Entry(id)", ZenUmlParser.Instance);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = 600, Font = new LabelFont { Kind = LabelFontKind.Monospace } };
        Assert.True(ZenUmlPixelLayout.Arrange(document, options, null, out var drawing, out var size));
        Assert.Single(drawing.Labels, label => label.Value == "«id»");
        Assert.InRange(size.X, 1, 600);
    }

    [Theory]
    [InlineData("new Entry(id)", "«id»", 300)]
    [InlineData("new Entry(id)", "«id»", 600)]
    [InlineData("new \"A\\\\B\"()", "«create»", 600)]
    [InlineData("new \"🧭 Records 日\"(id)", "«id»", 600)]
    [InlineData("%%{init:{'zenuml':{'showSequenceNumbers':true}}}%%\nzenuml\nnew Entry(id)", "«id»", 600)]
    public void ShortCreationLabel_UsesAvailableEndpointRoomBeforeWrapping(string body, string expected, float width) {
        string source = body.StartsWith("%%", StringComparison.Ordinal) ? body : "zenuml\n" + body;
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = width }, null, out var drawing, out var size));
        var label = Assert.Single(drawing.Labels, label => label.Value == expected);
        Assert.InRange(size.X, 1, width);
        Assert.True(label.Left >= 0 && label.Left + label.Width <= size.X);
        var scene = drawing.Build(size.X, size.Y);
        var edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal(source[source.LastIndexOf("new ", StringComparison.Ordinal)..], document.Text(Assert.IsType<SourceSpan>(edge.SourceSpan)).ToString());
    }

    [Fact]
    public void ReverseCreation_ReservesRoomOutsideTheTargetHeader() {
        const string source = "zenuml\nEntry\nClient\nClient.run(){new Entry(id)}";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = 600 }, null, out var drawing, out var size));
        var label = Assert.Single(drawing.Labels, label => label.Value == "«id»");
        var scene = drawing.Build(size.X, size.Y);
        int target = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == "Entry");
        var (_, right) = scene.PartBounds(target);
        Assert.True(label.Left >= right.X);
        Assert.InRange(size.X, 1, 600);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AuthoredSpacing_PreservesTheRequestedCreationGap(bool sourceSetting) {
        string source = sourceSetting ? "%%{init:{'zenuml':{'actorMargin':10}}}%%\nzenuml\nnew Entry(id)" : "zenuml\nnew Entry(id)";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = 600, NodeSpacing = sourceSetting ? 50 : 10 };
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options));
        int caller = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Text == "External caller");
        int target = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == "Entry");
        var (left, right) = scene.PartBounds(caller);
        var (targetLeft, _) = scene.PartBounds(target);
        // Mermaid 13's actorMargin is the least distance: the caption «id» parts the two by 12 px more.
        Assert.Equal(sourceSetting ? 62 : 50, targetLeft.X - (left.X + right.X) / 2, precision: 1);
    }
}
