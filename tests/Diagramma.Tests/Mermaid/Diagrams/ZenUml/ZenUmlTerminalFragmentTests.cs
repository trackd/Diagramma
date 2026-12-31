using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlTerminalFragmentTests {
    public static TheoryData<string> Headers => new() {
        "loop Read", "while(ready)", "for(item)", "forEach(item)", "foreach(item)",
        "opt Read", "par Read", "critical Read", "section Read", "frame Read", "if(ready)",
        "loop \"Read orders\"",
    };

    [Theory]
    [MemberData(nameof(Headers))]
    public void CompleteTerminalHeader_DrawsAnEmptyFrameWithOriginalSource(string header) {
        foreach (string suffix in new[] { "", "  ", "\n", "\r\n", "\r" }) {
            string source = "zenuml\n" + header + suffix;
            using var parser = new MermaidParserContext();
            using var controlParser = new MermaidParserContext();
            MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
            MermaidDocument control = controlParser.ParseReused("zenuml\n" + header + " {}", ZenUmlParser.Instance);
            Assert.False(document.HasErrors);
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            Assert.Equal(DiagnosticCode.ZenUmlIncompleteFragment, warning.Code);
            Assert.Equal(header, document.Text(warning.Span).ToString());
            var frames = new List<ZenUmlStatement>();
            foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
                frames.Add(statement);
            ZenUmlStatement frame = Assert.Single(frames);
            Assert.Equal(ZenUmlStatementKind.Fragment, frame.Kind);
            Assert.Equal(header, frame.Node.Text.ToString());
            foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
                var options = new PixelLayoutOptions { DefaultTheme = theme, Width = 300 };
                PixelScene expected = Assert.IsType<PixelScene>(OrNull.Arrange(control, options));
                PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
            }
            Assert.Single(document.Diagnostics.ToArray());
            Assert.True(document.SourceText.SequenceEqual(source));
        }
    }

    [Theory]
    [InlineData("group Data")]
    [InlineData("try")]
    [InlineData("if")]
    [InlineData("loop \"unfinished")]
    [InlineData("Owner.run(){if")]
    public void UnsafeIncompleteConstructs_KeepTheirErrors(string body) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        Assert.Null(OrNull.Arrange(document));
    }

    [Fact]
    public void TerminalPreview_ReusesPooledStorageWithoutAllocating() {
        const string source = "zenuml\nApi.read()\nloop \"Read orders\"\r\n";
        using var parser = new MermaidParserContext();
        void Parse() {
            MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
            if (document.HasErrors || document.Diagnostics.Length != 1)
                throw new InvalidOperationException("Terminal preview changed its diagnostic result.");
        }
        Parse();
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
    }
}
