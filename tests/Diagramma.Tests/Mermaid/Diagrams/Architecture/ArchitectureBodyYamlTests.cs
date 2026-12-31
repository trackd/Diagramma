using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

public sealed class ArchitectureBodyYamlTests {
    [Theory]
    [InlineData("\n", false)]
    [InlineData("\n", true)]
    [InlineData("\r\n", false)]
    [InlineData("\r\n", true)]
    public void FencedBodyTrivia_DoesNotDeclareNodesOrApplyMetadata(string newline, bool modern) {
        const string control = "architecture-beta\naccTitle: Visible\nservice a(server)[API]\nservice b(database)[Data]\na:R --> L:b";
        const string fence = "---\nservice hidden(server)[Hidden]\naccTitle: Hidden title\nconfig:\n  theme: dark\n---\n";
        string source = control.Replace("service b", fence + "service b", StringComparison.Ordinal).Replace("\n", newline, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        var names = new List<string>();
        foreach (ArchitectureService service in document.Descendants<ArchitectureService>()) {
            names.Add(service.Id.ToString());
            if (service.Id.SequenceEqual("b"))
                Assert.Equal(source.IndexOf("service b", StringComparison.Ordinal), service.Node.Span.Start);
        }
        Assert.Equal(new[] { "a", "b" }, names);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(control, options));
        Assert.Equal("Visible", actual.AccessibleTitle);
        Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
        for (int i = 0; i < 4; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        long allocated = Allocations.Measure(() => context.ParseReused(source));
        document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void FenceText_InsideAQuotedTokenIsNotBodyTrivia() {
        const string source = "architecture-beta\nservice a[\"one\n---\ntwo\n---\nthree\"]\nservice b(server)[B]\na:R --> L:b";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray().Where(static diagnostic => diagnostic.Code != DiagnosticCode.MultilineString));
        int count = 0;
        foreach (ArchitectureService service in document.Descendants<ArchitectureService>()) {
            if (service.Id.SequenceEqual("a"))
                Assert.Equal("one\n---\ntwo\n---\nthree", service.Title.ToString());
            count++;
        }
        Assert.Equal(2, count);
    }

    [Fact]
    public void UnclosedBodyFence_ReportsFailureRatherThanSilentlyAcceptingTheRemainder() {
        const string source = "architecture-beta\nservice a(server)[A]\n---\nhidden content";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        // As in Mermaid, an unclosed `---` is not YAML but dashes, which start no statement.
        Diagnostic diagnostic = document.Diagnostics.ToArray()[0];
        Assert.Equal(DiagnosticCode.UnexpectedToken, diagnostic.Code);
        Assert.Equal(source.IndexOf("---", StringComparison.Ordinal), diagnostic.Span.Start);
    }
}
