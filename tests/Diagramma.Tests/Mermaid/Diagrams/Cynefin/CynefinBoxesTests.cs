using Diagramma.Layout;
using Diagramma.Mermaid.Parsing;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.Cynefin;

/// <summary>
/// The cell drawing is Mermaid 13's (diagram-cynefin's ascii.ts): the four domains as boxes in pairs with confusion between them, then a row per transition. ASCII writes each arrow <c>-&gt;</c>, so its boxes are wider. The expected drawings are Mermaid 13's own output for the same source.
/// </summary>
public sealed class CynefinBoxesTests {
    private const string Source = "cynefin-beta\ntitle Decisions\nclear \"Routine\"\ncomplex \"Experiment\"\nconfusion \"Investigate\"\ncomplex --> clear: \"Learn\"";

    private static string Draw(string source, CellCharset charset = CellCharset.Unicode) {
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 160 }));
        return scene.ToText(charset);
    }

    [Theory]
    [InlineData(CellCharset.Unicode, "Decisions\n┌──────────────────────────────┬──────────────────────────────┐\n│           Complex            │         Complicated          │\n│   Probe → Sense → Respond    │  Sense → Analyse → Respond   │\n│      Emergent Practices      │        Good Practices        │\n│          Experiment          │                              │\n└───────────────────────┬──────┴──────┬───────────────────────┘\n                        │  Confusion  │\n                        │  Disorder   │\n                        │ Investigate │\n┌───────────────────────┴──────┬──────┴───────────────────────┐\n│           Chaotic            │            Clear             │\n│    Act → Sense → Respond     │ Sense → Categorise → Respond │\n│       Novel Practices        │        Best Practices        │\n│                              │           Routine            │\n└──────────────────────────────┴──────────────────────────────┘\nComplex → Clear  Learn")]
    [InlineData(CellCharset.Ascii, "Decisions\n+--------------------------------+--------------------------------+\n|            Complex             |          Complicated           |\n|   Probe -> Sense -> Respond    |  Sense -> Analyse -> Respond   |\n|       Emergent Practices       |         Good Practices         |\n|           Experiment           |                                |\n+-------------------------+------+------+-------------------------+\n                          |  Confusion  |\n                          |  Disorder   |\n                          | Investigate |\n+-------------------------+------+------+-------------------------+\n|            Chaotic             |             Clear              |\n|    Act -> Sense -> Respond     | Sense -> Categorise -> Respond |\n|        Novel Practices         |         Best Practices         |\n|                                |            Routine             |\n+--------------------------------+--------------------------------+\nComplex -> Clear  Learn")]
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
    public void AnAccessibleTitle_Warns() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("cynefin-beta\naccTitle: Map\ncomplex \"x\"");
        Assert.NotNull(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 }));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.AsciiDropped);
        Assert.Equal("Text output has no accTitle and accDescr; dropped.", warning.Message);
    }
}
