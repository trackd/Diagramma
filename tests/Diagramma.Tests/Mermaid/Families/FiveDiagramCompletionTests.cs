using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Families;

[Collection(SerialImaging.Name)]
public sealed class FiveDiagramCompletionTests {
    private static JsonDocument Corpus(string type) => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", type + ".json")));
    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var result = new List<T>();
        foreach (T item in document.Descendants<T>())
            result.Add(item);
        return result;
    }
    public static TheoryData<string, string, bool> Cases() {
        var result = new TheoryData<string, string, bool>();
        foreach (string type in new[] { "journey", "kanban", "gitgraph", "state", "c4" }) {
            using JsonDocument corpus = Corpus(type);
            foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray()) {
                foreach (bool crlf in new[] { false, true })
                    result.Add(type, entry.GetProperty("id").GetString()!, crlf);
            }
        }
        return result;
    }
    [Theory]
    [MemberData(nameof(Cases))]
    public void ReferenceCore_GrammarMeaningAndRetainedSource(string type, string id, bool crlf) {
        using JsonDocument corpus = Corpus(type);
        JsonElement entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        if ((type == "gitgraph" && id is "missingBranch" or "selfMerge") || (type == "c4" && id == "unknownRelation"))
            Assert.Null(OrNull.Arrange(document));
        if (type == "journey" && id == "badScore") {
            // Mermaid 13 keeps the NaN, warns, and draws the task at the middle score.
            Assert.False(document.HasErrors);
            Assert.Equal((DiagnosticCode.InvalidValue, DiagnosticSeverity.Warning), (Assert.Single(document.Diagnostics.ToArray()).Code, document.Diagnostics[0].Severity));
            Assert.Equal(double.NaN, All<JourneyTask>(document)[0].Score);
            Assert.Equal("Recovered", All<JourneyTask>(document)[1].Name.ToString());
            return;
        }
        Assert.Equal(entry.GetProperty("error").GetBoolean(), document.HasErrors);
        if (document.HasErrors) {
            if (type == "journey" && id == "missingColon")
                Assert.Equal("Recovered", Assert.Single(All<JourneyTask>(document)).Name.ToString());
            if (type == "gitgraph" && id == "badId")
                Assert.Equal("Recovered", Assert.Single(All<GitCommit>(document)).Id.ToString());
            if (type == "state" && id == "missingTarget") {
                StateTransition recovered = Assert.Single(All<StateTransition>(document));
                Assert.Equal("B", recovered.From.Id.ToString());
                Assert.Equal("C", recovered.To.Id.ToString());
            }
            return;
        }
        JsonElement model = entry.GetProperty("model");
        if (model.TryGetProperty("title", out JsonElement expectedTitle)) {
            Assert.True(document.TryGetTitle(out SourceSpan title));
            Assert.Equal(expectedTitle.GetString(), MermaidText.Decode(document.Text(title)));
        }
        if (model.TryGetProperty("accTitle", out JsonElement accessibleTitle))
            Assert.Equal(accessibleTitle.GetString(), string.Join("", All<AccessibleTitle>(document).Select(item => item.NormalizedText.ToString())));
        if (model.TryGetProperty("accDescr", out JsonElement accessibleDescription))
            Assert.Equal(accessibleDescription.GetString(), string.Join("", All<AccessibleDescription>(document).Select(item => item.NormalizedText.ToString())));
        switch (type) {
            case "journey": {
                Assert.Equal(model.GetProperty("sections").EnumerateArray().Select(item => item.GetProperty("name").GetString()), All<JourneySection>(document).Select(item => item.Name.ToString()));
                JsonElement[] expected = model.GetProperty("tasks").EnumerateArray().ToArray();
                List<JourneyTask> tasks = All<JourneyTask>(document);
                Assert.Equal(expected.Length, tasks.Count);
                for (int i = 0; i < tasks.Count; i++) {
                    Assert.Equal(expected[i].GetProperty("name").GetString(), tasks[i].Name.ToString());
                    Assert.Equal(expected[i].GetProperty("score").GetDouble(), tasks[i].Score);
                    string section = tasks[i].Node.Parent.Is<JourneySection>() ? new JourneySection(tasks[i].Node.Parent).Name.ToString() : "";
                    Assert.Equal(expected[i].GetProperty("section").GetString(), section);
                    Assert.Equal(expected[i].GetProperty("people").EnumerateArray().Select(item => item.GetString()).Where(item => !string.IsNullOrEmpty(item)), tasks[i].Actors.ToString().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
                }
                break;
            }
            case "kanban": {
                JsonElement[] expected = model.GetProperty("items").EnumerateArray().ToArray();
                List<KanbanColumn> columns = All<KanbanColumn>(document);
                List<KanbanCard> cards = All<KanbanCard>(document);
                Assert.Equal(expected.Count(item => item.GetProperty("isColumn").GetBoolean()), columns.Count);
                Assert.Equal(expected.Count(item => !item.GetProperty("isColumn").GetBoolean()), cards.Count);
                foreach (JsonElement column in model.GetProperty("columns").EnumerateArray()) {
                    string label = expected[column.GetProperty("item").GetInt32()].GetProperty("label").GetString()!;
                    KanbanColumn actual = Assert.Single(columns, item => item.Label.SequenceEqual(label));
                    var children = new List<string>();
                    foreach (KanbanCard card in actual.Cards)
                        children.Add(card.Id.IsEmpty ? card.Label.ToString() : card.Id.ToString());
                    Assert.Equal(column.GetProperty("cards").EnumerateArray().Select(item => expected[item.GetInt32()].GetProperty("id").GetString()), children);
                }
                foreach (JsonElement reference in expected.Where(item => !item.GetProperty("isColumn").GetBoolean())) {
                    if (reference.GetProperty("id").GetString() is not "a" || id == "repeated")
                        continue;
                    KanbanCard actual = Assert.Single(cards, card => card.Id.SequenceEqual("a"));
                    var metadata = new Dictionary<string, string>();
                    foreach (KanbanMetadata item in actual.Node.Children<KanbanMetadata>())
                        metadata[item.Key.ToString()] = MermaidText.Decode(item.Value);
                    foreach (string key in new[] { "assigned", "ticket", "priority" }) {
                        if (reference.TryGetProperty(key, out JsonElement value))
                            Assert.Equal(value.GetString(), metadata[key]);
                    }
                }
                break;
            }
            case "gitgraph": {
                List<GitCommit> commits = All<GitCommit>(document);
                JsonElement[] expected = model.GetProperty("commits").EnumerateArray().Where(item => !item.TryGetProperty("isMerge", out JsonElement merge) || !merge.GetBoolean()).ToArray();
                foreach (GitCommit commit in commits)
                    Assert.Contains(expected, item => item.GetProperty("id").GetString() == commit.Id.ToString());
                break;
            }
            case "state": {
                List<StateNode> states = All<StateNode>(document);
                JsonElement[] expectedStates = model.GetProperty("states").EnumerateArray().ToArray();
                Assert.Equal(expectedStates.Length, states.Count);
                Assert.Equal(model.GetProperty("regions").GetArrayLength(), All<StateRegion>(document).Count);
                foreach (JsonElement expectedState in expectedStates.Where(item => item.GetProperty("kind").GetString() is not ("start" or "end"))) {
                    StateNode actual = Assert.Single(states, item => item.Id.SequenceEqual(expectedState.GetProperty("id").GetString()));
                    Assert.Equal(expectedState.GetProperty("kind").GetString() == "composite", actual.IsComposite);
                    if (expectedState.TryGetProperty("parent", out JsonElement parent)) {
                        string owner = parent.GetString()!.Split(':')[0];
                        Assert.True(actual.TryGetParent(out StateComposite composite));
                        Assert.Equal(owner, composite.State.Id.ToString());
                        bool inRegion = parent.GetString()!.Contains(":region", StringComparison.Ordinal);
                        Assert.Equal(inRegion, actual.TryGetRegion(out StateRegion region));
                        if (inRegion) {
                            StateRegion[] regions = All<StateRegion>(document).Where(item => item.Owner.State.Id.SequenceEqual(owner)).ToArray();
                            Assert.Equal(int.Parse(parent.GetString()!.Split("region", StringSplitOptions.None)[1], System.Globalization.CultureInfo.InvariantCulture), Array.FindIndex(regions, item => item.Node == region.Node) + 1);
                        }
                    }
                    if (expectedState.TryGetProperty("dir", out JsonElement direction)) {
                        StateDirection declared = Assert.Single(All<StateDirection>(document), item => item.Scope == actual.Node);
                        Assert.Equal(direction.GetString(), declared.Value.ToString());
                    }
                    IOrderedEnumerable<(int At, string Text)> descriptions = All<StateDeclaration>(document).Where(item => item.HasLabel && item.State.Node == actual.Node).Select(item => (At: item.Node.Span.Start, Text: item.Label.ToString()))
                        .Concat(All<StateDescription>(document).Where(item => item.State.Node == actual.Node).Select(item => (At: item.Node.Span.Start, Text: item.Text.ToString()))).OrderBy(item => item.At);
                    Assert.Equal(expectedState.GetProperty("descriptions").EnumerateArray().Select(value => value.GetString()), descriptions.Select(item => item.Text));
                    if (expectedState.TryGetProperty("label", out JsonElement label))
                        Assert.Equal(label.GetString(), actual.Label.ToString());
                    string kind = expectedState.GetProperty("kind").GetString()!;
                    if (kind is "choice" or "fork" or "join")
                        Assert.Equal(kind, actual.Kind.ToString().ToLowerInvariant());
                }
                List<StateNote> notes = All<StateNote>(document);
                JsonElement[] expectedNotes = model.GetProperty("notes").EnumerateArray().ToArray();
                Assert.Equal(expectedNotes.Length, notes.Count);
                for (int i = 0; i < notes.Count; i++) {
                    Assert.Equal(expectedNotes[i].GetProperty("target").GetString(), notes[i].Target.ToString());
                    Assert.Equal(expectedNotes[i].GetProperty("side").GetString() == "left", notes[i].IsLeft);
                    Assert.Equal(expectedNotes[i].GetProperty("text").GetString(), notes[i].Text.ToString().Trim().Replace("\r\n", "\n", StringComparison.Ordinal));
                }
                List<StateTransition> transitions = All<StateTransition>(document);
                JsonElement[] expected = model.GetProperty("transitions").EnumerateArray().ToArray();
                Assert.Equal(expected.Length, transitions.Count);
                for (int i = 0; i < transitions.Count; i++) {
                    if (!transitions[i].From.IsMarker)
                        Assert.Equal(expected[i].GetProperty("from").GetString(), transitions[i].From.Id.ToString());
                    if (!transitions[i].To.IsMarker)
                        Assert.Equal(expected[i].GetProperty("to").GetString(), transitions[i].To.Id.ToString());
                    Assert.Equal(expected[i].GetProperty("label").GetString(), transitions[i].Label.ToString());
                }
                break;
            }
            case "c4": {
                Assert.Equal(model.GetProperty("elements").EnumerateArray().Select(item => item.GetProperty("alias").GetString()), All<C4Element>(document).Where(item => item.IsEffective).Select(item => item.Alias.ToString()));
                Assert.Equal(model.GetProperty("boundaries").GetArrayLength(), All<C4Boundary>(document).Count);
                Assert.Equal(model.GetProperty("relations").GetArrayLength(), All<C4Relationship>(document).Count);
                foreach (JsonElement expected in model.GetProperty("elements").EnumerateArray()) {
                    C4Element actual = Assert.Single(All<C4Element>(document), item => item.IsEffective && item.Alias.SequenceEqual(expected.GetProperty("alias").GetString()));
                    var arguments = new List<string>();
                    foreach (C4Argument argument in actual.Node.Children<C4Argument>())
                        arguments.Add(MermaidText.Decode(argument.Value));
                    Assert.Equal(expected.GetProperty("label").GetString(), arguments.Count > 1 ? arguments[1] : "");
                }
                break;
            }
        }
        string raw = document.SourceText.ToString();
        (SyntaxKind Kind, SourceSpan Span, int Parent, string Text)[] syntax = All<SyntaxNode>(document).Select(item => (item.Kind, item.Span, Parent: item.Parent.Index, Text: item.Text.ToString())).ToArray();
        // The native service can retain unresolved commands; rendering validates topology separately.
        PixelScene? rendered = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        if (type == "gitgraph" && id == "duplicate") {
            PixelScene scene = Assert.IsType<PixelScene>(rendered);
            Assert.False(document.HasErrors);
            Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node);
            Assert.Contains(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.GitCommitReplaced && item.Severity == DiagnosticSeverity.Warning);
        }
        else {
            PixelScene scene = Assert.IsType<PixelScene>(rendered);
            Assert.False(document.HasErrors);
            if (type == "gitgraph") {
                JsonElement[] expected = model.GetProperty("commits").EnumerateArray().ToArray();
                ScenePart[] nodes = scene.Parts.Where(part => part.Kind == ScenePartKind.Node).ToArray();
                Assert.Equal(expected.Length, nodes.Length);
                ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
                foreach (JsonElement commit in expected.Where(item => item.GetProperty("customId").GetBoolean())) {
                    string commitId = commit.GetProperty("id").GetString()!;
                    Assert.Contains(nodes, node => node.Id == commitId);
                    foreach (JsonElement parent in commit.GetProperty("parents").EnumerateArray())
                        Assert.Contains(edges, edge => scene.Parts[edge.From].Id == parent.GetString() && scene.Parts[edge.To].Id == commitId);
                }
            }
            if (type == "kanban") {
                JsonElement[] cards = model.GetProperty("items").EnumerateArray().Where(item => !item.GetProperty("isColumn").GetBoolean()).ToArray();
                // The model keeps a label's blanks as written; the drawing has one for each run (core text/label.ts tidy).
                foreach (JsonElement card in cards) {
                    Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Node
                        && part.Text.Contains(string.Join(' ', card.GetProperty("label").GetString()!.Split(' ', StringSplitOptions.RemoveEmptyEntries)), StringComparison.Ordinal));
                }
            }
            if (type == "c4") {
                ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
                JsonElement[] expected = model.GetProperty("relations").EnumerateArray().ToArray();
                Assert.Equal(expected.Length, edges.Length);
                for (int i = 0; i < edges.Length; i++) {
                    bool back = expected[i].GetProperty("kind").GetString() == "rel_b";
                    Assert.Equal(expected[i].GetProperty(back ? "to" : "from").GetString(), scene.Parts[edges[i].From].Id);
                    Assert.Equal(expected[i].GetProperty(back ? "from" : "to").GetString(), scene.Parts[edges[i].To].Id);
                    Assert.Contains(expected[i].GetProperty("label").GetString()!, edges[i].Text);
                }
            }
        }
        Assert.Equal(raw, document.SourceText.ToString());
        Assert.Equal(syntax, All<SyntaxNode>(document).Select(item => (item.Kind, item.Span, Parent: item.Parent.Index, Text: item.Text.ToString())).ToArray());
    }

    [Fact]
    public void C4_RepeatedAliasKeepsRawCallsAndRendersLastDefinition() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\nPerson(user, \"First\")\nPerson(user, \"Second\")");
        List<C4Element> definitions = All<C4Element>(document);
        Assert.Equal(2, definitions.Count);
        Assert.False(definitions[0].IsEffective);
        Assert.True(definitions[1].IsEffective);
        Assert.Contains("First", definitions[0].Node.Text.ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        ScenePart node = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node);
        Assert.Contains("Second", node.Text);
        Assert.DoesNotContain("First", node.Text);
        Assert.True(new C4Diagram(definitions[0].Node.Parent).TryFindElement("user", out SyntaxNode found));
        Assert.Equal(definitions[1].Node, found);
    }

    [Theory]
    [InlineData("journey", 240)]
    [InlineData("journey", 1000)]
    [InlineData("kanban", 240)]
    [InlineData("kanban", 1000)]
    [InlineData("gitgraph", 240)]
    [InlineData("gitgraph", 1000)]
    [InlineData("state", 240)]
    [InlineData("state", 1000)]
    [InlineData("c4", 240)]
    [InlineData("c4", 1000)]
    public void CoreExports_ReadableLabelsFiniteBoundsAndCpuPixels(string type, int width) {
        using JsonDocument corpus = Corpus(type);
        string source = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == "basic").GetProperty("source").GetString()!;
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme, Width = width }));
            Assert.False(document.HasErrors);
            string[] labels = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value).ToArray();
            string[] expectedLabels = type switch {
                "journey" => ["Design", "Build", "Ship", "Alice", "Bob"],
                "kanban" => ["To do", "Done", "Design", "Build", "Ship"],
                "gitgraph" => ["main", "develop", "A", "B", "C", "M", "v1"],
                "state" => ["Idle", "Working", "Start", "Finish"],
                _ => ["User", "Application", "Customer", "Does work", "Uses", "HTTPS"],
            };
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
