namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4BetaHexStyleTests {
    [Theory]
    [InlineData("#123red")]
    [InlineData("#123abcZ")]
    [InlineData("#123_foo")]
    [InlineData("#11223344z")]
    public void GluedInvalidHex_DropsTheStyleLineWithAWarningAndKeepsTheDiagramRenderable(string value) {
        string source = "c4-beta\nlegend off\nstyle person fill:green\nperson a \"A\"\nstyle person fill:" + value + ", stroke:blue\nperson valid \"Valid\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        var styles = new List<C4BetaStyle>();
        foreach (C4BetaStyle style in document.Descendants<C4BetaStyle>())
            styles.Add(style);
        Assert.Equal(2, styles.Count);
        Assert.True(styles[0].IsValid);
        Assert.False(styles[1].IsValid);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.C4BetaStyleIgnored, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(value, document.Text(diagnostic.Span).ToString());
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(document, new PixelLayoutOptions(), ref title));
        Assert.Equal(2, graph.Boxes.Count);
        Assert.All(graph.Boxes, box => Assert.Equal(0x008000, box.Fill));
        Assert.Equal(source, document.SourceText.ToString());
    }

    [Theory]
    [InlineData("#123 red")]
    [InlineData("#123-foo")]
    public void ASeparatedOrNonWordSuffix_RemainsAnErrorAfterTheReadableHexPrefix(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\nstyle person fill:" + value + "\nperson valid \"Valid\"");
        Assert.True(document.HasErrors);
        foreach (C4BetaStyle style in document.Descendants<C4BetaStyle>()) {
            Assert.True(style.IsValid);
            foreach (C4BetaStyleEntry entry in style.Entries)
                Assert.Equal("#123", entry.Value.ToString());
        }
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.C4BetaStyleIgnored);
    }
}
