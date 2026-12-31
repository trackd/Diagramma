using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

[Collection(SerialAllocations.Name)]
public sealed class ArchitectureNewlineTests {
    internal const string Source = "architecture-beta\naccTitle: Services\ngroup g(cloud)[\"Platform\ncore\"]\nservice a \"API\nicon\"[\"Receive\nrequests\"] in g\n---\nservice hidden\naccTitle: Hidden\n---\nservice b(database)[Data]\na:R -[\"Read\nrecords\"]-> L:b\nalign row a b";

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void LogicalNewlines_KeepTheSameDiagramAndOriginalRanges(string newline) {
        string source = Source.Replace("\n", newline, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        int services = 0;
        foreach (ArchitectureService service in document.Descendants<ArchitectureService>()) {
            Assert.NotEqual("hidden", service.Id.ToString());
            if (service.Id.SequenceEqual("b")) {
                Assert.Equal(12, service.Node.Line);
                Assert.Equal(1, service.Node.Column);
                Assert.Equal(source.IndexOf("service b", StringComparison.Ordinal), service.Node.Span.Start);
            }
            services++;
        }
        Assert.Equal(2, services);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            var options = new PixelLayoutOptions { DefaultTheme = theme, Width = 300 };
            PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
            PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Source, options));
            Assert.Equal("Services", actual.AccessibleTitle);
            Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
            Assert.Equal(expected.Parts.Select(part => (part.Kind, part.Id, part.Text, part.From, part.To, part.Directed)),
                actual.Parts.Select(part => (part.Kind, part.Id, part.Text, part.From, part.To, part.Directed)));
        }
        int checksum = 0;
        void Read() {
            MermaidDocument parsed = context.ParseReused(source);
            foreach (SyntaxNode node in parsed.Descendants<SyntaxNode>())
                checksum += node.Line + node.Column;
        }
        Assert.Equal(0, Allocations.Measure(Read, warmup: 256));
        Assert.True(checksum > 0);
    }

    [Fact]
    public void BareCarriageReturn_DoesNotAttachTheNextLinesLabelToThePriorService() {
        const string source = "architecture-beta\nservice b(database)\r[Data]\nservice c(server)[Recovered]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal("[Data]", document.Text(diagnostic.Span).ToString());
        Assert.Equal((3, 1), document.GetLineColumn(diagnostic.Span.Start));
        var ids = new List<string>();
        foreach (ArchitectureService service in document.Descendants<ArchitectureService>()) {
            ids.Add(service.Id.ToString());
            if (service.Id.SequenceEqual("b"))
                Assert.False(service.HasTitle);
        }
        Assert.Equal(new[] { "b", "c" }, ids);
    }

    [Fact]
    public void MixedLineEndings_CountCrLfOnceAndResetTheSourceMapOnReuse() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("architecture-beta\rservice a\r\nservice b\nservice c\r");
        Assert.False(document.HasErrors);
        Assert.Equal((2, 1), document.GetLineColumn(18));
        Assert.Equal((3, 1), document.GetLineColumn(29));
        Assert.Equal((4, 1), document.GetLineColumn(39));
        Assert.Equal((5, 1), document.GetLineColumn(document.SourceText.Length));
        document = context.ParseReused("architecture-beta\nservice z");
        Assert.Equal((2, 1), document.GetLineColumn(18));
    }
}
