using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.EventModeling;

[Collection(SerialImaging.Name)]
public sealed class EventModelingRuntimeTests {
    private sealed class ContentFont : ILabelFontFace, ILabelFontResolver {
        internal float? Advance;
        internal readonly List<GeometryLabel> Ink = [];
        internal readonly List<string> Drawn = [];
        public string Family => "Event content test";
        public ILabelFontFace? Resolve(string family, LabelFontKind fallbackKind) => this;
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) => Advance ?? (text.Length * size / 2);
        public LabelInkBounds GetInkBounds(in GeometryLabel label) {
            Ink.Add(label);
            return new(new(label.Left, label.Y - (label.FontSize / 2)), new(label.Left + label.Width, label.Y + (label.FontSize / 2)));
        }
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) {
            Drawn.Add(label.Value);
            int left = Math.Clamp((int)MathF.Ceiling(label.Left), 0, width);
            int right = Math.Clamp((int)MathF.Floor(label.Left + label.Width), 0, width);
            int top = Math.Clamp((int)MathF.Ceiling(label.Y - (label.FontSize / 2)), 0, height);
            int bottom = Math.Clamp((int)MathF.Floor(label.Y + (label.FontSize / 2)), 0, height);
            for (int y = top; y < bottom; y++)
                coverage.Slice((y * width) + left, right - left).Fill(255);
        }
    }

    [Theory]
    [MemberData(nameof(EventModelingConformanceTests.Cases), MemberType = typeof(EventModelingConformanceTests))]
    public void ReferenceCorpus_CpuRasterRetainsAllVisibleContent(string id) {
        JsonElement entry = EventModelingConformanceTests.Case(id);
        JsonElement expected = entry.GetProperty("expected");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString()!);
        if (expected.GetProperty("errors").GetInt32() > 0) {
            Assert.True(document.HasErrors);
            return;
        }
        const int textColor = 0x223344;
        var face = new ContentFont();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = DiagramTheme.Default with { Text = textColor },
            FontResolver = face,
        }));
        var labels = new List<string>();
        foreach (JsonElement lane in expected.GetProperty("structure").GetProperty("lanes").EnumerateArray())
            labels.Add(lane.GetProperty("label").GetString()!);
        foreach (JsonElement box in expected.GetProperty("structure").GetProperty("boxes").EnumerateArray()) {
            labels.Add(box.GetProperty("name").GetString()!);
            if (box.TryGetProperty("data", out JsonElement data))
                labels.AddRange(data.GetString()!.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0));
        }
        face.Ink.Clear();
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Scale = 2, Labels = RasterLabels.Bake });
        Assert.Equal(labels.Order(StringComparer.Ordinal), face.Drawn.Where(value => value.Length > 0).Order(StringComparer.Ordinal));
        foreach (GeometryLabel label in face.Ink.Where(label => label.Value.Length > 0)) {
            int x = (int)MathF.Floor(label.Left + (label.Width / 2)), y = (int)MathF.Floor(label.Y);
            Assert.InRange(x, 0, raster.Width - 1);
            Assert.InRange(y, 0, raster.Height - 1);
            ReadOnlySpan<byte> color = raster.Pixels.Span.Slice(((y * raster.Width) + x) * 4, 4);
            // Mermaid 13's indigo family labels a lane in its own muted ink (emSwimlaneLabelColor), not the text's.
            int ink = label.Color == 0x5b5e78 ? 0x5b5e78 : textColor;
            Assert.True(color[0] == (ink >> 16) && color[1] == ((ink >> 8) & 255) && color[2] == (ink & 255) && color[3] == 255,
                $"{id}: label '{label.Value}' did not remain visible in the CPU raster.");
        }
    }

    [Theory]
    [InlineData("command", "Ui,Command,Event", "1>2,2>3")]
    [InlineData("view", "Event,Event,ReadModel", "1>3,2>3")]
    [InlineData("automation", "Event,ReadModel,Processor,Command,Event", "1>2,2>3,3>4,4>5")]
    [InlineData("translation", "Event,ReadModel,Processor,Command,Event", "1>2,2>3,3>4,4>5")]
    public void DomainPatterns_PreserveInformationFlow(string pattern, string kinds, string connections) {
        string source = EventModelingConformanceTests.Case("pattern-" + pattern).GetProperty("source").GetString()!;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Empty(document.Diagnostics.ToArray());
        var roles = new List<string>();
        foreach (EventModelingFrame frame in document.Descendants<EventModelingFrame>())
            roles.Add(frame.Kind.ToString());
        Assert.Equal(kinds.Split(','), roles);
        ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(connections.Split(','), edges.Select(edge => scene.Parts[edge.From].Id + ">" + scene.Parts[edge.To].Id));
        Assert.All(edges, edge => Assert.True(edge.Directed));
    }

    [Fact]
    public void HitTesting_RetainsFrameAndDetourProvenanceAfterParserReuse() {
        const string source = "eventmodeling tf 1 ui Shop.Start tf 2 ui Other.Middle tf 3 cmd End ->> 1";
        PixelScene scene;
        using (var context = new MermaidParserContext()) {
            scene = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
            context.ParseReused("pie\n\"Unrelated\": 1");
        }
        for (int part = 0; part < scene.Parts.Count; part++) {
            if (scene.Parts[part].Kind != ScenePartKind.Node)
                continue;
            (Vector2 min, Vector2 max) = scene.PartBounds(part);
            Vector2 point = (min + max) / 2;
            Assert.Equal(part, scene.HitTest(point));
            Assert.Equal(scene.Parts[part].Text, scene.DescribeAt(point));
            Assert.Contains("tf " + scene.Parts[part].Id, source[scene.Parts[part].SourceSpan!.Value.Start..scene.Parts[part].SourceSpan!.Value.End]);
        }
        int edge = scene.Parts.ToList().FindIndex(part => part.Kind == ScenePartKind.Edge && scene.Parts[part.From].Id == "1" && scene.Parts[part.To].Id == "3");
        Assert.True(edge >= 0);
        // A point on the detour's column, the longest segment of its route.
        Vector2[] route = Assert.Single(scene.PartAreas.ToArray(), area => area.Part == edge && area.Line).Points!;
        Assert.True(route.Length > 2);
        int longest = Enumerable.Range(1, route.Length - 1).MaxBy(i => Vector2.Distance(route[i - 1], route[i]));
        Vector2 detour = (route[longest - 1] + route[longest]) / 2;
        Assert.Equal(edge, scene.HitTest(detour, 0.1f));
        Assert.Equal("Start → End", scene.DescribeAt(detour));
        Assert.Equal("->> 1", source[scene.Parts[edge].SourceSpan!.Value.Start..scene.Parts[edge].SourceSpan!.Value.End]);
        Assert.True(scene.MarkAt(detour));
        Assert.Equal(edge, scene.MarkedPart);
        Assert.False(scene.MarkAt(detour));
        Assert.True(scene.MarkAt(null));
        Assert.Equal(-1, scene.MarkedPart);
        Assert.Equal(-1, scene.HitTest(new Vector2(30, 30), 0));
    }

    [Theory]
    [InlineData("inline")]
    [InlineData("named")]
    public void HitTesting_DataUsesItsOwningFrameAndGeneratedLanesHaveNoSourceTarget(string kind) {
        string source = kind == "inline" ? "eventmodeling tf 1 evt Order {payload}"
            : "eventmodeling data Payload {\n  payload\n}\ntf 1 evt Order [[Payload]]";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        XElement root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement data = Assert.Single(root.Descendants(svg + "text"), element => element.Value == "payload");
        Vector2 point = new((float)data.Attribute("x")!, (float)data.Attribute("y")!);
        Assert.Single(scene.Parts);
        Assert.Equal(0, scene.HitTest(point));
        Assert.Equal("Order", scene.DescribeAt(point));
        SourceSpan span = scene.Parts[0].SourceSpan!.Value;
        Assert.Contains("tf 1 evt Order", source[span.Start..span.End]);
        if (kind == "named")
            Assert.Contains("[[Payload]]", source[span.Start..span.End]);
        XElement lane = Assert.Single(root.Descendants(svg + "text"), element => element.Value == "Events");
        Assert.Equal(-1, scene.HitTest(new Vector2((float)lane.Attribute("x")!, (float)lane.Attribute("y")!)));
    }

    [Fact]
    public void Limits_CanRetryAfterRendererBudgetFailure() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling tf 1 ui Start tf 2 cmd Place");
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, MaxNodes = 1 }));
        Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(document.Diagnostics.ToArray()).Code);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, MaxNodes = 2 }));
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Limits_NodeBudgetIsInclusiveAndPreservesParsedFrames(int maximum, bool fits) {
        const string source = "eventmodeling tf 1 ui Start tf 2 cmd Place";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, MaxNodes = maximum });
        Assert.Equal(fits, scene is not null);
        int frames = 0;
        foreach (EventModelingFrame _ in document.Descendants<EventModelingFrame>())
            frames++;
        Assert.Equal(2, frames);
        if (fits) {
            Assert.Empty(document.Diagnostics.ToArray());
        }
        else {
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TooManyNodes, error.Code);
            Assert.Equal("tf 2 cmd Place", document.Text(error.Span).ToString());
        }
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Limits_EdgeBudgetCountsWrittenReferencesBeforeDeduplication(int maximum, bool fits) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling tf 1 ui Start tf 2 cmd Place ->> 1 ->> 1");
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, MaxEdges = maximum });
        Assert.Equal(fits, scene is not null);
        if (fits) {
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Single(scene!.Parts, part => part.Kind == ScenePartKind.Edge);
        }
        else {
            Assert.Equal(DiagnosticCode.TooManyEdges, Assert.Single(document.Diagnostics.ToArray()).Code);
        }
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void Limits_EdgeBudgetIncludesInferredRelations(int maximum, bool fits) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling tf 1 ui Start tf 2 cmd Place");
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, MaxEdges = maximum });
        Assert.Equal(fits, scene is not null);
        if (fits)
            Assert.Single(scene!.Parts, part => part.Kind == ScenePartKind.Edge && part.SourceSpan is null);
        else
            Assert.Equal(DiagnosticCode.TooManyEdges, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Theory]
    [InlineData(4096, true)]
    [InlineData(4097, false)]
    public void Limits_AccessibilityLengthIsInclusive(int length, bool fits) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling accTitle: " + new string('x', length) + "\ntf 1 evt Order");
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.Equal(fits, scene is not null);
        if (fits) {
            Assert.Equal(length, scene!.AccessibleTitle!.Length);
        }
        else {
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.MetadataTooLong, error.Code);
            Assert.Equal(length, document.Text(error.Span).Length);
        }
    }

    [Theory]
    [InlineData("1073741760", true)]
    [InlineData("1073741824", false)]
    [InlineData("1e30", false)]
    public void Limits_UnrepresentableDimensionsReportLayoutDiagnostic(string padding, bool fits) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'eventmodeling': {{'padding': '{padding}'}}}}}}%%\neventmodeling");
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.Equal(fits, scene is not null);
        if (fits) {
            (int width, int height) = scene!.GetSize();
            Assert.InRange(width, 1, int.MaxValue);
            Assert.InRange(height, 1, int.MaxValue);
        }
        else {
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.LayoutFailed, error.Code);
            Assert.Contains("dimensions", error.Message, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Theory]
    [InlineData("0")]
    [InlineData("0.125")]
    [InlineData("1e-100")]
    [InlineData("123.456789")]
    [InlineData("1000000.1")]
    public void Limits_PaddingUsesPixelToleranceRatherThanDoublePrecisionGeometry(string padding) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'eventmodeling': {{'padding': '{padding}'}}}}}}%%\neventmodeling");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        // A padding this large is over the 16-megapixel raster: the only warning is RasterTooLarge.
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code != DiagnosticCode.RasterTooLarge);
        double reference = Math.Max(1, Math.Ceiling(2 * double.Parse(padding, CultureInfo.InvariantCulture)));
        (int width, int height) = scene.GetSize();
        Assert.InRange(Math.Abs(width - reference), 0, 1);
        Assert.InRange(Math.Abs(height - reference), 0, 1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DenseLayout_PreservesLabelsAndKeepsRelationsOutOfFrames(bool modern) {
        var source = new StringBuilder("eventmodeling\n");
        string[] kinds = ["ui", "cmd", "evt", "rmo", "pcr", "cmd", "evt", "rmo"];
        var earlier = new List<(int Id, string Kind)>();
        var labels = new List<string>();
        int expectedEdges = 0;
        for (int id = 1; id <= 24; id++) {
            string kind = kinds[(id - 1) % kinds.Length];
            string allowed = kind switch { "ui" or "pcr" => "rmo", "evt" => "cmd", "rmo" => "evt", _ => "ui,pcr" };
            int[] sources = earlier.Where(frame => allowed.Split(',').Contains(frame.Kind)).Select(frame => frame.Id).ToArray();
            int[] chosen = sources.Length == 0 ? [] : new[] { sources[0], sources[^1] }.Distinct().ToArray();
            source.Append(CultureInfo.InvariantCulture, $"tf {id} {kind} N{id % 3}.Frame{id}");
            foreach (int previous in chosen)
                source.Append(CultureInfo.InvariantCulture, $" ->> {previous}");
            expectedEdges += chosen.Length;
            labels.Add($"Frame{id}");
            if (id % 4 == 0) {
                source.Append(CultureInfo.InvariantCulture, $" {{data_{id}}}");
                labels.Add($"data_{id}");
            }
            source.AppendLine();
            earlier.Add((id, kind));
        }
        var face = new ContentFont();
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source.ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = (modern ? DiagramTheme.Default : DiagramTheme.Classic) with { Text = 0x223344 },
            FontResolver = face,
        }));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(expectedEdges, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        (Vector2 Min, Vector2 Max)[] bounds = scene.Parts.Select((part, index) => (part, index)).Where(item => item.part.Kind == ScenePartKind.Node)
            .Select(item => scene.PartBounds(item.index)).ToArray();
        XElement root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        foreach (XElement line in root.Descendants(svg + "line")) {
            Vector2 start = new((float)line.Attribute("x1")!, (float)line.Attribute("y1")!);
            Vector2 end = new((float)line.Attribute("x2")!, (float)line.Attribute("y2")!);
            int steps = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(start, end)));
            for (int sample = 1; sample < steps; sample++) {
                Vector2 point = start + ((end - start) * (sample / (float)steps));
                foreach ((Vector2 min, Vector2 max) in bounds) {
                    Assert.False(point.X > min.X + 1 && point.X < max.X - 1 && point.Y > min.Y + 1 && point.Y < max.Y - 1,
                        "A dense-layout relation crosses a frame's content area.");
                }
            }
        }
        face.Ink.Clear();
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        foreach (string value in labels)
            Assert.Contains(value, face.Drawn);
        foreach (GeometryLabel label in face.Ink.Where(label => labels.Contains(label.Value))) {
            int x = (int)(label.Left + (label.Width / 2)), y = (int)label.Y;
            ReadOnlySpan<byte> color = raster.Pixels.Span.Slice(((y * raster.Width) + x) * 4, 4);
            Assert.Equal(new byte[] { 0x22, 0x33, 0x44, 255 }, color.ToArray());
        }
    }

    [Theory]
    [InlineData("wide")]
    [InlineData("tall")]
    public void Limits_DiagnosesEachUnrepresentableAxis(string axis) {
        string source = axis == "wide" ? "eventmodeling tf 1 evt Order"
            : "%%{init: {'themeVariables': {'fontSize': 999999}}}%%\neventmodeling tf 1 evt Order [[Payload]]\ndata Payload {\n"
                + string.Concat(Enumerable.Repeat("x\n", 2000)) + "}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = DiagramTheme.Terminal,
            FontResolver = axis == "wide" ? new ContentFont { Advance = 1e12f } : null,
        }));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.LayoutFailed, error.Code);
        Assert.Contains("dimensions", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(false, 300f)]
    [InlineData(true, null)]
    [InlineData(true, 300f)]
    public void OversizedData_CpuRasterRetainsLastLineInsideExpandedFrame(bool modern, float? width) {
        string value = new('W', 100);
        string source = "eventmodeling data Lines {\n" + value + "\n" + string.Join('\n', Enumerable.Range(0, 120).Select(index => $"  row_{index}"))
            + "\n}\ntf 1 evt Order [[Lines]]";
        var face = new ContentFont();
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions {
            DefaultTheme = (modern ? DiagramTheme.Default : DiagramTheme.Classic) with { Text = 0x223344 },
            FontResolver = face,
            Width = width,
        }));
        (Vector2 min, Vector2 max) = scene.PartBounds(0);
        Assert.True(max.Y - min.Y > 750);
        face.Ink.Clear();
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Contains("row_119", face.Drawn);
        string[] wrapped = [.. face.Drawn.Where(text => text.Length > 0 && text.All(character => character == 'W'))];
        Assert.Equal(value, string.Concat(wrapped));
        Assert.True(wrapped.Length >= (width.HasValue ? 5 : 2));
        GeometryLabel last = Assert.Single(face.Ink, label => label.Value == "row_119");
        Assert.True(last.Y + (last.FontSize / 2) < max.Y);
        int x = (int)(last.Left + (last.Width / 2)), y = (int)last.Y;
        Assert.Equal(0, scene.HitTest(new Vector2(x, y)));
        Assert.Equal(new byte[] { 0x22, 0x33, 0x44, 255 }, raster.Pixels.Span.Slice(((y * raster.Width) + x) * 4, 4).ToArray());
    }

    [Fact]
    public void SvgSizingHint_PreservesIntrinsicCpuPixels() {
        const string model = "eventmodeling tf 1 ui Start tf 2 cmd Place";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelScene baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(model, options));
        var expected = new RgbaRaster();
        baseline.Rasterize(expected, new RasterOptions { Labels = RasterLabels.Bake });
        foreach (bool responsive in new[] { false, true }) {
            string source = $"%%{{init: {{'eventmodeling': {{'useMaxWidth': {responsive.ToString().ToLowerInvariant()}}}}}}}%%\n" + model;
            PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options));
            Assert.Equal(responsive, scene.UseMaxWidth);
            var actual = new RgbaRaster();
            scene.Rasterize(actual, new RasterOptions { Labels = RasterLabels.Bake });
            Assert.Equal(expected.Width, actual.Width);
            Assert.Equal(expected.Height, actual.Height);
            Assert.True(expected.Pixels.Span.SequenceEqual(actual.Pixels.Span));
        }
    }

    [Fact]
    public void Limits_RasterPixelCapRejectsBeforeMutatingTheTarget() {
        var target = new RgbaRaster();
        PixelScene atLimit = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("%%{init: {'eventmodeling': {'padding': 2048}}}%%\neventmodeling", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        atLimit.Rasterize(target, new RasterOptions { Background = 0x13579b });
        Assert.Equal(4096, target.Width);
        Assert.Equal(4096, target.Height);
        ReadOnlyMemory<byte> prior = target.Pixels;
        byte[] first = target.Pixels.Span[..16].ToArray(), last = target.Pixels.Span[^16..].ToArray();
        Assert.Equal(new byte[] { 0x13, 0x57, 0x9b, 255 }, first[..4]);
        PixelScene beyond = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("%%{init: {'eventmodeling': {'padding': 2048.5}}}%%\neventmodeling", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        MermaidException error = Assert.Throws<MermaidException>(() => beyond.Rasterize(target));
        Assert.Contains("16 megapixels", error.Message);
        Assert.Equal(4096, target.Width);
        Assert.Equal(4096, target.Height);
        Assert.True(prior.Equals(target.Pixels));
        Assert.True(target.Pixels.Span[..16].SequenceEqual(first));
        Assert.True(target.Pixels.Span[^16..].SequenceEqual(last));
    }
}
