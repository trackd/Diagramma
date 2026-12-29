using System.Globalization;
using System.Text;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams;
using Diagramma.Mermaid.Diagrams.Class;
using Diagramma.Mermaid.Parsing;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;
using static Diagramma.Layout.GraphLayout;

namespace Diagramma.Tests.Mermaid;

/// <summary>
/// The size a graph's text drawing may have (<see cref="MermaidLimits.MaxGraphColumns"/>): what Mermaid 13 draws at these sizes draws here,
/// within the search steps. The graphs are the smallest that were refused, by type and shape (tools/mermaid-comparison/refusals.mjs). Only
/// that they draw is asserted, not their size, which a more compact layout may lower.
/// </summary>
public sealed class GraphTextLimitTests {
    private static readonly SecurityProfile s_deadline = SecurityProfile.Standard with { Deadline = TimeSpan.FromMinutes(5) };

    // The plan's width, a quarter more than the drawing's, once passed int's range: no layout fitted it, and the graph was refused.
    [Fact]
    public void AWidthNearIntsRange_DrawsAsAWideOne() {
        var source = new StringBuilder("stateDiagram-v2\ndirection LR\n");
        for (int i = 0; i < 16; i++)
            source.Append(CultureInfo.InvariantCulture, $"state s{i} {{\na{i} --> b{i} : t\n--\nc{i} --> d{i}\n");
        source.Insert(source.Length, "}\n", 16);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source.ToString());
        string? wide = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 1_000_000 })?.ToText();
        Assert.NotNull(wide);
        Assert.Equal(wide, MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = int.MaxValue })?.ToText());
    }

    private static string Source(string type, string shape, int n) {
        var source = new StringBuilder(type switch {
            "flowchart" => "flowchart TB\n", "class" => "classDiagram\n", "state" => "stateDiagram-v2\n", "er" => "erDiagram\n",
            "requirement" => "requirementDiagram\n", "usecase" => "usecase\n", _ => "agentflow-beta TB\n",
        });
        if (type is "requirement" or "usecase")
            for (int i = 0; i < n; i++)
                source.Append(type == "usecase" ? $"a{i}(a)\n" : $"element a{i}{{\n}}\n");
        if (shape == "back-groups") {
            // Three groups, one in another; a class namespace holds no other.
            (string open, string member, string close) = type switch { "class" => ("namespace g{0} {{\n", "class a{0}\n", "}\n"), "state" => ("state g{0} {{\n", "a{0}\n", "}\n"), "agentflow" => ("flow g{0}\n", "a{0}\n", "end\n"), _ => ("subgraph g{0}\n", "a{0}\n", "end\n") };
            int groups = type == "class" ? 1 : 3, each = n / groups;
            for (int g = 0; g < groups; g++) {
                source.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, open, g);
                for (int i = g * each; i < (g == groups - 1 ? n : (g + 1) * each); i++)
                    source.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, member, i);
            }
            for (int g = 0; g < groups; g++)
                source.Append(close);
        }
        for (int i = 1; i < n && shape != "star"; i++)
            Link(i - 1, i);
        for (int i = 1; i < n && shape == "star"; i++)
            Link(0, i);
        for (int i = 2; i < n && shape.StartsWith("back", StringComparison.Ordinal); i++)
            Link(i, 0);
        for (int i = 0; i + 10 < n && shape == "skip"; i++)
            Link(i, i + 10);
        for (int i = 0; i < n / 2 && shape == "ladder"; i++)
            if (n - 1 - (2 * i) > 1)
                Link(i, n - 1 - i);
        return source.ToString();

        void Link(int from, int to) => source.Append((type, shape) switch {
            ("er", _) => $"a{from}||--||a{to}:x\n",
            ("requirement", _) => $"a{from}-traces->a{to}\n",
            ("flowchart" or "agentflow", "back-label") => $"a{from}-->|x|a{to}\n",
            (_, "back-label") => $"a{from}-->a{to}:x\n",
            _ => $"a{from}-->a{to}\n",
        });
    }

    private static (TextScene? Scene, Diagnostic[] Diagnostics) Draw(string source, int width = 160, SecurityProfile? security = null) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.False(document.HasErrors);
        TextScene? scene = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = width, Security = security });
        return (scene, document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("usecase", "back", 10)]
    [InlineData("usecase", "chain", 25)]
    [InlineData("usecase", "ladder", 13)]
    [InlineData("usecase", "skip", 15)]
    [InlineData("requirement", "star", 15)]
    [InlineData("requirement", "back", 22)]
    [InlineData("requirement", "chain", 44)]
    [InlineData("requirement", "ladder", 33)]
    [InlineData("flowchart", "back", 48)]
    [InlineData("flowchart", "back-groups", 26)]
    [InlineData("flowchart", "back-label", 36)]
    [InlineData("flowchart", "star", 27)]
    [InlineData("flowchart", "chain", 86)]
    [InlineData("class", "back", 39)]
    [InlineData("class", "back-groups", 38)]
    [InlineData("class", "back-label", 31)]
    [InlineData("class", "star", 27)]
    [InlineData("class", "chain", 52)]
    [InlineData("er", "back", 32)]
    [InlineData("er", "star", 27)]
    [InlineData("er", "chain", 38)]
    [InlineData("er", "ladder", 36)]
    [InlineData("state", "back", 51)]
    [InlineData("state", "back-groups", 26)]
    [InlineData("state", "star", 32)]
    [InlineData("state", "chain", 86)]
    [InlineData("agentflow", "back-groups", 26)]
    [InlineData("agentflow", "star", 27)]
    public void SmallestGraphsOnceRefused_AreDrawn(string type, string shape, int nodes) {
        (TextScene? scene, _) = Draw(Source(type, shape, nodes));
        Assert.NotNull(scene);
        Assert.True(scene.Width <= MermaidLimits.MaxGraphColumns && MermaidLimits.FitsLongText(scene.Width, scene.Height), $"{scene.Width} x {scene.Height}");
        Assert.InRange(Router.Spent, 0, Router.RenderSteps);
        Assert.False(MermaidLimits.t_largeText);
    }

    /// <summary>
    /// A layout is planned with room that its drawing trims. With a deadline the limits stay those of the other types, but they are asked
    /// of the drawing: each graph that fits them is drawn, wherever the plan ends, and a longer one is refused with what it is past
    /// (a use case, laid out across, is turned instead).
    /// </summary>
    [Theory]
    [InlineData("usecase", "back", 6, 16, false)]
    [InlineData("er", "ladder", 26, 56, true)]
    [InlineData("flowchart", "chain", 80, 90, true)]
    [InlineData("requirement", "back", 14, 42, true)]
    public void Deadline_KeepsTheSmallerLimit_AskedOfTheDrawing(string type, string shape, int from, int to, bool past) {
        bool refused = false;
        for (int n = from; n <= to; n++) {
            string source = Source(type, shape, n);
            (TextScene? free, _) = Draw(source);
            Assert.NotNull(free);
            (TextScene? strict, Diagnostic[] diagnostics) = Draw(source, security: s_deadline);
            if (free.Width <= SceneParser.MaxCellColumns && free.Height <= MermaidLimits.MaxTextRows && free.Width * free.Height <= MermaidLimits.MaxTextCells)
                Assert.True(strict is not null, $"{n} nodes, {free.Width} x {free.Height}: refused, and it fits");
            if (strict is null) {
                refused = true;
                Diagnostic error = Assert.Single(diagnostics, static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
                Assert.Equal(DiagnosticCode.DrawingTooLarge, error.Code);
                Assert.Matches(@"^The text drawing takes about [\d,]+ columns by [\d,]+ rows, which is [\d,]+ over the (240 columns|512 rows|65,536 cells) it may have\.$", error.Message);
            }
            else {
                Assert.True(strict.Width <= SceneParser.MaxCellColumns && strict.Height <= MermaidLimits.MaxTextRows && strict.Width * strict.Height <= MermaidLimits.MaxTextCells);
            }
        }
        Assert.Equal(past, refused);
    }

    /// <summary>A group that finds no room in 240 columns is no drawing past a limit by itself, and more columns still draw the graph.</summary>
    [Fact]
    public void GroupsWithoutRoomInTheFirstLimit_AreDrawnWider() {
        var source = new StringBuilder("C4Deployment\nDeployment_Node(o, \"Outer\") {\n");
        for (int i = 0; i < 10; i++)
            source.Append(System.Globalization.CultureInfo.InvariantCulture, $"Deployment_Node(n{i}, \"Node {i}\") {{\nDeployment_Node(m{i}, \"Inner {i}\") {{\nContainer(c{i}, \"Part {i}\", \"kind\", \"Stores information about the registration of each user\")\n}}\n}}\n");
        source.Append("}\nUpdateLayoutConfig($c4BoundaryInRow=\"10\")\n");
        (TextScene? scene, _) = Draw(source.ToString(), 300);
        Assert.NotNull(scene);
        Assert.InRange(scene.Width, SceneParser.MaxCellColumns + 1, MermaidLimits.MaxGraphColumns);
    }

    [Theory]
    [InlineData("flowchart", "chain", 400, "rows")]
    [InlineData("flowchart", "star", 80, "columns")]
    public void PastTheLimit_SaysWhichAndByHowMuch(string type, string shape, int nodes, string what) {
        (TextScene? scene, Diagnostic[] diagnostics) = Draw(Source(type, shape, nodes));
        Assert.Null(scene);
        Diagnostic error = Assert.Single(diagnostics, static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.Equal(DiagnosticCode.DrawingTooLarge, error.Code);
        Assert.EndsWith($"over the {(what == "rows" ? "2,048" : "512")} {what} it may have.", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// The key under a class drawing lists each relationship at each crossing, 100,000 lines and more in a dense graph. Past the size limit
    /// of the other types it stops after 2,048 and says how many are left; every crossing is drawn.
    /// </summary>
    [Fact]
    public void CrossingsOfALargeClassDrawing_AreCountedPastTheLimit() {
        var source = new StringBuilder("classDiagram\n");
        for (int i = 14; i < 126; i++)
            for (int j = 0; j < 14; j++)
                source.Append(System.Globalization.CultureInfo.InvariantCulture, $"a{(((i / 14) - 1) * 14) + j}-->a{i}\n");
        (TextScene? scene, _) = Draw(source.ToString());
        Assert.NotNull(scene);
        string[] rows = scene.ToText().Split('\n');
        Assert.Equal(MermaidLimits.MaxLongTextRows, rows.Count(static row => row.StartsWith("× (", StringComparison.Ordinal)));
        Assert.Matches(@"^× \d{4,} more$", rows[^1]);
        Assert.Equal(scene.Height, rows.Length);
    }

    /// <summary>The number left out is exact, and a drawing with just as many crossings as are listed has no such line; nor has one within the size limit of the other types.</summary>
    [Theory]
    [InlineData(32, 300, 2048, 0)]
    [InlineData(33, 300, 2048, 64)]
    [InlineData(50, 300, 2048, 1152)]
    [InlineData(50, 200, 3200, 0)]
    public void KeyOfCrossings_CountsWhatItLeavesOut(int across, int width, int listed, int left) {
        // Lines across over 32 down: each crossing lists its two relationships.
        const int Down = 32;
        int height = across + 2;
        var strokes = new SceneStroke[across + Down];
        var links = new Link[strokes.Length];
        for (int i = 0; i < strokes.Length; i++) {
            strokes[i] = i < across ? new(0, i + 1, width - 1, i + 1, false) : new(3 * (i - across + 1), 0, 3 * (i - across + 1), height - 1, false);
            links[i] = new(0, 1, "", true, false, i, 1, RelationKind.Association);
        }
        SceneShape[] shapes = [new(0, 0, 1, 1, ShapeKind.Rectangle, "a"), new(0, 0, 1, 1, ShapeKind.Rectangle, "b")];
        string cells = string.Join('\n', Enumerable.Repeat(new string('.', width), height));
        var drawn = new TextScene(width, height, "", cells, strokes, shapes, [], [], links);
        string[] rows = ClassKey.Append(drawn, new ClassKey([]), drawn).ToText().Split('\n');
        Assert.Equal(listed, rows.Count(static row => row.StartsWith("× (", StringComparison.Ordinal)));
        Assert.Equal(left == 0 ? [] : [$"× {left} more"], rows.Where(static row => row.EndsWith(" more", StringComparison.Ordinal)));
        Assert.Equal(across * Down, rows.Take(height).Sum(static row => row.Count(static c => c == '×')));
    }

    /// <summary>
    /// Ten boxes in six subgraphs, one linked to all others: its box has no room for so many links across its frame (Mermaid 13 makes the box
    /// wider). It should draw; until then the refusal must not blame a size that no layout reached.
    /// </summary>
    [Theory]
    [InlineData("swimlane-beta TB")]
    [InlineData("flowchart TB")]
    public void LinksWithNoWay_AreNotCalledTooLarge(string header) {
        (TextScene? scene, Diagnostic[] diagnostics) = Draw(header + "\n" + string.Concat(Enumerable.Range(0, 6).Select(static lane => $"subgraph L{lane}\na{lane}[a]\n{(lane < 4 ? $"a{lane + 6}[a]\n" : "")}end\n")) + string.Concat(Enumerable.Range(1, 9).Select(static i => $"a0-->a{i}\n")));
        if (scene is not null)
            return;
        Diagnostic error = Assert.Single(diagnostics, static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.Equal(DiagnosticCode.LayoutFailed, error.Code);
        Assert.StartsWith("A link between subgraphs finds no way", error.Message, StringComparison.Ordinal);
    }

    /// <summary>A graph across that fits neither way is refused with its size in the direction asked for, with subgraphs or without.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("subgraph g\na0\nend\n")]
    public void AcrossAndRefusedBothWays_NamesTheColumns(string group) {
        (TextScene? scene, Diagnostic[] diagnostics) = Draw("flowchart LR\n" + group + string.Concat(Enumerable.Range(1, 400).Select(static i => $"a{i - 1}-->a{i}\n")));
        Assert.Null(scene);
        Diagnostic error = Assert.Single(diagnostics, static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.EndsWith("over the 512 columns it may have.", error.Message, StringComparison.Ordinal);
    }

    /// <summary>The wide canvas comes last: a graph that fits the width asked for once turned, or its labels wrapped, is drawn so.</summary>
    [Fact]
    public void WiderThanAsked_IsTurnedAndWrappedFirst() {
        // Twenty boxes in a row are wider than the 79 columns asked for, and fit them one below the other.
        static string Row(int boxes) => "flowchart LR\n" + string.Concat(Enumerable.Range(1, boxes - 1).Select(static i => $"a{i - 1}[\"box number {i - 1}\"]-->a{i}[\"box number {i}\"]\n"));
        (TextScene? turned, Diagnostic[] said) = Draw(Row(20), 79);
        Assert.NotNull(turned);
        Assert.InRange(turned.Width, 1, 79);
        Assert.DoesNotContain(said, static diagnostic => diagnostic.Code == DiagnosticCode.CellsTooWide);

        // From 80 columns on, as in Mermaid 13, a row stays one as long as the canvas holds it; a longer one is turned, not refused.
        (TextScene? across, _) = Draw(Row(35), 80);
        Assert.True(across is { Height: < 10, Width: > SceneParser.MaxCellColumns });
        (TextScene? down, _) = Draw(Row(80), 80);
        Assert.True(down is { Height: > 200, Width: < 80 });

        string label = string.Join(' ', Enumerable.Repeat("word", 60));
        (TextScene? wrapped, said) = Draw($"flowchart TB\na[\"{label}\"]-->b", 80);
        Assert.NotNull(wrapped);
        Assert.InRange(wrapped.Width, 1, 80);
        Assert.DoesNotContain(said, static diagnostic => diagnostic.Code == DiagnosticCode.CellsTooWide);

        // Neither helps a box with forty below it: it is drawn at its own width, and says so.
        (TextScene? wide, said) = Draw(Source("flowchart", "star", 41), 80);
        Assert.NotNull(wide);
        Assert.True(wide.Width > SceneParser.MaxCellColumns);
        Assert.Contains(said, static diagnostic => diagnostic.Code == DiagnosticCode.CellsTooWide);
    }
}
