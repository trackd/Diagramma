using System.Numerics;
using System.Text.Json;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

[Collection(SerialImaging.Name)]
public sealed class SequenceTypographyConfigurationTests {
    private const string Body = "sequenceDiagram\ntitle Font review\nparticipant A as Request client\nparticipant B as Processing service\nA->>B: Request record\nNote over A,B: Waiting for response\nloop Retry request\nB-->>A: Return record\nend";
    private static IEnumerable<DiagramTheme> Themes => [DiagramTheme.Classic, DiagramTheme.Default];
    private static JsonDocument Corpus() => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", "sequence-fonts.json")));
    private static string Init(string settings, string body = Body) => "%%{init: {" + settings + "}}%%\n" + body;
    private static (SequencePixelLayout Chart, PixelScene Scene, GeometryLabel[] Labels) Arrange(string source, DiagramTheme theme, ILabelFontResolver? resolver = null) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = theme, FontResolver = resolver });
        Assert.True(SequencePixelLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size, out SequencePixelLayout? chart));
        Assert.Empty(document.Diagnostics.ToArray());
        return (chart, builder.Build(size.X, size.Y), builder.Labels.ToArray());
    }
    private sealed class HostFace : ILabelFontFace, ILabelFontResolver {
        internal readonly List<string> Requests = [];
        internal int RasterCalls;
        public string Family => "Host Sequence Sans";
        public ILabelFontFace? Resolve(string family, LabelFontKind fallbackKind) {
            Requests.Add(family);
            return family == Family || family == LabelFont.SansFamily ? this : null;
        }
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) => text.Length * size * ((decoration & LabelDecoration.Bold) != 0 ? 0.7f : 0.6f);
        public LabelInkBounds GetInkBounds(in GeometryLabel label) =>
            new(new(label.Left, label.Y - (label.FontSize / 2)), new(label.Left + label.Width, label.Y + (label.FontSize / 2)));
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) {
            RasterCalls++;
            int left = Math.Clamp((int)MathF.Ceiling(label.Left), 0, width);
            int right = Math.Clamp((int)MathF.Floor(label.Left + label.Width), left, width);
            int top = Math.Clamp((int)MathF.Ceiling(label.Y - (label.FontSize / 2)), 0, height);
            int bottom = Math.Clamp((int)MathF.Floor(label.Y + (label.FontSize / 2)), top, height);
            for (int y = top; y < bottom; y++)
                coverage.Slice((y * width) + left, right - left).Fill(255);
        }
    }
    private sealed class SizeResolver : IThemeValueResolver {
        internal SourceSpan Span;
        public bool TryResolve(string name, string value, SourceSpan span, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? resolved) {
            resolved = "36px";
            if (name != "fontSize" || value != "var(--sequence-size)")
                return false;
            Span = span;
            return true;
        }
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
    public void SourceTypography_MatchesNativeRenderedFontsAndPreservesSyntax(string id, bool crlf) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            object[] before = Snapshot(document);
            LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = theme });
            LabelFont fallback = options.Font with { Size = options.Theme?.ReduxColorSlots == true ? options.Font.Size * 0.875f : options.Font.Size };
            SequenceConfiguration.SequenceFonts fonts = SequenceConfiguration.SequenceTypography(document, options, fallback);
            var actual = new Dictionary<string, (LabelFont Font, bool Bold)> {
                ["actor"] = (fonts.Actor, fonts.ActorBold),
                ["message"] = (fonts.Message, fonts.MessageBold),
                ["note"] = (fonts.Note, fonts.NoteBold),
                ["title"] = (fonts.Title, false),
            };
            foreach (JsonElement role in entry.GetProperty("sizes").EnumerateArray())
                Assert.InRange(MathF.Abs(entry.GetProperty("native").GetProperty(role.GetString()!).GetProperty("size").GetSingle() - actual[role.GetString()!].Font.Size), 0, 0.02f);
            foreach (JsonElement role in entry.GetProperty("families").EnumerateArray()) {
                string family = entry.GetProperty("native").GetProperty(role.GetString()!).GetProperty("family").GetString()!;
                Assert.Equal(family == "monospace" ? LabelFontKind.Monospace : LabelFontKind.Sans, actual[role.GetString()!].Font.Kind);
            }
            foreach (JsonElement role in entry.GetProperty("weights").EnumerateArray())
                Assert.Equal(entry.GetProperty("native").GetProperty(role.GetString()!).GetProperty("weight").GetInt32() >= 600, actual[role.GetString()!].Bold);
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Equal(before, Snapshot(document));
            Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
            Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
            Assert.Single(scene.Parts.Where(part => part.Kind == ScenePartKind.Note));
        }
    }
    private static object[] Snapshot(MermaidDocument document) {
        var rows = new List<object>();
        foreach (SyntaxNode node in document.Descendants<SyntaxNode>())
            rows.Add((node.Kind, node.Span, Parent: node.Parent.Index, Text: node.Text.ToString()));
        return rows.ToArray();
    }
    [Fact]
    public void RoleFonts_ReachMeasurementsWrappingAndActualPaint() {
        const string body = "sequenceDiagram\nparticipant A as wrap: Request client with several names\nparticipant B\nA->>B: wrap: Request a record using several identifying fields\nNote over A,B: wrap: Waiting for the response from storage";
        const string settings = "\"sequence\":{\"width\":150,\"wrapPadding\":15,\"actorFontSize\":24,\"actorFontWeight\":700,\"messageFontSize\":30,\"messageFontFamily\":\"monospace\",\"messageFontWeight\":700,\"noteFontSize\":20}";
        foreach (DiagramTheme theme in Themes) {
            (SequencePixelLayout? chart, PixelScene _, GeometryLabel[]? labels) = Arrange(Init(settings, body), theme);
            Assert.True(chart.Columns[0].Text.Lines.Count > 1);
            Assert.All(chart.Columns[0].Text.Lines.ToArray(), line => Assert.Equal(chart.Columns[0].Text.Font.Measure(line.Text, true), line.Width, 2));
            SequencePixelLayout.Item message = chart.Items.Single(item => item.Kind == SequencePixelLayout.ItemKind.Message);
            SequencePixelLayout.Item note = chart.Items.Single(item => item.Kind == SequencePixelLayout.ItemKind.Note);
            Assert.True(message.Text!.Lines.Count > 1);
            Assert.True(note.Text!.Lines.Count > 1);
            Assert.Equal(24, chart.Columns[0].Text.Font.Size);
            Assert.Equal(30, message.Text.Font.Size);
            Assert.Equal(LabelFontKind.Monospace, message.Text.Font.Kind);
            Assert.Equal(20, note.Text.Font.Size);
            foreach ((string Text, float Width) line in message.Text.Lines) {
                Assert.Equal(message.Text.Font.Measure(line.Text, true), line.Width, 2);
                GeometryLabel painted = Assert.Single(labels.Where(label => label.Value == line.Text && label.FontSize == 30));
                Assert.Equal(30, painted.FontSize);
                Assert.True(painted.Decoration.HasFlag(LabelDecoration.Bold));
                Assert.Contains("Liberation Mono", painted.FontFamily);
                Assert.Equal(line.Width, painted.Width);
            }
            foreach ((string Text, float Width) line in chart.Columns[0].Text.Lines)
                Assert.All(labels.Where(label => label.Value == line.Text), label => Assert.True(label.Decoration.HasFlag(LabelDecoration.Bold)));
            foreach ((string Text, float Width) line in note.Text.Lines)
                Assert.Equal(20, Assert.Single(labels.Where(label => label.Value == line.Text && label.FontSize == 20)).FontSize);
        }
    }
    [Fact]
    public void SourceFamilies_UseOneHostFaceForSvgMeasurementAndCpuRaster() {
        foreach (DiagramTheme theme in Themes) {
            var face = new HostFace();
            (SequencePixelLayout? chart, PixelScene? scene, GeometryLabel[]? labels) = Arrange(Init("\"fontFamily\":\"Host Sequence Sans\",\"fontSize\":24"), theme, face);
            Assert.Equal([face.Family], face.Requests);
            Assert.All(labels, label => Assert.Same(face, label.FontFace));
            Assert.All(chart.Columns[0].Text.Lines.ToArray(), line => Assert.Equal(face.Measure(line.Text, 24, LabelDecoration.None), line.Width, 2));
            Assert.Contains(face.Family, FlatSvg.EncodeToString(scene, new RasterOptions()));
            scene.Rasterize(new RgbaRaster(), new RasterOptions { Labels = RasterLabels.Bake });
            Assert.True(face.RasterCalls >= labels.Length);
        }
    }
    [Fact]
    public void ScopedFamilies_SelectIndependentMeasurementAndPaintForEveryRole() {
        foreach (DiagramTheme theme in Themes) {
            (SequencePixelLayout? chart, PixelScene _, GeometryLabel[]? labels) = Arrange(Init("\"fontSize\":24,\"sequence\":{\"actorFontFamily\":\"monospace\",\"messageFontFamily\":\"Arial\",\"noteFontFamily\":\"monospace\"}"), theme);
            Assert.All(chart.Columns, column => Assert.Equal(LabelFontKind.Monospace, column.Text.Font.Kind));
            SequencePixelLayout.Item message = chart.Items.First(item => item.Kind == SequencePixelLayout.ItemKind.Message);
            SequencePixelLayout.Item note = chart.Items.Single(item => item.Kind == SequencePixelLayout.ItemKind.Note);
            Assert.Equal(LabelFontKind.Sans, message.Text!.Font.Kind);
            Assert.Equal(LabelFontKind.Monospace, note.Text!.Font.Kind);
            foreach ((string Text, float Width) line in chart.Columns[0].Text.Lines.ToArray().Concat(note.Text.Lines.ToArray()))
                Assert.All(labels.Where(label => label.Value == line.Text), label => Assert.Contains("Liberation Mono", label.FontFamily));
            foreach ((string Text, float Width) line in message.Text.Lines)
                Assert.Contains("Liberation Sans", Assert.Single(labels.Where(label => label.Value == line.Text)).FontFamily);
        }
    }
    [Fact]
    public void HostResolver_AlsoAppliesWhenSourceThemeIsDisabled() {
        var face = new HostFace();
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"fontFamily\":\"Missing\",\"sequence\":{\"actorFontSize\":false}"));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { FontResolver = face, Theme = DiagramTheme.Default }));
        Assert.Equal([LabelFont.SansFamily], face.Requests);
        Assert.Contains(face.Family, FlatSvg.EncodeToString(scene, new RasterOptions()));
        scene.Rasterize(new RgbaRaster(), new RasterOptions { Labels = RasterLabels.Bake });
        Assert.True(face.RasterCalls > 0);
        Assert.Empty(document.Diagnostics.ToArray());
    }
    [Fact]
    public void MessageFonts_AlsoMeasureAndPaintFrameAndGroupLabels() {
        const string body = "sequenceDiagram\nbox Service group\nparticipant A\nparticipant B\nend\nloop Frame<br/>heading\nA->>B: Request\nend";
        foreach (DiagramTheme theme in Themes) {
            (SequencePixelLayout? chart, PixelScene _, GeometryLabel[]? labels) = Arrange(Init("\"sequence\":{\"messageFontSize\":32,\"messageFontWeight\":700}", body), theme);
            SequencePixelLayout.Frame frame = Assert.Single(chart.Frames);
            Assert.All(labels.Where(label => !new[] { "A", "B" }.Contains(label.Value)), label => {
                Assert.Equal(32, label.FontSize);
                Assert.True(label.Decoration.HasFlag(LabelDecoration.Bold));
            });
            foreach (GeometryLabel label in labels.Where(label => label.Value is "loop" or "Frame" or "heading" or "[Frame" or "heading]")) {
                Assert.True(label.Left >= frame.Left - 0.01f);
                Assert.True(label.Left + label.Width <= frame.Right + 0.01f);
                Assert.True(label.Y - (label.LineHeight / 2) >= frame.Top - 0.01f);
                Assert.True(label.Y + (label.LineHeight / 2) <= frame.Bottom + 0.01f);
            }
            SequencePixelLayout.Item request = chart.Items.Single(item => item.Kind == SequencePixelLayout.ItemKind.Message);
            Assert.True(request.Min.Y >= frame.Top + frame.Label!.Size.Y);
        }
    }
    [Theory]
    [InlineData("0")]
    [InlineData("257")]
    [InlineData("true")]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("\"2vw\"")]
    public void InvalidRootFontSize_WarnsOnceAndPreservesHostFont(string value) {
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(Init("\"fontSize\":" + value));
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            string baseline = FlatSvg.EncodeToString(MermaidDiagram.Arrange(Body, options), new RasterOptions());
            for (int repeat = 0; repeat < 2; repeat++) {
                PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                Assert.Equal(baseline, FlatSvg.EncodeToString(scene, new RasterOptions()));
                Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
                Assert.Contains(value, document.Text(warning.Span).ToString());
            }
        }
    }
    [Fact]
    public void ThemeSizeResolver_KeepsOriginalSpanAndFeedsEveryRole() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"themeVariables\":{\"fontSize\":\"var(--sequence-size)\"}"));
        var resolver = new SizeResolver();
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { ThemeValueResolver = resolver });
        SequenceConfiguration.SequenceFonts fonts = SequenceConfiguration.SequenceTypography(document, options, options.Font);
        Assert.All(new[] { fonts.Actor, fonts.Message, fonts.Note, fonts.Title }, font => Assert.Equal(36, font.Size));
        Assert.Equal("\"var(--sequence-size)\"", document.Text(resolver.Span).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }
    [Fact]
    public void MissingFamily_IsNamedAndTheHostFaceStillDrawsIt() {
        // Mermaid 13 writes the family it is given; the host face measures and draws it, so only the SVG's name changes.
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(Init("\"sequence\":{\"noteFontFamily\":\"Missing Sequence Font\"}"));
            var face = new HostFace();
            var options = new PixelLayoutOptions { DefaultTheme = theme, Font = new LabelFont { Face = face } };
            string baseline = FlatSvg.EncodeToString(MermaidDiagram.Arrange(Body, options), new RasterOptions());
            for (int repeat = 0; repeat < 2; repeat++) {
                PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
                Assert.Contains("font-family=\"Missing Sequence Font, Host Sequence Sans\"", svg, StringComparison.Ordinal);
                Assert.Equal(baseline, svg.Replace("Missing Sequence Font, Host Sequence Sans", "Host Sequence Sans", StringComparison.Ordinal));
                Assert.Empty(document.Diagnostics.ToArray());
            }
        }
    }

    [Theory]
    [InlineData("messageFontFamily", "Georgia", "Georgia, " + LabelFont.SansStack)]
    [InlineData("actorFontFamily", "Times New Roman", "Times New Roman, " + LabelFont.SansStack)]
    [InlineData("noteFontFamily", "Georgia, \\\"Courier New\\\"", "Georgia, \"Courier New\", " + LabelFont.MonospaceStack)]
    public void UnknownFamily_IsNamedInTheSvgAndMeasuredByItsFirstTable(string key, string value, string written) {
        // Mermaid 13 writes the authored family and measures with the first family in it that has a table
        // (core/src/text/table.ts), else the default one.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"sequence\":{\"" + key + "\":\"" + value + "\"}"));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Contains("font-family=\"" + System.Security.SecurityElement.Escape(written).Replace("&apos;", "'", StringComparison.Ordinal) + "\"",
            FlatSvg.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
        Assert.Empty(document.Diagnostics.ToArray());
    }
    public static TheoryData<string, string> InvalidValues {
        get {
            var data = new TheoryData<string, string>();
            foreach (string key in new[] { "actorFontSize", "messageFontSize", "noteFontSize" }) {
                foreach (string value in new[] { "0", "-1", "257", "true", "\"16.\"", "\"2vw\"", "{}", "[]" })
                    data.Add(key, value);
            }

            foreach (string key in new[] { "actorFontWeight", "messageFontWeight", "noteFontWeight" }) {
                foreach (string value in new[] { "0", "-1", "1001", "true", "\"heavy\"", "{}", "[]" })
                    data.Add(key, value);
            }

            foreach (string key in new[] { "actorFontFamily", "messageFontFamily", "noteFontFamily" }) {
                foreach (string value in new[] { "\"\"", "true", "{}", "[]" })
                    data.Add(key, value);
            }

            return data;
        }
    }
    [Theory]
    [MemberData(nameof(InvalidValues))]
    public void InvalidTypography_WarnsOnceAndRetainsFallback(string key, string value) {
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(Init("\"sequence\":{\"" + key + "\":" + value + "}"));
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            string baseline = FlatSvg.EncodeToString(MermaidDiagram.Arrange(Body, options), new RasterOptions());
            for (int repeat = 0; repeat < 2; repeat++) {
                PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                Assert.Equal(baseline, FlatSvg.EncodeToString(scene, new RasterOptions()));
                Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
                Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
                Assert.Contains(value, document.Text(warning.Span).ToString());
            }
        }
    }
    [Theory]
    [InlineData(1)]
    [InlineData(256)]
    public void FontSizeBoundaries_AreAcceptedBeforeLayout(float size) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init($"\"sequence\":{{\"actorFontSize\":{size},\"messageFontSize\":{size},\"noteFontSize\":{size}}}"));
        var options = new PixelLayoutOptions();
        SequenceConfiguration.SequenceFonts fonts = SequenceConfiguration.SequenceTypography(document, options, options.Font);
        Assert.All(new[] { fonts.Actor, fonts.Message, fonts.Note }, font => Assert.Equal(size, font.Size));
        Assert.Empty(document.Diagnostics.ToArray());
    }
    [Fact]
    public void IntermediateWeights_UseAnExplicitNormalBoldApproximation() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"sequence\":{\"actorFontWeight\":500,\"messageFontWeight\":600,\"noteFontWeight\":800}"));
        var options = new PixelLayoutOptions();
        SequenceConfiguration.SequenceFonts fonts = SequenceConfiguration.SequenceTypography(document, options, options.Font);
        Assert.False(fonts.ActorBold);
        Assert.True(fonts.MessageBold);
        Assert.True(fonts.NoteBold);
        Assert.Equal(3, document.Diagnostics.Length);
        _ = SequenceConfiguration.SequenceTypography(document, options, options.Font);
        Assert.Equal(3, document.Diagnostics.Length);
    }
    [Fact]
    public void SourceThemeOptOut_PreservesHostTypographyAndIgnoresInvalidValues() {
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(Init("\"fontSize\":30,\"fontFamily\":\"Missing\",\"sequence\":{\"actorFontSize\":99,\"messageFontWeight\":true,\"noteFontSize\":false}"));
            var options = new PixelLayoutOptions { Theme = theme, Font = new LabelFont { Size = 20, Kind = LabelFontKind.Monospace } };
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
            PixelScene baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Body, options));
            Assert.Equal(FlatSvg.EncodeToString(baseline, new RasterOptions()), FlatSvg.EncodeToString(scene, new RasterOptions()));
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }
    [Fact]
    public void ConfiguredTypography_KeepsTextSvgBoundsAndCpuInk() {
        using JsonDocument corpus = Corpus();
        foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray()) {
            foreach (DiagramTheme theme in Themes) {
                (SequencePixelLayout? chart, PixelScene? scene, GeometryLabel[]? labels) = Arrange(entry.GetProperty("source").GetString()!, theme);
                string text = string.Join(' ', labels.Select(label => label.Value));
                foreach (string word in new[] { "Font", "Request", "Processing", "Waiting", "Return", "Retry" })
                    Assert.Contains(word, text);
                _ = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
                var raster = new RgbaRaster();
                scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
                Assert.InRange(raster.Width, 1, 8192);
                Assert.InRange(raster.Height, 1, 8192);
                bool ink = false;
                ReadOnlySpan<byte> pixels = raster.Pixels.Span;
                for (int i = 4; i < pixels.Length && !ink; i += 4)
                    ink = !pixels.Slice(i, 4).SequenceEqual(pixels[..4]);
                Assert.True(ink);
                foreach (GeometryLabel label in labels) {
                    Assert.InRange(label.Left, -0.01f, raster.Width);
                    Assert.InRange(label.Left + label.Width, 0, raster.Width + 0.01f);
                    Assert.InRange(label.Y - (label.LineHeight / 2), -0.01f, raster.Height);
                    Assert.InRange(label.Y + (label.LineHeight / 2), 0, raster.Height + 0.01f);
                }
                foreach (SequencePixelLayout.Frame frame in chart.Frames) {
                    Assert.True(frame.Right - frame.Left >= frame.TagWidth);
                    Assert.True(frame.Bottom >= frame.Top + frame.TagHeight);
                }
            }
        }
    }
}
