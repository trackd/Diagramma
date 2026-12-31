using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Themes;

public sealed class SharedTypographyResetTests {
    [Theory]
    [InlineData("classDiagram\nA --> B : Reads")]
    [InlineData("zenuml\nApi.read(){Store.load()}")]
    public void ExplicitFamily_OverridesEarlierSettingsAndNullWithoutInheritanceUsesDefaults(string body) {
        foreach (var pair in new[] {
            ("---\nconfig:\n  fontFamily: monospace\n---\n%%{init:{\"fontFamily\":\"Arial\"}}%%\n", "%%{init:{\"fontFamily\":\"Arial\"}}%%\n"),
            ("%%{init:{\"fontFamily\":null,\"themeVariables\":{\"fontSize\":null,\"fontFamily\":null}}}%%\n", "")
        }) {
            using var parser = new MermaidParserContext();
            using var controlParser = new MermaidParserContext();
            var document = parser.ParseReused(pair.Item1 + body);
            var control = controlParser.ParseReused(pair.Item2 + body);
            var options = new PixelLayoutOptions();
            var scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
            var expected = Assert.IsType<PixelScene>(OrNull.Arrange(control, options));
            Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(scene, new RasterOptions()));
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Theory]
    [InlineData("classDiagram\nA --> B : Reads")]
    [InlineData("zenuml\nApi.read(){Store.load()}")]
    public void NullFontDirectives_PreserveEarlierDirectives(string body) {
        string prefix = "%%{init:{\"themeVariables\":{\"fontFamily\":\"monospace\",\"fontSize\":\"24px\"}}}%%\n";
        using var controlParser = new MermaidParserContext();
        using var parser = new MermaidParserContext();
        var control = controlParser.ParseReused(prefix + body);
        var document = parser.ParseReused(prefix + "%%{init:{\"themeVariables\":{\"fontFamily\":null,\"fontSize\":null}}}%%\n" + body);
        var options = new PixelLayoutOptions();
        var expected = Assert.IsType<PixelScene>(OrNull.Arrange(control, options));
        var scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("classDiagram\nA --> B : Reads")]
    [InlineData("zenuml\nApi.read(){Store.load()}")]
    public void QuotedNull_RemainsALiteralWithItsOriginalWarningSpan(string body) {
        using var parser = new MermaidParserContext();
        var document = parser.ParseReused("%%{init:{\"themeVariables\":{\"fontSize\":\"null\"}}}%%\n" + body);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        var warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal("\"null\"", document.Text(warning.Span).ToString());
    }

    [Theory]
    [InlineData("classDiagram\nA --> B : Reads")]
    [InlineData("zenuml\nApi.read(){Store.load()}")]
    public void NullFontOverrides_PreserveInheritedValues(string body) {
        foreach (var setting in new[] {
            ("fontFamily: monospace", "\"fontFamily\":null"),
            ("themeVariables:\n    fontFamily: monospace", "\"themeVariables\":{\"fontFamily\":null}"),
            ("themeVariables:\n    fontSize: 24px", "\"themeVariables\":{\"fontSize\":null}")
        }) {
            string prefix = "---\nconfig:\n  " + setting.Item1 + "\n---\n";
            using var controlParser = new MermaidParserContext();
            using var parser = new MermaidParserContext();
            var control = controlParser.ParseReused(prefix + body);
            string source = prefix + "%%{init:{" + setting.Item2 + "}}%%\n" + body;
            var document = parser.ParseReused(source);
            foreach (var theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
                var options = new PixelLayoutOptions { DefaultTheme = theme, Width = 600 };
                var expected = Assert.IsType<PixelScene>(OrNull.Arrange(control, options));
                for (int retry = 0; retry < 2; retry++) {
                    var scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                    Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(scene, new RasterOptions()));
                    Assert.Empty(document.Diagnostics.ToArray());
                    Assert.True(document.SourceText.SequenceEqual(source));
                }
            }
        }
    }
}
