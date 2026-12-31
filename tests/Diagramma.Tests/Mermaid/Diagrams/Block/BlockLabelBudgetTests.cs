using Diagramma.Mermaid.Diagrams;

namespace Diagramma.Tests.Mermaid.Diagrams.Block;

public sealed class BlockLabelBudgetTests {
    [Theory]
    [InlineData("node")]
    [InlineData("arrow")]
    [InlineData("edge")]
    public void DecodedLabels_RespectHostBoundaryAndRetryWithoutDuplicateDiagnostics(string kind) {
        const string encoded = "&#65;&#66;&#67;&#68;";
        string source = Source(kind, encoded);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 3 }));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TextTooLong, error.Code);
            Assert.Contains(encoded, document.Text(error.Span).ToString(), StringComparison.Ordinal);
        }
        foreach (int budget in new[] { 4, 5 }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = budget }));
            Assert.Contains(scene.Parts, part => part.Text == "ABCD");
        }
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [InlineData("node", false)]
    [InlineData("node", true)]
    [InlineData("arrow", false)]
    [InlineData("arrow", true)]
    [InlineData("edge", false)]
    [InlineData("edge", true)]
    public void LongLabels_RenderInPixelsWithoutLosingText(string kind, bool modern) {
        string label = string.Join(' ', Enumerable.Repeat("Readable", 80));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(kind, label));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 600,
        }));
        Assert.Contains(scene.Parts, part => part.Text == label);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("node")]
    [InlineData("arrow")]
    [InlineData("edge")]
    public void CellRendering_RetainsLegacyLabelLimit(string kind) => Assert.False(MermaidDiagram.TryArrangeText(Source(kind, new string('A', MermaidLimits.MaxLabelLength + 1)), out _, new TextLayoutOptions { Width = 100 }));

    [Theory]
    [InlineData("LongIdentifier")]
    [InlineData("LongIdentifier --> B")]
    public void ImplicitIdentifierLabels_UseHostBudget(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("block-beta\n" + body);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 13 }));
        Assert.Equal(DiagnosticCode.TextTooLong, Assert.Single(document.Diagnostics.ToArray()).Code);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 14 }));
        Assert.Contains(scene.Parts, part => part.Text == "LongIdentifier");
    }

    [Theory]
    [InlineData("node")]
    [InlineData("arrow")]
    [InlineData("edge")]
    public void EncodedSourceLongerThanCellLimit_UsesDecodedUtf16Length(string kind) {
        string encoded = string.Concat(Enumerable.Repeat("&#128512;", 65));
        string decoded = string.Concat(Enumerable.Repeat("\U0001F600", 65));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(kind, encoded));
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 129 }));
        Assert.Equal(DiagnosticCode.TextTooLong, Assert.Single(document.Diagnostics.ToArray()).Code);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 130 }));
        Assert.Contains(scene.Parts, part => part.Text == decoded);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static string Source(string kind, string label) => "block-beta\n" + (kind switch {
        "node" => "A[\"" + label + "\"]",
        "arrow" => "A<[\"" + label + "\"]>(down)",
        _ => "A-- \"" + label + "\" -->B",
    });
}
