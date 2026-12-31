using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Families;

[Collection(SerialImaging.Name)]
public sealed class LastElevenCompletionTests {
    private static readonly string[] Types = ["agentflow", "block", "class", "flowchart", "flowchart-lanes", "gantt", "info", "railroad", "usecase", "wardley", "xychart"];
    private static JsonDocument Corpus(string type) => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", type + ".json")));
    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var result = new List<T>();
        foreach (T item in document.Descendants<T>())
            result.Add(item);
        return result;
    }
    public static TheoryData<string, string, bool> Cases {
        get {
            var result = new TheoryData<string, string, bool>();
            foreach (string type in Types) {
                using JsonDocument corpus = Corpus(type);
                foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray()) {
                    foreach (bool crlf in new[] { false, true })
                        result.Add(type, entry.GetProperty("id").GetString()!, crlf);
                }
            }
            return result;
        }
    }
    private static IEnumerable<JsonElement> Blocks(JsonElement blocks) {
        foreach (JsonElement block in blocks.EnumerateArray()) {
            yield return block;
            if (block.TryGetProperty("children", out JsonElement children)) {
                foreach (JsonElement child in Blocks(children))
                    yield return child;
            }
        }
    }
    private static IEnumerable<(string Kind, string Text)> RailroadLeaves(JsonElement element) {
        if (element.ValueKind == JsonValueKind.Array) {
            foreach (JsonElement child in element.EnumerateArray()) {
                foreach ((string Kind, string Text) leaf in RailroadLeaves(child))
                    yield return leaf;
            }
        }
        else if (element.ValueKind == JsonValueKind.Object) {
            if (element.TryGetProperty("type", out JsonElement type) && type.GetString() is "terminal" or "nonterminal")
                yield return (type.GetString()!, element.GetProperty(type.GetString() == "terminal" ? "value" : "name").GetString()!);
            foreach (JsonProperty property in element.EnumerateObject()) {
                if (property.Value.ValueKind is JsonValueKind.Array or JsonValueKind.Object) {
                    foreach ((string Kind, string Text) leaf in RailroadLeaves(property.Value))
                        yield return leaf;
                }
            }
        }
    }
    [Theory]
    [MemberData(nameof(Cases))]
    public void ReferenceCore_GrammarModelsTopologyAndSourceRetention(string type, string id, bool crlf) {
        using JsonDocument corpus = Corpus(type);
        JsonElement entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        if (type == "class" && id == "identifierWhitespace") {
            Assert.False(document.HasErrors);
            Assert.Contains(All<ClassNode>(document), item => item.Id.SequenceEqual("Recovered"));
            Assert.Contains(All<ClassNode>(document), item => item.Id.SequenceEqual("wat B"));
            PixelScene spacedScene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
            ScenePart edge = Assert.Single(spacedScene.Parts, part => part.Kind == ScenePartKind.Edge);
            Assert.Equal(("A", "watB"), (spacedScene.Parts[edge.From].Id, spacedScene.Parts[edge.To].Id));
            return;
        }
        bool expectedError = entry.GetProperty("error").GetBoolean();
        if (expectedError && !document.HasErrors)
            OrNull.Arrange(document);
        Assert.Equal(expectedError, document.HasErrors);
        if (document.HasErrors)
            return;
        if (id == "empty") {
            if (type is "info" or "wardley" or "agentflow" or "flowchart" or "flowchart-lanes" or "railroad" or "usecase" or "gantt" or "block") {
                Assert.IsType<PixelScene>(OrNull.Arrange(document));
                Assert.False(document.HasErrors);
            }
            else {
                Assert.Null(OrNull.Arrange(document));
                Assert.True(document.HasErrors);
            }
            return;
        }
        JsonElement model = entry.GetProperty("model");
        if (model.TryGetProperty("title", out JsonElement expectedTitle)) {
            Assert.True(document.TryGetTitle(out SourceSpan title));
            Assert.Equal(expectedTitle.GetString(), MermaidText.Decode(document.Text(title).Trim('"')));
        }
        if (model.TryGetProperty("accTitle", out JsonElement accessTitle))
            Assert.Equal(accessTitle.GetString(), string.Join("", All<AccessibleTitle>(document).Select(item => item.NormalizedText.ToString())));
        if (model.TryGetProperty("accDescr", out JsonElement accessDescription))
            Assert.Equal(accessDescription.GetString(), string.Join("", All<AccessibleDescription>(document).Select(item => item.NormalizedText.ToString())));
        switch (type) {
            case "class": {
                List<ClassNode> classes = All<ClassNode>(document);
                Assert.Equal(model.GetProperty("classes").EnumerateArray().Select(item => item.GetProperty("id").GetString()), classes.Select(item => item.Id.ToString()));
                List<ClassRelation> relations = All<ClassRelation>(document);
                JsonElement[] expected = model.GetProperty("relations").EnumerateArray().ToArray();
                Assert.Equal(expected.Length, relations.Count);
                for (int i = 0; i < relations.Count; i++) {
                    Assert.Equal(expected[i].GetProperty("start").GetProperty("id").GetString(), relations[i].From.Id.ToString());
                    Assert.Equal(expected[i].GetProperty("end").GetProperty("id").GetString(), relations[i].To.Id.ToString());
                }
                List<ClassMember> members = All<ClassMember>(document);
                foreach (JsonElement reference in model.GetProperty("classes").EnumerateArray()) {
                    ClassMember[] actual = members.Where(item => item.Owner.Id.SequenceEqual(reference.GetProperty("id").GetString())).ToArray();
                    JsonElement[] expectedMembers = reference.GetProperty("attributes").EnumerateArray().Concat(reference.GetProperty("methods").EnumerateArray()).ToArray();
                    Assert.Equal(expectedMembers.Length, actual.Length);
                    foreach (JsonElement member in expectedMembers) {
                        ClassMember found = Assert.Single(actual, item => item.Name.SequenceEqual(member.GetProperty("name").GetString()));
                        Assert.Equal(member.GetProperty("kind").GetString() == "method", found.Kind == ClassMemberKind.Method);
                        Assert.Equal(member.GetProperty("parameters").GetString(), found.Parameters.ToString());
                        Assert.Equal(member.GetProperty("returnType").GetString(), found.ReturnType.ToString());
                    }
                }
                break;
            }
            case "block": {
                JsonElement[] expected = Blocks(model.GetProperty("blocks")).Where(item => item.GetProperty("type").GetString() is not ("space" or "composite")).ToArray();
                Assert.Equal(expected.Select(item => item.GetProperty("id").GetString()), All<BlockNode>(document).Select(item => item.Id.ToString()));
                Assert.Equal(model.GetProperty("edges").GetArrayLength(), All<BlockEdge>(document).Count);
                break;
            }
            case "gantt": {
                List<GanttTask> tasks = All<GanttTask>(document);
                JsonElement[] expected = model.GetProperty("tasks").EnumerateArray().ToArray();
                Assert.Equal(expected.Length, tasks.Count);
                for (int i = 0; i < tasks.Count; i++) {
                    Assert.Equal(expected[i].GetProperty("text").GetString(), tasks[i].Label.ToString());
                    if (tasks[i].HasId)
                        Assert.Equal(expected[i].GetProperty("id").GetString(), tasks[i].Id.ToString());
                    Assert.Equal(expected[i].GetProperty("end").GetString(), tasks[i].End.ToString());
                    if (expected[i].TryGetProperty("start", out JsonElement start))
                        Assert.Equal(start.GetString(), tasks[i].Start.ToString());
                    foreach (string tag in new[] { "done", "active", "crit", "milestone" }) {
                        GanttTags flag = Enum.Parse<GanttTags>(tag == "crit" ? "Critical" : char.ToUpperInvariant(tag[0]) + tag[1..]);
                        Assert.Equal(expected[i].GetProperty("tags").EnumerateArray().Any(item => item.GetString() == tag), (tasks[i].Tags & flag) != 0);
                    }
                    if (tasks[i].StartKind == GanttStartKind.Date)
                        Assert.Equal(DateTime.ParseExact(tasks[i].Start.ToString(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), tasks[i].StartDate);
                }
                Assert.Equal(model.GetProperty("sections").EnumerateArray().Select(item => item.GetProperty("text").GetString()), All<GanttSection>(document).Select(item => item.Name.ToString()));
                break;
            }
            case "info":
                Assert.Equal(model.GetProperty("showInfo").GetBoolean(), Assert.Single(All<InfoDiagram>(document)).HasShowInfo);
                break;
            case "railroad": {
                Assert.Equal(model.GetProperty("rules").EnumerateArray().Select(item => item.GetProperty("name").GetString()), All<RailroadRule>(document).Select(item => item.Name.ToString()));
                (string Kind, string Text)[] expected = model.GetProperty("rules").EnumerateArray().SelectMany(item => RailroadLeaves(item.GetProperty("definition"))).ToArray();
                (string Kind, string Text)[] actual = All<RailroadElement>(document).Where(item => item.Kind is RailroadElementKind.Terminal or RailroadElementKind.NonTerminal)
                    .Select(item => (Kind: item.Kind == RailroadElementKind.Terminal ? "terminal" : "nonterminal", Text: item.Text.ToString())).ToArray();
                Assert.Equal(expected, actual);
                break;
            }
            case "wardley": {
                List<WardleyComponent> authored = All<WardleyComponent>(document);
                var components = authored.Where(item => !authored.Any(later => later.Node.Span.Start > item.Node.Span.Start && later.Name.SequenceEqual(item.Name))).ToList();
                JsonElement[] expected = model.GetProperty("nodes").EnumerateArray().ToArray();
                Assert.Equal(expected.Length, components.Count);
                for (int i = 0; i < components.Count; i++) {
                    Assert.Equal(expected[i].GetProperty("label").GetString(), components[i].Name.ToString());
                    double visibility = components[i].Visibility;
                    if (components[i].Kind == WardleyComponentKind.Pipeline) {
                        string parent = new WardleyPipeline(components[i].Node.Parent).Name.ToString();
                        visibility = authored.Last(item => item.Name.SequenceEqual(parent) && item.Kind != WardleyComponentKind.Pipeline).Visibility;
                    }
                    Assert.Equal(expected[i].GetProperty("y").GetDouble(), visibility, 8);
                    Assert.Equal(expected[i].GetProperty("x").GetDouble(), components[i].Evolution, 8);
                    Assert.Equal(expected[i].GetProperty("inertia").GetBoolean(), components[i].HasInertia);
                }
                Assert.Equal(model.GetProperty("links").GetArrayLength(), All<WardleyLink>(document).Count);
                break;
            }
            case "xychart": {
                List<CartesianSeries> series = All<CartesianSeries>(document);
                JsonElement[] expected = model.GetProperty("plots").EnumerateArray().ToArray();
                Assert.Equal(expected.Length, series.Count);
                for (int i = 0; i < series.Count; i++) {
                    var values = new List<double>();
                    foreach (CartesianValue value in series[i].Values)
                        values.Add(value.Value);
                    Assert.Equal(expected[i].GetProperty("values").EnumerateArray().Select(item => item.GetDouble()), values);
                }
                if (model.GetProperty("xAxis").GetProperty("kind").GetString() == "band")
                    Assert.Equal(model.GetProperty("xAxis").GetProperty("categories").EnumerateArray().Select(item => item.GetString()), All<CartesianCategory>(document).Select(item => item.Text.ToString()));
                break;
            }
        }
        (SyntaxKind Kind, SourceSpan Span, int Parent, string Text)[] snapshot = All<SyntaxNode>(document).Select(item => (item.Kind, item.Span, Parent: item.Parent.Index, Text: item.Text.ToString())).ToArray();
        PixelScene? rendered = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        if (type == "gantt" && id == "cycle") {
            // Cyclic intervals diagnose rather than inventing task dates.
            Assert.Null(rendered);
            Assert.Equal(DiagnosticCode.GanttDependencyCycle, Assert.Single(document.Diagnostics.ToArray()).Code);
            return;
        }
        if (type == "gantt" && id == "missing")
            Assert.Equal(DiagnosticCode.GanttUnknownReference, Assert.Single(document.Diagnostics.ToArray()).Code);
        PixelScene scene = Assert.IsType<PixelScene>(rendered);
        Assert.False(document.HasErrors);
        Assert.Equal(snapshot, All<SyntaxNode>(document).Select(item => (item.Kind, item.Span, Parent: item.Parent.Index, Text: item.Text.ToString())).ToArray());
        if (entry.TryGetProperty("scheduled", out JsonElement scheduled)) {
            ScheduleContent content = Assert.IsType<ScheduleContent>(scene.Chart!.Model.Content);
            Assert.Equal(scheduled.GetArrayLength(), content.Items.Count);
            for (int i = 0; i < content.Items.Count; i++) {
                Assert.Equal(scheduled[i].GetProperty("label").GetString(), content.Items[i].Name);
                Assert.Equal(scheduled[i].GetProperty("start").GetString(), content.Items[i].Start.ToString("yyyy-MM-dd'T'HH:mm:ss.fff", System.Globalization.CultureInfo.InvariantCulture));
                Assert.Equal(scheduled[i].GetProperty("end").GetString(), content.Items[i].End.ToString("yyyy-MM-dd'T'HH:mm:ss.fff", System.Globalization.CultureInfo.InvariantCulture));
            }
        }
        CheckGraph(type, model, scene);
        if (type == "flowchart-lanes" && id == "groupToGroup") {
            int edge = scene.Parts.ToList().FindIndex(part => part.Kind == ScenePartKind.Edge);
            (System.Numerics.Vector2 min, System.Numerics.Vector2 max) = scene.PartBounds(edge);
            Assert.True((max - min).Length() >= 16, "Touching groups must have a visible connector.");
        }
    }

    private static void CheckGraph(string type, JsonElement model, PixelScene scene) {
        ScenePart[] nodes = scene.Parts.Where(part => part.Kind == ScenePartKind.Node).ToArray();
        ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        if (type is "agentflow" or "flowchart" or "flowchart-lanes") {
            HashSet<string?> groupIds = model.TryGetProperty("subgraphs", out JsonElement groups) ? groups.EnumerateArray().Select(item => item.GetProperty("id").GetString()).ToHashSet() : [];
            JsonElement[] expected = model.GetProperty("vertices").EnumerateArray().Where(item => !groupIds.Contains(item.GetProperty("id").GetString())).ToArray();
            Assert.Equal(expected.Length, nodes.Length);
            foreach (JsonElement reference in expected) {
                ScenePart node = Assert.Single(nodes, item => item.Id == reference.GetProperty("id").GetString());
                Assert.Equal(reference.GetProperty("text").GetString(), node.Text);
            }
            JsonElement[] relations = model.GetProperty("edges").EnumerateArray().ToArray();
            Assert.Equal(relations.Length, edges.Length);
            for (int i = 0; i < edges.Length; i++) {
                Assert.Equal(relations[i].GetProperty("start").GetString(), scene.Parts[edges[i].From].Id);
                Assert.Equal(relations[i].GetProperty("end").GetString(), scene.Parts[edges[i].To].Id);
                Assert.Equal(relations[i].GetProperty("text").GetString(), edges[i].Text);
            }
        }
        if (type == "usecase") {
            JsonElement[] expected = model.GetProperty("actors").EnumerateArray().Concat(model.GetProperty("useCases").EnumerateArray()).ToArray();
            Assert.Equal(expected.Length, nodes.Length);
            foreach (JsonElement reference in expected) {
                ScenePart node = Assert.Single(nodes, item => item.Id == reference.GetProperty("id").GetString());
                Assert.Contains(reference.GetProperty("label").GetString()!, node.Text);
            }
            Assert.Equal(model.GetProperty("relationships").GetArrayLength(), edges.Length);
        }
    }

    public static TheoryData<string, int> Exports {
        get {
            var result = new TheoryData<string, int>();
            foreach (string type in Types) {
                foreach (int width in new[] { 240, 1000 })
                    result.Add(type, width);
            }

            return result;
        }
    }
    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    [InlineData("LR")]
    [InlineData("RL")]
    public void SwimlaneGroupEndpoints_FitSceneInEveryDirection(string direction) {
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused($"swimlane-beta {direction}\nsubgraph L\na[Request]\nend\nsubgraph M\nb[Reply]\nend\na --> M\nL --> b\nL --> M\na --> b");
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Equal(4, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
            for (int i = 0; i < scene.Parts.Count; i++) {
                (System.Numerics.Vector2 min, System.Numerics.Vector2 max) = scene.PartBounds(i);
                Assert.InRange(min.X, 0, scene.GetSize().Width);
                Assert.InRange(min.Y, 0, scene.GetSize().Height);
                Assert.InRange(max.X, min.X, scene.GetSize().Width);
                Assert.InRange(max.Y, min.Y, scene.GetSize().Height);
            }
        }
    }
    [Theory]
    [MemberData(nameof(Exports))]
    public void CoreExports_ReadableSvgFiniteBoundsAndCpuPixels(string type, int width) {
        using JsonDocument corpus = Corpus(type);
        string source = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == "basic").GetProperty("source").GetString()!;
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme, Width = width }));
            Assert.False(document.HasErrors);
            string[] labels = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value).ToArray();
            string[] expectedLabels = type switch {
                "agentflow" => ["Request", "Ready", "Yes", "Deliver", "Failed"],
                "block" => ["Input", "Validate", "Store"],
                "class" => ["Animal", "Dog", "age", "speak", "run"],
                "flowchart" => ["Start", "Ready?", "Yes", "No", "Done"],
                "flowchart-lanes" => ["Client", "Server", "Request", "Process", "Reply"],
                "gantt" => ["Release", "Build", "Compile", "Test", "Ship"],
                "railroad" => ["expr", "term", "+", "number", "name"],
                "usecase" => ["Customer", "Shop", "Browse", "Checkout", "include"],
                "wardley" => ["Tea", "User", "Kettle"],
                "xychart" => ["Throughput", "Operations", "Jan", "Feb", "Mar"],
                _ => [],
            };
            Assert.NotEmpty(labels);
            foreach (string expected in expectedLabels)
                Assert.Contains(labels, label => label.Contains(expected, StringComparison.Ordinal));
            var raster = new RgbaRaster();
            scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
            Assert.InRange(raster.Width, 1, 16384);
            Assert.InRange(raster.Height, 1, 16384);
            ReadOnlySpan<byte> pixels = raster.Pixels.Span;
            bool ink = false;
            for (int i = 4; i < pixels.Length && !ink; i += 4)
                ink = !pixels.Slice(i, 4).SequenceEqual(pixels[..4]);
            Assert.True(ink);
            for (int i = 0; i < scene.Parts.Count; i++) {
                (System.Numerics.Vector2 min, System.Numerics.Vector2 max) = scene.PartBounds(i);
                Assert.True(float.IsFinite(min.X) && float.IsFinite(min.Y) && float.IsFinite(max.X) && float.IsFinite(max.Y));
                Assert.InRange(min.X, 0, raster.Width);
                Assert.InRange(min.Y, 0, raster.Height);
                Assert.InRange(max.X, min.X, raster.Width);
                Assert.InRange(max.Y, min.Y, raster.Height);
            }
        }
    }
}
