using Diagramma.Layout;
using Diagramma.Mermaid.Parsing;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.Wardley;

/// <summary>
/// The cell drawing is Mermaid 13's plot with a numbered key (diagram-wardley's ascii.ts): each mark at the cell its place rounds to, links across then down to a head, an evolution dotted, then a row per mark, link and evolution. The expected drawings are Mermaid 13's own output for the same source.
/// </summary>
public sealed class WardleyKeyTests {
    private const string Source = "wardley-beta\ntitle Tea\nanchor Customer [0.95, 0.63]\ncomponent Cup [0.79, 0.61]\ncomponent Kettle [0.43, 0.35]\nCustomer -> Cup\nCup -> Kettle\nevolve Kettle 0.62";

    private static string Draw(string source, CellCharset charset = CellCharset.Unicode) {
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 160 }));
        return scene.ToText(charset);
    }

    [Theory]
    [InlineData(CellCharset.Unicode, "Tea\nVisibility\n│\n│                               1\n│                               ▼\n│                 ┌─────────────2\n│                 │\n│                 │\n│                 ▼\n│                 3┄┄┄┄┄┄┄┄┄┄┄┄►4\n│\n│\n│\n│\n│\n└──────────────────────────────────────────────────►\nEvolution\n0%-25%  Genesis\n25%-50%  Custom Built\n50%-75%  Product\n75%-100%  Commodity\n1  [95, 63]  Customer  (anchor)\n2  [79, 61]  Cup  (component)\n3  [43, 35]  Kettle  (component)\n4  [43, 62]  Kettle  (evolution destination)\n1 -> 2\n2 -> 3\nEvolve 3 -> 4")]
    [InlineData(CellCharset.Ascii, "Tea\nVisibility\n|\n|                               1\n|                               v\n|                 +-------------2\n|                 |\n|                 |\n|                 v\n|                 3............>4\n|\n|\n|\n|\n|\n+-------------------------------------------------->\nEvolution\n0%-25%  Genesis\n25%-50%  Custom Built\n50%-75%  Product\n75%-100%  Commodity\n1  [95, 63]  Customer  (anchor)\n2  [79, 61]  Cup  (component)\n3  [43, 35]  Kettle  (component)\n4  [43, 62]  Kettle  (evolution destination)\n1 -> 2\n2 -> 3\nEvolve 3 -> 4")]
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
    public void ALabelOffset_Warns() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("wardley-beta\ncomponent Cup [0.79, 0.61] label [10, 5]");
        Assert.NotNull(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 }));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.AsciiDropped);
        Assert.Equal("Text output has no pixel label offsets; dropped.", warning.Message);
    }
}
