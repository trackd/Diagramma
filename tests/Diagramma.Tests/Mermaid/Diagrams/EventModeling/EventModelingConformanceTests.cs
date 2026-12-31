using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.EventModeling;

[Collection(SerialImaging.Name)]
public sealed class EventModelingConformanceTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "EventModeling", "reference.json")));

    public static TheoryData<string> Cases() => new(Corpus.RootElement.GetProperty("cases").EnumerateArray()
        .Select(entry => entry.GetProperty("id").GetString()!));

    public static TheoryData<string> DetectionCases() => new(Corpus.RootElement.GetProperty("detectorCases").EnumerateArray()
        .Select(entry => entry.GetProperty("id").GetString()!));

    public static TheoryData<string> RejectionCases() => new(Corpus.RootElement.GetProperty("mermaid13Rejections").EnumerateArray()
        .Select(entry => entry.GetProperty("id").GetString()!));

    [Theory]
    [MemberData(nameof(RejectionCases))]
    public void OwnLineMetadataAndTitlePrefixes_AreRejectedAsMermaid13Does(string id) {
        JsonElement entry = Corpus.RootElement.GetProperty("mermaid13Rejections").EnumerateArray()
            .Single(entry => entry.GetProperty("id").GetString() == id);
        Assert.True(entry.GetProperty("referenceErrors").GetInt32() > 0);
        using var context = new MermaidParserContext();
        Assert.True(context.ParseReused(entry.GetProperty("source").GetString()!).HasErrors);
    }

    [Theory]
    [MemberData(nameof(DetectionCases))]
    public void HeaderDetection_MatchesPinnedReference(string id) {
        JsonElement entry = Corpus.RootElement.GetProperty("detectorCases").EnumerateArray()
            .Single(entry => entry.GetProperty("id").GetString() == id);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString()!);
        bool expected = entry.GetProperty("detected").GetBoolean();
        if (entry.TryGetProperty("extension", out JsonElement extension)) {
            Assert.False(string.IsNullOrWhiteSpace(extension.GetProperty("reason").GetString()));
            expected = extension.GetProperty("detected").GetBoolean();
        }
        Assert.Equal(expected, All<EventModelingDiagram>(document).Count == 1 && !(id == "uppercase" && Refusal.In(document)));
    }

    internal static JsonElement Case(string id) => Corpus.RootElement.GetProperty("cases").EnumerateArray()
        .Single(entry => entry.GetProperty("id").GetString() == id);

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var result = new List<T>();
        foreach (T node in document.Descendants<T>())
            result.Add(node);
        return result;
    }

    private static string Kind(EventModelingKind kind) => kind switch {
        EventModelingKind.Ui => "ui",
        EventModelingKind.Processor => "pcr",
        EventModelingKind.Command => "cmd",
        EventModelingKind.ReadModel => "rmo",
        _ => "evt",
    };

    private static JsonObject? Data(SyntaxChildren<EventModelingData> data) {
        foreach (EventModelingData value in data) {
            var result = new JsonObject { ["text"] = value.GetValueText() };
            if (value.HasType)
                result["type"] = value.GetTypeText();
            return result;
        }
        return null;
    }

    private static JsonArray Array(IEnumerable<JsonObject> values) => new(values.Cast<JsonNode?>().ToArray());

    private static JsonObject Frame(EventModelingFrame frame) {
        var sources = new JsonArray();
        foreach (EventModelingSource source in frame.Sources)
            sources.Add(source.GetIdText());
        var result = new JsonObject {
            ["id"] = frame.GetIdText(),
            ["reset"] = frame.IsReset,
            ["kind"] = Kind(frame.Kind),
            ["keyword"] = frame.GetKindKeywordText(),
            ["name"] = frame.GetNameText(),
            ["sources"] = sources
        };
        if (frame.HasDataReference)
            result["dataRef"] = frame.GetDataReferenceText();
        if (Data(frame.InlineData) is JsonObject data)
            result["data"] = data;
        return result;
    }

    private static JsonArray Steps(EventModelingScenario scenario, EventModelingPhase phase) {
        var result = new JsonArray();
        foreach (EventModelingStep step in scenario.Steps) {
            if (step.Phase == phase)
                result.Add(new JsonObject { ["kind"] = Kind(step.Kind), ["keyword"] = step.GetKindKeywordText(), ["name"] = step.GetNameText() });
        }
        return result;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ReferenceCorpus_PreservesModelAndDiagnostics(string id) {
        JsonElement entry = Case(id), expected = entry.GetProperty("expected");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString()!);
        Diagnostic[] diagnostics = document.Diagnostics.ToArray();
        Assert.Equal(expected.GetProperty("errors").GetInt32(), diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        Assert.Equal(expected.GetProperty("warnings").EnumerateArray().Select(value => value.GetString()),
            diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning).Select(diagnostic => diagnostic.Code switch {
                DiagnosticCode.EventModelingUnknownSource => "EVENTMODELING_UNKNOWN_SOURCE",
                DiagnosticCode.EventModelingUnknownData => "EVENTMODELING_UNKNOWN_DATA",
                DiagnosticCode.EventModelingUnknownFrame => "EVENTMODELING_UNKNOWN_FRAME",
                DiagnosticCode.EventModelingInvalidSource => "EVENTMODELING_INVALID_SOURCE",
                _ => diagnostic.Code.ToString(),
            }).Order(StringComparer.Ordinal));
        var actual = new JsonObject {
            ["frames"] = Array(All<EventModelingFrame>(document).Select(Frame)),
            ["entities"] = Array(All<EventModelingEntity>(document).Select(entity => new JsonObject { ["name"] = entity.GetNameText() })),
            ["dataBlocks"] = Array(All<EventModelingDataBlock>(document).Select(block => new JsonObject { ["name"] = block.GetNameText(), ["data"] = Data(block.Data) })),
            ["notes"] = Array(All<EventModelingNote>(document).Select(note => new JsonObject { ["frame"] = note.GetFrameText(), ["data"] = Data(note.Data) })),
            ["gwts"] = Array(All<EventModelingScenario>(document).Select(scenario => new JsonObject {
                ["frame"] = scenario.GetFrameText(),
                ["given"] = Steps(scenario, EventModelingPhase.Given),
                ["when"] = Steps(scenario, EventModelingPhase.When),
                ["then"] = Steps(scenario, EventModelingPhase.Then),
            })),
            ["accTitle"] = All<AccessibleTitle>(document).Select(title => title.NormalizedText.ToString()).LastOrDefault() ?? "",
            ["accDescr"] = All<AccessibleDescription>(document).Select(description => description.NormalizedText.ToString()).LastOrDefault() ?? "",
        };
        if (expected.GetProperty("model").TryGetProperty("title", out _))
            actual["title"] = All<Title>(document).Select(title => title.NormalizedText.ToString()).LastOrDefault() ?? "";
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected.GetProperty("model").GetRawText()), actual),
            $"{id}: model differs from pinned reference.\nExpected: {expected.GetProperty("model")}\nActual: {actual}");
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ReferenceCorpus_PreservesFrameAndReferenceSourceSpans(string id) {
        JsonElement entry = Case(id);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString()!);
        List<EventModelingFrame> frames = All<EventModelingFrame>(document);
        JsonElement[] spans = entry.GetProperty("expected").GetProperty("frameSpans").EnumerateArray().ToArray();
        Assert.Equal(spans.Length, frames.Count);
        for (int index = 0; index < spans.Length; index++) {
            EventModelingFrame frame = frames[index];
            JsonElement expected = spans[index];
            Span(frame.Node.Span, expected.GetProperty("frame"));
            Span(frame.IdSpan, expected.GetProperty("id"));
            Span(frame.KindKeywordSpan, expected.GetProperty("kind"));
            Span(frame.NameSpan, expected.GetProperty("name"));
            if (expected.TryGetProperty("dataRef", out JsonElement reference))
                Span(frame.DataReferenceSpan, reference);
            var sources = new List<EventModelingSource>();
            foreach (EventModelingSource source in frame.Sources)
                sources.Add(source);
            JsonElement[] expectedSources = expected.GetProperty("sources").EnumerateArray().ToArray();
            Assert.Equal(expectedSources.Length, sources.Count);
            for (int source = 0; source < sources.Count; source++) {
                Span(sources[source].Node.Span, expectedSources[source].GetProperty("node"));
                Span(sources[source].IdSpan, expectedSources[source].GetProperty("id"));
            }
        }

        static void Span(SourceSpan actual, JsonElement expected) {
            Assert.Equal(expected.GetProperty("start").GetInt32(), actual.Start);
            Assert.Equal(expected.GetProperty("end").GetInt32(), actual.End);
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ReferenceCorpus_PreservesRenderedFramesAndRelationSemantics(string id) {
        JsonElement entry = Case(id), expected = entry.GetProperty("expected");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString()!);
        if (expected.GetProperty("errors").GetInt32() > 0) {
            Assert.True(document.HasErrors);
            Diagnostic[] errors = document.Diagnostics.ToArray();
            Assert.Null(OrNull.Arrange(document));
            Assert.Equal(errors, document.Diagnostics.ToArray());
            return;
        }
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        JsonElement[] frames = expected.GetProperty("model").GetProperty("frames").EnumerateArray().ToArray();
        ScenePart[] nodes = scene.Parts.Where(part => part.Kind == ScenePartKind.Node).ToArray();
        Assert.Equal(frames.Select(frame => frame.GetProperty("id").GetString()), nodes.Select(node => node.Id));
        Assert.All(nodes, node => Assert.True(node.SourceSpan.HasValue));
        JsonElement[] relations = expected.GetProperty("structure").GetProperty("relations").EnumerateArray().ToArray();
        ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(relations.Length, edges.Length);
        for (int index = 0; index < relations.Length; index++) {
            JsonElement relation = relations[index];
            Assert.True(edges[index].Directed);
            Assert.Equal(frames[relation.GetProperty("source").GetInt32()].GetProperty("id").GetString(), scene.Parts[edges[index].From].Id);
            Assert.Equal(frames[relation.GetProperty("target").GetInt32()].GetProperty("id").GetString(), scene.Parts[edges[index].To].Id);
            Assert.Equal(!relation.GetProperty("inferred").GetBoolean(), edges[index].SourceSpan.HasValue);
        }
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        XElement root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        string[] labels = root.Descendants(svg + "text").Select(element => element.Value).ToArray();
        foreach (JsonElement box in expected.GetProperty("structure").GetProperty("boxes").EnumerateArray()) {
            Assert.Contains(box.GetProperty("name").GetString(), labels);
            if (box.TryGetProperty("data", out JsonElement data)) {
                foreach (string line in data.GetString()!.Split('\n').Where(line => line.Trim().Length > 0))
                    Assert.Contains(line.Trim(), labels);
            }
        }
        foreach (JsonElement lane in expected.GetProperty("structure").GetProperty("lanes").EnumerateArray())
            Assert.Contains(lane.GetProperty("label").GetString(), labels);
    }

    public static TheoryData<string> ThemeKeys() => new([
        "emUiFill", "emUiStroke", "emProcessorFill", "emProcessorStroke", "emReadModelFill", "emReadModelStroke",
        "emCommandFill", "emCommandStroke", "emEventFill", "emEventStroke", "emSwimlaneBackgroundOdd",
        "emSwimlaneBackgroundStroke", "emRelationStroke", "emArrowhead", "emTextColor", "emSwimlaneLabelColor",
    ]);

    [Theory]
    [MemberData(nameof(ThemeKeys))]
    public void ThemeVocabulary_InvalidValuesAreDiagnosed(string key) {
        string source = $"%%{{init: {{'themeVariables': {{'{key}': 'invalid-color'}}}}}}%%\neventmodeling tf 1 evt Order";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.Contains("invalid-color", document.Text(warning.Span).ToString());
    }

    [Theory]
    [MemberData(nameof(ThemeKeys))]
    public void ThemeVocabulary_ChangesSvgAndCpuRaster(string key) {
        string source = $"%%{{init: {{'themeVariables': {{'{key}': '#123abc'}}}}}}%%\n"
            + "eventmodeling tf 1 ui Start tf 2 pcr Worker tf 3 cmd Place tf 4 rmo Orders tf 5 evt Done";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Empty(document.Diagnostics.ToArray());
        XElement root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Contains(root.Descendants().Attributes(), attribute => attribute.Value == "#123abc");
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Scale = 2, Labels = RasterLabels.Bake });
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        bool found = false;
        for (int offset = 0; offset < pixels.Length; offset += 4) {
            if (pixels[offset] == 0x12 && pixels[offset + 1] == 0x3a && pixels[offset + 2] == 0xbc && pixels[offset + 3] == 255) {
                found = true;
                break;
            }
        }
        Assert.True(found, $"{key} did not reach the CPU raster.");
    }

    [Theory]
    [InlineData("rowHeight", "80")]
    [InlineData("rowHeight", "'ignored'")]
    [InlineData("useWidth", "1200")]
    public void ReferenceIgnoredSizingOptions_PreserveScene(string key, string value) {
        const string model = "eventmodeling tf 1 ui Start tf 2 cmd Place";
        PixelScene baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(model, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'eventmodeling': {{'{key}': {value}}}}}}}%%\n" + model);
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(baseline.GetSize(), actual.GetSize());
        Assert.Equal(baseline.Parts.Select(part => (part.Kind, part.Id, part.Text)), actual.Parts.Select(part => (part.Kind, part.Id, part.Text)));
        for (int part = 0; part < baseline.Parts.Count; part++)
            Assert.Equal(baseline.PartBounds(part), actual.PartBounds(part));
        var expectedRaster = new RgbaRaster();
        var actualRaster = new RgbaRaster();
        baseline.Rasterize(expectedRaster, new RasterOptions { Labels = RasterLabels.Bake });
        actual.Rasterize(actualRaster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(expectedRaster.Pixels.ToArray(), actualRaster.Pixels.ToArray());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ConfigurationModel_RetainsRawSourceBeforeAndAfterRendering(bool inline, bool crlf) {
        string configuration = inline
            ? "{'eventmodeling': {'padding': 20, 'useMaxWidth': false, 'rowHeight': 80, 'useWidth': 1200}}"
            : "  eventmodeling:\n    padding: 20\n    useMaxWidth: false\n    rowHeight: 80\n    useWidth: 1200";
        const string arguments = "{'eventmodeling': {'padding': 30, 'useMaxWidth': true, 'rowHeight': 'ignored', 'useWidth': 2000}}";
        string source = "\uFEFF---\nconfig:" + (inline ? " " : "\n") + configuration
            + "\nunknown: 'retained'\n---\n%%{init: " + arguments + "}%%\neventmodeling tf 1 evt Order";
        if (crlf) {
            source = source.Replace("\n", "\r\n");
            configuration = configuration.Replace("\n", "\r\n");
        }
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        CheckModel();
        Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
        CheckModel();

        void CheckModel() {
            Assert.True(document.TryGetFrontMatter(out FrontMatter frontMatter));
            Assert.Equal(configuration, document.Text(frontMatter.ConfigSpan).ToString());
            Assert.True(frontMatter.TryGetEntry("config", out FrontMatterEntry config));
            Assert.Equal(configuration, config.RawValue.ToString());
            Assert.Equal(!inline, config.IsBlock);
            Assert.True(frontMatter.TryGetEntry("unknown", out FrontMatterEntry unknown));
            Assert.Equal("'retained'", unknown.RawValue.ToString());
            Assert.Equal("retained", unknown.Value.ToString());
            Directive directive = Assert.Single(All<Directive>(document));
            Assert.Equal(arguments, directive.Arguments.ToString());
            Assert.Equal(arguments, document.Text(directive.ArgumentsSpan).ToString());
        }
    }

    [Fact]
    public void ModelOnlyDeclarations_AreRetainedWithoutInventingVisualParts() {
        const string source = "eventmodeling entity Order tf 1 evt Order\n"
            + "data Unused {\n  UnreferencedContent\n}\nnote 1 {\n  NoteContent\n}\ngwt 1 given evt Order then evt Order";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Single(All<EventModelingEntity>(document));
        Assert.Single(All<EventModelingDataBlock>(document));
        Assert.Single(All<EventModelingNote>(document));
        Assert.Single(All<EventModelingScenario>(document));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Single(scene.Parts);
        Assert.Equal("1", scene.Parts[0].Id);
        string output = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.DoesNotContain("UnreferencedContent", output);
        Assert.DoesNotContain("NoteContent", output);
    }
}
