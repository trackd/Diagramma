using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

public sealed class SequenceRichNoteTests {
    [Theory]
    [InlineData("<b>Bold</b>", "Bold", LabelDecoration.Bold)]
    [InlineData("<STRONG>Bold</STRONG>", "Bold", LabelDecoration.Bold)]
    [InlineData("<i>Italic</i>", "Italic", LabelDecoration.Italic)]
    [InlineData("<em>Italic</em>", "Italic", LabelDecoration.Italic)]
    [InlineData("<u>Under</u>", "Under", LabelDecoration.Underline)]
    [InlineData("<u title=\"a > b\">Under</u>", "Under", LabelDecoration.Underline)]
    [InlineData("<ins>Inserted</ins>", "Inserted", LabelDecoration.Underline)]
    [InlineData("<INS title='edit'>Inserted</INS>", "Inserted", LabelDecoration.Underline)]
    [InlineData("<s>Strike</s>", "Strike", LabelDecoration.Strikethrough)]
    [InlineData("<s title='a < b'>Strike</s>", "Strike", LabelDecoration.Strikethrough)]
    [InlineData("<strike>Strike</strike>", "Strike", LabelDecoration.Strikethrough)]
    [InlineData("<del>Strike</del>", "Strike", LabelDecoration.Strikethrough)]
    [InlineData("<b><i><u><s>All</s></u></i></b>", "All", LabelDecoration.Bold | LabelDecoration.Italic | LabelDecoration.Underline | LabelDecoration.Strikethrough)]
    [InlineData("<b class='foo'>Bold</b>", "Bold", LabelDecoration.Bold)]
    public void SupportedTags_StyleTheVisibleTextAndKeepRawSource(string markup, string visible, LabelDecoration decoration) {
        foreach (bool modern in new[] { false, true }) {
            using var context = new MermaidParserContext();
            string statement = "Note over A,B: " + markup;
            MermaidDocument document = context.ParseReused("sequenceDiagram\nparticipant A\nparticipant B\n" + statement);
            Assert.False(document.HasErrors);
            Assert.True(SequencePixelLayout.Arrange(document, Options(modern), null, out PixelSceneBuilder? drawing, out Vector2 size));
            PixelScene scene = drawing.Build(size.X, size.Y);
            ScenePart part = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note);
            Assert.Equal(visible, part.Text);
            Assert.Equal(statement, document.Text(part.SourceSpan!.Value).ToString());
            GeometryLabel label = Assert.Single(drawing.Labels, label => label.Value == visible);
            Assert.Equal(decoration, label.Decoration & decoration);
            int index = scene.Parts.ToList().IndexOf(part);
            (Vector2 min, Vector2 max) = scene.PartBounds(index);
            Assert.Equal(index, scene.HitTest((min + max) / 2, 0));
        }
    }

    [Theory]
    [InlineData("<code>Code</code>")]
    [InlineData("<span>Span</span>")]
    [InlineData("<brown>Unknown</brown>")]
    [InlineData("<script>Hidden</script>")]
    [InlineData("<style>Hidden</style>")]
    [InlineData("<b>*literal* _word_ `code`</b>")]
    public void UnsupportedTagsAndMarkdown_RemainLiteral(string markup) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("sequenceDiagram\nNote over A: " + markup));
        string expected = markup.StartsWith("<b>", StringComparison.Ordinal) ? "*literal* _word_ `code`" : markup;
        Assert.Equal(expected, Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note).Text);
        System.Xml.Linq.XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }

    [Theory]
    [InlineData("#60;b#62;Bold#60;/b#62;", "<b>Bold</b>")]
    [InlineData("&lt;b&gt;Bold&lt;/b&gt;", "<b>Bold</b>")]
    [InlineData("<b>First#60;br/#62;Second</b>", "First<br/>Second")]
    [InlineData("<b>Read &amp; write</b>", "Read & write")]
    public void Entities_AreDecodedAfterMarkupWithoutReinterpretingTags(string markup, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sequenceDiagram\nNote over A: " + markup);
        Assert.True(SequencePixelLayout.Arrange(document, Options(true), null, out PixelSceneBuilder? drawing, out Vector2 size));
        PixelScene scene = drawing.Build(size.X, size.Y);
        Assert.Equal(expected, Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note).Text);
        Assert.DoesNotContain(drawing.Labels, label => label.Value == "Bold" && label.Decoration.HasFlag(LabelDecoration.Bold));
    }

    [Theory]
    [InlineData(false, "left of A")]
    [InlineData(false, "right of A")]
    [InlineData(false, "over A")]
    [InlineData(false, "over A,B")]
    [InlineData(true, "left of A")]
    [InlineData(true, "right of A")]
    [InlineData(true, "over A")]
    [InlineData(true, "over A,B")]
    public void WrappedNotes_KeepStylesAfterColumnReflowAndNormalizeTabs(bool modern, string placement) {
        const string label = "<b>First\tSecond and several additional words describing the operation</b><br/><i>Last line</i>";
        string statement = "Note " + placement + ": " + label;
        string source = "%%{init:{'sequence':{'wrap':true}}}%%\nsequenceDiagram\nparticipant A\nparticipant B\n" + statement + "\nA->>B: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, Options(modern), null, out PixelSceneBuilder? drawing, out Vector2 size));
        PixelScene scene = drawing.Build(size.X, size.Y);
        ScenePart note = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note);
        Assert.Equal(statement, document.Text(note.SourceSpan!.Value).ToString());
        Assert.DoesNotContain('\t', note.Text);
        Assert.Contains("First Second", note.Text);
        Assert.Contains(drawing.Labels, label => label.Value.Contains("First", StringComparison.Ordinal) && label.Decoration.HasFlag(LabelDecoration.Bold));
        Assert.Contains(drawing.Labels, label => label.Value.Contains("Last", StringComparison.Ordinal) && label.Decoration.HasFlag(LabelDecoration.Italic));
        Assert.DoesNotContain(drawing.Labels, label => label.Value.Contains('<') || label.Value.Contains('\t'));
        using var normalizedContext = new MermaidParserContext();
        MermaidDocument normalizedDocument = normalizedContext.ParseReused(source.Replace('\t', ' '));
        Assert.True(SequencePixelLayout.Arrange(normalizedDocument, Options(modern), null, out PixelSceneBuilder? normalizedDrawing, out Vector2 normalizedSize));
        PixelScene normalized = normalizedDrawing.Build(normalizedSize.X, normalizedSize.Y);
        Assert.Equal(SvgEncoder.EncodeToString(normalized, new RasterOptions()), SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }

    [Theory]
    [InlineData("<b>First<br/>Second</b>")]
    [InlineData("<b>First\\nSecond</b>")]
    public void ExplicitBreaks_KeepEnclosingHtmlStyles(string markup) {
        Assert.True(RichLabel.TryReadSequence(markup.AsMemory(), out List<PixelTextLine>? lines, out string plain));
        Assert.Equal("First\nSecond", plain);
        Assert.Equal(2, lines.Count);
        Assert.All(lines, line => Assert.All(line.Runs, run => Assert.Equal(LabelDecoration.Bold, run.Decoration)));
    }

    [Fact]
    public void NestedStyles_ResetAtTheirClosingTagsAndKeepUnsupportedMarkupLiteral() {
        const string raw = "<b>Bold <i>Both</i> Bold</b> Plain <u>Under <s>Both</s></u> <code>Code</code>";
        Assert.True(RichLabel.TryReadSequence(raw.AsMemory(), out List<PixelTextLine>? lines, out string plain));
        Assert.Equal("Bold Both Bold Plain Under Both <code>Code</code>", plain);
        List<PixelTextRun> runs = Assert.Single(lines).Runs;
        Assert.Equal(new[] {
            LabelDecoration.Bold, LabelDecoration.Bold | LabelDecoration.Italic, LabelDecoration.Bold,
            LabelDecoration.None, LabelDecoration.Underline, LabelDecoration.Underline | LabelDecoration.Strikethrough,
            LabelDecoration.None
        }, runs.Select(run => run.Decoration));
        Assert.Equal(" <code>Code</code>", runs[^1].Text);
    }

    [Fact]
    public void InsertedText_ComposesWithUnderlineInEveryProfile() {
        const string raw = "<ins>Inserted <u>Both</u> Inserted</ins> Plain";
        Assert.True(RichLabel.TryReadSequence(raw.AsMemory(), out List<PixelTextLine>? lines, out string plain));
        Assert.Equal("Inserted Both Inserted Plain", plain);
        List<PixelTextRun> runs = Assert.Single(lines).Runs;
        Assert.Equal("Inserted Both Inserted", runs[0].Text);
        Assert.Equal(LabelDecoration.Underline, runs[0].Decoration);
        Assert.Equal(" Plain", runs[1].Text);
        Assert.Equal(LabelDecoration.None, runs[1].Decoration);

        // Mermaid 13 draws <ins> and <u> in every label, so a portable label underlines the same runs.
        Assert.True(RichLabel.TryRead(raw, false, out List<PixelTextLine>? portable, out string portablePlain));
        Assert.Equal(plain, portablePlain);
        Assert.Equal(runs.Select(run => (run.Text, run.Decoration)), Assert.Single(portable).Runs.Select(run => (run.Text, run.Decoration)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SourceFontWeight_ComposesWithInlineStylesAndRetainedScenesSurviveReuse(bool modern) {
        const string source = "%%{init:{'sequence':{'noteFontSize':24,'noteFontWeight':700}}}%%\nsequenceDiagram\nNote over A: <i>Read</i> account";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, Options(modern), null, out PixelSceneBuilder? drawing, out Vector2 size));
        PixelScene scene = drawing.Build(size.X, size.Y);
        Assert.Contains(drawing.Labels, label => label.Value == "Read" && label.Decoration.HasFlag(LabelDecoration.Bold | LabelDecoration.Italic) && label.FontSize == 24);
        Assert.Contains(drawing.Labels, label => label.Value.Contains("account", StringComparison.Ordinal) && label.Decoration.HasFlag(LabelDecoration.Bold) && !label.Decoration.HasFlag(LabelDecoration.Italic));
        string before = SvgEncoder.EncodeToString(scene, new RasterOptions());
        context.ParseReused("sequenceDiagram\nOther->>Next: Different");
        Assert.Equal(before, SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Equal("Read account", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note).Text);
    }

    private static PixelLayoutOptions Options(bool modern) => new() {
        DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
        Width = 300,
        WrapWidth = 160
    };
}
