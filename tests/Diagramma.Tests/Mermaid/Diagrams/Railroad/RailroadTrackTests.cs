using Diagramma.Layout;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid.Parsing;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.Railroad;

/// <summary>
/// The cell drawing is Mermaid 13's (diagram-railroad's ascii.ts and layout/cells.ts): the pixel layout on cell lengths, track joining in tees and turning in rounded corners, terminals rounded (<c>/ \</c> in ASCII), nonterminals square and specials dotted. The expected drawings are Mermaid 13's own output for the same source.
/// </summary>
public sealed class RailroadTrackTests {
    private const string Source = "railroad-ebnf-beta\nrule = \"a\", [ b ], { c } | ? d ? ;";

    private static string Draw(string source, CellCharset charset = CellCharset.Unicode) {
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 160 }));
        return scene.ToText(charset);
    }

    [Theory]
    [InlineData(CellCharset.Unicode, "                  ╭─────╮   ╭─────╮\n                  │     │   │     │\n           ╭───╮  │┌───┐│   │┌───┐│\n          ╭┤ a ├──┴┤ b ├┴───┼┤ c ├┼─╮\n          │╰───╯   └───┘    │└───┘│ │\n          │                 │     │ │\n          │                 ╰─────╯ │\n          │                         │\nrule = ●──┤                         ├──●\n          │                         │\n          │        ┌┄┄┄┄┄┄┄┐        │\n          ╰────────┤ ? d ? ├────────╯\n                   └┄┄┄┄┄┄┄┘")]
    [InlineData(CellCharset.Ascii, "                  +-----+   +-----+\n                  |     |   |     |\n           /---\\  |+---+|   |+---+|\n          ++ a +--++ b ++---++ c ++-+\n          |\\---/   +---+    |+---+| |\n          |                 |     | |\n          |                 +-----+ |\n          |                         |\nrule = o--+                         +--o\n          |                         |\n          |        +.......+        |\n          +--------+ ? d ? +--------+\n                   +.......+")]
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
        MermaidDocument document = context.Parse("railroad-ebnf-beta\naccTitle: Grammar\nr = \"x\" ;");
        Assert.NotNull(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 }));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.AsciiDropped);
        Assert.Equal("Text output has no accTitle and accDescr; dropped.", warning.Message);
    }

    [Theory]
    [InlineData("default", "#1f2240")]
    [InlineData("dark", "#b9b7b7")]
    [InlineData("classic", "#000021")]
    public void TerminalText_IsTheThemesSecondaryText(string theme, string colour) {
        // Mermaid 13.0.0 railroadTerminalTextColor: secondaryTextColor.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse($"---\nconfig:\n  theme: {theme}\n---\nrailroad-ebnf-beta\na = \"x\" ;");
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13 }));
        Assert.Contains($"fill=\"{colour}\">x</text>", Diagramma.Imaging.SvgEncoder.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
    }

    // A terminal's and a nonterminal's fill and stroke as 13.0.0 resolves them (diagram-railroad theme/table.ts).
    [Theory]
    [InlineData("default", "#ffffde", "#adadad", "#f0f1fe", "#6a6fdc")]
    [InlineData("dark", "#3d4181", "#2f2f2f", "#23254a", "#8a8ff5")]
    [InlineData("redux", "#ffffde", "#adadad", "#ffffff", "#28253d")]
    [InlineData("redux-dark", "#38383e", "#2f2f2f", "#111113", "#cccccc")]
    [InlineData("neo", "#ffffde", "#b3b3b3", "#ffffff", "#b3b3b3")]
    [InlineData("neo-dark", "#584343", "#6c6d6d", "#2a2020", "#cccccc")]
    public void NamedThemes_PaintTheirTerminals(string theme, string fill, string stroke, string nonTerminalFill, string nonTerminalStroke) {
        string svg = SvgEncoder.EncodeToString(MermaidDiagram.Arrange("%%{init: {\"theme\": \"" + theme + "\"}}%%\nrailroad-beta\na = sequence(terminal(\"x\"), nonterminal(\"y\")) ;",
            new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13 }), new RasterOptions());
        foreach (string paint in new[] { $"fill=\"{fill}\"", $"stroke=\"{stroke}\"", $"fill=\"{nonTerminalFill}\"", $"stroke=\"{nonTerminalStroke}\"" })
            Assert.Contains(paint, svg, StringComparison.Ordinal);
    }

    /// <summary>
    /// A branch nearer to a choice's track than two arcs moves out with all beyond it (diagram-railroad layout/layout.ts pxGuard), so the way
    /// around the last one does not run into the branch above it: 13.0.0 draws 229 by 202 px.
    /// </summary>
    [Fact]
    public void BranchCloseToTheTrack_MovesOutForItsBend() {
        PixelScene scene = MermaidDiagram.Arrange("railroad-peg-beta\ne <- (!((expr)+) / \"Audit\" / ((\"Login\"))?) ;\n", new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13 });
        Assert.Equal((230, 203), scene.GetSize());
    }

    /// <summary>A break in a description breaks its line, and one in a string is a blank.</summary>
    [Fact]
    public void Description_KeepsItsBreak() {
        XElement svg = XDocument.Parse(SvgEncoder.EncodeToString(MermaidDiagram.Arrange("railroad-ebnf-beta\ne = ? x<br>y ?, \"p\\nq\" ;\n", new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13 }), new RasterOptions())).Root!;
        Assert.Equal(["e =", "? x", "y ?", "p q"], svg.Descendants().Where(static element => element.Name.LocalName == "text").Select(static element => element.Value));
    }
}
