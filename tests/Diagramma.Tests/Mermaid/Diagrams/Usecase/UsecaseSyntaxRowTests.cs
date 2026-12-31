using System.Numerics;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Usecase;

/// <summary>
/// The use case statements whose facts the meaning corpus does not project (directions, arrows, classDef, class, style,
/// accessibility and JSON tables), drawn as Mermaid 13.0.0 draws them in Edge (probed with diagram-usecase 13.0.0).
/// </summary>
public sealed class UsecaseSyntaxRowTests {
    private const string Chain = "actor User\nUser --> Login\nLogin ..> : include Auth";

    /// <summary>`TD` and `TB` run down, `BT` up, `LR` (the default) right, `RL` left, and the last direction wins.</summary>
    [Theory]
    [InlineData("direction TD\n", 0, 1)]
    [InlineData("direction TB\n", 0, 1)]
    [InlineData("direction BT\n", 0, -1)]
    [InlineData("direction LR\n", 1, 0)]
    [InlineData("direction RL\n", -1, 0)]
    [InlineData("", 1, 0)]
    [InlineData("direction TB\ndirection LR\n", 1, 0)]
    [InlineData("direction LR\ndirection BT\n", 0, -1)]
    public void Directions_RunAsMermaid13Runs(string direction, int x, int y) {
        PixelScene scene = Arrange("usecase\n" + direction + Chain, false);
        Vector2 first = Middle(scene, "Login") - Middle(scene, "User"), second = Middle(scene, "Auth") - Middle(scene, "Login");
        foreach (Vector2 way in new[] { first, second }) {
            Assert.True(Vector2.Dot(way, new(x, y)) > 40, $"{direction.Replace('\n', ' ')}: {way}");
            Assert.True(MathF.Abs(Vector2.Dot(way, new(y, x))) < 1, $"{direction.Replace('\n', ' ')}: {way}");
        }
    }

    /// <summary>
    /// Every relation label is 10 px, whatever the font size, in a tag bordered in its line's colour (diagram-usecase
    /// layout/metrics.ts edgeFontSize, render/edges.ts inkOf); where the theme has a palette, include and extend lines take
    /// its slots 10 and 2 (theme/table.ts), and else the line colour.
    /// </summary>
    [Theory]
    [InlineData(true, "#38bdf8", "#fb923c")]
    [InlineData(false, "#333333", "#333333")]
    public void RelationLabels_AreTenPixelTagsInTheirLineColour(bool modern, string include, string extend) {
        PixelScene scene = Arrange("%%{init:{\"fontSize\":20}}%%\nusecase\nactor A\nA -- says --> U1\nU1 ..> : include U2\nU3 ..> : extend U1", modern);
        XDocument svg = Xml(scene);
        XElement[] labels = [.. svg.Descendants().Where(static e => e.Name.LocalName == "text" && e.Value is "says" or "«include»" or "«extend»")];
        Assert.Equal(3, labels.Length);
        Assert.All(labels, label => Assert.Equal("10", (string?)label.Attribute("font-size")));
        string[] strokes = [.. svg.Descendants().Where(static e => e.Name.LocalName == "path").Select(static e => (string?)e.Attribute("stroke")).OfType<string>()];
        Assert.Contains(include, strokes);
        Assert.Contains(extend, strokes);
        // Each tag is outlined in its own line's colour.
        string[] tags = [.. svg.Descendants().Where(static e => e.Name.LocalName == "rect" && e.Attribute("rx") is not null).Select(static e => (string?)e.Attribute("stroke")).OfType<string>()];
        Assert.Contains(include, tags);
        Assert.Contains(extend, tags);
    }

    /// <summary>
    /// `--o` and `o--` end in an 11 px dot in the line's colour and `--x`, `x--` in a cross; `-->`, `&lt;--` point, `--` and
    /// `--|>` (a hollow triangle) as in Mermaid 13 (diagram-usecase render/markers.ts).
    /// </summary>
    [Theory]
    [InlineData("A --o B")]
    [InlineData("A o-- B")]
    [InlineData("A -- why --o B")]
    [InlineData("A o-- why -- B")]
    public void CircleEnds_AreDotsInTheLineColour(string relation) {
        XDocument svg = Xml(Arrange("usecase\nactor A\n" + relation, false));
        XElement dot = Assert.Single(svg.Descendants(), static e => e.Name.LocalName == "circle" && (string?)e.Attribute("r") == "5.5");
        Assert.Equal("#333333", (string?)dot.Attribute("fill"));
        Assert.Null(dot.Attribute("stroke"));
    }

    [Theory]
    [InlineData("A --> B", 1)]
    [InlineData("A <-- B", 1)]
    [InlineData("A ---> B", 1)]
    [InlineData("A -- B", 0)]
    [InlineData("A --x B", 0)]
    [InlineData("A x-- B", 0)]
    public void PointsAndCrosses_AreDrawnWhereTheOperatorPuts_Them(string relation, int points) {
        PixelScene scene = Arrange("usecase\nactor A\n" + relation, false);
        XDocument svg = Xml(scene);
        Assert.Equal(points, svg.Descendants().Count(static e => e.Name.LocalName == "polygon"));
        Assert.Equal(relation.Contains('x', StringComparison.Ordinal) ? 2 : 0,
            svg.Descendants().Count(static e => e.Name.LocalName == "line" && (string?)e.Attribute("stroke") == "#333333" && (string?)e.Attribute("y1") != (string?)e.Attribute("y2")
                && (string?)e.Attribute("x1") != (string?)e.Attribute("x2") && Length(e) < 16));
        // A backward operator points at its source, as in Mermaid 13's model (`reversed…` arrow types).
        Assert.Equal(relation.Contains("<--", StringComparison.Ordinal) || relation.Contains("x--", StringComparison.Ordinal), scene.Parts.Single(static p => p.Kind == ScenePartKind.Edge).From == Part(scene, "B"));

        static float Length(XElement line) {
            return Vector2.Distance(new(F(line, "x1"), F(line, "y1")), new(F(line, "x2"), F(line, "y2")));
        }

        static float F(XElement line, string name) {
            return float.Parse((string)line.Attribute(name)!, System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// `classDef` (with `default` for every element), `class` on elements and named relations, `:::` and `style` paint as
    /// Mermaid 13 paints them; an actor's figure takes an authored stroke-width (diagram-usecase render/nodes.ts).
    /// </summary>
    [Fact]
    public void ClassDefClassAndStyle_PaintTheirElementsAndRelations() {
        const string source = "usecase\nactor User:::hot\nclassDef hot fill:#ff9966,stroke:#333,stroke-width:4px\nclassDef cool fill:#99ccff,color:#cc0000\n"
            + "classDef default fill:#eeffee\nUser --> Login\nLogin --> Logout\nclass Login, Logout cool\nUser e1@--> Report\nclass e1 warn\n"
            + "classDef warn stroke:#ff0000\nstyle Report stroke:#00aa00";
        XDocument svg = Xml(Arrange(source, false));
        XElement[] figure = [.. svg.Descendants().Where(static e => e.Name.LocalName is "line" && (string?)e.Attribute("stroke") == "#333333")];
        Assert.Equal(4, figure.Length);
        float width = float.Parse((string)figure[0].Attribute("stroke-width")!, System.Globalization.CultureInfo.InvariantCulture);
        XElement oval = svg.Descendants().First(static e => e.Name.LocalName == "ellipse");
        Assert.True(width > 1.9f * float.Parse((string?)oval.Attribute("stroke-width") ?? "1", System.Globalization.CultureInfo.InvariantCulture), $"figure {width}");
        Assert.Contains(svg.Descendants(), static e => e.Name.LocalName == "circle" && (string?)e.Attribute("fill") == "#ff9966");
        Assert.Equal(2, svg.Descendants().Count(static e => e.Name.LocalName == "ellipse" && (string?)e.Attribute("fill") == "#99ccff"));
        Assert.Contains(svg.Descendants(), static e => e.Name.LocalName == "ellipse" && (string?)e.Attribute("fill") == "#eeffee");
        Assert.Contains(svg.Descendants(), static e => e.Name.LocalName == "ellipse" && (string?)e.Attribute("stroke") == "#00aa00");
        Assert.All(svg.Descendants().Where(static e => e.Name.LocalName == "text" && e.Value is "Login" or "Logout"), static e => Assert.Equal("#cc0000", (string?)e.Attribute("fill")));
        Assert.Contains(svg.Descendants(), static e => e.Name.LocalName == "path" && (string?)e.Attribute("stroke") == "#ff0000");
    }

    /// <summary>`accTitle:`, `accDescr:` and `accDescr { … }` are the SVG's title and description, drawn nowhere.</summary>
    [Theory]
    [InlineData("accTitle: Shop use cases\naccDescr: Who does what\n", "Shop use cases", "Who does what")]
    [InlineData("accTitle: Shop\naccDescr {\n  Who does\n  what in the shop\n}\n", "Shop", "Who does\nwhat in the shop")]
    public void Accessibility_IsTheTitleAndDescription(string acc, string title, string description) {
        PixelScene scene = Arrange("usecase\n" + acc + "actor User\nUser --> Login", false);
        XDocument svg = Xml(scene);
        XNamespace ns = "http://www.w3.org/2000/svg";
        Assert.Equal(title, svg.Root!.Element(ns + "title")?.Value);
        Assert.Equal(description, svg.Root!.Element(ns + "desc")?.Value);
        Assert.DoesNotContain(svg.Descendants(), e => e.Name.LocalName == "text" && (e.Value.Contains(title, StringComparison.Ordinal) || e.Value.Contains("Who", StringComparison.Ordinal)));
    }

    /// <summary>`json Id@{ … }` is a table of its keys and values, which a relation can end at.</summary>
    [Fact]
    public void JsonTables_AreTablesOfTheirKeysAndValues() {
        PixelScene scene = Arrange("usecase\nactor User\njson Order@{ \"id\": 42, \"items\": [\"a\", \"b\"], \"paid\": true }\nUser --> Order", false);
        string[] texts = [.. Xml(scene).Descendants().Where(static e => e.Name.LocalName == "text").Select(static e => e.Value)];
        Assert.Equal(["User", "Order", "id", "42", "items", "a", "b", "paid", "true"], texts);
        Assert.Equal(Part(scene, "Order"), scene.Parts.Single(static p => p.Kind == ScenePartKind.Edge).To);
    }

    /// <summary>13.0.0's grid of outlined cells: table sizes, cells (left, top, width, height) and centred texts of its SVG.</summary>
    [Theory]
    [InlineData("actor User\njson Order@{ \"id\": 42, \"items\": [\"a\", \"b\"], \"paid\": true }\nUser --> Order", "Order", 138, 122.5, 10, "42", 24.72)]
    [InlineData("json O@{ \"a\": 1 }", "O", 138, 50.2, 4, "1", 11.89)]
    [InlineData("json E@{}", "E", 138, 50.2, 4, "{}", 8)]
    [InlineData("json LongerTableNameThatIsWide@{ \"description\": \"a long value that goes on well past two hundred pixels of width\" }",
        "LongerTableNameThatIsWide", 300.9, 66.3, 4, "past two hundred pixels of width", 41.85)]
    public void Mermaid13_JsonTables_AreGridsOfOutlinedCells(string body, string id, double width, double height, int outlines, string value, double valueCenter) {
        PixelScene scene = Arrange("usecase\n" + body, true);
        (Vector2 min, Vector2 max) = scene.PartBounds(Part(scene, id));
        Assert.Equal((width, height), (Math.Round(max.X - min.X, 2), Math.Round(max.Y - min.Y, 2)));
        XElement[] cells = [.. Xml(scene).Descendants().Where(static e => e.Name.LocalName == "rect" && e.Attribute("stroke") is not null)];
        Assert.Equal(outlines, cells.Length);
        static double Number(XElement element, string name) {
            return double.Parse(element.Attribute(name)!.Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        Assert.All(cells, cell => Assert.True(Number(cell, "x") >= min.X - 0.01 && Number(cell, "x") + Number(cell, "width") <= max.X + 0.01));
        Assert.Equal((width - 2, 24.1), (Math.Round(Number(cells[1], "width"), 2), Number(cells[1], "height")));
        XElement text = Xml(scene).Descendants().Single(e => e.Name.LocalName == "text" && e.Value == value);
        Assert.Equal("middle", (string?)text.Attribute("text-anchor"));
        Assert.Equal(valueCenter, Number(text, "x") - ((min.X + max.X) / 2), 0.02);
        Assert.DoesNotContain("drop-shadow", FlatSvg.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
    }

    /// <summary>
    /// Use case diagrams have no links or callbacks: Mermaid 13.0.0 reads `click` as a use case and rejects the next word
    /// ("Expected an arrow such as `-->`, got `A`", line 4, column 7, probed in Node), and no part carries a link.
    /// </summary>
    [Theory]
    [InlineData("click A href \"https://example.com\"")]
    [InlineData("click A call go()")]
    public void Clicks_AreRejectedAtTheirTarget_AndNothingIsLinked(string click) {
        string source = "usecase\nactor A\nA --> B\n" + click;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic error = document.Diagnostics.ToArray().First(static d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(source.IndexOf("A ", source.LastIndexOf('\n'), StringComparison.Ordinal), error.Span.Start);
        Assert.False(MermaidDiagram.TryArrange(source, out _));
        Assert.All(Arrange("usecase\nactor A\nA --> B", false).Parts, static part => Assert.Null(part.Link));
    }

    /// <summary>
    /// The header is `usecase` or `usecase-beta`, in lower case, a whole word and alone on its line, and a header alone is an
    /// empty drawing; the keywords are case-sensitive but `include` and `extend`; a word that starts with a keyword is a
    /// name, and an id is ASCII letters, digits and `_` (diagram-usecase grammar/usecase.ebnf; each run through 13.0.0).
    /// </summary>
    [Theory]
    [InlineData("usecase\nactor A\nA --> B", true)]
    [InlineData("usecase-beta\nactor A", true)]
    [InlineData("usecase", true)]
    [InlineData("usecaseDiagram\nactor A", false)]
    [InlineData("usecase-betax\nactor A", false)]
    [InlineData("usecase-beta:\nactor A", false)]
    [InlineData("usecase:\nactor A", false)]
    [InlineData("usecase actor A", false)]
    [InlineData("usecase\nActor A", false)]
    [InlineData("usecase\nSystemBoundary S\nend", false)]
    [InlineData("usecase\nsystemboundary S\nend", false)]
    [InlineData("usecase\ndirection lr\nactor A", false)]
    [InlineData("usecase\nNote for A \"x\"", false)]
    [InlineData("usecase\nB ..> : INCLUDE C", true)]
    [InlineData("usecase\nB ..> : eXtEnD C", true)]
    [InlineData("usecase\nactors --> B", true)]
    [InlineData("usecase\nusecase --> B", true)]
    [InlineData("usecase\n\"Reset password\" --> B", true)]
    [InlineData("usecase\nmy-node --> B", false)]
    [InlineData("usecase\nAnvändare --> B", false)]
    [InlineData("usecase\nA\n%% c\nB", true)]
    [InlineData("usecase\nA %% c", false)]
    [InlineData("usecase\nend", false)]
    public void Mermaid13_HeadersKeywordsAndNames_AreMermaids(string source, bool accepted) =>
        Assert.Equal(accepted, MermaidDiagram.TryArrange(source, out _));

    /// <summary>
    /// What 13.0.0 makes of a name written twice (parser/build.ts): the same declaration again is the same element, a
    /// relation declares its ends as use cases, which a later `actor` or label completes, a relation may be repeated or
    /// run from an element to itself, and a second label, a nested boundary or a class or style on nothing is an error.
    /// </summary>
    [Theory]
    [InlineData("actor A\nactor A", true)]
    [InlineData("A(a)\nA(b)", false)]
    [InlineData("A --> B\nA --> B", true)]
    [InlineData("A --> A", true)]
    [InlineData("A ..> : include A", true)]
    [InlineData("actor A\nactor B\nA --|> B", true)]
    [InlineData("A --|> B", true)]
    [InlineData("A --> B\nactor A", true)]
    [InlineData("A --> B\nB(Later label)", true)]
    [InlineData("systemBoundary S\nA\nend\nA --> B", true)]
    [InlineData("systemBoundary S\nsystemBoundary T\nend\nend", false)]
    [InlineData("A\nnote for A \"n1\"\nnote for A \"n2\"", true)]
    [InlineData("note for A \"n\"\nA", true)]
    [InlineData("A:::hot\nclassDef hot fill:#f96", true)]
    [InlineData("A\nclass A missing", true)]
    [InlineData("class Nope hot", false)]
    [InlineData("style Nope fill:#f00", false)]
    [InlineData("actor A@{ type: hollow, business: true }", true)]
    [InlineData("systemBoundary S@{ type: package }\nA\nend", true)]
    [InlineData("systemBoundary S@{ type: rect }\nA\nend", true)]
    public void Mermaid13_RepeatedAndLateDeclarations_AreMermaids(string body, bool accepted) =>
        Assert.Equal(accepted, MermaidDiagram.TryArrange("usecase\n" + body, out _));

    /// <summary>
    /// A boundary written again with the same title is the same boundary with the members of both, as 13.0.0 draws it:
    /// one frame titled once, 220 by 213.7 round both use cases, on a 386 by 254 canvas.
    /// </summary>
    [Fact]
    public void RepeatedBoundary_IsOneBoundaryWithTheMembersOfBoth() {
        XElement root = Xml(Arrange("usecase\nsystemBoundary S\nA\nend\nsystemBoundary S\nB\nend\nactor U\nU --> A\nU --> B", true)).Root!;
        Assert.Equal(("386", "254"), ((string?)root.Attribute("width"), (string?)root.Attribute("height")));
        Assert.Single(root.Descendants().Where(static e => e.Name.LocalName == "text" && e.Value == "S"));
        Assert.Contains(root.Descendants(), static e => e.Name.LocalName == "rect" && (string?)e.Attribute("width") == "220" && (string?)e.Attribute("height") == "213.7");
    }

    /// <summary>
    /// Read from 13.0.0's SVG of this source: a `[rect]` use case is its label block, at least minNodeWidth (120) wide,
    /// with 16 px across and 12 down (152 by 37.8); a note is a plain box of its text, wrapped at wrappingWidth and at
    /// least as wide, with 10 px round it (140 by 36.1); and actors and use cases are outlined twice as wide as a
    /// boundary, a note 1.3 times, in every theme (layout/prepare.ts, render/metrics.ts DRAW).
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mermaid13_RectanglesNotesAndOutlines_AreMermaids(bool modern) {
        XElement root = Xml(Arrange("usecase\nactor U\nsystemBoundary S\nA(Sign in to the shop)\nend\nB[Rect]\nU --> A\nU --o B\nA ..> : include B\nnote for A \"a note\"", modern)).Root!;
        float Stroke(string name, string width, string height) {
            return float.Parse((string)root.Descendants().First(e => e.Name.LocalName == name && e.Attribute("stroke-width") is not null
            && (string?)e.Attribute(name == "ellipse" ? "rx" : "width") == width && (string?)e.Attribute(name == "ellipse" ? "ry" : "height") == height).Attribute("stroke-width")!, System.Globalization.CultureInfo.InvariantCulture);
        }
        // The boundary is 13.0.0's 240 wide: 20 (groupPad) and 20 more on the side U's edge crosses (portSep), round the 160 use case.
        float boundary = Stroke("rect", "240", modern ? "109.9" : "112.2");
        Assert.Equal(2 * boundary, Stroke("ellipse", "80", "26.9"), 0.01f);
        Assert.Equal(2 * boundary, Stroke("rect", "152", "37.8"), 0.01f);
        Assert.Equal(1.3f * boundary, Stroke("rect", "140", modern ? "36.1" : "38.4"), 0.01f);
    }

    /// <summary>
    /// 13.0.0 writes width="100%" and a max-width over the same view box for usecase.useMaxWidth true, and the intrinsic
    /// width and height for false; nothing else moves.
    /// </summary>
    [Theory]
    [InlineData("true", "width=\"391\" height=\"162\" viewBox=\"0 0 391 162\" style=\"max-width:391px;width:100%;height:auto\"")]
    [InlineData("false", "width=\"391\" height=\"162\" viewBox=\"0 0 391 162\"")]
    public void Mermaid13_UseMaxWidth_KeepsTheViewBox(string value, string root) {
        const string body = "usecase-beta\nactor Customer\nsystemBoundary Shop\n Browse(\"Browse\")\nend\nCustomer --> Browse";
        string svg = FlatSvg.EncodeToString(Arrange("%%{init: {'usecase': {'useMaxWidth': " + value + "}}}%%\n" + body, true), new RasterOptions());
        string plain = FlatSvg.EncodeToString(Arrange(body, true), new RasterOptions());
        Assert.Contains(root, svg[..svg.IndexOf('>')], StringComparison.Ordinal);
        Assert.Equal(plain[plain.IndexOf('>')..], svg[svg.IndexOf('>')..]);
    }

    private static PixelScene Arrange(string source, bool modern) => Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
    private static XDocument Xml(PixelScene scene) => XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
    private static int Part(PixelScene scene, string id) => scene.Parts.ToList().FindIndex(part => part.Id == id);
    private static Vector2 Middle(PixelScene scene, string id) {
        (Vector2 min, Vector2 max) = scene.PartBounds(Part(scene, id));
        return (min + max) / 2;
    }
}
