using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

[Collection(SerialAllocations.Name)]
public sealed class ClassFontContextTests {
    private sealed class ContextFace(string family, float factor = 1) : ILabelFontFace {
        public string Family => family;
        internal int RasterCalls;
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) =>
            ((text.Length * ((decoration & LabelDecoration.Bold) != 0 ? 6 : 5)) + (Math.Max(0, text.Length - 1) * 3)) * factor * size / 16;
        public LabelInkBounds GetInkBounds(in GeometryLabel label) =>
            new(new(label.Left, label.Y - (label.LineHeight / 2)), new(label.Left + label.Width, label.Y + (label.LineHeight / 2)));
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) {
            RasterCalls++;
            coverage.Fill(128);
        }
    }

    private sealed class Resolver(ContextFace face) : ILabelFontResolver {
        internal ContextFace Face = face;
        public ILabelFontFace? Resolve(string family, LabelFontKind fallbackKind) => family == "Context" ? Face : null;
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 25)]
    [InlineData(false, 30)]
    [InlineData(true, 0)]
    [InlineData(true, 25)]
    [InlineData(true, 30)]
    public void RichWordWrapping_UsesWholeFragmentHostMetricsAcrossStyles(bool bold, int softHyphenAt) {
        string value = new('W', 48);
        string authored = softHyphenAt > 0 ? value.Insert(softHyphenAt, "\u00ad") : value;
        var face = new ContextFace("Context");
        var font = new LabelFont { Face = face };
        List<PixelTextLine> runs = [new([new(authored, LabelDecoration.Italic)])];
        var text = new PixelText(runs, font, 80, bold, breakLongWords: true);
        Assert.True(text.Lines.Count > 2);
        Assert.Equal(value, string.Concat(text.Lines.ToArray().Select(line => line.Text)).Replace("-", "", StringComparison.Ordinal));
        Assert.All(text.Lines.ToArray(), line => {
            Assert.Equal(face.Measure(line.Text, 16, bold ? LabelDecoration.Bold : LabelDecoration.None), line.Width, 2);
            Assert.InRange(line.Width, 0, 80.1f);
        });
    }

    [Theory]
    [InlineData("header")]
    [InlineData("namespace")]
    [InlineData("relation")]
    [InlineData("endpoint")]
    [InlineData("plain-relation")]
    [InlineData("note")]
    public void ClassLabelRoles_InheritResolvedFacesPerRenderAndKeepSourceIdentity(string role) {
        string value = new('W', 40);
        string markup = "<i>" + value + "</i>";
        string body = role switch {
            "header" => "class A[\"" + markup + "\"]",
            "namespace" => "namespace N[\"" + markup + "\"] { class A }",
            "relation" => "A --> B : " + markup,
            "plain-relation" => "A --> B : " + value,
            "note" => "class A\nnote \"" + value + "\"",
            _ => "A \"" + markup + "\" --> B",
        };
        string source = "%%{init: {\"themeVariables\":{\"fontFamily\":\"Context\"}}}%%\nclassDiagram\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var resolver = new Resolver(new("ContextOne"));
        var options = new PixelLayoutOptions { FontResolver = resolver, WrapWidth = 100 };
        PixelScene first = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        resolver.Face = new("ContextTwo", 1.4f);
        PixelScene second = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        string firstSvg = SvgEncoder.EncodeToString(first, new RasterOptions(), new SvgOptions());
        string secondSvg = SvgEncoder.EncodeToString(second, new RasterOptions(), new SvgOptions());
        Assert.Contains("ContextOne", firstSvg);
        Assert.DoesNotContain("ContextTwo", firstSvg);
        Assert.Contains("ContextTwo", secondSvg);
        Assert.Equal(source, document.SourceText);
        Assert.Equal(first.Parts.Select(part => part.SourceSpan), second.Parts.Select(part => part.SourceSpan));
        Assert.Equal(first.Parts.Select(part => part.Text), second.Parts.Select(part => part.Text));
        var raster = new RgbaRaster();
        second.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.True(resolver.Face.RasterCalls > 0);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    [InlineData("LR")]
    [InlineData("RL")]
    public void ContextualFontHeaders_StayBoundedAndKeepUnobstructedRoutesStraight(string direction) {
        var face = new ContextFace("Context");
        string value = new('W', 60);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\ndirection " + direction + "\nclass A[\"<i>" + value + "</i>\"]\nclass B[\"<i>" + value + "</i>\"]\nA --> B");
        // Side by side, the classes keep the line straight only with room beside each other: no host width there.
        float? host = direction is "TB" or "BT" ? 100 : null;
        PixelGraph graph = ClassLayout.Arrange(document, new PixelLayoutOptions { Font = new LabelFont { Face = face }, Width = host })!;
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null, keep: true);
        Assert.All(builder.Labels, label => {
            Assert.Same(face, label.FontFace);
            Assert.Equal(face.Measure(label.Value, label.FontSize, label.Decoration), label.Width, 2);
            Assert.InRange(label.Width, 0, (host ?? float.MaxValue) + 0.1f);
            Assert.InRange(label.Left, -0.1f, size.X);
            Assert.InRange(label.Left + label.Width, 0, size.X + 0.1f);
        });
        Vector2[] route = Assert.Single(graph.Drawn).Route;
        Assert.All(route, point => Assert.InRange(MathF.Abs(direction is "TB" or "BT" ? point.X - route[0].X : point.Y - route[0].Y), 0, 0.01f));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("font-weight", "initial")]
    [InlineData("font-style", "initial")]
    [InlineData("text-decoration", "initial")]
    [InlineData("text-decoration", "unset")]
    public void CssInitialAndNonInheritedUnset_ResetOnlyTheirProperty(string property, string keyword) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A { +field }\nstyle A font-weight:bold,font-style:italic,text-decoration:underline\nstyle A " + property + ":" + keyword);
        Assert.True(ClassLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        GeometryLabel label = Assert.Single(builder.Labels, label => label.Value == "+field");
        LabelDecoration cleared = property switch { "font-weight" => LabelDecoration.Bold, "font-style" => LabelDecoration.Italic, _ => LabelDecoration.Underline };
        Assert.Equal((LabelDecoration.Bold | LabelDecoration.Italic | LabelDecoration.Underline) & ~cleared, label.Decoration);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("font-weight", "inherit")]
    [InlineData("font-style", "unset")]
    [InlineData("text-decoration", "inherit")]
    [InlineData("font-weight", "revert")]
    [InlineData("font-style", "revert-layer")]
    public void UnsupportedInheritance_WarnsAtTheValueOnceAndKeepsReadableFallback(string property, string keyword) {
        string source = "classDiagram\nclass A\nstyle A font-weight:bold\nstyle A " + property + ":" + keyword;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        for (int repeat = 0; repeat < 2; repeat++) {
            Assert.NotNull(MermaidDiagram.Arrange(document));
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.StyleValueDropped, warning.Code);
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            Assert.Equal(keyword, document.Text(warning.Span).ToString());
            Assert.Equal(source.LastIndexOf(keyword, StringComparison.Ordinal), warning.Span.Start);
        }
    }

    [Fact]
    public void SourceThemeOptOut_KeepsTheExplicitHostFaceAndDoesNotWarnForIgnoredFamily() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"fontFamily\":\"Unknown Family\"}}%%\nclassDiagram\nclass A");
        var face = new ContextFace("ExplicitHost");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { Theme = DiagramTheme.Default, Font = new LabelFont { Face = face } }));
        Assert.Contains("ExplicitHost", SvgEncoder.EncodeToString(scene, new RasterOptions(), new SvgOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void NoSourceFontContext_ReadsWithoutAllocating() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A");
        var options = new PixelLayoutOptions();
        Assert.Equal(0, Allocations.Measure(() => ThemeReader.DiagramTypography(document, options)));
    }

    [Theory]
    [InlineData("20px", 20f)]
    [InlineData("0px", 16f)]
    [InlineData("invalid", 16f)]
    public void SourceFontSize_UsesValidatedMetricsAndRetainsInvalidValueSpans(string value, float expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"themeVariables\":{\"fontSize\":\"" + value + "\"}}}%%\nclassDiagram\nclass A");
        for (int repeat = 0; repeat < 2; repeat++) {
            LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic });
            Assert.Equal(expected, options.Theme!.Tokens.Font(options.Font).Size);
        }
        if (value == "20px") {
            Assert.Empty(document.Diagnostics.ToArray());
        }
        else {
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(value == "0px" ? DiagnosticCode.NotRendered : DiagnosticCode.ThemeVariableDropped, warning.Code);
            Assert.Contains(value, document.Text(warning.Span).ToString());
        }
    }

    [Fact]
    public void ThemeVariableFamily_TakesPrecedenceOverRootFamilyWithoutChangingSource() {
        const string source = "%%{init: {\"fontFamily\":\"Unused\",\"themeVariables\":{\"fontFamily\":\"Context\"}}}%%\nclassDiagram\nclass A";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var face = new ContextFace("Chosen");
        Assert.Same(face, ThemeReader.DiagramTypography(document, new PixelLayoutOptions { FontResolver = new Resolver(face) }).Font.Face);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void RootFamily_ResolvesWhenNoThemeVariableOverridesIt() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"fontFamily\":\"Context\"}}%%\nclassDiagram\nclass A");
        var face = new ContextFace("RootFace");
        Assert.Same(face, ThemeReader.DiagramTypography(document, new PixelLayoutOptions { FontResolver = new Resolver(face) }).Font.Face);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("monospace")]
    [InlineData("Missing Font")]
    public void BuiltinOrMissingFamily_KeepsAUsableFallbackAndSourceDiagnostics(string family) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"fontFamily\":\"" + family + "\"}}%%\nclassDiagram\nclass A");
        var face = new ContextFace("Fallback");
        LayoutSettings options = ThemeReader.DiagramTypography(document, new PixelLayoutOptions { Font = new LabelFont { Face = face } });
        if (family == "monospace") {
            Assert.Equal(LabelFontKind.Monospace, options.Font.Kind);
            Assert.Null(options.Font.Face);
            Assert.Empty(document.Diagnostics.ToArray());
        }
        else {
            // Mermaid 13 names the family it is given; the host face measures and draws it.
            Assert.Same(face, options.Font.Face);
            Assert.Equal(family + ", Fallback", options.Font.Family);
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }
}
