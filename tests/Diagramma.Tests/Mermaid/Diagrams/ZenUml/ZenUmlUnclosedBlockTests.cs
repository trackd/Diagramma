using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlUnclosedBlockTests {
    [Theory]
    [InlineData("Api.read(){Store.load()", 1)]
    [InlineData("if(ready){Api.read()", 1)]
    [InlineData("Owner.run(){loop Read{Store.load()", 2)]
    [InlineData("Owner.run(){{Store.load()}", 1)]
    [InlineData("group Data{Store", 1)]
    [InlineData("{Api.read()", 1)]
    [InlineData("try{Api.read()", 1)]
    [InlineData("try{Api.read()}catch(error){Store.log()", 1)]
    public void EstablishedBlocks_PreviewAtEofWithOriginalOpeningSpans(string body, int openings) {
        foreach (string newline in new[] { "\n", "\r\n", "\r" }) {
            string source = "zenuml" + newline + body + newline;
            using var parser = new MermaidParserContext();
            using var controlParser = new MermaidParserContext();
            MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
            MermaidDocument control = controlParser.ParseReused(source + new string('}', openings), ZenUmlParser.Instance);
            Assert.False(document.HasErrors);
            Assert.Equal(openings, document.Diagnostics.Length);
            foreach (Diagnostic diagnostic in document.Diagnostics) {
                Assert.Equal(DiagnosticCode.ZenUmlUnclosedBlock, diagnostic.Code);
                Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
                Assert.Equal("{", document.Text(diagnostic.Span).ToString());
                Assert.Equal(1, diagnostic.Span.Length);
            }
            foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
                Assert.InRange(statement.Node.Span.Start, 6 + newline.Length, source.Length);
                Assert.InRange(statement.Node.Span.End, statement.Node.Span.Start, source.Length);
                if (statement.Kind == ZenUmlStatementKind.Sync && statement.To.GetNameText() == "Store"
                    && body.StartsWith("Owner", StringComparison.Ordinal)) {
                    Assert.Equal("Owner", statement.From.GetNameText());
                }
            }
            Assert.Equal(ZenUmlConformanceTests.Model(control).ToJsonString(), ZenUmlConformanceTests.Model(document).ToJsonString());
            foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
                var options = new PixelLayoutOptions { DefaultTheme = theme, Width = 300 };
                PixelScene expected = Assert.IsType<PixelScene>(OrNull.Arrange(control, options));
                PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
                foreach (ScenePart part in actual.Parts) {
                    if (part.SourceSpan is not { } span)
                        continue;
                    Assert.InRange(span.Start, 0, source.Length);
                    Assert.InRange(span.End, span.Start, source.Length);
                }
            }
            Assert.True(document.SourceText.SequenceEqual(source));
        }
    }

    [Theory]
    [InlineData("Api.read(){\"unfinished")]
    public void OtherSyntaxErrors_StillPreventRendering(string body) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        Assert.Null(OrNull.Arrange(document));
    }

    [Fact]
    public void UnclosedNestedBlocks_ReparseWithoutAllocating() {
        const string source = "zenuml\nOwner.run(){loop Read{Store.load()\r\n";
        using var parser = new MermaidParserContext();
        void Parse() {
            MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
            if (document.HasErrors || document.Diagnostics.Length != 2)
                throw new InvalidOperationException("Unclosed block preview changed its diagnostics.");
        }
        Parse();
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
    }
}
