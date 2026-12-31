using System.Numerics;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlMinimumCaptionTests {
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void UnbreakableStyledWord_IsMeasuredAcrossItsRunBoundaries(bool modern, bool numbered) {
        string source = (numbered ? "%%{init:{'zenuml':{'showSequenceNumbers':true}}}%%\n" : "")
            + "zenuml\nA\nB\nC\nD\nE\nA->B: Fetch<b>CurrentAccount</b>Details";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 300,
            WrapWidth = 320,
        }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel[] fragments = drawing.Labels.Where(label => label.Value is "Fetch" or "CurrentAccount" or "Details").ToArray();
        Assert.Equal(3, fragments.Length);
        Assert.Single(fragments.Select(label => label.Y).Distinct());
        Assert.Contains(fragments, label => label.Value == "CurrentAccount" && (label.Decoration & LabelDecoration.Bold) != 0);
        PixelScene scene = drawing.Build(size.X, size.Y);
        Assert.Equal("FetchCurrentAccountDetails", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge).Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DecodedLiteralTagWord_StaysWholeAndKeepsItsOriginalSource(bool modern) {
        const string statement = "A->B: &lt;b&gt;CurrentAccountDetails&lt;/b&gt;";
        const string source = "zenuml\nA\nB\nC\nD\nE\n" + statement;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 300,
            WrapWidth = 320,
        }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel label = Assert.Single(drawing.Labels, label => label.Value == "<b>CurrentAccountDetails</b>");
        Assert.Equal(LabelDecoration.None, label.Decoration);
        PixelScene scene = drawing.Build(size.X, size.Y);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal(label.Value, edge.Text);
        Assert.Equal(statement, document.Text(edge.SourceSpan!.Value).ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnusedSoftHyphen_DoesNotReserveVisibleWidthOrChangeRenderedWords(bool modern) {
        const string prefix = "zenuml\nA\nB\nC\nD\nE\nA->B: <b>";
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 300 };
        using var plainContext = new MermaidParserContext();
        MermaidDocument plain = plainContext.ParseReused(prefix + "readaccount</b>", ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(plain, options, null, out PixelSceneBuilder? plainDrawing, out Vector2 plainSize));
        using var softContext = new MermaidParserContext();
        MermaidDocument soft = softContext.ParseReused(prefix + "read\u00adaccount</b>", ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(soft, options, null, out PixelSceneBuilder? softDrawing, out Vector2 softSize));
        Assert.Equal(plainSize, softSize);
        Assert.Equal(plainDrawing.Labels.ToArray(), softDrawing.Labels.ToArray());
        Assert.Contains(softDrawing.Labels, label => label.Value == "readaccount");
        PixelScene scene = softDrawing.Build(softSize.X, softSize.Y);
        Assert.Equal("read\u00adaccount", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge).Text);
    }

    [Theory]
    [InlineData(false, 16)]
    [InlineData(true, 16)]
    [InlineData(false, 24)]
    [InlineData(true, 24)]
    public void NarrowRichCreation_KeepsCompleteWordsWithoutShrinkingFonts(bool modern, float fontSize) {
        const string source = "zenuml\n\"<b>Client</b>\".run(){new \"<b>Entry</b>\"(an <b>Entry</b>id)\n\"<i>Storage</i>\".load()}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 300,
            Font = new LabelFont { Size = fontSize },
        }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel prefix = Assert.Single(drawing.Labels, label => label.Value.StartsWith('«'));
        GeometryLabel suffix = Assert.Single(drawing.Labels, label => label.Value.EndsWith("id»", StringComparison.Ordinal));
        Assert.True(prefix.Y <= suffix.Y);
        Assert.Contains(drawing.Labels, label => label.Y == suffix.Y && label.Value == "Entry" && (label.Decoration & LabelDecoration.Bold) != 0);
        ZenUmlFonts.AreWhole(drawing.Labels, modern, fontSize);
        PixelScene scene = drawing.Build(size.X, size.Y);
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text == "«an Entryid»");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DenseCreations_KeepTheFirstConstructorCaptionReadableWhenTheHostIsFull(bool modern) {
        string source = "%%{init:{'zenuml':{'showSequenceNumbers':true}}}%%\nzenuml\nClient.run(){"
            + string.Join('\n', Enumerable.Range(0, 14).Select(index => "new \"Record " + index + "\"(id)")) + "}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 600,
        }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.Equal(14, drawing.Labels.Count(label => label.Value.StartsWith('«')));
        ZenUmlFonts.AreWhole(drawing.Labels, modern);
        PixelScene scene = drawing.Build(size.X, size.Y);
        Assert.Equal(15, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        Assert.Equal(15, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void UnbreakableCaption_PrefersIntrinsicRoomWhileHonoringAnExplicitWrapCap(bool modern, bool capped) {
        const string caption = "FetchCurrentAccountDetails";
        const string source = "zenuml\nA\nB\nC\nD\nE\nA->B: " + caption;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 300,
            WrapWidth = capped ? 80 : 320,
        }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        if (capped)
            Assert.DoesNotContain(drawing.Labels, label => label.Value == caption);
        else
            Assert.Contains(drawing.Labels, label => label.Value == caption);
        ZenUmlFonts.AreWhole(drawing.Labels, modern);
        PixelScene scene = drawing.Build(size.X, size.Y);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal(caption, edge.Text);
        Assert.Equal("A->B: " + caption, document.Text(edge.SourceSpan!.Value).ToString());
    }
}
