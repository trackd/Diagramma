using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

/// <summary>Where a written <c>\n</c> breaks a ZenUML label. The expectations are the text lines Mermaid 13.0.0 draws.</summary>
public sealed class ZenUmlWrittenBreakTests {
    [Theory]
    [InlineData("Api->Store: One\\nTwo", "One\nTwo")]
    [InlineData("Api->Store: One\\NTwo\\n", "One\nTwo")]
    [InlineData("Api->Store: <b>One</b>\\nTwo", "One\nTwo")]
    [InlineData("Api.run(One\\nTwo)", "run(One\nTwo)")]
    [InlineData("Api.run(One\\nTwo).next()", "run(One\nTwo).next()")]
    [InlineData("Api.run() { return One\\nTwo }", "One\nTwo")]
    [InlineData("Api.run() { return \"One\\nTwo\" }", "One\nTwo")]
    [InlineData("\"One\\nTwo\" = Api.run()", "One\nTwo")]
    [InlineData("Api as \"One\\nTwo\"", "One\nTwo")]
    [InlineData("Api as \"One\\\\nTwo\"", "One\nTwo")]
    [InlineData("ref(\"One\\nTwo\", Api)", "One\nTwo")]
    [InlineData("// One\\nTwo\nApi.run()", "One\nTwo")]
    public void WrittenBreak_StartsALine(string body, string expected) => Assert.Contains(expected, Texts(body));

    [Theory]
    [InlineData("One\\nTwo", "One")]
    [InlineData("One &amp; a\\nTwo", "One & a")]
    [InlineData("<b>One</b>\\nTwo", "One")]
    public void Title_DrawsEachLine(string title, string first) {
        List<string> texts = Texts("title " + title + "\nApi.run()");
        int at = texts.IndexOf(first);
        Assert.True(at >= 0);
        Assert.Equal("Two", texts[at + 1]);
    }

    [Theory]
    [InlineData("Api->Api: One\\nTwo", "One\\nTwo")]
    [InlineData("Api.run() { next(One\\nTwo) }", "next(One\\nTwo)")]
    [InlineData("new Api(One\\nTwo)", "«One\\nTwo»")]
    [InlineData("== One\\nTwo ==", "One\\nTwo")]
    [InlineData("if(One\\nTwo) { Api.run() }", "alt [if One\\nTwo]")]
    [InlineData("Api->Store: $$\\nu$$", "$$\\nu$$")]
    public void OtherLabels_ShowItAsWritten(string body, string expected) => Assert.Contains(expected, Texts(body));

    [Fact]
    public void Stereotype_BreaksAboveTheParticipantName() {
        static float Height(string source) {
            PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("zenuml\n" + source));
            (System.Numerics.Vector2 min, System.Numerics.Vector2 max) = scene.PartBounds(0);
            return max.Y - min.Y;
        }
        Assert.True(Height("<<One\\nTwo>> Api") > Height("<<One Two>> Api"));
    }

    private static List<string> Texts(string body) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? drawing, out _));
        var texts = new List<string>();
        foreach (GeometryLabel label in drawing.Labels)
            texts.Add(label.Value);
        foreach (ScenePart part in Assert.IsType<PixelScene>(OrNull.Arrange(document)).Parts)
            texts.Add(part.Text);
        return texts;
    }
}
