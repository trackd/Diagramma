using System.Numerics;
using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Conformance;

public sealed class RenderedSemanticParityTests {
    private static JsonDocument Corpus() => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", "render-semantics.json")));
    private static JsonElement Entry(JsonDocument corpus, string id) => corpus.RootElement.GetProperty("cases").EnumerateArray().Single(entry => entry.GetProperty("id").GetString() == id);
    private static PixelScene Render(JsonElement entry, bool modern) => Assert.IsType<PixelScene>(MermaidDiagram.Arrange(entry.GetProperty("source").GetString()!, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
    private static string[] Strings(JsonElement array) => array.EnumerateArray().Select(value => value.GetString()!).ToArray();
    private static string Normalize(string value) => string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    public static TheoryData<string, bool> ReferenceCases => Cases();
    public static TheoryData<string, bool> C4Cases => Cases("c4");
    public static TheoryData<string, bool> BlockCases => Cases("block");
    public static TheoryData<string, bool> GitCases => Cases("gitgraph");
    private static TheoryData<string, bool> Cases(string? type = null) {
        using JsonDocument corpus = Corpus();
        var data = new TheoryData<string, bool>();
        foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray()) {
            if (type is null || entry.GetProperty("type").GetString() == type) {
                foreach (bool modern in new[] { false, true })
                    data.Add(entry.GetProperty("id").GetString()!, modern);
            }
        }

        return data;
    }
    private static object[] SyntaxSnapshot(MermaidDocument document) {
        var rows = new List<object>();
        foreach (SyntaxNode node in document.Descendants<SyntaxNode>())
            rows.Add((node.Kind, node.Span, Parent: node.Parent.Index, Text: node.Text.ToString()));
        return rows.ToArray();
    }
    [Theory]
    [MemberData(nameof(GitCases))]
    public void GitGraph_KeepNativeParentsBranchesAndRelativeCommitPositions(string id, bool modern) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = Entry(corpus, id);
        PixelScene scene = Render(entry, modern);
        JsonElement expected = entry.GetProperty("expected");
        JsonElement[] commits = expected.GetProperty("commits").EnumerateArray().ToArray();
        Assert.Equal(commits.Select(commit => commit.GetProperty("id").GetString()).Order(StringComparer.Ordinal), scene.Parts.Where(part => part.Kind == ScenePartKind.Node).Select(part => part.Id).Order(StringComparer.Ordinal));
        Assert.Equal(Strings(expected.GetProperty("branches")), scene.Parts.Where(part => part.Kind == ScenePartKind.Group).Select(part => part.Id).Order(StringComparer.Ordinal));
        (ScenePart Part, int Index)[] edges = scene.Parts.Select((part, index) => (Part: part, Index: index)).Where(item => item.Part.Kind == ScenePartKind.Edge).ToArray();
        JsonElement[] native = expected.GetProperty("edges").EnumerateArray().ToArray();
        Assert.Equal(native.Length, edges.Length);
        var positions = new Dictionary<string, Vector2>(StringComparer.Ordinal);
        for (int i = 0; i < native.Length; i++) {
            (ScenePart Part, int Index) edge = edges[i];
            string from = scene.Parts[edge.Part.From].Id, to = scene.Parts[edge.Part.To].Id;
            Assert.Equal(native[i].GetProperty("from").GetString(), from);
            Assert.Equal(native[i].GetProperty("to").GetString(), to);
            Vector2[] route = Assert.Single(scene.PartAreas.ToArray(), area => area.Part == edge.Index && area.Line).Points!;
            Assert.True(route.Length >= 2);
            Remember(from, route[0], edge.Part.From);
            Remember(to, route[^1], edge.Part.To);
        }
        Assert.Equal(commits.Length, positions.Count);
        foreach (JsonElement first in commits) {
            foreach (JsonElement second in commits) {
                Vector2 delta = positions[second.GetProperty("id").GetString()!] - positions[first.GetProperty("id").GetString()!];
                Assert.Equal(Math.Sign(second.GetProperty("x").GetDouble() - first.GetProperty("x").GetDouble()), Math.Sign(delta.X));
                Assert.Equal(Math.Sign(second.GetProperty("y").GetDouble() - first.GetProperty("y").GetDouble()), Math.Sign(delta.Y));
            }
        }

        void Remember(string key, Vector2 point, int part) {
            (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(part);
            Assert.Equal(point, Vector2.Clamp(point, bounds.Min, bounds.Max));
            if (positions.TryGetValue(key, out Vector2 previous))
                Assert.InRange(Vector2.Distance(previous, point), 0, 0.01f);
            else
                positions.Add(key, point);
        }
    }
    [Theory]
    [MemberData(nameof(BlockCases))]
    public void BlockRoutes_KeepNativeBlocksAndConnectTheNativeEndpoints(string id, bool modern) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = Entry(corpus, id);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString()!);
        object[] before = SyntaxSnapshot(document);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        JsonElement expected = entry.GetProperty("expected");
        Assert.Equal(Strings(expected.GetProperty("blocks")), scene.Parts.Where(part => part.Kind is ScenePartKind.Node or ScenePartKind.Group).Select(part => part.Id).Order(StringComparer.Ordinal));
        (ScenePart Part, int Index)[] edges = scene.Parts.Select((part, index) => (Part: part, Index: index)).Where(item => item.Part.Kind == ScenePartKind.Edge).ToArray();
        JsonElement[] native = expected.GetProperty("edges").EnumerateArray().ToArray();
        Assert.Equal(native.Length, edges.Length);
        for (int i = 0; i < native.Length; i++) {
            (ScenePart Part, int Index) edge = edges[i];
            Assert.Equal(native[i].GetProperty("from").GetString(), scene.Parts[edge.Part.From].Id);
            Assert.Equal(native[i].GetProperty("to").GetString(), scene.Parts[edge.Part.To].Id);
            Vector2[] route = Assert.Single(scene.PartAreas.ToArray(), area => area.Part == edge.Index && area.Line).Points!;
            Assert.True(route.Length >= 2);
            (Vector2 Min, Vector2 Max) from = scene.PartBounds(edge.Part.From);
            (Vector2 Min, Vector2 Max) to = scene.PartBounds(edge.Part.To);
            Assert.InRange(Vector2.Distance(route[0], Vector2.Clamp(route[0], from.Min, from.Max)), 0, 0.01f);
            Assert.InRange(Vector2.Distance(route[^1], Vector2.Clamp(route[^1], to.Min, to.Max)), 0, 0.01f);
        }
        Assert.False(document.HasErrors);
        Assert.Equal(before, SyntaxSnapshot(document));
    }
    [Theory]
    [MemberData(nameof(C4Cases))]
    public void C4Boundaries_KeepNativeMembershipAndSource(string id, bool modern) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = Entry(corpus, id);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString()!);
        object[] before = SyntaxSnapshot(document);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        JsonElement[] members = entry.GetProperty("expected").GetProperty("members").EnumerateArray().ToArray();
        Assert.Equal(members.Length, scene.Parts.Count);
        int Find(string key) {
            return Assert.Single(scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Id == key).Index;
        }

        foreach (JsonElement member in members) {
            int index = Find(member.GetProperty("id").GetString()!);
            Assert.Equal(member.GetProperty("group").GetBoolean() ? ScenePartKind.Group : ScenePartKind.Node, scene.Parts[index].Kind);
            JsonElement parent = member.GetProperty("parent");
            if (parent.ValueKind == JsonValueKind.Null)
                continue;
            (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(Find(parent.GetString()!));
            (Vector2 Min, Vector2 Max) own = scene.PartBounds(index);
            Assert.Equal(own.Min, Vector2.Clamp(own.Min, bounds.Min, bounds.Max));
            Assert.Equal(own.Max, Vector2.Clamp(own.Max, bounds.Min, bounds.Max));
        }
        Assert.False(document.HasErrors);
        Assert.Equal(before, SyntaxSnapshot(document));
    }
    [Theory]
    [MemberData(nameof(ReferenceCases))]
    public void VisibleLabels_MatchTheNativeRenderedContent(string id, bool modern) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = Entry(corpus, id);
        PixelScene scene = Render(entry, modern);
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        string Content(string value) {
            return entry.GetProperty("type").GetString() == "sequence" && value is "[Found]" or "[Missing]" or "[Retry]" ? value[1..^1] : value;
        }

        string[] actual = svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => Content(Normalize(element.Value))).Where(value => value.Length > 0).Order(StringComparer.Ordinal).ToArray();
        JsonElement expected = entry.GetProperty("expected");
        // Every theme draws Mermaid 13's text.
        Assert.Equal(Strings(expected.GetProperty("visibleText")).Select(Content).Order(StringComparer.Ordinal), actual);
    }
    [Theory]
    [InlineData("flowchart-branches", false)]
    [InlineData("flowchart-branches", true)]
    [InlineData("flowchart-cycle", false)]
    [InlineData("flowchart-cycle", true)]
    [InlineData("state-transitions", false)]
    [InlineData("state-transitions", true)]
    [InlineData("class-markers", false)]
    [InlineData("class-markers", true)]
    [InlineData("entity-cardinality", false)]
    [InlineData("entity-cardinality", true)]
    public void GraphRoutes_ConnectTheNodesInTheNativeRenderedTopology(string id, bool modern) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = Entry(corpus, id);
        PixelScene scene = Render(entry, modern);
        JsonElement expected = entry.GetProperty("expected");
        Assert.Equal(Strings(expected.GetProperty("nodes")), scene.Parts.Where(part => part.Kind == ScenePartKind.Node).Select(part => part.Id).Order(StringComparer.Ordinal).ToArray());
        (ScenePart Part, int Index)[] actual = scene.Parts.Select((part, index) => (Part: part, Index: index)).Where(item => item.Part.Kind == ScenePartKind.Edge).ToArray();
        JsonElement[] edges = expected.GetProperty("edges").EnumerateArray().ToArray();
        Assert.Equal(edges.Length, actual.Length);
        for (int i = 0; i < edges.Length; i++) {
            (ScenePart Part, int Index) edge = actual[i];
            Assert.Equal(edges[i].GetProperty("from").GetString(), scene.Parts[edge.Part.From].Id);
            Assert.Equal(edges[i].GetProperty("to").GetString(), scene.Parts[edge.Part.To].Id);
            SceneArea[] pieces = scene.PartAreas.ToArray().Where(area => area.Part == edge.Index && area.Line).ToArray();
            Assert.NotEmpty(pieces);
            Vector2 start = pieces[0].Points![0], end = pieces[^1].Points![^1];
            (Vector2 Min, Vector2 Max) from = scene.PartBounds(edge.Part.From);
            (Vector2 Min, Vector2 Max) to = scene.PartBounds(edge.Part.To);
            static float Distance(Vector2 point, (Vector2 Min, Vector2 Max) bounds) {
                return Vector2.Distance(point, Vector2.Clamp(point, bounds.Min, bounds.Max));
            }
            // A retained open path can run either way; arrowheads determine direction.
            if (Distance(start, to) < Distance(start, from))
                (start, end) = (end, start);
            Assert.InRange(Distance(start, from), 0, 24);
            Assert.InRange(Distance(end, to), 0, 24);
            Assert.True(Distance(start, from) < Distance(start, to));
            Assert.True(Distance(end, to) < Distance(end, from));
        }
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FlowchartGrouping_ContainsOnlyItsAuthoredNodes(bool modern) {
        using JsonDocument corpus = Corpus();
        PixelScene scene = Render(Entry(corpus, "flowchart-branches"), modern);
        int group = Assert.Single(scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Kind == ScenePartKind.Group).Index;
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(group);
        foreach ((ScenePart Part, int Index) item in scene.Parts.Select((part, index) => (Part: part, Index: index)).Where(item => item.Part.Kind == ScenePartKind.Node)) {
            (Vector2 Min, Vector2 Max) node = scene.PartBounds(item.Index);
            if (item.Part.Id == "E") {
                Assert.True(node.Min.X > bounds.Max.X || node.Min.Y > bounds.Max.Y || node.Max.X < bounds.Min.X || node.Max.Y < bounds.Min.Y);
            }
            else {
                Assert.Equal(node.Min, Vector2.Clamp(node.Min, bounds.Min, bounds.Max));
                Assert.Equal(node.Max, Vector2.Clamp(node.Max, bounds.Min, bounds.Max));
            }
        }
    }
    [Theory]
    [InlineData("kanban-columns", false)]
    [InlineData("kanban-columns", true)]
    [InlineData("kanban-metadata", false)]
    [InlineData("kanban-metadata", true)]
    public void KanbanCards_StayInsideTheirNativeColumns(string id, bool modern) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = Entry(corpus, id);
        PixelScene scene = Render(entry, modern);
        JsonElement[] columns = entry.GetProperty("expected").GetProperty("columns").EnumerateArray().ToArray();
        Assert.Equal(columns.Length, scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
        Assert.Equal(columns.Sum(column => column.GetProperty("cards").GetArrayLength()), scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        int Find(string key) {
            return Assert.Single(scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Id == key).Index;
        }

        foreach (JsonElement column in columns) {
            (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(Find(column.GetProperty("id").GetString()!));
            float previous = bounds.Min.Y;
            foreach (string card in Strings(column.GetProperty("cards"))) {
                (Vector2 Min, Vector2 Max) box = scene.PartBounds(Find(card));
                Assert.Equal(box.Min, Vector2.Clamp(box.Min, bounds.Min, bounds.Max));
                Assert.Equal(box.Max, Vector2.Clamp(box.Max, bounds.Min, bounds.Max));
                Assert.True(box.Min.Y > previous);
                previous = box.Max.Y;
            }
        }
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IshikawaCauses_KeepNativeParentsAndConnectToTheirParentBones(bool modern) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = Entry(corpus, "ishikawa-causes");
        PixelScene scene = Render(entry, modern);
        JsonElement[] expected = entry.GetProperty("expected").GetProperty("causes").EnumerateArray().ToArray();
        Assert.Equal(expected.Length, scene.Parts.Count);
        foreach (JsonElement cause in expected) {
            (ScenePart Part, int Index) actual = Assert.Single(scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Text == cause.GetProperty("text").GetString());
            Assert.Equal(ScenePartKind.Node, actual.Part.Kind);
            if (cause.GetProperty("parent").ValueKind == JsonValueKind.Null) {
                Assert.Equal(-1, actual.Part.From);
                continue;
            }
            Assert.Equal(cause.GetProperty("parent").GetString(), scene.Parts[actual.Part.From].Text);
            SceneArea bone = Assert.Single(scene.PartAreas.ToArray(), area => area.Part == actual.Index && area.Line);
            if (scene.Parts[actual.Part.From].From < 0)
                continue;
            SceneArea parent = Assert.Single(scene.PartAreas.ToArray(), area => area.Part == actual.Part.From && area.Line);
            Vector2 a = parent.Points![0], along = parent.Points[^1] - a;
            Vector2 junction = bone.Points![0];
            float t = Vector2.Dot(junction - a, along) / along.LengthSquared();
            Assert.InRange(t, 0, 1);
            Assert.InRange(Vector2.Distance(junction, a + (along * t)), 0, 0.01f);
        }
    }
    [Fact]
    public void SequenceRendering_MatchesNativeParticipantsMessageEndpointsAndFragments() {
        using JsonDocument corpus = Corpus();
        JsonElement entry = Entry(corpus, "sequence-frames");
        PixelScene scene = Render(entry, true);
        JsonElement expected = entry.GetProperty("expected");
        Assert.Equal(Strings(expected.GetProperty("participants")), scene.Parts.Where(part => part.Kind == ScenePartKind.Node).Select(part => part.Id).ToArray());
        ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        JsonElement[] messages = expected.GetProperty("messages").EnumerateArray().ToArray();
        Assert.Equal(messages.Length, edges.Length);
        for (int i = 0; i < edges.Length; i++) {
            Assert.Equal(messages[i].GetProperty("from").GetString(), scene.Parts[edges[i].From].Id);
            Assert.Equal(messages[i].GetProperty("to").GetString(), scene.Parts[edges[i].To].Id);
            Assert.True(edges[i].Directed);
        }
        Assert.Equal(Strings(expected.GetProperty("fragments")), scene.Parts.Where(part => part.Kind == ScenePartKind.Group).Select(part => part.Text.Split(' ')[0]).Order(StringComparer.Ordinal).ToArray());
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note && part.Text == "Waiting");
    }
    [Theory]
    [InlineData("packet-fields", false)]
    [InlineData("packet-fields", true)]
    [InlineData("packet-split-field", false)]
    [InlineData("packet-split-field", true)]
    public void PacketRendering_MatchesNativeFieldRangesAndSplitPieceCounts(string id, bool modern) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = Entry(corpus, id);
        PixelScene scene = Render(entry, modern);
        string[] pieces = Strings(entry.GetProperty("expected").GetProperty("fieldPieces"));
        string[] ranges = scene.Parts.Where(part => part.Kind == ScenePartKind.Node).Select(part => part.Text.Split(':')[0]).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(pieces.Distinct().Order(StringComparer.Ordinal).ToArray(), ranges);
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Equal(pieces.Length, svg.Descendants().Count(element => element.Name.LocalName == "rect" && element.Attribute("stroke") is not null));
    }
}
