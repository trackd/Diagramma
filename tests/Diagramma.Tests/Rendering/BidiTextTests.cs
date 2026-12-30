using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Rendering;
using Diagramma.Tests.Imaging.Security;
using Diagramma.Tests.Imaging;
using Diagramma.Text;

namespace Diagramma.Tests.Rendering;

/// <summary>Text isolates BiDi controls unless a profile says otherwise: one label cannot reorder the row it stands in.</summary>
public sealed class BidiTextTests {
    private const string Ascii = "---\nconfig:\n  ascii:\n    charset: ascii\n---\n";

    /// <summary>Sources with §, where a control goes. A sankey name with one is refused, so there is none here.</summary>
    public static TheoryData<string> Sources => [
        "flowchart LR\nA[\"§alpha\"] -->|\"on §x\"| B[\"beta§\"]",
        "flowchart LR\nsubgraph s [\"§group\"]\nA[\"a line that is §long enough to wrap at some thirty cells or so\"]\nend",
        "sequenceDiagram\nparticipant A as §Al\nA->>B: hi §there\nNote over A: §note",
        "stateDiagram-v2\ns1 : §one\ns1 --> s2 : §go",
        "classDiagram\nclass A[\"§name\"]\nA --> B : §uses",
        "erDiagram\nA[\"§one\"] ||--o{ B : \"§has\"",
        "journey\ntitle §My day\nsection §Go\n§Make tea: 5: Me",
        "timeline\ntitle §T\n2002 : §Linked",
        "mindmap\n  root((§r))\n    §child",
        "gantt\ntitle §G\ndateFormat YYYY-MM-DD\nsection §S\n§Task :a1, 2024-01-01, 3d",
        "pie title §P\n\"§a\" : 1\n\"b\" : 2",
        "quadrantChart\ntitle §Q\nx-axis §Low --> High\n\"§p\": [0.3, 0.6]",
        "xychart-beta\ntitle \"§X\"\nx-axis [\"§a\", b]\nbar [1, 2]",
        "gitGraph\ncommit id: \"§one\"\nbranch \"§dev\"\ncommit",
        "kanban\n  t[§Todo]\n    a[§Do it]",
        "ishikawa-beta\n§Effect\n  §Cause\n    §Why",
        "radar-beta\ntitle §R\naxis a[\"§A\"], b[\"B\"], c[\"C\"]\ncurve x[\"§X\"]{1,2,3}",
        "venn-beta\ntitle §V\nset A[\"§a\"]\nset B[\"b\"]\nunion A,B[\"§ab\"]",
        "treemap-beta\n\"§S\"\n  \"§leaf\": 3",
        "packet-beta\n0-15: \"§Source\"\n16-31: \"b\"",
        "requirementDiagram\nrequirement r {\nid: 1\ntext: \"§must\"\n}",
        "architecture-beta\nservice a(server)[§Server]\nservice b(disk)[§Disk]\na:R -- L:b",
        "block-beta\na[\"§A\"] b[\"§B\"]",
        "cynefin-beta\ntitle §C\ncomplex\n\"§Probe\"",
        "wardley-beta\ntitle \"§W\"\ncomponent \"§Cup\" [0.9, 0.5]",
    ];

    private static string? Draw(string source, BidiPolicy? policy = null) =>
        MermaidDiagram.TryArrangeText(source, out TextScene? scene, new TextLayoutOptions { Security = policy is { } bidi ? new SecurityProfile { Bidi = bidi } : null }) ? scene.ToText() : null;

    private static string Bare(string text) => string.Concat(text.Where(static c => !BidiText.Controls.Contains(c)));

    /// <summary>In every diagram type, and both charsets: each row closes what it opens, and without the controls it is the drawing without them.</summary>
    [Theory]
    [MemberData(nameof(Sources))]
    public void Text_ClosesEveryRow_AndKeepsItsShape(string source) {
        bool any = false;
        foreach (string head in (string[])["", Ascii]) {
            string? plain = Draw(head + source.Replace("§", "", StringComparison.Ordinal));
            Assert.NotNull(plain);
            foreach (string control in (string[])["\u202E", "\u2067", "\u202A", "\u200F", "\u2069", "\u202C"]) {
                if (Draw(head + source.Replace("§", control, StringComparison.Ordinal)) is not { } drawn)
                    continue;
                any |= drawn.Contains('\u2068');
                Assert.All(drawn.Split('\n'), static row => Assert.Equal(0, ProfileMemberTests.Open(row)));
                Assert.Equal(plain, Bare(drawn));
            }
        }
        Assert.True(any);
    }

    [Fact]
    public void Policies_AreAsTheySay() {
        const string source = "flowchart LR\nA[\"x \u202Ey\"]";
        Assert.Contains("│ \u2068x \u202Ey\u2069 │", Draw(source), StringComparison.Ordinal);
        Assert.Equal(Draw(source), Draw(source, BidiPolicy.Default));
        Assert.Equal(Draw(source), Draw(source, BidiPolicy.Isolate));
        Assert.Contains("│ x \u202Ey │", Draw(source, BidiPolicy.Keep), StringComparison.Ordinal);
        Assert.Contains("│ x y │", Draw(source, BidiPolicy.Strip), StringComparison.Ordinal);
        Assert.Equal(default, new SecurityProfile().Bidi);
        Assert.Equal(BidiPolicy.Default, default);
    }

    /// <summary>A pop of the source's own cannot end the isolate round its label.</summary>
    [Fact]
    public void Label_CannotLeaveItsIsolate() =>
        Assert.Contains("\u2068x\u202Ey\u2069", Draw("flowchart LR\nA[\"x\u2069\u202Ey\"]"), StringComparison.Ordinal);

    /// <summary>A control at the start of a label beside a border was taken for a part of the border, which ASCII then kept as <c>│</c>.</summary>
    [Fact]
    public void AsciiBorder_BeforeAControl_IsAscii() {
        string drawn = Draw(Ascii + "sequenceDiagram\nparticipant A as \u202EAl\nA->>B: hi")!;
        Assert.DoesNotContain('│', drawn);
        Assert.Equal(1, TerminalCells.NextCellLength("│\u2068x"));
        Assert.Equal(1, TerminalCells.NextCellLength("\u2068x"));
        Assert.Equal(2, TerminalCells.NextCellLength("e\u0301\u2069"));
    }

    /// <summary>A label in the last column ends in a character that has no column of its own.</summary>
    [Fact]
    public void StyledText_WithAnIsolateInTheLastColumn() {
        TextScene scene = MermaidDiagram.ArrangeText("mindmap\n  root\n    x\u202Eabcdefgh");
        var sink = new Sink();
        scene.AppendTo(sink, default);
        Assert.Equal(scene.ToText(), sink.Text.ToString());
    }

    private sealed class Sink : ITextSink {
        internal readonly System.Text.StringBuilder Text = new();
        public void Append(ReadOnlySpan<char> text, TextStyle style) => Text.Append(text);
    }

    /// <summary>Arabic and Hebrew without controls, and everything that is not cell text, are as they were.</summary>
    [Fact]
    public void OthersAreAsWritten() {
        const string hebrew = "flowchart LR\nA[\"\u05E9\u05DC\u05D5\u05DD\"] --> B[\"\u0645\u0631\u062D\u0628\u0627\"]";
        Assert.DoesNotContain(Draw(hebrew)!, static c => BidiText.Controls.Contains(c));
        const string source = "flowchart LR\nA[\"x \u202Ey\"]";
        PixelScene scene = MermaidDiagram.Arrange(source);
        Assert.DoesNotContain('\u2068', new ImageRenderer().RenderSvg(scene));
        Assert.Contains(scene.Parts.ToArray(), static part => part.Text == "x \u202Ey");
        Assert.All(scene.Parts.ToArray(), static part => Assert.DoesNotContain('\u2068', part.Text));
    }

    /// <summary>The stricter of two policies: kept on purpose is the loosest, looser than not set.</summary>
    [Fact]
    public void StricterPolicyWins() {
        BidiPolicy[] order = [BidiPolicy.Keep, BidiPolicy.Default, BidiPolicy.Isolate, BidiPolicy.Strip];
        for (int a = 0; a < order.Length; a++)
            for (int b = 0; b < order.Length; b++)
                Assert.Equal(order[Math.Max(a, b)], new SecurityProfile { Bidi = order[a] }.Apply(new SvgOptions { Bidi = order[b] }).Bidi);
    }

    /// <summary>A cell scene written as SVG by a renderer that isolates too has one isolate per label.</summary>
    [Fact]
    public void Isolating_Twice_IsIsolatingOnce() {
        string once = BidiText.Apply("x \u202Ey", BidiPolicy.Isolate);
        Assert.Equal("\u2068x \u202Ey\u2069", once);
        Assert.Equal(once, BidiText.Apply(once, BidiPolicy.Isolate));
        Assert.Equal("\u2068\u2068a\u2069b\u2068c\u2069\u2069", BidiText.Apply("\u2068a\u2069b\u2068c\u2069", BidiPolicy.Isolate));
    }

    /// <summary>An isolate ends with its line, so each line of a description has its own.</summary>
    [Fact]
    public void Description_IsIsolatedLineByLine() =>
        Assert.Equal("\u2068a \u202Eb\u2069\nc", MermaidDiagram.ArrangeText("flowchart LR\naccDescr {\na \u202Eb\nc\n}\nA").AccessibleDescription);

    /// <summary>The blanks that end a row are left out of it, with an isolate as without.</summary>
    [Fact]
    public void Isolate_EndsBeforeTrailingBlanks() => Assert.Equal("\u2068a \u202Eb\u2069  ", BidiText.ForCells("a \u202Eb  "));

    /// <summary>
    /// Pops of isolates with nothing but embeddings open once looked at all of those each: 200,000 took 1.7 s, a million 25 times that, and
    /// a single pass takes milliseconds, so the deadline tells the two apart on any machine.
    /// </summary>
    [Fact]
    public void ManyPopsWithNoIsolateOpen_AreOnePass() => Mermaid.Limits.HostileInputTests.Within(static () => {
        const int Many = 250_000;
        string text = new string('\u202A', Many) + new string('\u2069', Many);
        Assert.Equal(text + new string('\u202C', Many), BidiText.CloseRows(text));
        // Isolates each with an embedding: a pop ends both.
        string nested = string.Concat(Enumerable.Repeat("\u2067\u202E", Many)) + new string('\u2069', Many);
        Assert.Same(nested, BidiText.CloseRows(nested));
        // Labels of very many lines, and of one line with very many isolates.
        string lines = string.Concat(Enumerable.Repeat("\u202Ea\n", Many));
        Assert.Equal(lines.Length + (2 * Many), BidiText.ForCells(lines).Length);
        Assert.Equal(nested.Length + 2, BidiText.ForCells(nested).Length);
    });

    [Fact]
    public void CloseRows_ClosesWhatIsOpen() {
        Assert.Equal("a\u202Eb\u202C\nc", BidiText.CloseRows("a\u202Eb\nc"));
        Assert.Equal("a\u2067\u202Eb\u202C\u2069", BidiText.CloseRows("a\u2067\u202Eb"));
        const string closed = "a\u2068\u202Eb\u2069c";
        Assert.Same(closed, BidiText.CloseRows(closed));
    }
}
