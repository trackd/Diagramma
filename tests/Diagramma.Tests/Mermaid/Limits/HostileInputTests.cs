using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;
using Diagramma.Tests.Mermaid.Families;

namespace Diagramma.Tests.Mermaid.Limits;

/// <summary>
/// Hostile sources that once took time quadratic in their size. Each must parse and arrange before <see cref="Deadline"/>: linear
/// code needs about a tenth of it, and the quadratic code it replaced needed more (a few types never read blank lines again). The class runs alone, as load would make it slow.
/// </summary>
[Collection(HostileInput.Name)]
public sealed class HostileInputTests {
    internal static readonly TimeSpan Deadline = TimeSpan.FromSeconds(3);

    /// <summary>A directive that is never closed. Blanks keep the directives few in a long text: a search per directive for its close is what took long.</summary>
    private static readonly string s_unclosed = "%%{a:1".PadRight(66);

    /// <summary>The first lines of the types that read the shared text code. Treemap, sequence and what only one type reads are in <see cref="HostileTypeTests"/>.</summary>
    private static readonly string[] s_headers = [
        "flowchart TD", "swimlane-beta LR", "stateDiagram-v2", "classDiagram", "erDiagram", "journey", "timeline", "mindmap", "kanban", "gantt",
        "quadrantChart", "sankey-beta", "xychart-beta", "requirementDiagram", "C4Context", "block-beta", "ishikawa-beta", "venn-beta",
        "railroad-beta", "railroad-ebnf-beta", "packet-beta", "pie", "radar-beta", "architecture-beta", "gitGraph", "treeView-beta",
        "cynefin-beta", "wardley-beta", "info",
    ];

    /// <summary>The hostile texts by name, and how each stands with the header.</summary>
    private static string Source(string header, string text) => text switch {
        "blank lines" => header + Repeat("\n", 70_000),
        "lines of one blank" => header + Repeat("\n ", 140_000),
        "unclosed directives" => header + "\n" + Repeat(s_unclosed, 4_000_000),
        "line separators" => header + "\n" + Repeat("\u2028", 80_000),
        "comment lines" => header + "\n" + Repeat("%% c\n", 1_000_000),
        "directives before the header" => Repeat("%%{a}%%" + new string(' ', 43), 1_800_000) + header,
        "unclosed directives in the header" => header[..2] + Repeat("%%{", 1_000_000) + header[2..],
        "front matter keys" => "---\n" + string.Concat(Enumerable.Range(0, 60_000).Select(static i => $"k{i}: 1\n")) + "---\n" + header,
        "blank lines in a description" => header + "\naccDescr {" + Repeat("\n", 70_000),
        "unclosed directives in a label" => header + "\nA: " + Repeat(s_unclosed, 4_000_000),
        "many edges" => header + "\n" + Repeat("a-->b\n", 600_000),
        // Each curve was cut at every label, a test per piece of curve and label.
        "labelled parallel edges" => header + "\n" + string.Concat(Enumerable.Range(0, 1_500).Select(static i => $"A -- label {i} --> B\n")),
        // Each statement's comment looks ahead for the line it would run into (Mermaid's comment takes the line break).
        "trailing comments" => header + "\n" + Repeat("A %% c\n", 1_000_000),
        "comment lines after a trailing comment" => header + "\nA --> B %% c\n" + Repeat("%% c\n\n", 1_000_000),
        "nameless directives" => header + "\n" + Repeat("%%{ \n", 1_000_000),
        // A line starting with a link continues the chain above; the blanks before it are read once, as Mermaid's skipWs does.
        "blank lines before a link" => header + "\nA" + Repeat("\n", 70_000) + "--> B",
        "blank lines before a link after a style" => header + "\nclassDef x fill:red" + Repeat("\n", 70_000) + "--> B",
        "links continued on the next line" => header + "\na" + Repeat("\n-->b", 600_000),
        "labelled parallel relations" => header + "\n" + string.Concat(Enumerable.Range(0, 1_000).Select(static i => $"A ||--o{{ B : \"label {i}\"\n")),
        _ => throw new ArgumentOutOfRangeException(nameof(text)),
    };

    /// <summary>Sources for agentflow's own parser, at about a million characters.</summary>
    private static string Agentflow(string text) => "agentflow\n" + text switch {
        "nodes" => string.Concat(Enumerable.Range(0, 100_000).Select(static i => $"n{i}\n")),
        "edges" => Repeat("a-->b\n", 1_000_000),
        "edges with one id" => Repeat("a e@-->b\n", 1_000_000),
        "joined nodes" => "a" + Repeat(" & a", 1_000_000),
        "unclosed metadata" => Repeat("a@{\n", 1_000_000),
        "metadata that fails" => Repeat("a@{ x: [ }\n", 1_000_000),
        "metadata keys" => "a@{\n" + string.Concat(Enumerable.Range(0, 100_000).Select(static i => $"k{i}: 1\n")) + "}",
        "metadata brackets" => "a@{ x: " + Repeat("[", 1_000_000) + "}",
        "quotes" => Repeat("a[\"\n", 1_000_000),
        "brackets" => "a" + Repeat("[", 1_000_000),
        "bracket lines" => Repeat("a[\n", 1_000_000),
        "one long id" => Repeat("a", 1_000_000),
        "one long label" => "a[" + Repeat("x ", 1_000_000) + "]",
        "one long link text" => "a -- " + Repeat("x- ", 1_000_000),
        "unclosed flows" => Repeat("flow\n", 1_000_000),
        "generated flow ids in use" => string.Concat(Enumerable.Range(0, 40_000).Select(static i => $"subGraph{i}-->b\n")) + Repeat("flow\nend\n", 360_000),
        "directives" => Repeat("%%{a}%%", 1_000_000),
        "comments" => Repeat("%% c\n", 1_000_000),
        "tag quotes" => Repeat("<a=\"", 1_000_000),
        _ => throw new ArgumentOutOfRangeException(nameof(text)),
    };

    internal static string Repeat(string unit, int length) => string.Create(length / unit.Length * unit.Length, unit, static (span, unit) => {
        for (int i = 0; i < span.Length; i++)
            span[i] = unit[i % unit.Length];
    });

    public static TheoryData<string, string> Sources() {
        var rows = new TheoryData<string, string>();
        foreach (string header in s_headers) {
            rows.Add(header, "blank lines");
            if (header != "erDiagram") // its row is in HostileTypeTests
                rows.Add(header, "unclosed directives");
        }
        rows.Add("stateDiagram-v2", "lines of one blank");
        rows.Add("gantt", "blank lines in a description");
        rows.Add("stateDiagram-v2", "unclosed directives in a label");
        rows.Add("architecture-beta", "line separators");
        rows.Add("flowchart TD", "comment lines");
        rows.Add("flowchart TD", "directives before the header");
        rows.Add("flowchart TD", "unclosed directives in the header");
        rows.Add("flowchart TD", "front matter keys");
        rows.Add("agentflow", "many edges");
        rows.Add("flowchart TD", "labelled parallel edges");
        rows.Add("flowchart TD", "blank lines before a link");
        rows.Add("flowchart TD", "blank lines before a link after a style");
        rows.Add("flowchart TD", "links continued on the next line");
        rows.Add("erDiagram", "labelled parallel relations");
        rows.Add("classDiagram", "trailing comments");
        rows.Add("classDiagram", "comment lines after a trailing comment");
        rows.Add("classDiagram", "nameless directives");
        return rows;
    }

    [Theory]
    [MemberData(nameof(Sources))]
    public void ParsesAndArrangesBeforeTheDeadline(string header, string text) {
        string source = Source(header, text);
        Within(() => {
            using var context = new MermaidParserContext();
            OrNull.Arrange(context.Parse(source));
        });
    }

    [Theory]
    [InlineData("nodes")]
    [InlineData("edges")]
    [InlineData("edges with one id")]
    [InlineData("joined nodes")]
    [InlineData("unclosed metadata")]
    [InlineData("metadata that fails")]
    [InlineData("metadata keys")]
    [InlineData("metadata brackets")]
    [InlineData("quotes")]
    [InlineData("brackets")]
    [InlineData("bracket lines")]
    [InlineData("one long id")]
    [InlineData("one long label")]
    [InlineData("one long link text")]
    [InlineData("unclosed flows")]
    [InlineData("generated flow ids in use")]
    [InlineData("directives")]
    [InlineData("comments")]
    [InlineData("tag quotes")]
    public void ParsesAgentflowBeforeTheDeadline(string text) {
        string source = Agentflow(text);
        Within(() => {
            using var context = new MermaidParserContext();
            context.Parse(source);
        });
    }

    /// <summary>
    /// Diagrams far wider than the columns asked for. The cell path draws them wider (Mermaid 13 never crops) up to its size limit, and
    /// beyond it reports <see cref="DiagnosticCode.DrawingTooLarge"/>, not a width failure; both before the deadline.
    /// </summary>
    [Theory]
    [InlineData("flowchart LR\n", " --> ", 2_000)]
    [InlineData("flowchart TD\n a --> ", "\n a --> ", 2_000)]
    [InlineData("graph LR\n", " & ", 1_000)]
    [InlineData("classDiagram\ndirection LR\nn0 <|-- ", "\nn0 <|-- ", 500)]
    [InlineData("stateDiagram-v2\ndirection LR\nn0 --> ", "\nn0 --> ", 500, 6_000_000)]
    [InlineData("mindmap\n root\n  ", "\n  ", 500)]
    public void DrawsWideDiagramsOrReportsTheSizeLimitBeforeTheDeadline(string header, string separator, int count, long steps = 0) {
        string source = header + string.Join(separator, Enumerable.Range(0, count).Select(static i => "n" + i.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        foreach (int width in (int[])[8, 40, 239, 240, 4_000]) {
            // The star of states is drawn, link by link: its steps are counted, not its time.
            Within(() => {
                using var context = new MermaidParserContext();
                MermaidDocument document = context.Parse(source);
                TextScene? scene = OrNull.ArrangeText(document, new TextLayoutOptions { Width = width });
                Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.LayoutFailed);
                // Not drawn only for a limit of its own: the size limit or a count limit, never the width.
                if (scene is null)
                    Assert.Contains(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error && (int)diagnostic.Code >= 300);
                Assert.InRange(Diagramma.Layout.Cells.GraphLayout.Router.Spent, 0, steps);
            }, steps > 0 ? TimeSpan.FromMinutes(1) : Deadline);
        }
    }

    /// <summary>
    /// The router's worst case: every node of one rank linked to every node of the next, so all routes cross, each with a label.
    /// The searches share the steps of the render, whether it draws or is refused, and past them edges keep the straight route. The steps
    /// are what is asserted: how long they take depends on what else the machine does.
    /// </summary>
    [Theory]
    [InlineData("LR", 8, 2_600_000)]
    [InlineData("TD", 8, 300_000)]
    [InlineData("LR", 12, 2_600_000)]
    [InlineData("TD", 12, 600_000)]
    [InlineData("LR", 30, 12_000_000)]
    public void RoutesDenseCrossingEdgesWithinTheSteps(string direction, int count, long most) {
        var source = new System.Text.StringBuilder("flowchart " + direction + "\n");
        for (int a = 0; a < count; a++)
            for (int b = 0; b < count; b++)
                source.Append(System.Globalization.CultureInfo.InvariantCulture, $"a{a} -->|l{a}x{b}| b{b}\n");
        string text = source.ToString();
        WithinSteps(() => {
            using var context = new MermaidParserContext();
            foreach (int width in (int[])[80, 240]) {
                MermaidDocument document = context.Parse(text);
                TextScene? scene = OrNull.ArrangeText(document, new TextLayoutOptions { Width = width });
                // Up to twelve by twelve draws; thirty is refused for its size (MD330).
                Assert.True(scene is not null || count > 12, string.Join('\n', document.Diagnostics.ToArray()));
                Assert.InRange(Diagramma.Layout.Cells.GraphLayout.Router.Spent, 0, most);
            }
        });
    }

    /// <summary>
    /// Nested groups whose links cross their frames, at every width: a narrow one tries more layouts, each routing every link again. The
    /// steps they take are in <see cref="GraphStepTests"/>.
    /// </summary>
    [Theory]
    [InlineData("flowchart", "LR", 38)]
    [InlineData("flowchart", "LR", 50)]
    [InlineData("flowchart", "LR", 80)]
    [InlineData("flowchart", "LR", 120)]
    [InlineData("flowchart", "LR", 240)]
    [InlineData("state", "LR", 38)]
    [InlineData("state", "LR", 50)]
    [InlineData("state", "LR", 80)]
    [InlineData("state", "LR", 120)]
    [InlineData("state", "LR", 240)]
    public void DrawsNestedCrossingLinksAtEveryWidthWithinTheSteps(string type, string direction, int width) {
        string source = GraphStepTests.Nested(type, direction, 4, 8, 16);
        WithinSteps(() => {
            using var context = new MermaidParserContext();
            Assert.NotNull(MermaidDiagram.ArrangeText(context.Parse(source), new TextLayoutOptions { Width = width }));
            Assert.InRange(Diagramma.Layout.Cells.GraphLayout.Router.Spent, 1, Diagramma.Layout.Cells.GraphLayout.Router.RenderSteps);
        });
    }

    /// <summary>An edge the router cannot place keeps the straight route, and a warning says so (Mermaid 13's ASCII_ROUTE).</summary>
    [Fact]
    public void EdgesPastTheRouterBudget_AreDrawnStraightWithAWarning() {
        // Links between neighbouring ranks run on their tracks; the ones back and past a rank here are searched.
        const string source = "flowchart LR\nA --> B\nA --> C\nB --> C\nC --> A\nB --> D\nD --> A\nA --> D\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Diagramma.Layout.Cells.GraphLayout.Router.t_budget = 1;
        TextScene? scene;
        try {
            scene = OrNull.ArrangeText(document);
        }
        finally {
            Diagramma.Layout.Cells.GraphLayout.Router.t_budget = 0;
        }
        Assert.NotNull(scene);
        Assert.Contains(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.StraightRoutes && diagnostic.Severity == DiagnosticSeverity.Warning);
        MermaidDocument again = context.Parse(source);
        Assert.NotNull(MermaidDiagram.ArrangeText(again));
        Assert.DoesNotContain(again.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.StraightRoutes);
    }

    /// <summary>Flows in flows, closed again: the layout draws them too.</summary>
    [Fact]
    public void ArrangesDeepFlowsBeforeTheDeadline() {
        string source = "agentflow\n" + string.Concat(Enumerable.Range(0, 200).Select(static i => $"flow f{i}\na{i}\n")) + Repeat("end\n", 800);
        Within(() => {
            using var context = new MermaidParserContext();
            OrNull.Arrange(context.Parse(source));
        });
    }

    [Theory]
    [InlineData("`")]
    [InlineData("` ")]
    [InlineData("<b>")]
    [InlineData("*")]
    [InlineData("_")]
    [InlineData("a *b ")]
    [InlineData("[")]
    [InlineData("[a](")]
    [InlineData("[a](<")]
    [InlineData("[`")]
    [InlineData("[<b ")]
    [InlineData("a</u>")]
    public void ReadsALabelBeforeTheDeadline(string unit) => Within(() => {
        string label = Repeat(unit, 1_000_000);
        RichLabel.TryRead(label, true, out _, out _);
        SyntaxReader.WithoutMarkup(label, markdown: true);
    });

    [Theory]
    [InlineData("%%{a:1 ")]
    [InlineData("\n ")]
    public void CutsALabelBeforeTheDeadline(string unit) => Within(() => CutText.Cooked("x" + Repeat(unit, 1_800_000) + "%%"));

    [Fact]
    public void RemovesTagsBeforeTheDeadline() => Within(() => SyntaxReader.WithoutMarkup(Repeat("<", 1_600_000), markdown: false));

    /// <summary>Runs <paramref name="work"/> on a thread of its own, which is left behind when the deadline passes, so that the run goes on.</summary>
    internal static void Within(Action work) => Within(work, Deadline);

    /// <summary>Runs routing, which asserts the steps it took: the minute only ends a run that hangs.</summary>
    private static void WithinSteps(Action work) => Within(work, TimeSpan.FromMinutes(1));

    /// <summary>As <see cref="Within(Action)"/>, with a deadline of its own: a hang guard for work whose cost is counted, not timed.</summary>
    internal static void Within(Action work, TimeSpan deadline) {
        Exception? thrown = null;
        var thread = new Thread(() => {
            try {
                work();
            }
            catch (Exception exception) {
                thrown = exception;
            }
        }) { IsBackground = true };
        thread.Start();
        Assert.True(thread.Join(deadline), $"Not done after {deadline.TotalSeconds} seconds.");
        Assert.Null(thrown);
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class HostileInput {
    public const string Name = "Hostile input";

    /// <summary>
    /// Runs <paramref name="source"/> through parse, cells, arrange, SVG and, within the 16-megapixel cap, PNG, and gives what the text and
    /// the arrange call reported, each once: arrange replaces what the text reported.
    /// </summary>
    internal static Diagnostic[] EveryStage(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        _ = OrNull.ArrangeText(document)?.ToText();
        Diagnostic[] text = document.Diagnostics.ToArray();
        if (OrNull.Arrange(document) is { } scene) {
            var (renderer, options) = (new ImageRenderer(), new ImageOptions());
            _ = renderer.RenderSvg(scene, options);
            (int width, int height) = scene.GetSize(options.Raster);
            if ((long)width * height <= 16_777_216)
                _ = renderer.RenderPng(scene, options);
        }
        return text.Union(document.Diagnostics.ToArray()).ToArray();
    }
}
