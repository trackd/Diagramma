using System.Globalization;
using System.Text.RegularExpressions;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

#pragma warning disable SYSLIB1045 // one pattern a test

namespace Diagramma.Tests.Mermaid.Parsing.Configuration;

/// <summary>Settings of a type's own section, drawn or refused as Mermaid 13.0.0 does.</summary>
public sealed class SectionSettingsTests {
    private const string Flow = "flowchart LR\nA --> B\n";
    private const string Classes = "classDiagram\nA <|-- B\nA <|-- C\nB : +int size\n";
    private const string Usecase = "usecase\nactor User\nusecase(Sign in to the very long named system)\nUser --> usecase\n";
    private const string Lanes = "swimlane-beta LR\nsubgraph L1\n  A\nend\nsubgraph L2\n  B\nend\nA --> B\n";
    private const string Pie = "pie\n\"Dogs\" : 3\n\"Cats\" : 2\n";
    private const string Board = "kanban\n  todo[Todo]\n    a[Task]@{ ticket: ABC-1 }\n";
    private const string Talk = "sequenceDiagram\nparticipant A\nparticipant B\nA->>B: Hi\nB->>B: Think\n";

    private static (string Svg, List<Diagnostic> Warnings) Draw(string body, string config = "{}") {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse($"---\nconfig: {config}\n---\n{body}");
        var scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        return (FlatSvg.EncodeToString(scene, new RasterOptions()), [.. document.Diagnostics]);
    }

    /// <summary>A length written as text is the number it spells, where Mermaid 13 takes one.</summary>
    [Theory]
    [InlineData(Flow, "flowchart", "nodeSpacing", "120")]
    [InlineData(Flow, "flowchart", "rankSpacing", "120")]
    [InlineData(Flow, "flowchart", "diagramPadding", "40")]
    [InlineData(Classes, "class", "nodeSpacing", "120")]
    [InlineData(Classes, "class", "rankSpacing", "120")]
    [InlineData(Usecase, "usecase", "wrappingWidth", "300")]
    public void ANumberWrittenAsText_IsThatNumber(string body, string section, string key, string value) {
        (string svg, List<Diagnostic> warnings) = Draw(body, $$$"""{"{{{section}}}":{"{{{key}}}":"{{{value}}}"}}""");
        Assert.Equal(Draw(body, $$$"""{"{{{section}}}":{"{{{key}}}":{{{value}}}}}""").Svg, svg);
        if (key != "nodeSpacing" || section != "flowchart")
            Assert.NotEqual(Draw(body).Svg, svg);
        Assert.Empty(warnings);
    }

    /// <summary><c>block.padding</c> has to be a number (diagram-block config, <c>BLOCK_CONFIG_INVALID</c>).</summary>
    [Fact]
    public void BlockPadding_WrittenAsText_KeepsTheDefault() {
        const string Body = "block\na\n";
        (string svg, List<Diagnostic> warnings) = Draw(Body, """{"block":{"padding":"16"}}""");
        Assert.Equal(Draw(Body).Svg, svg);
        Assert.Single(warnings);
    }

    /// <summary>Another <c>layout</c> than its own draws a swimlane diagram as the flowchart it also is (plugin <c>layoutParts</c>).</summary>
    [Theory]
    [InlineData("""{"layout":"dagre"}""")]
    [InlineData("""{"swimlane":{"layout":"layered"}}""")]
    public void AnotherLayout_DrawsASwimlaneDiagramAsAFlowchart(string config) =>
        Assert.Equal(Draw(Lanes.Replace("swimlane-beta", "flowchart")).Svg, Draw(Lanes, config).Svg);

    [Fact]
    public void SwimlaneLayout_KeepsTheLanes() => Assert.Equal(Draw(Lanes).Svg, Draw(Lanes, """{"layout":"swimlane"}""").Svg);

    [Fact]
    public void ClusterStrokeWidth_IsTheWidthOfAGroupsFrame() =>
        Assert.Contains("stroke-width=\"7\"", Draw("flowchart LR\nsubgraph S\n  A\nend\n", """{"themeVariables":{"clusterStrokeWidth":7}}""").Svg);

    [Fact]
    public void DiamondRadius_RoundsADiamondsTips() =>
        Assert.NotEqual(Draw("flowchart LR\nA{Yes?}\n").Svg, Draw("flowchart LR\nA{Yes?}\n", """{"themeVariables":{"diamondRadius":12}}""").Svg);

    /// <summary><c>hover</c> draws nothing extra and says so; a slice by name has nothing to say.</summary>
    [Theory]
    [InlineData("hover", 1)]
    [InlineData("Dogs", 0)]
    [InlineData("", 0)]
    public void HighlightSlice_WarnsForHover(string slice, int warnings) {
        (string svg, List<Diagnostic> given) = Draw(Pie, $$$"""{"pie":{"highlightSlice":"{{{slice}}}"}}""");
        Assert.Equal(warnings, given.Count);
        if (slice != "Dogs")
            Assert.Equal(Draw(Pie).Svg, svg);
    }

    /// <summary>A highlighted slice is 1.05 times as large, its outline too.</summary>
    [Fact]
    public void HighlightSlice_ScalesTheOutline() => Assert.Contains("stroke-width=\"2.1\"", Draw(Pie, """{"pie":{"highlightSlice":"Dogs"}}""").Svg);

    [Fact]
    public void TicketBaseUrl_LinksATicket() => Assert.Contains("underline", Draw(Board, """{"kanban":{"ticketBaseUrl":"https://example.org/#TICKET#"}}""").Svg);

    /// <summary>A refused address is named, and its ticket is plain text.</summary>
    [Fact]
    public void TicketBaseUrl_ThatIsRefused_LinksNothing() {
        (string svg, List<Diagnostic> warnings) = Draw(Board, """{"kanban":{"ticketBaseUrl":"javascript:x"}}""");
        Assert.Equal(DiagnosticCode.UrlRefused, Assert.Single(warnings).Code);
        Assert.Equal(Draw(Board).Svg, svg);
    }

    /// <summary>Without room of its own under the plot the dates still stand on the canvas.</summary>
    [Fact]
    public void GanttWithoutTopPadding_KeepsItsDates() {
        const string Body = "gantt\ndateFormat YYYY-MM-DD\nsection One\nDesign :a, 2024-01-01, 5d\n";
        string svg = Draw(Body, """{"gantt":{"topPadding":0}}""").Svg;
        float height = Numbers(svg, "viewBox=\"0 0 [0-9.]+ ")[0], lowest = 0;
        foreach (float y in Numbers(svg, "<text x=\"[-0-9.]+\" y=\""))
            lowest = MathF.Max(lowest, y);
        Assert.InRange(lowest, 1, height);
    }

    /// <summary>A weight there is no face for is named in SVG and measured in the nearer of the two there are.</summary>
    [Theory]
    [InlineData(Talk, "sequence", "messageFontWeight", 300, "\"300\"")]
    [InlineData(Talk, "sequence", "actorFontWeight", 1000, "\"1000\"")]
    [InlineData(Usecase, "usecase", "actorFontWeight", 300, "\"300\"")]
    [InlineData("C4Context\nPerson(a, \"Ann\", \"Buys\")\n", "c4", "personFontWeight", 300, "\"300\"")]
    [InlineData("C4Context\nPerson(a, \"Ann\", \"Buys\")\n", "c4", "personFontWeight", 900, "\"bold\"")]
    [InlineData(Talk, "sequence", "messageFontWeight", 700, "\"bold\"")]
    public void AFontWeight_IsNamed(string body, string section, string key, int weight, string named) {
        string svg = Draw(body, $$$"""{"{{{section}}}":{"{{{key}}}":{{{weight}}}}}""").Svg;
        Assert.Contains("font-weight=" + named, svg);
        Assert.Equal(Numbers(Draw(body, $$$"""{"{{{section}}}":{"{{{key}}}":{{{(weight < 600 ? 400 : 700)}}}}}""").Svg, "viewBox=\"0 0 "), Numbers(svg, "viewBox=\"0 0 "));
    }

    /// <summary>An author's own bold word stays bold in a light label.</summary>
    [Fact]
    public void ABoldWord_StaysBoldInALightLabel() {
        string svg = Draw("sequenceDiagram\nA->>B: \"`Hi **there**`\"\n", """{"sequence":{"messageFontWeight":300}}""").Svg;
        Assert.Contains("font-weight=\"300\"", svg);
        Assert.Contains("font-weight=\"bold\"", svg);
    }

    /// <summary>canvasBkg and canvasLineColor are what a type's own colour falls back to (theme/table.ts of each type).</summary>
    [Theory]
    [InlineData("xychart\nx-axis [a, b]\nbar [1, 2]\n", "canvasBkg", "fill")]
    [InlineData("stateDiagram-v2\nstate Work {\n  Run\n}\n", "canvasBkg", "fill")]
    [InlineData("requirementDiagram\nrequirement one {\nid: 1\n}\nelement two {\ntype: x\n}\ntwo - satisfies -> one\n", "canvasLineColor", "stroke")]
    [InlineData("eventmodeling\n\ntf 01 ui Screen\ntf 02 cmd Start\n", "emRelationStroke", "polygon")]
    public void ACanvasColour_ReachesTheType(string body, string variable, string paint) {
        string svg = Draw(body, $$$"""{"themeVariables":{"{{{variable}}}":"#ff9966"}}""").Svg;
        if (paint == "polygon")
            Assert.Matches("<(?:polygon|path)[^>]*fill=\"#ff9966\"", svg);
        else
            Assert.Contains(paint + "=\"#ff9966\"", svg);
    }

    /// <summary>A chevron is at most twice its size and drawn with a line of at most 8 px (<c>markerGeometry</c>).</summary>
    [Fact]
    public void RequirementMarkers_AreHeldToTheirCaps() {
        const string Body = "requirementDiagram\nrequirement one {\nid: 1\n}\nelement two {\ntype: x\n}\ntwo - satisfies -> one\n";
        Assert.Equal(Draw(Body, """{"themeVariables":{"relationArrowScale":2}}""").Svg, Draw(Body, """{"themeVariables":{"relationArrowScale":20}}""").Svg);
        Assert.Contains("stroke-width=\"8\"", Draw(Body, """{"themeVariables":{"relationArrowScale":1,"relationStrokeWidth":20}}""").Svg);
    }

    /// <summary><c>railroad.padding</c> is the canvas's margin too, twice at the right; a wider line takes no room.</summary>
    [Fact]
    public void RailroadPadding_IsTheMargin() {
        const string Body = "railroad-beta\nrule = terminal(\"a\");\n";
        float Width(string config) => Numbers(Draw(Body, config).Svg, "viewBox=\"0 0 ")[0];
        float plain = Width("""{"railroad":{"padding":10}}""");
        Assert.Equal(plain + 80, Width("""{"railroad":{"padding":30}}"""), 1f);
        Assert.Equal(plain, Width("""{"railroad":{"strokeWidth":6}}"""));
    }

    /// <summary>A value a key cannot take is named, and the drawing is the one without it.</summary>
    [Theory]
    [InlineData("railroad-beta\nrule = terminal(\"a\");\n", """{"railroad":{"terminalFill":""}}""")]
    [InlineData("railroad-beta\nrule = terminal(\"a\");\n", """{"railroad":{"fontFamily":""}}""")]
    [InlineData(Usecase, """{"usecase":{"actorFontFamily":""}}""")]
    [InlineData("mindmap\nroot\n  One\n", """{"mindmap":{"maxNodeWidth":0}}""")]
    [InlineData("mindmap\nroot\n  One\n", """{"mindmap":{"maxNodeWidth":100}}""")]
    [InlineData("flowchart LR\nsubgraph S\n  A\nend\n", """{"flowchart":{"subGraphTitleMargin":7}}""")]
    [InlineData("sankey\na,b,3\n", """{"sankey":{"nodeColors":"red"}}""")]
    public void AValueAKeyCannotTake_IsNamed(string body, string config) {
        (string svg, List<Diagnostic> warnings) = Draw(body, config);
        Assert.Single(warnings);
        Assert.Equal(Draw(body).Svg, svg);
    }

    /// <summary>Mermaid 13's use case arrowhead is 8 by 8 px whatever the line's width (render/metrics.ts MARKER).</summary>
    [Theory]
    [InlineData("")]
    [InlineData("classDef default stroke-width:4px\n")]
    public void UsecaseArrowhead_DoesNotGrowWithTheLine(string style) =>
        Assert.Matches("""<polygon points="146,78.05 138,74.05 138,82.05"[^>]*>""", Draw("usecase\nactor User\nusecase(Sign in)\nUser --> usecase\n" + style).Svg);

    /// <summary>A database's name in a small `dbFontSize` makes the cylinder as low as its text needs.</summary>
    [Fact]
    public void C4DatabaseFontSize_SizesTheCylinder() {
        const string body = "C4Container\nContainerDb(d, \"Store\", \"SQL\", \"Keeps it\")\n";
        Assert.True(Height(Draw(body, """{"c4":{"container_dbFontSize":8}}""").Svg) < Height(Draw(body).Svg));
    }

    /// <summary>A label across several columns wraps at the whole span, not at the host's default width (layout/geometry.ts messageWrap).</summary>
    [Fact]
    public void Wrap_UsesTheWholeSpanOfAMessage() {
        const string body = "sequenceDiagram\nparticipant A\nparticipant C\nparticipant B\nA->>B: A message long enough that it has to wrap somewhere between\n";
        Assert.Contains(">A message long enough that it has to wrap somewhere between<", Draw(body, """{"sequence":{"wrap":true}}""").Svg);
        Assert.DoesNotContain(">A message long enough that it has to wrap somewhere between<", Draw(body.Replace("participant C\n", ""), """{"sequence":{"wrap":true}}""").Svg);
    }

    /// <summary>Without `mindmapOutlinedNodes` the shapes keep the theme's paddings and corners, and have neither outline nor shadow.</summary>
    [Fact]
    public void MindmapOutlinedNodes_False_DropsOnlyTheOutline() {
        const string body = "mindmap\n  root((Centre))\n    One\n    (Two)\n    [Three]\n    {{Four}}\n";
        string outlined = Draw(body).Svg, plain = Draw(body, """{"themeVariables":{"mindmapOutlinedNodes":false}}""").Svg;
        Assert.Equal(Numbers(outlined, "viewBox=\"0 0 "), Numbers(plain, "viewBox=\"0 0 "));
        Assert.Contains("rx=\"12\"", plain);
        Assert.Contains("drop-shadow", outlined);
        Assert.DoesNotContain("drop-shadow", plain);
        Assert.DoesNotMatch("<(?:rect|circle|polygon)[^>]* stroke=", plain);
    }

    /// <summary>The theme's `radius` rounds every shape that takes its corner from the theme.</summary>
    [Theory]
    [InlineData("mindmap\n  root((Centre))\n    (Two)\n")]
    [InlineData("stateDiagram-v2\nstate Outer {\n  A --> B\n}\n")]
    public void Radius_RoundsTheThemesCorners(string body) {
        Assert.DoesNotContain("rx=\"20\"", Draw(body).Svg);
        Assert.Contains("rx=\"20\"", Draw(body, """{"themeVariables":{"radius":20}}""").Svg);
    }

    /// <summary>The scale's inset is a fifth of what `plotReservedSpacePercent` leaves the axis (layout/axis.ts), so a larger plot starts nearer the title.</summary>
    [Fact]
    public void PlotReservedSpace_NarrowsTheAxisInset() {
        const string body = "xychart\ntitle \"Sales\"\nx-axis Month [jan, feb]\ny-axis Money 0 --> 100\nbar [50, 60]\n";
        Assert.NotEqual(Draw(body).Svg, Draw(body, """{"xyChart":{"plotReservedSpacePercent":75}}""").Svg);
    }

    /// <summary>On a chart as low as its axis the top label is not pushed off the canvas, where Mermaid 13 cuts it.</summary>
    [Fact]
    public void PlotReservedSpace_KeepsTheTopLabelOnALowChart() {
        string svg = Draw("xychart\nx-axis Time 0 --> 10\ny-axis Money 0 --> 100\nline [10, 100]\n", """{"xyChart":{"width":1200,"height":60}}""").Svg;
        Assert.True(float.Parse(Regex.Match(svg, """y="([0-9.]+)"[^>]*>100<""").Groups[1].Value, CultureInfo.InvariantCulture) > 5);
    }

    /// <summary>A `minEntityWidth` of 0 leaves an entity as wide as its name.</summary>
    [Fact]
    public void MinEntityWidth_OfZero_IsTheWidthOfTheName() =>
        Assert.True(Numbers(Draw("erDiagram\nA\n", """{"er":{"minEntityWidth":0}}""").Svg, "viewBox=\"0 0 ")[0] < Numbers(Draw("erDiagram\nA\n").Svg, "viewBox=\"0 0 ")[0]);

    /// <summary>The theme's `strokeWidth` outlines the tinted boxes of a timeline.</summary>
    [Fact]
    public void StrokeWidth_OutlinesATimelinesBoxes() =>
        Assert.True(Regex.Count(Draw("timeline\n2020 : Start\n", """{"themeVariables":{"strokeWidth":5}}""").Svg, "stroke-width=\"5\"") >= 3);

    /// <summary>A venn title is `titleColor`'s; `textColor` alone does not reach it (diagram-venn theme/table.ts).</summary>
    [Fact]
    public void VennTitle_DoesNotFollowTextColor() {
        const string body = "venn-beta\ntitle Sets\nset A\nset B\nunion A,B\n";
        Assert.Matches("fill=\"#000000\"[^>]*>Sets<", Draw(body, """{"themeVariables":{"textColor":"#ff9966"}}""").Svg);
        Assert.Matches("fill=\"#ff9966\"[^>]*>Sets<", Draw(body, """{"themeVariables":{"titleColor":"#ff9966"}}""").Svg);
    }

    /// <summary>A # behind a blank in a quoted text starts no comment, and the blanks round a colour do not count.</summary>
    [Theory]
    [InlineData("erDiagram\nA ||--o{ B : has\n", "erEdgeLabelColor")]
    [InlineData("railroad-beta\nrule = nonterminal(\"a\");\n", "railroadNonTerminalStroke")]
    public void AColourWithBlanksRoundIt_IsThatColour(string body, string variable) {
        (string svg, List<Diagnostic> warnings) = Draw(body, $$$"""{"themeVariables":{"{{{variable}}}":" #f96 "}}""");
        Assert.Empty(warnings);
        Assert.Contains("#ff9966", svg);
        Assert.Equal(Draw(body, $$$"""{"themeVariables":{"{{{variable}}}":"#f96"}}""").Svg, svg);
    }

    /// <summary>A bare number is no font family, in the types that read their variables themselves too.</summary>
    [Theory]
    [InlineData("treeView-beta\n  src/\n    a.ts\n")]
    [InlineData("eventmodeling\ntf 01 ui Screen\n")]
    public void AFontFamilyThatIsANumber_IsNamed(string body) {
        (string svg, List<Diagnostic> warnings) = Draw(body, """{"fontFamily":14}""");
        Assert.Equal(DiagnosticCode.ThemeVariableDropped, Assert.Single(warnings).Code);
        Assert.DoesNotContain("14,", string.Join(' ', Regex.Matches(svg, "font-family=\"[^\"]*").Select(match => match.Value)));
    }

    /// <summary>Without padding a wardley map's title and axis names stay on the canvas, which Mermaid 13 grows for them.</summary>
    [Fact]
    public void WardleyWithoutPadding_KeepsItsOuterTexts() {
        string svg = Draw("wardley-beta\ntitle Tea\ncomponent Cup [0.5, 0.5]\n", """{"wardley-beta":{"padding":0}}""").Svg;
        float height = Height(svg);
        foreach (string name in (ReadOnlySpan<string>)["Tea", "Evolution", "Genesis"])
            Assert.InRange(float.Parse(Regex.Match(svg, $""" y="([0-9.]+)"[^>]*>{name}<""").Groups[1].Value, CultureInfo.InvariantCulture), 5, height - 5);
    }

    private static float Height(string svg) => float.Parse(Regex.Match(svg, "viewBox=\"0 0 [0-9.]+ ([0-9.]+)").Groups[1].Value, CultureInfo.InvariantCulture);

    /// <summary>The number after each match of <paramref name="before"/>.</summary>
    private static List<float> Numbers(string svg, string before) {
        var numbers = new List<float>();
        foreach (Match match in Regex.Matches(svg, before + "([0-9.]+)"))
            numbers.Add(float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture));
        return numbers;
    }
}
