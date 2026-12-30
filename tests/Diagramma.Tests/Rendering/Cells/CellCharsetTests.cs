using Diagramma.Layout;
using Diagramma.Rendering;
using Diagramma.Text;

namespace Diagramma.Tests.Rendering.Cells;

/// <summary>
/// The cell drawing's two charsets, edge ends and strokes, and word wrap, as Mermaid 13's text output draws them
/// (<c>render(..., { format: 'ascii' })</c>, <c>ascii.charset</c>).
/// </summary>
public sealed class CellCharsetTests {
    private static readonly string[] Sources = [
        "flowchart LR\n A{Decision} ==> B((Circle)) -.-> C[(Db)] --o D --x E\n B --- F[[Sub]]",
        "flowchart TD\n subgraph one\n A o--o B\n end\n B x--x C\n C <==> D",
        "sequenceDiagram\n Alice->>Bob: Hello\n Bob-->>Alice: Hi",
        "classDiagram\n Animal <|-- Duck\n Duck *-- Leg\n Leg o-- Tail",
        "stateDiagram-v2\n [*] --> Still\n Still --> [*]",
        "erDiagram\n CUSTOMER ||--o{ ORDER : places",
        "pie title Pets\n \"Dogs\" : 386\n \"Cats\" : 85",
        "gantt\n title A\n dateFormat YYYY-MM-DD\n section S\n Task :a1, 2024-01-01, 30d",
        "gitGraph\n commit\n branch dev\n commit\n checkout main\n merge dev",
        "journey\n title Day\n section Work\n Code: 5: Me",
        "quadrantChart\n x-axis Low --> High\n y-axis Low --> High\n A: [0.3, 0.6]",
        "xychart-beta\n x-axis [a, b]\n bar [1, 2]",
        "mindmap\n root\n  child",
        "timeline\n 2020 : one",
        "block-beta\n columns 2\n A B",
        "packet-beta\n 0-15: \"Source\"",
        "kanban\n todo\n  t1[Write]",
        "sankey-beta\n A,B,10",
        "treemap-beta\n \"Root\"\n  \"Leaf\": 10",
        "radar-beta\n axis a, b, c\n curve x{1, 2, 3}",
        "requirementDiagram\n requirement r {\n id: 1\n }",
        "C4Context\n Person(a, \"A\")",
        "architecture-beta\n service db(database)[Db]",
    ];

    public static TheoryData<string> Diagrams() => new(Sources);

    [Theory]
    [MemberData(nameof(Diagrams))]
    public void Ascii_HasNoCharacterAboveTildeOutsideLabelText(string source) {
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 240 });
        string unicode = scene.ToText(CellCharset.Unicode);
        string ascii = scene.ToText(CellCharset.Ascii);
        Assert.Equal(unicode.Length, ascii.Length);
        Assert.Equal(CellCharset.Unicode, scene.Charset);
        Assert.Same(unicode, scene.ToText());
        // Every character above U+007E is inside a label that is text, at the same place as in the Unicode drawing.
        int row = 0, column = 0;
        for (int offset = 0; offset < ascii.Length;) {
            if (ascii[offset] == '\n') {
                row++;
                column = 0;
                offset++;
                continue;
            }
            int length = TerminalCells.NextClusterLength(ascii.AsSpan(offset));
            if (ascii.AsSpan(offset, length).ContainsAnyExceptInRange('\0', '~')) {
                Assert.True(scene.Labels.ToArray().Any(label => label.Y == row && column >= label.X
                    && column < label.X + TerminalCells.Measure(label.Text) && !CellGlyphsForTests.IsMark(label.Text)),
                    $"'{ascii.Substring(offset, length)}' at row {row}, column {column} is not label text:\n{ascii}");
            }
            column += TerminalCells.Measure(ascii.AsSpan(offset, length));
            offset += length;
        }
    }

    [Fact]
    public void Ascii_KeepsLabelTextAsWritten() {
        TextScene scene = MermaidDiagram.ArrangeText("flowchart LR\n A[Café ─ │] --> B[日本]");
        string ascii = scene.ToText(CellCharset.Ascii);
        Assert.Contains("Café ─ │", ascii, StringComparison.Ordinal);
        Assert.Contains("日本", ascii, StringComparison.Ordinal);
        Assert.Contains("+", ascii, StringComparison.Ordinal);
        Assert.DoesNotContain("┌", ascii, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("---\nconfig:\n  ascii:\n    charset: ascii\n---\nflowchart LR\n A --> B", CellCharset.Ascii)]
    [InlineData("%%{init: {\"ascii\": {\"charset\": \"ascii\"}}}%%\nflowchart LR\n A --> B", CellCharset.Ascii)]
    [InlineData("%%{init: {\"ascii\": {\"charset\": \"unicode\"}}}%%\nflowchart LR\n A --> B", CellCharset.Unicode)]
    [InlineData("%%{init: {\"ascii\": {\"charset\": \"other\"}}}%%\nflowchart LR\n A --> B", CellCharset.Unicode)]
    [InlineData("flowchart LR\n A --> B", CellCharset.Unicode)]
    public void Charset_FollowsTheSourceConfiguration(string source, CellCharset expected) {
        TextScene scene = MermaidDiagram.ArrangeText(source);
        Assert.Equal(expected, scene.Charset);
        Assert.Equal(scene.ToText(expected), scene.ToText());
        // An explicit charset wins over the source's.
        Assert.DoesNotContain("─", scene.ToText(CellCharset.Ascii), StringComparison.Ordinal);
        Assert.Contains("─", scene.ToText(CellCharset.Unicode), StringComparison.Ordinal);
    }

    [Fact]
    public void Charset_ReachesTheFluentBuilder() {
        var builder = MermaidDiagram.Flowchart(Diagramma.Mermaid.Syntax.DiagramDirection.LeftToRight).Raw("A ==> B");
        Assert.Contains("=", builder.ToText(80, CellCharset.Ascii), StringComparison.Ordinal);
        Assert.Contains("━", builder.ToText(80), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("A ==> B", "━▶│", "=>|")]
    [InlineData("A -.-> B", "┄▶│", ".>|")]
    [InlineData("A --o B", "─●│", "-o|")]
    [InlineData("A --x B", "─✕│", "-x|")]
    public void EdgeEnds_AndStrokes_AreDrawnInBothCharsets(string edge, string unicode, string ascii) {
        TextScene scene = MermaidDiagram.ArrangeText("flowchart LR\n " + edge);
        Assert.Contains(unicode, scene.ToText(CellCharset.Unicode), StringComparison.Ordinal);
        Assert.Contains(ascii, scene.ToText(CellCharset.Ascii), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("This is a rather long label that should wrap somewhere around here", new[] { "This is a", "rather long", "label that", "should wrap", "somewhere", "around here" })]
    [InlineData("Supercalifragilisticexpialidocious_is_long", new[] { "Supercalifragil", "isticexpialidoc", "ious_is_long" })]
    public void NodeLabels_WrapBetweenWordsAtMermaidsWidth(string label, string[] lines) {
        // Mermaid 13 wraps flowchart labels at wrappingWidth 120 px, 15 cells; a word longer than that is split.
        TextScene scene = MermaidDiagram.ArrangeText($"flowchart TD\n A[{label}]");
        Assert.Equal(lines, scene.Labels.ToArray().OrderBy(l => l.Y).Select(l => l.Text.Trim()));
    }

    [Theory]
    [InlineData("flowchart TD\n A -->|a label that is longer than one row of text| B")]
    [InlineData("flowchart LR\n A -->|a label that is longer than one row of text| B")]
    [InlineData("flowchart TD\n A -->|first line<br>second line| B")]
    public void EdgeLabels_WrapAtMermaidsEdgeWrapIntoRowsOfAGap(string source) {
        // Mermaid 13's text profile wraps edge labels at edgeWrap, 25 cells, and centres the rows on the edge.
        TextScene scene = MermaidDiagram.ArrangeText(source);
        SceneLabel[] rows = [.. scene.Labels.ToArray().Where(l => l.Text.Contains("line") || l.Text.Contains("label") || l.Text.Contains("text")).OrderBy(l => l.Y)];
        Assert.Equal(2, rows.Length);
        Assert.Equal(rows[0].Y + 1, rows[1].Y);
        Assert.All(rows, row => Assert.InRange(TerminalCells.Measure(row.Text), 1, 25));
        // The rows are centred on one another, and the edge is drawn whole round them.
        Assert.InRange(Math.Abs((2 * rows[0].X) + TerminalCells.Measure(rows[0].Text) - (2 * rows[1].X) - TerminalCells.Measure(rows[1].Text)), 0, 1);
        Assert.Single(scene.Links.ToArray());
    }

    [Theory]
    [InlineData("alpha beta gamma", 10, new[] { "alpha beta", "gamma" })]
    [InlineData("alpha   beta", 6, new[] { "alpha", "beta" })]
    [InlineData("abcdefghij", 4, new[] { "abcd", "efgh", "ij" })]
    [InlineData("ab 日本語", 5, new[] { "ab", "日本", "語" })]
    public void Wrap_BreaksBetweenWordsAndSplitsOnlyLongWords(string text, int width, string[] lines) {
        var wrapped = new List<string>();
        Assert.True(Diagramma.Mermaid.Parsing.Tokens.SyntaxReader.Wrap(text, width, wrapped));
        Assert.Equal(lines, wrapped);
    }

    /// <summary>The library's mark test, restated: a label of one drawing glyph is a mark, not text.</summary>
    private static class CellGlyphsForTests {
        internal static bool IsMark(string text) => text.Length == 1 && text[0] > '~'
            && (text[0] is >= '\u2500' and <= '\u25ff' or '✕' or '★' or >= '\u2190' and <= '\u21ff');
    }
}
