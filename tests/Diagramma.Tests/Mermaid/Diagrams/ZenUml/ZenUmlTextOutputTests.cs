using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

/// <summary>
/// ZenUML text output: Mermaid 13 draws ZenUML as text with the sequence diagram's conventions (diagram-zenuml/src/ascii.ts);
/// Diagramma draws it through the sequence diagram's cell layout, with Mermaid's cell labels: flat message numbers, an
/// <c>@annotator</c> and <c>&lt;&lt;stereotype&gt;&gt;</c> over a participant's name, fragments headed <c>alt [cond]</c>, later
/// sections <c>[else]</c> or <c>[catch e]</c>.
/// </summary>
public sealed class ZenUmlTextOutputTests {
    private static string Draw(string source, CellCharset charset = CellCharset.Unicode) {
        using var context = new MermaidParserContext();
        return Draw(context.ParseReused(source), charset);
    }

    private static string Draw(MermaidDocument document, CellCharset charset = CellCharset.Unicode) =>
        Assert.IsType<TextScene>(OrNull.ArrangeText(document, new TextLayoutOptions { Width = 160 })).ToText(charset);

    /// <summary>Reading order of the drawing's words, for checking what comes before what.</summary>
    private static int At(string text, string word) {
        int index = text.IndexOf(word, StringComparison.Ordinal);
        Assert.True(index >= 0, $"'{word}' is not drawn:\n{text}");
        return index;
    }

    [Fact]
    public void Messages_AreNumberedFlatInOrder_AsMermaid13sCellLayoutDoes() {
        string text = Draw("zenuml\n  Alice->Bob: hello\n  Bob.call(x) {\n    return done\n  }\n  Alice->Bob: bye");
        Assert.True(At(text, "1. hello") < At(text, "2. call(x)"));
        Assert.True(At(text, "2. call(x)") < At(text, "3. done"));
        Assert.True(At(text, "3. done") < At(text, "4. bye"));
        Assert.True(At(text, "Alice") < At(text, "Bob"));
    }

    [Fact]
    public void AssignedCall_DrawsItsImplicitReturnWithoutANumber() {
        string text = Draw("zenuml\n  A\n  B\n  x = B.get()\n  A->B: next");
        Assert.Contains("1. get()", text);
        Assert.Contains("2. next", text);
        Assert.DoesNotContain(". x", text);
        Assert.Contains('┄', text); // the implicit return is dotted
        Assert.True(At(text, "1. get()") < At(text, "2. next"));
    }

    [Fact]
    public void Fragments_AreFramesHeadedWithMermaid13sGuardLabels() {
        string text = Draw("zenuml\n  A\n  B\n  if (ok) {\n    A->B: yes\n  } else {\n    A->B: no\n  }\n  try {\n    A.do()\n  } catch (e) {\n    B.fail()\n  } finally {\n    A.end()\n  }\n  loop(3) {\n    A->B: ping\n  }");
        Assert.True(At(text, "alt [ok]") < At(text, "yes"));
        Assert.True(At(text, "yes") < At(text, "[else]"));
        Assert.True(At(text, "[else]") < At(text, "no"));
        Assert.True(At(text, "try") < At(text, "[catch e]"));
        Assert.True(At(text, "[catch e]") < At(text, "[finally]"));
        Assert.Contains("loop [3]", text);
    }

    [Fact]
    public void Headers_ShowAnnotatorAndStereotypeOverTheName_AndTheImplicitCallerAsADot() {
        string text = Draw("zenuml\n  @Actor Alice\n  <<service>> Api\n  Api.run()");
        Assert.True(At(text, "@Actor") < At(text, "Alice"));
        Assert.True(At(text, "<<service>>") < At(text, "1. run()"));
        Assert.Contains("●", text);
        string ascii = Draw("zenuml\n  @Actor Alice\n  <<service>> Api\n  Api.run()", CellCharset.Ascii);
        Assert.All(ascii, c => Assert.True(c <= '~' || c == '\n', $"U+{(int)c:X4} in ASCII output"));
    }

    [Fact]
    public void CommentsReferencesAndDividers_AreDrawnInOrder() {
        string text = Draw("zenuml\n  A\n  B\n  // check first\n  A->B: go\n  == Phase two ==\n  ref(A, B) Login\n  B->A: done");
        Assert.True(At(text, "check first") < At(text, "1. go"));
        Assert.True(At(text, "1. go") < At(text, "Phase two"));
        // Mermaid 13 reads `ref(A, B) Login` as a reference over A, then a self call `Login` numbered 2.
        Assert.True(At(text, "Phase two") < At(text, "ref"));
        Assert.True(At(text, "ref") < At(text, "2. Login"));
        Assert.True(At(text, "2. Login") < At(text, "3. done"));
    }

    [Fact]
    public void Groups_AreBoxedRoundTheirMembers_UnderTheirLabel() {
        // Mermaid 13 boxes a group's columns from the top of the drawing to its bottom, the label centred on top.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\n  group Backend { A B }\n  C\n  A->B: go\n  B->C: on");
        Assert.Equal("""
              +------------------+
              |     Backend      |
              |                  |
              | +---+      +---+ |     +---+
              | | A |      | B | |     | C |
              | +---+      +---+ |     +---+
              |   :          :   |       :
              |   :          :   |       :
              |   :  1. go   :   |       :
              |   +----------)   |       :
              |   :          :   |       :
              |   :          :   | 2. on :
              |   :          +---+-------)
              |   :          :   |       :
              |   :          :   |       :
              +------------------+
            """.ReplaceLineEndings("\n").TrimEnd('\n'), Draw(document, CellCharset.Ascii).TrimEnd('\n'));
        string[] rows = Draw(document).Split('\n');
        Assert.Equal("  ┌──────────────────┐", rows[0].TrimEnd());
        Assert.Equal("  │     Backend      │", rows[1].TrimEnd());
        // A message that leaves the group joins its side.
        Assert.Contains(rows, row => row.Contains("├───┼───────)", StringComparison.Ordinal));
        Assert.Equal("  └──────────────────┘", rows[^1].TrimEnd());
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    [Fact]
    public void Groups_WidenTheirColumnsForTheLabel_AndTheLastDeclarationOwnsAParticipant() {
        string text = Draw("zenuml\n  group \"Data\\nlayer\" { Api }\n  group Wide name here { Store }\n  Api.read() { Store.load() }");
        Assert.Contains("│ Wide name here │", text, StringComparison.Ordinal);
        Assert.True(At(text, "Data") < At(text, "layer") && At(text, "layer") < At(text, "Api"));
        // Mermaid 13 draws the group that declared the participant last; the first one has no member left.
        string moved = Draw("zenuml\n  group First { Api }\n  group Second { Api }\n  Api.read()");
        Assert.Contains("Second", moved, StringComparison.Ordinal);
        Assert.DoesNotContain("First", moved, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(CellCharset.Ascii, """

             o

             :
             :
             : 1. new A1()
             :           +----+
             +---------->| A1 |
             :           +----+
             :              :
             : 2. new A2(x) :
             :              :        +----+
             +--------------+------->|a:A2|
             :              :        +----+
             :              :          +-+
             :              : 3. run() | |
             :             +-<---------| |
             :             | |         | |
             :             +-+         | |
             :      a       :          | |
             <..............+..........| |
             :              :          | |
             :              :          +-+
             :              :           :
        """)]
    [InlineData(CellCharset.Unicode, """

             ●

             ┆
             ┆
             ┆ 1. new A1()
             ┆           ┌────┐
             ├──────────▶│ A1 │
             ┆           └────┘
             ┆              ┆
             ┆ 2. new A2(x) ┆
             ┆              ┆        ┌────┐
             ├──────────────┼───────▶│a:A2│
             ┆              ┆        └────┘
             ┆              ┆          ┌─┐
             ┆              ┆ 3. run() │ │
             ┆             ┌─◀─────────│ │
             ┆             │ │         │ │
             ┆             └─┘         │ │
             ┆      a       ┆          │ │
             ◀┄┄┄┄┄┄┄┄┄┄┄┄┄┄┼┄┄┄┄┄┄┄┄┄┄│ │
             ┆              ┆          │ │
             ┆              ┆          └─┘
             ┆              ┆           ┆
        """)]
    public void CreatedParticipants_AreHeadedAtTheirCreation(CellCharset charset, string expected) {
        // Mermaid 13 draws a created participant's header at the end of its `new` message, its lifeline under it; a creation
        // with no block and no result has no activation.
        string text = Draw("zenuml\n  new A1\n  a = new A2(x) {\n    A1.run()\n  }", charset);
        Assert.Equal(Rows(expected), Rows(text));

        static string[] Rows(string value) => [.. value.ReplaceLineEndings("\n").Split('\n').Select(static row => row.TrimEnd())];
    }

    [Fact]
    public void AParticipantReachedBeforeItsCreation_KeepsItsHeaderOnTop() {
        string[] rows = Draw("zenuml\n  A.run() {\n    B.go()\n    new B()\n    new C()\n  }").Split('\n');
        int header = Array.FindIndex(rows, static row => row.Contains("│ A │", StringComparison.Ordinal));
        Assert.Contains("│ B │", rows[header], StringComparison.Ordinal);
        Assert.DoesNotContain("│ C │", rows[header], StringComparison.Ordinal);
        int creation = Array.FindIndex(rows, static row => row.Contains("4. new C()", StringComparison.Ordinal));
        Assert.Contains("▶│ C │", rows[creation + 2], StringComparison.Ordinal);
    }

    [Fact]
    public void Title_IsTheCaption() {
        string text = Draw("zenuml\n  title Checkout\n  A->B: go");
        Assert.True(At(text, "Checkout") < At(text, "1. go"));
    }

    /// <summary>
    /// Emoji shortcodes are drawn as their glyphs, in every label, as Mermaid 13's text draws them (diagram-zenuml's emoji.ts
    /// resolveEmoji): a known name or a list with one, <c>:name:</c> for any name; unknown names, <c>[red]</c> and a guard's own
    /// brackets stay as written.
    /// </summary>
    [Fact]
    public void Shortcodes_AreDrawnAsTheirEmoji() {
        string text = Draw("zenuml\ntitle T [rocket] x\n[star] Api\n// note [rocket] here\nApi.[fire]call([bug] x)\nif([zap] ok) {\n  Api->Db: [check] msg [nope] [red] [x, nope] [:custom:]\n} else if(check) {\n  Api->Db: y\n}\ngroup Public [rocket] Backend {Db}\n");
        foreach (string drawn in (string[])["T 🚀 x", "note 🚀 here", "⭐ Api", "1. 🔥call(🐛 x)", "alt [⚡ ok]", "2. ✅ msg [nope] [red] ❌ custom", "[else if check]", "Public 🚀 Backend"])
            At(text, drawn);
        Assert.DoesNotContain("[rocket]", text, StringComparison.Ordinal);
    }

    /// <summary>A character reference is its character in every label, as in the SVG.</summary>
    [Theory]
    [InlineData("A->B: a &amp; b &lt;c&gt;")]
    [InlineData("// a &amp; b &lt;c&gt;\nA->B: x")]
    [InlineData("title a &amp; b &lt;c&gt;\nA->B: x")]
    [InlineData("A->B: x\n== a &amp; b &lt;c&gt; ==")]
    public void CharacterReferences_AreRead(string statements) =>
        Assert.Contains("a & b <c>", MermaidDiagram.ArrangeText("zenuml\n" + statements, new TextLayoutOptions { Width = 160 })!.ToText(CellCharset.Unicode), StringComparison.Ordinal);

    /// <summary>The result of a typed assignment says its type, as the SVG of both does.</summary>
    [Fact]
    public void TypedAssignment_WritesTheTypeOnItsReturn() {
        string text = Draw("zenuml\n  Record r = B.get()\n  s = B.get()");
        Assert.Contains("r:Record", text, StringComparison.Ordinal);
        Assert.DoesNotContain("s:", text, StringComparison.Ordinal);
    }
}
