using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;
using Diagramma.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

/// <summary>
/// A sequence's or ZenUML's text keeps every message label between two lifelines: the columns part for it, as Mermaid 13 parts them
/// (<c>actorMargins</c> in diagram-sequence's layout/columns.ts), and where there is no room it wraps between words.
/// </summary>
public sealed class SequenceTextColumnTests {
    [Fact]
    public void Label_StandsOnOneLineBetweenItsLifelines() {
        string text = Draw("sequenceDiagram\nAlice->Bob:Hello Bob, how are you?\nBob-->Alice: I am good thanks!", 160);
        Assert.Contains("┆ Hello Bob, how are you? ┆", text, StringComparison.Ordinal);
        Assert.Contains("┆    I am good thanks!    ┆", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Columns_PartOnlyWhereALabelNeedsIt() {
        string row = Row(Draw("sequenceDiagram\nA->>B: a label of some length\nB->>C: ok\nC->>C: x", 160), "┌───┐");
        string[] gaps = row.Trim().Split("┌───┐", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal([20, 6], gaps.Select(gap => gap.Length));
    }

    [Theory]
    [InlineData("sequenceDiagram\nA->>B: validate and persist the submitted record")]
    [InlineData("sequenceDiagram\nparticipant A\nparticipant M\nparticipant B\nA->>B: validate and persist the submitted record\nB->>A: done")]
    [InlineData("zenuml\nA B\nA->B: validate and persist the submitted record")]
    public void NarrowWidth_WrapsBetweenWords(string source) {
        string text = Draw(source, 40);
        foreach (string word in (string[])["validate", "and", "persist", "the", "submitted", "record"])
            Assert.Contains(" " + word, text, StringComparison.Ordinal);
        Assert.True(Widest(text) <= 40);
        Assert.Equal(0, Broken(text));
    }

    [Fact]
    public void WordWiderThanTheWidth_WidensTheDrawing() {
        const string Word = "supercalifragilisticexpialidocious_and_more";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("sequenceDiagram\nA->>B: " + Word);
        string text = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 30 })!.ToText(CellCharset.Unicode);
        Assert.Contains("┆ " + Word + " ┆", text, StringComparison.Ordinal);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.CellsTooWide);
    }

    [Fact]
    public void WordWiderThanEveryWidth_IsCutAndStillDrawn() {
        string text = Draw("sequenceDiagram\nA->>B: " + new string('w', 500), 80);
        Assert.Equal(500, text.Count(static c => c == 'w'));
    }

    [Fact]
    public void WordCut_GoesOnOnTheNextRowsWithEveryLetterInOrder() {
        string word = string.Concat(Enumerable.Range(100, 170));
        string text = Draw("sequenceDiagram\nA->>B: " + word, 80);
        string[] rows = [.. text.Split('\n').Where(static row => row.Any(char.IsAsciiDigit)).Select(static row => row.Trim(' ', '┆'))];
        Assert.True(rows.Length > 1);
        Assert.Equal(word, string.Concat(rows));
        Assert.Equal(0, Broken(text));
    }

    [Theory]
    [InlineData(8, 480)]
    [InlineData(12, 480)]
    public void DrawingTooLongForLabelsBetweenLifelines_RunsThemOverInsteadOfBeingRefused(int boxes, int messages) {
        var source = new System.Text.StringBuilder("sequenceDiagram\n");
        for (int i = 0; i < boxes; i++)
            source.Append(System.Globalization.CultureInfo.InvariantCulture, $"box g{i}\nparticipant P{i}\nend\n");
        for (int i = 0; i < messages; i++)
            source.Append(System.Globalization.CultureInfo.InvariantCulture, $"P{i % boxes}->>P{(i % 3 == 0 ? i : i + 5) % boxes}: words {i}\n");
        string text = Draw(source.ToString(), 160);
        Assert.Equal(messages, text.Split("words ").Length - 1);
        Assert.True(Widest(text) <= 160);
    }

    [Fact]
    public void NoteBesideTheLastOfALongDrawing_KeepsItsWordsWhole() {
        var source = new System.Text.StringBuilder("sequenceDiagram\n");
        for (int i = 0; i < 11; i++)
            source.Append(System.Globalization.CultureInfo.InvariantCulture, $"participant P{i}\n");
        source.Append("note right of P10: a confirmation\n");
        for (int i = 0; i < 400; i++)
            source.Append(System.Globalization.CultureInfo.InvariantCulture, $"P{i % 10}->>P{(i % 10) + 1}: validate and store the order of the customer {i}\n");
        string text = MermaidDiagram.ArrangeText(source.ToString(), new TextLayoutOptions { Width = 120 }).ToText(CellCharset.Unicode);
        // It was one letter wide, at the width asked for.
        Assert.Contains("confirmation", text, StringComparison.Ordinal);
        Assert.Contains("validate and store the order of the customer 390", text, StringComparison.Ordinal);
    }

    [Fact]
    public void LabelsBesideManyBars_ClearEachBar() {
        // The bars of one participant open and close inside one another, on both sides of a message.
        string text = Draw("sequenceDiagram\nA->>+B: one\nA->>+B: two\nA->>+B: three\nB-->>-A: four\nB->>+A: five\nA-->>-B: six\nB-->>-A: seven\nB-->>-A: eight\nA->>B: nine", 160);
        Assert.Equal(0, Broken(text));
        foreach (string word in (string[])["one", "two", "three", "four", "five", "six", "seven", "eight", "nine"])
            Assert.Matches($"[ ]{word}[ ]", text);
    }

    [Fact]
    public void MessagePastAnother_KeepsItsLabelOffTheLifelineBetween() {
        string text = Draw("sequenceDiagram\nparticipant A\nparticipant B\nparticipant C\nA->>C: over there\nC-->>A: and back again", 160);
        Assert.Equal(0, Broken(text));
        Assert.Contains("├─", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Label_StandsClearOfActivationBars() {
        string text = Draw("sequenceDiagram\nA->>+B: go\nB->>+B: again\nB->>A: from inside the bars\nA->>B: to the bars\nB-->>-A: x\nB-->>-A: y", 160);
        Assert.Contains("┆ from inside the bars │", text, StringComparison.Ordinal);
        Assert.Contains("││││", Row(text, "to the bars"), StringComparison.Ordinal);
    }

    [Fact]
    public void Box_WidensForItsLastMembersOwnMessageAndKeepsLabelsOffItsSide() {
        string text = Draw("sequenceDiagram\nbox Team\nparticipant A\nend\nparticipant B\nA->>A: think about it\nA->>B: tell", 160);
        Assert.Matches("┆ think about it │", text);
        Assert.Matches("┆ +│ tell +┆", text);
    }

    [Fact]
    public void LongDrawing_ComesCloserTogetherInsteadOfBeingRefused() {
        var source = new System.Text.StringBuilder("sequenceDiagram\n");
        for (int i = 0; i < 420; i++)
            source.Append(i % 2 == 0 ? "A->>B: " : "B->>C: ").AppendJoin(' ', Enumerable.Repeat("message", 13)).Append('\n');
        string text = Draw(source.ToString(), 240);
        Assert.Equal(5460, text.Split("message").Length - 1);
        Assert.True((long)Widest(text) * text.Split('\n').Length <= 262_144);
    }

    private static string Draw(string source, int width) => MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = width }).ToText(CellCharset.Unicode);
    private static string Row(string text, string holding) => text.Split('\n').First(row => row.Contains(holding, StringComparison.Ordinal));
    private static int Widest(string text) => text.Split('\n').Max(static row => TerminalCells.Measure(row));

    /// <summary>The rows in which a lifeline that runs above and below a row has something else in it that is no line, bar or head.</summary>
    private static int Broken(string text) {
        string[] rows = text.Split('\n');
        int broken = 0;
        for (int y = 1; y < rows.Length - 1; y++) {
            for (int x = 0; x < rows[y].Length; x++)
                broken += At(y - 1, x) == '┆' && At(y + 1, x) == '┆' && (rows[y][x] == ' ' || char.IsLetterOrDigit(rows[y][x])) ? 1 : 0;
        }
        return broken;

        char At(int y, int x) => x < rows[y].Length ? rows[y][x] : ' ';
    }

    /// <summary>
    /// Short names stand in boxes of their own width where boxes as wide as the longest name push the drawing past the width asked for:
    /// 6 participants with one name of 20 cells fit 100 columns. Where the drawing fits, the boxes stay equal.
    /// </summary>
    [Fact]
    public void HeadersAsWideAsTheirNames_WhereEqualOnesDoNotFit() {
        const string source = "sequenceDiagram\nparticipant A as Long name 0 as Users\nparticipant B\nparticipant C\nparticipant D\nparticipant E\nparticipant F\nA->>B: one\nE->>F: two";
        TextScene narrow = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 100 })!, wide = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 200 })!;
        Assert.InRange(narrow.Width, 1, 100);
        Assert.Contains("┌───┐", narrow.ToText(CellCharset.Unicode), StringComparison.Ordinal);
        Assert.DoesNotContain("┌───┐", wide.ToText(CellCharset.Unicode), StringComparison.Ordinal);
    }

    /// <summary>The headers under a group's label are wide enough together for the label, in their own widths too.</summary>
    [Fact]
    public void HeadersOfAGroup_HoldItsLabelInTheirOwnWidths() {
        string text = MermaidDiagram.ArrangeText("sequenceDiagram\nbox Payment provider\nparticipant B\nend\nparticipant A as Long name 0 as Users\nparticipant C\nparticipant D\nparticipant E\nA->>B: one", new TextLayoutOptions { Width = 90 })!.ToText(CellCharset.Unicode);
        Assert.Contains("Payment provider", text, StringComparison.Ordinal);
        Assert.Contains("┌───┐", text, StringComparison.Ordinal);
    }
}
