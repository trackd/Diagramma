using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid;

/// <summary>Lines in the text meet the figure they join, and boxes, block arrows and notes are drawn as whole outlines.</summary>
public sealed class TextFigureTests {
    private static string[] Draw(string source, int width = 100) => MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = width }).ToText(CellCharset.Unicode).Split('\n');

    /// <summary>C4 boxes that no relation ranks stand in Mermaid 13's rows: four elements, two boundaries, or as the diagram says.</summary>
    [Theory]
    [InlineData("", 4)]
    [InlineData("UpdateLayoutConfig($c4ShapeInRow=\"2\")", 2)]
    [InlineData("UpdateLayoutConfig(3)", 3)]
    [InlineData("Rel(a, b, \"uses\")", 5)]
    public void C4WithoutRelations_HasMermaidsRows(string last, int inRow) {
        string[] lines = Draw("C4Context\nPerson(a, \"One\")\nPerson(b, \"Two\")\nPerson(c, \"Six\")\nPerson(d, \"Ten\")\nPerson(e, \"Red\")\nPerson(f, \"Tan\")\n" + last);
        string first = System.Array.Find(lines, static line => line.Contains("One"))!;
        Assert.Equal(inRow, new[] { "One", "Two", "Six", "Ten", "Red", "Tan" }.Count(first.Contains));
    }

    /// <summary>A composite whose title is empty has one row over its states, as one whose title is in its border.</summary>
    [Fact]
    public void AnEmptyCompositeTitle_TakesNoRow() {
        string[] empty = Draw("stateDiagram-v2\nstate \" \" as A {\nb --> c\n}"), named = Draw("stateDiagram-v2\nstate \"N\" as A {\nb --> c\n}");
        Assert.Equal(named.Length, empty.Length);
        Assert.Equal(System.Array.FindIndex(named, static line => line.Contains('b')), System.Array.FindIndex(empty, static line => line.Contains('b')));
    }

    /// <summary>Mermaid 13's <c>ascii.maxWidth</c> narrows a text drawing, never widens it, and a value that is no number of columns is left.</summary>
    [Theory]
    [InlineData("30", 100, 30)]
    [InlineData("30.9", 100, 30)]
    [InlineData("1", 100, 8)]
    [InlineData("200", 100, 100)]
    [InlineData("0", 100, 100)]
    [InlineData("\"30\"", 100, 100)]
    [InlineData("200", 30, 30)]
    public void AsciiMaxWidth_IsTheMostColumns(string value, int width, int drawn) {
        const string chain = "flowchart LR\nA[one] --> B[two] --> C[three] --> D[four] --> E[five] --> F[six]";
        string[] lines = Draw("%%{init: {\"ascii\": {\"maxWidth\": " + value + "}}}%%\n" + chain, width);
        Assert.Equal(Draw(chain, drawn), lines);
    }

    private const string Roomy = "%%{init: {\"ascii\": {\"padding\": \"roomy\"}}}%%\n";

    /// <summary>Mermaid 13's <c>ascii.padding: roomy</c>: a blank row above and below a box's words, and a line between an outline's rows.</summary>
    [Theory]
    [InlineData("flowchart TD\nA", "┌───┐\n│   │\n│ A │\n│   │\n└───┘")]
    [InlineData("flowchart TD\nsubgraph s\nA\nend", "│   │\n│ A │\n│   │")]
    [InlineData("erDiagram\nA", "│   │\n│ A │\n│   │")]
    [InlineData("mindmap\n root\n  a\n   b\n  c", "root\n│\n├── a\n│   │\n│   └── b\n│\n└── c")]
    [InlineData("treeView-beta\n\"r\"\n  \"a\"\n  \"b\"\n\"s\"", "r\n│\n├── a\n│\n└── b\n\ns")]
    public void RoomyPadding_IsMermaids(string source, string block) => AssertHas(Draw(Roomy + source), block.Split('\n'));

    /// <summary>Five cells between two boxes, for two; a state diagram stays as it is, as in Mermaid 13; and any other value is no setting.</summary>
    [Fact]
    public void RoomyPadding_WidensTheGaps() {
        const string Pair = "flowchart TD\nA\nB", State = "stateDiagram-v2\n[*] --> a\na --> b";
        AssertHas(Draw(Roomy + Pair), "│ A │     │ B │");
        AssertHas(Draw(Pair), "│ A │  │ B │");
        Assert.Equal(Draw(State), Draw(Roomy + State));
        Assert.Equal(Draw(Pair), Draw(Roomy.Replace("roomy", "wide", StringComparison.Ordinal) + Pair));
    }

    /// <summary>A drawing that the room would make too wide is drawn without it, with no other diagnostics.</summary>
    [Fact]
    public void RoomyPadding_GivesWayToTheWidth() {
        const string Row = "flowchart TD\nA --> B & C & D & E";
        Assert.Equal(Draw(Row, 26), Draw(Roomy + Row, 26));
        Assert.True(Draw(Roomy + Row).Max(static line => line.Length) > 26);
    }

    private static void AssertHas(string[] rows, params string[] block) {
        for (int y = 0; y + block.Length <= rows.Length; y++) {
            for (int x = rows[y].IndexOf(block[0], StringComparison.Ordinal); x >= 0; x = rows[y].IndexOf(block[0], x + 1, StringComparison.Ordinal)) {
                int row = 1;
                while (row < block.Length && rows[y + row].Length >= x && rows[y + row].AsSpan(x).StartsWith(block[row], StringComparison.Ordinal))
                    row++;
                if (row == block.Length)
                    return;
            }
        }
        Assert.Fail($"Missing\n{string.Join('\n', block)}\nin\n{string.Join('\n', rows)}");
    }

    [Fact]
    public void StartAndEndStates_AreSmallBoxesTheirLinesMeet() {
        string[] rows = Draw("stateDiagram-v2\n[*] --> Ready\nReady --> [*]");
        AssertHas(rows, "╭─╮", "│●│", "╰─╯", " │");
        AssertHas(rows, " ▼", "╭─╮", "│◉│", "╰─╯");
    }

    [Fact]
    public void LinesAcross_MeetStartAndEndStates() {
        string[] rows = Draw("stateDiagram-v2\ndirection LR\n[*] --> Ready\nReady --> [*]");
        Assert.Contains(rows, row => row.Contains("│●│──", StringComparison.Ordinal) && row.Contains("▶│◉│", StringComparison.Ordinal));
    }

    [Fact]
    public void LinesOfAnActor_MeetItsFigureOrItsName() {
        string[] rows = Draw("usecase-beta\nactor User\nUser --> Login\nUser --> Logout\nUser --> Register");
        AssertHas(rows, "O──", "|\\", " \\──", "er──");
    }

    [Theory]
    [InlineData("flowchart LR\na[/Slanted/] --> b", "╱──")]
    [InlineData("flowchart LR\na --> b((Round))", "─▶│ Round │")]
    public void LinesOfSlantedAndRoundNodes_MeetTheirSides(string source, string joined) =>
        Assert.Contains(Draw(source), row => row.Contains(joined, StringComparison.Ordinal));

    [Theory]
    [InlineData("right, down", false, true, false, true)]
    [InlineData("x", false, false, true, true)]
    [InlineData("up, left", true, false, true, false)]
    [InlineData("y", true, true, false, false)]
    [InlineData("right", false, false, false, true)]
    public void BlockArrow_IsABoxWithAHeadInEachSideItNames(string sides, bool up, bool down, bool left, bool right) {
        string[] rows = Draw($"block\na<[\"Next\"]>({sides})", 40);
        int middle = Array.FindIndex(rows, row => row.Contains("Next", StringComparison.Ordinal));
        string text = rows[middle].Trim();
        Assert.Equal((left ? '◀' : '│', right ? '▶' : '│'), (text[0], text[^1]));
        Assert.Equal((up, down), (rows[middle - 1].Contains('▲'), rows[middle + 1].Contains('▼')));
        Assert.StartsWith("┌", rows[middle - 1].Trim(), StringComparison.Ordinal);
        Assert.EndsWith("┘", rows[middle + 1].TrimEnd(), StringComparison.Ordinal);
    }

    [Fact]
    public void PacketFields_JoinWhereTheyShareASide() {
        string[] rows = Draw("packet\n0-7: \"a\"\n8-15: \"b\"\n16-31: \"c\"");
        Assert.Equal((1, 2, 1), Corners(rows[0], '┌', '┬', '┐'));
        Assert.Equal((1, 2, 1), Corners(rows[4], '└', '┴', '┘'));

        static (int, int, int) Corners(string row, char first, char joint, char last) =>
            (row.Count(value => value == first), row.Count(value => value == joint), row.Count(value => value == last));
    }

    [Theory]
    [InlineData("right of A")]
    [InlineData("left of B")]
    public void NoteBetweenParticipants_PartsThemForItsLine(string side) {
        string[] rows = Draw($"sequenceDiagram\nparticipant A\nparticipant B\nnote {side}: a note in between the two of them");
        Assert.Contains(rows, row => row.Trim() == "┆ │a note in between the two of them│ ┆");
    }

    [Fact]
    public void NoteBetweenParticipants_WrapsBetweenWordsWhereThereIsNoRoom() {
        string[] rows = Draw("sequenceDiagram\nparticipant A\nparticipant B\nnote right of A: a note in between the two of them that is longer than the drawing is wide", 60);
        string words = string.Join(' ', rows.Where(row => row.Split('│').Length == 3 && row.Contains('┆')).Select(row => row.Split('│')[1].Trim()));
        Assert.Equal("a note in between the two of them that is longer than the drawing is wide", words);
        Assert.All(rows, row => Assert.True(row.TrimEnd().Length <= 60));
    }

    [Fact]
    public void NoteBesideAGroupsMember_StandsInTheGroup() {
        string[] rows = Draw("sequenceDiagram\nbox One\nparticipant A\nend\nbox Two\nparticipant B\nend\nnote left of A: first of all\nnote right of A: second here\nnote left of B: third of these\nnote right of B: the last", 160);
        // A row of a note crosses the four sides of the two groups, each outside the note.
        foreach (string note in new[] { "first of all", "second here", "third of these", "the last" }) {
            string row = rows.Single(row => row.Contains(note, StringComparison.Ordinal));
            Assert.Equal(6, row.Count(value => value == '│'));
            Assert.Contains("│" + note + "│", row, StringComparison.Ordinal);
        }
        Assert.Contains(rows, row => row.Trim().StartsWith("│ │first of all│ ┆", StringComparison.Ordinal));
        Assert.Contains(rows, row => row.Trim().EndsWith("┆ │the last│ │", StringComparison.Ordinal));
    }

    [Fact]
    public void ZenUmlComment_HasLinesOfFortyCells() {
        string[] rows = Draw("zenuml\nA\nB\n// use @return or the annotator on an async message\nA->B: x");
        Assert.Contains(rows, row => row.Contains("│use @return or the annotator on an async│", StringComparison.Ordinal));
        Assert.Contains(rows, row => row.Contains("│                message                 │", StringComparison.Ordinal));
    }

    [Fact]
    public void BlankZenUmlComment_HasNoBox() =>
        Assert.Equal(Draw("zenuml\nClient->Api: Read"), Draw("zenuml\n//\nClient->Api: Read"));
}
