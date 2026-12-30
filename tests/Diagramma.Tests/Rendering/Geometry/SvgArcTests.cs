using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Rendering.Geometry;

/// <summary>What SVG writes as arc commands: a whole turn in two halves, and a cylinder's and a Venn circle's outline.</summary>
public sealed partial class SvgArcTests {
    private const string Point = @"-?[\d.]+,-?[\d.]+", Radii = @"[\d.]+,[\d.]+";
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    private delegate void SvgDraw(ref SvgWriter sink);

    [GeneratedRegex(@"A[\d.]+,[\d.]+ 0 [01] [01] (-?[\d.]+,-?[\d.]+)")]
    private static partial Regex ArcEnd();

    [GeneratedRegex(@"^M(-?[\d.]+,-?[\d.]+)")]
    private static partial Regex PathStart();

    [GeneratedRegex($"^M({Point}) A({Radii}) 0 0 1 {Point} A\\2 0 0 1 ({Point})( Z)?$")]
    private static partial Regex WholeTurn();

    [GeneratedRegex($"^M{Point} A({Radii}) 0 0 1 {Point} L{Point} A\\1 0 0 1 {Point} Z$")]
    private static partial Regex Tube();

    private static XElement Vector(SvgDraw draw) {
        var buffer = new ByteBuffer();
        var sink = new SvgWriter(buffer, "cells");
        sink.BeginFrame(new GeometryFrame(400, 400, -1, false));
        draw(ref sink);
        sink.EndFrame();
        return XDocument.Parse(FlatSvg.Of(Encoding.UTF8.GetString(buffer.Span))).Root!;
    }

    private static string[] Paths(XElement root) => [.. root.Descendants(Svg + "path").Select(static path => path.Attribute("d")!.Value)];

    private static string[] Paths(string source, DiagramTheme? theme = null) =>
        Paths(XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme ?? DiagramTheme.Terminal }), new RasterOptions())).Root!);

    /// <summary>No arc command of the path ends where it starts: a browser leaves such an arc out.</summary>
    private static void AssertDrawable(string d) {
        string at = PathStart().Match(d).Groups[1].Value;
        Assert.NotEqual("", at);
        MatchCollection arcs = ArcEnd().Matches(d);
        Assert.NotEmpty(arcs);
        foreach (Match arc in arcs) {
            Assert.NotEqual(at, arc.Groups[1].Value);
            at = arc.Groups[1].Value;
        }
    }

    [Theory]
    [InlineData(Math.Tau)]
    [InlineData(-Math.Tau)]
    [InlineData(6.2831855)]
    [InlineData(Math.Tau - 0.00001)]
    public void AWholeTurnsOutline_IsTwoHalfTurns(double sweep) {
        var stroke = new GeometryStroke(new RgbaColor(0xff0000), 2, false);
        XElement path = Assert.Single(Vector((ref SvgWriter sink) => sink.StrokeArc(new(225, 225), new(185, 185), -Math.PI / 2, sweep, stroke)).Descendants(Svg + "path"));
        string d = path.Attribute("d")!.Value, way = sweep > 0 ? "1" : "0";
        Assert.Matches($"^M225,40 A185,185 0 0 {way} 225,410 A185,185 0 0 {way} {Point}$", d);
        AssertDrawable(d);
        Assert.Equal("none", path.Attribute("fill")!.Value);
        Assert.Equal("#ff0000", path.Attribute("stroke")!.Value);
        Assert.Equal("2", path.Attribute("stroke-width")!.Value);
    }

    [Fact]
    public void APartOfATurnsOutline_IsOneArc() {
        var stroke = new GeometryStroke(new RgbaColor(0xff0000), 2, false);
        string d = Assert.Single(Paths(Vector((ref SvgWriter sink) => sink.StrokeArc(new(225, 225), new(185, 100), 0, Math.PI * 1.5, stroke))));
        Assert.Matches($"^M410,225 A185,100 0 1 1 225,125$", d);
    }

    [Fact]
    public void ANearlyWholeSector_IsTheEllipse() {
        // Its two ends would be written as one point, and the arc between them left out.
        XElement root = Vector((ref SvgWriter sink) => sink.FillSector(new(100, 100), new(80, 80), 0, Math.Tau - 0.00001, new RgbaColor(0x336699)));
        Assert.Empty(root.Descendants(Svg + "path"));
        Assert.Single(root.Descendants(Svg + "circle"));
    }

    [Theory]
    [InlineData("pie\n\"Only\" : 5")]
    [InlineData("%%{init: {\"pie\": {\"donutHole\": 0.5}}}%%\npie\n\"Only\" : 5")]
    [InlineData("pie\n\"All\" : 5\n\"None\" : 0")]
    public void AOneSlicePie_HasAnOutlineABrowserDraws(string source) {
        foreach (DiagramTheme theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            XElement root = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions())).Root!;
            string[] outlines = [.. Paths(root).Where(static d => !d.EndsWith('Z'))];
            Assert.All(outlines, AssertDrawable);
            // The slice's whole circle, as two half turns or as a circle element.
            int circles = root.Descendants(Svg + "circle").Count(static circle => circle.Attribute("fill")?.Value == "none" && circle.Attribute("stroke-opacity")?.Value != "0");
            Assert.True(outlines.Count(static d => WholeTurn().IsMatch(d)) + circles > 0);
            if (theme == DiagramTheme.Default)
                Assert.Contains(outlines, static d => WholeTurn().IsMatch(d));
        }
    }

    [Theory]
    [InlineData("flowchart LR\nA[(Database)] --> B[Box]", 1)]
    [InlineData("flowchart TD\nA@{ shape: lin-cyl, label: \"Disk\" }", 1)]
    [InlineData("sequenceDiagram\nparticipant D@{ \"type\": \"database\" }\nparticipant A\nA->>D: read", 2)]
    [InlineData("C4Context\nSystemDb(db, \"Store\", \"Keeps it\")\nSystemQueue(q, \"Queue\", \"Holds it\")", 2)]
    public void ACylinder_IsWrittenAsItsCapsArcs(string source, int cylinders) {
        foreach (DiagramTheme? theme in new[] { null, DiagramTheme.Default }) {
            XElement root = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions())).Root!;
            // Two caps of the same radii, a side between them, and closed: fill and outline, on one element or two.
            string[] tubes = [.. Paths(root).Where(static d => Tube().IsMatch(d))];
            Assert.InRange(tubes.Length, cylinders, 2 * cylinders);
            Assert.All(tubes, AssertDrawable);
            // Nothing is left flattened along a cap.
            Assert.DoesNotContain(root.Descendants(Svg + "polygon"), static polygon => polygon.Attribute("points")!.Value.Split(' ').Length > 16);
        }
    }

    [Fact]
    public void AVennSet_IsWrittenAsACircleOfTwoHalfTurns() {
        string[] circles = [.. Paths("venn-beta\nset A\nset B\nunion A,B").Where(static d => d.EndsWith('Z'))];
        Assert.Equal(2, circles.Length);
        Assert.All(circles, static d => {
            Match match = WholeTurn().Match(d);
            Assert.True(match.Success, d);
            Assert.Equal(match.Groups[1].Value, match.Groups[3].Value);
            AssertDrawable(d);
        });
    }

    [Fact]
    public void APolygonOfArcs_IsDrawnAsItsPoints() {
        // What is not SVG draws the points a cylinder and a circle always had, at any scale and inside another drawing.
        Span<Vector2> points = stackalloc Vector2[PixelShapes.MaxPoints];
        Vector2 center = new(100.5f, 80.25f), size = new(120, 90);
        Vector2[] outline = points[..PixelShapes.Outline(ShapeKind.Cylinder, center, size, points)].ToArray();
        var circle = new Vector2[96];
        for (int i = 0; i < circle.Length; i++)
            circle[i] = new Vector2(100, 80) + (new Vector2(MathF.Cos(MathF.Tau * i / 96), MathF.Sin(MathF.Tau * i / 96)) * 61.5f);
        var arcs = new PixelSceneBuilder();
        PixelShapes.Draw(arcs, ShapeKind.Cylinder, center, size, 0xddeeff, 0x336699, 1.5f);
        arcs.FillPolygon(circle, new ArcRuns(new(61.5f), circle.Length), new RgbaColor(0x993366, 60));
        var plain = new PixelSceneBuilder();
        plain.FillPolygon(outline, 0xddeeff);
        plain.StrokePolygon(outline, 0x336699, 1.5f);
        PixelCommand rim = arcs.Commands[2];
        Assert.Equal(PixelCommandKind.StrokeArc, rim.Kind);
        plain.StrokeArc(rim.A, rim.B, rim.Start, rim.Sweep, 0x336699, 1.5f);
        plain.FillPolygon(circle, new RgbaColor(0x993366, 60));
        var renderer = new ImageRenderer();
        foreach (int scale in new[] { 1, 2, 3 }) {
            var options = new ImageOptions { Raster = new RasterOptions { Scale = scale } };
            Assert.Equal(renderer.RenderPng(plain.Build(220, 170), options), renderer.RenderPng(arcs.Build(220, 170), options));
        }
        var around = new PixelSceneBuilder();
        around.Include(arcs, new(7.25f, 3));
        var aroundPlain = new PixelSceneBuilder();
        aroundPlain.Include(plain, new(7.25f, 3));
        Assert.Equal(renderer.RenderPng(aroundPlain.Build(230, 180)), renderer.RenderPng(around.Build(230, 180)));
        // The arcs go with it, and their end points move as the drawing does.
        string moved = FlatSvg.EncodeToString(around.Build(230, 180), new RasterOptions());
        Assert.Contains("<path d=\"M47.75,", moved, StringComparison.Ordinal);
        Assert.Contains(" A60,", moved, StringComparison.Ordinal);
        Assert.Contains(" A61.5,61.5 0 0 1 45.75,83 A61.5,61.5 0 0 1 168.75,83 Z", moved, StringComparison.Ordinal);
        Assert.DoesNotContain("<polygon", moved, StringComparison.Ordinal);
        // At another scale the radii are that scale's.
        Assert.Contains(" A123,123 0 0 1 ", FlatSvg.EncodeToString(arcs.Build(220, 170), new RasterOptions { Scale = 2 }), StringComparison.Ordinal);
    }

    [Fact]
    public void ArcsThatDoNotFitThePoints_AreWrittenAsAPolygon() {
        Vector2[] corners = [new(10, 10), new(50, 10), new(50, 50), new(30, 60), new(10, 50)];
        foreach (ArcRuns arcs in new ArcRuns[] { new(new(20), 1, 2), new(new(20), 4, 3), new(new(20), 3), new(new(20), 5), new(new(20), 2, 1) }) {
            var scene = new PixelSceneBuilder();
            scene.FillPolygon(corners, arcs, new RgbaColor(0x336699));
            scene.StrokePolygon(corners, arcs, new RgbaColor(0), 1);
            XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene.Build(70, 70), new RasterOptions())).Root!;
            Assert.Equal(2, root.Descendants(Svg + "polygon").Count());
            Assert.Empty(root.Descendants(Svg + "path"));
        }
    }
}
