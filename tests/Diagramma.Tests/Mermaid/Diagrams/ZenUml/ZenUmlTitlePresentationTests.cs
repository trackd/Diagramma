using System.Numerics;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlTitlePresentationTests {
    // 13.0.0 sets the title 5 px in from the frame's left on y 16.75, in a 33 px tab, and the participants at y 62.
    [Theory]
    [InlineData("Order", 1)]
    [InlineData("A title that is a good deal wider than the one participant below it", 1)]
    [InlineData("One<br/>Two<br/>Three", 3)]
    public void Title_StandsInATabAtTheTopLeftOfTheFrame(string title, int lines) {
        using var context = new MermaidParserContext();
        Assert.True(ZenUmlPixelLayout.Arrange(context.ParseReused("zenuml\ntitle " + title + "\nA->B: x"), Options(true) with { Width = null }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel[] rows = [.. drawing.Labels.Where(static label => label.Value is not ("A" or "B" or "x" or "1"))];
        Assert.Equal(lines, rows.Length);
        Assert.Equal(5, rows.Min(static row => row.Left), 2);
        PixelScene scene = drawing.Build(size.X, size.Y);
        float header = scene.PartBounds(Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == "A")).Min.Y;
        if (lines == 1)
            Assert.Equal((16.75f, 62), (rows[0].Y, header));
        Assert.True(rows[^1].Y + (rows[^1].LineHeight / 2) < header - 28);
        Assert.True(rows.Max(static row => row.Left + row.Width) + 13 <= size.X);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void BodyTitles_StyleInlineTextAndKeepTheOriginalTitleSpan(bool modern, bool titleOnly) {
        const string raw = "Read <i>current</i> <b>account</b>";
        string source = "zenuml\ntitle " + raw + (titleOnly ? "" : "\nClient->Api: Read");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(ZenUmlPixelLayout.Arrange(document, Options(modern), null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel italic = Assert.Single(drawing.Labels, label => label.Value == "current");
        Assert.True(italic.Decoration.HasFlag(LabelDecoration.Italic));
        Assert.Contains(drawing.Labels, label => label.Value == "account" && label.Decoration.HasFlag(LabelDecoration.Bold));
        Assert.DoesNotContain(drawing.Labels, label => label.Value.Contains('<'));
        Assert.True(document.TryGetTitle(out SourceSpan span));
        Assert.Equal(raw, document.Text(span).ToString());
        Assert.All(drawing.Labels, label => {
            Assert.InRange(label.Left, -0.01f, size.X);
            Assert.InRange(label.Left + label.Width, 0, size.X + 0.01f);
        });
        System.Xml.Linq.XDocument.Parse(SvgEncoder.EncodeToString(drawing.Build(size.X, size.Y), new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("Read &amp; write #60;value#62;", "Read & write <value>")]
    [InlineData("#60;b#62;literal#60;/b#62;", "<b>literal</b>")]
    [InlineData("&lt;i&gt;literal&lt;/i&gt;", "<i>literal</i>")]
    [InlineData("First&#9;Second", "First Second")]
    public void BodyTitleEntities_AreDecodedOnceAfterMarkup(string raw, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\ntitle " + raw);
        Assert.True(ZenUmlPixelLayout.Arrange(document, Options(false), null, out PixelSceneBuilder? drawing, out _));
        Assert.Equal(expected, string.Concat(drawing.Labels.Select(label => label.Value)));
        Assert.All(drawing.Labels, label => Assert.False(label.Decoration.HasFlag(LabelDecoration.Italic)));
        Assert.True(document.TryGetTitle(out SourceSpan span));
        Assert.Equal(raw, document.Text(span).ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitTitleBreaks_KeepInlineStylesAndMeasuredRows(bool modern) {
        const string raw = "<i>First<br/>Second</i>";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\ntitle " + raw + "\nApi.read()");
        Assert.True(ZenUmlPixelLayout.Arrange(document, Options(modern), null, out PixelSceneBuilder? drawing, out _));
        GeometryLabel first = Assert.Single(drawing.Labels, label => label.Value == "First");
        GeometryLabel second = Assert.Single(drawing.Labels, label => label.Value == "Second");
        Assert.True(second.Y > first.Y);
        Assert.Equal(first.LineHeight, second.Y - first.Y, 4);
        Assert.True(first.Decoration.HasFlag(LabelDecoration.Italic));
        Assert.Equal(first.Decoration, second.Decoration);
    }

    [Theory]
    [InlineData("<b>Read</b>", 4)]
    [InlineData("R&amp;D", 3)]
    [InlineData("#60;b#62;", 3)]
    [InlineData("One<br/>Two", 7)]
    public void BodyTitleBudgets_CountVisibleTextAndRetainTheRawDiagnostic(string raw, int limit) {
        string source = "zenuml\ntitle " + raw;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.Arrange(document, Options(false) with { MaxLabelLength = limit }));
        document = context.ParseReused(source);
        Assert.Null(OrNull.Arrange(document, Options(false) with { MaxLabelLength = limit - 1 }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, diagnostic.Code);
        Assert.Equal(raw, document.Text(diagnostic.Span).ToString());
    }

    [Fact]
    public void OtherTitleTags_AreShownAsWrittenWithOneWarning() {
        // Mermaid 13 shows a tag it does not draw as written, and warns about it once (HTML_NOT_RENDERED).
        const string raw = "Read <span>account</span>";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\ntitle " + raw);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.Equal(DiagnosticCode.HtmlNotRendered, Assert.Single(document.Diagnostics.ToArray()).Code);
        Assert.Contains("Read &lt;span&gt;account&lt;/span&gt;", SvgEncoder.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
    }

    [Fact]
    public void FrontMatterDecodedTags_RemainLiteralAndBodyTitleStillWins() {
        const string preamble = "---\ntitle: '#60;i#62;literal#60;/i#62;'\n---\n";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(preamble + "zenuml\nApi"));
        Assert.Contains("&lt;i&gt;literal&lt;/i&gt;", SvgEncoder.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(preamble + "zenuml\ntitle Read <i>current</i>\nApi");
        Assert.True(ZenUmlPixelLayout.Arrange(document, Options(true), "<i>literal</i>", out PixelSceneBuilder? drawing, out _));
        Assert.DoesNotContain(drawing.Labels, label => label.Value.Contains("literal", StringComparison.Ordinal));
        Assert.Contains(drawing.Labels, label => label.Value == "current" && label.Decoration.HasFlag(LabelDecoration.Italic));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RichTitles_UseSourceFontContextAndRespectThemeOptOut(bool useSourceTheme) {
        const string source = "%%{init:{\"themeVariables\":{\"fontSize\":24,\"fontFamily\":\"monospace\"}}}%%\nzenuml\ntitle Read <i>current</i> account";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelLayoutOptions options = Options(true) with { Font = new LabelFont { Size = 18 }, Theme = useSourceTheme ? null : DiagramTheme.Default };
        Assert.True(ZenUmlPixelLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out _));
        Assert.All(drawing.Labels, label => {
            Assert.Equal(useSourceTheme ? 24 : ZenUmlFonts.Name(modern: true, 18), label.FontSize);
            Assert.Equal(useSourceTheme ? LabelFont.MonospaceFamily : LabelFont.SansFamily, label.FontFamily);
        });
        Assert.Contains(drawing.Labels, label => label.Value == "current" && label.Decoration.HasFlag(LabelDecoration.Italic));
    }

    [Fact]
    public void UnstyledTitleBreaks_UseOrdinaryMeasuredRowsWithoutRetainingMarkup() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\ntitle First<br/>Second");
        Assert.True(ZenUmlPixelLayout.Arrange(document, Options(false), null, out PixelSceneBuilder? drawing, out _));
        Assert.Equal(2, drawing.Labels.Count);
        Assert.Equal("First", drawing.Labels[0].Value);
        Assert.Equal("Second", drawing.Labels[1].Value);
        Assert.Equal(drawing.Labels[0].LineHeight, drawing.Labels[1].Y - drawing.Labels[0].Y, 4);
        Assert.All(drawing.Labels, label => Assert.Equal(LabelDecoration.None, label.Decoration));
    }

    [Theory]
    [InlineData("#1;")]
    [InlineData("&#x1;")]
    public void DecodedControlTitles_AreDroppedAsMermaidDrawsThem(string raw) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\ntitle T" + raw);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.InvalidLabelText);
    }

    private static PixelLayoutOptions Options(bool modern) => new() {
        DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
        Width = 300
    };

    /// <summary>A directive's line leaves the next line a line of its own: a title there is a title, and a comment above the directive goes to the next statement.</summary>
    [Fact]
    public void DirectiveLine_LeavesTheTitleAndTheComment() {
        PixelScene scene = MermaidDiagram.Arrange("zenuml\n%%{init: {\"theme\": \"forest\"}}%%\ntitle Web\n// before\n%%{init: {\"theme\": \"forest\"}}%%\nA.x()\n");
        Assert.DoesNotContain(scene.Parts, static part => part.Id is "title" or "Web");
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains(">Web<", svg, StringComparison.Ordinal);
        Assert.Contains(">before<", svg, StringComparison.Ordinal);
    }
}
