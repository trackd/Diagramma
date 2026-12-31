using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Json;

[Collection(SerialImaging.Name)]
public sealed class JsonPixelTests {
    [Fact]
    public void FanOutPalette_UsesVisibleTableDepth() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"tasks\":[{\"a\":1},{\"b\":2}],\"direct\":{\"c\":3}}");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? builder, out _));
        PixelCommand[] borders = builder.Commands.Where(command => command.Kind == PixelCommandKind.StrokeRectangle).ToArray();
        Assert.Equal(4, borders.Length);
        Assert.NotEqual(borders[0].Ink, borders[1].Ink);
        Assert.Equal(borders[1].Ink, borders[2].Ink);
        Assert.Equal(borders[2].Ink, borders[3].Ink);
        Assert.Equal(2, builder.Commands.Count(command => command.Kind == PixelCommandKind.FillEllipse));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Tables_UseDepthColorsSoftCornersAndTypedValueInks(bool dark) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"child\":{\"text\":\"hello\",\"number\":42,\"flag\":true,\"none\":null}}");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = dark ? DiagramTheme.Dark : DiagramTheme.Default }, null, out PixelSceneBuilder? builder, out _));
        PixelCommand[] borders = builder.Commands.Where(command => command.Kind == PixelCommandKind.StrokeRectangle).ToArray();
        Assert.Equal(2, borders.Length);
        Assert.All(borders, border => Assert.InRange(border.Radius, 10, 20));
        Assert.NotEqual(borders[0].Ink, borders[1].Ink);
        RecordBuffer<GeometryLabel> labels = builder.Labels;
        int Color(string value) {
            return Assert.Single(labels.Where(label => label.Value == value)).Color.Rgb;
        }

        Assert.Equal(dark ? 0xa5b4fc : 0x4b48c9, Color("text"));
        Assert.Equal(dark ? 0xfdba74 : 0xb4530a, Color("42"));
        Assert.Equal(dark ? 0x5eead4 : 0x0b7a5c, Color("true"));
        Assert.Equal(dark ? 0xa8a5be : 0x6b6880, Color("null"));
        Assert.NotEqual(Color("hello"), Color("42"));
    }
    [Fact]
    public void VerticalLinks_UseTheAvailableChildBorderWithoutMidGapJogs() {
        const string source = "json\ndirection BT\n{\"small\":{\"a\":1},\"larger\":{\"first\":\"one\",\"second\":\"two\",\"third\":\"three\"}}";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source));
        foreach (SceneArea route in scene.PartAreas.ToArray().Where(area => area.Line)) {
            Vector2[] points = route.Points!;
            int turns = 0;
            Vector2 previous = default;
            for (int i = 1; i < points.Length; i++) {
                Vector2 delta = points[i] - points[i - 1];
                if (delta.LengthSquared() < 0.001f)
                    continue;
                var direction = Vector2.Normalize(delta);
                if (previous != default && Vector2.Dot(previous, direction) < 0.999f)
                    turns++;
                previous = direction;
            }
            Assert.True(turns <= 1, $"Avoidable mid-gap jog: {turns} turns");
        }
    }
    private static readonly DiagramTheme[] Themes = [DiagramTheme.Classic, DiagramTheme.Default];

    [Theory]
    [InlineData("null", "null")]
    [InlineData("{}", "{ }")]
    [InlineData("[]", "[ ]")]
    [InlineData("1e9999", "1e9999")]
    [InlineData("\"hello\"", "hello")]
    [InlineData("\"\"", "\"\"")]
    [InlineData("\" a \"", "\" a \"")]
    [InlineData("false", "false")]
    public void ScalarAndEmptyRoots_ProduceReadableSvgAndCpuPixels(string value, string expected) {
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused("json\n" + value);
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Empty(document.Diagnostics.ToArray());
            var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
            Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == expected);
            Assert.Contains(scene.Parts, part => part.Text == expected && part.SourceSpan == new SourceSpan(5, value.Length));
            var raster = new RgbaRaster();
            scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
            Assert.InRange(raster.Width, 30, 2000);
            Assert.InRange(raster.Height, 30, 2000);
            ReadOnlySpan<byte> pixels = raster.Pixels.Span;
            bool ink = false;
            for (int i = 4; i < pixels.Length && !ink; i += 4)
                ink = !pixels.Slice(i, 4).SequenceEqual(pixels[..4]);
            Assert.True(ink);
        }
    }

    [Theory]
    [InlineData("LR")]
    [InlineData("RL")]
    [InlineData("TB")]
    [InlineData("BT")]
    public void NestedTables_ConnectTheOwningRowInEveryDirection(string direction) {
        const string data = "{\"first\":1,\"child\":{\"answer\":42},\"last\":3}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\ndirection " + direction + "\n" + data);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
        ScenePart edge = Assert.Single(scene.Parts.Where(part => part.Kind == ScenePartKind.Edge));
        Assert.Equal("child: {1 key}", scene.Parts[edge.From].Text);
        Assert.Equal("child", scene.Parts[edge.To].Text);
        Assert.Equal("{\"answer\":42}", document.Text(edge.SourceSpan!.Value).ToString());
        SceneArea parent = scene.PartAreas.ToArray().Single(area => area.Part == scene.Parts[edge.From].From && !area.Line);
        SceneArea child = scene.PartAreas.ToArray().Single(area => area.Part == edge.To && !area.Line);
        Assert.True(direction switch {
            "LR" => child.Min.X > parent.Max.X,
            "RL" => child.Max.X < parent.Min.X,
            "TB" => child.Min.Y > parent.Max.Y,
            _ => child.Max.Y < parent.Min.Y
        });
        SceneArea row = scene.PartAreas.ToArray().Single(area => area.Part == edge.From && !area.Line);
        SceneArea route = scene.PartAreas.ToArray().Single(area => area.Part == Array.IndexOf(scene.Parts.ToArray(), edge) && area.Line);
        Assert.Equal((row.Min.Y + row.Max.Y) / 2, route.Points![0].Y, 3);
        if (direction is "LR" or "RL") {
            Assert.Equal(direction == "LR" ? row.Max.X : row.Min.X, route.Points[0].X, 3);
            Assert.InRange(route.Points[^1].Y, child.Min.Y, ((child.Min.Y + child.Max.Y) / 2) - 0.1f);
        }
        else {
            Assert.True(route.Points[0].X == row.Min.X || route.Points[0].X == row.Max.X);
        }

        Assert.Equal(edge.From, scene.HitTest((row.Min + row.Max) / 2));
    }

    [Fact]
    public void CollectionArrays_FanOutWhileMixedArraysRetainTheirOwnRows() {
        const string source = "json\n{\"tasks\":[{\"name\":\"Build\"},{\"name\":\"Test\"}],\"mixed\":[1,{\"x\":2}],\"empty\":[]}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(4, edges.Length);
        Assert.Equal(2, edges.Count(edge => scene.Parts[edge.From].Text == "tasks: [2 items]"));
        Assert.Contains(edges, edge => scene.Parts[edge.To].Text == "tasks[0]");
        Assert.Contains(edges, edge => scene.Parts[edge.To].Text == "tasks[1]");
        Assert.Contains(edges, edge => scene.Parts[edge.To].Text == "mixed");
        Assert.Contains(edges, edge => scene.Parts[edge.From].Text == "1: {1 key}" && scene.Parts[edge.To].Text == "mixed[1]");
        Assert.DoesNotContain(scene.Parts, part => part.Text == "tasks");
        Assert.Contains(scene.Parts, part => part.Text == "empty: [ ]");
    }

    [Fact]
    public void DisplayEscapesControlsAndUnpairedSurrogatesWithoutLosingEmojiOrSource() {
        const string source = "json\n{\"\\u0000\":\"a\\nb\\t\\ud800😀\"}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        _ = XDocument.Parse(svg);
        Assert.Contains("\\u0000", svg);
        Assert.Contains("a\\nb\\t\\ud800😀", svg);
        Assert.Equal(source, document.SourceText.ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("a", true)]
    [InlineData("$.a", true)]
    [InlineData("[\"\\u0061\"]", true)]
    [InlineData("a[0]", false)]
    public void FoldPaths_ResolveKeysAndPreserveConnectedFanOutStubs(string path, bool wholeArray) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"a\":[{\"hidden\":1},{\"visible\":2}]}\n" + path + "@{ view: collapsed }");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.DoesNotContain(scene.Parts, part => part.Text == "hidden: 1");
        ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(wholeArray ? 0 : 2, edges.Length);
        if (wholeArray) {
            Assert.Contains(scene.Parts, part => part.Text == "a: [2 items] …");
        }
        else {
            Assert.Contains(scene.Parts, part => part.Text == "visible: 2");
            ScenePart stub = Assert.Single(scene.Parts.Where(part => part.Text == "a[0]"));
            Assert.Contains(edges, edge => scene.Parts[edge.To].Equals(stub));
        }
    }

    [Theory]
    [InlineData("$")]
    [InlineData("missing")]
    [InlineData("a")]
    [InlineData("empty")]
    public void IneligibleFolds_ReportTheExactPathAndKeepDataVisible(string path) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"a\":1,\"empty\":{}}\n" + path + "@{ view: collapsed }");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidDataPath, warning.Code);
        Assert.Equal(path, document.Text(warning.Span).ToString());
        Assert.Contains(scene.Parts, part => part.Text == "a: 1");
    }

    [Fact]
    public void ViewStatements_LastWinsAndOnlyTheFirstDuplicateIsAddressable() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\na@{ view: collapsed }\n{\"a\":{\"first\":1},\"a\":{\"second\":2}}\na@{ view: expanded }");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Contains(scene.Parts, part => part.Text == "first: 1");
        Assert.Contains(scene.Parts, part => part.Text == "second: 2");
        Assert.Equal(DiagnosticCode.DuplicateDataKey, Assert.Single(document.Diagnostics.ToArray()).Code);
        MermaidDocument folded = context.ParseReused("json\n{\"a\":{\"first\":1},\"a\":{\"second\":2}}\na@{ view: collapsed }");
        PixelScene foldedScene = Assert.IsType<PixelScene>(OrNull.Arrange(folded));
        Assert.DoesNotContain(foldedScene.Parts, part => part.Text == "first: 1");
        Assert.Contains(foldedScene.Parts, part => part.Text == "second: 2");
    }

    [Fact]
    public void QuotedPaths_DoNotConfuseDataWithViewSyntax() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"x@{ y\":{\"hidden\":1},\"kept\":2}\n[\"x@{ y\"]@{ view: collapsed }");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.DoesNotContain(scene.Parts, part => part.Text == "hidden: 1");
        Assert.Contains(scene.Parts, part => part.Text == "kept: 2");
    }

    [Theory]
    [InlineData("nodes", DiagnosticCode.TooManyNodes)]
    [InlineData("edges", DiagnosticCode.TooManyEdges)]
    [InlineData("text", DiagnosticCode.TextTooLong)]
    [InlineData("depth", DiagnosticCode.NestingTooDeep)]
    [InlineData("vertices", DiagnosticCode.TooManyVertices)]
    public void HostBudgets_FailWithTheRelevantDiagnostic(string budget, DiagnosticCode expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"a\":{\"b\":{\"c\":\"long value\"}}}");
        PixelLayoutOptions options = budget switch {
            "nodes" => new PixelLayoutOptions { MaxNodes = 2 },
            "edges" => new() { MaxEdges = 0 },
            "text" => new() { MaxLabelLength = 3 },
            "depth" => new() { MaxDepth = 1 },
            _ => new() { MaxVertices = 2 }
        };
        Assert.Null(OrNull.Arrange(document, options));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == expected);
        Assert.All(document.Diagnostics.ToArray(), diagnostic => {
            Assert.InRange(diagnostic.Span.Start, 0, document.SourceText.Length);
            Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, document.SourceText.Length);
        });
    }

    [Theory]
    [InlineData("LR")]
    [InlineData("RL")]
    [InlineData("TB")]
    [InlineData("BT")]
    public void UnequalNestedTables_KeepOrthogonalConnectionsOutsideUnrelatedTables(string direction) {
        const string data = "{\"a\":{\"tiny\":{\"z\":0}},\"longer branch\":{\"one\":1,\"two\":2,\"three\":3,\"four\":{\"wide\":\"A longer label that occupies space\"}},\"tasks\":[{\"name\":\"Build\"},{\"name\":\"Test\"}],\"last\":{\"x\":1}}";
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused("json\ndirection " + direction + "\n" + data);
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme, NodeSpacing = 0, RankSpacing = 24 }));
            (int Width, int Height) size = scene.GetSize();
            SceneArea[] areas = scene.PartAreas.ToArray();
            foreach (SceneArea area in areas.Where(area => area.Line)) {
                ScenePart edge = scene.Parts[area.Part];
                int parent = scene.Parts[edge.From].From;
                Assert.NotNull(area.Points);
                for (int p = 1; p < area.Points.Length; p++) {
                    Vector2 a = area.Points[p - 1], b = area.Points[p];
                    Assert.True(a.X == b.X || a.Y == b.Y);
                    Assert.InRange(a.X, 0, size.Width);
                    Assert.InRange(a.Y, 0, size.Height);
                    foreach (SceneArea box in areas.Where(box => !box.Line && scene.Parts[box.Part].From < 0 && box.Part != parent && box.Part != edge.To)) {
                        bool crosses = a.X == b.X
                            ? a.X > box.Min.X && a.X < box.Max.X && MathF.Max(a.Y, b.Y) > box.Min.Y && MathF.Min(a.Y, b.Y) < box.Max.Y
                            : a.Y > box.Min.Y && a.Y < box.Max.Y && MathF.Max(a.X, b.X) > box.Min.X && MathF.Min(a.X, b.X) < box.Max.X;
                        Assert.False(crosses, direction + " route from " + scene.Parts[edge.From].Text + " crosses " + scene.Parts[box.Part].Text);
                    }
                }
            }
            SceneArea[] routes = areas.Where(area => area.Line).ToArray();
            for (int i = 0; i < routes.Length; i++) {
                ScenePart first = scene.Parts[routes[i].Part];
                for (int j = 0; j < i; j++) {
                    ScenePart second = scene.Parts[routes[j].Part];
                    if (first.From == second.From || scene.Parts[first.From].From != scene.Parts[second.From].From)
                        continue;
                    Vector2[] a = routes[i].Points!;
                    Vector2[] b = routes[j].Points!;
                    for (int p = 1; p < a.Length; p++) {
                        for (int q = 1; q < b.Length; q++) {
                            bool sharedVertical = a[p].X == a[p - 1].X && b[q].X == b[q - 1].X && a[p].X == b[q].X
                                && MathF.Max(MathF.Min(a[p].Y, a[p - 1].Y), MathF.Min(b[q].Y, b[q - 1].Y)) < MathF.Min(MathF.Max(a[p].Y, a[p - 1].Y), MathF.Max(b[q].Y, b[q - 1].Y));
                            bool sharedHorizontal = a[p].Y == a[p - 1].Y && b[q].Y == b[q - 1].Y && a[p].Y == b[q].Y
                                && MathF.Max(MathF.Min(a[p].X, a[p - 1].X), MathF.Min(b[q].X, b[q - 1].X)) < MathF.Min(MathF.Max(a[p].X, a[p - 1].X), MathF.Max(b[q].X, b[q - 1].X));
                            Assert.False(sharedVertical || sharedHorizontal, "Different data rows share a connection bus");
                        }
                    }
                }
            }
        }
    }

    [Fact]
    public void IrregularPaths_PreserveReadableUnicodeAndQuotedKeyIdentity() {
        const string source = "json\n{\"first name\":{\"é😀\":{\"x\":1}},\"$\":{\"$\":{\"x\":2}}}";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source));
        string[] paths = scene.Parts.Where(part => part.From < 0 && part.Kind == ScenePartKind.Node).Select(part => part.Text).ToArray();
        Assert.Equal(new[] { "$", "[\"first name\"]", "[\"first name\"][\"é😀\"]", "[\"$\"]", "[\"$\"].$" }, paths);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MetadataAndResponsiveSizing_ApplyWithoutConsumingLiteralData(bool responsive) {
        string source = "---\ntitle: Configuration\n---\n%%{init: {\"json\":{\"useMaxWidth\":" + (responsive ? "true" : "false") + "}}}%%\njson\naccTitle: Settings\n{\"note\":\"accDescr: literal data\"}\naccDescr: Readable settings";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal("Settings", scene.AccessibleTitle);
        Assert.Equal("Readable settings", scene.AccessibleDescription);
        Assert.Equal(responsive, scene.UseMaxWidth);
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("Configuration", svg);
        Assert.Contains("accDescr: literal data", svg);
        Assert.Equal(source, document.SourceText.ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ScalarRows_DoNotReserveUnusedConnectionLanes() {
        string fields = string.Join(',', Enumerable.Range(0, 100).Select(i => "\"f" + i + "\":0"));
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("json\n{" + fields + ",\"child\":{\"x\":1}}"));
        SceneArea[] areas = scene.PartAreas.ToArray();
        SceneArea root = areas.Single(area => !area.Line && scene.Parts[area.Part].Text == "$");
        SceneArea child = areas.Single(area => !area.Line && scene.Parts[area.Part].Text == "child");
        Assert.InRange(child.Min.X - root.Max.X, 24, 80);
        Assert.Single(scene.Parts.Where(part => part.Kind == ScenePartKind.Edge));
    }

    [Fact]
    public void EmptyAndWhitespaceKeys_StayVisibleAndDistinctFromScalarRows() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("json\n{\"\":\"\",\" a \":1}"));
        Assert.Contains(scene.Parts, part => part.Text == "\"\": \"\"");
        Assert.Contains(scene.Parts, part => part.Text == "\" a \": 1");
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Equal(2, svg.Descendants().Count(element => element.Name.LocalName == "text" && element.Value == "\"\""));
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "\" a \"");
    }
}
