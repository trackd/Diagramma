using Diagramma.Layout;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Diagramma.Imaging;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Tests.Mermaid;

/// <summary>
/// Mermaid 13's one label rule (core text/label-source.ts, D798): <c>"`…`"</c> is markdown, bare backticks are text, and with
/// <c>markdownAlwaysOn</c> every label is markdown, where they are a code span. Pixels and cells read alike.
/// </summary>
public sealed partial class LabelRuleTests {
    /// <summary>One label place of each type, <c>@</c> for the label, with the settings section of the type.</summary>
    private static readonly (string Section, string Source)[] s_places = [
        ("class", "classDiagram\nA --> B : @"),
        ("class", "classDiagram\nclass A\nA \"1\" --> \"2\" B : @"),
        ("pie", "pie\ntitle @\n\"x\" : 1"),
        ("quadrantChart", "quadrantChart\nquadrant-1 @\nA: [0.2, 0.2]"),
        ("quadrantChart", "quadrantChart\ntitle @\nA: [0.2, 0.2]"),
        ("treeView", "treeView-beta\n  @"),
        ("agentflow", "agentflow\nA -->|@| B"),
        ("cynefin", "cynefin-beta\ntitle @\nclear\n  \"x\""),
        ("packet", "packet-beta\ntitle @\n0-31: \"x\""),
        ("radar", "radar-beta\ntitle @\naxis a, b, c\ncurve x{1, 2, 3}"),
        ("sankey", "sankey-beta\n@,b,1"),
        ("sequence", "sequenceDiagram\nparticipant A as @"),
        ("sequence", "sequenceDiagram\nparticipant @"),
        ("railroad", "railroad-ebnf-beta\na = ? @ ? ;"),
        ("venn", "venn-beta\ntitle @\nset A"),
        ("wardley-beta", "wardley-beta\ntitle @\ncomponent A [0.5, 0.5]"),
        ("wardley-beta", "wardley-beta\ncomponent A [0.8, 0.5]\ncomponent B [0.3, 0.5]\nA -> B; @"),
        ("zenuml", "zenuml\ntitle @\nA->B: x"),
        ("zenuml", "zenuml\nA->B: @"),
    ];

    public static TheoryData<string, string> Places() {
        var data = new TheoryData<string, string>();
        foreach ((string section, string source) in s_places)
            data.Add(section, source);
        return data;
    }

    private static List<GeometryLabel> Labels(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.False(document.HasErrors);
        Assert.True(((IPixelLowering)document.Parser!).Lower(document, new PixelLayoutOptions { AvailableWidth = 900 }, null, out PixelSceneBuilder scene, out _));
        return [.. scene.Labels];
    }

    private static string Cells(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.False(document.HasErrors);
        string text = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 })).ToText(CellCharset.Unicode);
        return string.Join(' ', text.Split((char[])[' ', '\n', '\r', '│', '┆', '─'], StringSplitOptions.RemoveEmptyEntries));
    }

    [GeneratedRegex("viewBox=\"[^\"]*\"|<text [^>]*?( y=\"[^\"]*\")")]
    private static partial Regex PageAndLines();

    /// <summary>A written <c>\n</c> is a <c>&lt;br&gt;</c>: both keep a blank line in a plain label, and neither does in a markdown one.</summary>
    [Theory]
    [InlineData("flowchart LR\na[\"@\"]")]
    [InlineData("flowchart LR\nsubgraph g[\"@\"]\na\nend")]
    [InlineData("swimlane\na[\"@\"]")]
    [InlineData("agentflow\na[\"@\"]")]
    [InlineData("sankey\na,@,1")]
    [InlineData("block\na[\"@\"]")]
    [InlineData("kanban\na[@]")]
    [InlineData("mindmap\nroot\n a[\"@\"]")]
    [InlineData("requirementDiagram\nrequirement \"@\" {\nid: 1\n}")]
    [InlineData("architecture-beta\nservice a(server)[@]")]
    public void WrittenBreaks_AreBreaks(string source) {
        foreach (string label in (string[])["|two", "one||two", "one|two|three"])
            Assert.Equal(Lines(label.Replace("|", "<br>", StringComparison.Ordinal)), Lines(label.Replace("|", "\\n", StringComparison.Ordinal)));

        // The page, and the height each line of text stands at.
        string Lines(string label) {
            string svg = SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(
                MermaidDiagram.Arrange(source.Replace("@", label, StringComparison.Ordinal))), new RasterOptions());
            return string.Join(' ', PageAndLines().Matches(svg).Select(static match => match.Groups[1].Success ? match.Groups[1].Value : match.Value));
        }
    }

    /// <summary>In a double-quoted metadata string YAML reads \n as a line feed, so an empty line there goes; in brackets it is a written break.</summary>
    [Theory]
    [InlineData("flowchart LR\na@{ label: \"x\\n\\ny\" }", 73)]
    [InlineData("flowchart LR\na[\"x\\n\\ny\"]", 89)]
    [InlineData("flowchart LR\na@{ label: 'x\\n\\ny' }", 89)]
    public void EscapedLineFeedInMetadata_IsNoWrittenBreak(string source, float height) =>
        Assert.Equal(height, Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source)).GetSize().Height, 1f);

    [Theory]
    [MemberData(nameof(Places))]
    public void BareBackticks_AreText(string section, string source) {
        Assert.NotEmpty(section);
        source = source.Replace("@", "`a **b** _c_`", StringComparison.Ordinal);
        string drawn = string.Join(' ', Labels(source).Select(static label => label.Value));
        Assert.Contains("`a **b** _c_`", drawn, StringComparison.Ordinal);
        Assert.Contains("`a **b** _c_`", Cells(source), StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Places))]
    public void QuotedBackticks_AreMarkdown(string section, string source) {
        Assert.NotEmpty(section);
        source = source.Replace("@", "\"`a **b** _c_`\"", StringComparison.Ordinal);
        List<GeometryLabel> labels = Labels(source);
        Assert.Contains(labels, static label => label.Value.Trim() == "b" && (label.Decoration & LabelDecoration.Bold) != 0);
        Assert.Contains(labels, static label => label.Value.Trim() == "c" && (label.Decoration & LabelDecoration.Italic) != 0);
        Assert.DoesNotContain(labels, static label => label.Value.AsSpan().ContainsAny("*`\""));
        // A tree in cells is written so that it reads back as its source (D488 in Mermaid 13), marks included.
        Assert.Contains(section == "treeView" ? "\"`a **b** _c_`\"" : "a b c", Cells(source), StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Places))]
    public void MarkdownAlwaysOn_ReadsEveryLabel(string section, string source) {
        string label = source.Replace("@", "a **b** x", StringComparison.Ordinal), code = source.Replace("@", "`a **b**`", StringComparison.Ordinal);
        foreach (string config in (string[])["---\nconfig:\n  markdownAlwaysOn: true\n---\n", $"---\nconfig:\n  {section}:\n    markdownAlwaysOn: true\n---\n"]) {
            Assert.Contains(Labels(config + label), static label => label.Value.Trim() == "b" && (label.Decoration & LabelDecoration.Bold) != 0);
            // In a code span the other marks are text.
            Assert.Contains(Labels(config + code), static label => label.Value.Contains("**b**", StringComparison.Ordinal) && label.FontFamily == LabelFont.MonospaceFamily);
            if (section == "treeView")
                continue; // Its cells read back as the source.
            Assert.Contains("a b x", Cells(config + label), StringComparison.Ordinal);
            string cells = Cells(config + code);
            Assert.Contains("a **b**", cells, StringComparison.Ordinal);
            Assert.DoesNotContain("`", cells, StringComparison.Ordinal);
        }
        // The section's own value wins over the one at the top level.
        Assert.Contains(Labels($"---\nconfig:\n  markdownAlwaysOn: true\n  {section}:\n    markdownAlwaysOn: false\n---\n{label}"), static label => label.Value.Contains("**b**", StringComparison.Ordinal));
    }

    /// <summary>`init.py` is another file than `__init__.py`; a name of several words is read as any label is.</summary>
    [Fact]
    public void FileNames_KeepTheirUnderscores() {
        const string On = "---\nconfig:\n  markdownAlwaysOn: true\n---\ntreeView-beta\n  ";
        Assert.Contains(Labels(On + "__init__.py"), static label => label.Value == "__init__.py");
        Assert.Contains(Labels(On + "the __init__ file"), static label => label.Value.Trim() == "init" && (label.Decoration & LabelDecoration.Bold) != 0);
        Assert.Contains(Labels(On + "\"__init__.py\""), static label => label.Value.Trim() == "init" && (label.Decoration & LabelDecoration.Bold) != 0);
    }

    /// <summary>A label whose quotes are its type's own syntax: they are gone when it is read, and still make it a markdown string.</summary>
    [Theory]
    [InlineData("packet-beta\n0-31: @")]
    [InlineData("radar-beta\naxis a[@], b, c\ncurve x{1, 2, 3}")]
    [InlineData("radar-beta\naxis a, b, c\ncurve x[@]{1, 2, 3}")]
    [InlineData("cynefin-beta\nclear\n  @")]
    [InlineData("treemap-beta\n@: 1")]
    [InlineData("C4Context\nPerson(a, @)")]
    [InlineData("agentflow\nA[@]")]
    [InlineData("erDiagram\nA {\n  string n @\n}")]
    [InlineData("xychart\ntitle @\nx-axis [a, b]\nline [1, 2]")]
    [InlineData("xychart\nx-axis @ [a, b]\nline [1, 2]")]
    [InlineData("xychart\nx-axis [a, b]\ny-axis @ 0 --> 3\nline [1, 2]")]
    [InlineData("xychart\nx-axis [@, b]\nline [1, 2]")]
    [InlineData("xychart\nx-axis [a, b]\nline @ [1, 2]")]
    [InlineData("xychart\nx-axis [a, b]\nline [1 @, 2]")]
    public void QuotesOfTheSyntax_CountToo(string source) {
        string marked = source.Replace("@", "\"`a **b** _c_`\"", StringComparison.Ordinal), plain = source.Replace("@", "\"a **b** x\"", StringComparison.Ordinal);
        const string On = "---\nconfig:\n  markdownAlwaysOn: true\n---\n";
        Assert.Contains(Labels(marked), static label => label.Value.Trim() == "b" && (label.Decoration & LabelDecoration.Bold) != 0);
        Assert.Contains("a b c", Cells(marked), StringComparison.Ordinal);
        Assert.Contains(Labels(On + plain), static label => label.Value.Trim() == "b" && (label.Decoration & LabelDecoration.Bold) != 0);
        Assert.Contains("a b x", Cells(On + plain), StringComparison.Ordinal);
    }

    /// <summary>A stage and a link of a Wardley map break at a line break, and an annotation's lines all start at its box's edge.</summary>
    [Fact]
    public void WardleyLabels_BreakAndStartTogether() {
        List<GeometryLabel> labels = Labels("wardley-beta\nevolution \"s1\\ns2\" -> b -> c -> d\ncomponent A [0.8, 0.5]\ncomponent B [0.3, 0.5]\nA -> B; l1\\nl2\n"
            + "annotations [0.2, 0.1]\nannotation 1, [0.4, 0.4] \"a <b>b</b><br>next\"\n");
        foreach (string line in (string[])["s1", "s2", "l1", "l2"])
            Assert.Single(labels, label => label.Value == line);
        Assert.Equal(labels.Single(static label => label.Value.StartsWith("1. a", StringComparison.Ordinal)).X, labels.Single(static label => label.Value == "next").X, 0.01f);
    }

    /// <summary>A label that a map wraps to many widths in turn: at 24,000 characters it took 13 s and more when each word measured its whole line.</summary>
    [Theory]
    [InlineData("`a ")]
    [InlineData("**b**\u00ad")]
    public void VennLabelOfManyRuns_IsFittedInEvenTime(string unit) {
        string label = string.Concat(Enumerable.Repeat(unit, 24_000 / unit.Length));
        TakesUnder(4, () => MermaidDiagram.Arrange($"---\nconfig:\n  markdownAlwaysOn: true\n---\nvenn-beta\nset A[\"{label}\"]\nset B[\"b\"]", new PixelLayoutOptions { MaxLabelLength = 1_000_000 }));
    }

    /// <summary>The best of three, for the tests beside this one take the processor too. Time that grew with the square would miss the limit each time.</summary>
    private static void TakesUnder(double seconds, Action run) {
        double best = double.MaxValue;
        for (int i = 0; i < 3 && best >= seconds; i++) {
            long start = Stopwatch.GetTimestamp();
            run();
            best = Math.Min(best, Stopwatch.GetElapsedTime(start).TotalSeconds);
        }
        Assert.True(best < seconds, $"{best:F1} s");
    }

    [GeneratedRegex(">([^<>\\n]+)<")]
    private static partial Regex DrawnText();

    private const string Soft = "aa bb supercali\u00adfragi\u00adlistic\u00adexpiali\u00addocious\u00adnessful\u00adlyandsoon\u00adcounterrevo\u00adlution\u00adaries";

    /// <summary>
    /// A word breaks at a soft hyphen in a label of any type, with a hyphen where the line ends and none elsewhere. The lines are
    /// Mermaid 13's (core text label.ts wrap).
    /// </summary>
    [Theory]
    [InlineData("flowchart LR\nA[\"@\"]", "aa bb supercali-|fragilisticexpiali-|dociousnessful-|lyandsoon-|counterrevolution-|aries")]
    [InlineData("flowchart LR\nA -->|\"@\"| B", "aa bb supercalifragilisticexpiali-|dociousnessfullyandsoon-|counterrevolutionaries")]
    [InlineData("agentflow-beta LR\nA@{label: \"@\"}", "aa bb supercali-|fragilisticexpiali-|dociousnessful-|lyandsoon-|counterrevolution-|aries")]
    [InlineData("%%{init:{\"sequence\":{\"wrap\":true}}}%%\nsequenceDiagram\nA->>B: @", "aa bb supercalifragilistic-|expialidociousnessful-|lyandsooncounterrevo-|lutionaries")]
    [InlineData("classDiagram\nclass A[\"@\"]", "aa bb supercalifragilisticexpialidociousnessfullyandsooncounterrevolutionaries")]
    [InlineData("stateDiagram-v2\nA --> B : @", "aa bb supercalifragilisticexpiali-|dociousnessfullyandsoon-|counterrevolutionaries")]
    [InlineData("erDiagram\nA[\"@\"]", "aa bb supercali-|fragilisticexpiali-|dociousnessful-|lyandsoon-|counterrevolution-|aries")]
    [InlineData("mindmap\n  root(@)", "aa bb supercalifragilistic-|expialidociousnessful-|lyandsooncounterrevolution-|aries")]
    [InlineData("kanban\n  c1[@]", "aa bb supercalifragilistic-|expialidociousnessful-|lyandsooncounterrevolution-|aries")]
    [InlineData("journey\nsection @\na: 5: Me", "aa bb supercalifragi-|listicexpialidocious-|nessfullyandsoon-|counterrevolutionaries")]
    [InlineData("architecture-beta\nservice a(server)[@]", "aa bb supercali-|fragilisticexpiali-|dociousnessful-|lyandsoon-|counterrevolution-|aries")]
    [InlineData("sequenceDiagram\nA->>B: @", "aa bb supercalifragilisticexpialidociousnessfullyandsooncounterrevolutionaries")]
    public void SoftHyphen_BreaksAWordInEveryLabel(string source, string lines) {
        string[] expected = lines.Split('|');
        string text = source.Replace("@", Soft, StringComparison.Ordinal).Replace("A" + Soft + "{", "A@{", StringComparison.Ordinal);
        PixelScene scene = MermaidDiagram.Arrange(text, new PixelLayoutOptions { AvailableWidth = 800, Theme = DiagramTheme.Mermaid13 });
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Equal(expected, DrawnText().Matches(svg).Select(static match => match.Groups[1].Value).Where(expected.Contains).Distinct());
    }

    /// <summary>The words a part reads as have neither the soft hyphens nor the breaks taken at them; a zero-width space breaks a word without a hyphen.</summary>
    [Fact]
    public void BreakHints_LeaveTheWordsOfAPart() {
        PixelText Wrapped(string text, bool literal = false) => new(text.AsMemory(), new LabelFont(), 40, false, literal: literal);
        Assert.Equal(["co-", "operate"], Wrapped("co\u00adoperate").Lines.ToArray().Select(static line => line.Text));
        Assert.Equal("cooperate", Wrapped("co\u00adoperate").Whole);
        Assert.Equal(["request\u200b", "handler"], Wrapped("request\u200bhandler").Lines.ToArray().Select(static line => line.Text));
        Assert.Equal("co\u00adoperate", Assert.Single(Wrapped("co\u00adoperate", literal: true).Lines.ToArray()).Text);
    }

    /// <summary>A long chain of soft hyphens is not gone through to its end for each of its lines.</summary>
    [Fact]
    public void SoftHyphens_WrapInEvenTime() {
        string label = string.Concat(Enumerable.Repeat("ab\u00ad", 100_000));
        TakesUnder(2, () => Assert.True(new PixelText(label.AsMemory(), new LabelFont(), 200, false).Lines.Count > 1_000));
    }

    /// <summary>JSON, a grammar and a commit's id are written as they are.</summary>
    [Theory]
    [InlineData("json-beta\n{\"@\": 1}")]
    [InlineData("railroad-beta\nrule = terminal(\"@\") ;")]
    [InlineData("gitGraph\ncommit id:\"@\"")]
    public void SoftHyphen_StaysInWhatIsNotALabel(string source) =>
        Assert.Contains(Labels(source.Replace("@", Soft, StringComparison.Ordinal)), static label => label.Value == Soft);

    /// <summary>Marks at a turned axis title, in a gantt marker, in a rail's description, on a name's second line and in a comment are drawn.</summary>
    [Theory]
    [InlineData("xychart\nx-axis [a, b]\ny-axis \"t <b>b</b> H<sub>2</sub>O\" 0 --> 3\nline [1, 2]", "b", LabelDecoration.Bold)]
    [InlineData("gantt\ndateFormat YYYY-MM-DD\nsection s\nt :a, 2024-01-01, 9d\nm <b>b</b> x :vert, v, 2024-01-04, 0d", "b", LabelDecoration.Bold)]
    [InlineData("railroad-ebnf-beta\na = ? x <i>b</i> ? ;", "b", LabelDecoration.Italic)]
    [InlineData("requirementDiagram\nrequirement \"one\\nb\" {\nid: 1\n}", "b", LabelDecoration.Bold)]
    [InlineData("erDiagram\nA {\n  string n \"x `b` y\"\n}", "b", LabelDecoration.None)]
    public void Styles_AreDrawnAtEveryPlace(string source, string word, LabelDecoration decoration) =>
        Assert.Contains(Labels(source), label => label.Value.Trim() == word && (decoration == LabelDecoration.None ? label.FontFamily == LabelFont.MonospaceFamily : (label.Decoration & decoration) != 0));

    /// <summary>A sankey node or a participant with the name `__init__` keeps it; other names are read as any label is.</summary>
    [Theory]
    [InlineData("sankey-beta\n@,b,1")]
    [InlineData("sequenceDiagram\nparticipant @")]
    public void Names_KeepTheirUnderscores(string source) {
        const string On = "---\nconfig:\n  markdownAlwaysOn: true\n---\n";
        Assert.Contains("__init__", Cells(On + source.Replace("@", "__init__", StringComparison.Ordinal)), StringComparison.Ordinal);
        Assert.Contains(Labels(On + source.Replace("@", "__init__", StringComparison.Ordinal)), static label => label.Value.Contains("__init__", StringComparison.Ordinal));
        Assert.DoesNotContain("_", Cells(On + source.Replace("@", "the __init__ x", StringComparison.Ordinal)), StringComparison.Ordinal);
    }

    /// <summary>A point's label without a blank is broken into lines; one of 100 letters refused the whole chart.</summary>
    [Theory]
    [InlineData(60)]
    [InlineData(100)]
    public void XYChartPointLabel_WithoutABlankIsDrawn(int length) {
        List<GeometryLabel> labels = Labels($"xychart\nline [1 \"{new string('w', length)}\", 2]");
        Assert.Equal(length, labels.Sum(static label => label.Value.Count(static letter => letter == 'w')));
        Assert.NotEmpty(Labels($"xychart\nline [1 \"{new string('w', 1_900)}\", 2]"));
    }

    /// <summary>A sankey node's label breaks at a written <c>\n</c> as markdown too, in pixels and in cells.</summary>
    [Theory]
    [InlineData("---\nconfig:\n  markdownAlwaysOn: true\n---\nsankey-beta\n\"one\\ntwo\",b,1")]
    [InlineData("sankey-beta\n\"`one\\ntwo`\",b,1")]
    [InlineData("sankey-beta\n\"`**one**\\ntwo`\",b,1")]
    public void SankeyLabels_KeepTheirBreaks(string source) {
        Assert.Contains(Labels(source), static label => label.Value.Trim() == "one");
        using var context = new MermaidParserContext();
        string text = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(context.Parse(source))).ToText(CellCharset.Unicode);
        Assert.Contains("two", text, StringComparison.Ordinal);
        Assert.DoesNotContain(text.Split('\n'), static line => line.Contains("one", StringComparison.Ordinal) && line.Contains("two", StringComparison.Ordinal));
    }

    /// <summary>A node's colour is found by the name as written, whatever its label draws.</summary>
    [Fact]
    public void SankeyColours_AreFoundByTheNameAsWritten() {
        const string source = "---\nconfig:\n  markdownAlwaysOn: true\n  sankey:\n    nodeColors:\n      \"a **b**\": \"#123456\"\n---\nsankey-beta\na **b**,c,1";
        Assert.Contains("#123456", SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source), new RasterOptions()), StringComparison.Ordinal);
    }

    /// <summary>An icon reference in a label is drawn as written, with one warning, as in Mermaid 13.</summary>
    [Theory]
    [InlineData("flowchart LR\nA[\"fa:fa-user Person\"] --> B")]
    [InlineData("flowchart LR\nA -- \"fa:fa-user Person\" --> B")]
    [InlineData("flowchart LR\nsubgraph s[\"fa:fa-user Person\"]\nA\nend")]
    [InlineData("agentflow\nA[\"fa:fa-user Person\"] --> B")]
    [InlineData("agentflow\nA -->|\"fa:fa-user Person\"| B")]
    [InlineData("classDiagram\nclass A[\"fa:fa-user Person\"]")]
    [InlineData("classDiagram\nclass A\nnote \"fa:fa-user Person\"")]
    [InlineData("classDiagram\nA \"fa:fa-user Person\" --> B")]
    [InlineData("classDiagram\nclass A {\n fa:fa-user Person\n}")]
    [InlineData("stateDiagram-v2\nA : fa:fa-user Person")]
    [InlineData("stateDiagram-v2\nA --> B : fa:fa-user Person")]
    [InlineData("stateDiagram-v2\nA --> B\nnote right of A\n fa:fa-user Person\nend note")]
    [InlineData("stateDiagram-v2\nstate \"fa:fa-user Person\" as A")]
    [InlineData("erDiagram\nA[\"fa:fa-user Person\"] {\n string x\n}")]
    [InlineData("erDiagram\nA ||--o{ B : \"fa:fa-user Person\"")]
    [InlineData("erDiagram\nA {\n string x \"fa:fa-user Person\"\n}")]
    [InlineData("requirementDiagram\nelement \"fa:fa-user Person\" {\n}")]
    [InlineData("requirementDiagram\nrequirement a {\nid: 1\ntext: \"fa:fa-user Person\"\n}")]
    [InlineData("sequenceDiagram\nA->>B: fa:fa-user Person")]
    [InlineData("sequenceDiagram\nparticipant A as fa:fa-user Person")]
    [InlineData("sequenceDiagram\nNote over A: fa:fa-user Person")]
    [InlineData("sequenceDiagram\nloop fa:fa-user Person\nA->>B: x\nend")]
    [InlineData("sequenceDiagram\ntitle fa:fa-user Person\nA->>B: x")]
    [InlineData("pie\ntitle fa:fa-user Person\n\"a\" : 1")]
    [InlineData("pie\n\"fa:fa-user Person\" : 1")]
    [InlineData("gantt\ntitle fa:fa-user Person\nsection s\nt : 2024-01-01, 2d")]
    [InlineData("gantt\nsection fa:fa-user Person\nt : 2024-01-01, 2d")]
    [InlineData("mindmap\n(fa:fa-user Person)")]
    [InlineData("mindmap\nroot\n  [fa:fa-user Person]")]
    [InlineData("timeline\ntitle x\n2020 : fa:fa-user Person")]
    [InlineData("quadrantChart\ntitle fa:fa-user Person\nA: [0.2, 0.2]")]
    [InlineData("quadrantChart\nquadrant-1 \"fa:fa-user Person\"\nA: [0.2, 0.2]")]
    [InlineData("quadrantChart\n\"fa:fa-user Person\": [0.2, 0.2]")]
    [InlineData("sankey-beta\n\"fa:fa-user Person\",b,1")]
    [InlineData("xychart\ntitle \"fa:fa-user Person\"\nline [1,2]")]
    [InlineData("xychart\nx-axis [\"fa:fa-user Person\", b]\nline [1,2]")]
    [InlineData("xychart\ny-axis \"fa:fa-user Person\" 0 --> 3\nline [1,2]")]
    [InlineData("xychart\nline \"fa:fa-user Person\" [1,2]")]
    [InlineData("xychart\nline [1 \"fa:fa-user Person\",2]")]
    [InlineData("block\na[\"fa:fa-user Person\"]")]
    [InlineData("block\na -- \"fa:fa-user Person\" --> b")]
    [InlineData("packet\n0-31: \"fa:fa-user Person\"")]
    [InlineData("packet\ntitle fa:fa-user Person\n0-31: \"x\"")]
    [InlineData("kanban\n  c[fa:fa-user Person]\n    t[x]")]
    [InlineData("kanban\n  c[x]\n    t[fa:fa-user Person]")]
    [InlineData("architecture-beta\nservice a(server)[fa:fa-user Person]")]
    [InlineData("architecture-beta\ngroup g(cloud)[fa:fa-user Person]\nservice a(server)[x] in g")]
    [InlineData("radar-beta\ntitle fa:fa-user Person\naxis a, b, c\ncurve x{1,2,3}")]
    [InlineData("radar-beta\naxis a[\"fa:fa-user Person\"], b, c\ncurve x{1,2,3}")]
    [InlineData("radar-beta\naxis a, b, c\ncurve x[\"fa:fa-user Person\"]{1,2,3}")]
    [InlineData("treemap-beta\n\"fa:fa-user Person\": 1")]
    [InlineData("treemap-beta\n\"fa:fa-user Person\"\n  \"x\": 1")]
    [InlineData("venn-beta\nset A[\"fa:fa-user Person\"]\nset B[\"b\"]")]
    [InlineData("venn-beta\ntitle fa:fa-user Person\nset A")]
    [InlineData("ishikawa\nfa:fa-user Person\n  b")]
    [InlineData("ishikawa\na\n  fa:fa-user Person")]
    [InlineData("wardley-beta\ncomponent \"fa:fa-user Person\" [0.5, 0.5]")]
    [InlineData("wardley-beta\ntitle fa:fa-user Person\ncomponent A [0.5, 0.5]")]
    [InlineData("cynefin-beta\nclear\n  \"fa:fa-user Person\"")]
    [InlineData("cynefin-beta\ntitle fa:fa-user Person\nclear\n  \"x\"")]
    [InlineData("zenuml\nA->B: fa:fa-user Person")]
    [InlineData("zenuml\ntitle fa:fa-user Person\nA->B: x")]
    [InlineData("C4Context\nPerson(a, \"fa:fa-user Person\")")]
    [InlineData("C4Context\nPerson(a, \"x\", \"fa:fa-user Person\")")]
    [InlineData("C4Context\nPerson(a, \"x\")\nPerson(b, \"y\")\nRel(a, b, \"fa:fa-user Person\")")]
    [InlineData("C4Context\ntitle fa:fa-user Person\nPerson(a, \"x\")")]
    public void IconReferences_AreDrawnAsWrittenAndWarn(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument pixels = context.Parse(source);
        string svg = TagsAndBlanks().Replace(SvgEncoder.EncodeToString(MermaidDiagram.Arrange(pixels)!, new RasterOptions()), "");
        Assert.Contains("fa:fa-userPerson", svg, StringComparison.Ordinal);
        Assert.Single(pixels.Diagnostics.ToArray(), static item => item.Code == DiagnosticCode.IconNotRendered);
        MermaidDocument cells = context.Parse(source);
        Assert.Contains("fa:fa-user", Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(cells, new TextLayoutOptions { Width = 160 })).ToText(CellCharset.Unicode), StringComparison.Ordinal);
        Assert.Single(cells.Diagnostics.ToArray(), static item => item.Code == DiagnosticCode.IconNotRendered);
    }

    /// <summary>Mermaid 13 looks for no icon in these texts, which it draws as written too.</summary>
    [Theory]
    [InlineData("gitGraph\ncommit id: \"fa:fa-user Person\"")]
    [InlineData("treeView-beta\n\"fa:fa-user Person\"")]
    [InlineData("railroad-ebnf-beta\na = \"fa:fa-user Person\" ;")]
    [InlineData("---\ntitle: fa:fa-user Person\n---\nflowchart LR\nA")]
    public void IconReferences_InPlainTextDoNotWarn(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument pixels = context.Parse(source);
        string svg = TagsAndBlanks().Replace(SvgEncoder.EncodeToString(MermaidDiagram.Arrange(pixels)!, new RasterOptions()), "");
        Assert.Contains("fa:fa-userPerson", svg, StringComparison.Ordinal);
        Assert.DoesNotContain(pixels.Diagnostics.ToArray(), static item => item.Code == DiagnosticCode.IconNotRendered);
        MermaidDocument cells = context.Parse(source);
        Assert.Contains("fa:fa-user", Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(cells, new TextLayoutOptions { Width = 160 })).ToText(CellCharset.Unicode), StringComparison.Ordinal);
        Assert.DoesNotContain(cells.Diagnostics.ToArray(), static item => item.Code == DiagnosticCode.IconNotRendered);
    }

    /// <summary>A kanban card's lines start at its left, styled or not, in pixels and in cells, as in Mermaid 13.</summary>
    [Theory]
    [InlineData("kanban\nc[x]\n  a[longer one<br>two]")]
    [InlineData("kanban\nc[x]\n  a[longer <b>one</b><br>two]")]
    public void KanbanCards_StartEachLineAtTheLeft(string source) {
        List<GeometryLabel> labels = Labels(source);
        Assert.Equal(labels.Single(static label => label.Value.StartsWith("longer", StringComparison.Ordinal)).X, labels.Single(static label => label.Value == "two").X, 1);
        using var context = new MermaidParserContext();
        string[] lines = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(context.Parse(source))).ToText(CellCharset.Unicode).Split('\n');
        Assert.Equal(lines.Single(static line => line.Contains("longer", StringComparison.Ordinal)).IndexOf("longer", StringComparison.Ordinal),
            lines.Single(static line => line.Contains("two", StringComparison.Ordinal)).IndexOf("two", StringComparison.Ordinal));
    }

    /// <summary>The lines of a gantt name beside its bar start at one place, right or left of it; a vertical marker's are centred.</summary>
    [Theory]
    [InlineData("gantt\nsection s\nlonger one<br>two: 2024-01-01, 1d\nx: 2024-01-01, 90d", true)]
    [InlineData("gantt\nsection s\nlonger <b>one</b><br>two: 2024-01-01, 1d\nx: 2024-01-01, 90d", true)]
    [InlineData("gantt\nsection s\nlonger one<br>two: 2024-03-29, 1d\nx: 2024-01-01, 90d", true)]
    [InlineData("gantt\nsection s\nlonger <b>one</b><br>two: 2024-03-29, 1d\nx: 2024-01-01, 90d", true)]
    [InlineData("gantt\nsection s\nlonger <b>one</b><br>two: vert, 2024-02-01, 1d\nx: 2024-01-01, 90d", false)]
    public void GanttNames_StartEachLineAtOnePlace(string source, bool same) {
        List<GeometryLabel> labels = Labels(source);
        float first = labels.First(static label => label.Value.StartsWith("longer", StringComparison.Ordinal)).X, second = labels.First(static label => label.Value == "two").X;
        Assert.Equal(same, MathF.Abs(first - second) < 0.1f);
    }

    /// <summary>A name of two lines is one line of a list below a text drawing, so that no line of it reads as an entry of its own.</summary>
    [Theory]
    [InlineData("treemap-beta\n\"a\"\n  \"one<br>two\": 1", "one two  1")]
    [InlineData("packet\n0-1: \"one<br>two\"\n2-31: \"x\"", "0-1 one two")]
    [InlineData("treeView-beta\n\"`a b`/\"\n  c", "\"`a b`/\"")]
    public void TextLists_KeepANameWhole(string source, string expected) {
        using var context = new MermaidParserContext();
        Assert.Contains(expected, Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(context.Parse(source), new TextLayoutOptions { Width = 60 })).ToText(CellCharset.Unicode), StringComparison.Ordinal);
    }

    /// <summary>A number is a value, not a list item: <c>1.</c> as a category stays under the setting.</summary>
    [Fact]
    public void XYChartNumbers_AreNoMarkdown() {
        const string source = "---\nconfig:\n  markdownAlwaysOn: true\n---\nxychart\nx-axis [1., 2]\nbar [1, 2]";
        Assert.Contains(Labels(source), static label => label.Value == "1.");
        Assert.Contains(" 1. ", Cells(source), StringComparison.Ordinal);
    }

    /// <summary>Two categories of an xychart that read alike but are written differently each keep their place in cells.</summary>
    [Fact]
    public void XYChartCategories_AreOneOnlyWhenWrittenAlike() {
        Assert.DoesNotContain("×", Cells("xychart\nx-axis [\"a <b>b</b>\", \"a b\"]\nbar [1, 2]"), StringComparison.Ordinal);
        Assert.Contains("×", Cells("xychart\nx-axis [\"a b\", \"a b\"]\nbar [1, 2]"), StringComparison.Ordinal); // Two bars in one place share cells.
    }

    /// <summary>Long names of bars that share a cell go on in a second row, for one row is wider than any drawing in cells.</summary>
    [Fact]
    public void XYChartNotes_GoOnInTheNextRow() {
        string name = new('n', 60), text = Cells($"xychart\nx-axis [{name}, b]\nbar \"p{name}\" [3, 4]\nbar \"q{name}\" [2, 3]");
        Assert.Contains($"p{name} ({name}, 3)", text, StringComparison.Ordinal);
        Assert.Contains($"q{name} ({name}, 2)", text, StringComparison.Ordinal);
    }

    /// <summary>A pie and a tree view read a markdown string in single quotes too; a Wardley map does not.</summary>
    [Theory]
    [InlineData("pie\n'`a **b**`' : 1", true)]
    [InlineData("treeView-beta\n  '`a **b**`'", true)]
    [InlineData("wardley-beta\ncomponent '`a **b**`' [0.5, 0.5]", false)]
    public void SingleQuotes(string source, bool markdown) =>
        Assert.Equal(markdown, Labels(source).Exists(static label => label.Value.Trim() == "b" && (label.Decoration & LabelDecoration.Bold) != 0));

    /// <summary>A condition is an expression: its stars are no marks, whatever the setting.</summary>
    [Fact]
    public void ZenUmlCondition_KeepsItsStars() {
        const string source = "---\nconfig:\n  markdownAlwaysOn: true\n---\nzenuml\nif(x *y* z) {\n  A.go()\n}";
        Assert.Contains("x *y* z", string.Join(' ', Labels(source).Select(static label => label.Value)), StringComparison.Ordinal);
        Assert.Contains("x *y* z", Cells(source), StringComparison.Ordinal);
    }

    /// <summary>A line break in a ZenUML message breaks its line in cells, as in pixels.</summary>
    [Fact]
    public void ZenUmlMessage_BreaksItsLineInCells() =>
        Assert.DoesNotContain("<br>", Cells("zenuml\nA->B: one<br>two"), StringComparison.Ordinal);

    /// <summary>Under the setting a member's visibility stays: Mermaid 13 draws <c>- name</c> as a bullet.</summary>
    [Fact]
    public void ClassMembers_KeepTheirVisibility() {
        const string source = "---\nconfig:\n  class:\n    markdownAlwaysOn: true\n---\nclassDiagram\nclass A {\n  - x _i_\n  +m a `code` b\n  List~_t_~ v\n}";
        List<GeometryLabel> labels = Labels(source);
        Assert.Contains(labels, static label => label.Value.StartsWith("- x", StringComparison.Ordinal));
        Assert.Contains(labels, static label => label.Value == "i" && (label.Decoration & LabelDecoration.Italic) != 0);
        Assert.Contains(labels, static label => label.Value == "code" && label.FontFamily == LabelFont.MonospaceFamily);
        Assert.Contains("- x i", Cells(source), StringComparison.Ordinal);
        Assert.Contains("List<t> v", Cells(source), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"`a`\"", false, "a", true)]
    [InlineData(" \"`a`\" ", true, "a", true)]
    [InlineData("`a`", true, "`a`", false)]
    [InlineData("\"a\"", true, "a", false)]
    [InlineData("\"a\"", false, "\"a\"", false)]
    [InlineData("\"`a` `b`\"", true, "`a` `b`", false)]
    [InlineData("\"``\"", true, "", true)]
    [InlineData("\"", true, "\"", false)]
    [InlineData("\"`\"", true, "`", false)]
    [InlineData("`", true, "`", false)]
    public void TakeMarkdownString_ReadsTheWrapper(string written, bool unquote, string expected, bool markdown) {
        ReadOnlySpan<char> text = written;
        Assert.Equal(markdown, MermaidLabelText.TakeMarkdownString(ref text, unquote));
        Assert.Equal(expected, text.ToString());
    }

    /// <summary>Unclosed marks, and one word of very many runs, cost no more than their length: 1.4 s at 32,000 characters before, which grew with its square.</summary>
    [Theory]
    [InlineData("", "**a ")]
    [InlineData("---\nconfig:\n  markdownAlwaysOn: true\n---\n", "**a ")]
    [InlineData("---\nconfig:\n  markdownAlwaysOn: true\n---\n", "`a")]
    [InlineData("---\nconfig:\n  markdownAlwaysOn: true\n---\n", "`` ` ")]
    public void HostileMarks_AreReadInEvenTime(string config, string unit) {
        string label = string.Concat(Enumerable.Repeat(unit, 160_000 / unit.Length));
        var options = new PixelLayoutOptions { MaxLabelLength = 1_000_000 };
        foreach (string source in (string[])["classDiagram\nA --> B : @", "pie\ntitle @\n\"x\" : 1", "zenuml\nA->B: @"]) {
            TakesUnder(10, () => MermaidDiagram.Arrange(config + source.Replace("@", label, StringComparison.Ordinal), options));
        }
    }

    /// <summary>What Mermaid 13 looks for before it warns of markdown that is drawn as written (core text/markdown-warning.ts).</summary>
    [GeneratedRegex(@"\$\$[\s\S]*?\$\$|`[^`]*`|(?<![A-Za-z0-9_])(\*\*?|__?)[^\s*_][^\n]*?(?<![\s*_])\1(?![.]?[A-Za-z0-9_])")]
    private static partial Regex Pairs();
    [GeneratedRegex(@"<[^>]+>|\s")]
    private static partial Regex TagsAndBlanks();

    [Fact]
    public void HasMarkdown_FindsWhatMermaidsPatternFinds() {
        const string Alphabet = "**__**__ab.`$ \n$-";
        uint state = 5;
        int found = 0;
        for (int i = 0; i < 200_000; i++) {
            var text = new char[1 + (i % 13)];
            for (int at = 0; at < text.Length; at++)
                text[at] = Alphabet[(int)(((state = (state * 1_664_525) + 1_013_904_223) >> 12) % (uint)Alphabet.Length)];
            string label = new(text);
            bool expected = Pairs().Matches(label).Any(match => label[match.Index] is '*' or '_');
            Assert.True(expected == LabelWarnings.HasMarkdown(label, images: false), label);
            found += expected ? 1 : 0;
        }
        Assert.InRange(found, 1_000, 199_000);
    }
}
