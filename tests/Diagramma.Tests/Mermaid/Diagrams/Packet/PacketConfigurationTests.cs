using System.Numerics;
using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Packet;

[Collection(SerialImaging.Name)]
public sealed class PacketConfigurationTests {
    private const string Body = "packet-beta\n0-3: \"Header\"\n4-15: \"Payload\"";
    private const string Geometry = "\"bitsPerRow\":8,\"bitWidth\":40,\"rowHeight\":48,\"paddingX\":6,\"paddingY\":12";
    // Mermaid 13 draws a packet alike in every theme (diagram-packet theme/table.ts, D227); the theme gives only colours.
    private static IEnumerable<DiagramTheme> Themes => [DiagramTheme.Classic, DiagramTheme.Default];
    private static string Init(string settings, string body = Body) => "%%{init: {\"packet\": {" + settings + "}}}%%\n" + body;
    private static JsonDocument Corpus() => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", "packet-configuration.json")));
    private static (PixelScene Scene, PixelCommand[] Boxes, GeometryLabel[] Labels) Arrange(string source, DiagramTheme theme) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = theme });
        Assert.True(PacketLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        return (builder.Build(size.X, size.Y), builder.Commands.Where(command => command.Kind == PixelCommandKind.StrokeRectangle).ToArray(), builder.Labels.ToArray());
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
    public void SourceSettings_MatchNativePreparationAndPreserveFields(string id, bool crlf) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            object[] before = Snapshot(document);
            PacketConfiguration.PacketSettings settings = PacketConfiguration.PacketGeometry(document);
            JsonElement expected = entry.GetProperty("expected");
            foreach (KeyValuePair<string, float?> pair in new Dictionary<string, float?> {
                ["rowHeight"] = settings.RowHeight,
                ["bitWidth"] = settings.BitWidth,
                ["bitsPerRow"] = settings.BitsPerRow,
                ["paddingX"] = settings.PaddingX,
                ["paddingY"] = settings.PaddingY,
            }) {
                Assert.Equal(expected.TryGetProperty(pair.Key, out JsonElement number) ? number.GetSingle() : null, pair.Value);
            }

            Assert.Equal(expected.TryGetProperty("showBits", out JsonElement show) ? show.GetBoolean() : null, settings.ShowBits);
            Assert.Equal(expected.TryGetProperty("bitOrder", out JsonElement order) ? order.GetBoolean() : null, settings.Descending);
            (PixelScene? scene, PixelCommand[]? boxes, GeometryLabel[]? labels) = Arrange(source, theme);
            _ = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme });
            Assert.Equal(before, Snapshot(document));
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Equal(2, scene.Parts.Count);
            Assert.All(scene.Parts, part => Assert.Equal(ScenePartKind.Node, part.Kind));
            Assert.Equal(entry.GetProperty("pieces").GetArrayLength(), boxes.Length);
            Assert.Equal(entry.GetProperty("bitLabels").EnumerateArray().Select(value => value.GetString()),
                labels.Where(label => label.Value.Length > 0 && label.Value.All(char.IsDigit)).Select(label => label.Value));
        }
    }
    private static object[] Snapshot(MermaidDocument document) {
        var rows = new List<object>();
        foreach (SyntaxNode node in document.Descendants<SyntaxNode>())
            rows.Add((node.Kind, node.Span, Parent: node.Parent.Index, Text: node.Text.ToString()));
        return rows.ToArray();
    }
    [Fact]
    public void ExplicitGeometry_ChangesActualPieceSizesAndRowPitch() {
        foreach (DiagramTheme theme in Themes) {
            (PixelScene _, PixelCommand[]? boxes, GeometryLabel[] _) = Arrange(Init(Geometry), theme);
            Assert.Equal(3, boxes.Length);
            Assert.Equal([154f, 154f, 314f], boxes.Select(box => box.B.X - box.A.X));
            Assert.All(boxes, box => Assert.Equal(48, box.B.Y - box.A.Y, 2));
            Assert.Equal(160, boxes[1].A.X - boxes[0].A.X, 2);
            Assert.Equal(boxes[0].A.X, boxes[2].A.X, 2);
            Assert.Equal(boxes[0].A.Y, boxes[1].A.Y, 2);
            Assert.Equal(70, boxes[2].A.Y - boxes[0].A.Y, 2);
        }
    }
    [Fact]
    public void DescendingOrder_MirrorsPiecesAndReversesTheirBitNumbers() {
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelCommand[] Boxes, GeometryLabel[] Labels) ascending = Arrange(Init(Geometry), theme);
            (PixelScene Scene, PixelCommand[] Boxes, GeometryLabel[] Labels) descending = Arrange(Init(Geometry + ",\"bitOrder\":\"descending\""), theme);
            Assert.Equal(ascending.Scene.GetSize(), descending.Scene.GetSize());
            Assert.Equal(160, descending.Boxes[0].A.X - ascending.Boxes[0].A.X, 2);
            Assert.Equal(-160, descending.Boxes[1].A.X - ascending.Boxes[1].A.X, 2);
            Assert.Equal(ascending.Boxes[2].A.X, descending.Boxes[2].A.X, 2);
            Assert.Equal(["3", "0", "7", "4", "15", "8"], descending.Labels.Where(label => label.Value.All(char.IsDigit)).Select(label => label.Value));
            Assert.Equal(ascending.Scene.Parts.Select(part => part.Text), descending.Scene.Parts.Select(part => part.Text));
        }
    }
    [Fact]
    public void PaddingAndVisibility_ChangeOnlyTheirOwnGapsAndBands() {
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelCommand[] Boxes, GeometryLabel[] Labels) small = Arrange(Init("\"bitsPerRow\":8,\"bitWidth\":40,\"rowHeight\":48,\"paddingX\":0,\"paddingY\":4"), theme);
            (PixelScene Scene, PixelCommand[] Boxes, GeometryLabel[] Labels) large = Arrange(Init("\"bitsPerRow\":8,\"bitWidth\":40,\"rowHeight\":48,\"paddingX\":12,\"paddingY\":20"), theme);
            for (int i = 0; i < small.Boxes.Length; i++) {
                Assert.Equal(small.Boxes[i].A.X, large.Boxes[i].A.X, 2);
                Assert.Equal(12, small.Boxes[i].B.X - large.Boxes[i].B.X, 2);
                Assert.Equal(i == 2 ? 32 : 16, large.Boxes[i].A.Y - small.Boxes[i].A.Y, 2);
            }
            // paddingY falls before each row and after the last (13.0.0 layout invariants), three gaps for two rows.
            Assert.Equal(48, large.Scene.GetSize().Height - small.Scene.GetSize().Height);
            (PixelScene Scene, PixelCommand[] Boxes, GeometryLabel[] Labels) visible = Arrange(Init(Geometry + ",\"showBits\":true"), theme);
            (PixelScene Scene, PixelCommand[] Boxes, GeometryLabel[] Labels) hidden = Arrange(Init(Geometry + ",\"showBits\":false"), theme);
            Assert.DoesNotContain(hidden.Labels, label => label.Value.All(char.IsDigit));
            Assert.Equal(6, visible.Labels.Count(label => label.Value.All(char.IsDigit)));
            Assert.Equal(visible.Boxes.Select(box => box.B - box.A), hidden.Boxes.Select(box => box.B - box.A));
            Assert.Equal(30, visible.Scene.GetSize().Height - hidden.Scene.GetSize().Height);
        }
    }
    public static TheoryData<string, string> InvalidValues {
        get {
            var data = new TheoryData<string, string>();
            foreach (string key in new[] { "rowHeight", "bitWidth", "bitsPerRow", "paddingX", "paddingY" }) {
                foreach (string value in new[] { "-1", "10001", "1e999", "true", "\"20px\"", "{}", "[]" })
                    data.Add(key, value);
            }

            foreach (string key in new[] { "rowHeight", "bitWidth", "bitsPerRow" })
                data.Add(key, "0");
            foreach (string value in new[] { "1.5", "4097", "\"1.00000000001\"" })
                data.Add("bitsPerRow", value);
            return data;
        }
    }
    [Theory]
    [MemberData(nameof(InvalidValues))]
    public void InvalidMetrics_WarnOnceAndPreserveAppearanceDefaults(string key, string value) {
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
    [Fact]
    public void NumericBoundaries_AreReadWithoutAllocatingLargeScenes() {
        foreach (int value in new[] { 1, 10000 }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(Init($"\"rowHeight\":{value},\"bitWidth\":{value},\"bitsPerRow\":4096,\"paddingX\":{value - 1},\"paddingY\":{value - 1}"));
            PacketConfiguration.PacketSettings settings = PacketConfiguration.PacketGeometry(document);
            Assert.Equal(value, settings.RowHeight);
            Assert.Equal(value, settings.BitWidth);
            Assert.Equal(4096, settings.BitsPerRow);
            Assert.Equal(value - 1, settings.PaddingX);
            Assert.Equal(value - 1, settings.PaddingY);
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }
    [Fact]
    public void TinyFields_KeepVisibleBoxesAndReadableFullLabelLegends() {
        foreach (DiagramTheme theme in Themes) {
            (PixelScene? scene, PixelCommand[]? boxes, GeometryLabel[]? labels) = Arrange(Init("\"bitsPerRow\":8,\"bitWidth\":1,\"rowHeight\":1,\"paddingX\":100,\"paddingY\":0"), theme);
            Assert.All(boxes, box => {
                Assert.Equal(1, box.B.X - box.A.X, 2);
                Assert.True(box.B.Y - box.A.Y >= 13.7f); // one 12 px label line of 1.15 em
            });
            string text = string.Join(' ', labels.Select(label => label.Value));
            Assert.Contains("Header", text);
            Assert.Contains("Payload", text);
            Assert.Contains("0-3", text);
            Assert.Contains("4-15", text);
            (int Width, int Height) size = scene.GetSize();
            Assert.All(labels, label => {
                Assert.InRange(label.Left, -0.01f, size.Width);
                Assert.InRange(label.Left + label.Width, 0, size.Width + 0.01f);
            });
            scene.Rasterize(new RgbaRaster(), new RasterOptions { Labels = RasterLabels.Bake });
        }
    }
    [Fact]
    public void ConfiguredExports_KeepSvgLabelsSourcePartsAndCpuInk() {
        using JsonDocument corpus = Corpus();
        foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray()) {
            foreach (DiagramTheme theme in Themes) {
                string source = entry.GetProperty("source").GetString()!;
                (PixelScene? scene, PixelCommand[] _, GeometryLabel[]? labels) = Arrange(source, theme);
                string text = string.Join(' ', labels.Select(label => label.Value));
                Assert.Contains("Header", text);
                Assert.Contains("Payload", text);
                _ = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
                Assert.All(scene.Parts, part => Assert.NotNull(part.SourceSpan));
                Assert.Contains("0-3", source.Substring(scene.Parts[0].SourceSpan!.Value.Start, scene.Parts[0].SourceSpan!.Value.Length));
                var raster = new RgbaRaster();
                scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
                Assert.InRange(raster.Width, 1, 4096);
                Assert.InRange(raster.Height, 1, 4096);
                ReadOnlySpan<byte> pixels = raster.Pixels.Span;
                bool ink = false;
                for (int i = 4; i < pixels.Length && !ink; i += 4)
                    ink = !pixels.Slice(i, 4).SequenceEqual(pixels[..4]);
                Assert.True(ink);
                for (int i = 0; i < scene.Parts.Count; i++) {
                    (Vector2 min, Vector2 max) = scene.PartBounds(i);
                    Assert.InRange(min.X, 0, raster.Width);
                    Assert.InRange(min.Y, 0, raster.Height);
                    Assert.InRange(max.X, min.X, raster.Width);
                    Assert.InRange(max.Y, min.Y, raster.Height);
                }
            }
        }
    }

    [Fact]
    public void Text_ReadsBitsPerRowBitOrderAndShowBits() {
        // Mermaid 13's text (diagram-packet ascii.ts) puts `bitsPerRow` bits in a row, numbers them from the right under
        // `bitOrder: descending` and leaves the numbers out under `showBits: false`.
        static string[] Text(string settings) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(Init(settings));
            return Assert.IsType<TextScene>(OrNull.ArrangeText(document)).ToText(CellCharset.Unicode).Split('\n');
        }

        string[] rows = Text("\"bitsPerRow\":8");
        Assert.Contains(rows, line => line.Contains("8-15", StringComparison.Ordinal));
        Assert.Contains(rows, line => line.Contains("4-7", StringComparison.Ordinal));
        Assert.DoesNotContain(rows, line => line.Contains("4-15", StringComparison.Ordinal));
        string descending = Assert.Single(Text("\"bitsPerRow\":8,\"bitOrder\":\"descending\"").Where(line => line.Contains("7-4", StringComparison.Ordinal)));
        Assert.True(descending.IndexOf("7-4", StringComparison.Ordinal) < descending.IndexOf("3-0", StringComparison.Ordinal));
        string[] bare = Text("\"bitsPerRow\":8,\"showBits\":false");
        Assert.DoesNotContain(bare, line => line.AsSpan().IndexOfAnyInRange('0', '9') >= 0);
        Assert.Equal(2, bare.Count(line => line.Contains("Payload", StringComparison.Ordinal)));
    }
}
