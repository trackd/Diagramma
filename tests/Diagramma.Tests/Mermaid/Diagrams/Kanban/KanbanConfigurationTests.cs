using System.Numerics;
using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Kanban;

[Collection(SerialImaging.Name)]
public sealed class KanbanConfigurationTests {
    private const string Body = "kanban\n  todo[To do]\n    a[Design]\n    b[Build]\n  done[Done]\n    c[Ship]";
    private static IEnumerable<DiagramTheme> Themes => [DiagramTheme.Classic, DiagramTheme.Default];
    private static string Init(string settings, string body = Body) => "%%{init: {\"kanban\": {" + settings + "}}}%%\n" + body;
    private static JsonDocument Corpus() => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", "kanban-geometry.json")));
    private static (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) Arrange(string source, DiagramTheme theme) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = theme });
        Assert.True(KanbanLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        return (builder.Build(size.X, size.Y), builder, size);
    }
    public static TheoryData<string, bool> ReferenceCases {
        get {
            var result = new TheoryData<string, bool>();
            using JsonDocument corpus = Corpus();
            foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray()) {
                string id = entry.GetProperty("id").GetString()!;
                foreach (bool crlf in new[] { false, true })
                    result.Add(id, crlf);
            }
            return result;
        }
    }
    [Theory]
    [MemberData(nameof(ReferenceCases))]
    public void SourceGeometry_MatchesNativeValuesAndPreservesSyntax(string id, bool crlf) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            object[] before = Snapshot(document);
            (float? Padding, float? SectionWidth) settings = KanbanConfiguration.KanbanGeometry(document);
            JsonElement expected = entry.GetProperty("expected");
            Assert.Equal(expected.TryGetProperty("padding", out JsonElement padding) ? padding.GetSingle() : null, settings.Padding);
            Assert.Equal(expected.TryGetProperty("sectionWidth", out JsonElement width) ? width.GetSingle() : null, settings.SectionWidth);
            Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Equal(before, Snapshot(document));
            Assert.Equal(id is "width-25" or "width-26" ? 1 : 0, document.Diagnostics.ToArray().Length);
        }
    }
    private static object[] Snapshot(MermaidDocument document) {
        var rows = new List<object>();
        foreach (SyntaxNode node in document.Descendants<SyntaxNode>())
            rows.Add((node.Kind, node.Span, Parent: node.Parent.Index, Text: node.Text.ToString()));
        return rows.ToArray();
    }
    [Fact]
    public void SectionWidth_ChangesActualColumnsAndCardsInBothAppearances() {
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) small = Arrange(Init("\"sectionWidth\":120"), theme);
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) large = Arrange(Init("\"sectionWidth\":320"), theme);
            PixelCommand[] a = small.Builder.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle).ToArray();
            PixelCommand[] b = large.Builder.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle).ToArray();
            Assert.Equal(a.Length, b.Length);
            Assert.InRange(MathF.Abs(large.Size.X - small.Size.X - 400), 0, 0.002f);
            for (int i = 0; i < a.Length; i++)
                Assert.InRange(MathF.Abs(b[i].B.X - b[i].A.X - (a[i].B.X - a[i].A.X) - 200), 0, 0.002f);
        }
    }
    [Fact]
    public void OuterPadding_TranslatesContentWithoutChangingColumnOrCardSizes() {
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) a = Arrange(Init("\"padding\":0"), theme);
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) b = Arrange(Init("\"padding\":32"), theme);
            Assert.InRange(Vector2.Distance(b.Size - a.Size, new Vector2(64)), 0, 0.002f);
            Assert.Equal(a.Builder.Commands.Count, b.Builder.Commands.Count);
            for (int i = 0; i < a.Builder.Commands.Count; i++) {
                PixelCommand first = a.Builder.Commands[i];
                PixelCommand second = b.Builder.Commands[i];
                Assert.Equal(first.Kind, second.Kind);
                if (first.Kind == PixelCommandKind.Label)
                    continue;
                Assert.InRange(Vector2.Distance(second.A - first.A, new Vector2(32)), 0, 0.002f);
                Assert.InRange(Vector2.Distance(second.B - first.B, new Vector2(32)), 0, 0.002f);
            }
            Assert.Equal(a.Builder.Labels.Count, b.Builder.Labels.Count);
            for (int i = 0; i < a.Builder.Labels.Count; i++) {
                GeometryLabel first = a.Builder.Labels[i];
                GeometryLabel second = b.Builder.Labels[i];
                Assert.Equal(first.Value, second.Value);
                Assert.Equal(first.Width, second.Width);
                Assert.InRange(MathF.Abs(second.Left - first.Left - 32), 0, 0.002f);
                Assert.InRange(MathF.Abs(second.Y - first.Y - 32), 0, 0.002f);
            }
        }
    }
    [Theory]
    [InlineData("-1")]
    [InlineData("true")]
    [InlineData("\"wide\"")]
    [InlineData("\"NaN\"")]
    [InlineData("\"Infinity\"")]
    [InlineData("\"0x20\"")]
    [InlineData("10001")]
    [InlineData("[]")]
    [InlineData("{}")]
    public void InvalidMetrics_WarnOncePerSettingAndRetainTheAppearanceDefault(string value) {
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(Init("\"padding\":" + value + ",\"sectionWidth\":" + value));
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            string baseline = SvgEncoder.EncodeToString(MermaidDiagram.Arrange(Body, options), new RasterOptions());
            for (int repeat = 0; repeat < 2; repeat++) {
                PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                Assert.Equal(baseline, SvgEncoder.EncodeToString(scene, new RasterOptions()));
                Diagnostic[] warnings = document.Diagnostics.ToArray();
                Assert.Equal(2, warnings.Length);
                Assert.All(warnings, warning => {
                    Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
                    Assert.Contains(value, document.Text(warning.Span).ToString());
                });
            }
        }
    }
    [Fact]
    public void NarrowColumns_ExpandForReadableTitlesAndStackMetadata() {
        const string board = "kanban\n  todo[Todo]\n    card[Card]@{assigned: 'VeryLongAssigneeName', ticket: VERYLONGTICKETNUMBER}";
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Arrange(Init("\"sectionWidth\":26,\"padding\":0", board), DiagramTheme.Default);
        GeometryLabel ticket = Assert.Single(actual.Builder.Labels, label => label.Value == "VERYLONGTICKETNUMBER");
        GeometryLabel assigned = Assert.Single(actual.Builder.Labels, label => label.Value == "VeryLongAssigneeName");
        // The column widens for the longest word, and the two that one row does not hold are stacked (Mermaid 13 D647).
        Assert.True(ticket.Y + (ticket.LineHeight / 2) <= assigned.Y - (assigned.LineHeight / 2) + 0.01f);
        Assert.All(actual.Builder.Labels, label => {
            Assert.InRange(label.Left, 0, actual.Size.X);
            Assert.InRange(label.Left + label.Width, 0, actual.Size.X);
        });
    }
    [Fact]
    public void MaximumMetrics_AreAcceptedWithoutAllocatingTheLargeRaster() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"sectionWidth\":10000,\"padding\":10000"));
        (float? Padding, float? SectionWidth) settings = KanbanConfiguration.KanbanGeometry(document);
        Assert.Equal(10000, settings.Padding);
        Assert.Equal(10000, settings.SectionWidth);
        Assert.Empty(document.Diagnostics.ToArray());
    }
    [Fact]
    public void ConfiguredExports_KeepCardsSourcePartsAndCpuInk() {
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Arrange(Init("\"sectionWidth\":320,\"padding\":24"), theme);
            string svg = SvgEncoder.EncodeToString(actual.Scene, new RasterOptions());
            _ = XDocument.Parse(svg);
            foreach (string word in new[] { "Design", "Build", "Ship", "Done" })
                Assert.Contains(word, svg);
            Assert.Equal(2, actual.Scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
            Assert.Equal(3, actual.Scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
            Assert.All(actual.Scene.Parts, part => Assert.NotNull(part.SourceSpan));
            var raster = new RgbaRaster();
            actual.Scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
            Assert.InRange(raster.Width, 1, 8192);
            Assert.InRange(raster.Height, 1, 8192);
            ReadOnlySpan<byte> pixels = raster.Pixels.Span;
            bool ink = false;
            for (int i = 4; i < pixels.Length && !ink; i += 4)
                ink = !pixels.Slice(i, 4).SequenceEqual(pixels[..4]);
            Assert.True(ink);
        }
    }

    [Fact]
    public void ColumnWithoutCards_IsFiftyPixelsTall() {
        // Mermaid 13.0.0 diagram-kanban layout/metrics.ts stackMin, its 1.5 px outline and 8 px of padding round it.
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Arrange("kanban\n  todo[To do]", DiagramTheme.Default);
        Assert.Equal(50 + 17.5f, actual.Size.Y, 0.01f);
    }

    [Theory]
    [InlineData("kanban\n  a[Two<br>lines]\n    f[x]", 105)]
    [InlineData("kanban\n  a\n    b@{ ticket: T-1, assigned: z }", 97)]
    [InlineData("kanban\n  a\n    b@{ ticket: \"MC-1 a long one with\", assigned: \"somebody else here\" }", 121)]
    [InlineData("kanban\n  a\n    b@{ label: \"x\n\n \n y\" }", 105)]
    [InlineData("kanban\r  a\r    b(c\rd)", 105)]
    public void Boards_HaveTheReferenceHeight(string source, int height) =>
        // Measured from 13.0.0: a title keeps the room under its lines, a ticket and a person add half their row or, stacked, all of
        // it, a blank line in a label goes and a lone CR breaks a line.
        Assert.Equal(height, MathF.Ceiling(Arrange(source, DiagramTheme.Default).Size.Y));
}
