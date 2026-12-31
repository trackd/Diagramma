using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Conformance;

[Collection(SerialImaging.Name)]
public sealed class ComparisonCorpusTests {
    private static string[] Fixtures() =>
        Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Comparison"), "*.mmd");

    [Fact]
    public void Corpus_CoversEveryBuiltInParserAndSwimlanes() {
        string[] sources = Fixtures().Select(File.ReadAllText).ToArray();
        foreach (IDiagramParser parser in MermaidPipeline.Default.Parsers)
            Assert.True(sources.Any(source => parser.CanParse(source.Split('\n')[0].AsSpan().Trim())), $"No fixture for {parser.GetType().Name}");
        Assert.Contains(sources, source => source.StartsWith("swimlane-beta", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Corpus_RendersValidSvgWithoutErrors(bool mermaid13) {
        using var context = new MermaidParserContext();
        foreach (string file in Fixtures()) {
            MermaidDocument document = context.ParseReused(File.ReadAllText(file));
            PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions {
                DefaultTheme = mermaid13 ? DiagramTheme.Default : DiagramTheme.Classic,
                Now = new DateTime(2026, 1, 7),
            });
            string diagnostics = string.Join(", ", document.Diagnostics.ToArray().Select(diagnostic => $"{diagnostic.Severity}: {diagnostic.Code}"));
            Assert.True(scene is not null && !document.HasErrors, $"{Path.GetFileName(file)}: {diagnostics}");
            DiagnosticCode[] expected = Path.GetFileName(file) switch {
                "eventmodeling-rich.mmd" => [DiagnosticCode.EventModelingInvalidSource],
                "agentflow-shape-fallbacks.mmd" => [DiagnosticCode.AgentflowShapeUnsupported, DiagnosticCode.AgentflowShapeUnsupported, DiagnosticCode.AgentflowShapeRemoved],
                "agentflow-label-values.mmd" => [DiagnosticCode.AgentflowNodeDataCoerced, DiagnosticCode.AgentflowNodeDataCoerced],
                // `labelType: text` and `string` are plain: Mermaid 13 draws their marks and warns MARKDOWN_NOT_READ once.
                "agentflow-label-types.mmd" => [DiagnosticCode.AgentflowNodeDataCoerced, DiagnosticCode.MarkdownNotRead],
                "agentflow-collections.mmd" => [DiagnosticCode.AgentflowNodeDataCoerced, DiagnosticCode.AgentflowNodeDataCoerced],
                "agentflow-reserved.mmd" => [DiagnosticCode.AgentflowReservedId],
                "json-duplicates.mmd" => [DiagnosticCode.DuplicateDataKey, DiagnosticCode.DuplicateDataKey],
                "yaml-grammar-key-aliases.mmd" => [DiagnosticCode.DuplicateDataKey],
                // `<span class="s">` in a section name: Mermaid 13 shows it as written and warns HTML_NOT_RENDERED once.
                "journey-label-reading.mmd" or "timeline-label-reading.mmd" => [DiagnosticCode.HtmlNotRendered],
                // A metadata label is plain unless it is a markdown string or says `labelType: markdown`: Mermaid 13 draws its marks
                // and warns MARKDOWN_NOT_READ once.
                "agentflow-rich-labels.mmd" or "agentflow-bullets.mmd" or "agentflow-label-boundaries.mmd" or "agentflow-label-wraps.mmd"
                    => [DiagnosticCode.MarkdownNotRead],
                _ => [],
            };
            Assert.True(expected.SequenceEqual(document.Diagnostics.ToArray().Select(diagnostic => diagnostic.Code)), $"{Path.GetFileName(file)}: {diagnostics}");
            XElement root = XDocument.Parse(SvgEncoder.EncodeToString(scene!, new RasterOptions())).Root!;
            Assert.Equal(XName.Get("svg", "http://www.w3.org/2000/svg"), root.Name);
        }
    }
}
