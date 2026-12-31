using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlParentEofPreviewTests {
    [Theory]
    [MemberData(nameof(ZenUmlTerminalFragmentTests.Headers), MemberType = typeof(ZenUmlTerminalFragmentTests))]
    [InlineData("if(ready){Api.read()}else")]
    [InlineData("if(ready){Api.read()}else if(other)")]
    public void TerminalHeader_PreservesEstablishedParentsAndCompletedCalls(string body) {
        foreach (bool deep in new[] { false, true }) {
            string prefix = deep ? "Owner.run(){Store.open(){if(outer){" : "Owner.run(){Before.read()\n";
            int openings = deep ? 3 : 1;
            string caller = deep ? "Store" : "Owner";
            foreach (string whitespace in new[] { "", "  ", "\n", "\r\n", "\r" }) {
                string source = "zenuml\n" + prefix + body + whitespace;
                using var parser = new MermaidParserContext();
                using var controlParser = new MermaidParserContext();
                MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
                MermaidDocument control = controlParser.ParseReused(source + " {}" + new string('}', openings), ZenUmlParser.Instance);
                Assert.False(document.HasErrors);
                Assert.Equal(openings + 1, document.Diagnostics.Length);
                bool alternative = body.Contains("}else", StringComparison.Ordinal);
                string header = alternative ? body[(body.IndexOf("}else", StringComparison.Ordinal) + 1)..] : body;
                Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code != DiagnosticCode.ZenUmlUnclosedBlock);
                Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
                Assert.Equal(alternative ? DiagnosticCode.ZenUmlIncompleteSection : DiagnosticCode.ZenUmlIncompleteFragment, warning.Code);
                Assert.Equal(header, document.Text(warning.Span).ToString());
                Assert.Equal(source.IndexOf(header, 7 + prefix.Length, StringComparison.Ordinal), warning.Span.Start);
                foreach (Diagnostic diagnostic in document.Diagnostics) {
                    Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
                    if (diagnostic.Code == DiagnosticCode.ZenUmlUnclosedBlock)
                        Assert.Equal("{", document.Text(diagnostic.Span).ToString());
                }
                int calls = 0;
                foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
                    Assert.InRange(statement.Node.Span.Start, 7, source.Length);
                    Assert.InRange(statement.Node.Span.End, statement.Node.Span.Start, source.Length);
                    if (statement.Kind != ZenUmlStatementKind.Sync)
                        continue;
                    calls++;
                    if (statement.To.GetNameText() is "Api" or "Before")
                        Assert.Equal(caller, statement.From.GetNameText());
                }
                Assert.Equal(alternative ? 3 : 2, calls);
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
    }

    [Theory]
    [InlineData("loop \"Read orders\"")]
    [InlineData("if(ready){Api.read()}else if(other)")]
    public void NestedTerminalHeaders_ReparseWithoutAllocating(string body) {
        string source = "zenuml\nOwner.run(){Store.open(){if(outer){" + body + "\r\n";
        using var parser = new MermaidParserContext();
        void Parse() {
            MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
            if (document.HasErrors || document.Diagnostics.Length != 4)
                throw new InvalidOperationException("Nested terminal preview changed its diagnostics.");
        }
        Parse();
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
    }
}
