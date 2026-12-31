using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Parsing.Styles;

/// <summary>What every graph type reads from <c>style</c>, <c>classDef</c> and <c>linkStyle</c>, against Mermaid 13.0.0.</summary>
public sealed class StyleValueTests {
    /// <summary>A text colour stays as written where it reads badly; one that paints nothing keeps the ink the text had, with a notice.</summary>
    [Theory]
    [InlineData("flowchart LR\nA[Word]\nstyle A fill:#ffff00,color:#ffff66", "#ffff66")]
    [InlineData("stateDiagram-v2\nWord\nstyle Word fill:#ffff00,color:#ffff66", "#ffff66")]
    [InlineData("json-beta\nclassDef hot fill:#ffff00,color:#ffff66\nclass a hot\n{ \"a\": \"Word\" }", "#ffff66")]
    [InlineData("yaml-beta\nclassDef hot fill:#ffff00,color:#ffff66\nclass a hot\n---\na: Word\n", "#ffff66")]
    [InlineData("C4Context\nSystem(b, \"Word\")\nUpdateElementStyle(b, $bgColor=\"#ffff00\", $fontColor=\"#ffff66\")", "#ffff66")]
    [InlineData("venn-beta\nset A[\"Word\"]\nstyle A fill:#ffff00,color:#ffff66", "#ffff66")]
    [InlineData("flowchart LR\nA[Word]\nstyle A fill:#ffff00,color:none", null)]
    [InlineData("stateDiagram-v2\nWord\nstyle Word fill:#ffff00,color:transparent", null)]
    [InlineData("json-beta\nclassDef hot fill:#ffff00,color:rgb(1 2 3 / 0)\nclass a hot\n{ \"a\": \"Word\" }", null)]
    [InlineData("C4Context\nSystem(b, \"Word\")\nUpdateElementStyle(b, $bgColor=\"#ffff00\", $fontColor=\"none\")", null)]
    [InlineData("c4-beta\nsoftwareSystem b \"Word\" :::hot\nstyle hot fill:#ffff00\nstyle hot color:transparent", null)]
    [InlineData("venn-beta\nset A[\"Word\"]\nstyle A color:none", null)]
    public void TextColour_StaysAsWritten_UnlessItPaintsNothing(string source, string? ink) {
        XElement word = Draw(source, out Diagnostic[]? diagnostics).Descendants().Last(static element => element.Name.LocalName == "text" && element.Value.Contains("Word", StringComparison.Ordinal));
        string drawn = word.Attribute("fill")!.Value;
        if (ink is not null) {
            Assert.Equal(ink, drawn);
        }
        else {
            Assert.StartsWith("#", drawn);
            Assert.Null(word.Attribute("fill-opacity"));
            Assert.NotEmpty(diagnostics);
        }
    }

    private const string Hot = "fill:#ff9966", Cold = "fill:#6699ff", Classes = "\nclassDef hot " + Hot + "\nclassDef cold " + Cold + "\n";

    /// <summary>
    /// The classes of a box count in the order of their statements, whichever form each has (<c>:::</c>, <c>class</c>, <c>cssClass</c>), and
    /// <c>style</c> wins over them wherever it stands.
    /// </summary>
    [Theory]
    [InlineData("flowchart LR" + Classes + "class A cold\nA:::hot --> B", true)]
    [InlineData("flowchart LR" + Classes + "A:::hot --> B\nclass A cold", false)]
    [InlineData("flowchart LR" + Classes + "class A hot\nA:::hot --> B\nclass A cold", false)]
    [InlineData("flowchart LR" + Classes + "class G cold\nsubgraph G\nA\nend\nG:::hot --> B", true)]
    [InlineData("flowchart LR" + Classes + "style A " + Hot + "\nA:::cold --> B", true)]
    [InlineData("swimlane-beta\nsubgraph L\nA\nend" + Classes + "class A cold\nA:::hot", true)]
    [InlineData("agentflow-beta LR\nA[x]" + Classes + "class A cold\nA:::hot", true)]
    [InlineData("stateDiagram-v2" + Classes + "class A cold\nA:::hot --> B", true)]
    [InlineData("stateDiagram-v2" + Classes + "A:::hot --> B\nclass A cold", false)]
    [InlineData("stateDiagram-v2" + Classes + "A --> B\nclass A cold\nA:::hot", true)]
    [InlineData("stateDiagram-v2" + Classes + "style A " + Hot + "\nclass A cold\nA:::cold --> B", true)]
    [InlineData("classDiagram\nclass A" + Classes + "cssClass \"A\" cold\nclass A:::hot", true)]
    [InlineData("classDiagram\nclass A:::hot" + Classes + "cssClass \"A\" cold", false)]
    [InlineData("classDiagram\nclass A~T~" + Classes + "cssClass \"A\" cold\nclass A~T~:::hot", true)]
    [InlineData("erDiagram" + Classes + "class A cold\nA:::hot {\nint x\n}", true)]
    [InlineData("erDiagram" + Classes + "A:::hot\nclass A cold", false)]
    [InlineData("requirementDiagram\nelement A {\ntype: x\n}" + Classes + "class A cold\nA:::hot", true)]
    [InlineData("requirementDiagram\nelement A:::hot {\ntype: x\n}" + Classes + "class A cold", false)]
    [InlineData("requirementDiagram\nelement A {\ntype: x\n}" + Classes + "style A " + Hot + "\nclass A cold", true)]
    [InlineData("usecase" + Classes + "class A cold\nactor A:::hot", true)]
    [InlineData("usecase" + Classes + "actor A:::hot\nclass A cold", false)]
    [InlineData("block\nA" + Classes + "class A cold\nclass A hot", true)]
    [InlineData("block\nA" + Classes + "style A " + Hot + "\nclass A cold", true)]
    [InlineData("json-beta" + Classes + "class a cold\nclass a hot\n{ \"a\": 1 }", true)]
    public void Classes_CountInTheOrderTheyWereWritten(string source, bool hot) {
        string svg = Draw(source, out Diagnostic[]? diagnostics).ToString();
        Assert.Empty(diagnostics);
        Assert.Contains(hot ? "#ff9966" : "#6699ff", svg, StringComparison.Ordinal);
        Assert.DoesNotContain(hot ? "#6699ff" : "#ff9966", svg, StringComparison.Ordinal);
    }

    /// <summary>How each type that takes classes writes them: the header with a box, a class and a style of it, and one more box.</summary>
    private static (string Head, string Class, string Style) Form(string type) => type switch {
        "flowchart" => ("flowchart LR\nA", "class A", "style A"),
        "swimlane" => ("swimlane-beta\nA", "class A", "style A"),
        "agentflow" => ("agentflow-beta LR\nA[x]", "class A", "style A"),
        "state" => ("stateDiagram-v2\nA", "class A", "style A"),
        "class" => ("classDiagram\nclass A", "cssClass \"A\"", "style A"),
        "er" => ("erDiagram\nA", "class A", "style A"),
        "block" => ("block\nA", "class A", "style A"),
        "requirement" => ("requirementDiagram\nelement A {\ntype: x\n}", "class A", "style A"),
        "usecase" => ("usecase\nactor A", "class A", "style A"),
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

    /// <summary>300 classes, styled boxes and classes on one box draw in SVG, as in Mermaid 13, and classes and styles in text too.</summary>
    [Theory]
    [InlineData("flowchart")]
    [InlineData("swimlane")]
    [InlineData("agentflow")]
    [InlineData("state")]
    [InlineData("class")]
    [InlineData("er")]
    [InlineData("block")]
    [InlineData("requirement")]
    [InlineData("usecase")]
    public void StyleEntries_HaveOneLimitInEveryType(string type) {
        (string head, string assign, string style) = Form(type);
        string classes = head + "\n" + Lines(300, static i => $"classDef c{i} fill:#00{i:x4}") + Lines(300, i => $"{assign} c{i}");
        Assert.Contains("#00012b", Draw(classes, out Diagnostic[]? diagnostics).ToString(), StringComparison.Ordinal);
        Assert.Empty(diagnostics);
        Assert.True(MermaidDiagram.TryArrangeText(classes, out _));
        // The styled boxes: one style a box, and the boxes a class names.
        (string box, int at) = (head[(head.IndexOf('\n') + 1)..], head.IndexOf('\n') + 1);
        string boxes = head[..at] + Lines(100, i => Numbered(box, i));
        foreach (string styled in new[] { Lines(100, i => $"{Numbered(style, i)} fill:#ff9966"), "classDef hot fill:#ff9966\n" + Lines(100, i => $"{Numbered(assign, i)} hot") }) {
            Assert.Equal(100, Draw(boxes + styled, out diagnostics).Descendants().Count(static element => (string?)element.Attribute("fill") == "#ff9966"));
            Assert.Empty(diagnostics);
        }
        // Past the host's limit the statement is reported, whichever table it fills.
        foreach (string over in new[] { "classDef a fill:red\nclassDef b fill:red\nclassDef c fill:red", $"{assign} a\n{assign} b\n{assign} c",
            $"{Numbered(style, 0)} fill:red\n{Numbered(style, 1)} fill:red\n{Numbered(style, 2)} fill:red" }) {
            using var context = new MermaidParserContext();
            using MermaidDocument document = context.ParseReused(head[..at] + Lines(3, i => Numbered(box, i)) + (over.StartsWith(assign, StringComparison.Ordinal) ? box + "\n" : "") + over);
            Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxStyleEntries = 2 }));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), static item => item.Severity == DiagnosticSeverity.Error);
            Assert.Equal(DiagnosticCode.StyleLimitExceeded, error.Code);
            Assert.Equal(over[(over.LastIndexOf('\n') + 1)..], document.Text(error.Span).ToString());
            Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxStyleEntries = 3 }));
        }

        static string Numbered(string statement, int i) {
            return statement.Replace("A", "A" + i, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Treemap_TakesAsManyClassesAsTheOtherTypes() {
        string source = "treemap-beta\n" + Lines(300, static i => $"\"N{i}\": 5:::c{i}") + Lines(300, static i => $"classDef c{i} fill:#00{i:x4}");
        string svg = Draw(source, out Diagnostic[]? diagnostics).ToString();
        Assert.Empty(diagnostics);
        Assert.Contains("#000000", svg, StringComparison.Ordinal);
        Assert.Contains("#00012b", svg, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        using MermaidDocument document = context.ParseReused(source);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxStyleEntries = 299 }));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.StyleLimitExceeded, error.Code);
        Assert.Equal("classDef c299 fill:#00012b", document.Text(error.Span).ToString());
    }

    /// <summary>Every C4 relation and element reads every update, so their number has the limit of the other types' styles, and their product a bound.</summary>
    [Theory]
    [InlineData("Rel(A, B, \"x\")", "UpdateRelStyle(A, B, $lineColor=\"red\")")]
    [InlineData("Rel($from=\"A\", $to=\"B\", $label=\"x\")", "UpdateRelStyle(A, B, $to=\"A\")")]
    [InlineData("", "UpdateElementStyle(A, $bgColor=\"red\")")]
    public void C4Updates_HaveTheLimitOfStyles(string relation, string update) {
        string source = $"C4Context\nPerson(A, \"a\")\nPerson(B, \"b\")\n{relation}\n" + Lines(4096, _ => update);
        using var context = new MermaidParserContext();
        using (MermaidDocument most = context.ParseReused(source))
            Assert.NotNull(MermaidDiagram.Arrange(most));
        using MermaidDocument document = context.ParseReused(source + update);
        Assert.Null(OrNull.Arrange(document));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), static item => item.Severity == DiagnosticSeverity.Error);
        Assert.Equal(DiagnosticCode.StyleLimitExceeded, error.Code);
        Assert.Equal(source.Length, error.Span.Start);
    }

    private static string Lines(int count, Func<int, string> line) => string.Concat(Enumerable.Range(0, count).Select(i => line(i) + "\n"));

    private const string Declarations = "fill:#f96,stroke-width:4px,rx:3,font-size:1em,color:none", Numbers =
        "stroke-width:1e400,rx:NaN,ry:-0,opacity:-0,font-size:9999999999px,letter-spacing:9999999999px,stroke-dasharray:1e400 -0,stroke-dashoffset:9999999999in,fill-opacity:1e400";

    /// <summary>
    /// Styles of any number, length and value end in a drawing or a report, and none of their text is in the SVG. The deadline is for a
    /// source that hangs: each of these takes well under a second warm.
    /// </summary>
    [Theory]
    [InlineData("flowchart")]
    [InlineData("swimlane")]
    [InlineData("agentflow")]
    [InlineData("state")]
    [InlineData("class")]
    [InlineData("er")]
    [InlineData("block")]
    [InlineData("requirement")]
    [InlineData("usecase")]
    public async Task HostileStyles_AreBounded(string type) {
        (string head, string assign, string style) = Form(type);
        head += "\n";
        string huge = "font-family:" + new string('q', 1 << 20) + ",fill:" + new string('1', 1 << 20), declarations = string.Join(',', Enumerable.Repeat(Declarations, 10));
        await Bounded(head + Lines(2000, i => $"classDef c{i} {declarations}\n{assign} c{i}"), draws: true);
        await Bounded(head + "classDef hot fill:#f96\n" + assign + " " + string.Join(',', Enumerable.Repeat("hot", 4096)), draws: true);
        await Bounded(head + "classDef hot fill:#f96\n" + assign + " " + string.Join(',', Enumerable.Repeat("hot", 5000)), draws: false);
        await Bounded(head + $"{style} {huge}", draws: true);
        await Bounded(head + $"classDef hot {huge}\n{assign} hot", draws: true);
        await Bounded(head + $"{style} {Numbers}", draws: true);
        // Mermaid 13's grammars of the last three have no parentheses in a style.
        await Bounded(head + $"{style} fill:rgb(1e400 NaN -0)", draws: type is not ("agentflow" or "er" or "requirement"));
    }

    [Theory]
    [InlineData("treemap-beta\n\"A\": 1:::hot\nclassDef hot ", "", true)]
    [InlineData("json-beta\nclassDef hot ", "\nclass a hot\n{ \"a\": 1 }", true)]
    [InlineData("json-beta\nstyle a ", "\n{ \"a\": 1 }", true)]
    [InlineData("venn-beta\nset A\nstyle A ", "", false)]
    [InlineData("c4-beta\nperson A \"A\"\nstyle A ", "", false)]
    [InlineData("C4Context\nPerson(A, \"A\")\nUpdateElementStyle(A, $bgColor=\"", "\")", false)]
    [InlineData("C4Context\nPerson(A, \"A\")\nPerson(B, \"B\")\nRel(A, B, \"x\")\nUpdateRelStyle(A, B, $offsetX=\"", "\")", false)]
    public async Task HostileStyleValues_AreBoundedInTheOtherTypes(string before, string after, bool css) {
        string[] values = css ? ["font-family:" + new string('q', 1 << 20), "fill:" + new string('1', 1 << 20), Numbers, "fill:rgb(1e400 NaN -0)"]
            : before.EndsWith('"') ? [new string('q', 1 << 20), new string('1', 1 << 20), "1e400", "NaN", "-0", "rgb(1e400 NaN -0)"]
            : ["fill:" + new string('q', 1 << 20), "fill:" + new string('1', 1 << 20), "stroke-width:1e400", "opacity:NaN", "stroke-width:-0"];
        foreach (string value in values)
            await Bounded(before + value + after, draws: null);
    }

    /// <summary>As many style statements as a type takes, on one element.</summary>
    [Theory]
    [InlineData("treemap-beta\n\"A\": 1:::c1\n", "classDef c{0} " + Declarations, "", 2000)]
    [InlineData("json-beta\n", "classDef c{0} fill:#f96\nclass a c{0}", "\n{ \"a\": 1 }", 1000)]
    [InlineData("venn-beta\nset A\n", "style A fill:#f96, stroke-width:4px", "", 5000)]
    [InlineData("c4-beta\nperson A \"A\"\n", "style A fill:red, stroke:blue", "", 2000)]
    [InlineData("C4Context\nPerson(A, \"A\")\n", "UpdateElementStyle(A, $bgColor=\"red\", $fontColor=\"#fff\")", "", 4096)]
    public Task ManyStylesOnOneElement_AreBounded(string head, string line, string tail, int count) =>
        Bounded(head + Lines(count, i => line.Replace("{0}", i.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)) + tail.TrimStart('\n'), draws: true);

    private static async Task Bounded(string source, bool? draws) {
        string svg = await Task.Run(() => {
            using var context = new MermaidParserContext();
            return OrNull.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }) is PixelScene scene
                ? FlatSvg.EncodeToString(scene, new RasterOptions()) : string.Empty;
        }).WaitAsync(TimeSpan.FromSeconds(30));
        if (draws is { } drawn)
            Assert.Equal(drawn, svg.Length > 0);
        Assert.True(svg.Length < 200_000);
        foreach (string raw in new[] { "qqq", "11111", "NaN", "Infinity", "e400", "E+", "rgb(1" })
            Assert.DoesNotContain(raw, svg, StringComparison.Ordinal);
    }

    /// <summary>The ends of a line without dashes are its author's; a closed outline has none.</summary>
    [Theory]
    [InlineData("flowchart LR\nA --- B\nlinkStyle 0 stroke-width:8px,stroke-linecap:butt", "butt")]
    [InlineData("flowchart LR\nA --- B\nlinkStyle 0 stroke-width:8px,stroke-linecap:SQUARE", "square")]
    [InlineData("flowchart LR\nA --- B\nlinkStyle 0 stroke-width:8px,stroke-linecap:round", null)]
    [InlineData("flowchart LR\nA --- B\nstyle A stroke-width:8px,stroke-linecap:square", null)]
    [InlineData("usecase\nactor User\nstyle User stroke-linecap:square", "square")]
    public void LineCap_IsDrawnOnALineWithoutDashes(string source, string? cap) {
        IEnumerable<XAttribute> caps = Draw(source, out _).Descendants().Where(static element => element.Name.LocalName != "g").Attributes("stroke-linecap");
        Assert.Equal(cap, caps.FirstOrDefault()?.Value);
    }

    private const string Big = "font-size:24px";

    /// <summary>The label is measured and drawn at the style's size and the box sized to it: the drawing has 13.0.0's size.</summary>
    [Theory]
    [InlineData("flowchart TD\n A[Alpha beta] --> B[Beta]\n style A " + Big, 168, 158)]
    [InlineData("flowchart TD\n classDef big " + Big + "\n A[Alpha beta]:::big --> B[Beta]", 168, 158)]
    [InlineData("flowchart TD\n classDef default " + Big + "\n A[Alpha beta] -->|go on| B[Beta]", 168, 194)]
    [InlineData("flowchart TD\n A[Alpha beta] -->|go on| B[Beta]\n linkStyle 0 " + Big, 168, 182)]
    [InlineData("flowchart TD\n A[Alpha beta] -->|go on| B[Beta]\n linkStyle default " + Big, 168, 182)]
    [InlineData("flowchart TD\n subgraph S [Group title]\n A[Alpha beta]\n end\n style S " + Big, 208, 120)]
    [InlineData("flowchart TD\n A{Alpha beta}\n style A " + Big, 194, 194)]
    [InlineData("flowchart TD\n A[Alpha beta gamma delta epsilon zeta eta theta iota]\n style A " + Big, 168, 206)]
    [InlineData("agentflow-beta TD\n a[\"Alpha beta\"] -->|go on| b[\"Beta\"]\n style a " + Big, 166, 194)]
    [InlineData("agentflow-beta TD\n a[\"Alpha beta\"] -->|go on| b[\"Beta\"]\n linkStyle 0 " + Big, 166, 194)]
    [InlineData("agentflow-beta TD\n classDef big " + Big + "\n a[\"A\"] e1@--> |label|b[\"B\"]\n class e1 big", 166, 194)]
    [InlineData("stateDiagram-v2\n Alpha --> Beta : go on\n classDef big " + Big + "\n class Alpha big", 152, 166)]
    [InlineData("stateDiagram-v2\n state \"Alpha beta\" as Alpha\n Alpha : body text\n classDef big " + Big + "\n class Alpha big", 152, 96)]
    [InlineData("erDiagram\n ALPHA {\n string name PK \"note\"\n int age\n }\n ALPHA ||--o{ BETA : has\n style ALPHA " + Big, 358, 363)]
    [InlineData("erDiagram\n ALPHA ||--o{ BETA : has\n style ALPHA " + Big, 149, 248)]
    [InlineData("requirementDiagram\n requirement alpha {\n id: 1\n text: some text\n risk: high\n }\n element beta {\n type: sim\n }\n beta - satisfies -> alpha\n style alpha " + Big, 230, 357)]
    [InlineData("block-beta\n columns 2\n a[\"Alpha beta\"] b[\"Beta\"]\n style a " + Big, 312, 62)]
    [InlineData("usecase-beta\n actor User\n User --> UC(Sign in)\n style UC " + Big + "\n style User " + Big, 326, 168)]
    [InlineData("usecase-beta\n actor User\n User --> UC(Sign in)\n style UC font-size:2em\n style User font-size:2em", 330, 173)]
    public void FontSize_SizesTheBox(string source, float width, float height) => AssertSize(source, width, height);

    /// <summary>Units and keywords as <c>fontSizePx</c> reads them; one with no measure (0, negative, vw) or of 1000 px and more keeps the theme's size.</summary>
    [Theory]
    [InlineData("24", 68)]
    [InlineData("24PX", 68)]
    [InlineData("2em", 105)]
    [InlineData(".5em", 49)]
    [InlineData("150%", 65)]
    [InlineData("20pt", 102)]
    [InlineData("2ex", 57)]
    [InlineData("2ch", 57)]
    [InlineData("1rem", 59)]
    [InlineData("1in", 261)]
    [InlineData("1cm", 127)]
    [InlineData("4mm", 58)]
    [InlineData("2pc", 114)]
    [InlineData("medium", 59)]
    [InlineData("LARGE", 61)]
    [InlineData("larger", 60)]
    [InlineData("smaller", 54)]
    [InlineData("24px !important", 68)]
    [InlineData("0", 57)]
    [InlineData("-4px", 57)]
    [InlineData("5vw", 57)]
    [InlineData("999px", 2338)]
    [InlineData("1000px", 57)]
    public void FontSize_ReadsMermaidsUnits(string value, float height) =>
        AssertSize("flowchart TD\n A[Alpha beta]\n style A font-size:" + value, null, height);

    /// <summary>13.0.0 draws a class at the size but keeps its box at the theme's, so the text runs out of it; Diagramma's box holds the text.</summary>
    [Fact]
    public void FontSize_ClassBoxHoldsItsText() {
        const string source = "classDiagram\n class Alpha {\n +int size\n +run() void\n }\n style Alpha fill:#fff";
        XElement svg = Draw(source + "," + Big, out _);
        Assert.All(svg.Descendants(svg.Name.Namespace + "text"), static text => Assert.Equal("24", ((string?)text.Attribute("font-size"))?.Replace("px", "", StringComparison.Ordinal)));
        float[] styled = ViewBox(svg), plain = ViewBox(Draw(source, out _));
        Assert.True(styled[2] > plain[2] && styled[3] > plain[3]);
    }

    /// <summary>A property or value 13.0.0 drops is a warning at its declaration, and the rest of the statement is drawn.</summary>
    [Theory]
    [InlineData("flowchart TD\n A[Alpha]\n style A ")]
    [InlineData("flowchart TD\n A[Alpha] --> B\n linkStyle 0 ")]
    [InlineData("agentflow-beta TD\n a[\"A\"]\n style a ")]
    [InlineData("classDiagram\n class A:::kk\n classDef kk ")]
    [InlineData("stateDiagram-v2\n A --> B\n class A kk\n classDef kk ")]
    [InlineData("erDiagram\n A {\n int x\n }\n style A ")]
    [InlineData("requirementDiagram\n element a {\n type: x\n }\n style a ")]
    [InlineData("block-beta\n a b\n style a ")]
    [InlineData("usecase-beta\n actor User\n style User ")]
    [InlineData("treemap-beta\n\"A\": 3:::kk\nclassDef kk ")]
    public void DroppedDeclarations_Warn(string statement) {
        Draw(statement + "foo:1,stroke:nocolor,stroke-width:2px", out Diagnostic[] diagnostics);
        Assert.Equal([(DiagnosticCode.StylePropertyDropped, "foo"), (DiagnosticCode.StyleValueDropped, "nocolor")],
            diagnostics.Select(diagnostic => (diagnostic.Code, (statement + "foo:1,stroke:nocolor,stroke-width:2px").Substring(diagnostic.Span.Start, diagnostic.Span.Length))));
        Assert.All(diagnostics, static diagnostic => Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity));
    }

    /// <summary>What <c>checkStyle</c> keeps and drops, value by value.</summary>
    [Theory]
    [InlineData("font-size:inherit", DiagnosticCode.StyleValueDropped)]
    [InlineData("font-size:0", DiagnosticCode.StyleValueDropped)]
    [InlineData("font-size:10vw", DiagnosticCode.StyleValueDropped)]
    [InlineData("font-size:1000px", DiagnosticCode.StyleValueDropped)]
    [InlineData("font-size:999px", null)]
    [InlineData("font-size:1em", null)]
    [InlineData("font-size:100%", null)]
    [InlineData("font-size:24 px", DiagnosticCode.StyleValueDropped)]
    [InlineData("font-size:1e2px", DiagnosticCode.StyleValueDropped)]
    [InlineData("font-size:+24px", DiagnosticCode.StyleValueDropped)]
    [InlineData("font-size:24.", DiagnosticCode.StyleValueDropped)]
    [InlineData("font-size:24q", DiagnosticCode.StyleValueDropped)]
    [InlineData("font-size:", DiagnosticCode.StyleValueDropped)]
    [InlineData("fill:#zzz", DiagnosticCode.StyleValueDropped)]
    [InlineData("stroke-width:x", DiagnosticCode.StyleValueDropped)]
    [InlineData("cursor:pointer", DiagnosticCode.StylePropertyDropped)]
    [InlineData("foo", DiagnosticCode.StylePropertyDropped)]
    [InlineData("fill:none", null)]
    [InlineData("fill:currentColor", null)]
    [InlineData("rx:4", null)]
    [InlineData("letter-spacing:2px", null)]
    [InlineData("opacity:.5", null)]
    [InlineData("stroke-dasharray:5 5", null)]
    [InlineData("font-family:Arial, sans-serif", null)]
    [InlineData("FILL:#f00", null)]
    public void Declarations_AreCheckedAsMermaidDoes(string declaration, DiagnosticCode? code) {
        Draw("flowchart TD\n A[Alpha]\n style A " + declaration, out Diagnostic[] diagnostics);
        Assert.Equal(code is { } expected ? [expected] : [], diagnostics.Select(static diagnostic => diagnostic.Code));
    }

    /// <summary>A size relative to the theme's (14 px without one) that comes to 1000 px or more warns once, in a drawing and in text, as one in pixels does.</summary>
    [Theory]
    [InlineData("flowchart TD\n A[Alpha]\n style A ")]
    [InlineData("flowchart TD\n A[Alpha] -->|x| B\n linkStyle 0 ")]
    [InlineData("classDiagram\n class A:::kk\n classDef kk ")]
    [InlineData("stateDiagram-v2\n A --> B\n class A kk\n classDef kk ")]
    [InlineData("erDiagram\n A {\n int x\n }\n style A ")]
    [InlineData("requirementDiagram\n element a {\n type: x\n }\n style a ")]
    [InlineData("block-beta\n a b\n style a ")]
    [InlineData("usecase-beta\n actor User\n style User ")]
    [InlineData("treemap-beta\n\"A\": 3:::kk\nclassDef kk ")]
    public void RelativeFontSize_WarnsFrom1000Pixels(string statement) {
        foreach ((string size, bool warns) in ((string, bool)[])[("72em", true), ("144ex", true), ("2em", false)]) {
            string source = statement + "font-size:" + size;
            string[] expected = warns ? [size] : [];
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            Assert.NotNull(MermaidDiagram.Arrange(document));
            Assert.Equal(expected, Dropped(document));
            // The same document again, and the text of a new one.
            Assert.NotNull(MermaidDiagram.Arrange(document));
            Assert.Equal(expected, Dropped(document));
            document = context.ParseReused(source);
            Assert.NotNull(MermaidDiagram.ArrangeText(document));
            Assert.Equal(expected, Dropped(document));

            string[] Dropped(MermaidDocument document) {
                return [.. document.Diagnostics.ToArray().Where(static diagnostic => diagnostic.Code == DiagnosticCode.StyleValueDropped)
                .Select(diagnostic => source.Substring(diagnostic.Span.Start, diagnostic.Span.Length))];
            }
        }
    }

    /// <summary>The size is taken from the theme's: 14 px in redux, 16 px in classic.</summary>
    [Fact]
    public void RelativeFontSize_IsOfTheThemes() {
        Assert.Equal([DiagnosticCode.StyleValueDropped], Codes("classic", "65em"));
        Assert.Equal([DiagnosticCode.StyleValueDropped], Codes("classic", "6500%"));
        Assert.Empty(Codes("redux", "65em"));

        static DiagnosticCode[] Codes(string theme, string size) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused("---\nconfig:\n  theme: " + theme + "\n---\nflowchart TD\n A[Alpha]\n style A font-size:" + size);
            Assert.NotNull(MermaidDiagram.Arrange(document));
            return [.. document.Diagnostics.ToArray().Select(static diagnostic => diagnostic.Code)];
        }
    }

    private const string Translucent = "fill:#ff000080";

    /// <summary>Every graph type paints a color with its opacity, as 13.0.0 writes it into the shape.</summary>
    [Theory]
    [InlineData("flowchart TD\n A[Alpha]\n style A " + Translucent)]
    [InlineData("flowchart TD\n A[Alpha]:::k\n classDef k " + Translucent)]
    [InlineData("flowchart TD\n subgraph S\n A\n end\n style S " + Translucent)]
    [InlineData("flowchart TD\n A --> B\n linkStyle 0 stroke:#ff000080")]
    [InlineData("swimlane-beta\n A[Alpha]\n style A " + Translucent)]
    [InlineData("agentflow-beta TD\nflow m[\"Main\"]\n a[\"A\"]\nend\nstyle a " + Translucent)]
    [InlineData("stateDiagram-v2\n [*] --> A\n style A " + Translucent)]
    [InlineData("stateDiagram-v2\n [*] --> A\n class A k\n classDef k " + Translucent)]
    [InlineData("classDiagram\n class A\n style A " + Translucent)]
    [InlineData("erDiagram\n A ||--o{ B : x\n style A " + Translucent)]
    [InlineData("requirementDiagram\n requirement A {\n id: 1\n }\n style A " + Translucent)]
    [InlineData("block-beta\n A[\"x\"]\n style A " + Translucent)]
    [InlineData("usecase-beta\n actor User\n User --> U1(Sign in)\n style U1 " + Translucent)]
    [InlineData("C4Context\n Person(a, \"A\")\n UpdateElementStyle(a, $bgColor=\"#ff000080\")")]
    public void Color_KeepsItsOpacity(string source) {
        XElement svg = Draw(source, out Diagnostic[] diagnostics);
        Assert.Empty(diagnostics);
        Assert.Contains(svg.Descendants(), static part =>
            ((string?)part.Attribute("fill") == "#ff0000" && ((string?)part.Attribute("fill-opacity"))?.StartsWith("0.5", StringComparison.Ordinal) == true)
            || ((string?)part.Attribute("stroke") == "#ff0000" && ((string?)part.Attribute("stroke-opacity"))?.StartsWith("0.5", StringComparison.Ordinal) == true));
    }

    /// <summary>The CSS forms 13.0.0 keeps, in a type whose statements take parentheses.</summary>
    [Theory]
    [InlineData("hsl(120, 100%, 50%)", "#00ff00", null)]
    [InlineData("hsl(120 100% 50% / 20%)", "#00ff00", "0.2")]
    [InlineData("hsla(120, 100%, 50%, 0.6)", "#00ff00", "0.6")]
    [InlineData("rgba(1, 2, 3, .4)", "#010203", "0.4")]
    [InlineData("rgb(100%, 0%, 0%)", "#ff0000", null)]
    [InlineData("oklch(0.627955 0.257683 29.2339)", "#ff0000", null)]
    [InlineData("hwb(120 0% 0%)", "#00ff00", null)]
    [InlineData("color(srgb 1 0 0)", "#ff0000", null)]
    [InlineData("color-mix(in srgb, #f00, #00f)", "#800080", null)]
    [InlineData("#f003", "#ff0000", "0.2")]
    [InlineData("#ABCDEF", "#abcdef", null)]
    [InlineData("currentColor", "#000000", null)]
    public void Color_ReadsEveryCssForm(string color, string fill, string? opacity) {
        XElement box = Draw("stateDiagram-v2\n A\n style A fill:" + color, out Diagnostic[] diagnostics).Descendants().First(static part => part.Name.LocalName == "rect" && part.Attribute("stroke") is not null);
        Assert.Empty(diagnostics);
        Assert.Equal((fill, opacity), ((string?)box.Attribute("fill"), (string?)box.Attribute("fill-opacity")));
    }

    /// <summary>What only a browser resolves, and what is no color, keeps the theme's color and warns.</summary>
    [Theory]
    [InlineData("canvas")]
    [InlineData("inherit")]
    [InlineData("var(--mermaid-mainBkg)")]
    [InlineData("light-dark(red, blue)")]
    [InlineData("rgb(from red r g b)")]
    [InlineData("rgb(1,2)")]
    [InlineData("color(foo 1 0 0)")]
    [InlineData("#ff")]
    public void Color_NotDrawnWarns(string color) {
        string plain = Draw("stateDiagram-v2\n A", out _).Descendants().First(static part => part.Name.LocalName == "rect" && part.Attribute("stroke") is not null).Attribute("fill")!.Value;
        XElement box = Draw("stateDiagram-v2\n A\n style A fill:" + color, out Diagnostic[] diagnostics).Descendants().First(static part => part.Name.LocalName == "rect" && part.Attribute("stroke") is not null);
        Assert.Equal(DiagnosticCode.StyleValueDropped, Assert.Single(diagnostics).Code);
        Assert.Equal(plain, (string?)box.Attribute("fill"));
    }

    /// <summary>A terminal has no opacity: a color is mixed over what is behind it, and a transparent one leaves the cell alone.</summary>
    [Theory]
    [InlineData("#ff000080", 0x000000, 0x800000)]
    [InlineData("#ff000080", -1, 0xff7f7f)]
    [InlineData("hsl(120, 100%, 50%)", 0x000000, 0x00ff00)]
    [InlineData("transparent", 0x123456, 0x123456)]
    [InlineData("none", -1, -1)]
    public void Color_IsMixedOverTheTerminalCell(string color, int behind, int expected) {
        TextScene scene = MermaidDiagram.ArrangeText("flowchart TD\n A[Alpha]\n style A fill:" + color);
        SceneLabel label = Assert.Single(scene.Labels.ToArray());
        Assert.Equal(expected, scene.CellStyle(label.X, label.Y, new TextStyle(background: behind < 0 ? default : TextColor.FromRgb(behind))).Background.Rgb);
    }

    /// <summary>13.0.0's <c>theme.ink</c>: the text on a translucent fill reads on it over the page; below half opacity it is the theme's.</summary>
    [Theory]
    [InlineData("#000000", "#ffffff")]
    [InlineData("#000000c0", "#ffffff")]
    [InlineData("#00000040", null)]
    public void Color_InkReadsOnTheFillOverThePage(string fill, string? ink) {
        XElement text = Draw("flowchart TD\n A[Alpha]\n style A fill:" + fill, out _).Descendants().First(static part => part.Name.LocalName == "text");
        string theme = Draw("flowchart TD\n A[Alpha]", out _).Descendants().First(static part => part.Name.LocalName == "text").Attribute("fill")!.Value;
        Assert.Equal(ink ?? theme, (string?)text.Attribute("fill"));
    }

    private static void AssertSize(string source, float? width, float height) {
        float[] box = ViewBox(Draw(source, out _));
        if (width is { } wide)
            Assert.Equal(wide, box[2], 1.01f);
        Assert.Equal(height, box[3], 1.01f);
    }

    private static float[] ViewBox(XElement svg) =>
        [.. ((string)svg.Attribute("viewBox")!).Split(' ').Select(static value => float.Parse(value, System.Globalization.CultureInfo.InvariantCulture))];

    private static XElement Draw(string source, out Diagnostic[] diagnostics) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        diagnostics = document.Diagnostics.ToArray();
        return XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
    }
}
