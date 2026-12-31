using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlNestedPreviewTests {
    [Theory]
    [MemberData(nameof(ZenUmlTerminalFragmentTests.Headers), MemberType = typeof(ZenUmlTerminalFragmentTests))]
    [InlineData("if(ready){Api.read()}else")]
    [InlineData("if(ready){Api.read()}else if(other)")]
    public void ClosingParent_PreservesPreviewRangesAndFollowingCaller(string body) {
        foreach (string whitespace in new[] { "", "  ", "\n", "\r\n", "\r" }) {
            string source = "zenuml\nOwner.run(){" + body + whitespace + "}\nEnd.read()";
            using var parser = new MermaidParserContext();
            using var controlParser = new MermaidParserContext();
            MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
            MermaidDocument control = controlParser.ParseReused("zenuml\nOwner.run(){" + body + " {}}\nEnd.read()", ZenUmlParser.Instance);
            Assert.False(document.HasErrors);
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            bool alternative = body.Contains("}else", StringComparison.Ordinal);
            string header = alternative ? body[(body.IndexOf("}else", StringComparison.Ordinal) + 1)..] : body;
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            Assert.Equal(alternative ? DiagnosticCode.ZenUmlIncompleteSection : DiagnosticCode.ZenUmlIncompleteFragment, warning.Code);
            Assert.Equal(header, document.Text(warning.Span).ToString());
            Assert.Equal(source.IndexOf(header, StringComparison.Ordinal), warning.Span.Start);
            int calls = 0;
            foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
                if (statement.Kind != ZenUmlStatementKind.Sync)
                    continue;
                calls++;
                if (statement.To.GetNameText() == "Api")
                    Assert.Equal("Owner", statement.From.GetNameText());
                if (statement.To.GetNameText() == "End") {
                    Assert.Equal("End.read()", statement.Node.Text.ToString());
                    Assert.True(statement.From.Node.IsDefault);
                }
            }
            Assert.Equal(alternative ? 3 : 2, calls);
            foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
                var options = new PixelLayoutOptions { DefaultTheme = theme, Width = 300 };
                PixelScene expected = Assert.IsType<PixelScene>(OrNull.Arrange(control, options));
                PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
            }
            Assert.True(document.SourceText.SequenceEqual(source));
        }
    }

    [Theory]
    [InlineData("loop Read}")]
    [InlineData("Owner.run(){if}")]
    [InlineData("Owner.run(){loop \"unfinished}")]
    [InlineData("Owner.run(){try}")]
    [InlineData("Owner.run(){try{Api.read()}catch(error)}")]
    [InlineData("Owner.run(){try{Api.read()}finally}")]
    public void AmbiguousOrMalformedBoundaries_KeepTheirErrors(string body) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        Assert.Null(OrNull.Arrange(document));
    }

    [Fact]
    public void NestedPreview_ReusesPooledStorage() {
        const string source = "zenuml\nOwner.run(){if(ready){Api.read()}else\r\n}\nEnd.read()";
        using var parser = new MermaidParserContext();
        void Parse() {
            MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
            if (document.HasErrors || document.Diagnostics.Length != 1)
                throw new InvalidOperationException("Nested preview changed its diagnostic result.");
        }
        Parse();
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
    }
}
