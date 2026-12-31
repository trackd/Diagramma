using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Tests.Imaging;
using Diagramma.Tests.Layout.Pixels.Layered;

namespace Diagramma.Tests.Layout.Pixels.Drawing;

/// <summary>State, class and entity diagrams in pixels.</summary>
[Collection(SerialImaging.Name)]
public sealed class PixelGraphTests {
    [Fact]
    public void StraightClassMultiplicities_StayWithTheirOwnEndpoints() {
        const string source = "classDiagram\ndirection BT\nCustomer \"1\" --> \"*\" Order : places\nOrder *-- LineItem\nOrder o-- Coupon\nOrder ..> Clock\nnote for Order \"Validated on save\"";
        PixelGraph graph = Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null, keep: true);
        PixelScene scene = builder.Build(size.X, size.Y);
        int customer = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == "Customer");
        int order = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == "Order");
        GeometryLabel one = Assert.Single(builder.Labels.Where(label => label.Value == "1"));
        GeometryLabel many = Assert.Single(builder.Labels.Where(label => label.Value == "*"));
        float Distance(Vector2 point, int part) {
            (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(part);
            return Vector2.Distance(point, Vector2.Clamp(point, bounds.Min, bounds.Max));
        }
        Assert.True(Distance(new(one.X, one.Y), customer) < Distance(new(one.X, one.Y), order), "The source multiplicity moved toward the target");
        Assert.True(Distance(new(many.X, many.Y), order) < Distance(new(many.X, many.Y), customer), "The target multiplicity moved toward the source");
    }
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private static readonly Dictionary<string, string> s_samples = new() {
        ["state"] = "stateDiagram-v2\n[*] --> Idle\nIdle --> Running : start\nstate Running {\n[*] --> Load\nLoad --> Work : ready\nWork --> [*]\n}\nRunning --> Idle : stop\nRunning --> check\nstate check <<choice>>\ncheck --> Done : ok\ncheck --> Failed : error\nDone --> [*]\nnote right of Failed : Logged and retried\nnote left of Idle : Waits",
        ["state-regions"] = "stateDiagram-v2\nstate fork <<fork>>\nstate join <<join>>\n[*] --> fork\nfork --> A\nfork --> B\nA --> join\nB --> join\njoin --> Active\nstate Active {\n[*] --> NumOff\nNumOff --> NumOn : press\n--\n[*] --> CapsOff\nCapsOff --> CapsOn : press\n}",
        ["state-loops"] = "stateDiagram\nA --> A : again\nA --> B\nB --> A : back",
        ["class"] = "classDiagram\nAnimal <|-- Duck\nAnimal <|-- Fish\nAnimal : +int age\nAnimal : +isMammal() bool\nclass Duck {\n+String beakColor\n+swim()\n}\nclass Fish {\n+canEat()\n}\nCustomer \"1\" --> \"*\" Order : places\nOrder *-- LineItem\nOrder o-- Coupon\nOrder ..> Clock\nShape <|.. Square\nnote for Order \"Validated on save\"",
        ["class-namespace"] = "classDiagram\nnamespace Core {\nclass A\nclass B {\n+List~int~ items\n}\n}\nA --> B\nB --> C",
        ["entity"] = "erDiagram\nCUSTOMER ||--o{ ORDER : places\nORDER ||--|{ LINE-ITEM : contains\nCUSTOMER }|..|{ ADDRESS : uses\nORDER |o--o| INVOICE : billed\nCUSTOMER {\nstring name PK \"full name\"\nint sector FK\n}",
        ["requirement"] = "requirementDiagram\nrequirement login {\nid: 1\ntext: Users sign in (always)\nrisk: high\nverifymethod: test\n}\nfunctionalRequirement audit {\nid: 1.1\ntext: Keep a log\n}\nelement app {\ntype: service\n}\napp - satisfies -> login\nlogin - contains -> audit\napp - verifies -> audit",
        ["mindmap"] = "mindmap\n  root((Project))\n    Plan\n      s[Scope]\n      b(Budget)\n    Build\n      e{{Backend}}\n      Frontend\n    Ship",
    };

    public static TheoryData<string, string> NamesAndDirections() {
        var data = new TheoryData<string, string>();
        foreach (string name in s_samples.Keys) {
            foreach (string direction in name == "mindmap" ? ["LR"] : (string[])["TB", "BT", "LR", "RL"])
                data.Add(name, direction);
        }
        return data;
    }

    public static TheoryData<string> Names() => [.. s_samples.Keys];

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Edges_InterruptLabelBoundsAndPreserveStyleAndHitAreas(bool dotted, bool customPattern) {
        Vector2[] from = [new(0, -10), new(20, -10), new(20, 10), new(0, 10)];
        Vector2[] to = [new(100, -10), new(120, -10), new(120, 10), new(100, 10)];
        GeometryLabel[] obstacles = [new() { Color = 0, X = 60, Y = 0, Anchor = GeometryAnchor.Middle, Width = 20, FontSize = 10, LineHeight = 10, Value = "label" }];
        var drawing = new PixelSceneBuilder();
        int part = drawing.Part(ScenePartKind.Edge, "", "");
        (float Dash, float Gap)? pattern = customPattern ? (10, 7) : null;

        new PixelEdges().Draw(drawing, [new(10, 0), new(110, 0)], from, to, 0x123456, 1, dotted,
            EdgeMarker.None, EdgeMarker.None, EdgeCurve.Linear, pattern: pattern, labels: new PixelLabelObstacles.LabelGrid(obstacles), part: part);

        Assert.Equal(2, drawing.Commands.Count);
        Assert.All(drawing.Commands, command => {
            Assert.Equal(PixelCommandKind.StrokeBezier, command.Kind);
            Assert.Equal(dotted, command.Dotted);
            Assert.Equal(pattern, command.Pattern);
            Assert.Equal(0x123456, command.Ink.Rgb);
            Vector2[] points = [.. drawing.Points.Skip(command.First).Take(command.Count)];
            Assert.True(points.All(point => point.X < 49) || points.All(point => point.X > 71));
        });
        PixelScene scene = drawing.Build(120, 20);
        Assert.Equal(part, scene.HitTest(new Vector2(30, 0), 0));
        Assert.Equal(-1, scene.HitTest(new Vector2(60, 0), 0));
        Assert.Equal(part, scene.HitTest(new Vector2(90, 0), 0));
    }

    /// <summary>A curve is cut at the labels it meets, however many others the drawing has and whatever its shape.</summary>
    [Theory]
    [InlineData(1f, 1000f)]
    [InlineData(40f, 1f)]
    [InlineData(1f, 0f)]
    public void Curves_AreCutAtTheirLabelsAlone(float across, float down) {
        GeometryLabel[] met = [.. Enumerable.Range(0, 8).Select(i => Label((400 * i) + 300, 0, i * 0.3f))];
        GeometryLabel[] others = [.. Enumerable.Range(0, 400).Select(i => Label((i % 20 * 200 * across) + 77, 60 + (i / 20 * 50 * down) + (i % 3 * 20), i))];
        // A long straight curve, a bent one and one that starts under a label.
        Vector2[][] curves = [
            [new(0, 0), new(1000, 0), new(2000, 0), new(3500, 0)],
            [new(0, -40), new(900, 30), new(1200, 30), new(1500, 0), new(1800, -30), new(2500, -30), new(3400, 20)],
            [new(300, 0), new(300, 10), new(700, 10), new(700, 0)],
        ];
        foreach (Vector2[] curve in curves)
            Assert.Equal(Runs(curve, met), Runs(curve, [.. others, .. met]));

        static GeometryLabel Label(float x, float y, float rotation) {
            return new() { Color = 0, X = x, Y = y, Anchor = GeometryAnchor.Middle, Width = 40, FontSize = 10, LineHeight = 10, Rotation = rotation, Value = "label" };
        }

        static List<Vector2> Runs(Vector2[] curve, GeometryLabel[] labels) {
            var scene = new PixelSceneBuilder();
            Assert.True(PixelLabelObstacles.StrokeBezier(scene, curve, labels, 2, 0, 1, -1, out _, out _));
            var runs = new List<Vector2>();
            foreach (PixelCommand command in scene.Commands)
                runs.AddRange([new(command.First, command.Count), .. scene.Points.Skip(command.First).Take(command.Count)]);
            return runs;
        }
    }

    /// <summary>Thousands of labels in one place, as the links between the same two boxes have, cost a curve no more than the outermost.</summary>
    [Fact]
    public void Curves_LookOnlyAtTheOutermostOfNestedLabels() {
        GeometryLabel[] outer = [Label(300, 0, 60, 0), Label(330, 4, 60, 0), Label(600, 0, 50, 0.3f)];
        GeometryLabel[] nested = [
            .. Enumerable.Range(0, 2_000).Select(i => Label(300 + (i % 9), 0, 40, 0)),
            .. outer,
            .. Enumerable.Range(0, 2_000).Select(i => Label(330, 4, 10 + (i % 50), 0)),
        ];
        // Each is in every cell it covers.
        Assert.InRange(new PixelLabelObstacles.LabelGrid(nested).Placed, outer.Length, 1_000);
        // A turned label keeps the ones within it: its frame turns, and theirs do not.
        GeometryLabel[] turned = [.. Enumerable.Range(0, 20).Select(i => Label(600, 0, 20, 0)), Label(600, 0, 50, 0.3f)];
        Vector2[][] curves = [
            [new(0, 0), new(300, 0), new(600, 0), new(900, 0)],
            [new(0, -30), new(300, 40), new(600, -40), new(900, 30)],
            [new(290, 0), new(310, 2), new(340, 4), new(420, 4)],
        ];
        foreach (Vector2[] curve in curves) {
            Assert.Equal(Runs(curve, outer), Runs(curve, nested));
            Assert.Equal(Runs(curve, [Label(600, 0, 20, 0), Label(600, 0, 50, 0.3f)]), Runs(curve, turned));
        }

        static GeometryLabel Label(float x, float y, float width, float rotation) {
            return new() { Color = 0, X = x, Y = y, Anchor = GeometryAnchor.Middle, Width = width, FontSize = 10, LineHeight = 10, Rotation = rotation, Value = "label" };
        }

        static List<Vector2> Runs(Vector2[] curve, GeometryLabel[] labels) {
            var scene = new PixelSceneBuilder();
            PixelLabelObstacles.StrokeBezier(scene, curve, labels, 2, 0, 1, -1, out _, out _);
            var runs = new List<Vector2>();
            foreach (PixelCommand command in scene.Commands)
                runs.AddRange([new(command.First, command.Count), .. scene.Points.Skip(command.First).Take(command.Count)]);
            return runs;
        }
    }

    /// <summary>A drawing large enough to be recorded in pooled arrays keeps its points and areas when another is recorded after it.</summary>
    [Fact]
    public void LargeRecordings_KeepWhatTheyHadOnceTheirArraysAreReturned() {
        PixelScene first = Line(60_000, 0), second = Line(60_000, 5);
        Assert.Equal(0, first.HitTest(new Vector2(30_000, 0), 1));
        Assert.Equal(-1, first.HitTest(new Vector2(30_000, 5), 1));
        Assert.Equal(0, second.HitTest(new Vector2(30_000, 5), 1));
        Assert.Equal(60_000, first.PartAreas.Length);

        static PixelScene Line(int pieces, float y) {
            var drawing = new PixelSceneBuilder();
            int part = drawing.Part(ScenePartKind.Edge, "", "");
            for (int i = 0; i < pieces; i++) {
                Vector2[] piece = [new(i, y), new(i + 0.3f, y), new(i + 0.6f, y), new(i + 1, y)];
                drawing.StrokeBezier(piece, 0, 1, false);
                drawing.Curve(part, piece);
            }
            return drawing.Build(pieces, 10);
        }
    }

    private static PixelGraph Arrange(string source, PixelLayoutOptions? options = null) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray().Select(d => d.Code.ToString())));
        PixelLayoutOptions layout = options ?? new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal };
        string? caption = null;
        PixelGraph? graph = source.StartsWith("requirement", StringComparison.Ordinal) ? RequirementLayout.Arrange(document, layout, ref caption)
            : source.StartsWith("mindmap", StringComparison.Ordinal) ? MindmapLayout.Arrange(document, layout, ref caption)
            : source.StartsWith("state", StringComparison.Ordinal) ? StateLayout.Arrange(document, layout)
            : source.StartsWith("class", StringComparison.Ordinal) ? ClassLayout.Arrange(document, layout) : EntityLayout.Arrange(document, layout);
        Assert.True(graph is not null, string.Join("; ", document.Diagnostics.ToArray().Select(d => $"{d.Code}: {document.Text(d.Span)}")));
        return graph;
    }

    private static string Turned(string name, string direction) {
        string source = s_samples[name];
        if (name == "mindmap")
            return source;
        int line = source.IndexOf('\n', StringComparison.Ordinal);
        return $"{source[..line]}\ndirection {direction}{source[line..]}";
    }

    [Fact]
    public void Class_Mermaid13UsesNodePaletteWithoutOverridingExplicitStyles() {
        const string source = "classDiagram\nclass A\nclass B:::hot\nclass C\nclassDef hot fill:#123456,stroke:#654321";
        PixelGraph graph = Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.Equal([0xfdf4ff, 0x123456, 0xfff7ed], graph.Boxes.Select(box => box.Fill));
        Assert.Equal([0xe879f9, 0x654321, 0xfb923c], graph.Boxes.Select(box => box.Stroke));

        PixelGraph legacy = Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic });
        Assert.Equal(DiagramTheme.Classic.NodeFill.Rgb, legacy.Boxes[0].Fill);
        Assert.Equal(0x123456, legacy.Boxes[1].Fill);

        DiagramTheme hostTheme = DiagramTheme.Default with { NodeFill = 0xabcdef, NodeStroke = 0xfedcba };
        PixelGraph custom = Arrange(source, new PixelLayoutOptions { DefaultTheme = hostTheme });
        Assert.Equal(0xabcdef, custom.Boxes[0].Fill);
        Assert.Equal(0xfedcba, custom.Boxes[0].Stroke);
        Assert.Equal(0x123456, custom.Boxes[1].Fill);
    }

    [Fact]
    public void Class_Mermaid13ShowsEmptyAttributeAndOperationCompartments() {
        const string source = "classDiagram\nclass Empty\nclass Fields {\n+int value\n}\nclass Methods {\n+run()\n}";
        PixelGraph modern = Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.All(modern.Boxes, box => Assert.Equal(2, box.Sections.Count));
        Assert.Empty(modern.Boxes[0].Sections[0]);
        Assert.Empty(modern.Boxes[0].Sections[1]);
        Assert.Single(modern.Boxes[1].Sections[0]);
        Assert.Empty(modern.Boxes[1].Sections[1]);
        Assert.Empty(modern.Boxes[2].Sections[0]);
        Assert.Single(modern.Boxes[2].Sections[1]);

        // One layout in every theme: the classic family shows the empty compartments too.
        PixelGraph classic = Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic });
        Assert.All(classic.Boxes, box => Assert.Equal(2, box.Sections.Count));
        Assert.Empty(classic.Boxes[0].Sections[0]);
        Assert.Empty(classic.Boxes[0].Sections[1]);
    }

    [Fact]
    public void Class_Mermaid13SizesReduxAndClassicCompartments() {
        const string body = "classDiagram\nclass Animal {\n+int age\n+speak() string\n}\nclass Dog\nclass Methods {\n+run()\n}";
        string Render(string source, PixelLayoutOptions options) {
            return FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, options), new RasterOptions());
        }

        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        var modern = XDocument.Parse(Render(body, options));
        float Height(XElement element) {
            return float.Parse(element.Attribute("height")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        XElement[] boxes = modern.Descendants(Svg + "rect").Where(rect => (string?)rect.Attribute("fill") is "#fdf4ff" or "#f0fdfa" or "#fff7ed").ToArray();
        Assert.Equal(3, boxes.Length);
        // Two filled compartments over one over none: Animal, then Methods, then the empty Dog.
        Geometry.Increasing([Height(boxes[1]), Height(boxes[2]), Height(boxes[0])]);
        Assert.All(modern.Descendants(Svg + "text"), text => Assert.Equal("14", (string?)text.Attribute("font-size")));
        var classic = XDocument.Parse(Render("%%{init: {'theme': 'forest'}}%%\n" + body, options));
        Assert.All(classic.Descendants(Svg + "text"), text => Assert.Equal("16", (string?)text.Attribute("font-size")));
        XElement[] classicBoxes = classic.Descendants(Svg + "rect").Where(rect => (string?)rect.Attribute("fill") == "#cde498").ToArray();
        Geometry.Increasing([Height(classicBoxes[1]), Height(classicBoxes[2]), Height(classicBoxes[0])]);
        // The classic 16px text makes every compartment taller than the redux 14px one.
        for (int i = 0; i < 3; i++)
            Assert.True(Height(classicBoxes[i]) > Height(boxes[i]), $"classic box {i}");
    }

    [Fact]
    public void Class_Mermaid13UsesClassTextForNodes_AndTextColorForRelationshipLabels() {
        const string body = "classDiagram\nA --> B : relates";
        const string forest = "%%{init: {'theme': 'forest'}}%%\n";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        static string Render(string source, PixelLayoutOptions layout) {
            return FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, layout), new RasterOptions());
        }

        var parsed = XDocument.Parse(Render(forest + body, options));
        // A relation label is inked in classEdgeLabelColor, forest's textColor (#000000) on its tag, not classText (diagram-class theme/table.ts).
        static string? Fill(XDocument svg, bool label) {
            return (string?)svg.Descendants(Svg + "text").First(text => text.Value == "relates" == label).Attribute("fill");
        }

        Assert.Equal("#321b67", Fill(parsed, false));
        Assert.Equal("#000000", Fill(parsed, true));
        Assert.Contains(parsed.Descendants(Svg + "rect"), rect => (string?)rect.Attribute("rx") == "6" && rect.Attribute("stroke") is not null);
        const string custom = "%%{init: {'theme': 'forest', 'themeVariables': {'classText': '#123456'}}}%%\n";
        var authored = XDocument.Parse(Render(custom + body, options));
        Assert.Equal("#123456", Fill(authored, false));
        Assert.Equal("#000000", Fill(authored, true));
        PixelLayoutOptions host = options with { Theme = DiagramTheme.Default with { ClassText = 0xabcdef } };
        Assert.Equal("#abcdef", Fill(XDocument.Parse(Render(custom + body, host)), false));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Class_Mermaid13RoutesRoundedOrthogonalEdges(bool vertical) {
        Vector2 start = new(20, 20), end = new(100, 80);
        static Vector2[] Rectangle(Vector2 center) {
            return [center + new Vector2(-10, -10), center + new Vector2(10, -10), center + new Vector2(10, 10), center + new Vector2(-10, 10)];
        }

        var edges = new PixelEdges();
        edges.Draw(new PixelSceneBuilder(), [start, end], Rectangle(start), Rectangle(end), 0, 1, false,
            EdgeMarker.None, EdgeMarker.None, vertical ? EdgeCurve.RoundedStepVertical : EdgeCurve.RoundedStep, class13: true);
        Vector2[] expected = vertical
            ? [new(20, 30), new(20, 50), new(100, 50), new(100, 70)]
            : [new(30, 20), new(60, 20), new(60, 80), new(90, 80)];
        Assert.Equal(expected, edges.Route.ToArray());
        Assert.Equal(expected[0], edges.Curve[0]);
        Assert.Equal(expected[^1], edges.Curve[^1]);
        Assert.Contains(edges.Curve.ToArray(), point => point.X != MathF.Round(point.X) || point.Y != MathF.Round(point.Y));
    }

    [Fact]
    public void Class_Mermaid13KeepsMarkersOnRoundedRouteEndpoints() {
        Vector2[] from = [new(10, 10), new(30, 10), new(30, 30), new(10, 30)];
        Vector2[] to = [new(90, 70), new(110, 70), new(110, 90), new(90, 90)];
        var edges = new PixelEdges();
        edges.Draw(new PixelSceneBuilder(), [new(20, 20), new(100, 80)], from, to, 0, 1, false,
            EdgeMarker.Triangle, EdgeMarker.HollowDiamond, EdgeCurve.RoundedStep, class13: true);
        // The route ends on each box's facing side, level with its centre; the curve starts past the markers.
        Assert.Equal(new Vector2(from[1].X, 20), edges.Route[0]);
        Assert.Equal(new Vector2(to[0].X, 80), edges.Route[^1]);
        Assert.Equal(edges.Route[0].Y, edges.Curve[0].Y);
        Assert.Equal(edges.Route[^1].Y, edges.Curve[^1].Y);
        Assert.True(edges.Curve[0].X > edges.Route[0].X && edges.Curve[^1].X < edges.Route[^1].X, "the markers sit between box and curve");
    }

    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    [InlineData("LR")]
    [InlineData("RL")]
    public void Class_Mermaid13RoutesBranchesAndSelfEdgesInEveryDirection(string direction) {
        string source = $"classDiagram\ndirection {direction}\nA --> B\nA --> C\nB --> D\nC --> D\nA --> A";
        PixelGraph graph = Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        graph.Draw(new PixelSceneBuilder(), null, keep: true);
        Assert.Equal(5, graph.Drawn.Count);
        Assert.True(graph.Drawn[^1].Route.Length > 2);
        foreach ((Vector2[] route, Vector2[] curve) in graph.Drawn) {
            Assert.True(route.Length >= 2);
            Assert.All(route.Concat(curve), point => Assert.True(float.IsFinite(point.X) && float.IsFinite(point.Y)));
            // The self-edge's loop keeps its own rounded shape; Mermaid 13's square selfLoop is not ported yet.
            if (route.Length > 2 && route != graph.Drawn[^1].Route) {
                for (int i = 1; i < route.Length; i++)
                    Assert.True(MathF.Abs(route[i].X - route[i - 1].X) < 0.01f || MathF.Abs(route[i].Y - route[i - 1].Y) < 0.01f);
            }
        }
    }

    [Theory]
    [InlineData("Arrow", false, false, false)]
    [InlineData("Arrow", false, false, true)]
    [InlineData("Triangle", true, false, true)]
    [InlineData("Diamond", false, true, true)]
    [InlineData("HollowDiamond", false, false, true)]
    [InlineData("Arrow", true, false, false)]
    [InlineData("Triangle", false, false, false)]
    [InlineData("Triangle", true, false, false)]
    [InlineData("Diamond", false, false, false)]
    [InlineData("Diamond", true, false, false)]
    [InlineData("HollowDiamond", false, false, false)]
    [InlineData("HollowDiamond", true, false, false)]
    [InlineData("Arrow", false, true, false)]
    [InlineData("Triangle", true, true, false)]
    [InlineData("Diamond", false, true, false)]
    [InlineData("HollowDiamond", true, true, false)]
    public void Class_Mermaid13UsesReferenceRelationshipMarkers(string name, bool atStart, bool vertical, bool classic) {
        EdgeMarker marker = Enum.Parse<EdgeMarker>(name);
        Vector2 axis = vertical ? Vector2.UnitY : Vector2.UnitX;
        Vector2 origin = new(20, 20), target = origin + (axis * 120);
        static Vector2[] Rectangle(Vector2 center) {
            return [center + new Vector2(-10, -10), center + new Vector2(10, -10), center + new Vector2(10, 10), center + new Vector2(-10, 10)];
        }

        var drawing = new PixelSceneBuilder();
        // diagram-class render/markers.ts with theme/table.ts's NEO tokens (the redux family) or CLASSIC ones (the classic
        // family): v12 classic's 17 px triangle, quarter-pixel gaps and 1 px outlines on filled markers too.
        var edges = new PixelEdges { ClassMarkers = (classic ? ThemeTokens.Classic : ThemeTokens.Redux).ClassMarkers };
        edges.Draw(drawing, [origin, target], Rectangle(origin), Rectangle(target), 0, 1, false,
            atStart ? marker : EdgeMarker.None, atStart ? EdgeMarker.None : marker, class13: true);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(drawing.Build(160, 160), new RasterOptions())).Root!;
        XElement[] polygons = [.. root.Descendants(Svg + "polygon")];
        bool filled = marker is EdgeMarker.Arrow or EdgeMarker.Diamond;
        Assert.Equal(classic && filled ? 2 : 1, polygons.Length);
        XElement polygon = polygons[0];
        if (polygons.Length == 2)
            Assert.Equal((string?)polygon.Attribute("points"), (string?)polygons[1].Attribute("points"));
        string[] coordinates = ((string)polygon.Attribute("points")!).Split(' ');
        Vector2 tip = atStart ? edges.Route[0] : edges.Route[^1], back = atStart ? axis : -axis;
        Vector2 side = new(-back.Y, back.X);
        (float Along, float Across)[] expected = (classic, marker) switch {
            (false, EdgeMarker.Arrow) => [(4, 0), (13, 6), (8, 0), (13, -6)],
            (false, EdgeMarker.Triangle) => [(9.25f, 0), (16.25f, 5), (16.25f, -5)],
            (false, EdgeMarker.Diamond) => [(2.75f, 0), (11.25f, 6), (19.75f, 0), (11.25f, -6)],
            (false, _) => [(1.25f, 0), (9.25f, 5), (17.25f, 0), (9.25f, -5)],
            (true, EdgeMarker.Arrow) => [(1.5f, 0), (10, 5.5f), (5, 0), (10, -5.5f)],
            (true, EdgeMarker.Triangle) => [(0.75f, 0), (17.25f, 5.5f), (17.25f, -5.5f)],
            (true, _) => [(0.75f, 0), (9, 5.5f), (17.25f, 0), (9, -5.5f)],
        };
        Assert.Equal(expected.Length, coordinates.Length);
        for (int i = 0; i < expected.Length; i++) {
            string[] xy = coordinates[i].Split(',');
            Vector2 point = tip + (back * expected[i].Along) + (side * expected[i].Across);
            Assert.Equal(point.X, float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), 2);
            Assert.Equal(point.Y, float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture), 2);
        }
        Assert.Equal(marker is EdgeMarker.Triangle or EdgeMarker.HollowDiamond ? "none" : "#000000", (string?)polygon.Attribute("fill"));
        float trim = classic ? marker == EdgeMarker.Arrow ? 5 : 17.25f
            : marker switch { EdgeMarker.Arrow => 8, EdgeMarker.Triangle => 16.25f, EdgeMarker.Diamond => 19.75f, _ => 17.25f };
        Assert.Equal(tip + (back * trim), atStart ? edges.Curve[0] : edges.Curve[^1]);
    }

    [Fact]
    public void Class_DrawsMermaid13MarkerInEveryTheme() {
        const string source = "classDiagram\ndirection LR\nA --> B";
        PixelScene modern = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        PixelScene classic = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic });
        static int Count(PixelScene scene) {
            XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
            // The classic family outlines its filled dependency arrow too (one polygon filled, one stroked, on the same points).
            return ((string)root.Descendants(Svg + "polygon").First(polygon => polygon.Attribute("fill-opacity") is null).Attribute("points")!).Split(' ').Length;
        }
        Assert.Equal(4, Count(modern));
        Assert.Equal(4, Count(classic));
        int edge = Enumerable.Range(0, modern.Parts.Count).Single(i => modern.Parts[i].Kind == ScenePartKind.Edge);
        (Vector2 min, Vector2 max) = modern.PartBounds(edge);
        Assert.Equal(edge, modern.HitTest((min + max) / 2, 1));
    }

    [Fact]
    public void Class_Mermaid13ScalesBothMarkersOnAShortEdge() {
        Vector2[] from = [new(10, 10), new(30, 10), new(30, 30), new(10, 30)];
        Vector2[] to = [new(50, 10), new(70, 10), new(70, 30), new(50, 30)];
        var drawing = new PixelSceneBuilder();
        var edges = new PixelEdges();
        edges.Draw(drawing, [new(20, 20), new(40, 20), new(60, 20)], from, to, 0, 1, false,
            EdgeMarker.Triangle, EdgeMarker.HollowDiamond, class13: true);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(drawing.Build(80, 40), new RasterOptions())).Root!;
        XElement[] polygons = [.. root.Descendants(Svg + "polygon")];
        Assert.Equal(2, polygons.Length);
        foreach (XElement polygon in polygons) {
            foreach (string coordinate in ((string)polygon.Attribute("points")!).Split(' ')) {
                double x = double.Parse(coordinate.Split(',')[0], System.Globalization.CultureInfo.InvariantCulture);
                Assert.InRange(x, 30, 50);
            }
        }
        Assert.True(edges.Curve[0].X <= edges.Curve[^1].X);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Class_Mermaid13TrimDoesNotReverseThroughShortCollinearRouteSegments(bool nearStart) {
        Vector2[] from = [new(10, 10), new(30, 10), new(30, 30), new(10, 30)];
        Vector2[] to = [new(130, 10), new(150, 10), new(150, 30), new(130, 30)];
        var drawing = new PixelSceneBuilder();
        var edges = new PixelEdges();
        edges.Draw(drawing, [new(20, 20), new(nearStart ? 32 : 128, 20), new(140, 20)], from, to, 0, 1, false,
            EdgeMarker.Triangle, EdgeMarker.HollowDiamond, class13: true);
        Assert.Equal(from[1].X, edges.Route[0].X);
        Assert.Equal(to[0].X, edges.Route[^1].X);
        Assert.True(edges.Curve[0].X > edges.Route[0].X && edges.Curve[^1].X < edges.Route[^1].X, "the markers sit between box and curve");
        for (int i = 1; i < edges.Curve.Length; i++)
            Assert.True(edges.Curve[i].X >= edges.Curve[i - 1].X);
    }

    [Fact]
    public void Entity_Mermaid13UsesEvenRowsCenteredColumnsAndUnboldedHeaders() {
        const string source = "erDiagram\nVERY_LONG_ENTITY_NAME {\nint id PK\nstring name\n}\nVERY_LONG_ENTITY_NAME ||--o{ ORDER : places";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelGraph graph = Arrange(source, options);
        PixelGraph.Box entity = graph.Boxes[0];
        // An empty entity is Mermaid's `minEntityWidth` (100) wide.
        Assert.Equal(100, graph.Boxes[1].Size.X, 3);
        Assert.Equal(0xfdf4ff, entity.Fill);
        Assert.Equal(0xf0fdfa, graph.Boxes[1].Fill);

        var svg = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, options), new RasterOptions()));
        XElement header = Assert.Single(svg.Descendants(Svg + "text"), text => text.Value == "VERY_LONG_ENTITY_NAME");
        Assert.Null(header.Attribute("font-weight"));
        XElement first = Assert.Single(svg.Descendants(Svg + "text"), text => text.Value == "int");
        XElement second = Assert.Single(svg.Descendants(Svg + "text"), text => text.Value == "string");
        // Even rows: the header and the two attribute rows share the entity's height equally.
        Assert.Equal(entity.Size.Y / 3, (float)second.Attribute("y")! - (float)first.Attribute("y")!, 1);
        Assert.Contains(svg.Descendants(Svg + "rect"), rect => (string?)rect.Attribute("rx") == "6" && rect.Attribute("stroke") is not null);
    }

    public static TheoryData<string, bool, bool> EntityMarkers() {
        var data = new TheoryData<string, bool, bool>();
        foreach (string marker in new[] { "ExactlyOne", "ZeroOrOne", "OneOrMore", "ZeroOrMore" }) {
            foreach (bool vertical in new[] { false, true }) {
                foreach (bool atStart in new[] { false, true })
                    data.Add(marker, vertical, atStart);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EntityMarkers))]
    public void Entity_Mermaid13DrawsCardinalityMarkersOnContinuousEdges(string name, bool vertical, bool atStart) {
        EdgeMarker marker = Enum.Parse<EdgeMarker>(name);
        Vector2 axis = vertical ? Vector2.UnitY : Vector2.UnitX;
        Vector2 origin = new(20, 20), target = origin + (axis * 120);
        static Vector2[] Rectangle(Vector2 center) {
            return [center + new Vector2(-10, -10), center + new Vector2(10, -10), center + new Vector2(10, 10), center + new Vector2(-10, 10)];
        }

        var drawing = new PixelSceneBuilder();
        var edges = new PixelEdges();
        edges.Draw(drawing, [origin, origin + (axis * 40), origin + (axis * 80), target], Rectangle(origin), Rectangle(target),
            0, 1, false, atStart ? marker : EdgeMarker.None, atStart ? EdgeMarker.None : marker, er13: true, markerFill: 0xabcdef);
        Assert.Equal(edges.Route[0], edges.Curve[0]);
        Assert.Equal(edges.Route[^1], edges.Curve[^1]);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(drawing.Build(180, 180), new RasterOptions())).Root!;
        XElement[] bars = [.. root.Descendants(Svg + "line")];
        int expectedBars = marker switch { EdgeMarker.ExactlyOne => 2, EdgeMarker.ZeroOrMore => 0, _ => 1 };
        Assert.Equal(expectedBars, bars.Length);
        Assert.All(bars, bar => {
            double dx = (double)bar.Attribute("x2")! - (double)bar.Attribute("x1")!;
            double dy = (double)bar.Attribute("y2")! - (double)bar.Attribute("y1")!;
            Assert.Equal(18, Math.Sqrt((dx * dx) + (dy * dy)), 2);
        });
        Assert.Equal(marker is EdgeMarker.OneOrMore or EdgeMarker.ZeroOrMore ? 3 : 1, root.Descendants(Svg + "path").Count());
        XElement[] circles = [.. root.Descendants(Svg + "circle")];
        if (marker is EdgeMarker.ZeroOrOne or EdgeMarker.ZeroOrMore) {
            Assert.Equal(2, circles.Length);
            Assert.Equal("#abcdef", (string?)circles[0].Attribute("fill"));
            Assert.Equal(6, (double)circles[0].Attribute("r")!);
            Vector2 tip = atStart ? edges.Route[0] : edges.Route[^1];
            Vector2 back = atStart ? axis : -axis;
            Vector2 center = tip + (back * (marker == EdgeMarker.ZeroOrOne ? 21 : 28));
            Assert.Equal(center.X, (float)circles[0].Attribute("cx")!, 2);
            Assert.Equal(center.Y, (float)circles[0].Attribute("cy")!, 2);
        }
        else {
            Assert.Empty(circles);
        }
    }

    [Fact]
    public void Entity_Mermaid13ScalesMarkersOnShortEdgesAndHonorsFillColors() {
        Vector2[] from = [new(10, 10), new(30, 10), new(30, 30), new(10, 30)];
        Vector2[] to = [new(50, 10), new(70, 10), new(70, 30), new(50, 30)];
        var drawing = new PixelSceneBuilder();
        var edges = new PixelEdges();
        edges.Draw(drawing, [new(20, 20), new(40, 20), new(60, 20)], from, to,
            0, 1, false, EdgeMarker.ZeroOrOne, EdgeMarker.ZeroOrMore, er13: true, markerFill: 0xabcdef);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(drawing.Build(80, 40), new RasterOptions())).Root!;
        XElement[] circles = [.. root.Descendants(Svg + "circle").Where(circle => (string?)circle.Attribute("fill") == "#abcdef")];
        Assert.Equal(2, circles.Length);
        Assert.All(circles, circle => {
            double center = (double)circle.Attribute("cx")!, radius = (double)circle.Attribute("r")!;
            Assert.InRange(radius, 0.01, 5.99);
            Assert.InRange(center - radius, edges.Route[0].X - 0.01, edges.Route[^1].X + 0.01);
            Assert.InRange(center + radius, edges.Route[0].X - 0.01, edges.Route[^1].X + 0.01);
        });

        const string body = "erDiagram\nA |o--o{ B : relates";
        const string variables = "%%{init: {'theme': 'forest', 'themeVariables': {'mainBkg': '#123456', 'nodeBkg': '#abcdef', 'erMarkerFill': '#fedcba'}}}%%\n";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelScene scene = MermaidDiagram.Arrange(variables + body, options);
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        Assert.Contains("fill=\"#fedcba\"", svg);
        const string mainOnly = "%%{init: {'theme': 'forest', 'themeVariables': {'mainBkg': '#123456', 'nodeBkg': '#abcdef'}}}%%\n";
        XElement sourceSvg = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(mainOnly + body, options), new RasterOptions())).Root!;
        XElement[] sourceCircles = [.. sourceSvg.Descendants(Svg + "circle").Where(circle => (string?)circle.Attribute("fill") != "none")];
        Assert.Equal(2, sourceCircles.Length);
        Assert.All(sourceCircles, circle => Assert.Equal("#ffffff", (string?)circle.Attribute("fill")));
        int edge = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Kind == ScenePartKind.Edge);
        (Vector2 min, Vector2 max) = scene.PartBounds(edge);
        Assert.Equal(edge, scene.HitTest((min + max) / 2, 1));

        PixelLayoutOptions host = options with { Theme = DiagramTheme.Default with { EntityMarkerFill = 0x123456 } };
        Assert.Contains("fill=\"#123456\"", FlatSvg.EncodeToString(MermaidDiagram.Arrange(body, host), new RasterOptions()));
    }

    [Theory]
    [InlineData("default", "#ffffff", "#f1f1ff")]
    [InlineData("forest", "#ffffff", "#f4f9e9")]
    [InlineData("neutral", "#ffffff", "#f4f4f4")]
    [InlineData("dark", "#2c2d2d", "#060606")]
    [InlineData("mermaid13", null, null)]
    public void Entity_FillsClassicRowsInTurn(string name, string? odd, string? even) {
        // diagram-er theme/table.ts: the classic themes' rowBkg and rowAltBkg fill the attribute rows in turn; the redux
        // family's rows show the entity fill. An author's fill fills every row.
        const string body = "erDiagram\nA {\nint a\nint b\nint c\n}\nB {\nint d\n}\nA ||--|| B : r";
        DiagramTheme theme = name == "mermaid13" ? DiagramTheme.Default : ThemeVariables.Calculate(name)!;
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(body, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions());
        int Count(string fill) {
            return svg.Split($"<rect ").Count(rect => rect.Contains($"fill=\"{fill}\"", StringComparison.Ordinal));
        }

        if (odd is null) {
            Assert.Null(theme.EntityRows);
            return;
        }
        Assert.True(Count(odd) >= 3, svg);
        Assert.Equal(1, Count(even!));
        string own = FlatSvg.EncodeToString(MermaidDiagram.Arrange(body + "\nstyle A fill:#123456", new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions());
        Assert.Equal(0, own.Split("<rect ").Count(rect => rect.Contains($"fill=\"{even}\"", StringComparison.Ordinal)));
        // A redux theme named in the source keeps its rows plain under a classic host too.
        string redux = FlatSvg.EncodeToString(MermaidDiagram.Arrange("%%{init: {'theme': 'redux'}}%%\n" + body, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions());
        Assert.Equal(0, redux.Split("<rect ").Count(rect => rect.Contains($"fill=\"{even}\"", StringComparison.Ordinal)));
    }

    [Fact]
    public void Entity_Mermaid13PreservesNamedAndHostColors() {
        const string body = "erDiagram\nA ||--|| B : relates";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        string forest = FlatSvg.EncodeToString(MermaidDiagram.Arrange("%%{init: {'theme': 'forest'}}%%\n" + body, options), new RasterOptions());
        Assert.Contains("fill=\"#cde498\"", forest);
        Assert.DoesNotContain("fill=\"#fdf4ff\"", forest);
        PixelLayoutOptions custom = options with { DefaultTheme = DiagramTheme.Default with { NodeFill = 0xabcdef, NodeStroke = 0x123456 } };
        PixelGraph graph = Arrange(body, custom);
        Assert.All(graph.Boxes, box => Assert.Equal(0xabcdef, box.Fill));
        Assert.All(graph.Boxes, box => Assert.Equal(0x123456, box.Stroke));
    }

    [Theory]
    [MemberData(nameof(NamesAndDirections))]
    public void EverySample_KeepsTheGeometryInvariants(string name, string direction) {
        PixelGraph graph = Arrange(Turned(name, direction));
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null, keep: true);
        LayeredGraphTests.CheckBoxes(graph.Graph);
        // A mindmap joins its nodes with Mermaid 13's own curves, not with layered routes.
        if (name != "mindmap")
            LayeredGraphTests.CheckRoutes(graph.Graph);
        ReadOnlySpan<LayeredGraph.Item> items = graph.Graph.Items;
        foreach (GeometryLabel label in builder.Labels) {
            Assert.True(label.Left >= 0 && label.Left + label.Width <= size.X && label.Y - 8 >= 0 && label.Y + 8 <= size.Y, $"'{label.Value}' leaves the drawing");
            Assert.True(label.Width > 0);
        }
        for (int e = 0; e < graph.Drawn.Count; e++) {
            (Vector2[] route, Vector2[] curve) = graph.Drawn[e];
            LayeredGraph.Edge edge = graph.Graph.Edges[e];
            Assert.Equal(1, curve.Length % 3);
            Assert.True(OnBorder(graph.Boxes[edge.From].Outline, route[0]), $"edge {e} starts off its outline");
            Assert.True(OnBorder(graph.Boxes[edge.To].Outline, route[^1]), $"edge {e} ends off its outline");
            // Nothing is drawn inside a marker by the line: it starts where the marker ends. Mermaid 13's ER crow's feet sit on
            // the line, its requirement line stops at the circled plus (20 px) but runs to an arrow's tip, and its class line
            // stops at the back of the neo marker (diagram-class theme/table.ts).
            PixelGraph.Line line = graph.Lines[e];
            float Trim(EdgeMarker marker) {
                return name switch {
                    "entity" => 0,
                    "requirement" => marker == EdgeMarker.Diamond ? 20 : 0,
                    // The classic family's markers (no theme here): every one 17 long and 0.25 short of the outline.
                    "class" => marker is EdgeMarker.Triangle or EdgeMarker.Diamond or EdgeMarker.HollowDiamond ? 17.25f : PixelEdges.Length(marker),
                    _ => PixelEdges.Length(marker),
                };
            }

            if (line.Start > EdgeMarker.Arrow)
                Assert.Equal(Trim(line.Start), Vector2.Distance(curve[0], route[0]), 1);
            if (line.End > EdgeMarker.Arrow)
                Assert.Equal(Trim(line.End), Vector2.Distance(curve[^1], route[^1]), 1);
            for (int i = 1; i < curve.Length; i += 3) {
                for (int step = 0; step <= 12; step++) {
                    float t = step / 12f, u = 1 - t;
                    Vector2 point = (u * u * u * curve[i - 1]) + (3 * u * u * t * curve[i]) + (3 * u * t * t * curve[i + 1]) + (t * t * t * curve[i + 2]);
                    for (int b = 0; b < graph.Boxes.Count; b++) {
                        LayeredGraph.Item item = items[b];
                        if (!graph.Boxes[b].IsCluster && b != edge.From && b != edge.To)
                            Assert.False(point.X > item.Left + 0.5f && point.X < item.Right - 0.5f && point.Y > item.Top + 0.5f && point.Y < item.Bottom - 0.5f, $"edge {e} runs through box {b}");
                    }
                }
            }
        }
        foreach ((Vector2 center, Vector2 extent) in graph.EndLabels) {
            for (int b = 0; b < graph.Boxes.Count; b++) {
                LayeredGraph.Item item = items[b];
                if (!graph.Boxes[b].IsCluster)
                    Assert.False(MathF.Abs(center.X - item.X) * 2 < extent.X + item.Width - 2 && MathF.Abs(center.Y - item.Y) * 2 < extent.Y + item.Height - 2, $"a multiplicity covers box {b}");
            }
        }
    }

    private static bool OnBorder(ReadOnlySpan<Vector2> polygon, Vector2 point) {
        Vector2 previous = polygon[^1];
        foreach (Vector2 next in polygon) {
            Vector2 side = next - previous;
            float t = side.LengthSquared() == 0 ? 0 : Math.Clamp(Vector2.Dot(point - previous, side) / side.LengthSquared(), 0, 1);
            if (Vector2.Distance(point, previous + (side * t)) < 0.1f)
                return true;
            previous = next;
        }
        return false;
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void EverySample_RendersToEveryOutput(string name) {
        PixelScene? scene = MermaidDiagram.Arrange(s_samples[name], new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.NotNull(scene);
        Assert.Null(scene.Cells);
        var renderer = new ImageRenderer();
        var raster = new RasterOptions { Background = 0x1e1e1e };
        Assert.NotNull(XDocument.Parse(FlatSvg.EncodeToString(scene, raster)).Root);
        Assert.NotNull(XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root);
        foreach (ImageProtocol protocol in (ImageProtocol[])[ImageProtocol.Sixel, ImageProtocol.Kitty, ImageProtocol.ITerm2])
            Assert.StartsWith("\e", renderer.RenderTerminal(scene, new ImageOptions { Raster = raster, Protocol = protocol }), StringComparison.Ordinal);
        Assert.Equal((byte)'P', renderer.RenderPng(scene, new ImageOptions { Raster = raster })[1]);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void ReusedOutputs_AllocateNothing(string name) {
        PixelScene scene = MermaidDiagram.Arrange(s_samples[name], new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        var raster = new RgbaRaster();
        var bytes = new ByteBuffer(1 << 20);
        var options = new RasterOptions();
        Assert.Equal(0, Allocations.Measure(() => scene.Rasterize(raster)));
        Assert.Equal(0, Allocations.Measure(() => {
            bytes.Clear();
            SvgEncoder.Encode(bytes, scene, options);
        }));
    }

    [Fact]
    public void CellMode_IsUnchanged() {
        foreach (string source in s_samples.Values) {
            _ = MermaidDiagram.TryArrangeText(source, out TextScene? cells);
            _ = MermaidDiagram.TryArrange(source, out PixelScene? scene, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Mode = LayoutMode.Cells, CellColumns = 80 });
            Assert.Equal(cells?.ToText(), scene?.Cells?.ToText());
        }
    }

    [Fact]
    public void Entity_MarkersFollowTheCardinalities() {
        PixelGraph graph = Arrange(s_samples["entity"]);
        Assert.Equal([
            (EdgeMarker.ExactlyOne, EdgeMarker.ZeroOrMore), (EdgeMarker.ExactlyOne, EdgeMarker.OneOrMore),
            (EdgeMarker.OneOrMore, EdgeMarker.OneOrMore), (EdgeMarker.ZeroOrOne, EdgeMarker.ZeroOrOne),
        ], graph.Lines.Select(static line => (line.Start, line.End)));
        Assert.Equal([false, false, true, false], graph.Lines.Select(static line => line.Dotted));
    }

    [Fact]
    public void Entity_AttributesAreColumns() {
        PixelGraph.Box customer = Arrange(s_samples["entity"]).Boxes[0];
        // Mermaid 13's er table: type, name, keys and the comment without its quotes, each a column of its own.
        Assert.Equal([["string", "name", "PK", "full name"], ["int", "sector", "FK", ""]], Assert.Single(customer.Sections));
    }

    [Theory]
    [InlineData("A <|-- B", "Triangle", "None", false)]
    [InlineData("A --|> B", "None", "Triangle", false)]
    [InlineData("A <|.. B", "Triangle", "None", true)]
    [InlineData("A *-- B", "Diamond", "None", false)]
    [InlineData("A --* B", "None", "Diamond", false)]
    [InlineData("A o-- B", "HollowDiamond", "None", false)]
    [InlineData("A --> B", "None", "Arrow", false)]
    [InlineData("A <-- B", "Arrow", "None", false)]
    [InlineData("A ..> B", "None", "Arrow", true)]
    [InlineData("A -- B", "None", "None", false)]
    public void Class_RelationsKeepTheirWrittenOrderAndEnds(string relation, string start, string end, bool dotted) {
        PixelGraph graph = Arrange("classDiagram\n" + relation);
        PixelGraph.Line line = Assert.Single(graph.Lines);
        Assert.Equal((start, end, dotted), (line.Start.ToString(), line.End.ToString(), line.Dotted));
        Assert.Equal((0, 1), (graph.Graph.Edges[0].From, graph.Graph.Edges[0].To));
        Assert.True(graph.Graph.Items[0].Y < graph.Graph.Items[1].Y);
    }

    [Theory]
    [InlineData("A \"1\" --> \"*\" B : has")]
    [InlineData("A \"1\" <|-- \"*\" B : has")]
    public void Class_MultiplicitiesSitAtTheirOwnEnds(string relation) {
        PixelGraph graph = Arrange("classDiagram\n" + relation);
        PixelGraph.Line line = Assert.Single(graph.Lines);
        Assert.Equal(("1", "*"), (line.StartText, line.EndText));
        Assert.Equal("has", Assert.Single(line.Text!.Lines.ToArray()).Text);
        graph.Draw(new PixelSceneBuilder(), null, keep: true);
        Assert.True(graph.EndLabels[0].Center.Y < graph.EndLabels[1].Center.Y);
    }

    [Fact]
    public void Class_AttributesAndOperationsAreSeparate() {
        PixelGraph graph = Arrange("classDiagram\nclass A {\n+run()\n+int x\n}\nclass B {\n+go()\n}\nclass C");
        Assert.Equal(["+int x"], graph.Boxes[0].Sections[0].Select(static row => row[0]));
        Assert.Equal(["+run()"], graph.Boxes[0].Sections[1].Select(static row => row[0]));
        Assert.Empty(graph.Boxes[1].Sections[0]);
        // Mermaid 13 shows a class's empty compartments unless hideEmptyMembersBox is set.
        Assert.All(graph.Boxes[2].Sections, Assert.Empty);
        Assert.Equal(2, graph.Boxes[2].Sections.Count);
    }

    [Fact]
    public void State_Mermaid13UsesReferenceNodeAndTransitionGeometry() {
        const string source = "stateDiagram-v2\n[*] --> Idle\nIdle --> Running : start\nRunning --> [*]";
        PixelGraph graph = Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        foreach (int i in Enumerable.Range(0, graph.Boxes.Count).Where(i => graph.Boxes[i].Shape == ShapeKind.RoundedRectangle)) {
            // Mermaid's `state.minNodeWidth` (120) plus `statePad.x` (8) per side; the height is the text plus `statePad.y` (8) per side.
            Assert.Equal(120 + (2 * 8), graph.Graph.Items[i].Width, 2);
            Assert.Equal(graph.Boxes[i].Text.Size.Y + (2 * 8), graph.Graph.Items[i].Height, 2);
        }
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Contains(root.Descendants(Svg + "rect"), element => (string?)element.Attribute("rx") == "6" && (string?)element.Attribute("stroke") == "#1f2240");
        Assert.Contains(root.Descendants(Svg + "circle"), element => (string?)element.Attribute("r") == "2.5" && (string?)element.Attribute("fill") == "#6a6fdc");
        // Mermaid 13's shadow on the two states and the two pseudo-states (diagram-state render.ts drawState), as its filter.
        Assert.Equal(4, root.Descendants().Count(element => (string?)element.Attribute("filter") == "drop-shadow(4px 4px 0 rgb(0 0 0 / 0.06))"));
        Assert.DoesNotContain(root.Descendants(Svg + "polygon"), element => (string?)element.Attribute("fill") == "#000000" && element.Attribute("fill-opacity") is not null);
        // One state geometry in every theme: the classic family's boxes are as wide.
        PixelGraph classic = Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic });
        Assert.Equal(136, classic.Graph.Items[1].Width, 2);
    }

    [Fact]
    public void State_Mermaid13KeepsExplicitStylesAndLongLabels() {
        const string source = "stateDiagram-v2\nstate \"A very long state label with several words\" as Long\nstyle Long fill:#123456,stroke:#abcdef";
        PixelGraph graph = Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, WrapWidth = 1000 });
        Assert.Equal(0x123456, graph.Boxes[0].Fill);
        Assert.Equal(0xabcdef, graph.Boxes[0].Stroke);
        Assert.True(graph.Graph.Items[0].Width > 136);
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        int node = Assert.Single(Enumerable.Range(0, scene.Parts.Count), i => scene.Parts[i].Kind == ScenePartKind.Node);
        (Vector2 min, Vector2 max) = scene.PartBounds(node);
        Assert.Equal(node, scene.HitTest((min + max) / 2));
    }

    [Fact]
    public void State_NotesJoinTheirStates() {
        PixelGraph graph = Arrange(s_samples["state"]);
        Assert.Equal(2, graph.Boxes.Count(static box => box.IsNote));
        Assert.Equal(2, graph.Lines.Count(static line => line.Dotted));
    }

    [Theory]
    [InlineData("TB", true)]
    [InlineData("LR", false)]
    public void State_ForkBarsLieAcrossTheFlow(string direction, bool wide) {
        LayeredGraph.Item fork = Arrange(Turned("state-regions", direction)).Graph.Items[0];
        Assert.Equal(wide, fork.Width > fork.Height);
        // Mermaid 13's bar is 70 by 10 px (diagram-state layout/metrics.ts `bar`).
        Assert.Equal(wide ? (70, 10) : (10, 70), (fork.Width, fork.Height));
    }

    [Fact]
    public void Styles_ReachTheDrawing() {
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange("classDiagram\nclass A:::hot\nclassDef hot fill:#8a3b12,stroke:#ffb454,color:#ffeedd", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), new RasterOptions());
        foreach (string color in (string[])["#8a3b12", "#ffb454", "#ffeedd"])
            Assert.Contains(color, svg, StringComparison.Ordinal);
    }

    [Fact]
    public void Caption_And_Limits() {
        PixelScene scene = MermaidDiagram.Arrange("---\ntitle: Orders\n---\nerDiagram\nA ||--|| B : x", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.Contains(XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(Svg + "text"), static text => text.Value == "Orders");
        Assert.False(MermaidDiagram.TryArrange("erDiagram\nA ||--|| B : x", out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, MaxNodes = 1 }));
    }

    [Fact]
    public void EveryFixtureTheCellsDraw_IsDrawnInPixels() {
        int count = 0;
        foreach (string block in ImagingSamples.FixtureBlocks()) {
            if (!Array.Exists(["stateDiagram", "classDiagram", "erDiagram", "requirementDiagram", "mindmap"], type => block.StartsWith(type, StringComparison.Ordinal)) || !MermaidDiagram.TryArrangeText(block, out _))
                continue;
            Assert.Null(MermaidDiagram.Arrange(block, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Cells);
            count++;
        }
        Assert.True(count >= 5, $"{count}");
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void TightSpacing_StaysFinite(string name) {
        PixelGraph graph = Arrange(s_samples[name], new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, NodeSpacing = 4, RankSpacing = 4 });
        graph.Draw(new PixelSceneBuilder(), null, keep: true);
        foreach ((Vector2[] route, Vector2[] curve) in graph.Drawn)
            Assert.All(route.Concat(curve), static point => Assert.True(float.IsFinite(point.X + point.Y)));
        Assert.All(graph.EndLabels, static label => Assert.True(float.IsFinite(label.Center.X + label.Center.Y)));
    }

    [Fact]
    public void Width_TightensAndTurnsWideClassGraphs() {
        const string source = "classDiagram\ndirection LR\nA --> B\nB --> C\nC --> D\nD --> E\nE --> F";
        PixelGraph baseline = Arrange(source);
        PixelGraph wide = Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = 1200 });
        Assert.Equal(baseline.Graph.Width, wide.Graph.Width);
        Assert.Equal(baseline.Graph.Items.ToArray().Select(static item => item.Center), wide.Graph.Items.ToArray().Select(static item => item.Center));

        PixelGraph narrow = Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = 300 });
        Vector2 start = narrow.Graph.Items[0].Center, end = narrow.Graph.Items[^1].Center;
        Assert.True(MathF.Abs(end.Y - start.Y) > MathF.Abs(end.X - start.X));
        Assert.True(narrow.Graph.Width < baseline.Graph.Width);
        LayeredGraphTests.CheckBoxes(narrow.Graph);
        LayeredGraphTests.CheckRoutes(narrow.Graph);
    }

    [Fact]
    public void Width_KeepsC4RowsAndMeaning() {
        const string source = "C4Context\nPerson(user, \"User\")\nSystem(api, \"API\")\nRel(user, api, \"Uses\")";
        PixelScene baseline = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        PixelScene withBudget = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = 100 });
        Assert.Equal(baseline.GetSize().Width, withBudget.GetSize().Width);
        Assert.Equal(baseline.Parts, withBudget.Parts);
    }

    [Fact]
    public void Requirement_IsOneCompartmentUnderKindAndName() {
        PixelGraph graph = Arrange(s_samples["requirement"]);
        Assert.Equal(["<<Requirement>>", "login"], graph.Boxes[0].Text.Lines.ToArray().Select(static line => line.Text));
        Assert.Equal(4, Assert.Single(graph.Boxes[0].Sections).Count);
        Assert.Equal(["ID: 1", "Text: Users sign in (always)", "Risk: High", "Verification: Test"],
            graph.Boxes[0].Sections[0].Select(static row => row[0]));
        Assert.Contains(graph.Lines, line => line.Text!.Lines[0].Text == "<<satisfies>>");
        Assert.Equal([(false, true), (true, false), (false, true)], graph.Lines.Select(static line => (line.Start == EdgeMarker.Diamond, line.End == EdgeMarker.Arrow)));
    }

    /// <summary>
    /// A box is outlined, and a line drawn, in the theme's <c>strokeWidth</c>: 1 px in the classic family, 2 px in the others, or the
    /// author's (13.0.0 render of each source). Classic requirement keeps its own 1.3 px boxes and 1 px lines.
    /// </summary>
    [Theory]
    [InlineData("flowchart LR\nA[a] --> B[b]", 1, 2, 3)]
    [InlineData("classDiagram\nA --> B", 1, 2, 3)]
    [InlineData("stateDiagram-v2\nA --> B", 1, 2, 3)]
    [InlineData("erDiagram\nA ||--|| B : x", 1, 2, 3)]
    [InlineData("block-beta\na b\na --> b", 1, 2, 3)]
    [InlineData("usecase-beta\nactor A\nBrowse\nA --> Browse", 1, 2, 3)]
    [InlineData("requirementDiagram\nrequirement a {\nid: 1\n}\nelement b {\ntype: t\n}\nb - satisfies -> a", 1.3f, 2, 1.3f)]
    [InlineData("sequenceDiagram\nparticipant A", 1, 2, 3)]
    public void StrokeWidth_IsTheThemesInPixels(string source, float classic, float modern, float authored) {
        string Widths(string config) {
            XElement root = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange($"---\nconfig:\n{config}---\n{source}", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions())).Root!;
            return " " + string.Join(' ', root.Descendants().Select(static element => (string?)element.Attribute("stroke-width")).Distinct()) + " ";
        }
        Assert.Contains(FormattableString.Invariant($" {classic} "), Widths("  theme: classic\n"), StringComparison.Ordinal);
        Assert.Contains(FormattableString.Invariant($" {modern} "), Widths("  theme: redux\n"), StringComparison.Ordinal);
        string own = Widths("  theme: classic\n  themeVariables:\n    strokeWidth: 3\n");
        Assert.Contains(FormattableString.Invariant($" {authored} "), own, StringComparison.Ordinal);
        Assert.Contains(" 3 ", Widths("  theme: redux\n  themeVariables:\n    strokeWidth: 3\n"), StringComparison.Ordinal);
        Assert.Equal(authored == 3, own.Contains(" 3 ", StringComparison.Ordinal));
    }

    [Fact]
    public void Requirement_TakesItsFamilysBorderAndChevron() {
        // diagram-requirement theme/table.ts: classic boxes outlined at 1.3 and a 20 × 20 chevron at 1; the redux family's
        // chevron at 0.8 (16 × 16) with its stroke scaled too.
        const string source = "requirementDiagram\nrequirement a {\nid: 1\n}\nelement b {\ntype: t\n}\nb - satisfies -> a";
        XElement Draw(DiagramTheme theme) {
            return XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions())).Root!;
        }

        float Number(XElement element, string name) {
            return float.Parse((string)element.Attribute(name)!, System.Globalization.CultureInfo.InvariantCulture);
        }

        foreach ((DiagramTheme theme, float scale) in new[] { (DiagramTheme.Classic, 1f), (DiagramTheme.Forest, 1f), (DiagramTheme.Default, 0.8f) }) {
            XElement root = Draw(theme);
            XElement chevron = Assert.Single(root.Descendants(Svg + "polyline"));
            Vector2[] points = [.. ((string)chevron.Attribute("points")!).Split(' ').Select(static pair => pair.Split(',')).Select(xy => new Vector2(float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture)))];
            Assert.Equal(20 * scale, MathF.Abs(points[0].X - points[2].X), 1);
            Assert.Equal(20 * scale, MathF.Abs(points[0].Y - points[1].Y), 1);
            if (theme != DiagramTheme.Default)
                Assert.All(root.Descendants(Svg + "rect").Where(rect => rect.Attribute("rx") is null && (string?)rect.Attribute("fill") == "none"), rect => Assert.Equal(1.3f, Number(rect, "stroke-width"), 2));
        }
    }

    [Theory]
    [InlineData("flowchart TD\nA{Is it?} --> B")]
    [InlineData("stateDiagram-v2\nstate c <<choice>>\n[*] --> c\nc --> A")]
    public void Diamond_TipsAreRoundedOnlyInTheIndigoFamily(string source) {
        // diamondRadius 4 and stateChoiceRadius 2 in Mermaid 13's default and dark (specs/default.ts, diagram-state
        // theme/table.ts), each tip a curve drawn in four pieces (shared/src/shapes/kit.ts roundedPolygon); 0 elsewhere.
        int[] Corners(DiagramTheme theme) {
            return [.. XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions())).Root!
            .Descendants(Svg + "polygon").Select(polygon => ((string)polygon.Attribute("points")!).Split(' ').Length)];
        }

        Assert.Contains(20, Corners(DiagramTheme.Default));
        Assert.Contains(4, Corners(DiagramTheme.Classic));
        Assert.DoesNotContain(20, Corners(DiagramTheme.Classic));
        // A redux or neo theme under the Mermaid 13 host keeps them sharp.
        foreach (string name in new[] { "redux", "redux-dark", "neo" }) {
            int[] Named(DiagramTheme theme) {
                return [.. XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(
                "%%{init: {\"theme\": \"" + name + "\"}}%%\n" + source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions())).Root!
                .Descendants(Svg + "polygon").Select(polygon => ((string)polygon.Attribute("points")!).Split(' ').Length)];
            }

            Assert.DoesNotContain(20, Named(DiagramTheme.Default));
        }
    }

    [Theory]
    [InlineData("agentflow TB\n  a[\"a\"]@{ shape: tool }")]
    [InlineData("flowchart TD\n  a[[a]]")]
    public void Subroutine_TakesTheLeastNodeWidthInEveryTheme(string source) {
        // diagram-agentflow prepare.ts measureNode and diagram-flowchart prepare.ts: every labelled shape but the circles is
        // at least minNodeWidth (120) wide around its label, plus the subroutine padding and its two 8 px frames.
        foreach (DiagramTheme theme in new[] { DiagramTheme.Classic, DiagramTheme.Forest, DiagramTheme.Default }) {
            XElement root = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions())).Root!;
            float widest = root.Descendants(Svg + "rect").Where(rect => rect.Attribute("stroke") is not null && !((string)rect.Attribute("width")!).EndsWith('%'))
                .Max(rect => float.Parse((string)rect.Attribute("width")!, System.Globalization.CultureInfo.InvariantCulture));
            Assert.InRange(widest, 136, 200);
        }
    }

    [Fact]
    public void Requirement_TitleIsTheCaption() {
        PixelScene scene = MermaidDiagram.Arrange("---\ntitle: Sign in\n---\nrequirementDiagram\nrequirement a {\nid: 1\n}", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.Contains(">Sign in</text>", FlatSvg.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
    }

    [Fact]
    public void Mindmap_UnresolvedIconsAreReportedAndShownAsWritten() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("mindmap\n  root\n    Book\n    ::icon( fa fa-book )\n    Circle((C))\n    ::icon(fa fa-skull)\n    Plain");
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Contains(document.Diagnostics.ToArray(), static diagnostic => diagnostic is { Code: DiagnosticCode.NotRendered, Severity: DiagnosticSeverity.Info });
        string? caption = null;
        PixelGraph graph = MindmapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, ref caption)!;
        PixelGraph.Box book = graph.Boxes[1], circle = graph.Boxes[2], plain = graph.Boxes[3];
        Assert.Equal("Book", book.Text.Lines[0].Text);
        // Mermaid 13 (diagram-mindmap render/assets.ts drawIcon) writes the trimmed reference in a 50 px slot left of the label,
        // fitted to the 40 px glyph square, and the frame is at least 60 px tall.
        Assert.Equal("fa fa-book", book.IconText!.Lines[0].Text);
        Assert.True(book.IconText.Size.X <= 40.01f && book.IconText.Font.Size < 16);
        Assert.Null(plain.IconText);
        LayeredGraph.Item bookItem = graph.Graph.Items[1], plainItem = graph.Graph.Items[3];
        Assert.True(bookItem.Height >= 60 && bookItem.Width >= plainItem.Width + 50 - 1);
        // A circle's slot is above its label.
        LayeredGraph.Item circleItem = graph.Graph.Items[2];
        Assert.Equal("fa fa-skull", circle.IconText!.Lines[0].Text);
        Assert.True(circleItem.Height >= circleItem.Width - 1 && circleItem.Height > 60);
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), new RasterOptions());
        Assert.Contains(">fa fa-book</text>", svg, StringComparison.Ordinal);
        Assert.Contains(">fa fa-skull</text>", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void Mindmap_AResolvedIconIsNotShownAsWritten() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("mindmap\n  root\n    Star\n    ::icon(fa fa-nothing)\n    ::icon(fa fa-star)");
        string? caption = null;
        PixelGraph.Box star = MindmapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, ref caption)!.Boxes[1];
        Assert.Equal("*", star.IconGlyph);
        Assert.Null(star.IconText);
    }
}
