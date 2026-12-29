using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Timeline;

/// <summary>
/// The timeline's theme variables, as Mermaid 13.0.0 draws them in Edge (diagram-timeline theme/table.ts, render/paint.ts): in the
/// default and dark themes a box is "tint and outline", its slot's fill and outline, labelled in the text colour.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class TimelineThemeVariableTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Body = "timeline\n2002 : LinkedIn\n2004 : Facebook : Google\n2005 : YouTube\n2006 : Twitter\n";

    /// <summary>
    /// <c>timelineSlotFill&lt;n&gt;</c> and <c>timelineSlotBorder&lt;n&gt;</c> paint the boxes of slot n, a period and its events, in the
    /// default and dark themes; the classic family draws from its cScale palettes and reads neither.
    /// </summary>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void SlotVariables_PaintTheirSlotsBoxes(bool dark, bool modern) {
        const string variables = "%%{init: {\"themeVariables\": {\"timelineSlotFill1\": \"#13579b\", \"timelineSlotBorder1\": \"#9b5713\", \"timelineSlotFill3\": \"#135713\"}}}%%\n";
        XElement svg = Draw(variables + Body, modern ? dark ? DiagramTheme.Mermaid13Dark : DiagramTheme.Mermaid13 : DiagramTheme.Classic);
        int fills = svg.Descendants(Svg + "rect").Count(static e => (string?)e.Attribute("fill") == "#13579b");
        int strokes = svg.Descendants(Svg + "rect").Count(static e => (string?)e.Attribute("stroke") == "#9b5713");
        int other = svg.Descendants(Svg + "rect").Count(static e => (string?)e.Attribute("fill") == "#135713");
        // Slot 1 is 2004 and its two events; slot 3 is 2006 and its event.
        Assert.Equal(modern ? (3, 3, 2) : (0, 0, 0), (fills, strokes, other));
    }

    /// <summary>
    /// With any variable written, a tinted box is still labelled in the text colour: the classic family's white labels of
    /// slots 0 and 3 (v12 cScaleLabel0 and 3) are not the default theme's.
    /// </summary>
    [Fact]
    public void AuthoredVariable_KeepsTheTintedLabelsInTheTextColour() {
        XElement svg = Draw("%%{init: {\"themeVariables\": {\"timelineSlotFill5\": \"#13579b\"}}}%%\n" + Body, DiagramTheme.Mermaid13);
        foreach (string label in (string[])["2002", "LinkedIn", "2006", "Twitter", "2004"])
            Assert.Equal("#1f2240", (string?)svg.Descendants(Svg + "text").First(e => e.Value == label).Attribute("fill"));
    }

    /// <summary>
    /// Mermaid 13 sets a label's first line <c>timelineLabelOffset</c> and 1 em below its box's top (render/render.ts drawNode), an
    /// event's half the padding and <c>timelineEventLabelShift</c> below: 20 and 13 in the modern family at 14 px, 10 and 10 in
    /// the classic family at 16 px. Edge measures 13.0.0's first lines at these drops from the box tops.
    /// </summary>
    [Theory]
    [InlineData("", false, 34, 27)]
    [InlineData("", true, 26, 26)]
    [InlineData("\"timelineLabelOffset\": 8", false, 22, 27)]
    [InlineData("\"timelineLabelOffset\": \"8px\"", false, 22, 27)]
    [InlineData("\"timelineLabelOffset\": \"padding\"", true, 36, 26)]
    [InlineData("\"timelineEventLabelShift\": 10", false, 34, 34)]
    [InlineData("\"timelineEventLabelShift\": \" 10 \"", true, 26, 36)]
    // Mermaid 13 drops a length it cannot read (a word, an exponent, a sign) and the family's value stays; a `k * padding`
    // never reaches the theme from diagram text, whose `*` config/resolve.ts blanks.
    [InlineData("\"timelineLabelOffset\": \"2*padding\", \"timelineEventLabelShift\": \"1e1\"", false, 34, 27)]
    [InlineData("\"timelineLabelOffset\": \"-3\", \"timelineEventLabelShift\": \"big\"", true, 26, 26)]
    public void LabelOffsets_FollowTheFamilyAndTheVariables(string variables, bool classic, float period, float eventDrop) {
        XElement svg = Draw(Init(variables, classic ? "classic" : null) + Body, DiagramTheme.Mermaid13);
        Assert.Equal(period, Drop(svg, "2002"), 0.01f);
        Assert.Equal(eventDrop, Drop(svg, "LinkedIn"), 0.01f);
    }

    /// <summary>
    /// <c>timelineRadius</c> rounds a box's top corners, at most half the box, the bottom square (render/render.ts boxPath): the
    /// classic family's cScale boxes at 12 px; the modern family's square tinted boxes, outlined, take v12's curves.
    /// </summary>
    [Fact]
    public void Radius_RoundsTheTopCorners() {
        XElement classic = Draw(Init("\"timelineRadius\": 12", "classic") + Body, DiagramTheme.Mermaid13);
        Assert.Equal(9, classic.Descendants(Svg + "rect").Count(static e => (string?)e.Attribute("rx") == "12"));
        Assert.DoesNotContain(classic.Descendants(Svg + "rect"), static e => (string?)e.Attribute("rx") == "5");
        XElement square = Draw(Init("\"timelineRadius\": 0", "classic") + Body, DiagramTheme.Mermaid13);
        Assert.DoesNotContain(square.Descendants(Svg + "rect"), static e => e.Attribute("rx") is not null);
        XElement modern = Draw(Init("\"timelineRadius\": \"9px\"") + Body, DiagramTheme.Mermaid13);
        // Nine boxes, each one outlined shape that casts the shadow, as 13.0.0 writes it; slot 0 is 2002 and its event.
        XElement[] outlines = [.. modern.Descendants(Svg + "polygon").Where(static e => (string?)e.Attribute("stroke") == "#e879f9")];
        Assert.Equal(2, outlines.Length);
        Assert.Equal(9, modern.Descendants(Svg + "polygon").Count(static e => ((string?)e.Attribute("points"))!.Split(' ').Length == 16));
        Assert.Empty(Draw(Body, DiagramTheme.Mermaid13).Descendants(Svg + "polygon").Where(static e => ((string?)e.Attribute("points"))!.Split(' ').Length == 16));
    }

    /// <summary>
    /// <c>timelineScaleColors</c> paints a box in the cScale palettes with a cScaleInv rule under it, an event 1.2 times brighter
    /// (render/paint.ts): in the default theme #f4a8ff ruled #0b5700 and labelled #1f2240, in dark labelled the fill darkened 75%.
    /// </summary>
    [Fact]
    public void ScaleColors_PaintTheCScalePalettesInTheModernFamily() {
        XElement light = Draw(Init("\"timelineScaleColors\": true") + Body, DiagramTheme.Mermaid13);
        Assert.Equal("#f4a8ff", Box(light, "2002"));
        Assert.Equal("#ffcaff", Box(light, "LinkedIn"));
        Assert.Contains(light.Descendants(Svg + "line"), static e => (string?)e.Attribute("stroke") == "#0b5700");
        Assert.Equal(("#1f2240", "#25294d"), (Ink(light, "2002"), Ink(light, "LinkedIn")));
        XElement dark = Draw(Init("\"timelineScaleColors\": \"TRUE\"", "dark") + Body, DiagramTheme.Mermaid13);
        Assert.Equal(("#f4a8ff", "#230029", "#2a0031"), (Box(dark, "2002"), Ink(dark, "2002"), Ink(dark, "LinkedIn")));
        // 13.0.0 draws the axis and connectors in the last slot's label colour, #220004 on the dark canvas; Diagramma keeps them in
        // the line colour (deliberate-differences.json).
        Assert.DoesNotContain(dark.Descendants(Svg + "line"), static e => (string?)e.Attribute("stroke") == "#220004");
        Assert.Equal("#e8e9f7", (string?)dark.Descendants(Svg + "line").Last().Attribute("stroke"));
    }

    /// <summary>
    /// Without the cScale palettes a box is "tint and outline" where the theme has a border palette and <c>timelineTintedBoxes</c>
    /// is on, else plain (render/paint.ts): mainBkg outlined in the palette slot or nodeBorder, labelled in nodeBorder, an event
    /// brighter. The classic family has no border palette, so its boxes are plain whatever timelineTintedBoxes says.
    /// </summary>
    [Theory]
    [InlineData("\"timelineTintedBoxes\": false", null, "#e879f9", "#6a6fdc", "#ff91ff", "#7f85ff")]
    [InlineData("\"timelineTintedBoxes\": false", "dark", "#23254a", "#8a8ff5", "#2a2c59", "#a6acff")]
    [InlineData("\"timelineScaleColors\": false", "classic", "#ececff", "#9370db", "#ffffff", "#b086ff")]
    [InlineData("\"timelineScaleColors\": false, \"timelineTintedBoxes\": true", "forest", "#cde498", "#13540c", "#f6ffb6", "#17650e")]
    public void PlainBoxes_TakeMainBkgAndNodeBorder(string variables, string? theme, string fill, string text, string eventFill, string eventText) {
        XElement svg = Draw(Init(variables, theme) + Body, DiagramTheme.Mermaid13);
        Assert.Equal((fill, text, eventFill, eventText), (Box(svg, "2002"), Ink(svg, "2002"), Box(svg, "LinkedIn"), Ink(svg, "LinkedIn")));
        Assert.DoesNotContain(svg.Descendants(Svg + "line"), static e => (string?)e.Attribute("stroke-width") == "3.75");
    }

    /// <summary>Each line is as wide in the SVG as 13.0.0's: 4 px axis, 3 px rule, 2 px connectors, and the theme's outline on plain boxes.</summary>
    [Theory]
    [InlineData("\"timelineScaleColors\": true", "2,3,4")]
    [InlineData("\"timelineTintedBoxes\": false", "2")]
    public void Lines_HaveMermaidsWidths(string variables, string widths) =>
        Assert.Equal(widths, string.Join(',', Draw(Init(variables, null) + Body, DiagramTheme.Mermaid13).Descendants()
            .Select(static e => (string?)e.Attribute("stroke-width")).OfType<string>().Distinct().Order()));

    /// <summary>
    /// The classic family's cScaleLabel (core/src/theme/specs): neutral labels slots 0 and 2 in its cScale1, the others in its
    /// scaleLabelColor #333333; base in its primaryTextColor; an event's label 1.2 times brighter.
    /// </summary>
    [Theory]
    [InlineData("neutral", "#f4f4f4", "#ffffff", "#333333")]
    [InlineData("base", "#333333", "#3d3d3d", "#333333")]
    [InlineData("forest", "#000000", "#000000", "#000000")]
    public void ClassicScaleLabels_FollowTheirTheme(string theme, string first, string firstEvent, string second) {
        XElement svg = Draw(Init("", theme) + Body, DiagramTheme.Mermaid13);
        Assert.Equal((first, firstEvent, second), (Ink(svg, "2002"), Ink(svg, "LinkedIn"), Ink(svg, "2004")));
    }

    /// <summary>An authored cScale0 fills slot 0's boxes and cScaleLabel1 inks slot 1's text outside the cScale palettes too (render/paint.ts overrides).</summary>
    [Theory]
    [InlineData(null, "#1f2240")]
    [InlineData("redux", "#28253d")]
    [InlineData("redux-color", "#28253d")]
    [InlineData("neo", "#333333")]
    public void AuthoredScaleColours_PaintTheirSlot(string? theme, string first) {
        XElement svg = Draw(Init("\"cScale0\": \"#ff0000\", \"cScaleLabel1\": \"#00aa00\"", theme) + Body, DiagramTheme.Mermaid13);
        Assert.Equal(("#ff0000", first, "#00aa00"), (Box(svg, "2002"), Ink(svg, "2002"), Ink(svg, "2004")));
    }

    [Fact]
    public void ReduxBoxes_AreFilledAsNodes_SoTheirTextReads() {
        XElement svg = Draw(Init("", "redux") + Body, DiagramTheme.Mermaid13);
        Assert.Equal(("#ffffff", "#28253d"), (Box(svg, "2004"), Ink(svg, "2004")));
    }

    /// <summary>Mermaid 13's canvas: a section without a period ends the drawing at the axis, and a word breaks between brackets and after a hyphen.</summary>
    [Theory]
    [InlineData("  section abc-123", 590, 265)]
    [InlineData("  2002 : [event](http://example.com)", 590, 426)]
    [InlineData("  2005 : what?yes so-and-so-on-and-on-forever", 590, 426)]
    public void Canvas_IsMermaids(string body, int width, int height) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("timeline\n" + body, new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13 }));
        Assert.Equal((width, height), scene.GetSize());
    }

    private static string Init(string variables, string? theme = null) =>
        "%%{init: {" + (theme is null ? "" : "\"theme\": \"" + theme + "\", ") + "\"themeVariables\": {" + variables + "}}}%%\n";

    private static XElement Text(XElement svg, string label) => svg.Descendants(Svg + "text").First(e => e.Value == label);

    private static string? Ink(XElement svg, string label) => (string?)Text(svg, label).Attribute("fill");

    /// <summary>The fill of the box a label sits in: the topmost opaque rectangle or polygon under it.</summary>
    private static string? Box(XElement svg, string label) => (string?)Under(svg, label).Attribute("fill");

    /// <summary>How far a label's first line (its central baseline) sits below its box's top.</summary>
    private static float Drop(XElement svg, string label) => Number(Text(svg, label), "y") - Top(Under(svg, label));

    private static XElement Under(XElement svg, string label) {
        XElement text = Text(svg, label);
        float x = Number(text, "x"), y = Number(text, "y");
        return svg.Descendants().Where(e => e.Name == Svg + "rect" || e.Name == Svg + "polygon")
            .Where(static e => e.Attribute("fill-opacity") is null && (string?)e.Attribute("fill") is { } fill && fill != "none" && e.Attribute("width")?.Value != "100%")
            .Where(e => Bounds(e) is var (left, top, right, bottom) && left <= x && x <= right && top <= y && y <= bottom)
            .OrderBy(Top).First();
    }

    private static float Top(XElement e) => Bounds(e).Top;

    private static (float Left, float Top, float Right, float Bottom) Bounds(XElement e) {
        if (e.Name == Svg + "rect")
            return (Number(e, "x"), Number(e, "y"), Number(e, "x") + Number(e, "width"), Number(e, "y") + Number(e, "height"));
        float[] points = [.. ((string)e.Attribute("points")!).Split(' ', ',').Select(static p => float.Parse(p, CultureInfo.InvariantCulture))];
        float[] xs = [.. points.Where(static (_, i) => i % 2 == 0)], ys = [.. points.Where(static (_, i) => i % 2 == 1)];
        return (xs.Min(), ys.Min(), xs.Max(), ys.Max());
    }

    private static float Number(XElement e, string name) => float.Parse((string)e.Attribute(name)!, CultureInfo.InvariantCulture);

    private static XElement Draw(string source, DiagramTheme theme) => XDocument.Parse(SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { Theme = theme })), new RasterOptions())).Root!;

    private static int Graded(XElement svg) => svg.Descendants().Count(static e => ((string?)e.Attribute("stroke"))?.StartsWith("url(#", StringComparison.Ordinal) == true);

    /// <summary>
    /// neo draws a timeline in the classic geometry (diagram-timeline theme/table.ts), its boxes the node fill in the theme's gradient
    /// with a 2 px rule in the border color under each (render/paint.ts, layout/env.ts boxStrokes).
    /// </summary>
    [Fact]
    public void Mermaid13_Neo_OutlinesBoxesInTheGradient() {
        XElement svg = Draw("---\nconfig:\n  theme: neo\n---\n" + Body, DiagramTheme.Mermaid13);
        // Four periods and five events.
        Assert.Equal(9, Graded(svg));
        Assert.Equal(9, svg.Descendants(Svg + "line").Count(static e => (string?)e.Attribute("stroke") == "#000000"));
        Assert.Equal(0, Graded(Draw("---\nconfig:\n  themeVariables:\n    useGradient: true\n---\n" + Body, DiagramTheme.Mermaid13)));
    }
}
