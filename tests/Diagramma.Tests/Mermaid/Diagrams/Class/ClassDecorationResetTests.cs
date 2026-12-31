using System.Numerics;
using Diagramma.Imaging;
using static Diagramma.Mermaid.Parsing.Styles.StyleDirectives;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

[Collection(SerialAllocations.Name)]
public sealed class ClassDecorationResetTests {
    private sealed class CountingFace : ILabelFontFace {
        public string Family => "Counting";
        internal long Characters;
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) {
            Characters += text.Length;
            return text.Length;
        }
        public LabelInkBounds GetInkBounds(in GeometryLabel label) => throw new NotSupportedException();
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) => throw new NotSupportedException();
    }

    [Theory]
    [InlineData("font-weight:bold,font-weight:normal", LabelDecoration.None, LabelDecoration.Bold)]
    [InlineData("font-weight:bold,font-weight:400", LabelDecoration.None, LabelDecoration.Bold)]
    [InlineData("font-weight:normal,font-weight:700", LabelDecoration.Bold, LabelDecoration.None)]
    [InlineData("font-style:italic,font-style:normal", LabelDecoration.None, LabelDecoration.Italic)]
    [InlineData("font-style:normal,font-style:italic", LabelDecoration.Italic, LabelDecoration.None)]
    [InlineData("text-decoration:underline,text-decoration:line-through,text-decoration:none", LabelDecoration.None, LabelDecoration.Underline | LabelDecoration.Strikethrough | LabelDecoration.Overline)]
    [InlineData("text-decoration:none,text-decoration:underline", LabelDecoration.Underline, LabelDecoration.Strikethrough | LabelDecoration.Overline)]
    [InlineData("text-decoration:underline,text-decoration:line-through", LabelDecoration.Strikethrough, LabelDecoration.Underline | LabelDecoration.Overline)]
    [InlineData("text-decoration:line-through,text-decoration:underline", LabelDecoration.Underline, LabelDecoration.Strikethrough | LabelDecoration.Overline)]
    [InlineData("text-decoration:underline line-through", LabelDecoration.Underline | LabelDecoration.Strikethrough, LabelDecoration.Overline)]
    public void CssResetFields_FollowDeclarationOrderWithoutClearingOtherProperties(string css, LabelDecoration set, LabelDecoration reset) {
        Assert.True(StyleRegistry.Css(css, out SceneStyle style, decorationResets: true));
        Assert.Equal(set, style.Decoration);
        Assert.Equal(reset, style.DecorationReset);
        const LabelDecoration all = LabelDecoration.Bold | LabelDecoration.Italic | LabelDecoration.Underline | LabelDecoration.Strikethrough;
        Assert.Equal((all & ~reset) | set, style.Decorate(all));
    }

    [Theory]
    [InlineData("style A font-weight:bold\nstyle A font-weight:normal", false)]
    [InlineData("style A font-weight:normal\nstyle A font-weight:bold", true)]
    [InlineData("classDef strong font-weight:bold\ncssClass \"A\" strong\nstyle A font-weight:normal", false)]
    [InlineData("classDef normal font-weight:normal\ncssClass \"A\" normal\nstyle A font-weight:bold", true)]
    public void EffectiveHeaderWeight_MatchesMeasurementAndSvgAcrossStyleLayers(string styles, bool bold) {
        string name = new('W', 12);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A[\"" + name + "\"] {\n+field\n}\n" + styles);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            PixelGraph graph = ClassLayout.Arrange(document, options)!;
            var builder = new PixelSceneBuilder();
            Vector2 size = graph.Draw(builder, null);
            GeometryLabel label = Assert.Single(builder.Labels, label => label.Value == name);
            Assert.Equal(bold, (label.Decoration & LabelDecoration.Bold) != 0);
            Assert.Equal(graph.Boxes[0].Text.Font.Measure(name, bold), label.Width, 2);
            string svg = SvgEncoder.EncodeToString(builder.Build(size.X, size.Y), new RasterOptions(), new SvgOptions());
            Assert.Equal(bold, svg.Contains("font-weight=\"bold\"", StringComparison.Ordinal));
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("font-style:normal", LabelDecoration.Bold | LabelDecoration.Underline)]
    [InlineData("font-weight:normal", LabelDecoration.Italic | LabelDecoration.Underline)]
    [InlineData("text-decoration:none", LabelDecoration.Bold | LabelDecoration.Italic)]
    public void IndependentResets_ClearOnlyTheirOwnPropertyAcrossStatements(string reset, LabelDecoration expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A {\n+field\n}\nstyle A font-weight:bold,font-style:italic,text-decoration:underline\nstyle A " + reset);
        Assert.True(ClassLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        GeometryLabel field = Assert.Single(builder.Labels, label => label.Value == "+field");
        Assert.Equal(expected, field.Decoration);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void InlineAndClassifierStyles_RemainAfterResettingTheInheritedNodeStyle() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A[\"<b>Explicit</b>\"] {\n+run()*\n+count$\n}\nstyle A font-weight:normal,font-style:normal,text-decoration:none");
        Assert.True(ClassLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Assert.True((Assert.Single(builder.Labels, label => label.Value == "Explicit").Decoration & LabelDecoration.Bold) != 0);
        Assert.True((Assert.Single(builder.Labels, label => label.Value == "+run()").Decoration & LabelDecoration.Italic) != 0);
        Assert.True((Assert.Single(builder.Labels, label => label.Value == "+count").Decoration & LabelDecoration.Underline) != 0);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    [InlineData("LR")]
    [InlineData("RL")]
    public void ResetRichHeaders_WrapAndKeepDirectRoutesStraightWithOriginalSpans(string direction) {
        string text = new('W', 80);
        const string style = "style A font-weight:normal,font-style:normal";
        string source = "classDiagram\ndirection " + direction + "\nclass A[\"<i>" + text + "</i>\"]\nclass B\nA --> B\nstyle A font-weight:bold\n" + style;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        foreach (StyleStatement node in document.Descendants<StyleStatement>())
            Assert.Equal(node.Node.Text.ToString(), document.Text(node.Node.Span).ToString());
        // Side by side, the classes keep the line straight only with room beside each other: no host width there.
        float? host = direction is "TB" or "BT" ? 140 : null;
        PixelGraph graph = ClassLayout.Arrange(document, new PixelLayoutOptions { Width = host })!;
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null, keep: true);
        GeometryLabel[] labels = builder.Labels.Where(label => label.Value.Contains('W')).ToArray();
        Assert.Equal(text, string.Concat(labels.Select(label => label.Value)));
        Assert.All(labels, label => {
            Assert.InRange(label.Width, 0, (host ?? float.MaxValue) + 0.1f);
            Assert.True((label.Decoration & LabelDecoration.Bold) == 0);
            Assert.True((label.Decoration & LabelDecoration.Italic) != 0);
            Assert.InRange(label.Left, 0, size.X);
        });
        Vector2[] route = Assert.Single(graph.Drawn).Route;
        Assert.All(route, point => Assert.InRange(MathF.Abs(direction is "TB" or "BT" ? point.X - route[0].X : point.Y - route[0].Y), 0, 0.01f));
        PixelScene scene = builder.Build(size.X, size.Y);
        Assert.Equal(text, Assert.Single(scene.Parts, part => part.Id == "A").Text);
        Assert.Equal("A", document.Text(Assert.Single(scene.Parts, part => part.Id == "A").SourceSpan!.Value).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ResetCssAndMerging_DoNotAllocateAfterWarmup() {
        const string css = "font-weight:bold,font-style:italic,text-decoration:underline,font-weight:normal,font-style:normal,text-decoration:none";
        SceneStyle value = default;
        Assert.Equal(0, Allocations.Measure(() => {
            StyleRegistry.Css(css, out SceneStyle style, decorationResets: true);
            value = value.Merge(style);
        }));
        Assert.Equal(LabelDecoration.None, value.Decoration);
    }

    [Fact]
    public void OtherRegistryConsumers_LetTheLaterWeightWin() {
        Assert.True(StyleRegistry.Css("font-weight:bold,font-weight:normal", out SceneStyle style));
        // 13.0.0 writes the last one (core/src/svg/declarations.ts setProperty).
        Assert.Equal(LabelDecoration.None, style.Decoration);
        Assert.Equal(LabelDecoration.Bold, style.DecorationReset);
    }

    [Fact]
    public void MergedResetMasks_AllowLaterSetsAndPreserveIndependentClears() {
        Assert.True(StyleRegistry.Css("font-weight:normal,font-style:normal", out SceneStyle cleared, decorationResets: true));
        Assert.True(StyleRegistry.Css("font-weight:bold,text-decoration:underline", out SceneStyle set, decorationResets: true));
        SceneStyle merged = cleared.Merge(set);
        Assert.Equal(LabelDecoration.Italic | LabelDecoration.Strikethrough | LabelDecoration.Overline, merged.DecorationReset);
        Assert.Equal(LabelDecoration.Bold | LabelDecoration.Underline, merged.Decoration);
        Assert.Equal(LabelDecoration.Bold | LabelDecoration.Underline, merged.Decorate(LabelDecoration.Italic));
        SceneStyle reverse = set.Merge(cleared);
        Assert.Equal(LabelDecoration.Bold | LabelDecoration.Italic | LabelDecoration.Strikethrough | LabelDecoration.Overline, reverse.DecorationReset);
        Assert.Equal(LabelDecoration.Underline, reverse.Decoration);
    }

    [Fact]
    public void ReusedResetParsing_PreservesAuthoredStyleRangesWithoutAllocating() {
        const string statement = "style A font-weight:normal,font-style:normal,text-decoration:none";
        const string source = "classDiagram\nclass A\n" + statement;
        using var context = new MermaidParserContext();
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        MermaidDocument document = context.ParseReused(source);
        foreach (StyleStatement node in document.Descendants<StyleStatement>())
            Assert.Equal(statement, node.Node.Text.ToString());
        foreach (StyleDeclaration declaration in document.Descendants<StyleDeclaration>()) {
            Assert.Contains(declaration.Node.Text.ToString(), statement);
            Assert.Equal(declaration.Node.Text.ToString(), document.Text(declaration.Node.Span).ToString());
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ResetMasks_ClearInheritedFlagsWhenResolvingWithoutLosingColorFallbacks() {
        Assert.True(StyleRegistry.Css("font-weight:normal,font-style:normal", out SceneStyle style, decorationResets: true));
        var fallback = new TextStyle(TextColor.FromRgb(0x123456), TextColor.FromRgb(0xabcdef), LabelDecoration.Bold | LabelDecoration.Italic | LabelDecoration.Underline);
        TextStyle result = style.Resolve(fallback);
        Assert.Equal(LabelDecoration.Underline, result.Decoration);
        Assert.Equal(fallback.Foreground, result.Foreground);
        Assert.Equal(fallback.Background, result.Background);
    }

    [Theory]
    [InlineData("header", false)]
    [InlineData("header", true)]
    [InlineData("member", false)]
    [InlineData("member", true)]
    [InlineData("generic", false)]
    [InlineData("generic", true)]
    [InlineData("annotation", false)]
    [InlineData("annotation", true)]
    public void PlainFieldsBelowTheOldThreshold_WrapAtHostWidthAndKeepLogicalRows(string role, bool modern) {
        string value = new('W', 80);
        string statement = role switch {
            "header" => "class A[\"" + value + "\"]",
            "member" => "class A { +" + value + "$ }",
            "generic" => "class A~" + value + "~",
            _ => "class A\n<<" + value + ">> A",
        };
        string expected = role switch {
            "header" => value,
            "member" => "A\n+" + value,
            "generic" => "A<" + value + ">",
            _ => "«" + value + "»\nA",
        };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\n" + statement);
        var options = new PixelLayoutOptions { Width = 140, DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        Assert.True(ClassLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Equal(expected, Assert.Single(builder.Build(size.X, size.Y).Parts).Text);
        Assert.Equal(expected.Replace("\n", "", StringComparison.Ordinal), string.Concat(builder.Labels.Select(label => label.Value)));
        Assert.All(builder.Labels, label => Assert.InRange(label.Width, 0, 140.1f));
        if (role == "member")
            Assert.All(builder.Labels.Where(label => label.Value != "A"), label => Assert.True((label.Decoration & LabelDecoration.Underline) != 0));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(1024)]
    [InlineData(4096)]
    public void PlainWrappingMeasurement_StaysLinearForLongHostFontLabels(int length) {
        var face = new CountingFace();
        LabelFont font = new PixelLayoutOptions().Font with { Face = face };
        string value = new('W', length);
        var text = new PixelText(value.AsMemory(), font, 16, false, breakLongWords: true);
        Assert.Equal(value, string.Concat(text.Lines.ToArray().Select(line => line.Text)));
        Assert.All(text.Lines.ToArray(), line => Assert.InRange(line.Width, 0, 16));
        Assert.InRange(face.Characters, length, length * 20L);
    }

    /// <summary>A tag in a note styles its words, as in a member (diagram-class layout/prepare.ts noteViews).</summary>
    [Fact]
    public void ATagInANote_StylesItsWords() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A\nnote for A \"one <b>two</b> <i>three</i>\"");
        Assert.True(((IPixelLayout)document.Parser!).Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? scene, out _));
        Assert.Equal(LabelDecoration.Bold, Assert.Single(scene.Labels, label => label.Value == "two").Decoration);
        Assert.Equal(LabelDecoration.Italic, Assert.Single(scene.Labels, label => label.Value == "three").Decoration);
        Assert.DoesNotContain(scene.Labels, label => label.Value.Contains('<'));
    }
}
