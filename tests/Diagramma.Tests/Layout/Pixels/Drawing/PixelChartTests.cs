using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Layout.Pixels.Drawing;

/// <summary>The chart types in pixels.</summary>
[Collection(SerialImaging.Name)]
public sealed class PixelChartTests {
    private static readonly Dictionary<string, string> s_samples = new() {
        ["pie"] = "pie showData\ntitle Languages\n\"C#\" : 60\n\"PowerShell\" : 25\n\"Övrigt\" : 12\n\"Tiny\" : 1",
        ["pie-one"] = "pie\n\"Everything\" : 1",
        ["pie-many"] = "pie\n" + string.Join('\n', Enumerable.Range(1, 32).Select(static i => $"\"Slice {i}\" : {i}")),
        ["xychart"] = "xychart-beta\ntitle \"Sales\"\nx-axis \"Month\" [jan, feb, mar, apr]\ny-axis \"Revenue\" 0 --> 11000\nbar \"2025\" [5000, 6000, 7500, 8200]\nbar \"2024\" [4000, 5000, 7000, 8000]\nline \"Goal\" [5500, 6500, 7000, 8500]",
        ["xychart-horizontal"] = "xychart-beta horizontal\nx-axis [alpha, beta gamma, delta]\nbar [-3, 5, 12.5]",
        ["xychart-dense"] = "xychart-beta\nx-axis [" + string.Join(", ", Enumerable.Range(1, 60).Select(static i => $"\"category number {i}\"")) + "]\nline [" + string.Join(", ", Enumerable.Range(1, 60)) + "]",
        ["xychart-range"] = "xychart-beta\nx-axis 2000 --> 2020\nline [1, 2, 3]",
        ["xychart-tiny"] = "xychart-beta\nline [0.00001, 0.00002]",
        ["xychart-flat"] = "xychart-beta\nline [5, 5, 5]",
        ["xychart-one"] = "xychart-beta\nbar [7]",
        ["quadrant"] = "quadrantChart\ntitle Reach\nx-axis Low Reach --> High Reach\ny-axis Low Engagement --> High Engagement\nquadrant-1 We should expand\nquadrant-2 Need to promote\nquadrant-3 Re-evaluate\nquadrant-4 May be improved\nA: [0.3, 0.6]\nB: [0.32, 0.6]\nCorner: [0.98, 0.02]\nEdge: [1, 1]\nOrigin: [0, 0]",
        ["quadrant-bare"] = "quadrantChart\nx-axis Only\nPoint: [0.5, 0.5]",
        ["radar"] = "radar-beta\ntitle Skills\naxis m[\"Math\"], s[\"Science\"], e[\"English and writing\"], h[\"History\"], a[\"Art\"]\ncurve a1[\"Alice\"]{85, 90, 80, 70, 75}\ncurve b1[\"Bob\"]{70, 75, 85, 80, 90}\nmax 100",
        ["radar-polygon"] = "radar-beta\naxis a, b, c\ncurve x{1, 2, 3}\ngraticule polygon\nshowLegend false",
        ["gantt"] = "gantt\ntitle Release plan\ndateFormat YYYY-MM-DD\naxisFormat %m-%d\nexcludes weekends\nsection Design\nResearch :done, r, 2026-01-05, 5d\nWireframes :active, w, after r, 4d\nsection Build\nBackend :crit, b, after w, 12d\nFrontend :f, after w, 10d\nsection Ship\nRelease candidate :rc, after b, 3d\nLaunch :milestone, after rc, 0d",
        ["gantt-moment"] = "gantt\ndateFormat YYYY-MM-DD\nOnly :milestone, 2026-01-05, 0d",
        ["gantt-long"] = "gantt\ndateFormat YYYY-MM-DD\nsection A section with a rather long name that wraps\nA task whose name is much longer than its bar could ever be :a, 2000-01-01, 1d\nFar away :b, 2030-01-01, 1d",
        ["timeline"] = "timeline\ntitle History\nsection Early\n2002 : LinkedIn\n2004 : Facebook : Google\nsection Later\n2005 : YouTube\n2006 : Twitter : A longer event that wraps over lines",
        ["timeline-bare"] = "timeline\n2002 : a\n2004 : b<br>c",
        ["journey"] = "journey\ntitle My working day\nsection Go to work\nMake tea: 5: Me\nGo upstairs: 3: Me\nDo work: 1: Me, Cat\nsection Go home\nGo downstairs: 5: Me\nSit down: 4: Me, Dog",
        ["journey-bare"] = "journey\nTask: 0\nOther: 2.5",
        ["sankey"] = "sankey-beta\nCoal,Electricity,40\nGas,Electricity,25\nSolar,Electricity,10\nElectricity,Homes,45\nElectricity,Industry,30\nGas,Heating,20",
        ["sankey-thin"] = "sankey-beta\n" + string.Join('\n', Enumerable.Range(1, 30).Select(static i => $"Source number {i},Sink,{(i == 1 ? 10000 : 1)}")),
        ["treemap"] = "treemap-beta\n\"Products\"\n    \"Electronics\"\n        \"Phones\": 50\n        \"Computers\": 30\n        \"Accessories\": 20\n    \"Clothing\"\n        \"Men\": 40\n        \"Women\": 40",
        ["treemap-uneven"] = "treemap-beta\n\"All\"\n    \"Big\": 10000\n    \"Small with a long label\": 1\n    \"Zero\": 0\n    \"Other\": 3",
        ["packet"] = "packet-beta\ntitle TCP\n0-15: \"Source Port\"\n16-31: \"Destination Port\"\n32-63: \"Sequence Number\"\n64-95: \"Acknowledgment Number\"\n96-99: \"Data Offset\"\n100-105: \"Reserved\"\n106: \"URG\"\n107: \"ACK\"\n108: \"PSH\"\n109: \"RST\"\n110: \"SYN\"\n111: \"FIN\"\n112-127: \"Window\"",
        ["packet-long"] = "packet-beta\n0: \"A label that cannot fit one bit\"\n1-40: \"Across rows\"",
        ["kanban"] = "kanban\n  todo[Todo]\n    docs[Write documentation]@{assigned: 'Alice', priority: 'High'}\n    blog[Create blog about the new diagram]\n  doing[In progress]\n    rend[Renderer]@{priority: 'Low', ticket: MC-2038}\n  empty[Empty column]\n  long[Averyveryverylongwordwithoutanyspaces]",
        ["git"] = "gitGraph\ncommit id: \"start\"\ncommit id: \"setup\" tag: \"v0.1\"\nbranch develop\ncommit id: \"api\"\nbranch feature order: 3\ncommit id: \"change\" type: HIGHLIGHT\ncheckout develop\ncommit id: \"fix\" type: REVERSE\nmerge feature\ncheckout main\nmerge develop tag: \"v1.0\"\ncommit\ncheckout develop\ncherry-pick id: \"setup\"",
        ["git-tb"] = "gitGraph TB:\ncommit id: \"start\" tag: \"a tag that is wide\"\nbranch a-branch-with-a-long-name\ncommit id: \"a commit with a rather long id\"\ncheckout main\nmerge a-branch-with-a-long-name tag: \"v1\"",
        ["git-bt"] = "gitGraph BT:\ncommit\nbranch b\ncommit\ncheckout main\nmerge b",
        ["git-one"] = "gitGraph\ncommit",
        ["block"] = "block-beta\ncolumns 3\nA[\"Input\"] space B{\"Valid?\"}\nspace:3\nblock:grp:2\n  columns 2\n  C[\"Parse\"] D[(\"Store\")]\nend\nE((\"Out\"))\narrow<[\"Next step\"]>(down):3\nF[\"Wide block\"]:3\nA --> B\nB -- \"yes\" --> D\nB --> E\nC --> D",
        ["block-arrows"] = "block-beta\ncolumns 2\na<[\"up\"]>(up) b<[\"left\"]>(left)\nc<[\"both ways\"]>(x) d<[\"y\"]>(y)\ne<[\"right\"]>(right)",
        ["block-nested"] = "block-beta\nblock\n  columns 1\n  a\n  block\n    b c\n  end\nend\nd\na --> d\nb --> d",
        ["architecture"] = "architecture-beta\ngroup api(cloud)[API]\ngroup data(database)[Storage] in api\nservice gw(internet)[Gateway]\nservice web(server)[Web server] in api\nservice worker(server)[Worker] in api\nservice db(database)[Orders] in data\nservice disk(disk)[Backups] in data\njunction j in api\ngw:R --> L:web\nweb:R -- L:j\nj:R --> L:db\nj:B --> T:worker\ndb:B <--> T:disk\nworker:R --> L:disk",
        ["architecture-crowded"] = "architecture-beta\nservice hub(server)[Hub]\n" + string.Join('\n', Enumerable.Range(1, 12).Select(static i => $"service s{i}[Service {i}]\nhub:R --> L:s{i}")),
        ["architecture-apart"] = "architecture-beta\nservice a[A]\nservice b[B]\ngroup g[A group with a long title]\nservice c[C] in g",
        ["architecture-turned"] = "architecture-beta\nservice a[A]\nservice b[B]\nservice c[C]\nservice d[D]\na:B --> R:b\na:L --> T:c\nd:T --> T:a",
        ["c4"] = "C4Container\ntitle Online bank\nPerson(user, \"Customer\", \"Has an account\")\nSystem_Boundary(b, \"Bank\") {\nContainer(web, \"Web app\", \"C#\", \"Shows accounts\")\nContainerDb(db, \"Database\", \"SQL\", \"Stores accounts\")\n}\nSystem_Ext(mail, \"E-mail\", \"Sends mail\")\nRel(user, web, \"Uses\", \"HTTPS\")\nBiRel(web, db, \"Reads and writes\")\nRel(web, mail, \"Sends with\")\nRel(mail, user, \"Mails\")",
    };

    public static TheoryData<string> Names() => [.. s_samples.Keys];

    private static (List<GeometryLabel> Labels, Vector2 Size) Labels(string source, PixelLayoutOptions? options = null) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray().Select(d => $"{d.Code}: {document.Text(d.Span)}")));
        bool drawn = ((IPixelLayout)document.Parser!).Arrange(document, options ?? new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder scene, out Vector2 size);
        Assert.True(drawn, string.Join("; ", document.Diagnostics.ToArray().Select(d => $"{d.Code}: {document.Text(d.Span)}")));
        return ([.. scene.Labels], size);
    }

    [Fact]
    public void Block_Mermaid13UsesCompactGridAndCenteredLabels() {
        const string source = "block-beta\ncolumns 2\nA[\"Input\"] B[\"Validate\"]\nstyle B fill:#123456,stroke:#abcdef";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XElement[] boxes = [.. root.Descendants(svg + "rect").Where(rect => (string?)rect.Attribute("stroke") is "#6a6fdc" or "#abcdef")];
        Assert.Equal(2, boxes.Length);
        float x0 = (float)boxes[0].Attribute("x")!, x1 = (float)boxes[1].Attribute("x")!, width = (float)boxes[0].Attribute("width")!;
        // Two equal grid cells, each taller than its 14px line, Mermaid's block `padding` (8) apart.
        Assert.Equal(width, (float)boxes[1].Attribute("width")!, 2);
        Assert.Equal((float)boxes[0].Attribute("height")!, (float)boxes[1].Attribute("height")!, 2);
        Assert.True((float)boxes[0].Attribute("height")! > 2 * 14, "the cell pads its label");
        Assert.Equal(8, x1 - x0 - width, 2);
        XElement label = Assert.Single(root.Descendants(svg + "text"), text => text.Value == "Input");
        Assert.Equal("14", (string?)label.Attribute("font-size"));
        Assert.Equal("middle", (string?)label.Attribute("text-anchor"));
        Assert.Equal(x0 + (width / 2), (float)label.Attribute("x")!, 2);
        Assert.Contains(root.Descendants(svg + "rect"), rect => (string?)rect.Attribute("fill") == "#123456");
        // Each block casts the theme's shadow, Mermaid 13's filter on its one element; the classic family casts none.
        Assert.Equal(2, root.Descendants().Count(static element => (string?)element.Attribute("filter") == "drop-shadow(4px 4px 0 rgb(0 0 0 / 0.06))"));
        PixelScene legacy = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic });
        Assert.DoesNotContain(XDocument.Parse(FlatSvg.EncodeToString(legacy, new RasterOptions())).Descendants(), static element => element.Attribute("filter") is not null);
    }

    [Theory]
    [InlineData("block-arrows")]
    [InlineData("block-nested")]
    public void Block_Mermaid13RetainsArrowAndNestedParts(string sample) {
        PixelScene scene = MermaidDiagram.Arrange(s_samples[sample], new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        (int width, int height) = scene.GetSize();
        int[] nodes = [.. Enumerable.Range(0, scene.Parts.Count).Where(i => scene.Parts[i].Kind == ScenePartKind.Node)];
        Assert.NotEmpty(nodes);
        foreach (int node in nodes) {
            (Vector2 min, Vector2 max) = scene.PartBounds(node);
            Assert.True(min.X >= 0 && min.Y >= 0 && max.X <= width && max.Y <= height);
            Assert.Equal(node, scene.HitTest((min + max) / 2));
        }
        if (sample == "block-arrows")
            Assert.Contains(scene.Parts, part => part.Text.Contains("both ways", StringComparison.Ordinal));
        else
            Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Group);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Text_StaysInTheDrawing_AndNeverOverlaps(string name) {
        foreach (float font in (float[])[16, 9, 24]) {
            (List<GeometryLabel> labels, Vector2 size) = Labels(s_samples[name], new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Font = new LabelFont { Size = font } });
            Assert.True(float.IsFinite(size.X + size.Y) && size.X > 10 && size.Y > 10);
            // Half a label's own size: Mermaid 13 draws some types (packet) in px whatever the host font.
            for (int i = 0; i < labels.Count; i++) {
                GeometryLabel a = labels[i];
                if (a.Rotation != 0) {
                    // A turned label (a Mermaid 13 y-axis label a quarter, a git id or tag 45 degrees) turns about its anchor.
                    float start = a.Anchor switch { GeometryAnchor.Middle => -a.Width / 2, GeometryAnchor.End => -a.Width, _ => 0 };
                    var turn = Matrix3x2.CreateRotation(a.Rotation * (MathF.PI / 180), new(a.X, a.Y));
                    foreach (Vector2 corner in (Vector2[])[new(a.X + start, a.Y - (a.FontSize / 2)), new(a.X + start + a.Width, a.Y - (a.FontSize / 2)),
                        new(a.X + start, a.Y + (a.FontSize / 2)), new(a.X + start + a.Width, a.Y + (a.FontSize / 2))]) {
                        var turned = Vector2.Transform(corner, turn);
                        Assert.True(turned.X >= -0.1f && turned.X <= size.X + 0.1f && turned.Y >= -0.1f && turned.Y <= size.Y + 0.1f, $"font {font}: '{a.Value}' leaves the drawing");
                    }
                    continue;
                }
                Assert.True(a.Left >= -0.1f && a.Left + a.Width <= size.X + 0.1f && a.Y - (a.FontSize / 2) >= 0 && a.Y + (a.FontSize / 2) <= size.Y, $"font {font}: '{a.Value}' leaves the drawing: {a.Left} {a.Width} {a.Y} of {size}");
                for (int j = 0; j < i; j++) {
                    GeometryLabel b = labels[j];
                    if (b.Rotation != 0)
                        continue;
                    // Mermaid 13 writes a gantt section name at sectionX 10, under a label right of a bar in the first
                    // leftPadding 75 (diagram-gantt layout/parts.ts sectionsOf, bars.ts labelOf); the long name runs under the task's.
                    if (name == "gantt-long" && (a.Value.StartsWith("A section", StringComparison.Ordinal) || b.Value.StartsWith("A section", StringComparison.Ordinal)))
                        continue;
                    bool overlap = a.Left < b.Left + b.Width - 1 && b.Left < a.Left + a.Width - 1 && MathF.Abs(a.Y - b.Y) < MathF.Max(a.FontSize, b.FontSize) * 0.75f;
                    Assert.False(overlap, $"font {font}: '{a.Value}' overlaps '{b.Value}'");
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void EverySample_RendersToEveryOutput_WithoutAllocating(string name) {
        PixelScene? scene = MermaidDiagram.Arrange(s_samples[name], new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.NotNull(scene);
        Assert.Null(scene.Cells);
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        Assert.NotNull(XDocument.Parse(svg).Root);
        Assert.DoesNotContain("NaN", svg, StringComparison.Ordinal);
        var renderer = new ImageRenderer();
        foreach (ImageProtocol protocol in (ImageProtocol[])[ImageProtocol.Sixel, ImageProtocol.Kitty, ImageProtocol.ITerm2])
            Assert.StartsWith("\e", renderer.RenderTerminal(scene, new ImageOptions { Protocol = protocol }), StringComparison.Ordinal);
        var raster = new RgbaRaster();
        Assert.Equal(0, Allocations.Measure(() => scene.Rasterize(raster), iterations: 8));
    }

    [Fact]
    public void EveryFixtureTheCellsDraw_IsDrawn() {
        foreach (string block in ImagingSamples.FixtureBlocks())
            Assert.Equal(!MermaidDiagram.TryArrangeText(block, out _), !MermaidDiagram.TryArrange(block, out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
    }

    [Theory]
    [InlineData(0, 10, 8, "0 2 4 6 8 10")]
    [InlineData(0, 11000, 8, "0 2000 4000 6000 8000 10000")]
    [InlineData(-3, 12.5, 8, "-2 0 2 4 6 8 10 12")]
    [InlineData(0, 1, 5, "0 0.2 0.4 0.6 0.8 1")]
    [InlineData(0.00001, 0.00002, 5, "1E-05 1.2E-05 1.4E-05 1.6E-05 1.8E-05 2E-05")]
    [InlineData(5, 5, 5, "5 5")]
    public void Ticks_AreRound(double minimum, double maximum, int count, string expected) =>
        Assert.Equal(expected, string.Join(' ', PixelChart.Ticks(minimum, maximum, count).Select(static value => PixelChart.Number(value, null))));

    [Theory]
    [InlineData(1e15, 1e15 + 1)]
    [InlineData(-1e308, 1e308)]
    [InlineData(double.MaxValue / 2, double.MaxValue)]
    [InlineData(5e-324, 1e-323)]
    public void Ticks_SurviveExtremes(double minimum, double maximum) {
        List<double> ticks = PixelChart.Ticks(minimum, maximum, 8);
        Assert.InRange(ticks.Count, 1, 17);
        Assert.All(ticks, static tick => Assert.True(double.IsFinite(tick)));
    }

    [Fact]
    public void Pie_PercentagesAreWrittenOnEverySlice() {
        // Mermaid 13 writes every drawn slice's share, the 1% one too.
        (List<GeometryLabel> labels, _) = Labels(s_samples["pie"]);
        Assert.Contains(labels, static label => label.Value == "61%");
        Assert.Contains(labels, static label => label.Value == "1%");
        Assert.Contains(labels, static label => label.Value == "Tiny [1]");
    }

    [Fact]
    public void Gantt_AxisTicksAreD3s() {
        (List<GeometryLabel> labels, _) = Labels(s_samples["gantt"]);
        string[] ticks = [.. labels.Select(static label => label.Value).Where(static text => DateTime.TryParseExact(text, "MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))];
        // About a month over ten ticks is d3's two-day step, which counts days from the first of the month.
        Assert.Equal(["01-05", "01-07", "01-09", "01-11"], ticks[..4]);
        Assert.All(ticks, static tick => Assert.Equal(1, DateTime.ParseExact("2026-" + tick, "yyyy-MM-dd", CultureInfo.InvariantCulture).Day % 2));
    }

    [Fact]
    public void Packet_FlagsFitTheirBits_AndLongLabelsGoToTheLegend() {
        // Mermaid 13's 32 px bits hold a wide field's name; only a name its field cannot hold goes to the legend.
        Assert.DoesNotContain(Labels(s_samples["packet"]).Labels, static label => label.Value.StartsWith("A:", StringComparison.Ordinal));
        Assert.Contains(Labels(s_samples["packet-long"]).Labels, static label => label.Value.StartsWith("A: 0-0", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(16)]
    [InlineData(24)]
    public void Packet_Mermaid13DrawsInPxWhateverTheFontAndPlacesTitleAfterRows(float font) {
        const string body = "packet-beta\ntitle Header\n+8: \"Version\"\n+8: \"Length\"\n+16: \"Payload\"\n+8: \"Next\"";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Font = new LabelFont { Size = font } };
        (List<GeometryLabel> labels, Vector2 size) = Labels(body, options);
        GeometryLabel title = Assert.Single(labels, label => label.Value == "Header");
        GeometryLabel next = Assert.Single(labels, label => label.Value == "Next");
        Assert.True(title.Y > next.Y);
        // Mermaid 13 draws packets in px at its theme sizes, whatever the host font (diagram-packet layout/metrics.ts, theme/table.ts).
        Assert.Equal(14, title.FontSize);
        Assert.Equal(12, next.FontSize);
        Assert.Equal(10, Assert.Single(labels, label => label.Value == "32").FontSize);
        Assert.Equal((32 * 32) + 2, size.X, 2);
        Assert.True(title.Y < size.Y);

        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(body, options), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement field = XDocument.Parse(svg).Descendants(ns + "rect").First(rect => (string?)rect.Attribute("fill") == "#fdf4ff");
        Assert.Equal(32, float.Parse(field.Attribute("height")!.Value, CultureInfo.InvariantCulture), 2);
    }

    [Theory]
    [InlineData(false, 62)]
    [InlineData(true, 94)]
    public void Packet_Mermaid13UsesReferenceCanvasAndFieldOrigin(bool titled, float expectedHeight) {
        string source = $"packet-beta\n{(titled ? "title Header\n" : "")}0-7: \"Version\"\n8-15: \"Length\"\n16-31: \"Payload\"";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        (_, Vector2 size) = Labels(source, options);
        Assert.Equal(new Vector2(1026, expectedHeight), size);
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, options), new RasterOptions())).Root!;
        XElement field = root.Descendants(ns + "rect").First(rect => (string?)rect.Attribute("fill") == "#fdf4ff");
        Assert.Equal("1", (string?)field.Attribute("x"));
        Assert.Equal("15", (string?)field.Attribute("y"));
    }

    [Fact]
    public void Packet_Mermaid13PlacesFrontMatterTitleAfterLegendInEveryTheme() {
        const string body = "packet-beta\n0: \"A label that cannot fit one bit\"\n1-40: \"Across rows\"";
        const string source = "---\ntitle: Header\n---\n" + body;
        var modern = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, modern), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement[] texts = [.. XDocument.Parse(svg).Descendants(ns + "text")];
        float titleY = float.Parse(Assert.Single(texts, text => text.Value == "Header").Attribute("y")!.Value, CultureInfo.InvariantCulture);
        float legendY = float.Parse(Assert.Single(texts, text => text.Value.StartsWith("A: 0-0", StringComparison.Ordinal)).Attribute("y")!.Value, CultureInfo.InvariantCulture);
        Assert.True(titleY > legendY);
        (List<GeometryLabel> themeless, _) = Labels("packet-beta\ntitle Header\n+8: \"Version\"");
        Assert.True(Assert.Single(themeless, label => label.Value == "Header").Y > Assert.Single(themeless, label => label.Value == "Version").Y);
    }

    [Fact]
    public void Packet_Mermaid13HonorsSourceAndHostColors() {
        const string body = "packet-beta\ntitle Header\n0-7: \"Version\"";
        const string init = "%%{init: {'theme': 'dark', 'themeVariables': {'packetBlockFillColor': '#112233', 'packetBlockStrokeColor': '#223344', "
            + "'packetLabelColor': '#334455', 'packetStartByteColor': '#445566', 'packetEndByteColor': '#556677', 'packetTitleColor': '#667788'}}}%%\n";
        DiagramTheme theme = DiagramTheme.Default with {
            PacketBlockFill = 0x112233,
            PacketBlockStroke = 0x223344,
            PacketLabel = 0x334455,
            PacketStartByte = 0x445566,
            PacketEndByte = 0x556677,
            PacketTitle = 0x667788
        };
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        Check(init + body, options);
        Check(body, options with { Theme = theme });
        // A classic host reads them too: every theme takes the packet variables.
        Check(init + body, options with { DefaultTheme = DiagramTheme.Classic });
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Arrange(body, options with { DefaultTheme = theme with { PacketLabel = -1 } }));

        static void Check(string source, PixelLayoutOptions options) {
            XNamespace ns = "http://www.w3.org/2000/svg";
            XElement root = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, options), new RasterOptions())).Root!;
            Assert.Single(root.Descendants(ns + "rect"), element => (string?)element.Attribute("fill") == "#112233");
            Assert.Single(root.Descendants(ns + "rect"), element => (string?)element.Attribute("stroke") == "#223344");
            foreach ((string text, string color) in new[] { ("Version", "#334455"), ("0", "#445566"), ("7", "#556677"), ("Header", "#667788") })
                Assert.Equal(color, (string?)Assert.Single(root.Descendants(ns + "text"), element => element.Value == text).Attribute("fill"));
        }
    }

    [Fact]
    public void Packet_Mermaid13DarkThemeUsesReferencePalette() {
        const string source = "---\nconfig:\n  theme: dark\n---\npacket-beta\ntitle Header\n0-7: \"Version\"";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        Assert.Contains("fill=\"#13141f\"", svg);
        Assert.Contains("stroke=\"#e879f9\"", svg);
        Assert.Contains("fill=\"#e8e9f7\"", svg);
    }

    [Fact]
    public void Packet_Mermaid13SupportsNestedThemeColorsWithFlatPrecedence() {
        const string source = "---\nconfig:\n  theme: dark\n  themeVariables:\n"
            + "    packetBlockFillColor: '#112233'\n    packet:\n      blockFillColor: '#445566'\n      labelColor: '#778899'\n"
            + "---\npacket-beta\n0-7: \"Version\"";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        Assert.Contains("fill=\"#112233\"", svg);
        Assert.Contains("fill=\"#778899\"", svg);
        Assert.DoesNotContain("fill=\"#445566\"", svg);
    }

    [Fact]
    public void Titles_ComeFromTheDiagramElseTheFrontMatter() {
        Assert.Contains(">Own</text>", Svg("---\ntitle: Front\n---\npie title Own\n\"a\" : 1"), StringComparison.Ordinal);
        Assert.Contains(">Front</text>", Svg("---\ntitle: Front\n---\npie\n\"a\" : 1"), StringComparison.Ordinal);
        static string Svg(string source) {
            return FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), new RasterOptions());
        }
    }

    [Fact]
    public void Sectors_StayArcsInSvg() {
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(s_samples["pie"], new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), new RasterOptions());
        Assert.Contains(XDocument.Parse(svg).Descendants(), static element => ((string?)element.Attribute("d"))?.Contains('A', StringComparison.Ordinal) == true);
    }

    [Fact]
    public void ClassesOfTreemaps_Apply() {
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange("treemap-beta\n\"A\"\n    \"B\": 1:::hot\nclassDef hot fill:#8a3b12,color:#ffeedd", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), new RasterOptions());
        Assert.Contains("#8a3b12", svg, StringComparison.Ordinal);
        Assert.Contains("#ffeedd", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryFixture_HasAPixelLayout() {
        foreach (string block in ImagingSamples.FixtureBlocks()) {
            if (MermaidDiagram.TryArrangeText(block, out _))
                Assert.Null(MermaidDiagram.Arrange(block, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Cells);
        }
    }

    [Fact]
    public void Icons_AreDrawn_NotTakenFromAFont() {
        foreach (string name in (string[])["architecture", "c4", "git"])
            Assert.All(Labels(s_samples[name]).Labels, static label => Assert.DoesNotContain(label.Value, static c => char.IsSurrogate(c) || c is '☁' or '▣' or '▤' or '▥'));
    }

    [Fact]
    public void Git_TagsAndPicksAreLabeled() {
        (List<GeometryLabel> labels, _) = Labels(s_samples["git"]);
        Assert.Contains(labels, static label => label.Value == "v0.1");
        // A cherry-pick with no tag of its own is tagged with what it picks, as Mermaid 13 tags it.
        Assert.Contains(labels, static label => label.Value == "cherry-pick:setup");
    }

    [Theory]
    [InlineData("git-bt", false)]
    public void Git_ReversedDirectionsRunBackwards(string name, bool horizontal) {
        (List<GeometryLabel> labels, _) = Labels(s_samples[name]);
        GeometryLabel first = labels.Single(static label => label.Value == "0-9e3779b"), last = labels.Single(static label => label.Value == "1-3c6ef36");
        Assert.True(horizontal ? last.X < first.X : last.Y < first.Y);
    }

    [Fact]
    public void Architecture_PortsDecideThePlaces() {
        (List<GeometryLabel> labels, _) = Labels("architecture-beta\nservice a[A]\nservice r[R]\nservice b[B]\nservice l[L]\nservice t[T]\na:R --> L:r\na:B --> T:b\na:L --> R:l\na:T --> B:t");
        GeometryLabel Of(string text) {
            return labels.Single(label => label.Value == text);
        }

        Assert.True(Of("R").X > Of("A").X && Of("L").X < Of("A").X && Of("B").Y > Of("A").Y && Of("T").Y < Of("A").Y);
    }

    [Fact]
    public void Architecture_ArrowsFollowTheStatement() {
        static int Heads(string edge) {
            return XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange("architecture-beta\nservice a[A]\nservice b[B]\n" + edge, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), new RasterOptions())).Descendants()
            // The outline of a service without an icon is a polygon without a fill.
            .Count(static element => element.Name.LocalName == "polygon" && (string?)element.Attribute("fill") != "none");
        }

        Assert.Equal(0, Heads("a:R -- L:b"));
        Assert.Equal(1, Heads("a:R --> L:b"));
        Assert.Equal(2, Heads("a:R <--> L:b"));
    }

    [Fact]
    public void Block_SpansAndColumnsMakeAGrid() {
        (List<GeometryLabel> labels, Vector2 size) = Labels("block-beta\ncolumns 2\na b\nc:2");
        float Middle(string text) {
            GeometryLabel label = labels.Single(item => item.Value == text);
            return label.X + (label.Width / 2);
        }
        Assert.Equal(size.X / 2, Middle("c"), 1);
        Assert.Equal(size.X / 2, (Middle("a") + Middle("b")) / 2, 1);
        Assert.True(Middle("a") < Middle("b"));
    }
}
