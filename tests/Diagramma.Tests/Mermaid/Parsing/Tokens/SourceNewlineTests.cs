using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Parsing.Tokens;

public sealed class SourceNewlineTests {
    [Theory]
    [InlineData("pie\ntitle Share\n\"A\": 2\n\"B\": 3")]
    [InlineData("quadrantChart\nx-axis Low --> High\ny-axis Low --> High\nA: [0.2,0.3]")]
    [InlineData("timeline\ntitle Work\n2025 : Start\n2026 : Finish")]
    [InlineData("journey\ntitle Work\nsection Work\nRead: 3: Me\nSave: 4: Me")]
    public void SharedLineCursor_HandlesCrAndCrLfWithoutChangingMeaningOrGeometry(string source) {
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 600 };
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options));
        foreach (string newline in new[] { "\r", "\r\n" }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source.Replace("\n", newline, StringComparison.Ordinal));
            Assert.False(document.HasErrors);
            PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
            Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
            Assert.Equal(expected.Parts.Select(part => (part.Kind, part.Id, part.Text, part.From, part.To, part.Directed)),
                actual.Parts.Select(part => (part.Kind, part.Id, part.Text, part.From, part.To, part.Directed)));
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }
}
