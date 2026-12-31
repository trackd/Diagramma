using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

[Collection(SerialImaging.Name)]
public sealed class StateMarkdownTests {
    /// <summary>Mermaid's default reads every label as markdown.</summary>
    private const string Off = "%%{init: {\"state\": {\"markdownAlwaysOn\": false}}}%%\n";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitQuotedMarkdown_PaintsStyledRunsAndPreservesRawSpans(bool modern) {
        const string source = "stateDiagram-v2\nstate \"`**Bold** and *soft*`\" as A\nA --> B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        (PixelGraph Graph, PixelSceneBuilder Builder, PixelScene Scene) actual = Render(document, Options(modern));
        Assert.Contains(actual.Builder.Labels, label => label.Value == "Bold" && label.Decoration.HasFlag(LabelDecoration.Bold));
        Assert.Contains(actual.Builder.Labels, label => label.Value == "soft" && label.Decoration.HasFlag(LabelDecoration.Italic));
        Assert.Equal("Bold and soft", string.Concat(actual.Builder.Labels.Where(label => label.Value != "B").Select(label => label.Value)));
        var sourceLabels = new List<string>();
        foreach (StateNode state in document.Descendants<StateNode>()) {
            if (state.Id is "A")
                sourceLabels.Add(state.Label.ToString());
        }

        Assert.Equal("`**Bold** and *soft*`", Assert.Single(sourceLabels));
        Assert.Equal(source, document.SourceText);
        string svg = SvgEncoder.EncodeToString(actual.Scene, new RasterOptions());
        Assert.Contains("font-weight=\"bold\"", svg);
        Assert.Contains("font-style=\"italic\"", svg);
        var raster = new RgbaRaster();
        actual.Scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(actual.Scene.GetSize(), (raster.Width, raster.Height));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BoldRuns_AreMeasuredWithTheirFontAndRemeasuredForTheCurrentHost(bool modern) {
        const string words = "Several wide words make this bold heading wider";
        using var context = new MermaidParserContext();
        PixelLayoutOptions options = Options(modern) with { WrapWidth = 2000 };
        (PixelGraph Graph, PixelSceneBuilder Builder, PixelScene Scene) plain = Render(context.ParseReused("stateDiagram-v2\nstate \"`" + words + "`\" as A"), options);
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nstate \"`**" + words + "**`\" as A");
        (PixelGraph Graph, PixelSceneBuilder Builder, PixelScene Scene) bold = Render(document, options);
        Assert.True(bold.Graph.Boxes[0].Text.Size.X > plain.Graph.Boxes[0].Text.Size.X);
        (PixelGraph Graph, PixelSceneBuilder Builder, PixelScene Scene) larger = Render(document, options with { Font = new LabelFont { Size = 24 }, WrapWidth = 180 });
        Assert.True(larger.Graph.Boxes[0].Text.Lines.Count > bold.Graph.Boxes[0].Text.Lines.Count);
        Assert.True(larger.Graph.Boxes[0].Text.Size.Y > bold.Graph.Boxes[0].Text.Size.Y);
        Assert.Equal(words, string.Join(' ', larger.Graph.Boxes[0].Text.Lines.ToArray().Select(line => line.Text)));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RepeatedMarkedDescriptions_KeepIndependentHeaderAndBodyStyles(bool modern) {
        const string source = "stateDiagram-v2\nstate \"`**Header**`\" as A\nstate \"`*First body*`\" as A\nstate \"`**Second body**`\" as A\nA --> B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        (PixelGraph Graph, PixelSceneBuilder Builder, PixelScene Scene) actual = Render(document, Options(modern));
        PixelGraph.Box node = Assert.Single(actual.Graph.Boxes, box => box.Id == "A");
        Assert.Equal("Header", node.Text.Whole);
        Assert.NotNull(node.Description);
        Assert.Equal(new[] { "First body", "Second body" }, node.Description.Lines.ToArray().Select(line => line.Text));
        Assert.Contains(actual.Builder.Labels, label => label.Value == "Header" && label.Decoration.HasFlag(LabelDecoration.Bold));
        Assert.Contains(actual.Builder.Labels, label => label.Value == "First body" && label.Decoration.HasFlag(LabelDecoration.Italic));
        Assert.Contains(actual.Builder.Labels, label => label.Value == "Second body" && label.Decoration.HasFlag(LabelDecoration.Bold));
        Assert.True(actual.Builder.Labels.First(label => label.Value == "Header").Y < actual.Builder.Labels.First(label => label.Value == "First body").Y);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("state \"**Literal**\" as A", "**Literal**")]
    [InlineData("A: `**Literal description**`", "`**Literal description**`")]
    [InlineData("state \"`a `code` b`\" as A", "`a `code` b`")]
    public void OrdinaryLabelsAndInvalidDelimiters_DoNotActivateMarkdown(string declaration, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Off + "stateDiagram-v2\n" + declaration + "\nA --> B: `**Edge**`");
        (PixelGraph Graph, PixelSceneBuilder Builder, PixelScene Scene) actual = Render(document, Options(true));
        Assert.Contains(actual.Builder.Labels, label => label.Value == expected);
        Assert.Contains(actual.Builder.Labels, label => label.Value == "`**Edge**`");
        Assert.DoesNotContain(actual.Builder.Labels, label => label.Decoration.HasFlag(LabelDecoration.Bold) || label.Decoration.HasFlag(LabelDecoration.Italic));
        // A plain label with an emphasis pair warns MARKDOWN_NOT_READ once, as in Mermaid 13; a code span is no pair.
        Assert.Equal(expected.StartsWith("**", StringComparison.Ordinal) ? [DiagnosticCode.MarkdownNotRead] : [], document.Diagnostics.ToArray().Select(item => item.Code));
    }

    [Fact]
    public void EncodedTags_StayLiteralWhileMarkedEmphasisIsStyled() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nstate \"`&lt;b&gt;literal&lt;/b&gt; and **bold**`\" as A");
        (PixelGraph Graph, PixelSceneBuilder Builder, PixelScene Scene) actual = Render(document, Options(true));
        Assert.Contains(actual.Builder.Labels, label => label.Value.Contains("<b>literal</b>", StringComparison.Ordinal) && !label.Decoration.HasFlag(LabelDecoration.Bold));
        Assert.Contains(actual.Builder.Labels, label => label.Value == "bold" && label.Decoration.HasFlag(LabelDecoration.Bold));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MarkedCompositeTitles_AreMeasuredAndKeepMembersInside(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nstate \"`**Outer** group`\" as Outer {\nstate \"`*Inner*`\" as A\nA --> B\n}\nOuter --> Done");
        (PixelGraph Graph, PixelSceneBuilder Builder, PixelScene Scene) actual = Render(document, Options(modern));
        Assert.Contains(actual.Builder.Labels, label => label.Value == "Outer" && label.Decoration.HasFlag(LabelDecoration.Bold));
        Assert.Contains(actual.Builder.Labels, label => label.Value == "Inner" && label.Decoration.HasFlag(LabelDecoration.Italic));
        (Vector2 Min, Vector2 Max) outer = actual.Scene.PartBounds(actual.Scene.Parts.ToList().FindIndex(part => part.Id == "Outer"));
        foreach (string id in new[] { "A", "B" }) {
            (Vector2 Min, Vector2 Max) inner = actual.Scene.PartBounds(actual.Scene.Parts.ToList().FindIndex(part => part.Id == id));
            Assert.True(inner.Min.X >= outer.Min.X && inner.Min.Y >= outer.Min.Y && inner.Max.X <= outer.Max.X && inner.Max.Y <= outer.Max.Y);
        }
        Assert.Equal(2, actual.Scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void MarkdownBudgets_ValidateVisibleTextAndKeepTheAuthoredValueSpan(int limit, bool accepted) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nstate \"`**Wide**`\" as A");
        PixelGraph? graph = StateLayout.Arrange(document, Options(true) with { MaxLabelLength = limit });
        if (accepted) {
            Assert.NotNull(graph);
            Assert.Equal("Wide", graph.Boxes[0].Label);
            Assert.Empty(document.Diagnostics.ToArray());
        }
        else {
            Assert.Null(graph);
            Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TextTooLong, diagnostic.Code);
            Assert.Equal("`**Wide**`", document.Text(diagnostic.Span).ToString());
        }
    }

    [Fact]
    public void MarkedLabels_KeepWarmedSourceTraversalAllocationFree() {
        const string source = "stateDiagram-v2\nstate \"`**Bold**`\" as A\nstate \"`*Body*`\" as A";
        using var context = new MermaidParserContext();
        int length = 0;
        void Read() {
            length = 0;
            foreach (StateDeclaration declaration in context.ParseReused(source).Descendants<StateDeclaration>())
                length += declaration.LabelSpan.Length;
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.Equal("`**Bold**`".Length + "`*Body*`".Length, length);
    }

    [Fact]
    public void MarkedHtml_DrawsFormattingAndShowsOtherTagsWithOneWarning() {
        // Mermaid 13 draws <u> in a markdown label and shows any tag it does not draw as written, with one HTML_NOT_RENDERED.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nstate \"`<u>Under</u> <span>and</span> **bold**`\" as A");
        (PixelGraph Graph, PixelSceneBuilder Builder, PixelScene Scene) actual = Render(document, Options(true));
        Assert.Contains(actual.Builder.Labels, label => label.Value == "bold" && label.Decoration.HasFlag(LabelDecoration.Bold));
        Assert.Contains(actual.Builder.Labels, label => label.Value == "Under" && label.Decoration.HasFlag(LabelDecoration.Underline));
        Assert.Contains(actual.Builder.Labels, label => label.Value.Contains("<span>and</span>", StringComparison.Ordinal));
        _ = Render(document, Options(false));
        Assert.Equal(DiagnosticCode.HtmlNotRendered, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Theory]
    [InlineData("state \"`see [docs](https://e.x) [](f)`\" as A")]
    [InlineData("A: \"`see [docs](https://e.x) [](f)`\"")]
    public void MarkdownLinks_DrawTheirTextAsMermaidDoes(string statement) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\n" + statement);
        string text = string.Join(' ', Render(document, Options(true)).Builder.Labels.Select(label => label.Value));
        Assert.Contains("docs", text);
        Assert.Contains("[](f)", text);
        Assert.DoesNotContain("https", text);
    }

    [Fact]
    public void MarkedControls_AreDroppedAsMermaidDrawsThem() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nstate \"`**Bad&#7;**`\" as A");
        Assert.NotNull(StateLayout.Arrange(document, Options(true)));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void MixedDescriptions_KeepLiteralRowsAndDoNotLeakEmphasisBetweenEntries() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Off + "stateDiagram-v2\nstate \"Plain header\" as A\nstate \"`*Styled body*`\" as A\nA: **Literal body**\nA --> B");
        (PixelGraph Graph, PixelSceneBuilder Builder, PixelScene Scene) actual = Render(document, Options(true));
        Assert.Contains(actual.Builder.Labels, label => label.Value == "Plain header" && label.Decoration == LabelDecoration.None);
        Assert.Contains(actual.Builder.Labels, label => label.Value == "Styled body" && label.Decoration.HasFlag(LabelDecoration.Italic));
        Assert.Contains(actual.Builder.Labels, label => label.Value == "**Literal body**" && label.Decoration == LabelDecoration.None);
        (PixelGraph Graph, PixelSceneBuilder Builder, PixelScene Scene) plain = Render(context.ParseReused(Off + "stateDiagram-v2\nstate \"**Plain after reuse**\" as A"), Options(true));
        Assert.Equal("**Plain after reuse**", Assert.Single(plain.Builder.Labels).Value);
        Assert.Equal(LabelDecoration.None, Assert.Single(plain.Builder.Labels).Decoration);
    }

    [Fact]
    public void MarkedPlainDescriptions_UseThePlainMeasuredPath() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nstate \"`Header`\" as A\nstate \"`Body`\" as A");
        (PixelGraph Graph, PixelSceneBuilder Builder, PixelScene Scene) actual = Render(document, Options(true));
        Assert.Equal("Header", actual.Graph.Boxes[0].Text.Whole);
        Assert.Equal("Body", actual.Graph.Boxes[0].Description!.Whole);
        Assert.False(actual.Graph.Boxes[0].Text.IsStyled);
        Assert.False(actual.Graph.Boxes[0].Description!.IsStyled);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void DescriptionMetadata_KeepsEachAuthoredMarkerAndValueSpan(string newline) {
        string source = "stateDiagram-v2\nstate \"`**Marked**`\" as A\nA: `**Literal**`\nstate \"`*Body*`\" as A\nstate \"`a `code` b`\" as A".Replace("\n", newline, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PooledBuffer<StateLabelData> entries = document.Table<StateLabelData>().Items;
        Assert.Equal(4, entries.Count);
        var marked = new List<bool>();
        var values = new List<string>();
        for (int index = 0; index < entries.Count; index++) {
            marked.Add(entries[index].Markdown);
            values.Add(document.Text(entries[index].Text).ToString());
        }
        Assert.Equal(new[] { true, false, true, false }, marked);
        Assert.Equal(new[] { "`**Marked**`", "`**Literal**`", "`*Body*`", "`a `code` b`" }, values);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(9, true)]
    [InlineData(8, false)]
    public void JoinedMarkdownBudgets_CountDecodedTextAndTheParagraphSeparator(int limit, bool accepted) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nstate \"`**Wide**`\" as A\nstate \"`*Body*`\" as A");
        PixelGraph? graph = StateLayout.Arrange(document, Options(true) with { MaxLabelLength = limit });
        if (accepted) {
            Assert.NotNull(graph);
            Assert.Equal("Wide\nBody", graph.Boxes[0].Label);
            Assert.Empty(document.Diagnostics.ToArray());
        }
        else {
            Assert.Null(graph);
            Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TextTooLong, diagnostic.Code);
            Assert.Equal("`*Body*`", document.Text(diagnostic.Span).ToString());
        }
    }

    [Fact]
    public void EncodedDelimiters_DoNotActivateMarkupAfterDecoding() {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, PixelScene Scene) actual = Render(context.ParseReused(Off + "stateDiagram-v2\nstate \"&#96;**Literal**&#96;\" as A"), Options(true));
        GeometryLabel label = Assert.Single(actual.Builder.Labels);
        Assert.Equal("`**Literal**`", label.Value);
        Assert.Equal(LabelDecoration.None, label.Decoration);
    }

    [Fact]
    public void ExplicitHeaderBreaks_KeepTheBodyBelowAllHeaderLines() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nstate \"`**Header<br>line**`\" as A\nstate \"`*Body*`\" as A");
        (PixelGraph Graph, PixelSceneBuilder Builder, PixelScene Scene) actual = Render(document, Options(true));
        Assert.Equal(2, actual.Graph.Boxes[0].Text.Lines.Count);
        Assert.Equal("Body", actual.Graph.Boxes[0].Description!.Whole);
        float bottom = actual.Builder.Labels.Where(label => label.Value != "Body").Max(label => label.Y);
        Assert.True(Assert.Single(actual.Builder.Labels, label => label.Value == "Body").Y > bottom);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void StyledRuns_ChangeCpuGlyphPaintAtTheSameMeasuredPositions() {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, PixelScene Scene) actual = Render(context.ParseReused("stateDiagram-v2\nstate \"`**Bold** and *soft*`\" as A"), Options(true));
        var styled = new PixelSceneBuilder();
        var plain = new PixelSceneBuilder();
        foreach (GeometryLabel label in actual.Builder.Labels) {
            styled.Label(label);
            plain.Label(label with { Decoration = LabelDecoration.None });
        }
        var styledRaster = new RgbaRaster();
        var plainRaster = new RgbaRaster();
        var options = new RasterOptions { Labels = RasterLabels.Bake };
        styled.Build(400, 100, theme: DiagramTheme.Classic).Rasterize(styledRaster, options);
        plain.Build(400, 100, theme: DiagramTheme.Classic).Rasterize(plainRaster, options);
        Assert.False(styledRaster.Pixels.Span.SequenceEqual(plainRaster.Pixels.Span));
    }

    [Theory]
    [InlineData(false, "note right of A : **Bold** and *soft*")]
    [InlineData(true, "note right of A : **Bold** and *soft*")]
    [InlineData(true, "note left of A\n  **Bold** and\n  *soft*\nend note")]
    public void Notes_AreMarkdownByDefault(bool modern, string note) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nA --> B\n" + note);
        (PixelGraph Graph, PixelSceneBuilder Builder, PixelScene Scene) actual = Render(document, Options(modern));
        Assert.Contains(actual.Builder.Labels, label => label.Value == "Bold" && label.Decoration.HasFlag(LabelDecoration.Bold));
        Assert.Contains(actual.Builder.Labels, label => label.Value.Trim() == "soft" && label.Decoration.HasFlag(LabelDecoration.Italic));
        Assert.DoesNotContain(actual.Builder.Labels, label => label.Value.Contains('*'));
        var raster = new RgbaRaster();
        actual.Scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void Notes_StayPlainWithMarkdownOff() {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, PixelScene Scene) actual = Render(context.ParseReused(Off + "stateDiagram-v2\nA --> B\nnote right of A : **Bold**"), Options(true));
        Assert.Contains(actual.Builder.Labels, label => label.Value == "**Bold**" && label.Decoration == LabelDecoration.None);
    }

    // The host's 200 px wrap, which these tests were written for: unset, a state wraps at Mermaid 13's 120.
    private static PixelLayoutOptions Options(bool modern) => new() { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, WrapWidth = 200 };
    private static (PixelGraph Graph, PixelSceneBuilder Builder, PixelScene Scene) Render(MermaidDocument document, PixelLayoutOptions options) {
        PixelGraph graph = Assert.IsType<PixelGraph>(StateLayout.Arrange(document, options));
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null);
        return (graph, builder, builder.Build(size.X, size.Y, theme: options.DefaultTheme));
    }
}
