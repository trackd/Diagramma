using Diagramma.Mermaid.Diagrams.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Json;

public sealed class JsonTypographyTests {
    private sealed class MissingFonts : ILabelFontResolver {
        internal readonly List<string> Requests = [];
        public ILabelFontFace? Resolve(string family, LabelFontKind fallbackKind) {
            Requests.Add(family);
            return null;
        }
    }
    [Theory]
    [InlineData("", 14)]
    [InlineData("---\nconfig:\n  theme: neo-dark\n---\n", 14)]
    [InlineData("---\nconfig:\n  fontFamily: Arial\n---\n", 14)]
    [InlineData("---\nconfig:\n  theme: classic\n---\n", 16)]
    [InlineData("---\nconfig:\n  themeVariables:\n    fontSize: 20px\n---\n", 20)]
    public void Text_TakesTheThemesFontSize(string config, float size) {
        string svg = Diagramma.Imaging.SvgEncoder.EncodeToString(MermaidDiagram.Arrange(config + "json-beta\n{\"child\":{\"text\":\"readable\"}}", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        Assert.Contains($"font-size=\"{size}\"", svg);
        Assert.Equal(size == 16, svg.Contains("font-size=\"16\""));
    }

    [Theory]
    [InlineData("json\n{\"child\":{\"first\":\"regular\",\"second\":\"strong\",\"none\":null}}\n", false)]
    [InlineData("yaml\n", true)]
    public void NormalOverrides_ClearInheritedBitsAndPreserveIndependentDecorations(string prefix, bool yaml) {
        using var context = new MermaidParserContext();
        string styles = "classDef heavy font-weight:900,font-style:italic,text-decoration:underline line-through\nclass child heavy\nstyle child font-weight:normal\nstyle child.first font-style:normal,text-decoration:none\nstyle child.second font-weight:600,text-decoration:underline\nstyle child.none font-style:normal\n";
        MermaidDocument document = context.ParseReused(yaml ? prefix + styles + "child: {first: regular, second: strong, none: null}" : prefix + styles);
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        GeometryLabel Label(string text) {
            return builder.Labels.Last(l => l.Value == text); // of "child" the header, drawn after its key
        }

        Assert.Equal(LabelDecoration.None, Label("regular").Decoration);
        Assert.Equal(LabelDecoration.Bold | LabelDecoration.Italic | LabelDecoration.Underline, Label("strong").Decoration);
        Assert.Equal(LabelDecoration.Underline | LabelDecoration.Strikethrough, Label("null").Decoration);
        Assert.Equal(LabelDecoration.Italic | LabelDecoration.Underline | LabelDecoration.Strikethrough, Label("child").Decoration);
        Assert.Equal(new LabelFont().Measure("strong", true), Label("strong").Width, 3);
        Assert.Equal(new LabelFont().Measure("regular", false), Label("regular").Width, 3);
    }

    [Theory]
    [InlineData("1", false)]
    [InlineData("400", false)]
    [InlineData("599", false)]
    [InlineData("600", true)]
    [InlineData("1000", true)]
    [InlineData("normal", false)]
    [InlineData("bold", true)]
    public void LiteralWeights_AffectHeaderAndRowMeasurement(string weight, bool bold) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"child\":{\"text\":\"readable\"}}\nstyle child font-weight:" + weight);
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        foreach (string value in new[] { "child", "readable" }) {
            GeometryLabel label = builder.Labels.Last(l => l.Value == value); // of "child" the header, drawn after its key
            Assert.Equal(bold, label.Decoration.HasFlag(LabelDecoration.Bold));
            Assert.Equal(new LabelFont().Measure(value, bold), label.Width, 3);
        }
    }

    [Fact]
    public void DeclarationAndClassOrder_PreserveDirectPriorityAndDefaultNullItalic() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"child\":{\"a\":null,\"b\":null,\"c\":\"reset\"}}\nclassDef default font-weight:bold\nclassDef plain font-weight:normal,font-style:normal\nclassDef strong font-weight:bold,font-style:oblique\nstyle child.a font-weight:normal\nclass child.a strong\nclass child.b strong\nclass child.b plain\nstyle child.c font-style:italic,font-style:normal,font-weight:bold,font-weight:normal");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        GeometryLabel[] nulls = builder.Labels.Where(l => l.Value == "null").ToArray();
        Assert.Equal(2, nulls.Length);
        Assert.Equal(LabelDecoration.Italic, nulls[0].Decoration);
        Assert.Equal(LabelDecoration.None, nulls[1].Decoration);
        Assert.Equal(LabelDecoration.None, Assert.Single(builder.Labels.Where(l => l.Value == "reset")).Decoration);
    }

    [Theory]
    [InlineData("font-weight", "0")]
    [InlineData("font-weight", "1001")]
    [InlineData("font-weight", "boldest")]
    [InlineData("font-style", "oblique 20deg")]
    [InlineData("text-decoration", "underline sideways")]
    [InlineData("font", "italic 16px/-20px monospace")]
    [InlineData("font", "italic 16px")]
    [InlineData("font", "small-caps 16px monospace")]
    public void InvalidTypography_WarnsAtOriginalDeclarationWithoutChangingValidStyle(string property, string value) {
        using var context = new MermaidParserContext();
        string declaration = property + ":" + value;
        MermaidDocument document = context.ParseReused("json\n{\"x\":\"text\"}\nstyle x font-weight:bold," + declaration);
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder? builder, out _));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.Equal(declaration, document.Text(warning.Span).ToString());
        Assert.Equal(LabelDecoration.Bold, Assert.Single(builder.Labels.Where(l => l.Value == "text")).Decoration);
    }

    [Fact]
    public void FamilyLists_ResolveThemeAndEscapedStyleFallbacksBeforeMeasuring() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"fontFamily\":\"\\u0027Unavailable, Face\\u0027, monospace\"}}%%\njson\n{\"child\":{\"first\":\"mono\",\"second\":\"sans\"}}\nstyle child.second font-family:Missing\\,sans-serif");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        // Mermaid 13 names the list it is given ahead of the stack that measures it (core/src/text/table.ts).
        Assert.Equal("'Unavailable, Face', monospace, " + LabelFont.MonospaceFamily, Assert.Single(builder.Labels.Where(l => l.Value == "mono")).FontFamily);
        Assert.Equal(LabelFont.SansFamily, Assert.Single(builder.Labels.Where(l => l.Value == "sans")).FontFamily);
    }

    [Fact]
    public void LiteralFontShorthand_ResetsWeightAndSlopeAndPreservesOtherDecorations() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"child\":{\"a\":\"large\",\"b\":\"plain\"}}\nclassDef heavy font:italic 700 24px monospace,text-decoration:underline\nclass child heavy\nstyle child.b font:16px sans-serif");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        GeometryLabel large = Assert.Single(builder.Labels.Where(l => l.Value == "large"));
        GeometryLabel plain = Assert.Single(builder.Labels.Where(l => l.Value == "plain"));
        Assert.Equal(24, large.FontSize);
        Assert.Equal(LabelFont.MonospaceFamily, large.FontFamily);
        Assert.Equal(LabelDecoration.Bold | LabelDecoration.Italic | LabelDecoration.Underline, large.Decoration);
        Assert.Equal(16, plain.FontSize);
        Assert.Equal(LabelFont.SansFamily, plain.FontFamily);
        Assert.Equal(LabelDecoration.Underline, plain.Decoration);
        Assert.Equal(new LabelFont().Measure("plain"), plain.Width, 3);
    }

    [Fact]
    public void FamilyListHostLookup_PreservesTheListAndRunsAgainForEachArrangement() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"fontFamily\":\"\\u0027Unavailable, Face\\u0027, monospace\"}}%%\njson\n{\"x\":\"text\"}");
        var resolver = new MissingFonts();
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, FontResolver = resolver };
        for (int i = 0; i < 2; i++) {
            Assert.True(JsonLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out _));
            Assert.Equal("'Unavailable, Face', monospace, " + LabelFont.MonospaceFamily, Assert.Single(builder.Labels.Where(l => l.Value == "text")).FontFamily);
        }
        Assert.Equal(2, resolver.Requests.Count(value => value == "'Unavailable, Face', monospace"));
        Assert.DoesNotContain("Unavailable, Face", resolver.Requests);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void FamilyListWithoutATable_IsNamedAndMeasuredWithTheDefaultFace() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"fontFamily\":\"Missing, Unknown\"}}%%\njson\n{\"x\":\"text\"}");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        GeometryLabel label = Assert.Single(builder.Labels.Where(l => l.Value == "text"));
        Assert.Equal("Missing, Unknown, " + LabelFont.SansFamily, label.FontFamily);
        Assert.Equal(new LabelFont().Measure("text"), label.Width, 3);
    }

    [Theory]
    [InlineData("'unclosed, monospace")]
    public void UnresolvedFamilyLists_RetainSourceSpanAndConfiguredFont(string families) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"fontFamily\":\"" + families.Replace("'", "\\u0027", StringComparison.Ordinal) + "\"}}%%\njson\n{\"x\":\"text\"}");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder? builder, out _));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.Contains(families.Replace("'", "\\u0027", StringComparison.Ordinal), document.Text(warning.Span).ToString());
        Assert.Equal(LabelFont.SansFamily, Assert.Single(builder.Labels.Where(l => l.Value == "text")).FontFamily);
    }
}
