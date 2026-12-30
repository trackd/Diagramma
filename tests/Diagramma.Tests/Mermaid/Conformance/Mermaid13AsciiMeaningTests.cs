using Diagramma.Layout;
using Diagramma.Tests.Mermaid.Families;
using System.Text;
using System.Text.Json;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Conformance;

/// <summary>
/// The meaning check of docs/internal/reviews/terminal-review.md, section 3, against Mermaid 13's own drawings of the 142 mermaid-ascii
/// flowchart goldens and the 96 ER goldens (<c>mermaid-ascii-flowchart-goldens.json</c>, <c>mermaid-ascii-er-goldens.json</c>,
/// recorded by <c>tools/mermaid-comparison/ascii-goldens.mjs</c>), and Mermaid 13's text drawings of journeys, timelines and mindmaps
/// (<c>mermaid-ascii-text-goldens.json</c>: those it pins, and its label fixtures), which are compared as text. Both graph drawings are read back from their characters alone
/// (<see cref="GridFacts"/>): nodes, edges with their ends, stroke and label, group titles and nesting; for ER, each entity's
/// attribute rows and each relationship's cardinalities. Diagramma draws each input in the golden's charset, at the golden's <c>maxWidth</c>, or
/// at 160 columns (at least 8, the narrowest width Diagramma takes).
/// Every golden must say what Mermaid 13 says: any difference fails.
/// </summary>
public sealed class Mermaid13AsciiMeaningTests {
    private const int Width = 160;
    private static readonly string Directory = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Conformance");

    private sealed record Golden(string Input, string Charset, int? MaxWidth, string? Unicode, string? Ascii, JsonElement? Model, bool Er, bool Text = false, bool Class = false) {
        public string? Drawing => Charset == "ascii" ? Ascii : Unicode;
    }

    private static readonly Lazy<Dictionary<string, Golden>> Data = new(() => {
        var goldens = new Dictionary<string, Golden>(StringComparer.Ordinal);
        foreach ((string file, bool er) in new[] { ("mermaid-ascii-flowchart-goldens.json", false), ("mermaid-ascii-er-goldens.json", true) }) {
            using var corpus = JsonDocument.Parse(File.ReadAllText(Path.Combine(Directory, file)));
            foreach (JsonElement entry in corpus.RootElement.GetProperty("goldens").EnumerateArray()) {
                bool drawn = entry.TryGetProperty("mermaid13", out JsonElement mermaid);
                goldens[entry.GetProperty("id").GetString()!] = new(entry.GetProperty("input").GetString()!, entry.GetProperty("charset").GetString()!,
                    entry.TryGetProperty("maxWidth", out JsonElement width) ? width.GetInt32() : null,
                    drawn ? mermaid.GetProperty("unicode").GetString() : null, drawn ? mermaid.GetProperty("ascii").GetString() : null,
                    drawn ? entry.GetProperty("model").Clone() : null, er);
            }
        }
        // Class drawings, one entry per charset: Mermaid's layered placement is not Diagramma's, so they are read for their meaning.
        using (var classes = JsonDocument.Parse(File.ReadAllText(Path.Combine(Directory, "mermaid-ascii-class-goldens.json")))) {
            foreach (JsonElement entry in classes.RootElement.GetProperty("goldens").EnumerateArray()) {
                JsonElement mermaid = entry.GetProperty("mermaid13");
                goldens[entry.GetProperty("id").GetString()!] = new(entry.GetProperty("input").GetString()!, entry.GetProperty("charset").GetString()!, null,
                    mermaid.GetProperty("unicode").GetString(), mermaid.GetProperty("ascii").GetString(), entry.GetProperty("model").Clone(), false, Class: true);
            }
        }
        // Drawings Mermaid writes row by row, with no layout to choose: compared as text, in both charsets, at the width Mermaid drew them.
        using (var text = JsonDocument.Parse(File.ReadAllText(Path.Combine(Directory, "mermaid-ascii-text-goldens.json")))) {
            foreach (JsonElement entry in text.RootElement.GetProperty("goldens").EnumerateArray()) {
                JsonElement mermaid = entry.GetProperty("mermaid13");
                goldens[entry.GetProperty("id").GetString()!] = new(entry.GetProperty("input").GetString()!, "unicode", entry.GetProperty("width").GetInt32(),
                    mermaid.GetProperty("unicode").GetString(), mermaid.GetProperty("ascii").GetString(), null, false, Text: true);
            }
        }
        return goldens;
    });

    public static TheoryData<string> Goldens() => new(Data.Value.Where(pair => pair.Value.Model is not null).Select(pair => pair.Key));

    public static TheoryData<string> TextGoldens() => new(Data.Value.Where(pair => pair.Value.Text).Select(pair => pair.Key));

    /// <summary>The reader is calibrated: it reads Mermaid 13's drawing, in both charsets, as Mermaid's model says.</summary>
    [Theory]
    [MemberData(nameof(Goldens))]
    public void Reader_ReadsMermaid13DrawingAsItsModel(string id) {
        Golden golden = Data.Value[id];
        List<string> model = GridFacts.FromModel(golden.Model!.Value);
        Assert.Equal([], GridFacts.Compare(model, GridFacts.Read(golden.Unicode!, golden.Er, golden.Class)));
        Assert.Equal([], GridFacts.Compare(model, GridFacts.Read(golden.Ascii!, golden.Er, golden.Class)));
    }

    [Theory]
    [MemberData(nameof(Goldens))]
    public void Golden_SaysWhatMermaid13Says(string id) {
        string[] actual = Findings(Data.Value[id]);
        Assert.True(actual.Length == 0, $"{id} does not say what Mermaid 13 says (-fact only in Mermaid 13's drawing, +fact only in Diagramma's):\n{string.Join("\n", actual)}");
    }

    /// <summary>A journey's task rows, a timeline's periods and a mindmap's outline, which Mermaid writes as text, are Mermaid 13's text in both charsets.</summary>
    [Theory]
    [MemberData(nameof(TextGoldens))]
    public void TextGolden_IsMermaid13sText(string id) {
        Golden golden = Data.Value[id];
        using var context = new MermaidParserContext();
        var document = context.Parse(golden.Input);
        TextScene scene = Assert.IsType<TextScene>(OrNull.ArrangeText(document, new TextLayoutOptions { Width = golden.MaxWidth!.Value }));
        Assert.Equal(golden.Unicode, scene.ToText(CellCharset.Unicode));
        Assert.Equal(golden.Ascii, scene.ToText(CellCharset.Ascii));
    }

    public static TheoryData<string> ClassGoldens() => new(Data.Value.Where(pair => pair.Value.Class && pair.Value.Charset == "unicode").Select(pair => pair.Key));

    /// <summary>
    /// Each class box is the box Mermaid 13 draws, cell for cell: its name, both compartments (an empty one a blank row) and its width.
    /// Boxes are compared as a set, with the tees where lines meet their borders taken off; where they stand is the layout's, which
    /// <see cref="Golden_SaysWhatMermaid13Says"/> reads for its meaning.
    /// </summary>
    [Theory]
    [MemberData(nameof(ClassGoldens))]
    public void ClassGolden_DrawsMermaid13sBoxes(string id) {
        Golden golden = Data.Value[id];
        using var context = new MermaidParserContext();
        TextScene scene = Assert.IsType<TextScene>(OrNull.ArrangeText(context.Parse(golden.Input), new TextLayoutOptions { Width = Width }));
        List<string> boxes = Boxes(golden.Unicode!);
        Assert.NotEmpty(boxes);
        Assert.Equal(boxes, Boxes(scene.ToText(CellCharset.Unicode)));
    }

    /// <summary>Every box of a Unicode drawing, by its rows, with its border tees as plain border (a rule's ends kept), in order.</summary>
    private static List<string> Boxes(string drawing) {
        string[] rows = drawing.Split('\n');
        char At(int x, int y) => y >= 0 && y < rows.Length && x >= 0 && x < rows[y].Length ? rows[y][x] : ' ';
        var boxes = new List<string>();
        for (int y = 0; y < rows.Length; y++) {
            for (int x = 0; x < rows[y].Length; x++) {
                if (At(x, y) != '┌')
                    continue;
                int right = x + 1, bottom = y + 1;
                while (At(right, y) is '─' or '┬' or '┴' or '┼')
                    right++;
                while (At(x, bottom) is '│' or '├' or '┤' or '┼')
                    bottom++;
                if (At(right, y) != '┐' || At(x, bottom) != '└')
                    continue;
                var box = new StringBuilder();
                for (int row = y; row <= bottom; row++) {
                    for (int column = x; column <= right; column++) {
                        char c = At(column, row);
                        bool rule = At(x + 1, row) == '─' && At(right - 1, row) == '─' && row > y && row < bottom;
                        box.Append((row == y || row == bottom) && column > x && column < right ? '─'
                            : column == x && row > y && row < bottom ? (rule ? '├' : '│')
                            : column == right && row > y && row < bottom ? (rule ? '┤' : '│')
                            : c);
                    }
                    box.Append('\n');
                }
                boxes.Add(box.ToString());
            }
        }
        boxes.Sort(StringComparer.Ordinal);
        return boxes;
    }

    [Fact]
    public void Corpus_HoldsEveryGolden() {
        Assert.Equal(142, Data.Value.Values.Count(golden => !golden.Er && !golden.Text && !golden.Class));
        Assert.Equal(140, Data.Value.Values.Count(golden => !golden.Er && !golden.Class && golden.Model is not null));
        Assert.Equal(96, Data.Value.Values.Count(golden => golden.Er && golden.Model is not null));
        Assert.Equal(15, Data.Value.Values.Count(golden => golden.Text));
        Assert.Equal(2, Data.Value.Values.Count(golden => golden.Class && golden.Model is not null));
    }

    [Fact]
    public void Reader_FindsNodesEdgesLabelsAndGroups() {
        List<string> facts = GridFacts.Read("""
            ┌──── one ────┐
            │             │
            │   ┌───┐     │      ┌───┐
            │   │ A ├─ go ┼─────►│ B │
            │   └───┘     │      └───┘
            └─────────────┘
            """);
        Assert.Contains("node A", facts);
        Assert.Contains("node B", facts);
        Assert.Contains("group one", facts);
        Assert.Contains("in one: A", facts);
        Assert.Contains("edge A ---> B |go|", facts);
    }

    /// <summary>What differs between Mermaid 13's drawing and Diagramma's, as findings; empty when they say the same.</summary>
    private static string[] Findings(Golden golden) {
        using var context = new MermaidParserContext();
        var document = context.Parse(golden.Input);
        if (document.HasErrors)
            return ["rejected"];
        if (OrNull.ArrangeText(document, new TextLayoutOptions { Width = Math.Max(8, golden.MaxWidth ?? Width) }) is not { } scene)
            return ["not drawn: " + string.Join(", ", document.Diagnostics.ToArray().Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.Code))];
        return GridFacts.Compare(GridFacts.Read(golden.Drawing!, golden.Er, golden.Class), GridFacts.Read(Text(scene, golden.Charset), golden.Er, golden.Class));
    }

    private static string Text(TextScene scene, string charset) => scene.ToText(charset == "ascii" ? CellCharset.Ascii : CellCharset.Unicode);
}
