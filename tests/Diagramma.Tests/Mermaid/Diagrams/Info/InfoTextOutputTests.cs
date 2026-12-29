using Diagramma.Layout;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.Info;

/// <summary>
/// Info text output: Mermaid 13 writes the one line <c>v&lt;version&gt;</c> (diagram-info's ascii.ts), the same in both charsets and
/// without a title. Diagramma writes its own version there, as its SVG does (a deliberate difference).
/// </summary>
public sealed class InfoTextOutputTests {
    private static readonly string Version = "v" + typeof(MermaidDiagram).Assembly.GetName().Version!.ToString(3);

    [Theory]
    [InlineData("info", CellCharset.Unicode)]
    [InlineData("info", CellCharset.Ascii)]
    [InlineData("info showInfo", CellCharset.Unicode)]
    [InlineData("---\ntitle: Ignored\n---\ninfo", CellCharset.Ascii)]
    public void Info_IsTheVersionLine(string source, CellCharset charset) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.False(document.HasErrors);
        Assert.Equal(Version, Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 })).ToText(charset));
    }
}
