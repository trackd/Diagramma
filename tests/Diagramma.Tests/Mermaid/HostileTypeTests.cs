using Diagramma.Layout;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Tests.Mermaid;

/// <summary>Hostile sources for the code of one diagram type, with the deadline and the runner of <see cref="HostileInputTests"/>.</summary>
[Collection(HostileInput.Name)]
public sealed class HostileTypeTests {
    private static string Numbered(int count, Func<int, string> line) => string.Concat(Enumerable.Range(0, count).Select(line));

    private static string Source(string text) => text switch {
        "treemap blank lines" => "treemap-beta" + HostileInputTests.Repeat("\n", 90_000),
        "cynefin repeated domains" => "cynefin-beta\n" + HostileInputTests.Repeat("clear\n", 400_000),
        "strings over a line break" => "architecture-beta\n" + HostileInputTests.Repeat("\"\n", 200_000),
        "requirement definitions" => "requirementDiagram\n" + Numbered(20_000, static i => $"element e{i} {{\n}}\n"),
        "venn brackets" => "venn-beta\n" + HostileInputTests.Repeat("[", 900_000),
        "ishikawa directives on a line" => "ishikawa-beta\n  " + HostileInputTests.Repeat("#3%%{a}%%", 700_000),
        "zenuml angle brackets" => "zenuml\n" + HostileInputTests.Repeat("<", 600_000),
        "participants redeclared in reverse" => "sequenceDiagram\n" + Numbered(40_000, static i => $"actor p{i}\n") + Numbered(40_000, static i => $"actor p{39_999 - i}\n"),
        "sequence entity references" => "sequenceDiagram\n" + HostileInputTests.Repeat("&amp;", 500_000),
        "wardley pipelines" => "wardley-beta\n" + Numbered(8_000, static i => $"component c{i} [0.1, 0.2]\n") + Numbered(8_000, static i => $"pipeline c{7_999 - i} {{\n}}\n"),
        "wardley components" => "wardley-beta\n" + Numbered(40_000, static i => $"component c{i} [0.1, 0.2]\n"),
        "unclosed descriptions" => "packet-beta\n" + HostileInputTests.Repeat("accDescr { a\n", 2_000_000),
        "er unclosed directives on a line" => "erDiagram\n" + HostileInputTests.Repeat("%%{a:1".PadRight(66), 4_000_000),
        "er names before a direction" => "erDiagram\n" + HostileInputTests.Repeat("A ", 1_000_000) + "direction TB",
        "er names before a labelled direction" => "erDiagram\n" + HostileInputTests.Repeat("A ", 1_000_000) + "||--|| B : x direction TB",
        "er directions with no value" => "erDiagram\n" + HostileInputTests.Repeat("direction \"\n", 1_000_000),
        "er relationships on a line" => "erDiagram\n" + HostileInputTests.Repeat("A||--||B:x C ", 1_000_000) + "direction LR",
        "er stray quotes" => "erDiagram\n" + HostileInputTests.Repeat("\"% ", 1_000_000),
        "er attributes with one tilde" => "erDiagram\nA {" + HostileInputTests.Repeat("a~b ", 1_000_000),
        "er unclosed backticks" => "erDiagram\nA {" + HostileInputTests.Repeat("a `b\n", 1_000_000),
        "er closed subgraphs" => "erDiagram\n" + Numbered(40_000, static i => $"subgraph S{i}\nA{i}\nend\n"),
        "er nested subgraph members" => "erDiagram\n" + HostileInputTests.Repeat("subgraph S\nA\n", 600_000) + HostileInputTests.Repeat("end\n", 200_000),
        "er titles with no value" => "erDiagram\n" + HostileInputTests.Repeat("accDescr\n", 1_000_000),
        "er cut names" => "erDiagram\n" + HostileInputTests.Repeat("A%%{a}%%B ", 1_000_000),
        "er words with wide blanks" => "erDiagram\nstyle " + HostileInputTests.Repeat("a\u00A0\u2028", 1_000_000),
        "er directions TD on a line" => "erDiagram\n" + HostileInputTests.Repeat("direction TD ", 2_000_000),
        "er directions TD with more behind" => "erDiagram\n" + HostileInputTests.Repeat("direction TDend ", 2_000_000),
        "er labels of keywords" => "erDiagram\nsubgraph S\n" + HostileInputTests.Repeat("A||--||B : x class style classDef direction ", 2_000_000),
        "er label of keywords" => "erDiagram\nA||--||B : x " + HostileInputTests.Repeat("style a class 1 direction TD ", 2_000_000),
        "er label of classes" => "erDiagram\nA||--||B : x " + HostileInputTests.Repeat("class a b ", 2_000_000),
        "er label of styles" => "erDiagram\nA||--||B : x " + HostileInputTests.Repeat("style a b:c ", 2_000_000),
        "er label of classes and styles" => "erDiagram\nA||--||B : x " + HostileInputTests.Repeat("class a,b c,d style a b:c, ", 2_000_000),
        "er labels of classes on a line" => "erDiagram\n" + HostileInputTests.Repeat("A||--||B : x class a b ", 2_000_000) + "direction LR",
        "er labels before a long list" => "erDiagram\n" + HostileInputTests.Repeat("A||--||B : x style ", 1_000_000) + HostileInputTests.Repeat("a,", 1_000_000),
        "er nameless directives" => "erDiagram\n" + HostileInputTests.Repeat("A%%{}%%\n%%%{a}%%% c\n", 2_000_000),
        "header with directives" => "flow" + HostileInputTests.Repeat("%%{a}%%", 1_000_000) + "chart",
        "header with unclosed directives" => "flow" + HostileInputTests.Repeat("%%{a b ", 1_000_000) + "chart",
        "header with directives to a separator" => "flow" + HostileInputTests.Repeat("%%{a {\u2028", 1_000_000) + "chart",
        _ => throw new ArgumentOutOfRangeException(nameof(text)),
    };

    [Theory]
    [InlineData("treemap blank lines")]
    [InlineData("cynefin repeated domains")]
    [InlineData("strings over a line break")]
    [InlineData("requirement definitions")]
    [InlineData("venn brackets")]
    [InlineData("ishikawa directives on a line")]
    [InlineData("zenuml angle brackets")]
    [InlineData("participants redeclared in reverse")]
    [InlineData("sequence entity references")]
    [InlineData("wardley pipelines")]
    [InlineData("wardley components")]
    [InlineData("unclosed descriptions")]
    [InlineData("er unclosed directives on a line")]
    [InlineData("er names before a direction")]
    [InlineData("er names before a labelled direction")]
    [InlineData("er directions with no value")]
    [InlineData("er relationships on a line")]
    [InlineData("er stray quotes")]
    [InlineData("er attributes with one tilde")]
    [InlineData("er unclosed backticks")]
    [InlineData("er closed subgraphs")]
    [InlineData("er nested subgraph members")]
    [InlineData("er titles with no value")]
    [InlineData("er cut names")]
    [InlineData("er words with wide blanks")]
    [InlineData("er directions TD on a line")]
    [InlineData("er directions TD with more behind")]
    [InlineData("er labels of keywords")]
    [InlineData("er label of keywords")]
    [InlineData("er label of classes")]
    [InlineData("er label of styles")]
    [InlineData("er label of classes and styles")]
    [InlineData("er labels of classes on a line")]
    [InlineData("er labels before a long list")]
    [InlineData("er nameless directives")]
    [InlineData("header with directives")]
    [InlineData("header with unclosed directives")]
    [InlineData("header with directives to a separator")]
    public void ParsesAndArrangesBeforeTheDeadline(string text) {
        string source = Source(text);
        HostileInputTests.Within(() => {
            using var context = new MermaidParserContext();
            MermaidDiagram.Arrange(context.Parse(source));
        });
    }

    /// <summary>
    /// Sources that once threw from a parser or a lowering (security audit 2026-12-22 and its fuzzing). Each goes through every
    /// stage a host runs: parse, cells, arrange, SVG and a raster. An error the source deserves sits where Mermaid 13 reports it,
    /// as <c>-1</c> for none, <c>int.MaxValue</c> for the end of the text.
    /// </summary>
    [Theory]
    [InlineData("wardley-beta\nnote", DiagnosticCode.InvalidNote, int.MaxValue)]
    [InlineData("wardley-beta\nnote ", DiagnosticCode.InvalidNote, int.MaxValue)]
    [InlineData("---\nconfig:\n  treeView:\n    showIcons: true\n---\ntreeView-beta\n    packagshowIcons: truee.\n", default(DiagnosticCode), -1)]
    [InlineData("---\nconfig:\n  treeView:\n    showIcons: true\n---\ntreeView-beta\n    a.\n    .\n    b..\n", default(DiagnosticCode), -1)]
    // A graph with no commit: the cells and the pixels draw its branches, as Mermaid 13 does.
    [InlineData("gitGraph TB:\n  accTitle: History\n ", DiagnosticCode.None, -1)]
    [InlineData("gitGraph BT:\n  accTitle: History\n", DiagnosticCode.None, -1)]
    // Fuzzing (seed 1): `state` alone on a line, then words and a brace, skipped to the end of the earlier line, consumed nothing and never ended; the error names the words, as Mermaid (MULTI_WORD_STATE).
    [InlineData("stateDiagram state\ne t{", DiagnosticCode.InvalidIdentifier, 19)]
    // Fuzzing (seed 1): an empty usecase under layout: grid measured an infinite height, and GetSize threw OverflowException.
    // An empty placement is now the margins alone, as Mermaid draws an empty diagram; the error is the cell path's.
    [InlineData("---\nconfig:\n  layout: grid\n---\nusecase", DiagnosticCode.EmptyDiagram, 31)]
    // From the coordinator: an empty ER or requirement diagram under every placing engine measured 0 x -Infinity, and
    // RenderSvg threw OverflowException from GetSize; the shared placement (LayeredGraph.PlaceNodes) frames nothing as the
    // margins alone, and arrange fails any other non-finite size with LayoutFailed. The pixels draw; the error is the cell
    // path's EmptyDiagram, at the header.
    [InlineData("---\nconfig:\n  layout: grid\n---\nerDiagram", DiagnosticCode.EmptyDiagram, 31)]
    [InlineData("---\nconfig:\n  layout: grid\n---\nrequirementDiagram", DiagnosticCode.EmptyDiagram, 31)]
    [InlineData("---\nconfig:\n  layout: tidy-tree\n---\nerDiagram", DiagnosticCode.EmptyDiagram, 36)]
    [InlineData("---\nconfig:\n  layout: tidy-tree\n---\nrequirementDiagram", DiagnosticCode.EmptyDiagram, 36)]
    [InlineData("---\nconfig:\n  layout: compass\n---\nerDiagram", DiagnosticCode.EmptyDiagram, 34)]
    [InlineData("---\nconfig:\n  layout: compass\n---\nrequirementDiagram", DiagnosticCode.EmptyDiagram, 34)]
    [InlineData("---\nconfig:\n  layout: swimlane\n---\nerDiagram", DiagnosticCode.EmptyDiagram, 35)]
    [InlineData("---\nconfig:\n  layout: swimlane\n---\nrequirementDiagram", DiagnosticCode.EmptyDiagram, 35)]
    // Fuzzing (seed 20261222): a directive inside a number (`-%%{t}%%2`) was parsed from the source text with it, and
    // double.Parse threw FormatException; the number is read from the lexed text, as Mermaid removes directives first.
    [InlineData("xychart\ny-axis -1 --> -%%{t}%%2\nline [1, 2]", DiagnosticCode.None, -1)]
    [InlineData("xychart\nline [1, -%%{t}%%2]", DiagnosticCode.None, -1)]
    // Fuzzing (seed 20261222): a shape-data anchor with no name (`@{&}`) read as an empty key, which indexed before the data;
    // js-yaml rejects it, so it is an InvalidYaml error at the `&`, where Mermaid places it.
    [InlineData("kanban b@{&}", DiagnosticCode.InvalidYaml, 10)]
    // Fuzzing (seed 20261222): a directive right after `title` put the title text past the end of its line, and reading it
    // threw ArgumentOutOfRangeException at arrange.
    [InlineData("treeView-beta\ntitle%%{i}%%t", DiagnosticCode.None, -1)]
    // Fuzzing (seed 11, image labels): in a tree drawn with box glyphs, a `##` with only blanks after it started its empty
    // description at the line break, past the blanks the glyph reader trims, and reading it threw ArgumentOutOfRangeException.
    [InlineData("treeView\n\u251Cs ## \n", DiagnosticCode.None, -1)]
    [InlineData("treeView\n\u251C\u2500\u2500 s ##  \n", DiagnosticCode.None, -1)]
    // Fuzzing (seed 11, image labels): a directive inside a venn size (`9%%{i}%%9`) was parsed from the source text with it, and
    // double.Parse threw FormatException; the size is read from the lexed text, as Mermaid removes directives first.
    [InlineData("venn-beta\nset A[l]:9%%{i}%%9set B[\"\"]:4", DiagnosticCode.None, -1)]
    [InlineData("venn-beta\nset A:9%%{i}%%9", DiagnosticCode.None, -1)]
    // Fuzzing (libFuzzer, seed 20261229): an entity at the end of the source had its place past the last character, and the check whether it
    // was written as itself threw IndexOutOfRangeException.
    [InlineData("sankey\na,b %% c,2&#27;", DiagnosticCode.InvalidLink, 18)]
    public void SurvivesEveryStage(string source, DiagnosticCode code, int at) {
        Diagnostic[] diagnostics = HostileInput.EveryStage(source);
        if (at < 0) {
            Assert.DoesNotContain(diagnostics, static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
            return;
        }
        Diagnostic error = Assert.Single(diagnostics, static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.Equal(code, error.Code);
        Assert.Equal(at == int.MaxValue ? source.Length : at, error.Span.Start);
    }

    /// <summary>
    /// Tags whose quote is never closed, on one long line (<c>&lt;img '</c> and the like). The markdown link reader looked for the
    /// line's last <c>&gt;</c> once per tag: quadratic, about 20 s for 100,000 units of <c>&lt;img '&lt;img "</c> in a link, and about
    /// 5 minutes at the 400,000 here. It is found once per line now. A tag's own scan stops at a <c>&lt;</c> outside quotes, so the
    /// scans still running at any index are each in a different quote state and the readers are linear: a few seconds in all
    /// in a Debug build. The 60 s guard is a hang guard, not a timing.
    /// </summary>
    [Theory]
    [InlineData("<img '")]
    [InlineData("<img \"")]
    [InlineData("<img '<img \"")]
    [InlineData("<img 'x")]
    [InlineData("<a '")]
    [InlineData("<b '")]
    public void ReadsTagsWithAnUnclosedQuoteInLinearWork(string unit) {
        string line = HostileInputTests.Repeat(unit, 400_000 * unit.Length);
        string link = "[x" + line + "](y)";
        string source = "flowchart LR\nA[\"`" + HostileInputTests.Repeat(unit, 50_000) + "`\"]";
        HostileInputTests.Within(() => {
            foreach (bool images in (ReadOnlySpan<bool>)[false, true]) {
                LabelWarnings.t_imageLabels = images;
                foreach (string label in (ReadOnlySpan<string>)[line, link]) {
                    RichLabel.TryRead(label, markdown: true, out _, out _);
                    SyntaxReader.WithoutMarkup(label, markdown: true);
                    LabelWarnings.HasMarkdown(label, images);
                    LabelWarnings.HasHtmlOnlyTag(label, markdown: false, images);
                }
                LabelWarnings.t_imageLabels = false;
                using var context = new MermaidParserContext();
                MermaidDiagram.Arrange(context.Parse(source), new PixelLayoutOptions { ImageLabels = images });
            }
        }, TimeSpan.FromSeconds(60));
    }

    /// <summary>
    /// The cell layout's grid takes the largest edge count of its nodes with <c>degrees.Max()</c> and indexes its first rank, which
    /// throw on a graph with no node. The fuzz campaigns (over 11 million cases) never reached it with none, and an empty group is
    /// drawn by the compound layout, but no lowering checks, so the entry is guarded: an empty graph is an empty scene, in every direction
    /// and at every width the turn to TB tries.
    /// </summary>
    [Theory]
    [InlineData("TB", 80)]
    [InlineData("LR", 80)]
    [InlineData("LR", 20)]
    [InlineData("RL", 200)]
    [InlineData("BT", 40)]
    public void CellLayout_ArrangesAGraphWithNoNode(string direction, int width) {
        Assert.True(GraphLayout.Arrange([], [], direction.AsMemory(), ReadOnlyMemory<char>.Empty, width, out var scene));
        Assert.Equal((1, 1), (scene!.Width, scene.Height));
    }

    [Fact]
    public void EmptyGridPlacement_DrawsTheMarginsAlone() {
        using var context = new Diagramma.Mermaid.MermaidParserContext();
        var document = context.Parse("---\nconfig:\n  layout: grid\n---\nusecase");
        var scene = Assert.IsType<Diagramma.Rendering.PixelScene>(Diagramma.Mermaid.MermaidDiagram.Arrange(document));
        (int width, int height) = scene.GetSize(new Diagramma.Rendering.RasterOptions());
        Assert.True(width > 0 && height > 0);
    }

    /// <summary>
    /// A run of <c>&lt;a b="</c>, each a mistake or an open tag, is read in one pass: what the lexer searches ahead, for the tag's
    /// end or the line's, is at most twice the source, at every length.
    /// </summary>
    [Theory]
    [InlineData("cynefin\ncomplex\n  ")]
    [InlineData("cynefin\n")]
    [InlineData("wardley-beta\ncomponent ")]
    [InlineData("architecture-beta\n")]
    [InlineData("railroad-ebnf\n")]
    [InlineData("railroad-ebnf\na = \"")]
    [InlineData("railroad-abnf\n")]
    [InlineData("railroad\n")]
    public void OpenTags_AreSearchedOnce(string header) {
        foreach (int length in (ReadOnlySpan<int>)[6_000, 60_000]) {
            string source = header + HostileInputTests.Repeat("<a b=\"", length);
            using var context = new Diagramma.Mermaid.MermaidParserContext();
            Diagramma.Mermaid.Parsing.LangiumTokens.TagEnd.t_searched = 0;
            Assert.NotEmpty(context.Parse(source).Diagnostics.ToArray());
            Assert.InRange(Diagramma.Mermaid.Parsing.LangiumTokens.TagEnd.t_searched, 1, 2 * source.Length);
        }
    }

    /// <summary>
    /// The edges of an architecture take no room on the stack that grows with their number: a host that raises <c>MaxEdges</c> would have
    /// its process ended by the diagram, which no code can catch.
    /// </summary>
    [Fact]
    public void ArchitectureEdges_AreNotKeptOnTheStack() {
        string source = "architecture-beta\nservice a[A]\nservice b[B]\n" + HostileInputTests.Repeat("a:R -- L:b\n", 20_000 * "a:R -- L:b\n".Length);
        bool drawn = false;
        var worker = new Thread(() => drawn = Diagramma.Mermaid.MermaidDiagram.TryArrange(source, out _, new PixelLayoutOptions { MaxEdges = 30_000 }), 256 * 1024) { IsBackground = true };
        worker.Start();
        Assert.True(worker.Join(TimeSpan.FromSeconds(60)));
        Assert.True(drawn);
    }
}
