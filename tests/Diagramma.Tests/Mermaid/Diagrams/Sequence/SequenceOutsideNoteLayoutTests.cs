using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

public sealed class SequenceOutsideNoteLayoutTests {
    private const string Source = """
        sequenceDiagram
        participant client as Client
        participant api as API
        Note left of client: Before
        client->>api: Read
        Note right of api: After
        Note over api: Single
        Note over api,client: Pair
        Note over client,client: Same
        """;

    [Fact]
    public void OutsideNotes_InANarrowImplicitHostKeepFittedTextReadableWithoutShrinkingFonts() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300 };
        Assert.True(SequencePixelLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.True(SequencePixelLayout.Arrange(document, options with { Width = null }, null, out PixelSceneBuilder? natural, out _));
        Assert.Equal(natural.Labels.Select(label => (label.Value, label.FontSize)), drawing.Labels.Select(label => (label.Value, label.FontSize)));
        Assert.All(drawing.Labels, label => Assert.True(label.FontSize * MathF.Min(1, 300 / size.X) >= 8,
            "Implicit outside-note spacing must retain readable fitted text without changing its font."));
        PixelScene scene = drawing.Build(size.X, size.Y, theme: options.DefaultTheme);
        Assert.Equal(5, scene.Parts.Count(part => part.Kind == ScenePartKind.Note));
        int client = Part(scene, ScenePartKind.Node, "Client");
        int api = Part(scene, ScenePartKind.Node, "API");
        float clientX = Center(scene, client).X;
        float apiX = Center(scene, api).X;
        int before = Part(scene, ScenePartKind.Note, "Before");
        int after = Part(scene, ScenePartKind.Note, "After");
        Assert.True(scene.PartBounds(before).Max.X < clientX);
        Assert.True(scene.PartBounds(after).Min.X > apiX);
        foreach (string label in new[] { "Single", "Same", "Pair" }) {
            int note = Part(scene, ScenePartKind.Note, label);
            (Vector2 min, Vector2 max) = scene.PartBounds(note);
            float subjectX = label == "Single" ? apiX : clientX;
            Assert.InRange(subjectX, min.X, max.X);
            if (label == "Pair")
                Assert.InRange(apiX, min.X, max.X);
        }
        for (int index = 0; index < scene.Parts.Count; index++) {
            if (scene.Parts[index].Kind != ScenePartKind.Note)
                continue;
            Assert.StartsWith("Note ", document.Text(scene.Parts[index].SourceSpan!.Value).ToString(), StringComparison.Ordinal);
            Assert.Equal(index, scene.HitTest(Center(scene, index), 0));
        }
    }

    [Theory]
    [InlineData("actorMargin")]
    [InlineData("nodeSpacing")]
    [InlineData("diagramMargin")]
    [InlineData("classic")]
    public void AuthoredSpacingAndClassicAppearance_KeepTheirNaturalGeometry(string constraint) {
        string source = constraint == "actorMargin" ? "%%{init:{'sequence':{'actorMargin':50}}}%%\n" + Source : Source;
        var options = new PixelLayoutOptions {
            DefaultTheme = constraint == "classic" ? DiagramTheme.Classic : DiagramTheme.Default,
            NodeSpacing = constraint == "nodeSpacing" ? 75 : 50,
            Margin = constraint == "diagramMargin" ? 14 : 8,
        };
        AssertSame(source, options, options with { Width = 300 });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NaturalAndGenerousHosts_KeepExistingGeometry(bool notes) => AssertSame(notes ? Source : "sequenceDiagram\nA->>B: Read",
        new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default },
        new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 2000 });

    [Theory]
    [InlineData("20px", "monospace")]
    [InlineData("12px", "sans-serif")]
    public void OutsideNoteCompaction_PreservesTheCurrentSourceFontContext(string fontSize, string family) {
        string source = "%%{init:{'themeVariables':{'fontSize':'" + fontSize + "','fontFamily':'" + family + "'}}}%%\n" + Source;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        Assert.True(SequencePixelLayout.Arrange(document, ThemeReader.DiagramTypography(document, options), null, out PixelSceneBuilder? natural, out _));
        Assert.True(SequencePixelLayout.Arrange(document, ThemeReader.DiagramTypography(document, options with { Width = 300 }), null, out PixelSceneBuilder? narrow, out _));
        Assert.Equal(natural.Labels.Select(label => (label.Value, label.FontSize, label.FontFamily)), narrow.Labels.Select(label => (label.Value, label.FontSize, label.FontFamily)));
        Assert.False(document.HasErrors);
    }

    [Theory]
    [InlineData(300)]
    [InlineData(600)]
    public void OutsideNotes_KeepTheAuthoredWideActivationReserve(int width) {
        const string source = "%%{init:{'sequence':{'activationWidth':80}}}%%\nsequenceDiagram\nparticipant A\nparticipant B\nactivate A\nactivate A\nactivate B\nactivate B\nNote left of A: Before\nNote right of B: After\ndeactivate B\ndeactivate B\ndeactivate A\ndeactivate A";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width },
            null, out _, out _, out SequencePixelLayout? layout));
        SequencePixelLayout.Item[] notes = layout.Items.Where(item => item.Kind == SequencePixelLayout.ItemKind.Note).ToArray();
        Assert.True(notes[0].Max.X <= layout.Columns[0].X - 40 - 10 + 0.01f);
        Assert.True(notes[1].Min.X >= layout.Columns[1].X + 80 + 10);
    }

    [Fact]
    public void MarkupOutsideNote_UsesItsDecodedTextAndRetainsAuthoredMarkupSpans() {
        string source = Source.Replace("Before", "<b>Before</b>", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300 };
        Assert.True(SequencePixelLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.True(SequencePixelLayout.Arrange(document, options with { Width = null }, null, out PixelSceneBuilder? natural, out _));
        GeometryLabel label = Assert.Single(drawing.Labels, label => label.Value == "Before");
        Assert.Equal(Assert.Single(natural.Labels, label => label.Value == "Before").Decoration, label.Decoration);
        Assert.True(label.FontSize * MathF.Min(1, 300 / size.X) >= 8);
        PixelScene scene = drawing.Build(size.X, size.Y, theme: options.DefaultTheme);
        ScenePart note = scene.Parts[Part(scene, ScenePartKind.Note, "Before")];
        Assert.Equal("Note left of client: <b>Before</b>", document.Text(note.SourceSpan!.Value).ToString());
    }

    private static void AssertSame(string source, PixelLayoutOptions first, PixelLayoutOptions second) {
        PixelScene natural = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, first));
        PixelScene constrained = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, second));
        Assert.Equal(SvgEncoder.EncodeToString(natural, new RasterOptions()), SvgEncoder.EncodeToString(constrained, new RasterOptions()));
    }

    private static int Part(PixelScene scene, ScenePartKind kind, string text) =>
        Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Kind == kind && scene.Parts[index].Text == text);

    private static Vector2 Center(PixelScene scene, int index) {
        (Vector2 min, Vector2 max) = scene.PartBounds(index);
        return (min + max) / 2;
    }
}
