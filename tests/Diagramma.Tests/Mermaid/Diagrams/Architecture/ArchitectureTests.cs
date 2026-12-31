using System.Globalization;
using System.Numerics;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

public sealed class ArchitectureTests {
    [Fact]
    public void Mermaid13_BuiltInServicesUseBlueIconsAndTransparentGroups() {
        const string source = "architecture-beta\ngroup api(cloud)[API]\nservice web(server)[Web] in api\nservice db(database)[Data] in api\nweb:R --> L:db";
        static string Render(DiagramTheme theme) {
            return FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions());
        }

        string svg = Render(DiagramTheme.Default);
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement[] blue = XDocument.Parse(svg).Descendants(ns + "rect").Where(rect => (string?)rect.Attribute("fill") == "#087ebf").ToArray();
        Assert.Equal(3, blue.Length);
        Assert.Equal(2, blue.Count(rect => (string?)rect.Attribute("width") == "80" && (string?)rect.Attribute("height") == "80"));
        XElement[] services = blue.Where(rect => (string?)rect.Attribute("width") == "80").ToArray();
        float x0 = float.Parse(services[0].Attribute("x")!.Value, CultureInfo.InvariantCulture);
        float x1 = float.Parse(services[1].Attribute("x")!.Value, CultureInfo.InvariantCulture);
        Assert.Equal(60, x1 - x0 - 80);
        XElement arrow = Assert.Single(XDocument.Parse(svg).Descendants(ns + "polygon"), polygon => (string?)polygon.Attribute("fill") == "#1f2240");
        string tip = ((string)arrow.Attribute("points")!).Split(' ')[0];
        Assert.Equal(x1 + 2, float.Parse(tip.Split(',')[0], CultureInfo.InvariantCulture), 2);
        XElement group = XDocument.Parse(svg).Descendants(ns + "rect").Single(rect => (string?)rect.Attribute("stroke") == "#171717");
        Assert.Equal("300", group.Attribute("width")!.Value);
        Assert.Equal("40", group.Attribute("x")!.Value);
        Assert.Contains("stroke=\"#ffffff\"", svg);
        Assert.Contains("stroke=\"#171717\"", svg);
        Assert.DoesNotContain("fill=\"#f9f9fb\"", svg);
        XElement web = XDocument.Parse(svg).Descendants(ns + "text").Single(text => text.Value == "Web");
        XElement icon = blue.First(rect => (string?)rect.Attribute("width") == "80");
        float iconBottom = float.Parse(icon.Attribute("y")!.Value, CultureInfo.InvariantCulture) + 80;
        Assert.True(float.Parse(web.Attribute("y")!.Value, CultureInfo.InvariantCulture) > iconBottom);
        // A classic theme draws the same blue service icons: Mermaid 13 has one architecture renderer.
        Assert.Contains("fill=\"#087ebf\"", Render(DiagramTheme.Classic));
    }

    [Fact]
    public void Mermaid13_ArchitectureLabelsUseThemeFontAndConsistentLineSpacing() {
        const string body = "architecture-beta\ngroup api(cloud)[API]\nservice web(server)[A long service label that wraps] in api";
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement Render(string source, DiagramTheme theme) {
            return XDocument.Parse(FlatSvg.EncodeToString(
            MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions())).Root!;
        }

        XElement modern = Render(body, DiagramTheme.Default);
        XElement[] texts = modern.Descendants(ns + "text").ToArray();
        Assert.All(texts, text => Assert.Equal("14", text.Attribute("font-size")!.Value));
        XElement api = Assert.Single(texts, text => text.Value == "API");
        XElement[] service = texts.Where(text => text.Value != "API").ToArray();
        Assert.True(service.Length > 1);
        float Y(XElement text) {
            return float.Parse(text.Attribute("y")!.Value, CultureInfo.InvariantCulture);
        }

        float first = Y(service[0]);
        float second = Y(service[1]);
        // The wrapped service label steps one 14px line at a time, evenly; the group's title is a separate line.
        Assert.InRange(second - first, 14, 14 * 1.2f);
        if (service.Length > 2)
            Geometry.EquallySpaced([.. service.Select(Y)], 0.1f);
        Assert.True(MathF.Abs(Y(api) - first) >= 14, $"group title at {Y(api)}, service label at {first}");

        XElement named = Render("%%{init: {'theme': 'forest'}}%%\n" + body, DiagramTheme.Default);
        Assert.All(named.Descendants(ns + "text"), text => Assert.Equal("16", text.Attribute("font-size")!.Value));
        XElement legacy = Render(body, DiagramTheme.Classic);
        Assert.All(legacy.Descendants(ns + "text"), text => Assert.Equal("16", text.Attribute("font-size")!.Value));
    }

    [Fact]
    public void Mermaid13_ArchitectureGroupTitleRemainsOnOneLine() {
        const string title = "A long architecture group title";
        const string source = "architecture-beta\ngroup api(cloud)[" + title + "]\nservice web(server)[Web] in api";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        Assert.Single(XDocument.Parse(svg).Descendants(ns + "text"), text => text.Value == title);
    }

    [Fact]
    public void Mermaid13_BuiltInGlyphsIncludeTheirDistinctiveDetails() {
        const string source = "architecture-beta\nservice a(server)[Server]\nservice b(database)[Database]\nservice c(disk)[Disk]\nservice d(internet)[Internet]\nservice e(cloud)[Cloud]";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        var document = XDocument.Parse(svg);
        Assert.Contains(document.Descendants(ns + "rect"), rect => (string?)rect.Attribute("stroke") == "#ffffff" && (string?)rect.Attribute("width") == "45");
        Assert.True(document.Descendants(ns + "circle").Count(circle => (string?)circle.Attribute("fill") == "#ffffff") >= 13);
        Assert.Contains(document.Descendants(ns + "ellipse"), ellipse => (string?)ellipse.Attribute("rx") == "20" && (string?)ellipse.Attribute("ry") == "7.14");
        Assert.Contains(document.Descendants(ns + "polygon"), polygon => (string?)polygon.Attribute("stroke") == "#ffffff");
        Assert.Contains(document.Descendants(ns + "path"), path => (string?)path.Attribute("stroke") == "#ffffff" && ((string?)path.Attribute("d"))?.Length > 120);
    }

    [Fact]
    public void Mermaid13_BottomPortStartsBelowServiceLabel() {
        const string source = "architecture-beta\nservice a(server)[Service A]\nservice b(database)[Service B]\na:B --> T:b";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        var document = XDocument.Parse(svg);
        XElement label = document.Descendants(ns + "text").Single(text => text.Value == "Service A");
        XElement edge = document.Descendants(ns + "path").Single(path => (string?)path.Attribute("stroke") == "#1f2240");
        string start = edge.Attribute("d")!.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
        float startY = float.Parse(start.AsSpan(start.IndexOf(',') + 1), CultureInfo.InvariantCulture);
        Assert.True(startY > float.Parse(label.Attribute("y")!.Value, CultureInfo.InvariantCulture));
    }

    public static TheoryData<char, char> PortPairs {
        get {
            var data = new TheoryData<char, char>();
            foreach (char from in "LRTB") {
                foreach (char to in "LRTB")
                    data.Add(from, to);
            }
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(PortPairs))]
    public void Mermaid13_ArchitectureArrowsFollowBothDeclaredPorts(char from, char to) {
        string source = $"architecture-beta\nservice a(server)[A]\nservice b(database)[B]\na:{from} <--> {to}:b";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XElement[] arrows = [.. root.Descendants(ns + "polygon").Where(polygon => (string?)polygon.Attribute("fill") == "#1f2240")];
        Assert.Equal(2, arrows.Length);
        AssertArrow(arrows[0], from);
        AssertArrow(arrows[1], to);

        static void AssertArrow(XElement polygon, char port) {
            Vector2[] points = [.. ((string)polygon.Attribute("points")!).Split(' ').Select(point => {
                string[] xy = point.Split(',');
                return new Vector2(float.Parse(xy[0], CultureInfo.InvariantCulture), float.Parse(xy[1], CultureInfo.InvariantCulture));
            })];
            Assert.Equal(3, points.Length);
            Vector2 back = port switch { 'L' => -Vector2.UnitX, 'R' => Vector2.UnitX, 'T' => -Vector2.UnitY, _ => Vector2.UnitY };
            Vector2 center = (points[1] + points[2]) / 2;
            Assert.Equal(40f / 3, Vector2.Dot(center - points[0], back), 1);
            Assert.Equal(40f / 3, Vector2.Distance(points[1], points[2]), 1);
        }
    }

    [Fact]
    public void Mermaid13_ArchitectureUsesSourceAndHostEdgeColors() {
        const string body = "architecture-beta\ngroup api(cloud)[API]\nservice a(server)[A] in api\nservice b(database)[B] in api\na:R --> L:b";
        const string init = "%%{init: {'theme': 'forest', 'themeVariables': {'archEdgeColor': '#123456', 'archEdgeArrowColor': '#abcdef', 'archGroupBorderColor': '#fedcba'}}}%%\n";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        static string Render(string source, PixelLayoutOptions layout) {
            return FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, layout), new RasterOptions());
        }

        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(Render(init + body, options)).Root!;
        Assert.Contains(root.Descendants(ns + "path"), path => (string?)path.Attribute("stroke") == "#123456");
        Assert.Contains(root.Descendants(ns + "polygon"), polygon => (string?)polygon.Attribute("fill") == "#abcdef");
        Assert.Contains(root.Descendants(ns + "rect"), rectangle => (string?)rectangle.Attribute("stroke") == "#fedcba");
        // The heads take archEdgeColor where archEdgeArrowColor is unset (diagram-architecture theme/table.ts, D813; verify-16).
        const string fallback = "%%{init: {'theme': 'forest', 'themeVariables': {'lineColor': '#0000ff', 'archEdgeColor': '#123456'}}}%%\n";
        XElement fallbackRoot = XDocument.Parse(Render(fallback + body, options)).Root!;
        Assert.Contains(fallbackRoot.Descendants(ns + "polygon"), polygon => (string?)polygon.Attribute("fill") == "#123456");
        PixelLayoutOptions host = options with { Theme = DiagramTheme.Default with { ArchitectureEdge = 0x123456, ArchitectureArrow = 0xabcdef, ArchitectureGroupBorder = 0xfedcba } };
        string custom = Render(body, host);
        Assert.Contains("stroke=\"#123456\"", custom);
        Assert.Contains("fill=\"#abcdef\"", custom);
        Assert.Contains("stroke=\"#fedcba\"", custom);
    }

    [Theory]
    [InlineData("classic", "#c7c7f1")]
    [InlineData("forest", "#abb594")]
    [InlineData("neutral", "#d4d4d4")]
    [InlineData("classic-dark", "#cccccc")]
    public void ClassicThemes_BorderGroupsInTheirCalloutBorder(string theme, string border) {
        // Mermaid 13: `inline(calloutBorder, primaryBorderColor)` (diagram-architecture theme/table.ts), the classic themes'
        // callout border (core/src/theme/specs classic.ts; scales.ts `gitLabelRules` in forest.ts, neutral.ts, classic-dark.ts).
        const string body = "architecture-beta\ngroup g(cloud)[G]\nservice a(server)[A] in g";
        var options = new PixelLayoutOptions { Theme = DiagramTheme.FromMermaid(theme) };
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(body, options), new RasterOptions());
        Assert.Contains("stroke=\"" + border + "\"", svg);
        // An author's primaryBorderColor is the callout border.
        PixelLayoutOptions authored = options with { Theme = DiagramTheme.FromMermaid(theme, new Dictionary<string, string> { ["primaryBorderColor"] = "#123456" }) };
        Assert.Contains("stroke=\"#123456\"", FlatSvg.EncodeToString(MermaidDiagram.Arrange(body, authored), new RasterOptions()));
    }

    [Theory]
    [MemberData(nameof(PortPairs))]
    public void ArchitectureRoutes_RespectEveryDeclaredPortPair(char from, char to) {
        // Mermaid 13's text: the line leaves each box by a tee on the side it names, ends in an arrowhead at both, and is listed
        // by its number with its ends and sides.
        string text = MermaidDiagram.ArrangeText($"architecture-beta\nservice a(server)[A]\nservice b(database)[B]\na:{from} <--> {to}:b", new TextLayoutOptions { Width = 120 }).ToText(CellCharset.Unicode);
        Assert.EndsWith($"\n\n[1] a.{from} <--> b.{to}", text);
        Assert.Equal(2, text.Count(c => c is '►' or '◄' or '▲' or '▼'));
        Assert.Equal(2, text.Count(c => c is '┤' or '├' or '┴' or '┬'));
        Assert.Contains('1', text.AsSpan(0, text.IndexOf("\n\n", StringComparison.Ordinal)).ToString());
    }

    [Fact]
    public void ArchitectureGroups_PreserveNestedContainersIconsJunctionsAndBoundaryPorts() {
        const string source = "architecture-beta\ngroup outer(cloud)[Outer]\ngroup inner(cloud)[Inner] in outer\nservice db(database)[Data] in inner\nservice api(server)[API] in outer\njunction split\nservice web(internet)[Web]\ndb:R --> L:api\napi:R -- L:split\nsplit:R --> L:web";
        // Mermaid 13's drawing: each group's id over its title at its top left, the routes through the frames they cross, and
        // the junction a dot listed with its place.
        Assert.Equal("""
            ┌─────────────────────────────────┐
            │outer                            │
            │Outer                            │
            │                                 │
            │ ┌───────────┐                   │
            │ │inner      │                   │
            │ │Inner      │                   │
            │ │           │                   │
            │ │  ┌────┐   │         ┌───┐     │                         ┌───┐
            │ │  │ db │   │         │api│     │                         │web│
            │ │  │Data├───┼──1─────►┤API├─────┼─2───────●───────3──────►┤Web│
            │ │  └────┘   │         └───┘     │                         └───┘
            │ │           │                   │
            │ └───────────┘                   │
            └─────────────────────────────────┘

            [1] db.R --> api.L
            [2] api.R -- split.L
            [3] split.R --> web.L
            ● split (44,10)
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 200 }).ToText(CellCharset.Unicode));
    }

    [Theory]
    [InlineData("flowchart TD\nsubgraph empty [Empty]\nend")]
    public void EmptyGroups_RenderTheirContainerWithoutSyntheticNodes(string source) {
        TextScene scene = MermaidDiagram.ArrangeText(source)!;
        Assert.NotNull(scene);
        Assert.Equal(ShapeKind.Cluster, Assert.Single(scene.Shapes.ToArray()).Kind);
        Assert.Contains("Empty", scene.ToText());
        Assert.Empty(scene.Links.ToArray());
    }

    [Theory]
    [InlineData("service a(server)[A] in missing")]
    [InlineData("service a(server)[A]\na:R --> L:missing")]
    [InlineData("service a(server)[A]\nservice b(server)[B]\na:X --> L:b")]
    [InlineData("group g(cloud)[G]\nservice a(server)[A]\ng:R --> L:a")]
    [InlineData("service a(server)[A]\nservice a(server)[Duplicate]")]
    public void InvalidArchitectureComponents_RetainSourceFallback(string body) => Assert.False(MermaidDiagram.TryArrangeText("architecture-beta\n" + body, out _, new TextLayoutOptions { Width = 120 }));

    private static (int X, int Y) Port(SceneShape shape, char port) => port switch {
        'L' => (shape.X - 1, shape.Y + (shape.Height / 2)),
        'R' => (shape.X + shape.Width, shape.Y + (shape.Height / 2)),
        'T' => (shape.X + (shape.Width / 2), shape.Y - 1),
        _ => (shape.X + (shape.Width / 2), shape.Y + shape.Height)
    };
}
