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
            var document = parser.Parse(source, ZenUmlParser.Instance);
            var control = controlParser.Parse(source + new string('}', openings), ZenUmlParser.Instance);
            Assert.False(document.HasErrors);
            Assert.Equal(openings, document.Diagnostics.Length);
            foreach (var diagnostic in document.Diagnostics) {
                Assert.Equal(DiagnosticCode.ZenUmlUnclosedBlock, diagnostic.Code);
                Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
                Assert.Equal("{", document.Text(diagnostic.Span).ToString());
                Assert.Equal(1, diagnostic.Span.Length);
            }
            foreach (var statement in document.Descendants<ZenUmlStatement>()) {
                Assert.InRange(statement.Node.Span.Start, 6 + newline.Length, source.Length);
                Assert.InRange(statement.Node.Span.End, statement.Node.Span.Start, source.Length);
                if (statement.Kind == ZenUmlStatementKind.Sync && statement.To.GetNameText() == "Store"
                    && body.StartsWith("Owner", StringComparison.Ordinal))
                    Assert.Equal("Owner", statement.From.GetNameText());
            }
            Assert.Equal(ZenUmlConformanceTests.Model(control).ToJsonString(), ZenUmlConformanceTests.Model(document).ToJsonString());
            foreach (var theme in new[] { DiagramTheme.Classic, DiagramTheme.Mermaid13 }) {
                var options = new PixelLayoutOptions { Theme = theme, AvailableWidth = 300 };
                var expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(control, options));
                var actual = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options));
                Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
                foreach (var part in actual.Parts) {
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
        var document = parser.Parse("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        Assert.Null(MermaidDiagram.Arrange(document));
    }

    [Fact]
    public void UnclosedNestedBlocks_ReparseWithoutAllocating() {
        const string source = "zenuml\nOwner.run(){loop Read{Store.load()\r\n";
        using var parser = new MermaidParserContext();
        void Parse() {
            var document = parser.Parse(source, ZenUmlParser.Instance);
            if (document.HasErrors || document.Diagnostics.Length != 2)
                throw new InvalidOperationException("Unclosed block preview changed its diagnostics.");
        }
        Parse();
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
    }
}
