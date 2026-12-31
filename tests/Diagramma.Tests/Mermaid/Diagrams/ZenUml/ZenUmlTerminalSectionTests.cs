using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlTerminalSectionTests {
    [Theory]
    [InlineData("if(ready){Api.read()}", "else", 1, 2)]
    [InlineData("if(ready){Api.read()}", "else if(other)", 1, 2)]
    [InlineData("if(ready){Api.read()}else if(other){Store.load()}", "else", 2, 3)]
    [InlineData("if(ready){Api.read()}else if(other){Store.load()}", "else if(last)", 2, 3)]
    public void TerminalAlternative_PreservesCompletedSectionsAndOriginalRanges(string prefix, string header, int calls, int sections) {
        foreach (string suffix in new[] { "", "  ", "\n", "\r\n", "\r" }) {
            string source = "zenuml\n" + prefix + header + suffix;
            using var parser = new MermaidParserContext();
            using var controlParser = new MermaidParserContext();
            MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
            MermaidDocument control = controlParser.ParseReused("zenuml\n" + prefix + header + " {}", ZenUmlParser.Instance);
            Assert.False(document.HasErrors);
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            Assert.Equal(DiagnosticCode.ZenUmlIncompleteSection, warning.Code);
            Assert.Equal(header, document.Text(warning.Span).ToString());
            Assert.Equal(7 + prefix.Length, warning.Span.Start);
            int callCount = 0;
            ZenUmlStatement frame = default;
            foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
                if (statement.Kind == ZenUmlStatementKind.Fragment) {
                    frame = statement;
                }
                else {
                    Assert.Equal(ZenUmlStatementKind.Sync, statement.Kind);
                    callCount++;
                }
            }
            Assert.Equal(calls, callCount);
            Assert.Equal(prefix + header, frame.Node.Text.ToString());
            var branches = new List<ZenUmlSection>();
            foreach (ZenUmlSection branch in frame.Sections)
                branches.Add(branch);
            Assert.Equal(sections, branches.Count);
            Assert.Equal(header, branches[^1].Node.Text.ToString());
            foreach (ZenUmlStatement unused in branches[^1].Statements)
                Assert.Fail("The incomplete terminal branch must be empty.");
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
    [InlineData("try{Api.read()}catch(error)")]
    [InlineData("try{Api.read()}finally")]
    public void UnsafeTerminalAlternatives_KeepTheirErrors(string body) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        Assert.Null(OrNull.Arrange(document));
    }

    [Fact]
    public void TerminalAlternative_ReusesPooledStorageWithoutAllocating() {
        const string source = "zenuml\nif(ready){Api.read()}else if(other){Store.load()}else\r\n";
        using var parser = new MermaidParserContext();
        void Parse() {
            MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
            if (document.HasErrors || document.Diagnostics.Length != 1)
                throw new InvalidOperationException("Terminal section changed its diagnostic result.");
        }
        Parse();
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
    }
}
