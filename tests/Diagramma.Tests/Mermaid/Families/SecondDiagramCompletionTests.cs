using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Families;

[Collection(SerialImaging.Name)]
public sealed class SecondDiagramCompletionTests {
    [Theory]
    [InlineData("timeline", "sections", 240)]
    [InlineData("timeline", "sections", 1000)]
    [InlineData("requirement", "basic", 240)]
    [InlineData("requirement", "basic", 1000)]
    [InlineData("sequence", "nested", 240)]
    [InlineData("sequence", "nested", 1000)]
    public void CoreExports_PreserveReadableContentBoundsAndCpuPixels(string type, string id, int width) {
        using JsonDocument corpus = Corpus(type);
        string source = Source(Entry(corpus, id), false);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme, Width = width }));
            Assert.False(document.HasErrors);
            Assert.NotEmpty(XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants().Where(element => element.Name.LocalName == "text"));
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
    [Fact]
    public void Sequence_LargeNumberBadgesKeepReadableDigitsInsideTheirBackground() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("sequenceDiagram\nautonumber 3000000000\nA->>B: Hello", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        XElement number = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "3000000000");
        static float Read(XElement element, string name) {
            return float.Parse(element.Attribute(name)!.Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        Assert.True(Read(number, "font-size") >= 12);
        float x = Read(number, "x");
        float y = Read(number, "y");
        Assert.Contains(svg.Descendants().Where(element => element.Name.LocalName == "rect" && element.Attribute("x") is not null && element.Attribute("y") is not null && !element.Attribute("width")!.Value.EndsWith('%')), rectangle =>
            Read(rectangle, "width") >= 60 && Read(rectangle, "x") <= x - 30 && Read(rectangle, "x") + Read(rectangle, "width") >= x + 30
            && Read(rectangle, "y") < y && Read(rectangle, "y") + Read(rectangle, "height") > y);
        int hit = scene.HitTest(new System.Numerics.Vector2(x - 30, y - 4));
        Assert.InRange(hit, 0, scene.Parts.Count - 1);
        Assert.Equal(ScenePartKind.Edge, scene.Parts[hit].Kind);
        Assert.Contains("3000000000", scene.Parts[hit].Text);
    }
    [Fact]
    public void Requirement_RepeatedFieldsAndDefinitionsKeepRawSyntaxAndFirstValues() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("requirementDiagram\nrequirement A {\nid: First\nid: Second\n}\nrequirement A {\nid: Third\n}");
        Assert.False(document.HasErrors);
        var definitions = new List<RequirementDefinition>();
        foreach (RequirementDefinition item in document.Descendants<RequirementDefinition>())
            definitions.Add(item);
        Assert.Equal(2, definitions.Count);
        Assert.True(definitions[0].IsEffective);
        Assert.False(definitions[1].IsEffective);
        var fields = new List<RequirementField>();
        foreach (RequirementField item in definitions[0].Fields)
            fields.Add(item);
        Assert.Equal(new[] { "First", "Second" }, fields.Select(item => item.Value.ToString()));
        Assert.True(fields[0].IsEffective);
        Assert.False(fields[1].IsEffective);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Contains("First", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node).Text);
        Assert.DoesNotContain("Second", scene.Parts[0].Text);
        Assert.DoesNotContain("Third", scene.Parts[0].Text);
    }

    [Fact]
    public void Requirement_UnknownRelationsWarnOnceAcrossRetainedRedraws() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("requirementDiagram\nrequirement A {\n}\nA - satisfies -> Missing");
        for (int i = 0; i < 3; i++) {
            Assert.IsType<PixelScene>(OrNull.Arrange(document));
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            Assert.Equal(DiagnosticCode.InvalidEdge, warning.Code);
        }
    }
    private static JsonDocument Corpus(string type) => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", type + ".json")));
    public static TheoryData<string, bool> TimelineCases() => Cases("timeline");
    public static TheoryData<string, bool> RequirementCases() => Cases("requirement");
    public static TheoryData<string, bool> SequenceCases() => Cases("sequence");
    private static TheoryData<string, bool> Cases(string type) {
        using JsonDocument corpus = Corpus(type);
        var result = new TheoryData<string, bool>();
        foreach (JsonElement item in corpus.RootElement.GetProperty("cases").EnumerateArray()) {
            result.Add(item.GetProperty("id").GetString()!, false);
            result.Add(item.GetProperty("id").GetString()!, true);
        }
        return result;
    }
    private static JsonElement Entry(JsonDocument corpus, string id) => corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
    private static string Source(JsonElement entry, bool crlf) => crlf ? entry.GetProperty("source").GetString()!.Replace("\n", "\r\n", StringComparison.Ordinal) : entry.GetProperty("source").GetString()!;
    private static void Metadata(MermaidDocument document, JsonElement model) {
        string title = "", description = "";
        foreach (AccessibleTitle item in document.Descendants<AccessibleTitle>())
            title = item.NormalizedText.ToString().Trim();
        foreach (AccessibleDescription item in document.Descendants<AccessibleDescription>())
            description = item.NormalizedText.ToString().Trim().Replace("\r\n", "\n", StringComparison.Ordinal);
        Assert.Equal(model.GetProperty("accTitle").GetString()!.Trim(), title);
        Assert.Equal(model.GetProperty("accDescr").GetString()!.Trim(), description);
        Assert.Equal(model.TryGetProperty("title", out JsonElement expected), document.TryGetTitle(out SourceSpan actual));
        if (model.TryGetProperty("title", out expected))
            Assert.Equal(expected.GetString(), MermaidText.Decode(document.Text(actual)));
    }

    private static IEnumerable<JsonElement> Statements(JsonElement statements) {
        foreach (JsonElement statement in statements.EnumerateArray()) {
            yield return statement;
            if (statement.TryGetProperty("sections", out JsonElement sections)) {
                foreach (JsonElement section in sections.EnumerateArray()) {
                    foreach (JsonElement child in Statements(section.GetProperty("statements")))
                        yield return child;
                }
            }

            if (statement.TryGetProperty("statements", out JsonElement nested)) {
                foreach (JsonElement child in Statements(nested))
                    yield return child;
            }
        }
    }

    [Theory]
    [MemberData(nameof(SequenceCases))]
    public void Sequence_ReferenceParticipantsMessagesBlocksAndNumberBadges(string id, bool crlf) {
        using JsonDocument corpus = Corpus("sequence");
        JsonElement entry = Entry(corpus, id);
        string source = Source(entry, crlf);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(entry.GetProperty("error").GetBoolean(), document.HasErrors);
        var messages = new List<SequenceMessage>();
        foreach (SequenceMessage message in document.Descendants<SequenceMessage>())
            messages.Add(message);
        if (!document.HasErrors) {
            JsonElement model = entry.GetProperty("model");
            Metadata(document, model);
            var participants = new List<SequenceParticipant>();
            foreach (SequenceParticipant participant in document.Descendants<SequenceParticipant>())
                participants.Add(participant);
            Assert.Equal(model.GetProperty("participants").GetArrayLength(), participants.Count);
            foreach (JsonElement reference in model.GetProperty("participants").EnumerateArray()) {
                SequenceParticipant participant = Assert.Single(participants, item => item.Id.SequenceEqual(reference.GetProperty("id").GetString()));
                Assert.Equal(reference.GetProperty("label").GetString(), participant.Label.ToString());
                Assert.Equal(reference.GetProperty("kind").GetString(), participant.Kind.ToString().ToLowerInvariant());
                Assert.Equal(reference.TryGetProperty("createAst", out _), participant.IsCreated);
                if (reference.TryGetProperty("box", out JsonElement boxIndex)) {
                    Assert.True(participant.TryGetBox(out SequenceBox box));
                    Assert.Equal(model.GetProperty("boxes")[boxIndex.GetInt32()].GetProperty("label").GetString(), box.Label.ToString());
                }
            }
            JsonElement[] all = Statements(model.GetProperty("statements")).ToArray();
            var blocks = new List<string>();
            foreach (SequenceBlock block in document.Descendants<SequenceBlock>())
                blocks.Add(block.Keyword.ToString());
            Assert.Equal(all.Where(item => item.GetProperty("kind").GetString() is "fragment" or "rect").Select(item => item.TryGetProperty("fragment", out JsonElement fragment) ? fragment.GetString() : "rect"), blocks);
            var notes = new List<SequenceNote>();
            foreach (SequenceNote note in document.Descendants<SequenceNote>())
                notes.Add(note);
            JsonElement[] expectedNotes = all.Where(item => item.GetProperty("kind").GetString() == "note").ToArray();
            Assert.Equal(expectedNotes.Length, notes.Count);
            for (int i = 0; i < notes.Count; i++)
                Assert.Equal(expectedNotes[i].GetProperty("text").GetString(), notes[i].Text.ToString());
            var settings = new List<SequenceAutonumber>();
            foreach (SequenceAutonumber setting in document.Descendants<SequenceAutonumber>())
                settings.Add(setting);
            JsonElement[] expectedSettings = all.Where(item => item.GetProperty("kind").GetString() == "autonumber").ToArray();
            Assert.Equal(expectedSettings.Length, settings.Count);
            for (int i = 0; i < settings.Count; i++) {
                Assert.Equal(!expectedSettings[i].GetProperty("visible").GetBoolean(), settings[i].IsOff);
                Assert.Equal(expectedSettings[i].TryGetProperty("start", out JsonElement first) ? first.GetDouble() : null, settings[i].Start);
                if (!settings[i].StepSpan.IsEmpty)
                    Assert.Equal(expectedSettings[i].GetProperty("step").GetDouble(), settings[i].Step);
            }
            JsonElement[] expected = Statements(model.GetProperty("statements")).Where(item => item.GetProperty("kind").GetString() == "message").ToArray();
            Assert.Equal(expected.Length, messages.Count);
            for (int i = 0; i < expected.Length; i++) {
                Assert.Equal(expected[i].GetProperty("from").GetString(), messages[i].From.Id.ToString());
                Assert.Equal(expected[i].GetProperty("to").GetString(), messages[i].To.Id.ToString());
                Assert.Equal(expected[i].GetProperty("text").GetString(), messages[i].Text.ToString());
                string arrow = expected[i].GetProperty("arrow").GetString()!;
                Assert.Equal(arrow.Contains("dotted", StringComparison.Ordinal), messages[i].Line == SequenceLineStyle.Dotted);
                Assert.Equal(arrow.StartsWith("bidirectional", StringComparison.Ordinal), messages[i].IsBidirectional);
                SequenceArrowHead head = arrow.Contains("cross", StringComparison.Ordinal) ? SequenceArrowHead.Cross
                    : arrow.Contains("point", StringComparison.Ordinal) ? SequenceArrowHead.Async
                    : arrow.Contains("open", StringComparison.Ordinal) ? SequenceArrowHead.None : SequenceArrowHead.Filled;
                Assert.Equal(head, messages[i].Head);
            }
            (SourceSpan OperatorSpan, SourceSpan TextSpan, string Text)[] raw = messages.Select(item => (item.OperatorSpan, item.TextSpan, Text: item.Node.Text.ToString())).ToArray();
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
            Assert.Equal(raw, messages.Select(item => (item.OperatorSpan, item.TextSpan, Text: item.Node.Text.ToString())).ToArray());
            ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
            Assert.Equal(expected.Length, edges.Length);
            for (int i = 0; i < edges.Length; i++) {
                Assert.Equal(expected[i].GetProperty("from").GetString(), scene.Parts[edges[i].From].Id);
                Assert.Equal(expected[i].GetProperty("to").GetString(), scene.Parts[edges[i].To].Id);
            }
            var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
            string[] badges = svg.Descendants().Where(element => element.Name.LocalName == "text" && double.TryParse(element.Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _)).Select(element => element.Value).ToArray();
            Assert.Equal(entry.GetProperty("numbers").EnumerateArray().Select(number => number.GetString()), badges);
        }
        else {
            Assert.Contains(messages, message => message.Text.SequenceEqual("Recovered"));
        }

        Assert.All(document.Diagnostics.ToArray(), diagnostic => Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, source.Length));
        Assert.False(context.ParseReused("sequenceDiagram\nA->>B: Fresh").HasErrors);
    }

    [Theory]
    [MemberData(nameof(RequirementCases))]
    public void Requirement_ReferenceDefinitionsFieldsNamespacesAndTopology(string id, bool crlf) {
        using JsonDocument corpus = Corpus("requirement");
        JsonElement entry = Entry(corpus, id);
        string source = Source(entry, crlf);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(entry.GetProperty("error").GetBoolean(), document.HasErrors);
        var definitions = new List<RequirementDefinition>();
        foreach (RequirementDefinition definition in document.Descendants<RequirementDefinition>())
            definitions.Add(definition);
        if (!document.HasErrors) {
            JsonElement model = entry.GetProperty("model");
            Metadata(document, model);
            JsonElement[] expected = model.GetProperty("requirements").EnumerateArray().Concat(model.GetProperty("elements").EnumerateArray()).ToArray();
            RequirementDefinition[] effective = definitions.Where(definition => definition.IsEffective).ToArray();
            Assert.Equal(expected.Length, effective.Length);
            foreach (JsonElement reference in expected) {
                bool element = reference.TryGetProperty("type", out _);
                RequirementDefinition definition = Assert.Single(effective, item => item.Name.SequenceEqual(reference.GetProperty("name").GetString()) && item.IsElement == element);
                if (!element)
                    Assert.Equal(reference.GetProperty("kind").GetString()!.Replace(" ", "", StringComparison.Ordinal).ToLowerInvariant(), definition.Kind.ToString().ToLowerInvariant());
                var authored = new List<RequirementField>();
                foreach (RequirementField field in definition.Fields) {
                    if (field.IsEffective)
                        authored.Add(field);
                }

                Assert.Equal(reference.EnumerateObject().Count(property => property.Name is "requirementId" or "text" or "risk" or "verifyMethod" or "type" or "docRef" && property.Value.GetString()!.Length > 0), authored.Count);
                foreach (RequirementField field in definition.Fields) {
                    if (!field.IsEffective)
                        continue;
                    string key = field.Kind switch { RequirementFieldKind.Id => "requirementId", RequirementFieldKind.VerifyMethod => "verifyMethod", RequirementFieldKind.DocRef => "docRef", _ => field.Kind.ToString().ToLowerInvariant() };
                    Assert.Equal(reference.GetProperty(key).GetString()!.ToLowerInvariant(), MermaidText.Decode(field.Value).ToLowerInvariant());
                }
            }
            (SourceSpan NameSpan, string Text)[] raw = definitions.Select(item => (item.NameSpan, Text: item.Node.Text.ToString())).ToArray();
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
            Assert.Equal(raw, definitions.Select(item => (item.NameSpan, Text: item.Node.Text.ToString())).ToArray());
            Assert.Equal(expected.Length, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
            JsonElement[] relations = model.GetProperty("relations").EnumerateArray().Where(item => item.TryGetProperty("from", out _) && item.TryGetProperty("to", out _)).ToArray();
            ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
            Assert.Equal(relations.Length, edges.Length);
            for (int i = 0; i < edges.Length; i++) {
                Assert.Equal(relations[i].GetProperty("src").GetString(), scene.Parts[edges[i].From].Id);
                Assert.Equal(relations[i].GetProperty("dst").GetString(), scene.Parts[edges[i].To].Id);
                Assert.Contains(relations[i].GetProperty("kind").GetString()!, edges[i].Text);
            }
            if (id == "sharedName")
                Assert.Contains("Requirement", scene.Parts[edges[0].From].Text, StringComparison.OrdinalIgnoreCase);
        }
        else {
            Assert.Contains(definitions, item => item.Name.SequenceEqual("Recovered"));
        }

        Assert.All(document.Diagnostics.ToArray(), diagnostic => Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, source.Length));
        Assert.False(context.ParseReused("requirementDiagram\nrequirement Fresh {\n}").HasErrors);
    }

    [Theory]
    [MemberData(nameof(TimelineCases))]
    public void Timeline_ReferenceEventsSectionsDirectionsAndRecovery(string id, bool crlf) {
        using JsonDocument corpus = Corpus("timeline");
        JsonElement entry = Entry(corpus, id);
        string source = Source(entry, crlf);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(entry.GetProperty("error").GetBoolean(), document.HasErrors);
        var periods = new List<TimelinePeriod>();
        foreach (TimelinePeriod period in document.Descendants<TimelinePeriod>())
            periods.Add(period);
        if (!document.HasErrors) {
            JsonElement model = entry.GetProperty("model");
            Metadata(document, model);
            var sections = new List<TimelineSection>();
            foreach (TimelineSection section in document.Descendants<TimelineSection>())
                sections.Add(section);
            Assert.Equal(model.GetProperty("sections").GetArrayLength(), sections.Count);
            for (int i = 0; i < sections.Count; i++)
                Assert.Equal(model.GetProperty("sections")[i].GetProperty("text").GetString()!.Trim(), sections[i].Name.ToString());
            Assert.Equal(model.GetProperty("periods").GetArrayLength(), periods.Count);
            foreach (TimelineDiagram diagram in document.Descendants<TimelineDiagram>())
                Assert.Equal(model.GetProperty("direction").GetString() == "TD", diagram.Direction == DiagramDirection.TopToBottom);
            for (int i = 0; i < periods.Count; i++) {
                JsonElement expected = model.GetProperty("periods")[i];
                Assert.Equal(expected.GetProperty("text").GetString()!.Trim(), periods[i].Text.ToString());
                var events = new List<string>();
                foreach (TimelineEvent item in periods[i].Events)
                    events.Add(MermaidText.Decode(item.Text));
                Assert.Equal(expected.GetProperty("events").EnumerateArray().Select(item => MermaidText.Decode(item.GetProperty("text").GetString()!.Trim())), events);
                if (expected.TryGetProperty("section", out JsonElement owner))
                    Assert.Equal(sections[owner.GetInt32()].Node, periods[i].Node.Parent);
            }
            (SourceSpan TextSpan, string Text)[] raw = periods.Select(period => (period.TextSpan, Text: period.Node.Text.ToString())).ToArray();
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
            Assert.Equal(raw, periods.Select(period => (period.TextSpan, Text: period.Node.Text.ToString())).ToArray());
            Assert.Equal(periods.Count + model.GetProperty("periods").EnumerateArray().Sum(period => period.GetProperty("events").GetArrayLength()), scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
            Assert.NotEmpty(XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants().Where(element => element.Name.LocalName == "text"));
        }
        else {
            Assert.Contains(periods, period => period.Text.SequenceEqual("Recovered"));
        }

        Assert.All(document.Diagnostics.ToArray(), diagnostic => Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, source.Length));
        Assert.False(context.ParseReused("timeline\nFresh : Fine").HasErrors);
    }
}
