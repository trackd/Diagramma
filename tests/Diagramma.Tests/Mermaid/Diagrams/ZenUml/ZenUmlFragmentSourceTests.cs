namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlFragmentSourceTests {
    public static TheoryData<string, string> Fragments => new() {
        { "if(Ready)", "alt [if Ready]" },
        { "loop Ready", "loop [Ready]" },
        { "opt Ready", "opt [if Ready]" },
        { "par Ready", "par [Ready]" },
        { "try", "try" },
        { "critical Ready", "critical [Ready]" },
        { "section Ready", "section [Ready]" },
        { "loop \"Read\\norders\"", "loop [Read\norders]" },
        { "loop \"Read <i>current</i> &amp; verify\"", "loop [Read current & verify]" },
        { "loop \"H<sub>2</sub>O\"", "loop [H2O]" },
    };

    [Theory]
    [MemberData(nameof(Fragments))]
    public void FragmentParts_ExposeTheCompleteVisibleCaptionAndOriginalStatement(string header, string expected) {
        string statement = header + " {Api.read()}";
        string source = "zenuml\n" + statement;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            foreach (int width in new[] { 300, 600, 1200 }) {
                PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme, Width = width }));
                ScenePart frame = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group && part.SourceSpan is { Start: >= 7 });
                Assert.Equal(expected, frame.Text);
                Assert.Equal(statement, document.Text(frame.SourceSpan!.Value).ToString());
                int index = scene.Parts.ToList().IndexOf(frame);
                (System.Numerics.Vector2 min, System.Numerics.Vector2 max) = scene.PartBounds(index);
                Assert.Equal(index, scene.HitTest(min + ((max - min) * 0.02f), 0));
            }
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NestedCaptions_KeepTheirOwnSourceAndSurviveContextReuse(bool modern) {
        const string inner = "loop \"Read <u>orders</u>\" {Api.read()}";
        const string outer = "if(Ready){" + inner + "}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\n" + outer);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 300
        }));
        ScenePart[] frames = scene.Parts.Where(part => part.Kind == ScenePartKind.Group && part.SourceSpan is { Start: >= 7 }).ToArray();
        Assert.Equal(new[] { "alt [if Ready]", "loop [Read orders]" }, frames.Select(part => part.Text));
        Assert.Equal(new[] { outer, inner }, frames.Select(part => document.Text(part.SourceSpan!.Value).ToString()));
        context.ParseReused("zenuml\nDifferent.run()");
        Assert.Equal(new[] { "alt [if Ready]", "loop [Read orders]" }, frames.Select(part => part.Text));
    }
}
