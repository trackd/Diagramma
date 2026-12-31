using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlFontRoleTests {
    private const string Body = "zenuml\nApi.read(){Store.load()}";

    private sealed class ThemeResolver : IThemeValueResolver {
        internal SourceSpan Span;
        internal string Family = "monospace";
        public bool TryResolve(string name, string value, SourceSpan span, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? resolved) {
            resolved = value;
            if (name != "zenumlFontFamily")
                return false;
            Span = span;
            resolved = Family;
            return true;
        }
    }

    private sealed class FontResolver : ILabelFontResolver {
        internal string? Requested;
        public ILabelFontFace? Resolve(string family, LabelFontKind fallbackKind) {
            Requested = family;
            return null;
        }
    }

    private static string Source(string variables, string body = Body) =>
        "%%{init:{\"themeVariables\":{" + variables + "}}}%%\n" + body;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DiagramFamily_TakesPrecedenceOverTheCommonFamily(bool root) {
        string source = root
            ? "%%{init:{\"fontFamily\":\"Arial\",\"themeVariables\":{\"zenumlFontFamily\":\"monospace\"}}}%%\n" + Body
            : Source("\"fontFamily\":\"Arial\",\"zenumlFontFamily\":\"monospace\"");
        using var parser = new MermaidParserContext();
        using var controlParser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source);
        MermaidDocument control = controlParser.ParseReused(Source("\"fontFamily\":\"monospace\""));
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            foreach (int width in new[] { 300, 600 }) {
                var options = new PixelLayoutOptions { DefaultTheme = theme, Width = width };
                PixelScene expected = Assert.IsType<PixelScene>(OrNull.Arrange(control, options));
                for (int retry = 0; retry < 2; retry++) {
                    PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                    Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(scene, new RasterOptions()));
                    Assert.Empty(document.Diagnostics.ToArray());
                    Assert.True(document.SourceText.SequenceEqual(source));
                }
            }
        }
    }

    [Fact]
    public void Class_IgnoresTheZenUmlFamily() {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(Source("\"fontFamily\":\"Arial\",\"zenumlFontFamily\":\"monospace\"", "classDiagram\nA --> B"));
        LayoutSettings options = ThemeReader.DiagramTypography(document, new PixelLayoutOptions());
        Assert.Equal(LabelFontKind.Sans, options.Font.Kind);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void NullRole_PreservesAnEarlierRole() {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("---\nconfig:\n  themeVariables:\n    zenumlFontFamily: monospace\n---\n%%{init:{\"themeVariables\":{\"zenumlFontFamily\":null}}}%%\n" + Body);
        LayoutSettings options = ThemeReader.DiagramTypography(document, new PixelLayoutOptions());
        Assert.Equal(LabelFontKind.Monospace, options.Font.Kind);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("var(--missing)")]
    public void UnsupportedRole_RetainsTheOriginalWarningSpan(string family) {
        string source = Source("\"zenumlFontFamily\":\"" + family + "\"");
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source);
        for (int retry = 0; retry < 2; retry++) {
            Assert.NotNull(MermaidDiagram.Arrange(document));
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            Assert.Equal("\"" + family + "\"", document.Text(warning.Span).ToString());
            Assert.True(document.SourceText.SequenceEqual(source));
        }
    }

    [Theory]
    [InlineData("Missing Font")]
    [InlineData("null")]
    public void UnknownRole_IsNamedInTheSvgAheadOfTheStackThatMeasuresIt(string family) {
        // Mermaid 13 writes the family it is given and measures it with the default table (core/src/text/table.ts).
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(Source("\"zenumlFontFamily\":\"" + family + "\""));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Contains("font-family=\"" + family + ", Arimo, ", SvgEncoder.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void SourceThemeOptOut_SkipsRoleSelectionAndWarnings() {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(Source("\"zenumlFontFamily\":\"Missing Font\""));
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { Theme = DiagramTheme.Default }));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void InvalidRoleSyntax_PreservesTheCommonFamily() {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(Source("\"fontFamily\":\"monospace\",\"zenumlFontFamily\":\"var(--missing)\""));
        LayoutSettings options = ThemeReader.DiagramTypography(document, new PixelLayoutOptions());
        Assert.Equal(LabelFontKind.Monospace, options.Font.Kind);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal("\"var(--missing)\"", document.Text(warning.Span).ToString());
    }

    [Fact]
    public void RoleUsesCurrentHostResolutionAndTheOriginalScalarSpan() {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(Source("\"fontFamily\":\"Arial\",\"zenumlFontFamily\":\"var(--font)\""));
        var resolver = new ThemeResolver();
        var fonts = new FontResolver();
        var options = new PixelLayoutOptions { ThemeValueResolver = resolver, FontResolver = fonts };
        PixelScene first = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.Contains(LabelFont.MonospaceFamily.Replace("\"", "&quot;"), SvgEncoder.EncodeToString(first, new RasterOptions()), StringComparison.Ordinal);
        Assert.Equal("monospace", fonts.Requested);
        Assert.Equal("\"var(--font)\"", document.Text(resolver.Span).ToString());
        resolver.Family = "Arial";
        PixelScene second = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.Contains(LabelFont.SansFamily.Replace("\"", "&quot;"), SvgEncoder.EncodeToString(second, new RasterOptions()), StringComparison.Ordinal);
        Assert.Equal("Arial", fonts.Requested);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
