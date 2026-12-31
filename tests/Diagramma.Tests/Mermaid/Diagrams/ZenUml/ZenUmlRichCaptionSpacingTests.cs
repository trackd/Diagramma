using System.Numerics;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlRichCaptionSpacingTests {
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AuthoredSpacing_RemainsAuthoritativeForStyledCaptions(bool modern, bool actorMargin) {
        string source = (actorMargin ? "%%{init:{'zenuml':{'actorMargin':40}}}%%\n" : "")
            + "zenuml\nClient\nStore\nClient->Store: Read <b>current</b> account";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 600,
            NodeSpacing = actorMargin ? 50 : 35,
        }));
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        (Vector2 _, Vector2 fromMax) = scene.PartBounds(edge.From);
        (Vector2 toMin, Vector2 _) = scene.PartBounds(edge.To);
        if (actorMargin) // Mermaid 13's actorMargin is the least distance: a longer text parts the participants
            Assert.True(toMin.X - fromMax.X > 80);
        else
            Assert.Equal(35, toMin.X - fromMax.X, precision: 2);
        Assert.Equal("Read current account", edge.Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DecodedTags_RemainLiteralTextInsteadOfBecomingNewMarkup(bool modern) {
        const string source = "zenuml\nClient\nStore\nClient->Store: &lt;b&gt;literal&lt;/b&gt; &amp; verify";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 600,
        }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel label = Assert.Single(drawing.Labels, label => label.Value == "<b>literal</b> & verify");
        Assert.Equal(LabelDecoration.None, label.Decoration);
        PixelScene scene = drawing.Build(size.X, size.Y);
        Assert.Equal("<b>literal</b> & verify", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OtherTags_AreShownAsWrittenWithOneWarning(bool modern) {
        const string statement = "Client->Store: <span>Read</span> &amp; verify";
        const string source = "zenuml\nClient\nStore\n" + statement;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 600,
        }));
        // Mermaid 13 shows a tag it does not draw as written, and warns HTML_NOT_RENDERED once.
        Assert.Equal(DiagnosticCode.HtmlNotRendered, Assert.Single(document.Diagnostics.ToArray()).Code);
        Assert.Equal("<span>Read</span> & verify", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge).Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StyledMultilineCaption_PutsSequenceNumberByTheArrow(bool modern) {
        const string source = "%%{init:{'zenuml':{'showSequenceNumbers':true}}}%%\nzenuml\nClient\nStore\nClient->Store: First <b>line</b><br>Second <i>line</i>";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 600,
        }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel first = Assert.Single(drawing.Labels, label => label.Value.StartsWith("First", StringComparison.Ordinal));
        GeometryLabel second = Assert.Single(drawing.Labels, label => label.Value.StartsWith("Second", StringComparison.Ordinal));
        Assert.True(first.Y < second.Y);
        // Mermaid 13 sets the number left of the source lifeline, at the arrow: beside the caption's last line.
        Assert.Equal(second.Y, Assert.Single(drawing.Labels, label => label.Value == "1").Y, 1f);
        Assert.Contains(drawing.Labels, label => label.Y == first.Y && label.Value == "line" && (label.Decoration & LabelDecoration.Bold) != 0);
        Assert.Contains(drawing.Labels, label => label.Y == second.Y && label.Value == "line" && (label.Decoration & LabelDecoration.Italic) != 0);
        PixelScene scene = drawing.Build(size.X, size.Y);
        Assert.Equal("First line\nSecond line", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge).Text);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void StyledOrdinaryCaption_UsesMeasuredEndpointRoomAndPreservesSourceAndDecorations(bool modern, bool numbered) {
        string source = (numbered ? "%%{init:{'zenuml':{'showSequenceNumbers':true}}}%%\n" : "")
            + "zenuml\nClient\nStore\nClient->Store: Read <b>current</b> account";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 600,
        }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel[] caption = drawing.Labels.Where(label => label.Value.Contains("Read", StringComparison.Ordinal)
            || label.Value.Contains("current", StringComparison.Ordinal) || label.Value.Contains("account", StringComparison.Ordinal)).ToArray();
        Assert.NotEmpty(caption);
        Assert.Single(caption.Select(label => label.Y).Distinct());
        Assert.Contains(caption, label => label.Value == "current" && (label.Decoration & LabelDecoration.Bold) != 0);
        Assert.Contains(caption, label => label.Value.Contains("Read", StringComparison.Ordinal) && (label.Decoration & LabelDecoration.Bold) == 0);
        PixelScene scene = drawing.Build(size.X, size.Y);
        (ScenePart part, int index) edge = Assert.Single(scene.Parts.Select((part, index) => (part, index)), item => item.part.Kind == ScenePartKind.Edge);
        Assert.Equal("Read current account", edge.part.Text);
        Assert.Equal("Client->Store: Read <b>current</b> account", document.Text(edge.part.SourceSpan!.Value).ToString());
        GeometryLabel current = Assert.Single(caption, label => label.Value == "current");
        Assert.Equal(edge.index, scene.HitTest(new(current.Left + (current.Width / 2), current.Y), 0));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void StyledCreationCaption_UsesOneMeasuredLineWithoutFlatteningItsStyle(bool modern, bool numbered) {
        string source = (numbered ? "%%{init:{'zenuml':{'showSequenceNumbers':true}}}%%\n" : "")
            + "zenuml\nClient.run(){new Entry(a <b>large</b> id)}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 600,
        }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel prefix = Assert.Single(drawing.Labels, label => label.Value.StartsWith("«a", StringComparison.Ordinal));
        GeometryLabel suffix = Assert.Single(drawing.Labels, label => label.Value.EndsWith("id»", StringComparison.Ordinal));
        Assert.Equal(prefix.Y, suffix.Y);
        Assert.Contains(drawing.Labels, label => label.Y == prefix.Y && label.Value == "large" && (label.Decoration & LabelDecoration.Bold) != 0);
        PixelScene scene = drawing.Build(size.X, size.Y);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text == "«a large id»");
        Assert.Equal("new Entry(a <b>large</b> id)", document.Text(edge.SourceSpan!.Value).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, "\n")]
    [InlineData(true, "\n")]
    [InlineData(false, "\r\n")]
    [InlineData(true, "\r\n")]
    public void MultilineCreationCaption_ReservesItsLongestLogicalLineAndRetainsRawSource(bool modern, string newline) {
        string creation = "new \"Entry\"(" + newline + "first," + newline + "second" + newline + ")";
        string source = "zenuml\nClient.run(){" + creation + "}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 600,
        }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.Contains(drawing.Labels, label => label.Value == "«first,");
        PixelScene scene = drawing.Build(size.X, size.Y);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text.StartsWith('«'));
        Assert.Equal(creation, document.Text(edge.SourceSpan!.Value).ToString());
        Assert.Equal("«first," + newline + "second»", edge.Text);
    }
}
