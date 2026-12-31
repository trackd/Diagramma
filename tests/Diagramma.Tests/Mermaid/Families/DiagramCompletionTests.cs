using System.Numerics;
using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Families;

public sealed class DiagramCompletionTests {
    [Theory]
    [InlineData("pie", 240)]
    [InlineData("pie", 1000)]
    [InlineData("er", 240)]
    [InlineData("er", 1000)]
    [InlineData("architecture", 240)]
    [InlineData("architecture", 1000)]
    public void RepresentativePixelExports_PreserveBoundsContentAndRaster(string type, int width) {
        using JsonDocument corpus = Corpus(type);
        string id = type == "pie" ? "basic" : type == "er" ? "nested" : "groups";
        string source = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id).GetProperty("source").GetString()!;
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
                (Vector2 min, Vector2 max) = scene.PartBounds(i);
                Assert.True(float.IsFinite(min.X) && float.IsFinite(min.Y) && float.IsFinite(max.X) && float.IsFinite(max.Y));
                Assert.InRange(min.X, 0, raster.Width);
                Assert.InRange(min.Y, 0, raster.Height);
                Assert.InRange(max.X, min.X, raster.Width);
                Assert.InRange(max.Y, min.Y, raster.Height);
            }
        }
    }
    [Theory]
    [InlineData("A", true)]
    [InlineData("hover", false)]
    [InlineData("missing", false)]
    public void Pie_HighlightSelectionPreservesHostInteraction(string highlight, bool scaled) {
        // Mermaid 13 draws the named slice opaque and 1.05 times as large; the host's own highlight still works on top.
        const string body = "pie\n\"A\": 3\n\"B\": 1";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("---\nconfig:\n  pie:\n    highlightSlice: " + highlight + "\n---\n" + body));
        string before = SvgEncoder.EncodeToString(scene, new RasterOptions());
        string plain = SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body)), new RasterOptions());
        Assert.Equal(scaled, before != plain);
        Assert.True(scene.Chart!.Mark(highlight: (0, 0)));
        Assert.False(scene.Chart.Mark(highlight: (0, 0)));
        Assert.True(scene.Chart.Mark());
        Assert.Equal(before, SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }
    public static TheoryData<string, bool> PieCases() => Cases("pie");
    public static TheoryData<string, bool> EntityCases() => Cases("er");
    public static TheoryData<string, bool> ArchitectureCases() => Cases("architecture");
    private static TheoryData<string, bool> Cases(string type) {
        var data = new TheoryData<string, bool>();
        foreach (JsonElement entry in Corpus(type).RootElement.GetProperty("cases").EnumerateArray()) {
            data.Add(entry.GetProperty("id").GetString()!, false);
            data.Add(entry.GetProperty("id").GetString()!, true);
        }
        return data;
    }
    private static JsonDocument Corpus(string type) => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", type + ".json")));
    private static List<SyntaxNode> ArchitectureItems(MermaidDocument document) {
        var items = new List<SyntaxNode>();
        foreach (ArchitectureGroup item in document.Descendants<ArchitectureGroup>())
            items.Add(item.Node);
        foreach (ArchitectureService item in document.Descendants<ArchitectureService>())
            items.Add(item.Node);
        foreach (ArchitectureJunction item in document.Descendants<ArchitectureJunction>())
            items.Add(item.Node);
        return items;
    }
    private static string ArchitectureId(SyntaxNode item) => item.Kind switch {
        SyntaxKind.ArchitectureGroup => item.As<ArchitectureGroup>().Id.ToString(),
        SyntaxKind.ArchitectureService => item.As<ArchitectureService>().Id.ToString(),
        SyntaxKind.ArchitectureJunction => item.As<ArchitectureJunction>().Id.ToString(),
        _ => "",
    };
    private static void Accessibility(MermaidDocument document, JsonElement model) {
        string title = "", description = "";
        foreach (AccessibleTitle item in document.Descendants<AccessibleTitle>())
            title = item.NormalizedText.ToString().Trim();
        foreach (AccessibleDescription item in document.Descendants<AccessibleDescription>())
            description = item.NormalizedText.ToString().Trim();
        Assert.Equal(model.GetProperty("accTitle").GetString()!.Trim(), title);
        Assert.Equal(model.GetProperty("accDescr").GetString()!.Trim(), description);
    }

    [Theory]
    [MemberData(nameof(ArchitectureCases))]
    public void Architecture_ReferenceMembershipPortsArrowsAndRecovery(string id, bool crlf) {
        using JsonDocument corpus = Corpus("architecture");
        JsonElement entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        JsonElement expected = entry.TryGetProperty("exception", out JsonElement extension) ? extension : entry;
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(expected.GetProperty("error").GetBoolean(), document.HasErrors);
        if (!document.HasErrors) {
            JsonElement model = expected.GetProperty("model");
            Accessibility(document, model);
            List<SyntaxNode> items = ArchitectureItems(document);
            foreach (JsonElement reference in model.GetProperty("groups").EnumerateArray().Concat(model.GetProperty("services").EnumerateArray()).Concat(model.GetProperty("junctions").EnumerateArray())) {
                SyntaxNode item = Assert.Single(items, item => ArchitectureId(item) == reference.GetProperty("id").GetString());
                if (reference.TryGetProperty("in", out JsonElement owner))
                    Assert.Equal(owner.GetString(), ArchitectureId(item.Parent));
            }
            var edges = new List<ArchitectureEdge>();
            foreach (ArchitectureEdge edge in document.Descendants<ArchitectureEdge>())
                edges.Add(edge);
            (SourceSpan Span, string Text)[] rawItems = items.Select(item => (item.Span, Text: item.Text.ToString())).ToArray();
            (SourceSpan OperatorSpan, string Text)[] rawEdges = edges.Select(edge => (edge.OperatorSpan, Text: edge.Operator.ToString())).ToArray();
            Assert.Equal(model.GetProperty("edges").GetArrayLength(), edges.Count);
            for (int i = 0; i < edges.Count; i++) {
                JsonElement reference = model.GetProperty("edges")[i];
                Assert.Equal(reference.GetProperty("lhsId").GetString(), edges[i].From.ToString());
                Assert.Equal(reference.GetProperty("rhsId").GetString(), edges[i].To.ToString());
                Assert.Equal(reference.GetProperty("lhsDir").GetString(), edges[i].FromPort.ToString()[..1]);
                Assert.Equal(reference.GetProperty("rhsDir").GetString(), edges[i].ToPort.ToString()[..1]);
                Assert.Equal(reference.GetProperty("lhsInto").GetBoolean(), edges[i].FromEnd == FlowchartArrowHead.Arrow);
                Assert.Equal(reference.GetProperty("rhsInto").GetBoolean(), edges[i].ToEnd == FlowchartArrowHead.Arrow);
            }
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
            Assert.Equal(items.Count, scene.Parts.Count(part => part.Kind is ScenePartKind.Node or ScenePartKind.Group));
            Assert.Equal(edges.Count, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
            foreach (SyntaxNode item in items)
                Assert.Contains(scene.Parts, part => part.Id == ArchitectureId(item));
            if (id is "alignRow" or "alignColumn") {
                (Vector2 Min, Vector2 Max) a = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == "a"));
                (Vector2 Min, Vector2 Max) b = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == "b"));
                if (id == "alignRow")
                    Assert.Equal((a.Min.Y + a.Max.Y) / 2, (b.Min.Y + b.Max.Y) / 2, 1);
                else
                    Assert.Equal((a.Min.X + a.Max.X) / 2, (b.Min.X + b.Max.X) / 2, 1);
            }
            Assert.Equal(rawItems, items.Select(item => (item.Span, Text: item.Text.ToString())).ToArray());
            Assert.Equal(rawEdges, edges.Select(edge => (edge.OperatorSpan, Text: edge.Operator.ToString())).ToArray());
        }
        else {
            List<SyntaxNode> items = ArchitectureItems(document);
            Assert.Contains(items, item => ArchitectureId(item) == "recovered");
        }
        Assert.All(document.Diagnostics.ToArray(), diagnostic => Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, source.Length));
        Assert.False(context.ParseReused("architecture-beta\nservice fresh(server)[Fresh]").HasErrors);
    }

    [Theory]
    [MemberData(nameof(EntityCases))]
    public void Entity_ReferenceGroupsAliasesCardinalitiesAndPixelTopology(string id, bool crlf) {
        using JsonDocument corpus = Corpus("er");
        JsonElement entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(entry.GetProperty("error").GetBoolean(), document.HasErrors);
        if (!document.HasErrors) {
            JsonElement model = entry.GetProperty("model");
            Accessibility(document, model);
            var relationships = new List<EntityRelationship>();
            foreach (EntityRelationship relationship in document.Descendants<EntityRelationship>())
                relationships.Add(relationship);
            Assert.Equal(model.GetProperty("relationships").GetArrayLength(), relationships.Count);
            for (int i = 0; i < relationships.Count; i++) {
                JsonElement reference = model.GetProperty("relationships")[i];
                Assert.Equal(reference.GetProperty("identifying").GetBoolean(), relationships[i].IsIdentifying);
                Assert.Equal(Cardinality(reference.GetProperty("from").GetProperty("cardinality").GetString()!), relationships[i].FromCardinality);
                Assert.Equal(Cardinality(reference.GetProperty("to").GetProperty("cardinality").GetString()!), relationships[i].ToCardinality);
                Assert.Equal(reference.GetProperty("from").GetProperty("subgraph").GetBoolean(), relationships[i].IsFromSubgraph);
                Assert.Equal(reference.GetProperty("to").GetProperty("subgraph").GetBoolean(), relationships[i].IsToSubgraph);
            }
            var groups = new List<EntitySubgraph>();
            foreach (EntitySubgraph group in document.Descendants<EntitySubgraph>())
                groups.Add(group);
            (SourceSpan NameSpan, SourceSpan TitleSpan, string Text)[] rawGroups = groups.Select(group => (group.NameSpan, group.TitleSpan, Text: group.Node.Text.ToString())).ToArray();
            Assert.Equal(model.GetProperty("subgraphs").GetArrayLength(), groups.Count);
            foreach (JsonElement expected in model.GetProperty("subgraphs").EnumerateArray()) {
                EntitySubgraph group = Assert.Single(groups, item => item.Name.SequenceEqual(expected.GetProperty("name").GetString()));
                Assert.Equal(expected.GetProperty("title").GetString(), MermaidText.Decode(group.Title));
                var members = new List<string>();
                foreach (SyntaxNode child in group.Node.Children()) {
                    if (child.Kind == SyntaxKind.EntityNode)
                        members.Add(child.As<EntityNode>().Name.ToString());
                    else if (child.Kind == SyntaxKind.EntitySubgraph)
                        members.Add(child.As<EntitySubgraph>().Name.ToString());
                }
                Assert.Equal(expected.GetProperty("members").EnumerateArray().Select(item => item.GetString()).Order(), members.Order());
            }
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
            Assert.Equal(rawGroups, groups.Select(group => (group.NameSpan, group.TitleSpan, Text: group.Node.Text.ToString())).ToArray());
            if (id == "relationshipClasses")
                Assert.Contains("#123456", SvgEncoder.EncodeToString(scene, new RasterOptions()));
            if (id == "localDirection") {
                (Vector2 Min, Vector2 Max) a = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == "A"));
                (Vector2 Min, Vector2 Max) b = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == "B"));
                Assert.True(a.Max.X <= b.Min.X);
            }
            foreach (JsonElement expected in model.GetProperty("entities").EnumerateArray()) {
                string name = expected.GetProperty("name").GetString()!;
                ScenePart part = Assert.Single(scene.Parts, part => part.Id == name && part.Kind == ScenePartKind.Node);
                string alias = expected.GetProperty("alias").GetString()!;
                Assert.Equal(alias.Length > 0 ? alias : name, part.Text.Split('\n')[0]);
                var fields = new List<EntityField>();
                foreach (EntityField field in document.Descendants<EntityField>()) {
                    if (field.Owner.Name.SequenceEqual(name))
                        fields.Add(field);
                }

                Assert.Equal(expected.GetProperty("attributes").GetArrayLength(), fields.Count);
                for (int i = 0; i < fields.Count; i++) {
                    JsonElement reference = expected.GetProperty("attributes")[i];
                    Assert.Equal(reference.GetProperty("type").GetString(), fields[i].Type.ToString());
                    Assert.Equal(reference.GetProperty("name").GetString(), fields[i].Name.ToString());
                    Assert.Equal(reference.GetProperty("comment").GetString(), fields[i].Comment.ToString());
                    EntityKeys keys = EntityKeys.None;
                    foreach (JsonElement key in reference.GetProperty("keys").EnumerateArray())
                        keys |= key.GetString()!.ToUpperInvariant() switch { "PK" => EntityKeys.Primary, "FK" => EntityKeys.Foreign, "UK" => EntityKeys.Unique, _ => EntityKeys.None };
                    Assert.Equal(keys, fields[i].Keys);
                }
            }
            ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
            Assert.Equal(model.GetProperty("relationships").GetArrayLength(), edges.Length);
            for (int i = 0; i < edges.Length; i++) {
                JsonElement expected = model.GetProperty("relationships")[i];
                Assert.Equal(expected.GetProperty("from").GetProperty("name").GetString(), scene.Parts[edges[i].From].Id);
                Assert.Equal(expected.GetProperty("to").GetProperty("name").GetString(), scene.Parts[edges[i].To].Id);
                Assert.Equal(expected.GetProperty("label").GetString(), edges[i].Text);
            }
        }
        Assert.All(document.Diagnostics.ToArray(), diagnostic => Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, source.Length));
        MermaidDocument fresh = context.ParseReused("erDiagram\nFresh");
        Assert.False(fresh.HasErrors);
        Assert.Empty(fresh.Diagnostics.ToArray());
    }

    private static EntityCardinality Cardinality(string text) => text switch {
        "zeroOrOne" => EntityCardinality.ZeroOrOne,
        "zeroOrMore" => EntityCardinality.ZeroOrMore,
        "oneOrMore" => EntityCardinality.OneOrMore,
        "mdParent" => EntityCardinality.Parent,
        _ => EntityCardinality.ExactlyOne,
    };

    [Theory]
    [MemberData(nameof(PieCases))]
    public void Pie_ReferenceGrammarValuesDuplicatesAndPixelContent(string id, bool crlf) {
        using JsonDocument corpus = Corpus("pie");
        JsonElement entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(entry.GetProperty("error").GetBoolean(), document.HasErrors);
        var slices = new List<PieSlice>();
        foreach (PieSlice slice in document.Descendants<PieSlice>())
            slices.Add(slice);
        if (!document.HasErrors) {
            JsonElement model = entry.GetProperty("model");
            Accessibility(document, model);
            foreach (PieDiagram diagram in document.Descendants<PieDiagram>())
                Assert.Equal(model.GetProperty("showData").GetBoolean(), diagram.HasShowData);
            Assert.Equal(model.TryGetProperty("title", out JsonElement expectedTitle), document.TryGetTitle(out SourceSpan actualTitle));
            if (model.TryGetProperty("title", out expectedTitle))
                Assert.Equal(expectedTitle.GetString(), MermaidText.Decode(document.Text(actualTitle)));
            (string, double Value)[] actual = slices.DistinctBy(slice => slice.GetLabelText()).Select(slice => (MermaidText.Decode(slice.GetLabelText()), slice.Value)).ToArray();
            (string, double)[] expected = entry.GetProperty("model").GetProperty("sections").EnumerateArray().Select(slice => (MermaidText.Decode(slice.GetProperty("label").GetString()), slice.GetProperty("value").GetDouble())).ToArray();
            Assert.Equal(expected, actual);
            (SourceSpan LabelSpan, SourceSpan ValueSpan, string Label)[] raw = slices.Select(slice => (slice.LabelSpan, slice.ValueSpan, Label: slice.Label.ToString())).ToArray();
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
            string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
            string text = string.Join('\n', XDocument.Parse(svg).Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value));
            foreach ((string, double) slice in expected)
                Assert.Contains(slice.Item1.Replace('\n', ' '), text.Replace('\n', ' '));
            if (id is "duplicate" or "zeroFirst")
                Assert.Single(XDocument.Parse(svg).Descendants().Where(element => element.Name.LocalName == "text" && element.Value == "A"));
            Assert.Equal(raw, slices.Select(slice => (slice.LabelSpan, slice.ValueSpan, Label: slice.Label.ToString())).ToArray());
        }
        else if (id is not "unclosed") { // Mermaid's strings span lines: an unclosed one takes the next slice
            Assert.Contains(slices, slice => slice.GetLabelText() == "Recovered");
        }

        Assert.All(document.Diagnostics.ToArray(), diagnostic => Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, source.Length));
        MermaidDocument fresh = context.ParseReused("pie\n\"Fresh\": 1");
        Assert.False(fresh.HasErrors);
        Assert.Empty(fresh.Diagnostics.ToArray());
    }
}
