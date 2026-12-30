using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Parsing.Labels;

/// <summary>Labels and message heads the SVG draws that text output refused.</summary>
public sealed class TextLabelTests {
    /// <summary>
    /// A subgraph's title stands in its top border, a blank each side (<c>drawFrames</c> in Mermaid 13's shared/ascii/graph.ts), beside a
    /// link that crosses there, and never under it: the link runs straight on to its box.
    /// </summary>
    [Theory]
    [InlineData("flowchart TD\nsubgraph S[My group]\nA --> B\nend", "┌─+ My group ─*┐")]
    [InlineData("flowchart TD\nsubgraph S[My group]\nA --> B\nend\nC --> A", "┌─+ My group ─*┼─+┐")]
    [InlineData("flowchart LR\nsubgraph S[My group]\nA --> B\nend\nC --> A", "┌─+ My group ─+┐")]
    [InlineData("classDiagram\nnamespace Company.Engineering.Backend {\nclass X\n}", "┌─+ Company.Engineering.Backend|┌─+ Backend ─+┐")]
    [InlineData("flowchart TD\nsubgraph S[Company.Engineering.Backend]\nA --> B\nend\nC --> A", "┌─+ Company.Engineering.Backend ─*┼─+┐")]
    public void FrameTitle_StandsInTheBorderBesideItsLinks(string source, string border) =>
        Assert.Matches(border, Draw(source).ToText(CellCharset.Unicode));

    /// <summary>A frame has room beside its title only for a link that comes in at the top: one that leaves at the bottom takes none.</summary>
    [Theory]
    [InlineData("A --> C", 20)]
    [InlineData("C --> A", 25)]
    public void FrameTitle_TakesRoomOnlyForALinkThroughIt(string link, int most) =>
        Assert.InRange(Draw("flowchart TD\nsubgraph S[My group]\nA --> B\nend\n" + link).Width, 1, most);

    /// <summary>A box is as wide as the longest row of its wrapped label, as in Mermaid 13, not as the limit it wraps at.</summary>
    [Fact]
    public void WrappedLabel_HasABoxAsWideAsItsRows() =>
        Assert.Contains("│ operation │", Draw("flowchart TD\nA[Manual operation]").ToText(CellCharset.Unicode), StringComparison.Ordinal);

    /// <summary>Frames as wide as their titles do not make a drawing wider than asked: the titles then stand on rows inside.</summary>
    [Fact]
    public void FrameTitles_KeepNoDrawingFromFitting() {
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText("agentflow-beta TB\nflow first[\"First\"]\na[\"a\"]\nend\nflow second[\"Second\"]\nb[\"b\"]\nend\nflow third[\"Third\"]\nc[\"c\"]\nend", new TextLayoutOptions { Width = 40 }));
        Assert.InRange(scene.Width, 1, 40);
        Assert.Contains("Second", scene.ToText(CellCharset.Unicode), StringComparison.Ordinal);
    }

    /// <summary>A title the links leave no room in the border keeps a row of its own, whole: Mermaid 13 draws the links through its letters.</summary>
    [Fact]
    public void FrameTitleWithNoRoomInTheBorder_IsStillWhole() {
        string text = Draw("flowchart TD\nsubgraph S[Quite a long title]\nA\nB\nC\nD\nend\nE --> A\nE --> B\nE --> C\nE --> D\nF --> A\nF --> B\nF --> C\nF --> D").ToText(CellCharset.Unicode);
        Assert.Contains("Quite a long title", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(@"A-|\B: x", "─⇀", "->")]
    [InlineData("A-|/B: x", "─⇁", "->")]
    [InlineData(@"A--\\B: x", "┄⇀", ".>")]
    [InlineData("A--//B: x", "┄⇁", ".>")]
    // A head at the sender is turned back along the line: its top half has the barb down.
    [InlineData("A/|-B: x", "↽─", "<-")]
    [InlineData(@"A\|-B: x", "↼─", "<-")]
    [InlineData("A//-B: x", "↽─", "<-")]
    [InlineData(@"A\\-B: x", "↼─", "<-")]
    public void SequenceHalfHeads_AreHarpoons(string message, string unicode, string ascii) {
        string source = "sequenceDiagram\nparticipant A\nparticipant B\n" + message;
        TextScene scene = Draw(source);
        Assert.Contains(unicode, scene.ToText(CellCharset.Unicode), StringComparison.Ordinal);
        Assert.Contains(ascii, scene.ToText(CellCharset.Ascii), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(@"B-|\A: x", "↼─")]
    [InlineData("B/|-A: x", "─⇁")]
    [InlineData(@"A-|\A: x", "↼─")]
    public void SequenceHalfHeads_PointTheWayTheMessageGoes(string message, string expected) =>
        Assert.Contains(expected, Draw("sequenceDiagram\nparticipant A\nparticipant B\n" + message).ToText(CellCharset.Unicode), StringComparison.Ordinal);

    // Mermaid 13's own text for each line (headGlyph and ARROW_HEADS in diagram-sequence), its head on the receiver's lifeline here. The
    // sender's end joins its lifeline and a receiver without a head does not, so a line without heads still says who sent it.
    [Theory]
    [InlineData("A->B: r", "├──────────┆", "+----------:")]
    [InlineData("A-->B: r", "├┄┄┄┄┄┄┄┄┄┄┆", "+..........:")]
    [InlineData("A->>B: r", "├──────────▶", "+---------->")]
    [InlineData("A-->>B: r", "├┄┄┄┄┄┄┄┄┄┄▶", "+..........>")]
    [InlineData("A<<->>B: r", "├◀─────────▶", "+<--------->")]
    [InlineData("A<<-->>B: r", "├◀┄┄┄┄┄┄┄┄┄▶", "+<.........>")]
    [InlineData("A-xB: r", "├──────────✕", "+----------x")]
    [InlineData("A--xB: r", "├┄┄┄┄┄┄┄┄┄┄✕", "+..........x")]
    [InlineData("A-)B: r", "├──────────)", "+----------)")]
    [InlineData("A--)B: r", "├┄┄┄┄┄┄┄┄┄┄)", "+..........)")]
    [InlineData("A/|--B: r", "├↽┄┄┄┄┄┄┄┄┄┆", "+<.........:")]
    [InlineData("B->A: r", "┆──────────┤", ":----------+")]
    [InlineData("B-->A: r", "┆┄┄┄┄┄┄┄┄┄┄┤", ":..........+")]
    [InlineData("B->>A: r", "◀──────────┤", "<----------+")]
    [InlineData("B<<->>A: r", "◀─────────▶┤", "<--------->+")]
    [InlineData("B-xA: r", "✕──────────┤", "x----------+")]
    [InlineData("B-)A: r", "(──────────┤", "(----------+")]
    [InlineData("B--)A: r", "(┄┄┄┄┄┄┄┄┄┄┤", "(..........+")]
    [InlineData("A()->>B: r", "●──────────▶", "o---------->")]
    [InlineData("A->>()B: r", "├─────────▶●", "+--------->o")]
    [InlineData("A()->()B: r", "●──────────●", "o----------o")]
    [InlineData("A->A: r", "├──┐ ┆──┘", "+--+ :--+")]
    [InlineData("A-->A: r", "├┄┄┐ ┆┄┄┘", "+..+ :..+")]
    [InlineData("A->>A: r", "├──┐ ◀──┘", "+--+ <--+")]
    [InlineData("A<<->>A: r", "├◀─┐ ◀──┘", "+<-+ <--+")]
    [InlineData("A-)A: r", "├──┐ (──┘", "+--+ (--+")]
    [InlineData("A()->>()A: r", "●──┐ ●◀─┘", "o--+ o<-+")]
    public void SequenceMessages_CarryTheHeadsMermaid13sTextDraws(string message, string unicode, string ascii) {
        TextScene scene = Draw("sequenceDiagram\nparticipant A\nparticipant B\n" + message);
        foreach ((string rows, CellCharset charset) in (ReadOnlySpan<(string, CellCharset)>)[(unicode, CellCharset.Unicode), (ascii, CellCharset.Ascii)]) {
            string text = scene.ToText(charset);
            foreach (string row in rows.Split(' '))
                Assert.Contains(text.Split('\n'), line => line.Contains(row, StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData("A->B: r", "├──────────)", "+----------)")]
    [InlineData("B->A: r", "(──────────┤", "(----------+")]
    [InlineData("A->A: r", "(──┘", "(--+")]
    [InlineData("A->B.r()", "├─────────▶─┐", "+--------->-+")]
    [InlineData("A->B.r() { return z }", "◀┄┄┄┄┄┄┄┄┄│ │", "<.........| |")]
    public void ZenUmlMessages_CarryTheHeadsMermaid13sTextDraws(string message, string unicode, string ascii) {
        TextScene scene = Draw("zenuml\nA B\n" + message);
        Assert.Contains(unicode, scene.ToText(CellCharset.Unicode), StringComparison.Ordinal);
        Assert.Contains(ascii, scene.ToText(CellCharset.Ascii), StringComparison.Ordinal);
    }

    // Mermaid 13's own text for each: a C4 relation is a solid line (diagram-c4's ascii/draw.ts), a requirement's containment is marked
    // at what contains with no head at the other end, a generalization ends in a hollow triangle, and a block's circle and cross are ends.
    // A mark of more than one cell in ASCII stands over the line.
    [Theory]
    [InlineData("C4Context\nPerson(a, \"A\")\nPerson(b, \"B\")\nRel_R(a, b, \"x\")", "│── x ─▶│", "|-- x ->|")]
    [InlineData("C4Context\nPerson(a, \"A\")\nPerson(b, \"B\")\nRel(a, b, \"x\", $type=\"birel\")", "▲\n     │\n", "^\n     |\n")]
    [InlineData("C4Context\nPerson(a, \"A\")\nPerson(b, \"B\")\nRel(a, b, \"x\")\nUpdateRelStyle(a, b, $type=\"birel\")", "▲\n     │\n", "^\n     |\n")]
    [InlineData("requirementDiagram\ndirection LR\nrequirement a {\nid: 1\n}\nelement b {\n}\na - contains -> b", "⊕─── <<contains>> ─", "(+)- <<contains>> -")]
    [InlineData("requirementDiagram\nrequirement a {\nid: 1\n}\nelement b {\n}\na - contains -> b", " ⊕", "(+)")]
    [InlineData("requirementDiagram\ndirection LR\nrequirement a {\nid: 1\n}\nelement b {\n}\na - copies -> b", " <<copies>> ┄┄┄▶│", " <<copies>> ...>|")]
    [InlineData("usecase-beta\nA --|> B", "────▷(", "---|>(")]
    [InlineData("usecase-beta\ndirection RL\nA --|> B", ")◁────", ")<|---")]
    [InlineData("usecase-beta\ndirection TB\nA --|> B", "▽", "v")]
    [InlineData("usecase-beta\nA --> B", "─────▶(", "----->(")]
    [InlineData("usecase-beta\nsystemBoundary \"S\"\nA\nend\nZ --|> A", "┼──▷( A )", "+-|>( A )")]
    [InlineData("erDiagram\nV }o--|| B : V", "┬─┘\n  V\n", "+-+\n  v\n")]
    [InlineData("block\n  a --o b", "───●│", "---o|")]
    [InlineData("block\n  a --x b", "───✕│", "---x|")]
    [InlineData("block\n  a --> b", "───▶│", "--->|")]
    public void Relations_CarryTheHeadsAndLinesMermaid13sTextDraws(string source, string unicode, string ascii) {
        TextScene scene = Draw(source);
        Assert.Contains(unicode, scene.ToText(CellCharset.Unicode), StringComparison.Ordinal);
        Assert.Contains(ascii, scene.ToText(CellCharset.Ascii), StringComparison.Ordinal);
    }

    [Fact]
    public void WideAsciiMarks_StandOnlyOverTheirOwnLine() {
        // Down a line the bar is a cell before the head; a containment has nothing at the end that is contained.
        Assert.Contains("  -\n  v\n", Draw("usecase-beta\ndirection TB\nA --|> B").ToText(CellCharset.Ascii), StringComparison.Ordinal);
        TextScene contains = Draw("requirementDiagram\nrequirement a {\nid: 1\n}\nelement b {\n}\na - contains -> b");
        Assert.DoesNotContain("▼", contains.ToText(CellCharset.Unicode), StringComparison.Ordinal);
        Assert.Equal(RelationKind.Composition, contains.Links.Span[0].Relation);
        // A class diagram writes its inheritance in one cell, and a label that is such a glyph is text.
        Assert.DoesNotContain("|>", Draw("classDiagram\nA <|-- B").ToText(CellCharset.Ascii), StringComparison.Ordinal);
        Assert.Contains("⊕", Draw("flowchart LR\nA[\"⊕\"] --> B").ToText(CellCharset.Ascii), StringComparison.Ordinal);
        // The mark is a label, so that a raster draws it.
        Assert.Contains(contains.Labels.ToArray(), label => label.Text == "⊕");
    }

    [Theory]
    [InlineData("sequenceDiagram\nparticipant A\nparticipant B as Two<br/>lines", "│     │      │ Two │", "│  A  │      │lines│")]
    [InlineData("sequenceDiagram\nparticipant A\nparticipant B as One<br/>two<br/>three", "│  A  │      │ two │", "│     │      │three│")]
    public void SequenceNames_OfOneLine_StandLevelWithTheSecondOfTwo(string source, string above, string below) {
        // Mermaid 13's text (diagram-sequence's ascii/draw.ts), over the lifelines and under them.
        string[] rows = Draw(source + "\nA->>B: x").ToText(CellCharset.Unicode).Split('\n');
        int head = Array.FindIndex(rows, row => row.Contains(above, StringComparison.Ordinal)), foot = Array.FindLastIndex(rows, row => row.Contains(above, StringComparison.Ordinal));
        Assert.True(head >= 0 && foot > head);
        Assert.Contains(below, rows[head + 1], StringComparison.Ordinal);
        Assert.Contains(below, rows[foot + 1], StringComparison.Ordinal);
    }

    // Mermaid 13's text wraps at sequence.width, 19 cells at least, less two on each side: 15.
    [Theory]
    [InlineData("%%{wrap}%%\nsequenceDiagram\nparticipant A as One two three four five", "│One two three│\n│  four five  │")]
    [InlineData("---\nconfig:\n  wrap: true\n---\nsequenceDiagram\nparticipant A as Processing service", "│Processing│\n│ service  │")]
    [InlineData("---\nconfig:\n  sequence:\n    wrap: true\n    width: 200\n---\nsequenceDiagram\nparticipant A as Processing service", "│Processing service│")]
    [InlineData("sequenceDiagram\nA->>B: wrap:one two three four five", "┆ one two three ┆\n┆   four five   ┆\n├───────────────▶")]
    [InlineData("sequenceDiagram\nA->>A: wrap:one two three four", "┆ one two three\n┆ four")]
    [InlineData("sequenceDiagram\nNote over A: wrap:one two three four", "│one two three│\n│    four     │")]
    [InlineData("sequenceDiagram\nNote right of A: wrap:one two three four", "│one two three│\n┆ │    four     │")]
    [InlineData("sequenceDiagram\nNote left of A: wrap:one two three four", "│one two three│ ┆\n│    four     │ ┆")]
    public void SequenceWrap_BreaksLinesAsMermaid13sTextDoes(string source, string expected) {
        string[] rows = Array.ConvertAll(Draw(source).ToText(CellCharset.Unicode).Split('\n'), row => row.Trim());
        Assert.Contains(expected, string.Join('\n', rows), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("A", "^ *│one two three four five│ +┆ +┆")]
    [InlineData("B", "┆ +│one two three four five│ +┆")]
    [InlineData("C", "┆ +┆ +│one two three four five│")]
    public void NoteOverOneParticipant_IsAsWideAsItsTextAndClearOfTheNeighbours(string over, string expected) {
        // It was as wide as the participant's box, and broke inside words. Over a neighbour's lifeline it would read as a note over both.
        string text = Draw($"sequenceDiagram\nparticipant A\nparticipant B\nparticipant C\nA->>C: x\nNote over {over}: one two three four five").ToText(CellCharset.Unicode);
        Assert.Matches(expected, Array.Find(text.Split('\n'), row => row.Contains("one two", StringComparison.Ordinal))!);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("B")]
    public void NoteOverOneParticipant_WrapsBetweenWordsWhereTheWidthEnds(string over) {
        const string note = "a long note that would push the drawing past the width that was asked for";
        string text = MermaidDiagram.ArrangeText($"sequenceDiagram\nA->>B: x\nNote over {over}: {note}", new TextLayoutOptions { Width = 40 }).ToText(CellCharset.Unicode);
        string[] rows = text.Split('\n');
        Assert.All(rows, row => Assert.True(row.Length <= 40));
        Assert.Equal(note, string.Join(' ', rows.Where(row => row.Contains('│') && !row.Contains("│ A │", StringComparison.Ordinal)).Select(row => row.Split('│')[1].Trim())));
        Assert.All(rows.Where(row => row.Contains("long note", StringComparison.Ordinal)), row => Assert.Contains('┆', row));
    }

    [Fact]
    public void ZenUmlNames_StandAtTheTopOfTheirBox() {
        // Mermaid 13's ZenUML text has them there, unlike its sequence text.
        string[] rows = Draw("zenuml\n@Actor A\nC\nA->C: x").ToText(CellCharset.Unicode).Split('\n');
        Assert.Contains("  C   │", rows[1], StringComparison.Ordinal);
        Assert.Contains("  A   │", rows[2], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("sequenceDiagram\nA->>A: a self message", "┆ a self message")]
    [InlineData("zenuml\nread(\"a long argument\")", "┆ 1. read(\"a long argument\")")]
    [InlineData("sequenceDiagram\nA->>B: x\nB->>B: said by B alone", "┆ said by B alone")]
    public void LabelOfAMessageToItsSender_StandsRightOfTheLifelineInOnePiece(string source, string expected) =>
        Assert.Contains(expected, Draw(source).ToText(CellCharset.Unicode), StringComparison.Ordinal);

    [Theory]
    [InlineData("packet\ntitle In text\n0-7: \"V\"")]
    [InlineData("pie title In text\n\"a\": 1")]
    [InlineData("treemap-beta\ntitle In text\n\"A\": 5")]
    [InlineData("sequenceDiagram\ntitle In text\nA->>B: x")]
    [InlineData("zenuml\ntitle In text\nA.b()")]
    [InlineData("C4Context\ntitle In text\nPerson(a, \"A\")")]
    [InlineData("journey\ntitle In text\nA: 5: X")]
    public void TitleInTheDiagram_StandsForTheFrontMatters(string source) {
        string text = Draw("---\ntitle: Front\n---\n" + source).ToText(CellCharset.Unicode);
        Assert.Contains("In text", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Front", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("sankey\n<b>y</b>,&lt;x,1", "y 1   <x 1")]
    [InlineData("treeView-beta\n  \"<b>t</b>\" ## <i>d</i>", "<b>t</b>  <i>d</i>")]
    [InlineData("treeView-beta\n  a<br>b", "a<br>b")]
    [InlineData("treeView-beta\n  \"`**m**`\"", "\"`**m**`\"")]
    [InlineData("treemap\n\"a\": 1000\n\"b\"", "│a  1,000 ")]
    [InlineData("---\nconfig:\n  treemap:\n    valueFormat: '$.1%'\n---\ntreemap\n\"a\": 0.35", "│a  $35.0% ")]
    [InlineData("---\nconfig:\n  treemap:\n    showValues: false\n---\ntreemap\n\"a\": 1\n\"b\": 2", "│a               │")]
    [InlineData("zenuml\n\"a:Api\" as \"First API\"\na = new Api()", "1. new Api()")]
    [InlineData("zenuml\n\"a:b\" = new Api()\na = new \"b:Api\"()", "2. new b:Api()")]
    public void Text_WritesNamesAndValuesAsMermaid13sDoes(string source, string expected) =>
        Assert.Contains(expected, Draw(source).ToText(CellCharset.Unicode), StringComparison.Ordinal);

    [Theory]
    [InlineData("kanban\n  a\n    b")]
    [InlineData("block\n  a")]
    [InlineData("sankey\na,b,1")]
    public void FrontMatterTitle_IsWrittenOnce(string source) =>
        Assert.Equal(2, Draw("---\ntitle: Front\n---\n" + source).ToText(CellCharset.Unicode).Split("Front").Length);

    // Deliberate differences: what Mermaid 13's text loses or reads otherwise is written as text.
    [Theory]
    [InlineData("kanban\n  a\n    b@{ priority: Medium }", "priority: Medium")]
    [InlineData("flowchart TD\nA@{ shape: hourglass, label: \"Collate\" }", "Collate")]
    [InlineData("zenuml\nvalue = Api", "1. value = Api")]
    [InlineData("classDiagram\nAnimal <|-- Duck\nclass Duck~T~", "Duck<T>")]
    [InlineData("architecture-beta\nservice a[#lt;b#gt;]", "<b>")]
    [InlineData("yaml\nkey: text # comment\nother: a#b", "text")]
    [InlineData("yaml\nkey: text # comment\nother: a#b", "a#b")]
    [InlineData("treemap\n\"a\": 1\n\"z\": 0", "1  z  0")]
    public void Text_KeepsWhatTheAuthorWrote(string source, string expected) {
        string text = Draw(source).ToText(CellCharset.Unicode);
        Assert.Contains(expected, text, StringComparison.Ordinal);
        Assert.DoesNotContain("comment", text, StringComparison.Ordinal);
    }

    // A decoded control never reaches the terminal: what is left of a sequence is plain text.
    [Theory]
    [InlineData("flowchart LR\nA[\"x#27;[31mred\"] --> B[\"a#155;31mb\"]")]
    [InlineData("classDiagram\nclass Duck~T~[\"x#27;[31mred\"]")]
    [InlineData("architecture-beta\nservice a[#lt;b#gt;#27;#7;]")]
    [InlineData("treeView-beta\n  \"a&#27;[31mb\" ## &#x9b;31m")]
    [InlineData("---\ntitle: \"x&#27;[31m\"\n---\nkanban\n  a\n    b@{ priority: \"&#27;[31m\" }")]
    public void DecodedControls_AreNotWritten(string source) {
        foreach (CellCharset charset in (ReadOnlySpan<CellCharset>)[CellCharset.Unicode, CellCharset.Ascii])
            Assert.DoesNotContain(Draw(source).ToText(charset), character => char.IsControl(character) && character != '\n');
    }

    [Fact]
    public void CreatedType_IsNoLabelOfTheStatement() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("zenuml\na = new Api(1)", Diagramma.Mermaid.Diagrams.ZenUml.ZenUmlParser.Instance);
        int statements = 0;
        foreach (var statement in document.Descendants<Diagramma.Mermaid.Diagrams.ZenUml.ZenUmlStatement>()) {
            Assert.True(statement.LabelSpan.IsEmpty);
            statements++;
        }
        Assert.Equal(1, statements);
    }

    [Fact]
    public void ClassEndLabels_AreAnyText() {
        string text = Draw("classDiagram\nA \"#y;\" --> \"#9829;\" B\nA \"at least one\" --> \"0..*\" C").ToText(CellCharset.Unicode);
        foreach (string label in (string[])["#y;", "♥", "at least one", "0..*"])
            Assert.Contains(label, text, StringComparison.Ordinal);
    }

    [Fact]
    public void ClassEndLabelsAcrossTheFlow_WidenTheGap() {
        string text = Draw("classDiagram\ndirection LR\nA \"at least one\" --> \"zero or more\" B : owns\nA --> C").ToText(CellCharset.Unicode);
        foreach (string label in (string[])["at least one", "zero or more", "owns"])
            Assert.Contains(label, text, StringComparison.Ordinal);
    }

    [Fact]
    public void ClassNameLongerThanTheWidestDrawing_IsBroken() {
        string text = Draw("classDiagram\nclass " + new string('A', 600)).ToText(CellCharset.Unicode);
        Assert.Equal(600, text.AsSpan().Count('A'));
    }

    [Theory]
    [InlineData("<br>")]
    [InlineData("<br/>")]
    [InlineData("<br \t/>")]
    [InlineData("<BR  >")]
    public void BreakTagWithAnyBlanks_BreaksTheLine(string tag) {
        string text = Draw("sequenceDiagram\nparticipant A as one" + tag + "two\nA->>B: three" + tag + "four").ToText(CellCharset.Unicode);
        Assert.DoesNotContain("<", text, StringComparison.Ordinal);
        string[] lines = text.Split('\n');
        Assert.Equal(Array.FindIndex(lines, static line => line.Contains("one", StringComparison.Ordinal)) + 1, Array.FindIndex(lines, static line => line.Contains("two", StringComparison.Ordinal)));
        Assert.Equal(Array.FindIndex(lines, static line => line.Contains("three", StringComparison.Ordinal)) + 1, Array.FindIndex(lines, static line => line.Contains("four", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("zenuml\n// Before\t \n// After\t\nApi.x()", "Before", "After")]
    [InlineData("zenuml\n[not\tan\ticon] Api\nApi.read()", "not an icon Api", "read()")]
    [InlineData("zenuml\n\"Read\\tresult\" x = Api.read()", "Read result", "read()")]
    public void ZenUmlTabs_AreBlanks(string source, string first, string second) {
        string text = Draw(source).ToText(CellCharset.Unicode);
        Assert.Contains(first, text, StringComparison.Ordinal);
        Assert.Contains(second, text, StringComparison.Ordinal);
    }

    private static TextScene Draw(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        TextScene? scene = OrNull.ArrangeText(document);
        Assert.True(scene is not null, string.Join(", ", document.Diagnostics.ToArray().Select(static diagnostic => diagnostic.Code)));
        return scene;
    }
}
