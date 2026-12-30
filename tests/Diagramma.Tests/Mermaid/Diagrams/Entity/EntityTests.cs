using Diagramma.Layout;
using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;
namespace Diagramma.Tests.Mermaid.Diagrams.Entity;

public sealed class EntityTests {
    [Theory]
    [InlineData("erDiagram\nA ||--|| B : relates")]
    [InlineData("classDiagram\nclass A\nclass B\nA --> B")]
    public void Mermaid13_ClassAndEntityBoxesHaveDropShadows(string source) {
        string Render(DiagramTheme theme) => FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(Render(DiagramTheme.Default)).Root!;
        // Mermaid 13's filter on each box's outline, with no drawn shadow beside it.
        Assert.Equal(2, root.Descendants().Count(element => (string?)element.Attribute("filter") == "drop-shadow(4px 4px 0 rgb(0 0 0 / 0.06))"));
        Assert.DoesNotContain(root.Descendants(ns + "polygon"), polygon =>
            (string?)polygon.Attribute("fill") == "#000000" && (string?)polygon.Attribute("fill-opacity") == "0.06");
        string classic = Render(DiagramTheme.Classic);
        Assert.DoesNotContain("fill-opacity=\"0.06\"", classic);
        Assert.DoesNotContain("filter=", classic);
    }

    /// <summary>A line turns past its cardinality mark: the line runs through both sides of the zero circle, whatever the way of the drawing.</summary>
    [Theory]
    [InlineData("TB", false, 0)]
    [InlineData("BT", false, 0)]
    [InlineData("LR", false, 0)]
    [InlineData("RL", false, 0)]
    [InlineData("TB", true, 0)]
    [InlineData("TB", false, 60)]
    public void Relationship_TurnsPastItsMark(string direction, bool classic, int offset) {
        string source = (offset > 0 ? $"---\nconfig:\n  themeVariables:\n    erZeroOrMoreCircleOffset: {offset}\n---\n" : "") +
            $"erDiagram\ndirection {direction}\n" + "A ||--o{ X : a\nB ||--o{ X : b\nC ||--o{ X : c\nX }o--|| D : d\nX }o--|| E : e";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = classic ? DiagramTheme.Classic : DiagramTheme.Default });
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace ns = "http://www.w3.org/2000/svg";
        // Every curve as the chord between its ends.
        var lines = root.Descendants(ns + "path").Select(static path => Points((string)path.Attribute("d")!)).Where(static points => points.Count > 1).ToArray();
        bool down = direction is "TB" or "BT";
        XElement[] circles = [.. root.Descendants(ns + "circle").Where(static circle => (string?)circle.Attribute("fill") == "none")];
        Assert.Equal(5, circles.Length);
        foreach (XElement circle in circles) {
            float x = (float)circle.Attribute("cx")!, y = (float)circle.Attribute("cy")!, r = (float)circle.Attribute("r")!;
            Vector2 along = down ? new(0, r) : new(r, 0);
            foreach (Vector2 side in (Vector2[])[new Vector2(x, y) - along, new Vector2(x, y) + along])
                Assert.True(lines.Min(line => Distance(line, side)) < 0.6f, $"{side} is off its line");
        }
    }

    /// <summary>Queue's line to Mail crosses the one that ends at API gateway: it runs clear of the circle there, not through it.</summary>
    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    [InlineData("LR")]
    [InlineData("RL")]
    public void ALineThatCrossesAnother_RunsPastItsMark(string direction) {
        PixelScene scene = MermaidDiagram.Arrange($$"""
            erDiagram
              direction {{direction}}
              N4["API gateway"]
              N0["Orders"] }o--|| N1["Users"] : ""
              N0 ||--|| N2["Cache"] : ""
              N6["Queue"] }o--|| N7["Mail"] : ""
              N0 }|..|{ N7 : ""
              N0 ||--o{ N4 : ""
              N4 }o--|| N5["SQL"] : "yes"
            """, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace ns = "http://www.w3.org/2000/svg";
        var lines = root.Descendants(ns + "path").Select(static path => Points((string)path.Attribute("d")!)).Where(static points => points.Count > 1).ToArray();
        XElement[] circles = [.. root.Descendants(ns + "circle").Where(static circle => (string?)circle.Attribute("fill") == "none")];
        Assert.Equal(4, circles.Length);
        foreach (XElement circle in circles) {
            Vector2 center = new((float)circle.Attribute("cx")!, (float)circle.Attribute("cy")!);
            Assert.Single(lines, line => Distance(line, center) < (float)circle.Attribute("r")!);
        }
    }

    private static List<Vector2> Points(string d) {
        float[] numbers = [.. d.Split([' ', ',', 'M', 'L', 'C', 'Z'], StringSplitOptions.RemoveEmptyEntries).Select(static text => float.Parse(text, System.Globalization.CultureInfo.InvariantCulture))];
        List<Vector2> points = [];
        // The start, then every curve's end: both its control points lie before it.
        for (int i = 0; i + 1 < numbers.Length; i += d.Contains('C') ? 6 : 2)
            points.Add(new(numbers[i], numbers[i + 1]));
        return points;
    }

    private static float Distance(List<Vector2> line, Vector2 point) {
        float least = float.MaxValue;
        for (int i = 1; i < line.Count; i++) {
            Vector2 way = line[i] - line[i - 1];
            float t = way == Vector2.Zero ? 0 : Math.Clamp(Vector2.Dot(point - line[i - 1], way) / way.LengthSquared(), 0, 1);
            least = MathF.Min(least, Vector2.Distance(point, line[i - 1] + (way * t)));
        }
        return least;
    }

    [Theory]
    [InlineData(null)]
    [InlineData(300)]
    public void Mermaid13_SharedEntityMarkersRemainSeparate(int? width) {
        const string source = "erDiagram\nA ||--o| B : optional\nA ||--|{ C : required\nA ||--o{ D : several";
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width }), new RasterOptions())).Root!;
        XElement top = Assert.Single(root.Descendants(ns + "rect"), rect => (string?)rect.Attribute("stroke") == "#e879f9");
        float bottom = (float)top.Attribute("y")! + (float)top.Attribute("height")!;
        XElement[] bars = root.Descendants(ns + "line").Where(line =>
            Math.Abs((float)line.Attribute("y1")! - bottom - 9) < 0.1f &&
            (float)line.Attribute("y1")! == (float)line.Attribute("y2")!).OrderBy(line => (float)line.Attribute("x2")!).ToArray();
        Assert.Equal(3, bars.Length);
        for (int i = 1; i < bars.Length; i++)
            Assert.True((float)bars[i - 1].Attribute("x1")! < (float)bars[i].Attribute("x2")!);
    }

    [Fact]
    public void Mermaid13_ColorsEntitiesAndDrawsAttributeGridRespectingStyles() {
        const string source = "erDiagram\nA {\nint id PK\nstring name\n}\nA ||--o{ B : has\nstyle B fill:#123456,stroke:#654321";
        string Render(DiagramTheme theme) => FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions());
        string modern = Render(DiagramTheme.Default);
        Assert.Contains("fill=\"#fdf4ff\"", modern);
        Assert.Contains("stroke=\"#e879f9\"", modern);
        Assert.Contains("fill=\"#123456\"", modern);
        Assert.Contains("stroke=\"#654321\"", modern);
        XNamespace ns = "http://www.w3.org/2000/svg";
        int lines = XDocument.Parse(modern).Descendants(ns + "line").Count(line => (string?)line.Attribute("stroke") == "#e879f9");
        Assert.Equal(4, lines);
        Assert.DoesNotContain("fill=\"#fdf4ff\"", Render(DiagramTheme.Classic));
    }

    [Fact]
    public void Mermaid13_EntityGeometryMatchesReferenceDefaults() {
        const string source = "erDiagram\nCUSTOMER {\nint id PK\nstring name\n}\nCUSTOMER ||--o{ ORDER : places";
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement Render(string input, PixelLayoutOptions options) => XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(input, options), new RasterOptions())).Root!;
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        XElement root = Render(source, options);
        Assert.Equal("218", root.Attribute("width")!.Value);
        Assert.Equal("329", root.Attribute("height")!.Value);
        Assert.All(root.Descendants(ns + "text"), text => Assert.Equal("14", text.Attribute("font-size")!.Value));
        XElement table = Assert.Single(root.Descendants(ns + "rect"), rect => (string?)rect.Attribute("stroke") == "#e879f9");
        Assert.Equal("177.92", table.Attribute("width")!.Value);
        Assert.Equal("138.3", table.Attribute("height")!.Value);
        XElement named = Render("%%{init: {'theme': 'forest'}}%%\n" + source, options);
        Assert.All(named.Descendants(ns + "text"), text => Assert.Equal("16", text.Attribute("font-size")!.Value));
        XElement custom = Render(source, options with { Margin = 32 });
        Assert.Equal("32", Assert.Single(custom.Descendants(ns + "rect"), rect => (string?)rect.Attribute("stroke") == "#e879f9").Attribute("x")!.Value);
    }

    public static TheoryData<string, string, string, string> Cardinalities() {
        var data = new TheoryData<string, string, string, string>();
        (string Left, string Right, EdgeCardinality Kind)[] values = [
            ("||", "||", EdgeCardinality.ExactlyOne), ("|o", "o|", EdgeCardinality.ZeroOrOne),
            ("}o", "o{", EdgeCardinality.ZeroOrMore), ("}|", "|{", EdgeCardinality.OneOrMore)
        ];
        foreach ((string Left, string Right, EdgeCardinality Kind) in values) {
            foreach ((string Left, string Right, EdgeCardinality Kind) right in values)
                data.Add(Left, right.Right, Kind.ToString(), right.Kind.ToString());
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Cardinalities))]
    public void EntityCardinalities_RetainBothEndsAndCrowsFootGeometry(string left, string right, string fromCase, string toCase) {
        var from = Enum.Parse<EdgeCardinality>(fromCase);
        var to = Enum.Parse<EdgeCardinality>(toCase);
        TextScene scene = MermaidDiagram.ArrangeText("erDiagram\nCustomer " + left + "--" + right + " Order : places")!;
        Assert.NotNull(scene);
        Link link = Assert.Single(scene.Links.ToArray());
        Assert.Equal(RelationKind.EntityRelationship, link.Relation);
        Assert.Equal(from, link.FromCardinality);
        Assert.Equal(to, link.ToCardinality);
        Assert.Equal("Customer", scene.Shapes.Span[link.From].Id);
        Assert.Equal("Order", scene.Shapes.Span[link.To].Id);
        Assert.False(link.Directed);
        Assert.False(link.Dotted);
        // The route, and each end's marks as Mermaid 13's text output draws them: a bar or crow's foot, then a bar or ring.
        Assert.True(link.StrokeCount >= 1);
        string[] marks = [.. scene.Labels.ToArray().Where(label => label.Text.Length == 1).Select(label => label.Text)];
        Assert.Equal((from is EdgeCardinality.ZeroOrOne or EdgeCardinality.ZeroOrMore ? 1 : 0) + (to is EdgeCardinality.ZeroOrOne or EdgeCardinality.ZeroOrMore ? 1 : 0), marks.Count(mark => mark == "o"));
        Assert.Equal((from is EdgeCardinality.OneOrMore or EdgeCardinality.ZeroOrMore ? 1 : 0) + (to is EdgeCardinality.OneOrMore or EdgeCardinality.ZeroOrMore ? 1 : 0), marks.Count(mark => mark is "V" or "Λ" or "{" or "}"));
        Assert.Contains((byte)1, scene.Rasterize(4, 8).Pixels.ToArray());
    }

    [Theory]
    [InlineData("TD")]
    [InlineData("BT")]
    [InlineData("LR")]
    [InlineData("RL")]
    public void EntityDirections_KeepNonIdentifyingLinesAndBoundMarkers(string direction) {
        TextScene scene = MermaidDiagram.ArrangeText("erDiagram\ndirection " + direction + "\nA }o..o{ B : relates")!;
        Assert.NotNull(scene);
        Assert.True(scene.Links.Span[0].Dotted);
        foreach (SceneLabel label in scene.Labels.Span) {
            Assert.InRange(label.X, 0, scene.Width - TerminalCells.Measure(label.Text));
            Assert.InRange(label.Y, 0, scene.Height - 1);
        }
        Assert.All(scene.ToText().Split('\n'), row => Assert.InRange(TerminalCells.Measure(row), 0, scene.Width));
    }

    [Fact]
    public void EntityAttributes_KeepAliasesKeysTypesCommentsAndQuotedNames() {
        const string source = "erDiagram\nCustomer[Client] {\nint id PK \"primary key\"\nstring name\n}\nCustomer ||--o{ \"Order table\" : places\n\"Order table\" {\nint id PK, FK\nstring[] items\n}";
        TextScene scene = MermaidDiagram.ArrangeText(source)!;
        Assert.NotNull(scene);
        Assert.Equal(source, scene.Source);
        Assert.All(scene.Shapes.ToArray(), shape => Assert.Equal(ShapeKind.Entity, shape.Kind));
        Assert.Contains("Client", scene.ToText());
        Assert.Contains("primary key", scene.ToText());
        // Keys joined by a comma alone, each attribute a row of columns, as Mermaid 13's text output draws them.
        Assert.Matches(@"│ PK,FK *│", scene.ToText());
        Assert.Matches(@"│ string\[\] *│ items *│", scene.ToText());
        Assert.Contains(scene.Shapes.ToArray(), shape => shape.Id == "Order table");
        Assert.Contains('├', scene.ToText());
    }

    [Theory]
    [InlineData("A ||--?? B : invalid")]
    [InlineData("A ||--o{ B")]
    [InlineData("A {\nint id")]
    [InlineData("A {\nmissingType\n}")]
    public void InvalidEntityConstructs_RetainSourceFallback(string body) => Assert.False(MermaidDiagram.TryArrangeText("erDiagram\n" + body, out _));

    [Fact]
    public void QuotedAttributeTypeAndName_AreDrawnWithoutBackticks() {
        PixelScene scene = MermaidDiagram.Arrange("erDiagram\nHOTEL {\nstring `geo.accuracy` PK \"the `x` comment\"\n`my.type` address\n}");
        ScenePart hotel = scene.Parts.Single(static part => part.Kind == ScenePartKind.Node);
        Assert.Equal("HOTEL\nstring geo.accuracy PK \"the x comment\"\nmy.type address", hotel.Text);
    }

    /// <summary>
    /// 13.0.0's ER frame pads 20 on every side and puts its title in a 16 px band (shared/src/layout/graph.ts groupPadding), and
    /// a self-relationship takes its 42 px loop, the 6 px gap and its label on the side it is drawn on only
    /// (core/src/layout/layered/index.ts reserveLoop, diagram-er/src/layout/ends.ts erMetrics). The views are 13.0.0's.
    /// </summary>
    [Theory]
    [InlineData("erDiagram\n  subgraph Sales\n    CUSTOMER ||--o{ ORDER : places\n  end\n", "0 0 191 289")]
    [InlineData("erDiagram\n  subgraph G\n  end\n  subgraph H\n    X\n  end\n", "0 0 271 139")]
    [InlineData("erDiagram\n  PERSON ||--o{ PERSON : manages\n  PERSON ||--|| DESK : uses\n", "0 0 262 237")]
    [InlineData("erDiagram\n  direction LR\n  PERSON ||--o{ PERSON : manages\n", "0 0 140 159")]
    public void Mermaid13_FramesAndSelfLoops_TakeMermaidsRoom(string source, string view) {
        (string? drawn, _, DiagnosticCode[] codes) = Probe(source);
        Assert.Equal(view, drawn);
        Assert.Empty(codes);
    }

    private const string Orders = "erDiagram\n  CUSTOMER ||--o{ ORDER : places\n  CUSTOMER {\n    int id PK\n    string name\n  }\n  ORDER }|..|{ ITEM : contains\n";
    private const string Fan = "erDiagram\n  A ||--o{ B : x\n  A ||--o{ C : y\n  A ||--o{ D : z\n";

    private static string ErConfig(string keys, string body = Orders, string head = "") => "---\n" + head + "config:\n  er:\n" + keys + "---\n" + body;

    /// <summary>The view of a source under the Mermaid 13 host theme, and what the render reported.</summary>
    private static (string? View, XElement Svg, DiagnosticCode[] Codes) Probe(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        return ((string?)svg.Attribute("viewBox"), svg, [.. document.Diagnostics.ToArray().Select(static diagnostic => diagnostic.Code)]);
    }

    private static bool Paints(XElement svg, string attribute, string colour) =>
        svg.Descendants().Any(element => element.Name.LocalName == "rect" && (string?)element.Attribute(attribute) == colour);

    /// <summary>Mermaid 13.0.0 gives the same view with <c>er.useMaxWidth</c> true and false: the key only sets the root's width.</summary>
    [Theory]
    [InlineData("true")]
    [InlineData("false")]
    public void Mermaid13_UseMaxWidth_KeepsTheView(string value) =>
        Assert.Equal("0 0 218 479", Probe(ErConfig("    useMaxWidth: " + value + "\n")).View);

    /// <summary>
    /// Mermaid 13.0.0's title is the root's 14 px with its baseline <c>er.titleTopMargin</c> (25) above the drawing, and the view
    /// grows in whole pixels to hold it with 8 around it (diagram-er render.ts, shared svg/document.ts titledViewBox): 46, 81
    /// and 21 over the 479 of the drawing, and 70 on each side of a box narrower than the title.
    /// </summary>
    [Theory]
    [InlineData("", Orders, "0 0 218 525")]
    [InlineData("    titleTopMargin: 60\n", Orders, "0 0 218 560")]
    [InlineData("    titleTopMargin: 0\n", Orders, "0 0 218 500")]
    [InlineData("", Fan, "0 0 420 283")]
    public void Mermaid13_TitleBand_FollowsTitleTopMargin(string keys, string body, string view) =>
        Assert.Equal(view, Probe(ErConfig(keys + "    useMaxWidth: true\n", body, "title: My title\n")).View);

    /// <summary>A title wider than the drawing widens the view on both sides, as 13.0.0's does (280 by 133 for one 100 px box).</summary>
    [Fact]
    public void Mermaid13_TitleWiderThanTheDrawing_WidensTheView() {
        (string? view, XElement svg, _) = Probe("---\ntitle: A fairly long title that is wider than one box\n---\nerDiagram\n  A\n");
        Assert.Equal("0 0 280 133", view);
        XNamespace ns = "http://www.w3.org/2000/svg";
        Assert.Equal("14", (string?)svg.Descendants(ns + "text").First(static text => text.Value.StartsWith("A fairly", StringComparison.Ordinal)).Attribute("font-size"));
    }

    /// <summary>Mermaid 13.0.0's views for <c>er.diagramPadding</c> (20 unset) and <c>er.entityPadding</c> (15 unset).</summary>
    [Theory]
    [InlineData("diagramPadding: 50", "0 0 278 539")]
    [InlineData("diagramPadding: 0", "0 0 178 439")]
    [InlineData("entityPadding: 30", "0 0 308 629")]
    [InlineData("entityPadding: 0", "0 0 140 329")]
    public void Mermaid13_Paddings_AreMermaids(string key, string view) =>
        Assert.Equal(view, Probe(ErConfig("    " + key + "\n")).View);

    /// <summary>
    /// Mermaid 13.0.0's views for <c>er.nodeSpacing</c> (v12's 40 unset) and <c>er.rankSpacing</c> (80 unset): the gap between
    /// boxes on a rank and between ranks, to the pixel.
    /// </summary>
    [Theory]
    [InlineData("", Fan, "0 0 420 237")]
    [InlineData("    nodeSpacing: 300\n", Fan, "0 0 940 237")]
    [InlineData("    nodeSpacing: 300\n", Orders, "0 0 218 479")]
    [InlineData("    rankSpacing: 200\n", Fan, "0 0 420 357")]
    [InlineData("    rankSpacing: 200\n", Orders, "0 0 218 719")]
    [InlineData("    rankSpacing: 10\n", Orders, "0 0 218 339")]
    public void Mermaid13_Spacings_AreMermaids(string keys, string body, string view) =>
        Assert.Equal(view, Probe(ErConfig(keys + "    useMaxWidth: true\n", body)).View);

    /// <summary>
    /// 13.0.0 warns of a length that is no number from 0 up (ER_CONFIG_IGNORED) and draws its default. A negative
    /// <c>titleTopMargin</c>, which 13.0.0 takes and draws the title over the boxes with, is warned of and drawn as 25 here.
    /// </summary>
    [Fact]
    public void Mermaid13_InvalidLengths_WarnAndDrawTheDefaults() {
        (string? view, _, DiagnosticCode[] codes) = Probe(ErConfig(
            "    nodeSpacing: -5\n    rankSpacing: abc\n    diagramPadding: -1\n    entityPadding: x\n    titleTopMargin: -40\n", Fan, "title: T\n"));
        Assert.Equal("0 0 420 283", view);
        Assert.Equal(Enumerable.Repeat(DiagnosticCode.NotRendered, 5), codes);
    }

    /// <summary>
    /// <c>er.theme</c> names the diagram's theme and beats the top-level one, as in 13.0.0: forest draws 16 px in its green,
    /// neutral over a top-level forest in grey.
    /// </summary>
    [Theory]
    [InlineData("", "    theme: forest\n", "#cde498", "#13540c")]
    [InlineData("  theme: forest\n", "    theme: neutral\n", "#eeeeee", "#999999")]
    public void Mermaid13_DiagramTheme_BeatsTheTopLevelTheme(string top, string keys, string fill, string stroke) {
        (string? view, XElement svg, DiagnosticCode[] codes) = Probe("---\nconfig:\n" + top + "  er:\n" + keys + "---\n" + Orders);
        Assert.Equal("0 0 231 495", view);
        Assert.True(Paints(svg, "fill", fill) && Paints(svg, "stroke", stroke));
        Assert.Empty(codes);
    }

    /// <summary>13.0.0's dark palette has borders and no fills: each box takes its slot's border on the theme's own fill (#23254a).</summary>
    [Fact]
    public void Mermaid13_DarkTheme_KeepsTheThemeFillUnderTheSlotBorders() {
        XElement svg = Probe(ErConfig("    theme: dark\n")).Svg;
        Assert.True(Paints(svg, "fill", "#23254a") && Paints(svg, "stroke", "#e879f9") && Paints(svg, "stroke", "#2dd4bf") && Paints(svg, "stroke", "#fb923c"));
        Assert.False(Paints(svg, "fill", "#232341"));
    }

    /// <summary>A palette slot is an entity's place among the entities, as 13.0.0's <c>order</c>: the group frames take none.</summary>
    [Fact]
    public void Mermaid13_PaletteSlots_CountEntitiesNotGroups() {
        XElement grouped = Probe("erDiagram\n  subgraph g1\n    A1 ||--|| A2 : l\n  end\n  subgraph g2\n    B1\n  end\n").Svg;
        foreach (string slot in (string[])["#e879f9", "#2dd4bf", "#fb923c"])
            Assert.True(Paints(grouped, "stroke", slot), slot);
        Assert.False(Paints(grouped, "stroke", "#22d3ee"));
    }

    /// <summary>A theme 13.0.0 has none of is warned of (THEME_UNAVAILABLE) and drawn with the default, palette slots and all.</summary>
    [Fact]
    public void Mermaid13_UnknownTheme_WarnsAndDrawsTheDefault() {
        (string? view, XElement svg, DiagnosticCode[] codes) = Probe(ErConfig("    theme: nosuch\n"));
        Assert.Equal("0 0 218 479", view);
        Assert.True(Paints(svg, "fill", "#fdf4ff") && Paints(svg, "stroke", "#e879f9"));
        Assert.Equal([DiagnosticCode.NotRendered], codes);
    }

    /// <summary>With <c>markdownAlwaysOn</c> false, markdown in a label is drawn as written and warned of once, as 13.0.0's MARKDOWN_NOT_READ.</summary>
    [Theory]
    [InlineData("  er:\n    markdownAlwaysOn: false\n")]
    [InlineData("  markdownAlwaysOn: false\n")]
    public void Mermaid13_MarkdownOff_WarnsOnce(string keys) {
        (string? view, _, DiagnosticCode[] codes) = Probe("---\nconfig:\n" + keys + "---\nerDiagram\n  A ||--|| B : \"**bold** l\"\n");
        Assert.Equal("0 0 140 237", view);
        Assert.Equal([DiagnosticCode.MarkdownNotRead], codes);
    }

    /// <summary>
    /// Every cardinality and line alias of 13.0.0's lexer (parser/lexer.ts INITIAL_RULES), in any case, draws the two boxes and
    /// the tag in 13.0.0's view; the header is <c>erDiagram</c> in that case only.
    /// </summary>
    [Theory]
    [InlineData("A one or zero to one or more B : l")]
    [InlineData("A zero or many optionally to only one B : l")]
    [InlineData("A zero or one to zero or more B : l")]
    [InlineData("A one or many optionally to many B : l")]
    [InlineData("A 1+ -- 0+ B : l")]
    [InlineData("A many(0) .. many(1) B : l")]
    [InlineData("A one to many B : l")]
    [InlineData("A 1 to 1 B : l")]
    [InlineData("A }|.-|{ B : l")]
    [InlineData("A ||-.o| B : l")]
    [InlineData("A u--o{ B : l")]
    [InlineData("A ONE OR ZERO TO MANY B : l")]
    public void Mermaid13_CardinalityAndLineAliases_AreRead(string relationship) {
        (string? view, _, DiagnosticCode[] codes) = Probe("erDiagram\n  " + relationship + "\n");
        Assert.Equal("0 0 140 237", view);
        Assert.Empty(codes);
        Assert.False(MermaidDiagram.TryArrange("ERDIAGRAM\n  " + relationship + "\n", out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
    }

    /// <summary>The four directions in either case, as 13.0.0 lays them out.</summary>
    [Theory]
    [InlineData("LR", "0 0 340 87")]
    [InlineData("lr", "0 0 340 87")]
    [InlineData("RL", "0 0 340 87")]
    [InlineData("BT", "0 0 140 237")]
    [InlineData("tb", "0 0 140 237")]
    public void Mermaid13_Directions_AreRead(string direction, string view) =>
        Assert.Equal(view, Probe("erDiagram\n  direction " + direction + "\n  A ||--|| B : l\n").View);

    /// <summary>13.0.0's ER has no click or link statement: the words are entity names, here as there (five boxes).</summary>
    [Fact]
    public void Mermaid13_ClickIsNoStatement() {
        (string? view, XElement svg, DiagnosticCode[] codes) = Probe("erDiagram\n  A ||--|| B : l\n  click A href \"https://x.y\"\n");
        Assert.Equal("0 0 560 237", view);
        Assert.Empty(codes);
        Assert.Contains(svg.Descendants(), static element => element.Name.LocalName == "text" && element.Value == "click");
    }

    /// <summary>A group is framed the same way whether or not the diagram has an entity: its shadow, its room and its title's place.</summary>
    [Fact]
    public void EmptySubgraph_IsFramedAsOneBesideAnEntity() {
        static string Frame(string source) {
            PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
            string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
            XElement frame = XDocument.Parse(svg).Descendants().First(static element => element.Name.LocalName == "rect" && (string?)element.Attribute("width") != "100%");
            return $"{(string?)frame.Attribute("width")}x{(string?)frame.Attribute("height")}{(svg.Contains("filter", StringComparison.Ordinal) ? " shadow" : "")}";
        }
        string alone = Frame("erDiagram\n  subgraph emptyDomain\n  end");
        Assert.Equal(Frame("erDiagram\n  subgraph emptyDomain\n  end\n  A"), alone);
        Assert.EndsWith(" shadow", alone, StringComparison.Ordinal);
    }

    /// <summary>A name read as Markdown breaks where a plain one does (core text label.ts <c>RE_BREAK</c>); the lines are Mermaid 13.0.0's.</summary>
    [Theory]
    [InlineData("a~!@#$^&*()-=+[]{}|/;:abcdefghijklmnop(abcdef)", new[] { "a~!@#$^&*()-=+[]", "{}|/;:abcdefghijklmnop(abcdef)" })]
    [InlineData("abcdefghijklmnop-abcdefghijklmnop(abcdef)", new[] { "abcdefghijklmnop-", "abcdefghijklmnop(abcdef)" })]
    [InlineData("abcdefghijklmnop€£abcdefghijk", new[] { "abcdefghijklmnop€", "£abcdefghijk" })]
    public void NamesWithoutSpaces_BreakAfterPunctuation(string name, string[] lines) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange($"erDiagram\n  \"{name}\"", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Equal(lines, root.Descendants().Where(static element => element.Name.LocalName == "text").Select(static element => element.Value));
    }
}
