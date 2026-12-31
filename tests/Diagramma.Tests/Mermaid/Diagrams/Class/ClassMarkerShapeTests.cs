using System.Globalization;
using System.Xml.Linq;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

/// <summary>
/// Class's markers and dash as Mermaid 13.0.0 draws them in Edge (diagram-class
/// render/markers.ts, render/render.ts), probed in classic and default.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class ClassMarkerShapeTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    /// <summary>
    /// A lollipop is a 12 px circle 1.5 px off the interface, its outline inside, filled with the box fill: 13.0.0 draws
    /// r 5.5 under a 1 px outline in classic (#ececff) and r 5 under 2 px in default (#f0f1fe).
    /// </summary>
    [Theory]
    [InlineData(true, "5.5", "1", "#ececff")]
    [InlineData(false, "5", "2", "#f0f1fe")]
    public void Lollipop_IsMermaid13sCircle(bool classic, string radius, string outline, string fill) {
        XElement svg = Draw("classDiagram\n  S --() T\n", classic);
        XElement[] circles = [.. svg.Descendants(Svg + "circle")];
        XElement ring = Assert.Single(circles, circle => (string?)circle.Attribute("r") == radius && circle.Attribute("stroke") is not null);
        Assert.Equal(outline, (string?)ring.Attribute("stroke-width"));
        Assert.Contains(circles, circle => (string?)circle.Attribute("r") == radius && (string?)circle.Attribute("fill") == fill);
    }

    /// <summary>A `..` relation is dashed 3 on 3 and a note's line 2 on 2 (render/render.ts DASHED and DOTTED).</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DashedLines_Dash3On3_AndNoteLines2On2(bool classic) {
        XElement svg = Draw("classDiagram\n  K ..> L\n  M .. N\n  note for K \"note\"\n", classic);
        string[] dashes = [.. svg.Descendants().Select(static e => (string?)e.Attribute("stroke-dasharray")).OfType<string>()];
        Assert.Equal(["2 2", "3 3", "3 3"], dashes.Order());
    }

    /// <summary>
    /// The six marker variables shape the markers: classMarkerStrokeWidth 3 outlines the hollow triangle, diamond and lollipop,
    /// classFilledMarkerStrokeWidth 2 the filled diamond and arrow, extensionMarkerLength 20 makes the triangle 20 deep, and the
    /// gaps hold each marker off the box (13.0.0 in Edge, classic: triangle tip 4 px off, composition 6, dependency 8).
    /// </summary>
    [Fact]
    public void MarkerVariables_ShapeTheMarkers() {
        const string body = "classDiagram\n  A <|-- B\n  C *-- D\n  E o-- F\n  G <-- H\n  S --() T\n";
        XElement plain = Draw(body, true);
        XElement set = Draw("---\nconfig:\n  themeVariables:\n    classMarkerStrokeWidth: 3\n    classFilledMarkerStrokeWidth: 2\n    extensionMarkerLength: 20\n"
            + "    extensionMarkerGap: 4\n    compositionMarkerGap: 6\n    dependencyMarkerGap: 8\n---\n" + body, true);
        // The hollow triangle and diamond; the filled diamond and arrow are outlined by a second, unfilled polygon.
        Assert.Equal(2, Polygons(set).Count(static p => (string?)p.Attribute("fill") == "none" && (string?)p.Attribute("stroke-width") == "3"));
        Assert.Equal(2, Polygons(set).Count(static p => (string?)p.Attribute("fill") == "none" && (string?)p.Attribute("stroke-width") == "2"));
        Assert.Contains(set.Descendants(Svg + "circle"), static c => (string?)c.Attribute("stroke-width") == "3" && (string?)c.Attribute("r") == "4.5");
        // The triangle: 20 deep, 3 px further from its box than unset (a gap of 4 for 0.25 and the half outline).
        XElement triangle = Polygons(set).First(static p => (string?)p.Attribute("fill") == "none" && Points(p).Length == 3);
        float[] ys = [.. Points(triangle).Select(static p => p.Y)];
        Assert.Equal(20 - 1.5f, ys.Max() - ys.Min(), 1);
        Assert.NotEqual(Polygons(plain).Select(static p => (string?)p.Attribute("points")), Polygons(set).Select(static p => (string?)p.Attribute("points")));
    }

    /// <summary>
    /// The CPU raster paints each class box, filled marker and lollipop in the colour its SVG shape is filled with, at the SVG's
    /// place, in classic and default.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SvgAndCpuRaster_PaintTheSameBoxesAndMarkers(bool classic) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("classDiagram\n  class A {\n    +int x\n  }\n  A *-- B\n  S --() T\n",
            new PixelLayoutOptions { DefaultTheme = classic ? DiagramTheme.Classic : DiagramTheme.Default }));
        XElement svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        int checkedShapes = 0;
        foreach (XElement rect in svg.Descendants(Svg + "rect").Skip(1).Where(static rect => (string?)rect.Attribute("fill") is { Length: 7 })) {
            float x = Number(rect, "x"), y = Number(rect, "y"), height = Number(rect, "height");
            Assert.Equal((string?)rect.Attribute("fill"), Hex(ImagingSamples.Rgb(raster, (int)(x + 4), (int)(y + height - 4))));
            checkedShapes++;
        }
        XElement circle = svg.Descendants(Svg + "circle").First(static c => c.Attribute("stroke") is null);
        Assert.Equal((string?)circle.Attribute("fill"), Hex(ImagingSamples.Rgb(raster, (int)Number(circle, "cx"), (int)Number(circle, "cy"))));
        XElement diamond = Polygons(svg).First(static p => (string?)p.Attribute("fill") is { Length: 7 });
        (float X, float Y)[] corners = Points(diamond);
        Assert.Equal((string?)diamond.Attribute("fill"), Hex(ImagingSamples.Rgb(raster, (int)corners.Average(static p => p.X), (int)corners.Average(static p => p.Y))));
        Assert.Equal(3, checkedShapes);

        static float Number(XElement e, string name) {
            return float.Parse((string)e.Attribute(name)!, CultureInfo.InvariantCulture);
        }

        static string Hex(int rgb) {
            return "#" + rgb.ToString("x6", CultureInfo.InvariantCulture);
        }
    }

    private static IEnumerable<XElement> Polygons(XElement svg) => svg.Descendants(Svg + "polygon");

    private static (float X, float Y)[] Points(XElement polygon) => [.. ((string)polygon.Attribute("points")!).Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Select(static pair => pair.Split(',')).Select(static xy => (float.Parse(xy[0], CultureInfo.InvariantCulture), float.Parse(xy[1], CultureInfo.InvariantCulture)))];

    private static XElement Draw(string source, bool classic) => XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = classic ? DiagramTheme.Classic : DiagramTheme.Default })), new RasterOptions())).Root!;
}
