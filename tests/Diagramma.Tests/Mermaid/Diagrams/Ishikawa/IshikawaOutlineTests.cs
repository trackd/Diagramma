using Diagramma.Layout;
using Diagramma.Mermaid.Parsing;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.Ishikawa;

/// <summary>
/// The cell drawing is Mermaid 13's outline of causes (diagram-ishikawa's ascii.ts): the effect in a box, each cause on a branch under it, the front matter title centred above. The expected drawings are Mermaid 13's own output for the same source.
/// </summary>
public sealed class IshikawaOutlineTests {
    private const string Source = "---\ntitle: Blurry photo\n---\nishikawa-beta\nBlurry photo\n  Process\n    Out of focus\n    Shaky hands\n  Equipment\n    Dirty lens";

    private static string Draw(string source, CellCharset charset = CellCharset.Unicode) {
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 160 }));
        return scene.ToText(charset);
    }

    [Theory]
    [InlineData(CellCharset.Unicode, "     Blurry photo\n┌──────────────┐\n│ Blurry photo │\n└─┬────────────┘\n  ├── Process\n  │   ├── Out of focus\n  │   └── Shaky hands\n  └── Equipment\n      └── Dirty lens")]
    [InlineData(CellCharset.Ascii, "     Blurry photo\n+--------------+\n| Blurry photo |\n+-+------------+\n  |-- Process\n  |   |-- Out of focus\n  |   `-- Shaky hands\n  `-- Equipment\n      `-- Dirty lens")]
    public void Drawing_MatchesMermaid(CellCharset charset, string expected) =>
        Assert.Equal(expected, Draw(Source, charset));

    [Fact]
    public void Ascii_IsItsOwnDrawing_InAsciiOnly() {
        string ascii = Draw(Source, CellCharset.Ascii), unicode = Draw(Source);
        Assert.True(System.Text.Ascii.IsValid(ascii));
        Assert.NotEqual(unicode, ascii);
        Assert.Equal(unicode.Split('\n').Length, ascii.Split('\n').Length);
    }

    [Fact]
    public void ALink_IsWrittenAsPlainText_AndWarns() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("ishikawa-beta\nP\n  <a href=\"https://x.y\">docs</a>");
        Assert.NotNull(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 }));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.AsciiDropped);
        Assert.Equal("Text output has no links (<a>): shown as plain text.", warning.Message);
    }
}
