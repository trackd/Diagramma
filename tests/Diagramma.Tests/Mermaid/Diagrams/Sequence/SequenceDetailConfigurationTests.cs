using System.Numerics;
using System.Globalization;
using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Diagrams.Sequence;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

[Collection(SerialImaging.Name)]
public sealed class SequenceDetailConfigurationTests {
    private const string Body = "sequenceDiagram\nparticipant A\nparticipant B\nA->>+B: Request\nactivate B\nB->>B: Validate\nB-->>A: Reply\ndeactivate B\ndeactivate B";
    private static IEnumerable<DiagramTheme> Themes => [DiagramTheme.Classic, DiagramTheme.Default];
    private static string Init(string settings, string body = Body) => "%%{init: {\"sequence\": {" + settings + "}}}%%\n" + body;
    private static JsonDocument Corpus() => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", "sequence-details.json")));
    private static SequencePixelLayout Arrange(string source, DiagramTheme theme, out PixelScene scene) {
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }, null, out var builder, out var size, out var layout));
        Assert.Empty(document.Diagnostics.ToArray());
        scene = builder.Build(size.X, size.Y);
        return layout;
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
    public void SourceDetails_MatchNativePreparationAndPreserveSyntax(string id, bool crlf) {
        using var corpus = Corpus();
        var entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        foreach (var theme in Themes) {
            using var context = new MermaidParserContext();
            var document = context.Parse(source);
            var before = Snapshot(document);
            var details = SequenceConfiguration.SequenceDetails(document);
            var expected = entry.GetProperty("sequence");
            var actual = new Dictionary<string, float?> {
                ["activationWidth"] = details.ActivationWidth, ["noteMargin"] = details.NoteMargin, ["boxMargin"] = details.BoxMargin,
                ["boxTextMargin"] = details.BoxTextMargin, ["labelBoxWidth"] = details.LabelWidth, ["labelBoxHeight"] = details.LabelHeight,
            };
            foreach (var pair in actual)
                Assert.Equal(expected.TryGetProperty(pair.Key, out var value) ? MathF.Max(pair.Key == "activationWidth" ? 1 : 0, value.GetSingle()) : (float?)null, pair.Value);
            Assert.Equal(expected.TryGetProperty("rightAngles", out var square) ? square.GetBoolean() : (bool?)null, details.RightAngles);
            var scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Equal(before, Snapshot(document));
            Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
            Assert.Equal(4, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
            Assert.Single(scene.Parts.Where(part => part.Kind == ScenePartKind.Note));
            Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
        }
    }
    private static object[] Snapshot(MermaidDocument document) {
        var rows = new List<object>();
        foreach (var node in document.Descendants<SyntaxNode>())
            rows.Add((node.Kind, node.Span, Parent: node.Parent.Index, Text: node.Text.ToString()));
        return rows.ToArray();
    }
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(30, 30)]
    [InlineData(400, 400)]
    public void ActivationWidth_ChangesBarsEndpointsAndCanvas(float authored, float width) {
        foreach (var theme in Themes) {
            var chart = Arrange(Init($"\"activationWidth\": {authored}"), theme, out var scene);
            Assert.Equal(2, chart.Bars.Count);
            var self = chart.Items.Single(item => item.IsSelf);
            var (from, to) = chart.Ends(self);
            Assert.Equal(chart.Columns[1].X + width, from.X, 2);
            Assert.Equal(from.X, to.X, 2);
            var rectangles = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants()
                .Where(element => element.Name.LocalName == "rect" && element.Attribute("stroke") is not null
                    && MathF.Abs(float.Parse(element.Attribute("width")!.Value, CultureInfo.InvariantCulture) - width) < 0.01f).ToArray();
            Assert.Equal(2, rectangles.Length);
            foreach (var rectangle in rectangles) {
                float x = float.Parse(rectangle.Attribute("x")!.Value, CultureInfo.InvariantCulture);
                Assert.InRange(x, 0, scene.GetSize().Width);
                Assert.InRange(x + width, 0, scene.GetSize().Width);
            }
        }
    }
    [Theory]
    [InlineData("right of A")]
    [InlineData("left of A")]
    [InlineData("over A")]
    [InlineData("over A,B")]
    public void NoteMargin_LeavesRoomAroundWrappedText(string placement) {
        string body = "sequenceDiagram\nparticipant A\nparticipant B\nNote " + placement + ": wrap: Several words in a readable note";
        foreach (var theme in Themes) {
            var chart = Arrange(Init("\"noteMargin\": 24, \"width\": 100, \"wrapPadding\": 10", body), theme, out _);
            var note = Assert.Single(chart.Items);
            Assert.True(note.Text!.Lines.Count > 1);
            Assert.True(note.Max.X - note.Min.X >= note.Text.Size.X + 48 - 0.01f);
            Assert.Equal(note.Text.Size.Y + 48, note.Max.Y - note.Min.Y, 2);
        }
    }
    [Fact]
    public void WideNestedActivations_KeepAdjacentNotesClear() {
        const string body = "sequenceDiagram\nparticipant A\nactivate A\nactivate A\nNote right of A: Right note\nNote left of A: Left note\ndeactivate A\ndeactivate A";
        foreach (var theme in Themes) {
            var chart = Arrange(Init("\"activationWidth\": 80", body), theme, out _);
            var notes = chart.Items.Where(item => item.Kind == SequencePixelLayout.ItemKind.Note).ToArray();
            Assert.True(notes[0].Min.X >= chart.Columns[0].X + 80 + 10);
            Assert.True(notes[1].Max.X <= chart.Columns[0].X - 40 - 10 + 0.01f);
        }
    }
    [Fact]
    public void FrameMetrics_ExpandNestedFramesAndKeepTabsAndLabelsInside() {
        const string body = "sequenceDiagram\nparticipant A\nparticipant B\nloop Outer\nalt Inner\nA->>B: Request\nelse Retry\nB-->>A: Again\nend\nend";
        foreach (var theme in Themes) {
            var small = Arrange(Init("\"boxMargin\": 5, \"boxTextMargin\": 4, \"labelBoxWidth\": 50, \"labelBoxHeight\": 20", body), theme, out var smallScene);
            var large = Arrange(Init("\"boxMargin\": 28, \"boxTextMargin\": 16, \"labelBoxWidth\": 120, \"labelBoxHeight\": 55", body), theme, out var scene);
            Assert.True(scene.GetSize().Height > smallScene.GetSize().Height);
            Assert.True(large.Frames[0].Right - large.Frames[0].Left > small.Frames[0].Right - small.Frames[0].Left);
            Assert.All(large.Frames, frame => {
                Assert.Equal(120, frame.TagWidth, 2);
                // Mermaid 13 adds labelBoxExtraHeight to the tab: 15 in the redux family, 0 in the classic one (theme/table.ts).
                Assert.Equal(theme == DiagramTheme.Default ? 70 : 55, frame.TagHeight, 2);
                Assert.True(frame.Bottom >= frame.Top + frame.TagHeight);
                Assert.True(frame.Right - frame.Left >= frame.TagWidth + frame.Label!.Size.X + 32);
            });
            var outer = large.Frames[0];
            var inner = large.Frames[1];
            Assert.Equal(28, inner.Left - outer.Left, 2);
            Assert.True(inner.Right <= outer.Right - 28 + 0.01f);
            Assert.True(inner.Top > outer.Top + outer.TagHeight);
            Assert.True(inner.Bottom < outer.Bottom);
            Assert.True(small.Frames[0].TagWidth < outer.TagWidth);
        }
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RightAngles_SelectsVisibleAndHittableSelfRoute(bool square) {
        foreach (var theme in Themes) {
            var chart = Arrange(Init("\"rightAngles\": " + square.ToString().ToLowerInvariant(), "sequenceDiagram\nA->>A: self"), theme, out var scene);
            var item = Assert.Single(chart.Items);
            var (from, to) = chart.Ends(item);
            Assert.Equal(square ? 25 : 20, to.Y - from.Y, 2);
            var root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
            bool curve = root.Descendants().Any(element => element.Name.LocalName == "path" && ((string?)element.Attribute("d"))?.Contains('C') == true);
            Assert.Equal(!square, curve);
            int edge = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Kind == ScenePartKind.Edge);
            // Mermaid 13 squares the loop half the participant width (75) right of its start (layout/rows.ts selfLoop).
            Assert.Equal(edge, scene.HitTest(new Vector2(from.X + (square ? 75 : 45), (from.Y + to.Y) / 2)));
        }
    }
    [Theory]
    // 13.0.0's heights (viewBox) in its default and classic themes: the bottom margin is diagramMarginY and bottomMarginAdj 1,
    // a self message advances 30, a title takes a 40 px band and a box adds boxMargin.y above its label and below the drawing
    // (diagram-sequence layout/layout.ts, layout/rows.ts, layout/metrics.ts).
    [InlineData("sequenceDiagram\nA->>B: hi\nB->>A: back", 300, 265)]
    [InlineData("sequenceDiagram\ntitle T\nA->>A: self", 328, 288)]
    [InlineData("sequenceDiagram\nbox Group\nparticipant A\nend\nA->>B: hi", 294, 257)]
    [InlineData("%%{init: {\"sequence\":{\"mirrorActors\":false}}}%%\nsequenceDiagram\nA->>A: self", 225, 192)]
    [InlineData("sequenceDiagram\nloop L\nA->>A: self\nend", 373, 333)]
    [InlineData("%%{init: {\"sequence\":{\"diagramMarginY\":0}}}%%\nsequenceDiagram\nA->>B: hi", 238, 198)]
    public void VerticalRoom_MatchesMermaid13(string source, int modern, int classic) {
        Arrange(source, DiagramTheme.Default, out var redux);
        Arrange(source, DiagramTheme.Classic, out var plain);
        Assert.Equal(modern, redux.GetSize().Height);
        Assert.Equal(classic, plain.GetSize().Height);
    }
    [Theory]
    // 13.0.0's widths: leaving a box adds boxMargin and boxTextMargin to the gap a message widens, entering one
    // boxTextMargin, and the rect reaches 2 boxMargin into diagramMarginX (diagram-sequence layout/columns.ts placeColumns).
    [InlineData("", 831, 598)]
    [InlineData("%%{init: {\"sequence\":{\"boxMargin\":30}}}%%\n", 861, 863)]
    [InlineData("%%{init: {\"sequence\":{\"boxTextMargin\":15}}}%%\n", 851, 608)]
    public void BoxedDrawing_MatchesMermaid13(string header, int width, int height) {
        const string source = "sequenceDiagram\nbox Aqua Group\nparticipant A as Alice\nend\nactor B as Bob\nparticipant C\n"
            + "A->>+B: Hello Bob, how are you today?\nloop Every minute\nB-->>A: Fine thanks\nend\nNote right of C: A side note\n"
            + "Note over A,B: Shared note text\nB->>-C: Pass it on\nC->>C: self call";
        Arrange(header + source, DiagramTheme.Default, out var scene);
        Assert.Equal((width, height), scene.GetSize());
    }
    [Fact]
    public void RightAngles_LeavesBoxMarginOutAboveTheLoop() {
        // Mermaid 13 adds no boxMargin above a square self message and advances past both loops alike (layout/rows.ts
        // boundMessage): 13.0.0 draws a self message 10 px shorter with rightAngles.
        foreach (var theme in Themes) {
            Arrange("sequenceDiagram\nA->>A: self", theme, out var curved);
            Arrange(Init("\"rightAngles\": true", "sequenceDiagram\nA->>A: self"), theme, out var square);
            Assert.Equal(-10f, square.GetSize().Height - curved.GetSize().Height, 1);
        }
    }
    [Fact]
    public void BoxMargin_LeavesAuthoredSpaceAroundGroupedParticipants() {
        const string body = "sequenceDiagram\nbox Service group\nparticipant A\nparticipant B\nend\nA->>B: Request";
        foreach (var theme in Themes) {
            var chart = Arrange(Init("\"boxMargin\": 32, \"boxTextMargin\": 16", body), theme, out var scene);
            int group = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Kind == ScenePartKind.Group);
            var (min, max) = scene.PartBounds(group);
            // Mermaid 13 draws the box 2·boxMargin + boxTextMargin outside its members (13.0.0: 80 for 32 and 16).
            Assert.Equal(80, chart.Columns[0].X - chart.Columns[0].Size.X / 2 - min.X, 2);
            Assert.Equal(80, max.X - chart.Columns[1].X - chart.Columns[1].Size.X / 2, 2);
            Assert.InRange(min.X, 0, scene.GetSize().Width);
            Assert.InRange(max.X, min.X, scene.GetSize().Width);
            Assert.Contains("Service group", FlatSvg.EncodeToString(scene, new RasterOptions()));
        }
    }
    [Fact]
    public void BoxMargin_SpacesEachMessageAndTheFooter() {
        // Mermaid 13 adds boxMargin.y above each message line and twice below the last row (diagram-sequence layout/rows.ts,
        // layout/layout.ts footer): 13.0.0 draws `A->>B: hi`, `B->>A: back` 80 px taller with boxMargin 30 than with 10.
        const string body = "sequenceDiagram\nA->>B: hi\nB->>A: back";
        foreach (var theme in Themes) {
            Arrange(body, theme, out var plain);
            Arrange(Init("\"boxMargin\": 30", body), theme, out var spaced);
            Assert.Equal(80f, spaced.GetSize().Height - plain.GetSize().Height, 1);
        }
    }
    [Fact]
    public void WrappedMessageBetweenNeighbours_WrapsInsideItsSpan() {
        // Mermaid 13 wraps a label between neighbouring columns at the span less wrapPadding each side (diagram-sequence
        // layout/geometry.ts messageWrap, #1239): 13.0.0 draws "Hello Bob, how are you" / "today?".
        var chart = Arrange(Init("\"wrap\": true", "sequenceDiagram\nA->>B: Hello Bob, how are you today?"), DiagramTheme.Default, out _);
        Assert.Equal(["Hello Bob, how are you", "today?"], chart.Items.Single().Text!.Lines.ToArray().Select(line => line.Text));
    }
    [Fact]
    public void ZeroFrameMargins_KeepHeaderAndMessageRowsDistinct() {
        const string body = "sequenceDiagram\nalt Found record\nA->>B: Return record\nend";
        foreach (var theme in Themes) {
            var chart = Arrange(Init("\"boxMargin\":0,\"boxTextMargin\":0,\"labelBoxWidth\":0,\"labelBoxHeight\":0", body), theme, out _);
            var frame = Assert.Single(chart.Frames);
            var message = chart.Items.Single(item => item.Kind == SequencePixelLayout.ItemKind.Message);
            // Mermaid 13 starts the row past the title alone; its message line still clears the tab (13.0.0: tab to 103.2, line at
            // 120.4).
            Assert.True(message.Y >= frame.Top + frame.TagHeight && message.Min.Y >= frame.Top + frame.Label!.Size.Y);
            Assert.True(frame.TagWidth >= new PixelLayoutOptions().Font.Measure("alt") + 6);
        }
    }
    public static TheoryData<string, string> InvalidValues {
        get {
            var result = new TheoryData<string, string>();
            foreach (string key in new[] { "activationWidth", "noteMargin", "boxMargin", "boxTextMargin", "labelBoxWidth", "labelBoxHeight" })
                foreach (string value in new[] { "-1", "\"-1\"", "1e999", "true", "\"24px\"", "{}", "[]" })
                    result.Add(key, value);
            foreach (string value in new[] { "\"false\"", "1", "{}", "[]" })
                result.Add("rightAngles", value);
            return result;
        }
    }
    [Theory]
    [MemberData(nameof(InvalidValues))]
    public void InvalidDetails_WarnOnceAndRetainAppearanceDefaults(string key, string value) {
        foreach (var theme in Themes) {
            using var context = new MermaidParserContext();
            var document = context.Parse(Init("\"" + key + "\": " + value));
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            var baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Body, options));
            for (int repeat = 0; repeat < 2; repeat++) {
                var scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                Assert.Equal(FlatSvg.EncodeToString(baseline, new RasterOptions()), FlatSvg.EncodeToString(scene, new RasterOptions()));
                var warning = Assert.Single(document.Diagnostics.ToArray());
                Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
                Assert.Contains(value, document.Text(warning.Span).ToString());
            }
        }
    }
    [Fact]
    public void DetailBoundaries_RetainZeroAndMaximumWithoutAllocatingHugeScenes() {
        foreach (int value in new[] { 0, 10000 }) {
            using var context = new MermaidParserContext();
            var document = context.Parse(Init(string.Join(',', new[] { "activationWidth", "noteMargin", "boxMargin", "boxTextMargin", "labelBoxWidth", "labelBoxHeight" }.Select(key => $"\"{key}\":{value}"))));
            var details = SequenceConfiguration.SequenceDetails(document);
            Assert.Equal(Math.Max(1, value), details.ActivationWidth);
            Assert.All(new[] { details.NoteMargin, details.BoxMargin, details.BoxTextMargin, details.LabelWidth, details.LabelHeight }, setting => Assert.Equal(value, setting));
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }
    [Fact]
    public void CombinedDetails_KeepSvgLabelsHitAreasAndCpuInk() {
        using var corpus = Corpus();
        foreach (var entry in corpus.RootElement.GetProperty("cases").EnumerateArray()) {
            foreach (var theme in Themes) {
                string source = entry.GetProperty("source").GetString()!;
                var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }));
                string labels = string.Join(' ', XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value));
                foreach (string word in new[] { "Request", "Processing", "Waiting", "Validate", "Found", "missing", "Retry" })
                    Assert.Contains(word, labels);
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

    [Fact]
    public void HideUnusedParticipants_DropsParticipantsNothingNames() {
        // Mermaid 13 diagram-sequence layout/columns.ts: a participant no message, note or activation names is not drawn.
        const string body = "sequenceDiagram\nparticipant A\nparticipant B\nparticipant C\nbox Spare\nparticipant D\nend\nparticipant E\nA->>B: hi\nNote over E: noted";
        foreach (DiagramTheme theme in Themes) {
            Arrange(Init("\"hideUnusedParticipants\": true", body), theme, out PixelScene hidden);
            string[] ids = [.. hidden.Parts.Where(part => part.Kind == ScenePartKind.Node).Select(part => part.Id).Distinct()];
            Assert.Equal(["A", "B", "E"], ids);
            Assert.DoesNotContain(hidden.Parts, part => part.Text == "Spare");
            Arrange(Init("\"hideUnusedParticipants\": false", body), theme, out PixelScene shown);
            Assert.Equal(5, shown.Parts.Where(part => part.Kind == ScenePartKind.Node).Select(part => part.Id).Distinct().Count());
        }
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(Init("\"hideUnusedParticipants\": true", "sequenceDiagram\nparticipant A\nparticipant B\nparticipant C\nA->>B: hi"));
        Assert.True(SequenceTextLayout.Arrange(document, 80, out TextScene? cells));
        Assert.DoesNotContain(cells!.Labels.ToArray(), label => label.Text == "C");
        Assert.Contains(cells.Labels.ToArray(), label => label.Text == "B");
    }

    [Fact]
    public void ParticipantBoxes_AreMermaid13SizeInEveryTheme() {
        // Mermaid 13 diagram-sequence layout/metrics.ts: a participant is 150 × 65 at least, whatever the theme.
        foreach (DiagramTheme theme in Themes) {
            var layout = Arrange("sequenceDiagram\nparticipant Al\nparticipant Bo\nAl->>Bo: hi", theme, out _);
            // The default theme's label stack (glyph band, gap, label) is taller than 65.
            Assert.All(layout.Columns, column => {
                Assert.Equal(150, column.Size.X);
                Assert.Equal(theme == DiagramTheme.Classic ? 65 : 72.1f, column.Size.Y, 0.01f);
            });
        }
    }
}
