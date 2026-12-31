using System.Numerics;
using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Venn;

[Collection(SerialImaging.Name)]
public sealed class VennConfigurationTests {
    private const string Body = "venn-beta\nset A[Alpha]: 10\nset B[Beta]: 8\nunion A,B: 3";
    private const string Single = "venn-beta\nset A[Alpha]: 10";
    private static IEnumerable<DiagramTheme> Themes => [DiagramTheme.Classic, DiagramTheme.Default];
    private static string Init(string settings, string body = Body) => "%%{init: {\"venn\": {" + settings + "}}}%%\n" + body;
    private static JsonDocument Corpus() => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", "venn-canvas.json")));
    private static (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, PixelCommand[] Circles) Arrange(string source, DiagramTheme theme, string? caption = null) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = theme });
        Assert.True(VennLayout.Arrange(document, options, caption, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        return (builder.Build(size.X, size.Y), builder, size, builder.Commands.Where(command => command.Kind == PixelCommandKind.StrokeEllipse).ToArray());
    }
    public static TheoryData<string, bool> ReferenceCases {
        get {
            var result = new TheoryData<string, bool>();
            using JsonDocument corpus = Corpus();
            foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray()) {
                foreach (bool crlf in new[] { false, true })
                    result.Add(entry.GetProperty("id").GetString()!, crlf);
            }

            return result;
        }
    }
    [Theory]
    [MemberData(nameof(ReferenceCases))]
    public void SourceCanvasAndTheme_MatchNativePreparationAndPreserveSyntax(string id, bool crlf) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            object[] before = Snapshot(document);
            (float Width, float Height, float Padding, bool Debug) canvas = VennConfiguration.VennCanvas(document);
            JsonElement expected = entry.GetProperty("expected");
            if (expected.ValueKind == JsonValueKind.Null) {
                Assert.Equal((800f, 450f, 15f, false), canvas);
            }
            else {
                Assert.Equal(expected.GetProperty("width").GetSingle(), canvas.Width);
                Assert.Equal(expected.GetProperty("height").GetSingle(), canvas.Height);
                Assert.Equal(expected.GetProperty("padding").GetSingle(), canvas.Padding);
            }
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
            if (entry.TryGetProperty("theme", out JsonElement name)) {
                string rootSource = "%%{init: {\"theme\":" + JsonSerializer.Serialize(name.GetString()) + "}}%%\n" + Body;
                PixelScene root = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(rootSource, options));
                Assert.Equal(SvgEncoder.EncodeToString(root, new RasterOptions()), SvgEncoder.EncodeToString(scene, new RasterOptions()));
            }
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Equal(before, Snapshot(document));
        }
    }
    private static object[] Snapshot(MermaidDocument document) {
        var rows = new List<object>();
        foreach (SyntaxNode node in document.Descendants<SyntaxNode>())
            rows.Add((node.Kind, node.Span, Parent: node.Parent.Index, Text: node.Text.ToString()));
        return rows.ToArray();
    }
    [Theory]
    [InlineData(400, 300, 135)]
    [InlineData(800, 240, 105)]
    [InlineData(300, 600, 135)]
    public void CanvasDimensions_FitTheActualCircleInsideThePaddedFrame(int width, int height, int radius) {
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, PixelCommand[] Circles) actual = Arrange(Init($"\"width\":{width},\"height\":{height}", Single), theme);
            PixelCommand circle = Assert.Single(actual.Circles);
            Assert.Equal(new Vector2(width / 2f, height / 2f), circle.A);
            Assert.Equal(new Vector2(radius), circle.B);
            Assert.Equal(new Vector2(width, height), actual.Size);
        }
    }
    /// <summary>
    /// On an authored canvas Mermaid 13 keeps the title at 32 px, centred 32s down in a row of 48s (s = width / 1600), and solves
    /// the circles below that row (diagram-venn layout.ts, metrics.ts); a title wider than the canvas, or a row too short for a
    /// 32 px line, widens and raises the drawing. The circles (centre x, y and radius) are 13.0.0's in Edge, the sizes its view boxes before
    /// it rounds them up (311 for 310.4).
    /// </summary>
    [Theory]
    [InlineData(400, 300, "Shared interests", 400, 310.4f, 140.9f, 166.4f, 125.9f)]
    [InlineData(800, 450, "Shared interests", 800, 452.4f, 307.05f, 239.4f, 198f)]
    [InlineData(1600, 900, "Shared interests", 1600, 900, 607.06f, 474f, 411f)]
    [InlineData(3200, 1000, "Shared interests", 3200, 1000, 1394.85f, 548f, 437f)]
    [InlineData(200, 150, "Shared interests", 233, 164.4f, 89.74f, 92.4f, 57f)]
    [InlineData(400, 300, "A rather long title for a small canvas here", 582, 310.4f, 231.68f, 166.4f, 125.9f)]
    public void TitleOnAnAuthoredCanvas_KeepsItsSizeAndReservesItsRow(int width, int height, string title, float drawnWidth, float drawnHeight,
        float x, float y, float radius) {
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, PixelCommand[] Circles) actual = Arrange(Init($"\"width\":{width},\"height\":{height}", Body.Replace("venn-beta", "venn-beta\ntitle " + title)), theme);
            Assert.Equal(drawnWidth, actual.Size.X, 0.6f);
            Assert.Equal(drawnHeight, actual.Size.Y, 0.6f);
            Assert.Equal(x, actual.Circles[0].A.X, 0.05f);
            Assert.Equal(y, actual.Circles[0].A.Y, 0.05f);
            Assert.Equal(radius, actual.Circles[0].B.X, 0.05f);
        }
    }
    [Fact]
    public void Padding_ShrinksCirclesWithoutChangingTheCanvasOrTheirCenters() {
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, PixelCommand[] Circles) first = Arrange(Init("\"width\":400,\"height\":300,\"padding\":20", Single), theme);
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, PixelCommand[] Circles) second = Arrange(Init("\"width\":400,\"height\":300,\"padding\":50", Single), theme);
            Assert.Equal(first.Size, second.Size);
            Assert.Equal(first.Circles[0].A, second.Circles[0].A);
            Assert.Equal(new Vector2(30), first.Circles[0].B - second.Circles[0].B);
            Assert.Equal(130, first.Circles[0].B.X);
        }
    }
    [Fact]
    public void ExcessivePadding_UsesTheSameFitAsZeroInsteadOfInvertingCircles() {
        foreach (DiagramTheme theme in Themes) {
            string Render(int padding) {
                return SvgEncoder.EncodeToString(Arrange(Init($"\"width\":400,\"height\":300,\"padding\":{padding}"), theme).Scene, new RasterOptions());
            }

            Assert.Equal(Render(0), Render(400));
            Assert.Equal(Render(0), Render(10000));
        }
    }
    [Fact]
    public void Resizing_PreservesSetAreaRatiosAndNormalizedOverlap() {
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, PixelCommand[] Circles) small = Arrange(Init("\"width\":400,\"height\":300"), theme);
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, PixelCommand[] Circles) large = Arrange(Init("\"width\":800,\"height\":600"), theme);
            Assert.Equal(2, small.Circles.Length);
            Assert.Equal(2, large.Circles.Length);
            Assert.InRange(MathF.Abs((small.Circles[0].B.X / small.Circles[1].B.X) - MathF.Sqrt(10f / 8)), 0, 0.001f);
            float first = Vector2.Distance(small.Circles[0].A, small.Circles[1].A) / small.Circles[0].B.X;
            float second = Vector2.Distance(large.Circles[0].A, large.Circles[1].A) / large.Circles[0].B.X;
            Assert.InRange(MathF.Abs(first - second), 0, 0.001f);
            Assert.True(first < 1 + (small.Circles[1].B.X / small.Circles[0].B.X));
            Assert.Contains(small.Scene.Parts, part => part.Id == "A,B");
        }
    }
    [Fact]
    public void TripleUnion_WithoutPairs_OverlapsEachPairAsMermaid() {
        // Mermaid 13 (v12 ensurePairwiseSubsets) adds each unwritten pair of a wide union at a quarter of the smaller set, so
        // the three circles overlap in pairs and the canvas stays near its 800 x 450 instead of growing around a sliver.
        const string source = "venn\n  set Desirable\n  set Feasible\n  set Viable\n  union Desirable,Feasible,Viable[\"Innovation\"]";
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, PixelCommand[] Circles) arranged = Arrange(source, theme);
            Assert.Equal(3, arranged.Circles.Length);
            for (int a = 0; a < 3; a++) {
                for (int b = a + 1; b < 3; b++)
                    Assert.True(Vector2.Distance(arranged.Circles[a].A, arranged.Circles[b].A) < (arranged.Circles[a].B.X + arranged.Circles[b].B.X) * 0.8f);
            }

            Assert.InRange(arranged.Size.X, 0, 1000);
            Assert.InRange(arranged.Size.Y, 0, 1000);
            // The added pairs lay out only: no part, no label.
            Assert.Equal(["Desirable", "Feasible", "Viable", "Desirable,Feasible,Viable"],
                arranged.Scene.Parts.Where(part => part.Kind == ScenePartKind.Group).Select(part => part.Id));
        }
    }
    [Theory]
    [InlineData(101, 2, false)]
    [InlineData(401, 1, true)]
    public void HugeSize_IsDrawnUnlessItsSquareOverflows(int digits, int circles, bool warns) {
        // Mermaid 13 e2e venn/nightly-check/layout/{huge,too-large}-size (D417): a 101-digit size is drawn, the other set a
        // speck; a 401-digit one is laid out as 0, not drawn, with a warning. Neither fails the diagram.
        string source = "venn-beta\n  set A:1" + new string('0', digits - 1) + "\n  set B:1";
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = theme });
            Assert.True(VennLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
            Assert.True(float.IsFinite(size.X) && float.IsFinite(size.Y) && size.X < 2000 && size.Y < 2000);
            PixelCommand[] drawn = builder.Commands.Where(command => command.Kind == PixelCommandKind.StrokeEllipse).ToArray();
            Assert.Equal(circles, drawn.Length);
            Assert.All(drawn, circle => Assert.True(float.IsFinite(circle.A.X) && float.IsFinite(circle.B.X) && circle.B.X > 0));
            if (circles == 2)
                Assert.True(drawn[0].B.X > drawn[1].B.X * 4);
            Assert.Equal(warns, document.Diagnostics.ToArray().Any(diagnostic => diagnostic.Code == DiagnosticCode.ValueOutOfRange));
        }
    }
    public static TheoryData<string, string> InvalidMetrics {
        get {
            var data = new TheoryData<string, string>();
            foreach (string key in new[] { "width", "height", "padding" }) {
                foreach (string value in new[] { "-1", "true", "false", "\"wide\"", "\"NaN\"", "\"Infinity\"", "10001", "[]", "{}", "\"\"" })
                    data.Add(key, value);
            }

            data.Add("width", "0");
            data.Add("height", "0");
            return data;
        }
    }
    [Theory]
    [MemberData(nameof(InvalidMetrics))]
    public void InvalidMetrics_WarnOnceAndRetainTheAppearanceDefault(string key, string value) {
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(Init("\"" + key + "\":" + value));
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            string baseline = SvgEncoder.EncodeToString(MermaidDiagram.Arrange(Body, options), new RasterOptions());
            for (int repeat = 0; repeat < 2; repeat++) {
                PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                Assert.Equal(baseline, SvgEncoder.EncodeToString(scene, new RasterOptions()));
                Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
                Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
                Assert.Contains(value, document.Text(warning.Span).ToString());
            }
        }
    }
    [Theory]
    [InlineData("true")]
    [InlineData("[]")]
    [InlineData("{}")]
    public void InvalidScopedTheme_WarnsOnceAndKeepsTheRootTheme(string value) {
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            string source = "%%{init: {\"theme\":\"forest\",\"venn\":{\"theme\":" + value + "}}}%%\n" + Body;
            MermaidDocument document = context.ParseReused(source);
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            string baseline = SvgEncoder.EncodeToString(MermaidDiagram.Arrange("%%{init: {\"theme\":\"forest\"}}%%\n" + Body, options), new RasterOptions());
            for (int repeat = 0; repeat < 2; repeat++) {
                PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                Assert.Equal(baseline, SvgEncoder.EncodeToString(scene, new RasterOptions()));
                Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
                Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
                Assert.Contains(value, document.Text(warning.Span).ToString());
            }
        }
    }
    [Fact]
    public void NormalizedCircleGeometry_MatchesTheIndependentNativeSolve() {
        using JsonDocument corpus = Corpus();
        JsonElement entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == "square");
        JsonElement[] expected = entry.GetProperty("circles").EnumerateArray().ToArray();
        static Vector2 Center(JsonElement circle) {
            return new(circle.GetProperty("center")[0].GetSingle(), circle.GetProperty("center")[1].GetSingle());
        }

        float radius = expected[0].GetProperty("radius").GetSingle();
        float ratio = radius / expected[1].GetProperty("radius").GetSingle();
        float distance = Vector2.Distance(Center(expected[0]), Center(expected[1])) / radius;
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, PixelCommand[] Circles) actual = Arrange(entry.GetProperty("source").GetString()!, theme);
            Assert.InRange(MathF.Abs((actual.Circles[0].B.X / actual.Circles[1].B.X) - ratio), 0, 0.003f);
            Assert.InRange(MathF.Abs((Vector2.Distance(actual.Circles[0].A, actual.Circles[1].A) / actual.Circles[0].B.X) - distance), 0, 0.003f);
        }
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ZeroSizedSetsAndIntersections_DoNotInventVisibleAreas(bool modern) {
        DiagramTheme theme = modern ? DiagramTheme.Default : DiagramTheme.Classic;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("venn-beta\nset A: 0\nset B: 10");
        object[] before = Snapshot(document);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
        XNamespace ns = "http://www.w3.org/2000/svg";
        var root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Equal("B", Assert.Single(root.Descendants(ns + "text")).Value);
        XElement circle = Assert.Single(root.Descendants().Where(element => element.Name.LocalName is "ellipse" or "circle"));
        Assert.InRange(float.Parse((circle.Attribute("r") ?? circle.Attribute("rx"))!.Value, System.Globalization.CultureInfo.InvariantCulture), 1, 300);
        Assert.Equal(before, Snapshot(document));
        Assert.Empty(document.Diagnostics.ToArray());
        PixelScene empty = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("venn-beta\nset A: 0\nset B: 0", new PixelLayoutOptions { DefaultTheme = theme }));
        var blank = XDocument.Parse(SvgEncoder.EncodeToString(empty, new RasterOptions()));
        Assert.Empty(blank.Descendants(ns + "text"));
        Assert.Empty(blank.Descendants(ns + "ellipse"));
        Assert.Empty(blank.Descendants(ns + "circle"));
        Assert.Empty(blank.Descendants(ns + "polygon"));
        PixelScene titled = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Init("\"width\":200,\"height\":100", "venn-beta\ntitle Empty sets\nset A: 0"), new PixelLayoutOptions { DefaultTheme = theme }));
        var heading = XDocument.Parse(SvgEncoder.EncodeToString(titled, new RasterOptions()));
        Assert.Equal("Empty sets", Assert.Single(heading.Descendants(ns + "text")).Value);
        Assert.Empty(heading.Descendants(ns + "ellipse"));
        Assert.Empty(heading.Descendants(ns + "circle"));
        PixelScene intersection = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("venn-beta\nset A: 10\nset B: 10\nunion A,B: 0\ntext A,B \"Shared\"", new PixelLayoutOptions { DefaultTheme = theme }));
        var separate = XDocument.Parse(SvgEncoder.EncodeToString(intersection, new RasterOptions()));
        Assert.Equal(2, separate.Descendants().Count(element => element.Name.LocalName is "ellipse" or "circle"));
        Assert.DoesNotContain(separate.Descendants(ns + "text"), label => label.Value == "Shared");
    }
    [Theory]
    [InlineData(2, false)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(3, true)]
    public void RenderedLabels_StayInsideTheirSetsAndOutsideUnrelatedSets(int count, bool configured) {
        string body = count == 2 ? Body + "\ntext A,B \"AB\"" : "venn-beta\nset A[Alpha]: 10\nset B[Beta]: 10\nset C[Gamma]: 10\nunion A,B: 3\nunion A,C: 3\nunion B,C: 3\nunion A,B,C: 1\ntext A,B \"AB\"\ntext A,C \"AC\"\ntext B,C \"BC\"\ntext A,B,C \"ABC\"";
        var membership = new Dictionary<string, int[]> { ["Alpha"] = [0], ["Beta"] = [1], ["AB"] = [0, 1] };
        if (count == 3) {
            membership["Gamma"] = [2];
            membership["AC"] = [0, 2];
            membership["BC"] = [1, 2];
            membership["ABC"] = [0, 1, 2];
        }
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, PixelCommand[] Circles) actual = Arrange(configured ? Init("\"width\":160,\"height\":120", body) : body, theme);
            Assert.Equal(count, actual.Circles.Length);
            foreach (KeyValuePair<string, int[]> pair in membership) {
                GeometryLabel label = Assert.Single(actual.Builder.Labels, label => label.Value == pair.Key);
                Vector2 min = new(label.Left, label.Y - (label.LineHeight / 2)), max = new(label.Left + label.Width, label.Y + (label.LineHeight / 2));
                for (int i = 0; i < count; i++) {
                    PixelCommand circle = actual.Circles[i];
                    if (pair.Value.Contains(i)) {
                        foreach (Vector2 corner in new[] { min, max, new Vector2(min.X, max.Y), new Vector2(max.X, min.Y) })
                            Assert.True(Vector2.Distance(corner, circle.A) <= circle.B.X - 1.5f);
                    }
                    else {
                        Assert.True(Vector2.Distance(Vector2.Clamp(circle.A, min, max), circle.A) >= circle.B.X + 1.5f);
                    }
                }
            }
            Assert.DoesNotContain(actual.Builder.Commands, command => command.Kind == PixelCommandKind.StrokeLine);
        }
    }
    [Fact]
    public void SourceThemeOptOut_KeepsHostColorsWhileStillApplyingGeometry() {
        foreach (DiagramTheme theme in Themes) {
            foreach (string name in new[] { "dark", "ocean" }) {
                using var context = new MermaidParserContext();
                MermaidDocument document = context.ParseReused(Init("\"width\":400,\"height\":300,\"theme\":\"" + name + "\""));
                var options = new PixelLayoutOptions { Theme = theme };
                PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                PixelScene baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Init("\"width\":400,\"height\":300"), options));
                Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
                Assert.Empty(document.Diagnostics.ToArray());
            }
        }
    }
    [Fact]
    public void MixedInvalidMetrics_KeepTheValidSiblingAndItsDefaultedFit() {
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(Init("\"width\":400,\"padding\":\"wide\""));
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
            PixelScene baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Init("\"width\":400"), options));
            Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
            Assert.Single(document.Diagnostics.ToArray());
        }
    }
    // Circles as 13.0.0 draws them (docs/syntax/venn.md, parser/venn.spec.ts, four-sets-many-overlaps), left to right.
    [Theory]
    [InlineData("set Desirable\nset Feasible\nset Viable\nunion Desirable,Feasible,Viable[Innovation]", "314.3,299.3 135.7; 400,150.7 135.7; 485.7,299.3 135.7")]
    [InlineData("set A[Alpha]: 20\nset B[Beta]: 12\nunion A,B[AB]: 3", "294.2,225 210; 553.1,225 162.7")]
    [InlineData("set A\nset B:20\nset C:3", "291.5,164.2 149.2; 291.5,377.2 57.8; 552.2,164.2 105.5")]
    public void Circles_StandWhereTheReferenceSolverPutsThem(string body, string expected) {
        IEnumerable<string> circles = Arrange("venn-beta\n" + body, DiagramTheme.Default).Circles.OrderBy(circle => MathF.Round(circle.A.X)).ThenBy(circle => circle.A.Y)
            .Select(circle => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{MathF.Round(circle.A.X, 1)},{MathF.Round(circle.A.Y, 1)} {MathF.Round(circle.B.X, 1)}"));
        Assert.Equal(expected, string.Join("; ", circles));
    }
    // 200 unions of up to 32 sets: the solver takes fewer steps, not more time.
    [Fact, Trait("Category", "Bounded")]
    public async Task WideUnions_StayBounded() {
        var source = new System.Text.StringBuilder("venn-beta\n");
        for (int i = 0; i < 32; i++)
            source.Append("set s").Append(i).Append('\n');
        for (int i = 0; i < 200; i++)
            source.Append("union ").AppendJoin(',', Enumerable.Range(0, 32).Where(set => set != i % 32 && set != (i / 32) + 8).Select(set => "s" + set)).Append('\n');
        PixelScene drawn = await Task.Run(() => MermaidDiagram.Arrange(source.ToString(), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })).WaitAsync(TimeSpan.FromSeconds(30));
        Assert.IsType<PixelScene>(drawn);
    }
    [Fact]
    public void UseDebugLayout_DrawsTheInnerCirclesAndCells() {
        const string body = "venn-beta\nset A[Alpha]: 20\n  text A1[React]\n  text A2[Design]\n  text A3[More]\nset B: 12\nunion A,B[AB]: 3";
        static int Dashed(string source) {
            return Arrange(source, DiagramTheme.Default).Builder.Commands.Count(command => command.Pattern is not null);
        }

        Assert.Equal(0, Dashed(body));
        Assert.Equal(4, Dashed(Init("\"useDebugLayout\":true", body)));
        Assert.Equal(0, Dashed(Init("\"useDebugLayout\":\"true\"", body)));
    }
    [Fact]
    public void Style_ColorsATextNodeByItsId() {
        RecordBuffer<GeometryLabel> labels = Arrange("venn-beta\nset A\n  text a1[Node]\nstyle a1 color:red", DiagramTheme.Default).Builder.Labels;
        Assert.Equal(0xff0000, labels.Single(label => label.Value == "Node").Color);
        Assert.NotEqual(0xff0000, labels.Single(label => label.Value == "A").Color);
    }
    [Fact]
    public void Style_KeepsAColorsAlpha() {
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, PixelCommand[] Circles) arranged = Arrange("venn-beta\nset A\nstyle A fill:rgba(255, 0, 128, 0.5)", DiagramTheme.Default);
        Assert.Contains(arranged.Builder.Commands, command => command is { Kind: PixelCommandKind.FillPolygon, Ink: { Rgb: 0xff0080, Alpha: 13 } });
        Assert.Equal((byte)128, arranged.Builder.Labels.Single().Color.Alpha);
    }
    [Fact]
    public void TinyCanvasAndLongText_KeepAllLinesInsideAndSeparate() {
        const string body = "venn-beta\nset A[Alpha team with extensive context]: 10\n  text \"Research and learning\"\nset B[Beta team with equally long detail]: 8\n  text \"Practice and delivery\"\nunion A,B: 3\ntext A,B \"Common interests of both groups\"";
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, PixelCommand[] Circles) actual = Arrange(Init("\"width\":1,\"height\":1", body), theme, "Shared interests\nAcross multiple teams");
            Assert.True(actual.Size.X >= 128);
            Assert.True(actual.Size.Y >= 128);
            foreach (string word in new[] { "Alpha", "Beta", "Research", "Practice", "Common", "Across" })
                Assert.Contains(actual.Builder.Labels, label => label.Value.Contains(word, StringComparison.Ordinal));
            Assert.Contains(actual.Builder.Labels, label => label.Value.Contains("Alpha team", StringComparison.Ordinal));
            GeometryLabel[] labels = actual.Builder.Labels.ToArray();
            Assert.All(labels, label => {
                Assert.InRange(label.Left, -0.01f, actual.Size.X);
                Assert.InRange(label.Left + label.Width, 0, actual.Size.X + 0.01f);
                Assert.InRange(label.Y - (label.LineHeight / 2), -0.01f, actual.Size.Y);
                Assert.InRange(label.Y + (label.LineHeight / 2), 0, actual.Size.Y + 0.01f);
            });
            for (int i = 0; i < labels.Length; i++) {
                for (int j = i + 1; j < labels.Length; j++) {
                    float x = MathF.Min(labels[i].Left + labels[i].Width, labels[j].Left + labels[j].Width) - MathF.Max(labels[i].Left, labels[j].Left);
                    float y = ((labels[i].LineHeight + labels[j].LineHeight) / 2) - MathF.Abs(labels[i].Y - labels[j].Y);
                    Assert.False(x > 0.01f && y > 0.01f);
                }
            }

            Assert.DoesNotContain(actual.Builder.Commands, command => command.Kind == PixelCommandKind.StrokeLine);
        }
    }
    [Theory]
    [InlineData(400, 300)]
    [InlineData(300, 400)]
    public void ZeroPadding_ContainsStyledStrokeInk(int width, int height) {
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, PixelCommand[] Circles) actual = Arrange(Init($"\"width\":{width},\"height\":{height},\"padding\":0", Single + "\nstyle A stroke-width:20"), theme);
            PixelCommand circle = Assert.Single(actual.Circles);
            float stroke = circle.Width / PixelScene.LinePixel;
            Assert.Equal(20, stroke, 0.01f);
            Assert.InRange(circle.A.X - circle.B.X - (stroke / 2), -0.01f, actual.Size.X);
            Assert.InRange(circle.A.X + circle.B.X + (stroke / 2), 0, actual.Size.X + 0.01f);
            Assert.InRange(circle.A.Y - circle.B.Y - (stroke / 2), -0.01f, actual.Size.Y);
            Assert.InRange(circle.A.Y + circle.B.Y + (stroke / 2), 0, actual.Size.Y + 0.01f);
        }
    }
    [Fact]
    public void MaximumCanvasMetrics_AreAcceptedWithoutRasterAllocation() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"width\":10000,\"height\":10000,\"padding\":10000"));
        (float Width, float Height, float Padding, bool Debug) canvas = VennConfiguration.VennCanvas(document);
        Assert.Equal((10000f, 10000f, 10000f, false), canvas);
        Assert.Empty(document.Diagnostics.ToArray());
    }
    [Fact]
    public void ConfiguredExports_KeepSetLabelsOverlapAndCpuInk() {
        using JsonDocument corpus = Corpus();
        foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray()) {
            foreach (DiagramTheme theme in Themes) {
                PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(entry.GetProperty("source").GetString()!, new PixelLayoutOptions { DefaultTheme = theme }));
                string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
                _ = XDocument.Parse(svg);
                Assert.Contains("Alpha", svg);
                Assert.Contains("Beta", svg);
                Assert.Contains(scene.Parts, part => part.Id == "A,B");
                var raster = new RgbaRaster();
                scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
                Assert.InRange(raster.Width, 1, 8192);
                Assert.InRange(raster.Height, 1, 8192);
                ReadOnlySpan<byte> pixels = raster.Pixels.Span;
                bool ink = false;
                for (int i = 4; i < pixels.Length && !ink; i += 4)
                    ink = !pixels.Slice(i, 4).SequenceEqual(pixels[..4]);
                Assert.True(ink);
            }
        }
    }

    /// <summary><c>union A,A</c> is the set A itself: A keeps its name and label, as Mermaid 13 draws them.</summary>
    [Fact]
    public void UnionOfASetWithItself_LeavesTheSet() {
        PixelScene? scene = MermaidDiagram.Arrange("venn-beta\n  set A\n  union A,A");
        Assert.NotNull(scene);
        ScenePart area = Assert.Single(scene.Parts, static part => part.Kind == ScenePartKind.Group);
        Assert.Equal(("A", "A"), (area.Id, area.Text));
    }
}
