using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

/// <summary>
/// The text drawing heads a block with its keyword and its guard in brackets (alt [ok]; par for par_over), and a later section (else, and, option) with its guard alone, as Mermaid 13's text does; a section with no guard has only the dashed rule.
/// </summary>
public sealed class SequenceGuardTextTests {
    private const string Source = "sequenceDiagram\nA->>B: Hi\nalt ok\nB-->>A: yes\nelse bad\nB-->>A: no\nend\npar_over both\nA->>B: x\nand\nB->>A: y\nend";

    [Theory]
    [InlineData(CellCharset.Unicode, "   ┌───┐      ┌───┐\n   │ A │      │ B │\n   └───┘      └───┘\n     ┆          ┆\n     ┆          ┆\n     ┆    Hi    ┆\n     ├──────────▶\n     ┆          ┆\n ┌──────────────────┐\n │alt [ok]      ┆   │\n │   ┆          ┆   │\n │   ┆   yes    ┆   │\n │   ◀┄┄┄┄┄┄┄┄┄┄┤   │\n │   ┆          ┆   │\n │┄┄┄┼┄┄┄┄┄┄┄┄┄┄┼┄┄┄│\n │[bad]         ┆   │\n │   ┆          ┆   │\n │   ┆    no    ┆   │\n │   ◀┄┄┄┄┄┄┄┄┄┄┤   │\n │   ┆          ┆   │\n └──────────────────┘\n     ┆          ┆\n ┌──────────────────┐\n │par [both]    ┆   │\n │   ┆          ┆   │\n │   ┆    x     ┆   │\n │   ├──────────▶   │\n │   ┆          ┆   │\n │┄┄┄┼┄┄┄┄┄┄┄┄┄┄┼┄┄┄│\n │   ┆          ┆   │\n │   ┆          ┆   │\n │   ┆    y     ┆   │\n │   ◀──────────┤   │\n │   ┆          ┆   │\n └──────────────────┘\n     ┆          ┆\n     ┆          ┆\n   ┌───┐      ┌───┐\n   │ A │      │ B │\n   └───┘      └───┘")]
    [InlineData(CellCharset.Ascii, "   +---+      +---+\n   | A |      | B |\n   +---+      +---+\n     :          :\n     :          :\n     :    Hi    :\n     +---------->\n     :          :\n +------------------+\n |alt [ok]      :   |\n |   :          :   |\n |   :   yes    :   |\n |   <..........+   |\n |   :          :   |\n |...+..........+...|\n |[bad]         :   |\n |   :          :   |\n |   :    no    :   |\n |   <..........+   |\n |   :          :   |\n +------------------+\n     :          :\n +------------------+\n |par [both]    :   |\n |   :          :   |\n |   :    x     :   |\n |   +---------->   |\n |   :          :   |\n |...+..........+...|\n |   :          :   |\n |   :          :   |\n |   :    y     :   |\n |   <----------+   |\n |   :          :   |\n +------------------+\n     :          :\n     :          :\n   +---+      +---+\n   | A |      | B |\n   +---+      +---+")]
    public void Drawing_IsPinned(CellCharset charset, string expected) =>
        Assert.Equal(expected, MermaidDiagram.ArrangeText(Source, new TextLayoutOptions { Width = 160 }).ToText(charset));

    /// <summary>A box round participants that stand apart frames those between them, as in the SVG.</summary>
    [Fact]
    public void BoxOfParticipantsApart_FramesThoseBetweenThem() => Assert.Equal(
        "┌─────────────────────────────┐\n│            Queue            │\n│                             │\n│ ┌───┐      ┌───┐      ┌───┐ │\n│ │ C │      │ B │      │ D │ │",
        FirstRows("sequenceDiagram\nC->>B: x\nbox transparent Queue\nparticipant C\nparticipant D\nend", 5));

    /// <summary>Where one name is too long for every column to be as wide, each box has its own width, as Mermaid 13's text.</summary>
    [Fact]
    public void LongName_LeavesTheOtherBoxesTheirWidth() => Assert.Equal(
        "┌─────────────────────────────────────────────────────────────────────────────┐      ┌───┐      ┌───┐\n│A name that is a good deal longer than the others are, long enough to fill it│      │ B │      │ C │\n└─────────────────────────────────────────────────────────────────────────────┘      └───┘      └───┘",
        FirstRows("sequenceDiagram\nparticipant A as A name that is a good deal longer than the others are, long enough to fill it\nparticipant B\nparticipant C\nA->>B: x", 3));

    private static string FirstRows(string source, int rows) =>
        string.Join('\n', MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 160 }).ToText(CellCharset.Unicode).Split('\n').Take(rows).Select(static row => row.Length > 2 ? row[2..] : row));
}
