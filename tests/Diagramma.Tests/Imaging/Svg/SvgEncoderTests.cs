using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Imaging.Svg;

[Collection(SerialImaging.Name)]
public sealed class SvgEncoderTests {
    private static readonly RasterOptions Options = new() { CellWidth = 8, CellHeight = 16 };
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    private static TextScene Build(SceneStroke[]? strokes = null, SceneShape[]? shapes = null, SceneLabel[]? labels = null, Arrow[]? arrows = null,
        Sector[]? sectors = null, int width = 20, int height = 10) =>
        new(width, height, string.Empty, string.Empty, strokes ?? [], shapes ?? [], labels ?? [], arrows ?? [], [], sectors ?? [],
            default, Array.Empty<Area>(), Array.Empty<ScenePath>());

    private static XDocument Parse(string svg) {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        using var reader = XmlReader.Create(new StringReader(svg), settings);
        return XDocument.Load(reader);
    }

    private static float Number(XElement element, string name) =>
        float.Parse((string?)element.Attribute(name) ?? throw new InvalidOperationException($"{element.Name.LocalName} has no {name}"), CultureInfo.InvariantCulture);

    private static Vector2[] Points(XElement element) =>
        [.. ((string)element.Attribute("points")!).Split(' ').Select(pair => {
            string[] xy = pair.Split(',');
            return new Vector2(float.Parse(xy[0], CultureInfo.InvariantCulture), float.Parse(xy[1], CultureInfo.InvariantCulture));
        })];

    private static void Near(float expected, float actual) => Assert.True(MathF.Abs(expected - actual) <= 0.006f, $"expected {expected}, got {actual}");

    public static TheoryData<RasterLabels> LabelModes() => [RasterLabels.Reserve, RasterLabels.Overlay, RasterLabels.Bake];

    [Fact]
    public void CellScene_EncodesAccessibilityMetadata() {
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText("flowchart TD\naccTitle: A & B\naccDescr: Context <detail>\nA --> B"));
        XElement root = Parse(SvgEncoder.EncodeToString(scene, Options)).Root!;
        Assert.Equal("img", (string?)root.Attribute("role"));
        Assert.Equal("A & B", (string?)root.Element(Svg + "title"));
        Assert.Equal("Context <detail>", (string?)root.Element(Svg + "desc"));
    }

    [Theory]
    [MemberData(nameof(LabelModes))]
    public void EveryFixture_IsWellFormedSvg(RasterLabels labels) {
        IEnumerable<string> sources = ImagingSamples.FixtureBlocks().Append(ImagingSamples.LargeFlowchart());
        int count = 0;
        foreach (string source in sources) {
            if (!MermaidDiagram.TryArrangeText(source, out TextScene? scene))
                continue;
            foreach (RasterOptions options in (RasterOptions[])[Options with { Labels = labels }, Options with { Labels = labels, Background = 0x1e1e1e, Scale = 2 }]) {
                XElement root = Parse(SvgEncoder.EncodeToString(scene, options)).Root!;
                int width = scene.Width * options.CellWidth * (int)options.Scale, height = scene.Height * options.CellHeight * (int)options.Scale;
                Assert.Equal(Svg + "svg", root.Name);
                Assert.Equal(width.ToString(CultureInfo.InvariantCulture), (string?)root.Attribute("width"));
                Assert.Equal(height.ToString(CultureInfo.InvariantCulture), (string?)root.Attribute("height"));
                Assert.Equal($"0 0 {width} {height}", (string?)root.Attribute("viewBox"));
                Assert.Equal(scene.Labels.Length, root.Descendants(Svg + "text").Count() + scene.Labels.ToArray().Count(label => label.Text.Length == 0));
                XElement? background = root.Elements(Svg + "rect").FirstOrDefault();
                if (options.Background is not null)
                    Assert.Equal("#1e1e1e", (string?)background?.Attribute("fill"));
            }
            count++;
        }
        Assert.True(count >= 20, $"only {count} fixtures rendered");
    }

    [Fact]
    public void Geometry_MatchesTheCommandsTheRasterizerReceives() {
        TextScene scene = Build(
            strokes: [new SceneStroke(2, 1, 12, 1, false), new SceneStroke(2, 6, 12, 8, true)],
            shapes: [new SceneShape(14, 2, 5, 3, ShapeKind.RoundedRectangle, "a"), new SceneShape(3, 3, 7, 3, ShapeKind.Circle, "b"), new SceneShape(14, 6, 5, 3, ShapeKind.Decision, "c")],
            arrows: [new Arrow(12, 1, '▶')],
            sectors: [new Sector(0, 0, 9, 5, 0.25, 1.5, TextColor.FromRgb(0x336699), "s", 1)]);
        var recorder = new Recorder();
        scene.Draw(Options, ref recorder);
        XElement root = Parse(FlatSvg.EncodeToString(scene, Options)).Root!;

        // Lines in order: the two strokes, then the arrow's shaft.
        XElement[] lines = [.. root.Descendants(Svg + "line")];
        Assert.Equal(recorder.Lines.Count, lines.Length);
        for (int i = 0; i < lines.Length; i++) {
            (Vector2 lineStart, Vector2 finish, GeometryStroke stroke) = recorder.Lines[i];
            Near(lineStart.X, Number(lines[i], "x1"));
            Near(lineStart.Y, Number(lines[i], "y1"));
            Near(finish.X, Number(lines[i], "x2"));
            Near(finish.Y, Number(lines[i], "y2"));
            Near(stroke.Width, Number(lines[i], "stroke-width"));
        }

        // Filled polygons: the diamond fill is absent (no fill), so the only one is the arrowhead.
        XElement head = root.Descendants(Svg + "polygon").Single(element => (string?)element.Attribute("fill") != "none");
        Vector2[] expected = recorder.Polygons.Single();
        Vector2[] actual = Points(head);
        Assert.Equal(expected.Length, actual.Length);
        for (int i = 0; i < expected.Length; i++) {
            Near(expected[i].X, actual[i].X);
            Near(expected[i].Y, actual[i].Y);
        }

        // The rounded rectangle and the circle outline.
        (float left, float top, float right, float bottom, float radius) = recorder.RoundedRectangles.Single();
        XElement rect = root.Descendants(Svg + "rect").Single(element => element.Attribute("rx") is not null);
        Near(left, Number(rect, "x"));
        Near(top, Number(rect, "y"));
        Near(right - left, Number(rect, "width"));
        Near(bottom - top, Number(rect, "height"));
        Near(radius, Number(rect, "rx"));
        (Vector2 center, Vector2 radii) = recorder.Ellipses.Single();
        XElement ellipse = root.Descendants(Svg + "ellipse").Single();
        Near(center.X, Number(ellipse, "cx"));
        Near(center.Y, Number(ellipse, "cy"));
        Near(radii.X, Number(ellipse, "rx"));
        Near(radii.Y, Number(ellipse, "ry"));

        // The sector: its path starts at the center and its arc ends where the sweep does.
        string path = (string)root.Descendants(Svg + "path").Single().Attribute("d")!;
        (Vector2 sectorCenter, Vector2 sectorRadii, double start, double sweep) = recorder.Sectors.Single();
        string[] parts = path.Split(' ');
        Assert.Equal($"M{F(sectorCenter.X)},{F(sectorCenter.Y)}", parts[0]);
        Assert.Equal($"L{F(sectorCenter.X + (float)(sectorRadii.X * Math.Cos(start)))},{F(sectorCenter.Y + (float)(sectorRadii.Y * Math.Sin(start)))}", parts[1]);
        Assert.Equal($"{F(sectorCenter.X + (float)(sectorRadii.X * Math.Cos(start + sweep)))},{F(sectorCenter.Y + (float)(sectorRadii.Y * Math.Sin(start + sweep)))}", parts[6]);
        Assert.Equal("#336699", (string?)root.Descendants(Svg + "path").Single().Attribute("fill"));
    }

    private static string F(float value) {
        string text = value.ToString("F2", CultureInfo.InvariantCulture).TrimEnd('0').TrimEnd('.');
        return text is "-0" or "" ? "0" : text;
    }

    [Fact]
    public void Labels_AreEscaped() {
        const string text = "a<b & \"c\" 'd' >e";
        TextScene scene = Build(labels: [new SceneLabel(1, 1, text)]);
        string svg = SvgEncoder.EncodeToString(scene, Options with { Labels = RasterLabels.Overlay });
        Assert.Contains(">a&lt;b &amp; &quot;c&quot; &apos;d&apos; &gt;e</text>", svg, StringComparison.Ordinal);
        Assert.Equal(text, Parse(svg).Root!.Descendants(Svg + "text").Single().Value);
    }

    [Fact]
    public void Labels_ForbiddenCharactersAndSurrogatesStayWellFormed() {
        TextScene scene = Build(labels: [new SceneLabel(1, 1, "x\u0001y\ud800z 😀 中")]);
        string svg = SvgEncoder.EncodeToString(scene, Options);
        Assert.Equal("x�y�z 😀 中", Parse(svg).Root!.Descendants(Svg + "text").Single().Value);
    }

    [Fact]
    public void Labels_PositionStyleAndFont() {
        var style = new SceneStyle { Color = TextColor.FromRgb(0xff8800), Fill = TextColor.FromRgb(0x202020), Decoration = LabelDecoration.Bold | LabelDecoration.Italic | LabelDecoration.Underline };
        TextScene scene = Build(labels: [new SceneLabel(3, 2, "AB", style), new SceneLabel(5, 4, "plain")]);
        XElement root = Parse(FlatSvg.EncodeToString(scene, Options with { Labels = RasterLabels.Overlay }, new SvgOptions { FontFamily = "Fira Code, \"Mono\"" })).Root!;
        XElement group = root.Elements(Svg + "g").Last();
        Assert.Equal("Fira Code, \"Mono\"", (string?)group.Elements(Svg + "text").First().Attribute("font-family"));
        XElement[] texts = [.. group.Elements(Svg + "text")];
        Near(3 * 8, Number(texts[0], "x"));
        Near((2 * 16) + 8, Number(texts[0], "y"));
        Near(2 * 8, Number(texts[0], "textLength"));
        Assert.Equal("#ff8800", (string?)texts[0].Attribute("fill"));
        Assert.Equal("bold", (string?)texts[0].Attribute("font-weight"));
        Assert.Equal("italic", (string?)texts[0].Attribute("font-style"));
        Assert.Equal("underline", (string?)texts[0].Attribute("text-decoration"));
        XElement behind = texts[0].ElementsBeforeSelf().Last();
        Assert.Equal("rect", behind.Name.LocalName);
        Assert.Equal("#202020", (string?)behind.Attribute("fill"));
        Near(3 * 8, Number(behind, "x"));
        Near(2 * 16, Number(behind, "y"));
        Near(2 * 8, Number(behind, "width"));
        Near(16, Number(behind, "height"));
        // Unstyled labels take the foreground and no weight.
        Assert.Equal("#d4d4d4", (string?)texts[1].Attribute("fill"));
        Assert.Null(texts[1].Attribute("font-weight"));
        Assert.Contains("ui-monospace", SvgEncoder.EncodeToString(scene, Options), StringComparison.Ordinal);
    }

    [Fact]
    public void Reserve_ClearsLabelCells() {
        TextScene scene = Build(strokes: [new SceneStroke(1, 2, 18, 2, false)], labels: [new SceneLabel(3, 2, "AB")]);
        // Opaque background: a background rectangle over the geometry, under the text.
        XElement opaque = Parse(SvgEncoder.EncodeToString(scene, Options with { Background = 0x101010 })).Root!;
        XElement clear = opaque.Descendants(Svg + "rect").Single(element => element.Attribute("x") is not null);
        Assert.Equal("#101010", (string?)clear.Attribute("fill"));
        Near(24, Number(clear, "x"));
        Near(16, Number(clear, "width"));
        Assert.Empty(opaque.Descendants(Svg + "mask"));
        // Transparent background: the geometry group is masked and the mask has a hole at the label.
        XElement transparent = Parse(SvgEncoder.EncodeToString(scene, Options)).Root!;
        XElement mask = transparent.Element(Svg + "mask")!;
        Assert.Equal("url(#" + (string?)mask.Attribute("id") + ")", (string?)transparent.Element(Svg + "g")!.Attribute("mask"));
        XElement hole = mask.Elements(Svg + "rect").Last();
        Assert.Equal("#000", (string?)hole.Attribute("fill"));
        Near(32, Number(hole, "y"));
        Assert.Single(transparent.Descendants(Svg + "text"));
        // Overlay and Bake keep the geometry and still write the text.
        foreach (RasterLabels mode in (RasterLabels[])[RasterLabels.Overlay, RasterLabels.Bake]) {
            XElement root = Parse(SvgEncoder.EncodeToString(scene, Options with { Labels = mode })).Root!;
            Assert.Empty(root.Descendants(Svg + "mask"));
            Assert.Empty(root.Descendants(Svg + "rect"));
            Assert.Single(root.Descendants(Svg + "text"));
        }
    }

    [Fact]
    public void Strokes_DashesWidthsAndColors() {
        var shape = new SceneShape(2, 2, 6, 3, ShapeKind.Rectangle, "a") { Style = new SceneStyle { Stroke = TextColor.FromRgb(0x00ff00), Fill = TextColor.FromRgb(0x0000ff), StrokeWidth = 2 } };
        TextScene scene = Build(strokes: [new SceneStroke(10, 1, 18, 1, true)], shapes: [shape]);
        XElement root = Parse(FlatSvg.EncodeToString(scene, Options with { LineWidth = 1.25f, Scale = 2 })).Root!;
        XElement line = root.Descendants(Svg + "line").Single();
        // Width 2.5 px: dash 7.5 and gap 6.25, less and plus the width for the round caps.
        Assert.Equal("2.5", (string?)line.Attribute("stroke-width"));
        Assert.Equal("5 8.75", (string?)line.Attribute("stroke-dasharray"));
        Assert.Equal("#d4d4d4", (string?)line.Attribute("stroke"));
        XElement[] rects = [.. root.Descendants(Svg + "rect")];
        Assert.Equal("#0000ff", (string?)rects[0].Attribute("fill"));
        Assert.Equal("none", (string?)rects[1].Attribute("fill"));
        Assert.Equal("#00ff00", (string?)rects[1].Attribute("stroke"));
        Assert.Equal("5", (string?)rects[1].Attribute("stroke-width"));
        Assert.Null(rects[1].Attribute("stroke-dasharray"));
    }

    /// <summary>Every id an SVG defines, the root's too, and every id it refers to.</summary>
    private static (string[] Ids, string[] References) Ids(string svg) {
        XElement[] elements = [.. Parse(svg).Descendants()];
        return ([.. elements.Select(element => (string?)element.Attribute("id")).OfType<string>()],
            [.. elements.SelectMany(element => element.Attributes()).Select(attribute => attribute.Value)
                .Where(value => value.StartsWith("url(#", StringComparison.Ordinal)).Select(value => value[5..^1])]);
    }

    [Fact]
    public void LayoutIdPrefix_NamesTheSvgOfEveryCall() {
        const string source = "flowchart LR\nA --> B";
        var layout = new PixelLayoutOptions { IdPrefix = "cart" };
        var written = new System.Buffers.ArrayBufferWriter<byte>();
        MermaidDiagram.WriteSvg(source, written, layout: layout);
        FlowchartBuilder chart = MermaidDiagram.Flowchart().Node("A");
        foreach (string svg in (string[])[MermaidDiagram.ToSvg(source, layout: layout), System.Text.Encoding.UTF8.GetString(written.WrittenSpan), chart.ToSvg(layout: layout),
            MermaidDiagram.ToSvg(source, layout: layout with { Mode = LayoutMode.Cells }), MermaidDiagram.ToSvg(source, layout: layout with { Security = SecurityProfile.Strict })]) {
            Assert.Equal("cart", (string?)Parse(svg).Root!.Attribute("id"));
        }
        // The writer's own name wins.
        Assert.Equal("own", (string?)Parse(new ImageRenderer().RenderSvg(MermaidDiagram.Arrange(source, layout), new ImageOptions { Svg = new() { IdPrefix = "own" } })).Root!.Attribute("id"));
    }

    [Fact]
    public void WithoutAPrefix_DrawingsShareAnIdOnlyForTheSame() {
        TextScene Cells(int x, string text) {
            return Build(strokes: [new SceneStroke(1, 2, 18, 2, false)], labels: [new SceneLabel(x, 2, text)]);
        }

        string first = SvgEncoder.EncodeToString(Cells(3, "AB"), Options), moved = SvgEncoder.EncodeToString(Cells(5, "AB"), Options), longer = SvgEncoder.EncodeToString(Cells(3, "ABC"), Options);
        Assert.NotEmpty(Ids(first).References);
        Assert.Empty(Ids(first).Ids.Intersect(Ids(moved).Ids));
        Assert.Empty(Ids(first).Ids.Intersect(Ids(longer).Ids));
        Assert.Equal(first, SvgEncoder.EncodeToString(Cells(3, "AB"), Options));
        // A box in the colour of a page that is not known is erased through a mask too.
        string Boxes(string label) {
            return MermaidDiagram.ToSvg($"sequenceDiagram\nA->>B: {label}");
        }

        Assert.Empty(Ids(Boxes("x")).Ids.Intersect(Ids(Boxes("much longer than that")).Ids));
    }

    [Fact]
    public void Root_KeepsItsSizeWithoutTheStyle_AndIsAnImage() {
        XElement root = Parse(MermaidDiagram.ToSvg("%%{init: {'flowchart': {'useMaxWidth': true}}}%%\nflowchart LR\nA --> B")).Root!;
        string[] box = ((string)root.Attribute("viewBox")!).Split(' ');
        Assert.Equal((box[2], box[3], "img"), ((string)root.Attribute("width")!, (string)root.Attribute("height")!, (string)root.Attribute("role")!));
        Assert.Equal($"max-width:{box[2]}px;width:100%;height:auto", (string?)root.Attribute("style"));
    }

    [Fact]
    public void IdPrefix_KeepsTwoInlinedDrawingsApart() {
        // A masked label and a gradient: the cell scene's mask and the sankey's gradient are every kind of id the writer has.
        TextScene cells = Build(strokes: [new SceneStroke(1, 2, 18, 2, false)], labels: [new SceneLabel(3, 2, "AB")]);
        PixelScene sankey = MermaidDiagram.Arrange("%%{init: {'sankey': {'nodeColors': {'A': '#112233', 'B': '#abcdef'}}}}%%\nsankey-beta\nA,B,4");
        foreach (Func<SvgOptions, string> encode in (Func<SvgOptions, string>[])[
            svg => SvgEncoder.EncodeToString(cells, Options, svg), svg => SvgEncoder.EncodeToString(sankey, new RasterOptions(), svg)]) {
            string plain = encode(new SvgOptions());
            (string[] ids, string[] references) = Ids(plain);
            Assert.NotEmpty(references);
            // Without a prefix there is no root id, and the others are as before.
            Assert.Null(Parse(plain).Root!.Attribute("id"));
            Assert.All(ids, id => Assert.StartsWith("diagramma-", id, StringComparison.Ordinal));
            Assert.Equal(plain, encode(new SvgOptions { IdPrefix = "" }));
            (string[] first, string[] firstReferences) = Ids(encode(new SvgOptions { IdPrefix = "first" }));
            (string[] second, string[] secondReferences) = Ids(encode(new SvgOptions { IdPrefix = "second" }));
            Assert.Equal("first", first[0]);
            Assert.Empty(first.Intersect(second));
            Assert.Empty(first.Intersect(ids));
            Assert.All(firstReferences, reference => Assert.Contains(reference, first));
            Assert.All(secondReferences, reference => Assert.Contains(reference, second));
            Assert.All(first[1..], id => Assert.StartsWith("first-", id, StringComparison.Ordinal));
            // An id that is no scope (React's :r1:) stays the root id and prefixes the others by its hash, as Mermaid's does.
            string react = encode(new SvgOptions { IdPrefix = ":r1:" });
            (string[] hashed, string[] hashedReferences) = Ids(react);
            Assert.Equal(":r1:", hashed[0]);
            Assert.All(hashed[1..], id => Assert.StartsWith("p-", id, StringComparison.Ordinal));
            Assert.All(hashedReferences, reference => Assert.Contains(reference, hashed));
        }
        // Mermaid's styleScope: a letter or _, then up to 63 word characters or -; hash36 is FNV-1a in base 36.
        Assert.True(SvgWriter.IsScope("_a-1") && SvgWriter.IsScope(new string('a', 64)));
        Assert.False(SvgWriter.IsScope("1a") || SvgWriter.IsScope("a b") || SvgWriter.IsScope(new string('a', 65)) || SvgWriter.IsScope("é"));
        Assert.Equal(0x811c9dc5u, SvgWriter.Fnv1a(""));
        Assert.Equal(0xe40c292cu, SvgWriter.Fnv1a("a"));
    }

    [Fact]
    public void DataAst_NamesWhatIsDrawnAsMermaid13Does() {
        const string Source = "flowchart LR\nsubgraph one\nA\nend\nA --> B\nA --> B\nB --> C\nclick C href \"https://example.com\"";
        PixelScene scene = MermaidDiagram.Arrange(Source, new PixelLayoutOptions { DataAst = true });
        string plain = SvgEncoder.EncodeToString(MermaidDiagram.Arrange(Source), new RasterOptions());
        Assert.DoesNotContain("data-ast", plain, StringComparison.Ordinal);
        foreach (SvgOptions options in (SvgOptions[])[new(), new() { Links = LinkPolicy.None }]) {
            XElement root = Parse(SvgEncoder.EncodeToString(scene, new RasterOptions(), options)).Root!;
            string[] ids = [.. root.Descendants().Select(element => (string?)element.Attribute("data-ast")).OfType<string>().Distinct()];
            Assert.Equal(["e:A>B", "e:A>B#2", "e:B>C", "n:A", "n:B", "n:C", "s:one"], ids.Order(StringComparer.Ordinal));
            Assert.Equal(options.Links != LinkPolicy.None, root.Descendants(Svg + "a").Any());
        }
    }

    /// <summary>What Mermaid 13 names that is no part of its own in a scene, by the start of the fixture's name.</summary>
    private static readonly (string Type, string Ids)[] s_unnamed = [
        ("", "^(title|st:[0-9]+)$"), ("class", "^m:"), ("entity", "^a:"), ("gantt", "^s:"), ("journey", "^a:"), ("quadrant", "^ax:"), ("xychart", "^[xy]-axis$"),
        ("railroad", "^rule:.*/"), ("venn", "^text:"), ("wardley", "^(evolve:.*|evolution|annotations)$"),
    ];

    public static TheoryData<string> DataAstFixtures() {
        using JsonDocument recorded = RecordedAstIds();
        return [.. recorded.RootElement.GetProperty("ids").EnumerateObject().Select(static fixture => fixture.Name)];
    }

    // Written by tools/mermaid-comparison/data-ast-ids.mjs.
    private static JsonDocument RecordedAstIds() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Conformance", "mermaid13-data-ast.json")));

    private static HashSet<string> AstIds(string source) =>
        [.. Parse(SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DataAst = true }), new RasterOptions())).Descendants()
            .Select(static element => (string?)element.Attribute("data-ast")).OfType<string>()];

    [Theory]
    [MemberData(nameof(DataAstFixtures))]
    public void DataAst_HasMermaid13sIdsInEveryType(string fixture) {
        using JsonDocument recorded = RecordedAstIds();
        string[] expected = [.. recorded.RootElement.GetProperty("ids").GetProperty(fixture).EnumerateArray().Select(static id => id.GetString()!)];
        HashSet<string> actual = AstIds(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Comparison", fixture + ".mmd")));
        // `[a: first]` is a map of one pair, which has a box of its own; Mermaid 13 reads it as a string (deliberate-differences.json).
        Assert.Equal(fixture == "yaml-grammar-pairs" ? ["$[0].a", "$[1].b"] : [], actual.Except(expected).Order(StringComparer.Ordinal));
        Assert.All(expected.Except(actual), id => Assert.Contains(s_unnamed, unnamed => fixture.StartsWith(unnamed.Type, StringComparison.Ordinal) && Regex.IsMatch(id, unnamed.Ids)));
    }

    // Each id as Mermaid 13 writes it for the same source.
    [Theory]
    [InlineData("sequenceDiagram\nbox Team\nparticipant A\nend\nA->>B: x\nA->>B: y\nNote over A: n\nalt a\nB-->>A: z\nend\nrect rgb(1,2,3)\nA->>A: s\nend",
        "box:1 f:alt#1 m:A>A m:A>B m:A>B#2 m:B>A note:1 p:A p:B st:1")]
    [InlineData("stateDiagram-v2\n[*] --> A\nA --> [*]\nstate S {\n[*] --> B\n}\nnote right of A : n", "e:A>[*]end e:S/[*]start>B e:[*]start>A n:A n:B n:S/[*]start n:[*]end n:[*]start note:1 s:S")]
    [InlineData("classDiagram\nA <|-- B\nnamespace N.M {\nclass C\n}\nD --() I", "e:A>B e:D>I i:I n:A n:B n:C n:D s:N.M")]
    [InlineData("pie\n\"a #amp; b\" : 1\n\"`**c**`\" : 2", "slice:`**c**` slice:a_&amp;_b")]
    [InlineData("block\nblock\na\nspace\nend\na --> b\na --> b", "block:a block:b block:id-1 edge:a->b edge:a->b@2")]
    [InlineData("flowchart LR\nsubgraph \"two words\"\nA --> B\nend\nsubgraph one\nC\nend", "e:A>B n:A n:B n:C s:one s:subGraph0")]
    [InlineData("json\n{\"a\": 1, \"b\": {\"c\": [true]}, \"d e\": 2}", "$ a b b.c b.c[0] [\"d_e\"]")]
    [InlineData("xychart\nbar [1, 2]\nline [2, 1]", "plot:1 plot:2")]
    public void DataAst_NamesPartsByTheirType(string source, string expected) =>
        Assert.Equal(expected.Split(' ').Order(StringComparer.Ordinal), AstIds(source).Select(static id => id.Replace(' ', '_')).Order(StringComparer.Ordinal));

    [Fact]
    public void DataAst_PercentEncodesWhatWouldBreakTheId() {
        // A state id may hold %, >, @ and #; Mermaid's AST id encodes them so `>` only joins an edge's ends.
        PixelScene scene = MermaidDiagram.Arrange("stateDiagram-v2\na%b --> c>d\ne@f --> g#h", new PixelLayoutOptions { DataAst = true });
        XElement root = Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
        string[] ids = [.. root.Descendants().Select(element => (string?)element.Attribute("data-ast")).OfType<string>().Distinct()];
        Assert.Equal(["e:a%25b>c%3Ed", "e:e%40f>g%23h", "n:a%25b", "n:c%3Ed", "n:e%40f", "n:g%23h"], ids.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void CssVariables_WriteMermaidsVariablesAndKeptClassNames() {
        PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nsubgraph one\nA\nend\nA --> B", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        string plain = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.DoesNotContain("var(", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("class=", plain, StringComparison.Ordinal);
        Assert.Equal(plain, SvgEncoder.EncodeToString(scene, new RasterOptions(), new SvgOptions { CssVariables = false }));

        string themed = SvgEncoder.EncodeToString(scene, new RasterOptions(), new SvgOptions { CssVariables = true });
        XElement root = Parse(themed).Root!;
        Assert.Equal("mermaid mermaid-flowchart", (string?)root.Attribute("class"));
        string theme = $"{scene.Theme!.NodeFill.Rgb:x6}";
        Assert.Contains($"fill=\"var(--mermaid-mainBkg,#{theme})\"", themed, StringComparison.Ordinal);
        Assert.Contains($"var(--mermaid-nodeBorder,#{scene.Theme.NodeStroke.Rgb:x6})", themed, StringComparison.Ordinal);
        // Each part's region carries its kept class, with an inline paint a host's `.node rect` rule cannot fill.
        string?[] classes = [.. root.Descendants().Where(element => element.Attribute("data-part") is not null)
            .Select(element => (string?)element.Attribute("class"))];
        Assert.Equal(["cluster", "edge flowchart-link", "node", "node"], classes.Order(StringComparer.Ordinal));
        Assert.All(root.Descendants().Where(element => element.Parent?.Attribute("data-part") is not null),
            region => Assert.StartsWith("fill:", (string?)region.Attribute("style"), StringComparison.Ordinal));
        XElement state = Parse(SvgEncoder.EncodeToString(MermaidDiagram.Arrange("stateDiagram-v2\nA --> B\nnote right of A: n"),
            new RasterOptions(), new SvgOptions { CssVariables = true, Links = LinkPolicy.None })).Root!;
        Assert.Equal("mermaid mermaid-state statediagram", (string?)state.Attribute("class"));
        Assert.Contains(state.Descendants(), element => (string?)element.Attribute("class") == "statediagram-note");
        // Without part classes of its own, a type still has Mermaid's root classes.
        XElement pie = Parse(SvgEncoder.EncodeToString(MermaidDiagram.Arrange("pie\n\"a\": 1\n\"b\": 2", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions(),
            new SvgOptions { CssVariables = true })).Root!;
        Assert.Equal("mermaid mermaid-pie", (string?)pie.Attribute("class"));
        Assert.Contains(pie.Descendants(), element => ((string?)element.Attribute("fill"))?.StartsWith("var(--mermaid-pie1,", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void ImageRenderer_WritesSvgBytes() {
        TextScene scene = ImagingSamples.Parse(ImagingSamples.Flowchart);
        var renderer = new ImageRenderer();
        var buffer = new ByteBuffer();
        renderer.WriteSvg(scene, buffer);
        string svg = System.Text.Encoding.UTF8.GetString(buffer.Span);
        Assert.StartsWith("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"", svg, StringComparison.Ordinal);
        Assert.Equal(svg, renderer.RenderSvg(scene));
        Assert.Equal(svg, SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }

    [Fact]
    public void GradientScene_UsesFallbackForSinkWithoutGradientSupport() {
        PixelScene scene = MermaidDiagram.Arrange("sankey-beta\nA,B,1");
        var recorder = new Recorder();
        scene.Draw(new RasterOptions(), ref recorder);
        Assert.Single(recorder.Polygons);
    }

    /// <summary>Records the commands the walk sends, as the rasterizer receives them.</summary>
    private readonly struct Recorder : IGeometrySink {
        public Recorder() {
        }

        public List<(Vector2 Start, Vector2 Finish, GeometryStroke Stroke)> Lines { get; } = [];
        public List<Vector2[]> Polygons { get; } = [];
        public List<(float Left, float Top, float Right, float Bottom, float Radius)> RoundedRectangles { get; } = [];
        public List<(Vector2 Center, Vector2 Radii)> Ellipses { get; } = [];
        public List<(Vector2 Center, Vector2 Radii, double Start, double Sweep)> Sectors { get; } = [];

        public readonly void BeginFrame(in GeometryFrame frame) {
        }
        public readonly void EndFrame() {
        }
        public readonly void FillRectangle(float left, float top, float right, float bottom, RgbaColor ink) {
        }
        public readonly void FillPolygon(scoped ReadOnlySpan<Vector2> points, RgbaColor ink) => Polygons.Add(points.ToArray());
        public readonly void FillEllipse(Vector2 center, Vector2 radii, RgbaColor ink) {
        }
        public readonly void FillRoundedRectangle(float left, float top, float right, float bottom, float radius, RgbaColor ink) {
        }
        public readonly void FillSector(Vector2 center, Vector2 radii, double start, double sweep, RgbaColor ink) => Sectors.Add((center, radii, start, sweep));
        public readonly void StrokeLine(Vector2 start, Vector2 finish, in GeometryStroke stroke) => Lines.Add((start, finish, stroke));
        public readonly void StrokePolyline(scoped ReadOnlySpan<Vector2> points, bool closed, in GeometryStroke stroke) {
        }
        public readonly void StrokeBezier(scoped ReadOnlySpan<Vector2> points, in GeometryStroke stroke) {
        }
        public readonly void DrawLabel(in GeometryLabel label) {
        }
        public readonly void StrokeEllipse(Vector2 center, Vector2 radii, in GeometryStroke stroke) => Ellipses.Add((center, radii));
        public readonly void StrokeRoundedRectangle(float left, float top, float right, float bottom, float radius, in GeometryStroke stroke) =>
            RoundedRectangles.Add((left, top, right, bottom, radius));
        public readonly void StrokeArc(Vector2 center, Vector2 radii, double start, double sweep, in GeometryStroke stroke) {
        }
        public readonly void ClearRectangle(float left, float top, float right, float bottom, int background) {
        }
        public readonly void DrawText(in GeometryText text) {
        }
    }

    [Theory]
    [InlineData("my cart"), InlineData("a\tb"), InlineData("\u0001")]
    public void IdPrefix_ThatNoIdCanBe_IsRefused(string id) {
        Assert.Equal("IdPrefix", Assert.Throws<ArgumentException>(() => new SvgOptions { IdPrefix = id }).ParamName);
        Assert.Equal("IdPrefix", Assert.Throws<ArgumentException>(() => new PixelLayoutOptions { IdPrefix = id }).ParamName);
    }

    [Fact]
    public void DataId_IsOnlyOnWhatHasOne() {
        string svg = MermaidDiagram.ToSvg("flowchart LR\ncart --> paid", layout: new PixelLayoutOptions { DataAst = true });
        Assert.Contains("data-id=\"cart\"", svg, StringComparison.Ordinal);
        Assert.Contains("data-ast=\"e:cart&gt;paid\"", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("data-id=\"\"", svg, StringComparison.Ordinal);
    }
}
