using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

[Collection(SerialAllocations.Name)]
public sealed class ArchitectureBracketPolicyTests {
    private const string Prefix = "architecture-beta\nservice a(server)[API]\nservice b(database)[Data]\n";

    [Theory]
    [InlineData("service broken(server)[API [literal]")]
    [InlineData("group broken(cloud)[Group [literal]")]
    [InlineData("a:R -[Read [literal]-> L:b")]
    public void UnquotedOpeningBracket_RejectsOnceAndKeepsFollowingStatements(string statement) {
        foreach (string newline in new[] { "\n", "\r\n", "\r" }) {
            string source = (Prefix + statement + "\nservice broken(server)[Recovered]\na:R --> L:b").Replace("\n", newline, StringComparison.Ordinal);
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
            Assert.Contains("[literal]", document.Text(diagnostic.Span).ToString(), StringComparison.Ordinal);
            Assert.Equal(4, document.GetLineColumn(diagnostic.Span.Start).Line);
            int services = 0;
            foreach (ArchitectureService service in document.Descendants<ArchitectureService>()) {
                if (service.Id.SequenceEqual("broken")) {
                    Assert.Equal("Recovered", service.Title.ToString());
                    Assert.Equal(5, service.Node.Line);
                }
                services++;
            }
            Assert.Equal(3, services);
            int edges = 0;
            foreach (ArchitectureEdge edge in document.Descendants<ArchitectureEdge>()) {
                Assert.Equal("a:R --> L:b", edge.Node.Text.ToString());
                edges++;
            }
            Assert.Equal(1, edges);
            Assert.Null(OrNull.Arrange(document));
            Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source), warmup: 256));
        }
    }

    [Theory]
    [InlineData("service x(server)[\"API [literal]\"]", "API [literal]")]
    [InlineData("service x(server)['Owner\\'s [API]']", "Owner's [API]")]
    [InlineData("group g(cloud)[\"Group [literal]\"]", "Group [literal]")]
    [InlineData("a:R -[\"Read [literal]\"]-> L:b", "Read [literal]")]
    [InlineData("service x(server)[API #91;literal#93;]", "API [literal]")]
    [InlineData("service x(server)[\"`**API [literal]**`\"]", "API [literal]")]
    public void QuotedOrEncodedBrackets_RemainReadableAndSourceBacked(string statement, string text) {
        string source = Prefix + statement;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme, Width = 300 }));
            ScenePart part = Assert.Single(scene.Parts, part => part.Text == text);
            Assert.Equal(statement, document.Text(part.SourceSpan!.Value).ToString());
            var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
            // An edge's label is wrapped to its line.
            Assert.Contains(text, string.Join(' ', svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value)), StringComparison.Ordinal);
            Assert.Empty(document.Diagnostics.ToArray());
        }
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source), warmup: 256));
    }
}
