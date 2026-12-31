using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Themes;

public sealed class SharedTypographyPrecedenceTests {
    private const string Mono = "%%{init:{\"themeVariables\":{\"fontFamily\":\"monospace\"}}}%%\n";
    private const string Arial = "%%{init:{\"themeVariables\":{\"fontFamily\":\"Arial\"}}}%%\n";

    private static void Equivalent(string body, string expectedPrefix, string actualPrefix) {
        using var parser = new MermaidParserContext();
        using var controlParser = new MermaidParserContext();
        string source = actualPrefix + body;
        MermaidDocument document = parser.ParseReused(source);
        MermaidDocument control = controlParser.ParseReused(expectedPrefix + body);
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

    [Theory]
    [InlineData("classDiagram\nA --> B : Reads")]
    [InlineData("zenuml\nApi.read(){Store.load()}")]
    public void EarlierVariable_RemainsAboveALaterRootFamily(string body) {
        foreach (string earlier in new[] { Arial, "---\nconfig:\n  themeVariables:\n    fontFamily: Arial\n---\n" })
            Equivalent(body, Arial, earlier + "%%{init:{\"fontFamily\":\"monospace\"}}%%\n");
    }

    [Theory]
    [InlineData("classDiagram\nA --> B : Reads")]
    [InlineData("zenuml\nApi.read(){Store.load()}")]
    public void SameDirectiveVariable_WinsRegardlessOfPropertyOrder(string body) {
        foreach (string settings in new[] {
            "\"fontFamily\":\"monospace\",\"themeVariables\":{\"fontFamily\":\"Arial\"}",
            "\"themeVariables\":{\"fontFamily\":\"Arial\"},\"fontFamily\":\"monospace\""
        }) {
            Equivalent(body, Arial, "%%{init:{" + settings + "}}%%\n");
        }

        Equivalent(body, Arial, Arial + "%%{init:{\"fontFamily\":null}}%%\n");
    }

    [Theory]
    [InlineData("classDiagram\nA --> B : Reads")]
    [InlineData("zenuml\nApi.read(){Store.load()}")]
    public void ShadowedRootFamily_DoesNotProduceAnUnusedFontWarning(string body) {
        using var parser = new MermaidParserContext();
        string source = Mono + "%%{init:{\"fontFamily\":\"Missing Font\"}}%%\n" + body;
        MermaidDocument document = parser.ParseReused(source);
        for (int retry = 0; retry < 2; retry++) {
            LayoutSettings options = ThemeReader.DiagramTypography(document, new PixelLayoutOptions());
            Assert.Equal(LabelFontKind.Monospace, options.Font.Kind);
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.True(document.SourceText.SequenceEqual(source));
        }
    }
}
