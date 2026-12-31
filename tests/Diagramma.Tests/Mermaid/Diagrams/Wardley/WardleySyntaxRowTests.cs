using Diagramma.Mermaid;
using System.Numerics;
using System.Globalization;
using System.Xml.Linq;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Wardley;

/// <summary>
/// Wardley statements drawn as Mermaid 13.0.0 draws them in Edge (probed with diagram-wardley 13.0.0 in classic and default,
/// verify-10): the header, title, accessibility, size, stages, anchors, components with their label offset, strategy and inertia,
/// trends, links with their flows, dashes and labels, pipelines, notes, annotations and (de)accelerators.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class WardleySyntaxRowTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    /// <summary>`wardley` and its alias `wardley-beta` start the same map.</summary>
    [Fact]
    public void Header_AndItsAliasDrawTheSameMap() {
        const string body = "\ntitle T\ncomponent A [0.5, 0.5]\n";
        Assert.Equal(Draw("wardley" + body).ToString(), Draw("wardley-beta" + body).ToString());
    }

    /// <summary>`title` is drawn at the top (the last one wins); `accTitle` and `accDescr` (a line or a block) title and describe the SVG.</summary>
    [Fact]
    public void TitleAndAccessibility_AsMermaid13() {
        XElement svg = Draw("wardley\ntitle First\naccTitle: Pipe map\naccDescr {\n  two\n  lines\n}\ncomponent A [0.5, 0.5]\ntitle Second\n");
        Assert.Contains(Texts(svg), static text => text.Value == "Second");
        Assert.DoesNotContain(Texts(svg), static text => text.Value == "First");
        Assert.Equal("Pipe map", svg.Element(Svg + "title")?.Value);
        Assert.Contains("lines", svg.Element(Svg + "desc")?.Value, StringComparison.Ordinal);
        Assert.Equal("A pipeline", Draw("wardley\naccDescr: A pipeline\ncomponent A [0.5, 0.5]\n").Element(Svg + "desc")?.Value);
    }

    /// <summary>`size [700, 500]` sets the map's pixels; unset it is 900 × 600.</summary>
    [Fact]
    public void Size_SetsTheCanvas() {
        XElement sized = Draw("wardley\nsize [700, 500]\ncomponent A [0.5, 0.5]\n"), plain = Draw("wardley\ncomponent A [0.5, 0.5]\n");
        Assert.Equal(("700", "500"), ((string?)sized.Attribute("width"), (string?)sized.Attribute("height")));
        Assert.Equal(("900", "600"), ((string?)plain.Attribute("width"), (string?)plain.Attribute("height")));
    }

    /// <summary>
    /// `evolution` names the stages (a `/ name` joins two), left to right; unless every stage has a boundary they share the axis
    /// in equal parts, as the default four do.
    /// </summary>
    [Fact]
    public void Evolution_NamesTheStages() {
        XElement svg = Draw("wardley\nevolution Novel@0.2 / First -> Emerging@0.5 -> Good -> Best\ncomponent X [0.5, 0.5]\n");
        string[] names = ["Novel / First", "Emerging", "Good", "Best"];
        float[] xs = [.. names.Select(name => F(Texts(svg).Single(text => text.Value == name), "x"))];
        Assert.True(xs.Zip(xs.Skip(1)).All(static pair => pair.First < pair.Second));
        float[] dividers = [.. svg.Descendants(Svg + "polyline").Where(static line => (string?)line.Attribute("stroke-dasharray") == "5 5")
            .Select(static line => float.Parse(((string)line.Attribute("points")!).Split(',')[0], CultureInfo.InvariantCulture))];
        Assert.Equal([249, 450, 651], dividers);
    }

    /// <summary>
    /// A component sits at `[visibility, evolution]` (visibility up, evolution right); an anchor is its bold name alone; `label [x, y]`
    /// moves a label by pixels.
    /// </summary>
    [Fact]
    public void ComponentsAndAnchors_SitWhereTheySay() {
        PixelScene scene = Arrange("wardley\nanchor User [0.95, 0.5]\ncomponent Tea [0.7, 0.6]\ncomponent Kettle [0.4, 0.3] label [-30, 10]\n");
        Vector2 Center(string id) {
            (Vector2 min, Vector2 max) = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == id));
            return (min + max) / 2;
        }
        Assert.True(Center("User").Y < Center("Tea").Y && Center("Tea").Y < Center("Kettle").Y);
        Assert.True(Center("Kettle").X < Center("Tea").X);
        Assert.Equal(ScenePartKind.Group, scene.Parts.Single(static part => part.Id == "User").Kind);
        XElement svg = Xml(scene);
        Assert.Equal("bold", (string?)Texts(svg).Single(static text => text.Value == "User").Attribute("font-weight"));
        XElement kettle = Texts(svg).Single(static text => text.Value == "Kettle");
        float circle = svg.Descendants(Svg + "circle").Select(static c => F(c, "cx")).Min();
        Assert.True(F(kettle, "x") < circle, "label [-30, 10] puts the label left of its circle");
    }

    /// <summary>The strategies' overlays: build #eeeeee stroked black, buy #cccccc, outsource #666666, market three dots; inertia a bar.</summary>
    [Fact]
    public void StrategiesAndInertia_AsMermaid13() {
        XElement svg = Draw("wardley\ncomponent A [0.8, 0.2] (build)\ncomponent B [0.7, 0.45] (buy)\ncomponent C [0.6, 0.7] (outsource)\n"
            + "component D [0.5, 0.85] (market)\ncomponent E [0.35, 0.3] inertia\ncomponent F [0.25, 0.55] (inertia)\n");
        string[] fills = [.. svg.Descendants(Svg + "circle").Select(static c => (string?)c.Attribute("fill")).OfType<string>()];
        foreach (string fill in (string[])["#eeeeee", "#cccccc", "#666666"])
            Assert.Contains(fill, fills);
        Assert.Contains(svg.Descendants(Svg + "circle"), static c => (string?)c.Attribute("stroke") == "#000000");
        Assert.Equal(3, svg.Descendants(Svg + "circle").Count(static c => (string?)c.Attribute("stroke-width") == "2" && (string?)c.Attribute("fill") == "none"));
        Assert.Equal(2, svg.Descendants(Svg + "rect").Count(static l => (string?)l.Attribute("width") == "6"));
    }

    /// <summary>`evolve` draws a dashed trend with a head from the component to its new evolution, in the evolution colour.</summary>
    [Fact]
    public void Evolve_DrawsATrend() {
        XElement svg = Draw("wardley\ncomponent K [0.4, 0.3]\nevolve K 0.62\n");
        XElement trend = svg.Descendants(Svg + "polyline").Single(static l => (string?)l.Attribute("stroke") == "#dc3545");
        Assert.Equal("4 4", (string?)trend.Attribute("stroke-dasharray"));
        Assert.Single(svg.Descendants(Svg + "polygon"), static p => (string?)p.Attribute("fill") == "#dc3545");
    }

    /// <summary>
    /// A pipeline's parent stands on its box and `evolve` keeps its authored visibility, so its trend slopes down to it, and ends
    /// 8 px before the target. Heads are 5 px on a link and 6 px on a trend (diagram-wardley layout/metrics.ts).
    /// </summary>
    [Fact]
    public void Evolve_OfAPipelinesParentSlopes() {
        XElement svg = Draw("wardley\nsize [800, 500]\ncomponent K [0.5, 0.35]\ncomponent P [0.2, 0.5]\npipeline K {\n  component G [0.3]\n  component E [0.55]\n}\nK +> P\nevolve K 0.8\n");
        float[][] Head(bool trend) => [.. ((string)svg.Descendants(Svg + "polygon").Single(p => (string?)p.Attribute("fill") == "#dc3545" == trend).Attribute("points")!)
            .Split(' ').Select(static point => Array.ConvertAll(point.Split(','), static value => float.Parse(value, CultureInfo.InvariantCulture)))];
        float[][] trend = Head(true), link = Head(false);
        Assert.Equal(5, MathF.Sqrt(MathF.Pow(link[1][0] - link[2][0], 2) + MathF.Pow(link[1][1] - link[2][1], 2)), 0.1f);
        Assert.Equal(6, MathF.Sqrt(MathF.Pow(trend[1][0] - trend[2][0], 2) + MathF.Pow(trend[1][1] - trend[2][1], 2)), 0.1f);
        Assert.Equal((603, 249), (MathF.Floor(trend[0][0]), MathF.Floor(trend[0][1])));
    }

    /// <summary>An annotation's part has the words its line in the list draws, without the marks of a markdown string.</summary>
    [Theory]
    [InlineData("", "\"`a **b**`\"", "1. a b")]
    [InlineData("", "\"a **b**\"", "1. a **b**")]
    [InlineData("---\nconfig:\n  markdownAlwaysOn: true\n---\n", "\"a **b**\"", "1. a b")]
    public void AnnotationPart_HasItsDrawnWords(string config, string text, string expected) {
        PixelScene scene = Arrange(config + "wardley-beta\ncomponent A [0.5, 0.5]\nannotations [0.2, 0.1]\nannotation 1, [0.4, 0.4] " + text + "\n");
        Assert.Equal(expected, scene.Parts.Single(static part => part.Kind == ScenePartKind.Note).Text);
    }

    /// <summary>
    /// `->` links two components with no head; `-.->` dashes it; `+>`, `+&lt;` and `+&lt;&gt;` give it heads forward, back or both
    /// (after either name); `+'label'>` and `+'label'&lt;` label the flow, as `; label` labels any link.
    /// </summary>
    [Fact]
    public void Links_FlowsDashesAndLabels() {
        PixelScene scene = Arrange("wardley\ncomponent A [0.9, 0.2]\ncomponent B [0.6, 0.4]\ncomponent C [0.4, 0.6]\ncomponent D [0.2, 0.8]\n"
            + "component E [0.7, 0.8]\nA -> B\nB -.-> C\nC +> D\nA +< E\nB +<> E\nC +'flows'> E\nD +'back'< E\nA -> C; uses\n");
        Assert.Equal(8, scene.Parts.Count(static part => part.Kind == ScenePartKind.Edge));
        XElement svg = Xml(scene);
        Assert.Equal(6, svg.Descendants(Svg + "polygon").Count()); // C>D, A<E, B<>E twice, C>E, D<E
        Assert.Single(svg.Descendants(Svg + "polyline"), static l => (string?)l.Attribute("stroke-dasharray") == "6 6");
        foreach (string label in (string[])["uses", "flows", "back"])
            Assert.Contains(Texts(svg), text => text.Value == label);
    }

    /// <summary>`pipeline Parent { … }`: the parent's square over a box holding its components, joined left to right.</summary>
    [Fact]
    public void Pipeline_BoxesItsComponents() {
        PixelScene scene = Arrange("wardley\ncomponent Power [0.4, 0.5]\npipeline Power {\n  component Coal [0.2]\n  component Gas [0.5]\n"
            + "  component Solar [0.8]\n}\ncomponent Home [0.8, 0.6]\nHome -> Power\n");
        Assert.Single(scene.Parts, static part => part.Kind == ScenePartKind.Group && part.Text == "Power");
        foreach (string child in (string[])["Coal", "Gas", "Solar"])
            Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Text == child);
        XElement svg = Xml(scene);
        Assert.Equal(2, svg.Descendants(Svg + "polyline").Count(static l => (string?)l.Attribute("stroke-dasharray") == "4 4"));
    }

    /// <summary>
    /// `note` writes its text bold at its point; `annotation n, [v, e] "text"` draws a numbered marker and `annotations [v, e]` the box
    /// listing them by number; `accelerator` and `deaccelerator` draw an arrow pointing right or left with their name below.
    /// </summary>
    [Fact]
    public void NotesAnnotationsAndAccelerators_AsMermaid13() {
        PixelScene scene = Arrange("wardley\ncomponent X [0.5, 0.5]\nnote \"A note here\" [0.3, 0.6]\naccelerator Faster [0.7, 0.2]\n"
            + "deaccelerator Slower [0.3, 0.7]\nannotations [0.9, 0.1]\nannotation 2,[0.4, 0.75] \"second\"\nannotation 1,[0.6, 0.4] \"first point\"\n");
        Assert.Equal(5, scene.Parts.Count(static part => part.Kind == ScenePartKind.Note));
        XElement svg = Xml(scene);
        Assert.Equal("bold", (string?)Texts(svg).Single(static text => text.Value == "A note here").Attribute("font-weight"));
        XElement[] lines = [.. Texts(svg).Where(static text => text.Value is "1. first point" or "2. second")];
        Assert.Equal(["1. first point", "2. second"], lines.OrderBy(static text => F(text, "y")).Select(static text => text.Value));
        foreach (string number in (string[])["1", "2"])
            Assert.Contains(Texts(svg), text => text.Value == number);
        Assert.True(Texts(svg).Any(static text => text.Value == "Faster") && Texts(svg).Any(static text => text.Value == "Slower"));
        // Each arrow's tip is its one point level with its middle: right of centre for an accelerator, left for a deaccelerator.
        int[] ways = [.. svg.Descendants(Svg + "polygon").Where(static polygon => (string?)polygon.Attribute("fill") != "none").Select(static polygon => ((string)polygon.Attribute("points")!).Split(' ')
                .Select(static pair => pair.Split(',').Select(static v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray()).ToArray())
            .Where(static points => points.Length == 7).Select(static points => {
                float middle = (points.Min(static q => q[1]) + points.Max(static q => q[1])) / 2;
                float center = (points.Min(static q => q[0]) + points.Max(static q => q[0])) / 2;
                return MathF.Sign(points.Single(q => MathF.Abs(q[1] - middle) < 0.5f)[0] - center);
            })];
        Assert.Equal([-1, 1], ways.Order());
    }

    /// <summary>
    /// Mermaid 13's wardley grammar has no click, link or callback (diagram-wardley parser/tokens.ts); every drawn component, link and
    /// mark is a hit region mapped to the statement that wrote it.
    /// </summary>
    [Fact]
    public void HitRegions_MapToTheirStatements() {
        const string source = "wardley\ncomponent A [0.9, 0.2]\ncomponent B [0.6, 0.4]\nA -> B; uses\nnote \"n\" [0.3, 0.3]\n";
        PixelScene scene = Arrange(source);
        foreach ((string text, string statement) in ((string, string)[])[("A", "component A [0.9, 0.2]"), ("uses", "A -> B; uses"), ("n", "note \"n\" [0.3, 0.3]")]) {
            int index = scene.Parts.ToList().FindIndex(part => part.Text == text);
            SourceSpan span = Assert.IsType<SourceSpan>(scene.Parts[index].SourceSpan);
            Assert.Equal(statement, source.Substring(span.Start, span.Length).TrimEnd());
            (Vector2 min, Vector2 max) = scene.PartBounds(index);
            Assert.True(max.X > min.X && max.Y > min.Y);
        }
    }

    private static IEnumerable<XElement> Texts(XElement svg) => svg.Descendants(Svg + "text");
    private static float F(XElement element, string name) => float.Parse((string)element.Attribute(name)!, CultureInfo.InvariantCulture);
    /// <summary>An arrow at the right end of the map widens the drawing by its 60 px; in a host's width it stands within it.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(600f)]
    public void ArrowAtTheRightEnd_StaysInsideTheCanvas(float? availableWidth) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("wardley\ncomponent X [0.5, 0.5]\naccelerator Faster [0.3, 0.98]\n",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = availableWidth }));
        XElement svg = Xml(scene);
        XElement arrow = svg.Descendants(Svg + "polygon").First(static polygon => ((string)polygon.Attribute("points")!).Split(' ').Length == 7);
        float tip = ((string)arrow.Attribute("points")!).Split(' ').Max(static pair => float.Parse(pair.Split(',')[0], CultureInfo.InvariantCulture));
        Assert.InRange(tip, 1, float.Parse(((string)svg.Attribute("viewBox")!).Split(' ')[2], CultureInfo.InvariantCulture));
    }

    private static PixelScene Arrange(string source) =>
        Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic }));
    private static XElement Xml(PixelScene scene) => XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
    private static XElement Draw(string source) => Xml(Arrange(source));

    /// <summary>The lines as wide as 13.0.0's: an axis, a link and a component 1 px, an annotation 1.5, a market dot 2 (layout/metrics.ts).</summary>
    [Fact]
    public void Lines_AreAsWideAsMermaids() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("wardley-beta\nanchor B [0.9, 0.6]\ncomponent Cup [0.7, 0.6]\ncomponent D [0.5, 0.8] (market)\nB -> Cup\nevolve Cup 0.8\nannotation 1,[0.4, 0.4] \"Std\"", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Equal(["1", "1.5", "2"], root.Descendants().Select(static element => (string?)element.Attribute("stroke-width")).OfType<string>().Distinct().Order(StringComparer.Ordinal));
    }
}
