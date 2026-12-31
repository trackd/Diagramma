using Diagramma.Mermaid;
using System.Globalization;
using System.Xml.Linq;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

/// <summary>
/// Class statements drawn as Mermaid 13.0.0 draws them in Edge (probed with diagram-class 13.0.0 in classic, verify-9):
/// directions, accessibility, links and callbacks, styles and classes, namespaces, notes, class bodies and every relation.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class ClassSyntaxRowTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    /// <summary>`direction` lays `A &lt;|-- B` out as 13.0.0 does: TB A over B, BT B over A, RL B left of A, LR A left of B.</summary>
    [Theory]
    [InlineData("TB", 0, 1)]
    [InlineData("BT", 0, -1)]
    [InlineData("RL", -1, 0)]
    [InlineData("LR", 1, 0)]
    public void Directions_RunAsMermaid13Runs(string direction, int x, int y) {
        XElement svg = Draw("classDiagram\n  direction " + direction + "\n  A <|-- B\n");
        (float ax, float ay) = At(svg, "A");
        (float bx, float by) = At(svg, "B");
        Assert.Equal(x, MathF.Sign(MathF.Round(bx - ax)));
        Assert.Equal(y, MathF.Sign(MathF.Round(by - ay)));
    }

    /// <summary>`accTitle` and `accDescr` (one line or a block) are the SVG's title and description, as in 13.0.0.</summary>
    [Fact]
    public void Accessibility_TitlesAndDescribesTheSvg() {
        XElement svg = Draw("classDiagram\n  accTitle: The title\n  accDescr: The description\n  A <|-- B\n");
        Assert.Equal("The title", svg.Element(Svg + "title")?.Value);
        Assert.Equal("The description", svg.Element(Svg + "desc")?.Value);
        XElement block = Draw("classDiagram\n  accTitle: T\n  accDescr {\n    Two\n    lines\n  }\n  A <|-- B\n");
        Assert.Contains("Two", block.Element(Svg + "desc")?.Value, StringComparison.Ordinal);
        Assert.Contains("lines", block.Element(Svg + "desc")?.Value, StringComparison.Ordinal);
    }

    /// <summary>`link`, `click … href` and their tooltips link their classes; `callback` and `click … call` draw the class unlinked.</summary>
    [Fact]
    public void LinksAndCallbacks_ActOnTheirClasses() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("classDiagram\n  class A\n  class B\n  class C\n  class D\n  class E\n"
            + "  link A \"https://example.com/a\" \"Tip A\"\n  click B href \"https://example.com/b\" \"Tip B\"\n  callback C \"fn\" \"Tip C\"\n  click D call fn()\n"
            + "  click E href \"https://example.com/e\" _blank\n"));
        ScenePart Part(string id) => scene.Parts.Single(part => part.Id == id && part.Kind == ScenePartKind.Node);
        Assert.Equal("https://example.com/a", Part("A").Link?.Url);
        Assert.Equal("Tip A", Part("A").Tooltip);
        Assert.Equal("https://example.com/b", Part("B").Link?.Url);
        Assert.Equal("https://example.com/e", Part("E").Link?.Url);
        Assert.Null(Part("C").Link);
        Assert.Null(Part("D").Link);
    }

    /// <summary>`classDef`, `:::`, `cssClass` and `style` paint the classes 13.0.0 paints: A, B and C hot, D yellow, E cold.</summary>
    [Fact]
    public void StylesAndClasses_PaintTheirClasses() {
        XElement svg = Draw("classDiagram\n  classDef hot fill:#ff9966,stroke:#00aa00,color:#cc0000\n  classDef cold fill:#99ccff\n  class A:::hot\n  class B\n  class C\n"
            + "  class D\n  cssClass \"B,C\" hot\n  style D fill:#ffff00,stroke:#0000ff\n  A --> B\n  class E:::cold\n  E --> C\n");
        Assert.Equal(3, Fills(svg, "#ff9966"));
        Assert.Equal(1, Fills(svg, "#ffff00"));
        Assert.Equal(1, Fills(svg, "#99ccff"));
        Assert.All(svg.Descendants(Svg + "text").Where(static text => text.Value is "A" or "B" or "C"), static text => Assert.Equal("#cc0000", (string?)text.Attribute("fill")));
    }

    /// <summary>`namespace` groups its classes under its title; an edge between groups is kept.</summary>
    [Fact]
    public void Namespaces_GroupTheirClasses() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("classDiagram\n  namespace Shapes {\n    class Circle\n    class Square\n  }\n"
            + "  namespace Other {\n    class Line\n  }\n  Circle --> Line\n", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic }));
        Assert.Equal(2, scene.Parts.Count(static part => part.Kind == ScenePartKind.Group));
        Assert.Single(scene.Parts, static part => part.Kind == ScenePartKind.Edge);
        string text = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!.Value;
        foreach (string word in (string[])["Shapes", "Other", "Circle", "Square", "Line"])
            Assert.Contains(word, text, StringComparison.Ordinal);
    }

    /// <summary>`note "…"` floats and `note for A "…"` is tied to A by one dashed line; `\n` breaks a note's text.</summary>
    [Fact]
    public void Notes_FloatOrTieToTheirClass() {
        XElement svg = Draw("classDiagram\n  note \"A free note\"\n  class A\n  note for A \"Note on A\\nline two\"\n  A --> B\n");
        string[] texts = [.. svg.Descendants(Svg + "text").Select(static text => text.Value)];
        Assert.Contains("A free note", texts);
        Assert.Contains("Note on A", texts);
        Assert.Contains("line two", texts);
        Assert.Single(svg.Descendants(), static e => e.Attribute("stroke-dasharray") is not null);
    }

    /// <summary>A class body: its label, annotation, generic and members with their visibility, static and abstract classifiers.</summary>
    [Fact]
    public void ClassBodies_DrawTheirParts() {
        XElement svg = Draw("classDiagram\n  class Animal[\"Animal with label\"] {\n    +String name\n    -int age\n    #eat(food) bool\n    ~sleep()$\n    +abstract()*\n  }\n"
            + "  class Duck {\n    <<interface>>\n  }\n  class Box~T~\n  Animal <|-- Duck\n");
        XElement[] texts = [.. svg.Descendants(Svg + "text")];
        foreach (string word in (string[])["Animal with label", "+String name", "-int age", "#eat(food) : bool", "«interface»", "Duck", "Box<T>"])
            Assert.Contains(texts, text => text.Value == word);
        Assert.Contains(texts, static text => text.Value == "~sleep()" && ((string?)text.Attribute("text-decoration"))?.Contains("underline", StringComparison.Ordinal) == true);
        Assert.Contains(texts, static text => text.Value == "+abstract()" && (string?)text.Attribute("font-style") == "italic");
    }

    /// <summary>
    /// Each relation: the eleven lines of the probe keep their labels and multiplicities, hollow triangles for extension and
    /// realization, a filled and a hollow diamond, filled arrows for dependency, `..` dashed, and two lollipops (13.0.0).
    /// </summary>
    [Fact]
    public void Relations_DrawTheirMarkersLinesAndLabels() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("classDiagram\n  A <|-- B : extends\n  C *-- D : composes\n  E o-- F : aggregates\n"
            + "  G <-- H : depends\n  I -- J : links\n  K ..> L : uses\n  M ..|> N : realizes\n  O .. P : dotted\n  Q \"1\" --> \"*\" R : many\n  S --() T\n  U ()-- V\n",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic }));
        XElement svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Equal(11, scene.Parts.Count(static part => part.Kind == ScenePartKind.Edge));
        string[] texts = [.. svg.Descendants(Svg + "text").Select(static text => text.Value)];
        foreach (string word in (string[])["extends", "composes", "aggregates", "depends", "links", "uses", "realizes", "dotted", "many", "1", "*", "T", "U"])
            Assert.Contains(word, texts);
        XElement[] polygons = [.. svg.Descendants(Svg + "polygon")];
        Assert.Equal(2, polygons.Count(static p => (string?)p.Attribute("fill") == "none" && ((string)p.Attribute("points")!).Split(' ').Length == 3));
        Assert.Equal(4, polygons.Count(static p => (string?)p.Attribute("fill") is not "none" && ((string)p.Attribute("points")!).Split(' ').Length == 4));
        // The three `..` lines, each drawn in two pieces around its label.
        Assert.Equal(6, svg.Descendants().Count(static e => e.Attribute("stroke-dasharray") is not null));
        Assert.Equal(2, svg.Descendants(Svg + "circle").Count(static c => c.Attribute("stroke") is not null));
    }

    private static int Fills(XElement svg, string fill) => svg.Descendants(Svg + "rect").Count(rect => (string?)rect.Attribute("fill") == fill);

    private static XElement Draw(string source) => XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic })), new RasterOptions())).Root!;

    private static (float X, float Y) At(XElement svg, string label) {
        XElement text = svg.Descendants(Svg + "text").First(text => text.Value == label);
        return (float.Parse((string)text.Attribute("x")!, CultureInfo.InvariantCulture), float.Parse((string)text.Attribute("y")!, CultureInfo.InvariantCulture));
    }
}
