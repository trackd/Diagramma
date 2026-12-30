using System.Numerics;
using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.Sequence;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

[Collection(SerialImaging.Name)]
public sealed class SequenceAlignmentConfigurationTests {
    private const string Body = "sequenceDiagram\nparticipant A\nparticipant B\nA->>+B: Request\nB-->>A: Reply\nNote over A,B: Waiting\nB->>B: Validate\ndeactivate B";
    private static IEnumerable<DiagramTheme> Themes => [DiagramTheme.Classic, DiagramTheme.Default];
    private static string Init(string settings, string body = Body) => "%%{init: {\"sequence\": {" + settings + "}}}%%\n" + body;
    private static JsonDocument Corpus() => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", "sequence-alignment.json")));
    private static (SequencePixelLowering Chart, PixelScene Scene, GeometryLabel[] Labels) Lower(string source, DiagramTheme theme) {
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        Assert.True(SequencePixelLowering.Lower(document, new PixelLayoutOptions { DefaultTheme = theme }, null, out var builder, out var size, out var lowering));
        Assert.Empty(document.Diagnostics.ToArray());
        return (lowering, builder.Build(size.X, size.Y), builder.Labels.ToArray());
    }
    public static TheoryData<string, bool> ReferenceCases {
        get {
            var result = new TheoryData<string, bool>();
            using var corpus = Corpus();
            foreach (var entry in corpus.RootElement.GetProperty("cases").EnumerateArray())
                foreach (bool crlf in new[] { false, true })
                    result.Add(entry.GetProperty("id").GetString()!, crlf);
            return result;
        }
    }
    [Theory]
    [MemberData(nameof(ReferenceCases))]
    public void SourceAlignment_MatchesNativeAndRetainsAuthoredSyntax(string id, bool crlf) {
        using var corpus = Corpus();
        var entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        foreach (var theme in Themes) {
            using var context = new MermaidParserContext();
            var document = context.Parse(source);
            var before = Snapshot(document);
            var align = SequenceConfiguration.SequenceAlignment(document);
            var expected = entry.GetProperty("sequence");
            Assert.Equal(expected.TryGetProperty("messageAlign", out var message) ? message.GetString() : null, align.Message);
            Assert.Equal(expected.TryGetProperty("noteAlign", out var note) ? note.GetString() : null, align.Note);
            var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Equal(before, Snapshot(document));
            Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
            Assert.Equal(3, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
            Assert.Single(scene.Parts.Where(part => part.Kind == ScenePartKind.Note));
        }
    }
    private static object[] Snapshot(MermaidDocument document) {
        var rows = new List<object>();
        foreach (var node in document.Descendants<SyntaxNode>())
            rows.Add((node.Kind, node.Span, Parent: node.Parent.Index, Text: node.Text.ToString()));
        return rows.ToArray();
    }
    [Theory]
    [InlineData("left")]
    [InlineData("center")]
    [InlineData("right")]
    public void MessageAlignment_UsesActualEndpointsIncludingReverseAndSelf(string align) {
        foreach (var theme in Themes) {
            var (chart, scene, labels) = Lower(Init($"\"messageAlign\":\"{align}\",\"activationWidth\":30,\"wrapPadding\":15"), theme);
            foreach (var item in chart.Items.Where(item => item.Kind == SequencePixelLowering.ItemKind.Message)) {
                var (from, to) = chart.Ends(item);
                var label = Assert.Single(labels.Where(label => label.Value == item.Text!.Whole));
                float left = MathF.Min(from.X, to.X), right = MathF.Max(from.X, to.X);
                float expected = align switch { "left" => left + 15, "right" => right - 15 - label.Width, _ => (left + right - label.Width) / 2 };
                Assert.Equal(expected, label.Left, 2);
                Assert.InRange(label.Left, 0, scene.GetSize().Width);
                Assert.InRange(label.Left + label.Width, 0, scene.GetSize().Width);
                int edge = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Kind == ScenePartKind.Edge && scene.Parts[index].Text == item.Text!.Whole);
                var (min, max) = scene.PartBounds(edge);
                Assert.True(min.X <= label.Left + 0.01f);
                Assert.True(max.X >= label.Left + label.Width - 0.01f);
            }
        }
    }
    [Theory]
    [InlineData("left")]
    [InlineData("center")]
    [InlineData("right")]
    public void NoteAlignment_MovesTextWithinTheSameNoteRectangle(string align) {
        foreach (var theme in Themes) {
            var baseline = Lower(Init("\"noteMargin\":20"), theme);
            var (chart, scene, labels) = Lower(Init($"\"noteAlign\":\"{align}\",\"noteMargin\":20"), theme);
            var note = chart.Items.Single(item => item.Kind == SequencePixelLowering.ItemKind.Note);
            var original = baseline.Chart.Items.Single(item => item.Kind == SequencePixelLowering.ItemKind.Note);
            Assert.Equal(original.Min, note.Min);
            Assert.Equal(original.Max, note.Max);
            Assert.Equal(baseline.Scene.GetSize(), scene.GetSize());
            var label = Assert.Single(labels.Where(label => label.Value == "Waiting"));
            float expected = align switch { "left" => note.Min.X + 20, "right" => note.Max.X - 20 - label.Width, _ => (note.Min.X + note.Max.X - label.Width) / 2 };
            Assert.Equal(expected, label.Left, 2);
            Assert.True(label.Left >= note.Min.X + 20 - 0.01f);
            Assert.True(label.Left + label.Width <= note.Max.X - 20 + 0.01f);
        }
    }
    [Fact]
    public void CreatingMessages_AlignInsideTheArrowSpanBeforeTheNewParticipant() {
        const string body = "sequenceDiagram\nparticipant A\ncreate participant B\nA->>B: Created";
        foreach (var theme in Themes) {
            var (chart, _, labels) = Lower(Init("\"messageAlign\":\"right\",\"wrapPadding\":12", body), theme);
            var item = Assert.Single(chart.Items);
            var (_, to) = chart.Ends(item);
            var label = Assert.Single(labels.Where(label => label.Value == "Created"));
            Assert.Equal(to.X - 12, label.Left + label.Width, 2);
            Assert.Equal(chart.Columns[1].X - chart.Columns[1].Size.X / 2 - 3, to.X, 2); // Mermaid 13's createGap.
        }
    }
    [Theory]
    [InlineData("left of A")]
    [InlineData("right of A")]
    [InlineData("over A")]
    [InlineData("over A,B")]
    public void WrappedNoteAlignment_KeepsEveryLineInsideItsPaddedRectangle(string placement) {
        string body = "sequenceDiagram\nparticipant A\nparticipant B\nNote " + placement + ": wrap: Several readable words in this note";
        foreach (var theme in Themes) {
            foreach (string align in new[] { "left", "center", "right" }) {
                var (chart, _, labels) = Lower(Init($"\"noteAlign\":\"{align}\",\"width\":100,\"wrapPadding\":15", body), theme);
                var note = Assert.Single(chart.Items);
                foreach (var label in labels.Where(label => !new[] { "A", "B" }.Contains(label.Value))) {
                    Assert.True(label.Left >= note.Min.X + 10 - 0.01f);
                    Assert.True(label.Left + label.Width <= note.Max.X - 10 + 0.01f);
                }
                Assert.True(note.Text!.Lines.Count > 1);
            }
        }
    }
    [Theory]
    [InlineData("noteAlign", "\"RIGHT\"")]
    [InlineData("messageAlign", "\"diagonal\"")]
    [InlineData("noteAlign", "true")]
    [InlineData("messageAlign", "17")]
    [InlineData("noteAlign", "{}")]
    [InlineData("messageAlign", "[]")]
    public void InvalidAlignment_WarnsOnceAndPreservesAppearance(string key, string value) {
        foreach (var theme in Themes) {
            using var context = new MermaidParserContext();
            var document = context.Parse(Init($"\"{key}\":{value}"));
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            string expected = SvgEncoder.EncodeToString(MermaidDiagram.Arrange(Body, options), new RasterOptions());
            for (int repeat = 0; repeat < 2; repeat++) {
                var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options));
                Assert.Equal(expected, SvgEncoder.EncodeToString(scene, new RasterOptions()));
                var warning = Assert.Single(document.Diagnostics.ToArray());
                Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
                Assert.Contains(value, document.Text(warning.Span).ToString());
            }
        }
    }
    [Fact]
    public void AlignedExports_PreserveTextFiniteBoundsAndCpuInk() {
        using var corpus = Corpus();
        foreach (var entry in corpus.RootElement.GetProperty("cases").EnumerateArray()) {
            foreach (var theme in Themes) {
                var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(entry.GetProperty("source").GetString()!, new PixelLayoutOptions { DefaultTheme = theme }));
                string text = string.Join(' ', XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value));
                foreach (string word in new[] { "Request", "Processing", "Waiting", "Return", "Validate" })
                    Assert.Contains(word, text);
                var raster = new RgbaRaster();
                scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
                Assert.InRange(raster.Width, 1, 4096);
                Assert.InRange(raster.Height, 1, 4096);
                bool ink = false;
                var pixels = raster.Pixels.Span;
                for (int i = 4; i < pixels.Length && !ink; i += 4)
                    ink = !pixels.Slice(i, 4).SequenceEqual(pixels[..4]);
                Assert.True(ink);
                for (int i = 0; i < scene.Parts.Count; i++) {
                    var (min, max) = scene.PartBounds(i);
                    Assert.InRange(min.X, 0, raster.Width);
                    Assert.InRange(min.Y, 0, raster.Height);
                    Assert.InRange(max.X, min.X, raster.Width);
                    Assert.InRange(max.Y, min.Y, raster.Height);
                }
            }
        }
    }
}
