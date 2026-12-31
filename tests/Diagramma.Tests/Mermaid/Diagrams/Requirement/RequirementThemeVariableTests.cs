using System.Globalization;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Requirement;

/// <summary>
/// Requirement's theme variables as Mermaid 13.0.0 draws them in Edge (diagram-requirement theme/table.ts, render/render.ts
/// paints, boxOutline and drawRelationLabel), in the classic and the default theme.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class RequirementThemeVariableTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Body = "requirementDiagram\n  requirement test_req {\n    id: 1\n    text: the test text.\n    risk: high\n    verifymethod: test\n  }\n"
        + "  element test_entity {\n    type: simulation\n  }\n  test_entity - satisfies -> test_req\n";

    private static string Themed(params string[] variables) => "---\nconfig:\n  themeVariables:\n"
        + string.Concat(variables.Select(static v => "    " + v + "\n")) + "---\n" + Body;

    /// <summary>requirementBackground, requirementBorderColor and requirementTextColor paint every box; requirementBorderSize sizes its outline.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BoxVariables_PaintEveryBox(bool classic) {
        XElement svg = Draw(Themed("requirementBackground: '#ffe0a0'", "requirementBorderColor: '#aa0000'", "requirementTextColor: '#0000aa'"), classic);
        Assert.Equal(2, svg.Descendants(Svg + "rect").Count(static rect => (string?)rect.Attribute("fill") == "#ffe0a0"));
        Assert.True(svg.Descendants().Count(static e => (string?)e.Attribute("stroke") == "#aa0000") >= 2);
        foreach (string text in (string[])["test_req", "test_entity", "ID: 1", "Type: simulation"])
            Assert.Equal("#0000aa", Ink(svg, text));
    }

    /// <summary>
    /// relationColor strokes the line, its marker and the tag's border; relationLabelBackground and relationLabelColor (v12's names)
    /// paint the tag over requirementEdgeLabel*; relationStrokeWidth and relationArrowScale size the line and the chevron.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RelationVariables_PaintTheLineAndTheTag(bool classic) {
        XElement svg = Draw(Themed("relationColor: '#ff0000'", "relationLabelBackground: '#202060'", "relationLabelColor: '#ffcc00'",
            "requirementEdgeLabelBackground: '#00ff00'"), classic);
        Assert.Contains(svg.Descendants(Svg + "rect"), static rect => (string?)rect.Attribute("fill") == "#202060");
        Assert.Contains(svg.Descendants(Svg + "rect"), static rect => (string?)rect.Attribute("rx") is not null && (string?)rect.Attribute("stroke") == "#ff0000");
        Assert.Equal("#ffcc00", Ink(svg, "<<satisfies>>"));
        Assert.Contains(svg.Descendants(Svg + "path"), static path => (string?)path.Attribute("stroke") == "#ff0000");
        static float Width(XElement drawing) {
            return drawing.Descendants(Svg + "path").Where(static p => (string?)p.Attribute("fill") == "none")
            .Max(static p => float.Parse((string)p.Attribute("stroke-width")!, CultureInfo.InvariantCulture));
        }

        XElement plain = Draw(Body, classic), wide = Draw(Themed("relationStrokeWidth: 3"), classic);
        Assert.Equal(3, Width(wide), 2);
        Assert.True(Width(plain) < Width(wide));
        XElement scaled = Draw(Themed("relationArrowScale: 2"), classic);
        // The chevron doubles; nothing else changes.
        Assert.NotEqual(plain.ToString(), scaled.ToString());
        Assert.Equal(Size(plain), Size(scaled));
    }

    /// <summary>An authored tag alone is inked by contrast: a dark relationLabelBackground is written in white.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TagAlone_InksByContrast(bool classic) {
        Assert.Equal("#ffffff", Ink(Draw(Themed("relationLabelBackground: '#202060'"), classic), "<<satisfies>>"));
        Assert.Equal("#ffffff", Ink(Draw(Themed("requirementEdgeLabelBackground: '#202060'"), classic), "<<satisfies>>"));
    }

    /// <summary>An unreadable value is reported where it is written and the theme's paint is kept.</summary>
    [Fact]
    public void UnreadableValue_IsReportedAndDropped() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Themed("relationColor: 'nope'", "relationStrokeWidth: wide"));
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(2, document.Diagnostics.ToArray().Count(static d => d.Code == DiagnosticCode.ThemeVariableDropped));
    }

    private static string Size(XElement svg) => (string)svg.Attribute("viewBox")!;

    private const string Pair = "requirementDiagram\nrequirement r1 {\n  id: 1\n  text: the text\n  risk: high\n  verifymethod: test\n}\nelement e1 {\n  type: sim\n  docref: ref/doc\n}\n";

    /// <summary>The outline rectangles that are <paramref name="height"/> tall, as (x, y, width).</summary>
    private static (float X, float Y, float Width)[] Boxes(XElement svg, float height) => [.. svg.Descendants(Svg + "rect")
        .Where(rect => (string?)rect.Attribute("fill") != "none" && (string?)rect.Attribute("width") != "100%" && MathF.Abs(Number(rect, "height") - height) < 0.05f)
        .Select(static rect => (Number(rect, "x"), Number(rect, "y"), Number(rect, "width")))];

    private static float Number(XElement element, string name) => float.Parse((string)element.Attribute(name)!, CultureInfo.InvariantCulture);

    /// <summary>
    /// Mermaid 13.0.0 draws the front-matter title in the root's 14 px with its baseline 25 above the drawing, so the view grows by
    /// 46 (149 by 378); the relation's tag sits half the marker room (20) nearer the unmarked end: 15 under the element, 35 over
    /// the requirement.
    /// </summary>
    [Fact]
    public void Geometry_TitleBandAndTagPlaceAreMermaid13s() {
        XElement svg = Draw("---\ntitle: The Title\n---\n" + Pair + "e1 - satisfies -> r1\n", classic: false);
        Assert.Equal("0 0 149 378", (string?)svg.Attribute("viewBox"));
        Assert.Equal("14", (string?)svg.Descendants(Svg + "text").First(static text => text.Value == "The Title").Attribute("font-size"));
        (float x, float y, float width) = Assert.Single(Boxes(svg, 104.4f));
        Assert.Equal((13.84f, 54f, 121.15f), (x, y, width), ApproximatelyEqual);
        Assert.Equal((24.78f, 173.4f, 99.27f), Assert.Single(Boxes(svg, 24.1f)), ApproximatelyEqual);
        Assert.Equal((8f, 232.5f, 132.84f), Assert.Single(Boxes(svg, 136.6f)), ApproximatelyEqual);
    }

    private static bool ApproximatelyEqual((float X, float Y, float Width) a, (float X, float Y, float Width) b) =>
        MathF.Abs(a.X - b.X) < 0.06f && MathF.Abs(a.Y - b.Y) < 0.06f && MathF.Abs(a.Width - b.Width) < 0.06f;

    /// <summary>Mermaid 13.0.0 lays out the requirements, then the elements: an element written first still stands after them, and takes the later palette slot.</summary>
    [Fact]
    public void Order_RequirementsStandBeforeElements() {
        XElement svg = Draw("requirementDiagram\nelement e1 {\n  type: sim\n}\nrequirement r1 {\n  id: 1\n}\n", classic: false);
        XElement[] fills = [.. svg.Descendants(Svg + "rect").Where(static rect => (string?)rect.Attribute("fill") is "#fdf4ff" or "#f0fdfa")];
        Assert.Equal(["#fdf4ff", "#f0fdfa"], fills.OrderBy(static rect => Number(rect, "x")).Select(static rect => (string?)rect.Attribute("fill")));
        Assert.True(Number(svg.Descendants(Svg + "text").First(static text => text.Value == "r1"), "x") < Number(svg.Descendants(Svg + "text").First(static text => text.Value == "e1"), "x"));
    }

    /// <summary>Mermaid 13.0.0 stands a rank whose boxes only send relations on one line: the shorter box's foot is level with the taller's (112.4).</summary>
    [Fact]
    public void Geometry_ARankThatOnlySendsStandsOnOneLine() {
        XElement svg = Draw(Pair + "requirement r2 {\n  id: 2\n}\ne1 - satisfies -> r1\nr2 - traces -> r1\n", classic: false);
        Assert.Equal(24.1f, Assert.Single(Boxes(svg, 88.3f)).Y, 0.06f);
        Assert.Equal(8f, Assert.Single(Boxes(svg, 104.4f)).Y, 0.06f);
    }

    /// <summary>
    /// A field's markdown styles the words in it, and the box is as wide as the styled line: 134.38 in Mermaid 13.0.0 against
    /// 132.84 plain. Bold text is measured here at 1.1 times the regular advances, not from Arimo's bold table, so 133.93.
    /// </summary>
    [Fact]
    public void Markdown_FieldWordsAreStyledAndMeasured() {
        XElement svg = Draw("requirementDiagram\nrequirement r1 {\n  id: 1\n  text: the **bold** text\n  risk: high\n  verifymethod: test\n}\n", classic: false);
        Assert.Equal("bold", (string?)svg.Descendants(Svg + "text").First(static text => text.Value == "bold").Attribute("font-weight"));
        Assert.Null(svg.Descendants(Svg + "text").First(static text => text.Value == "Text: the ").Attribute("font-weight"));
        Assert.InRange(Assert.Single(Boxes(svg, 136.6f)).Width, 133.8f, 134.45f);
    }

    /// <summary>A name's markdown styles its words over the name's bold.</summary>
    [Fact]
    public void Markdown_NameWordsAreStyledOverItsBold() {
        XElement name = Draw("requirementDiagram\nrequirement \"*n1*\" {\n  id: 1\n}\n", classic: false).Descendants(Svg + "text").First(static text => text.Value == "n1");
        Assert.Equal(("bold", "italic"), ((string?)name.Attribute("font-weight"), (string?)name.Attribute("font-style")));
    }

    /// <summary>
    /// As Mermaid 13.0.0 (parser/builder.ts, D433): <c>style</c> and <c>class</c> reach only the boxes defined before them, and
    /// <c>classDef default</c> only those defined before it; each lost statement warns.
    /// </summary>
    [Fact]
    public void Styling_ReachesOnlyTheBoxesDefinedBeforeIt() {
        string source = "requirementDiagram\nclass r1 hot\nstyle r1 fill:#00ff00\nclassDef hot fill:#ff9966\n" + Pair[19..] + "classDef default fill:#eeeeee\nrequirement late {\n  id: 9\n}\n";
        XElement svg = Draw(source, classic: false);
        string[] fills = [.. svg.Descendants(Svg + "rect").Where(static rect => (string?)rect.Attribute("width") != "100%").Select(static rect => (string)rect.Attribute("fill")!).Where(static fill => fill != "none")];
        Assert.Equal(["#eeeeee", "#f0fdfa", "#eeeeee"], fills);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(2, document.Diagnostics.ToArray().Count(static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered));
    }

    private static string? Ink(XElement svg, string label) => (string?)svg.Descendants(Svg + "text").First(text => text.Value == label).Attribute("fill");

    private static XElement Draw(string source, bool classic) => XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = classic ? DiagramTheme.Classic : DiagramTheme.Default })), new RasterOptions())).Root!;

    private static int Graded(XElement svg) => svg.Descendants().Count(static e => ((string?)e.Attribute("stroke"))?.StartsWith("url(#", StringComparison.Ordinal) == true);

    /// <summary>Under neo a requirement's outline and divider are stroked with the theme's gradient (diagram-requirement render/render.ts).</summary>
    [Fact]
    public void Mermaid13_Neo_OutlinesRequirementsInTheGradient() =>
        Assert.Equal(2, Graded(Draw("---\nconfig:\n  theme: neo\n---\nrequirementDiagram\n  requirement r {\n    id: 1\n    text: t\n  }\n", false)));
}
