using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

[Collection(SerialAllocations.Name)]
public sealed class ArchitectureBodyYamlPolicyTests {
    private const string Prefix = "architecture-beta\naccTitle: Visible\nservice a(server)[API]\n";
    private const string Suffix = "service b(database)[Data]\na:R -[Read]-> L:b";
    private const string Hidden = "description: |\n  ---\n  service hidden(server)[Hidden]\naccTitle: Hidden\n";

    [Theory]
    [InlineData("", "")]
    [InlineData("  ", "")]
    [InlineData("\t", "")]
    [InlineData("", "  ")]
    [InlineData("  ", "  ")]
    [InlineData("\t", "\t")]
    public void IndentedOpenersAndDataFences_KeepBodyContentHidden(string opening, string trailing) {
        foreach (string newline in new[] { "\n", "\r\n", "\r" }) {
            string source = (Prefix + opening + "---\n" + Hidden + "---" + trailing + "\n" + Suffix).Replace("\n", newline, StringComparison.Ordinal);
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            Assert.False(document.HasErrors);
            AssertVisibleNodes(document);
            foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
                var options = new PixelLayoutOptions { DefaultTheme = theme, Width = 300 };
                PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                PixelScene control = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Prefix + Suffix, options));
                Assert.Equal("Visible", scene.AccessibleTitle);
                Assert.Equal(SvgEncoder.EncodeToString(control, new RasterOptions()), SvgEncoder.EncodeToString(scene, new RasterOptions()));
                ScenePart part = Assert.Single(scene.Parts, part => part.Id == "b");
                Assert.Equal("service b(database)[Data]", document.Text(part.SourceSpan!.Value).ToString());
            }
            Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source), warmup: 256));
        }
    }

    [Theory]
    [InlineData("  ")]
    [InlineData("\t")]
    public void IndentedClosingMarker_DoesNotCloseOrExecuteBodyContent(string indentation) {
        foreach (string newline in new[] { "\n", "\r\n", "\r" }) {
            string source = (Prefix + "---\nservice hidden\n" + indentation + "---\n" + Suffix).Replace("\n", newline, StringComparison.Ordinal);
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            // As in Mermaid, an indented `---` closes nothing: both dash lines are errors, and the services between them are read.
            Diagnostic diagnostic = document.Diagnostics.ToArray()[0];
            Assert.Equal(DiagnosticCode.UnexpectedToken, diagnostic.Code);
            Assert.Equal(source.IndexOf("---", StringComparison.Ordinal), diagnostic.Span.Start);
            Assert.Null(OrNull.Arrange(document));
            Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source), warmup: 256));
            document = context.ParseReused(Prefix + Suffix);
            Assert.False(document.HasErrors);
            AssertVisibleNodes(document);
        }
    }

    private static void AssertVisibleNodes(MermaidDocument document) {
        var ids = new List<string>();
        foreach (ArchitectureService service in document.Descendants<ArchitectureService>())
            ids.Add(service.Id.ToString());
        Assert.Equal(new[] { "a", "b" }, ids);
        int titles = 0;
        foreach (SyntaxNode node in document.Descendants<SyntaxNode>()) {
            if (node.Kind != SyntaxKind.AccessibleTitle)
                continue;
            Assert.Equal("accTitle: Visible", node.Text.ToString());
            titles++;
        }
        Assert.Equal(1, titles);
    }
}
