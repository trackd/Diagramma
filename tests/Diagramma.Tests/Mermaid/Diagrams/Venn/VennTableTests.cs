using Diagramma.Layout;
using Diagramma.Mermaid.Parsing;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.Venn;

/// <summary>
/// The cell drawing is Mermaid 13's table of regions (diagram-venn's ascii.ts): a row per set and overlap with a mark under each set it holds, its size (a default one so marked) and its text. The expected drawings are Mermaid 13's own output for the same source.
/// </summary>
public sealed class VennTableTests {
    private const string Source = "venn-beta\n  title Pets\n  set A[\"Cats\"]: 3\n  set B[\"Dogs\"]\n  union A,B[\"Both\"]\n    text purrs";

    private static string Draw(string source, CellCharset charset = CellCharset.Unicode) {
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 160 }));
        return scene.ToText(charset);
    }

    [Theory]
    [InlineData(CellCharset.Unicode, "Pets\nRegion  A  B  Size           Text\nCats    ●     3\nDogs       ●  10 (default)\nBoth    ●  ●  2.5 (default)  purrs")]
    [InlineData(CellCharset.Ascii, "Pets\nRegion  A  B  Size           Text\nCats    x     3\nDogs       x  10 (default)\nBoth    x  x  2.5 (default)  purrs")]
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
    public void AStyle_Warns() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("venn-beta\n  set A\n  style A fill:#f00");
        Assert.NotNull(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 }));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.AsciiDropped);
        Assert.Equal("Text output has no support for some visual styling; dropped.", warning.Message);
    }
}
