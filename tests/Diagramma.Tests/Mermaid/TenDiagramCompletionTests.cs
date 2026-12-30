using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.Quadrant;
using Diagramma.Mermaid.Diagrams.Radar;
using Diagramma.Mermaid.Diagrams.Sankey;
using Diagramma.Mermaid.Diagrams.Packet;
using Diagramma.Mermaid.Diagrams.Treemap;
using Diagramma.Mermaid.Diagrams.Mindmap;
using Diagramma.Mermaid.Diagrams.Ishikawa;
using Diagramma.Mermaid.Diagrams.Cynefin;
using Diagramma.Mermaid.Diagrams.Venn;
using Diagramma.Mermaid.Diagrams.TreeView;

namespace Diagramma.Tests.Mermaid;

[Collection(SerialImaging.Name)]
public sealed class TenDiagramCompletionTests {
    private static readonly string[] Types = ["quadrant", "radar", "sankey", "packet", "treemap", "mindmap", "ishikawa", "cynefin", "venn", "treeview"];
    private static JsonDocument Corpus(string type) => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", type + ".json")));
    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var result = new List<T>();
        foreach (var item in document.Descendants<T>())
            result.Add(item);
        return result;
    }
    public static TheoryData<string, string, bool> Cases {
        get {
            var result = new TheoryData<string, string, bool>();
            foreach (string type in Types) {
                using var corpus = Corpus(type);
                foreach (var entry in corpus.RootElement.GetProperty("cases").EnumerateArray())
                    foreach (bool crlf in new[] { false, true })
                        result.Add(type, entry.GetProperty("id").GetString()!, crlf);
            }
            return result;
        }
    }
    private static IEnumerable<JsonElement> Flatten(JsonElement entries, string children) {
        foreach (var entry in entries.EnumerateArray()) {
            yield return entry;
            if (entry.TryGetProperty(children, out var nested))
                foreach (var child in Flatten(nested, children))
                    yield return child;
        }
    }
    private static string Normalize(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);
    [Theory]
    [MemberData(nameof(Cases))]
    public void ReferenceCore_GrammarValuesOwnershipAndRetainedSyntax(string type, string id, bool crlf) {
        using var corpus = Corpus(type);
        var entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        if (type == "sankey" && id is "malformed" or "negative") {
            // Retain the source value and warn while the renderer counts it as zero.
            Assert.False(document.HasErrors);
            Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning && diagnostic.Code == DiagnosticCode.SankeyInvalidValue);
            if (id == "malformed")
                Assert.Equal("Recovered", All<SankeyLink>(document)[1].From.Name.ToString());
            Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document));
            return;
        }
        bool expectedError = entry.GetProperty("error").GetBoolean();
        if (expectedError && !document.HasErrors)
            MermaidDiagram.Arrange(document);
        Assert.Equal(expectedError, document.HasErrors);
        if (document.HasErrors) {
            if (type == "quadrant")
                Assert.Equal("Recovered", Assert.Single(All<QuadrantPoint>(document)).Name.ToString());
            if (type == "radar" && id == "malformed")
                Assert.Equal("recovered", Assert.Single(All<RadarCurve>(document)).Id.ToString());
            if (type == "sankey" && id == "missing")
                Assert.Equal("Recovered", Assert.Single(All<SankeyLink>(document)).From.Name.ToString());
            if (type == "packet" && id is "malformed" or "reverse" or "zero")
                Assert.Equal("Recovered", Assert.Single(All<PacketField>(document)).Label.ToString());
            if (type == "treemap")
                Assert.Contains(All<TreemapItem>(document), item => item.Label.SequenceEqual("Recovered"));
            if (type == "cynefin" && id == "unclosed") // as in Mermaid, the string runs to the next quote, on the next line
                Assert.Contains(All<CynefinItem>(document), item => item.Label.StartsWith("Wrong") && item.Label.EndsWith("complex "));
            else if (type == "cynefin")
                Assert.Contains(All<CynefinItem>(document), item => item.Label.SequenceEqual("Recovered"));
            if (type == "treeview")
                Assert.Equal("Child", Assert.Single(All<TreeViewNode>(document)).Name.ToString());
            return;
        }
        if (id == "empty") {
            if (type is "cynefin" or "quadrant" or "treeview" or "venn" or "packet" or "radar" or "treemap" or "mindmap" or "ishikawa") {
                Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document));
                Assert.False(document.HasErrors);
            }
            else {
                Assert.Null(MermaidDiagram.Arrange(document));
                Assert.True(document.HasErrors);
            }
            return;
        }
        var model = entry.GetProperty("model");
        if (model.TryGetProperty("title", out var expectedTitle)) {
            Assert.True(document.TryGetTitle(out var title));
            Assert.Equal(expectedTitle.GetString(), MermaidText.Decode(document.Text(title).Trim('"')));
        }
        if (model.TryGetProperty("accTitle", out var accessTitle))
            Assert.Equal(accessTitle.GetString(), string.Join("", All<AccessibleTitle>(document).Select(item => item.NormalizedText.ToString())));
        if (model.TryGetProperty("accDescr", out var accessDescription))
            Assert.Equal(accessDescription.GetString(), string.Join("", All<AccessibleDescription>(document).Select(item => item.NormalizedText.ToString())));
        switch (type) {
            case "quadrant": {
                foreach (var axis in All<QuadrantAxis>(document)) {
                    var reference = model.GetProperty(axis.Axis == QuadrantAxisKind.X ? "xAxis" : "yAxis");
                    Assert.Equal(reference.GetProperty("start").GetProperty("text").GetString(), MermaidText.Decode(axis.Low.Trim('"')));
                    if (axis.HasHigh)
                        Assert.Equal(reference.GetProperty("end").GetProperty("text").GetString(), MermaidText.Decode(axis.High.Trim('"')));
                }
                var actual = All<QuadrantPoint>(document);
                var expected = model.GetProperty("points").EnumerateArray().ToArray();
                Assert.Equal(expected.Length, actual.Count);
                for (int i = 0; i < actual.Count; i++) {
                    Assert.Equal(expected[i].GetProperty("label").GetProperty("text").GetString(), MermaidText.Decode(actual[i].Name.Trim('"')));
                    Assert.Equal(double.Parse(expected[i].GetProperty("x").GetString()!, System.Globalization.CultureInfo.InvariantCulture), actual[i].X);
                    Assert.Equal(double.Parse(expected[i].GetProperty("y").GetString()!, System.Globalization.CultureInfo.InvariantCulture), actual[i].Y);
                }
                break;
            }
            case "radar": {
                var axes = All<RadarAxis>(document);
                Assert.Equal(model.GetProperty("axes").EnumerateArray().Select(item => item.GetProperty("name").GetString()), axes.Select(item => item.Id.ToString()));
                Assert.Equal(model.GetProperty("axes").EnumerateArray().Select(item => item.GetProperty("label").GetString()), axes.Select(item => MermaidText.Decode(item.Label.Trim('"'))));
                foreach (var option in All<RadarOption>(document)) {
                    var expectedOptions = model.GetProperty("options");
                    string key = option.Kind.ToString();
                    key = char.ToLowerInvariant(key[0]) + key[1..];
                    if (option.Kind == RadarOptionKind.ShowLegend)
                        Assert.Equal(expectedOptions.GetProperty(key).GetBoolean(), option.IsLegendShown);
                    else if (option.Kind == RadarOptionKind.Graticule)
                        Assert.Equal(expectedOptions.GetProperty(key).GetString(), option.Value.ToString());
                    else
                        Assert.Equal(expectedOptions.GetProperty(key).GetDouble(), option.Number);
                }
                var expected = model.GetProperty("curves").EnumerateArray().ToArray();
                var curves = All<RadarCurve>(document);
                Assert.Equal(expected.Length, curves.Count);
                for (int i = 0; i < curves.Count; i++) {
                    Assert.Equal(expected[i].GetProperty("name").GetString(), curves[i].Id.ToString());
                    var values = new List<double>();
                    foreach (var axis in axes) {
                        if (id != "keyed")
                            break;
                        foreach (var value in curves[i].Values)
                            if (value.Key.SequenceEqual(axis.Id))
                                values.Add(value.Value);
                    }
                    if (id != "keyed")
                        foreach (var value in curves[i].Values)
                            values.Add(value.Value);
                    Assert.Equal(expected[i].GetProperty("entries").EnumerateArray().Select(item => item.GetProperty("value").GetDouble()), values);
                }
                break;
            }
            case "sankey": {
                var actual = All<SankeyLink>(document);
                var expected = model.GetProperty("links").EnumerateArray().ToArray();
                if (id == "multilineStatements") {
                    Assert.Contains("\n\n", Normalize(All<SankeyNode>(document)[0].Name.ToString()));
                    Assert.Empty(All<AccessibleTitle>(document));
                }
                // The pinned service removes blank lines before CSV parsing; keep the authored lines in our spans.
                string Csv(SankeyNode node) => Normalize(node.Name.ToString()).Replace("\"\"", "\"", StringComparison.Ordinal).Replace("\n\n", "\n", StringComparison.Ordinal);
                Assert.Equal(model.GetProperty("nodes").EnumerateArray().Select(item => item.GetProperty("id").GetString()), All<SankeyNode>(document).Select(Csv));
                Assert.Equal(expected.Length, actual.Count);
                for (int i = 0; i < actual.Count; i++) {
                    Assert.Equal(expected[i].GetProperty("source").GetString(), Csv(actual[i].From));
                    Assert.Equal(expected[i].GetProperty("target").GetString(), Csv(actual[i].To));
                    Assert.Equal(expected[i].GetProperty("value").GetDouble(), actual[i].Value);
                }
                break;
            }
            case "packet": {
                var actual = All<PacketField>(document);
                var expected = model.GetProperty("fields").EnumerateArray().ToArray();
                Assert.Equal(expected.Length, actual.Count);
                for (int i = 0; i < actual.Count; i++) {
                    Assert.Equal(expected[i].GetProperty("start").GetInt32(), actual[i].Start);
                    Assert.Equal(expected[i].GetProperty("end").GetInt32(), actual[i].End);
                    Assert.Equal(expected[i].GetProperty("bits").GetInt32(), actual[i].Bits);
                    Assert.Equal(expected[i].GetProperty("label").GetString(), actual[i].Label.ToString().Replace("\\\"", "\"", StringComparison.Ordinal));
                }
                break;
            }
            case "treemap": {
                var actual = All<TreemapItem>(document);
                var expected = Flatten(model.GetProperty("roots"), "children").ToArray();
                Assert.Equal(expected.Length, actual.Count);
                for (int i = 0; i < actual.Count; i++) {
                    Assert.Equal(expected[i].GetProperty("name").GetString(), actual[i].Label.ToString());
                    Assert.Equal(expected[i].TryGetProperty("value", out var value), actual[i].IsLeaf);
                    if (actual[i].IsLeaf)
                        Assert.Equal(value.GetDouble(), actual[i].Value);
                    int depth = 0;
                    for (var parent = actual[i].Node.Parent; parent.Is<TreemapItem>(); parent = parent.Parent)
                        depth++;
                    Assert.Equal(expected[i].GetProperty("depth").GetInt32(), depth);
                }
                break;
            }
            case "mindmap": {
                var actual = All<MindmapNode>(document);
                var expected = model.GetProperty("nodes").EnumerateArray().ToArray();
                Assert.Equal(expected.Length, actual.Count);
                for (int i = 0; i < actual.Count; i++) {
                    Assert.Equal(expected[i].GetProperty("label").GetString(), Normalize(actual[i].Label.ToString()));
                    if (expected[i].TryGetProperty("parent", out var parent))
                        Assert.Equal(actual[parent.GetInt32()].Node, actual[i].Node.Parent);
                }
                break;
            }
            case "ishikawa": {
                var actual = All<IshikawaNode>(document);
                Assert.Equal(model.GetProperty("effect").GetProperty("text").GetString(), actual[0].Text.ToString());
                var expected = Flatten(model.GetProperty("causes"), "causes").ToArray();
                Assert.Equal(expected.Select(item => item.GetProperty("text").GetString()), actual.Skip(1).Select(item => item.Text.ToString()));
                void Ownership(IshikawaNode parent, JsonElement children) {
                    var nodes = new List<IshikawaNode>();
                    foreach (var child in parent.Causes)
                        nodes.Add(child);
                    Assert.Equal(children.GetArrayLength(), nodes.Count);
                    for (int i = 0; i < nodes.Count; i++) {
                        Assert.Equal(children[i].GetProperty("text").GetString(), nodes[i].Text.ToString());
                        Ownership(nodes[i], children[i].GetProperty("causes"));
                    }
                }
                Ownership(actual[0], model.GetProperty("causes"));
                break;
            }
            case "cynefin": {
                var expected = model.GetProperty("domains").EnumerateArray().ToArray();
                var items = All<CynefinItem>(document);
                foreach (var domain in expected) {
                    string name = domain.GetProperty("name").GetString()!;
                    Assert.Equal(domain.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("label").GetString()), items.Where(item => item.Owner.IsEffective && item.Owner.Name.SequenceEqual(name)).Select(item => item.Label.ToString()));
                }
                var transitions = All<CynefinTransition>(document);
                var referenceTransitions = model.GetProperty("transitions").EnumerateArray().ToArray();
                Assert.Equal(referenceTransitions.Length, transitions.Count);
                for (int i = 0; i < transitions.Count; i++) {
                    Assert.Equal(referenceTransitions[i].GetProperty("from").GetString(), transitions[i].From.ToString().ToLowerInvariant());
                    Assert.Equal(referenceTransitions[i].GetProperty("to").GetString(), transitions[i].To.ToString().ToLowerInvariant());
                    if (referenceTransitions[i].TryGetProperty("label", out var label))
                        Assert.Equal(label.GetString(), transitions[i].Label.ToString());
                }
                break;
            }
            case "venn": {
                var expected = model.GetProperty("subsets").EnumerateArray().ToArray();
                var actual = All<VennArea>(document);
                Assert.Equal(expected.Length, actual.Count);
                for (int i = 0; i < actual.Count; i++) {
                    var members = new List<string>();
                    foreach (var member in actual[i].Members)
                        members.Add(member.Name.ToString());
                    Assert.Equal(expected[i].GetProperty("sets").EnumerateArray().Select(item => item.GetString()), members);
                    Assert.Equal(expected[i].TryGetProperty("size", out var size) ? size.GetDouble() : (double?)null, actual[i].Size);
                    if (expected[i].TryGetProperty("label", out var label))
                        Assert.Equal(label.GetString(), actual[i].Label.ToString());
                }
                var texts = All<VennText>(document);
                var referenceTexts = model.GetProperty("textNodes").EnumerateArray().ToArray();
                Assert.Equal(referenceTexts.Length, texts.Count);
                for (int i = 0; i < texts.Count; i++) {
                    Assert.Equal(referenceTexts[i].GetProperty("id").GetString(), texts[i].Id.ToString());
                    var members = new List<string>();
                    if (texts[i].TryGetArea(out var area)) {
                        foreach (var member in area.Members)
                            members.Add(member.Name.ToString());
                    }
                    else {
                        foreach (var member in texts[i].Members)
                            members.Add(member.Name.ToString());
                    }
                    Assert.Equal(referenceTexts[i].GetProperty("sets").EnumerateArray().Select(item => item.GetString()), members);
                }
                break;
            }
            case "treeview": {
                var expected = Flatten(model.GetProperty("roots"), "children").ToArray();
                var actual = All<TreeViewNode>(document);
                Assert.Equal(expected.Length, actual.Count);
                for (int i = 0; i < actual.Count; i++) {
                    Assert.Equal(expected[i].GetProperty("name").GetString(), actual[i].Name.ToString());
                    Assert.Equal(expected[i].GetProperty("directory").GetBoolean(), actual[i].IsFolder);
                    if (expected[i].TryGetProperty("description", out var description))
                        Assert.Equal(description.GetString(), actual[i].Description.ToString());
                    if (expected[i].TryGetProperty("icon", out var icon))
                        Assert.Equal(icon.GetString(), actual[i].Icon.ToString());
                    int depth = 0;
                    for (var parent = actual[i].Node.Parent; parent.Is<TreeViewNode>(); parent = parent.Parent)
                        depth++;
                    Assert.Equal(expected[i].GetProperty("depth").GetInt32(), depth);
                }
                break;
            }
        }
        var snapshot = All<SyntaxNode>(document).Select(item => (item.Kind, item.Span, Parent: item.Parent.Index, Text: item.Text.ToString())).ToArray();
        var rendered = MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        var scene = Assert.IsType<PixelScene>(rendered);
        Assert.False(document.HasErrors);
        if (type == "radar" && id is "missing" or "repeated" or "badKey" or "duplicateKey" or "mixed") {
            Assert.Single(document.Diagnostics.ToArray().Where(item => item.Code == DiagnosticCode.InvalidCurve && item.Severity == DiagnosticSeverity.Warning));
            string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
            Assert.DoesNotContain("NaN", svg);
            if (id == "mixed")
                Assert.Contains("Visible", svg);
        }
        if (type == "venn" && id == "text") {
            string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
            Assert.Contains("Inside", svg);
            Assert.DoesNotContain("Together", svg);
        }
        if (type == "mindmap" && id is "repeated" or "repeatedAncestor") {
            var nodes = scene.Parts.Where(part => part.Kind == ScenePartKind.Node).ToArray();
            Assert.Equal(model.GetProperty("nodes").GetArrayLength(), nodes.Length);
            foreach (var reference in model.GetProperty("nodes").EnumerateArray())
                Assert.Contains(nodes, node => node.Text == reference.GetProperty("label").GetString());
        }
        Assert.Equal(snapshot, All<SyntaxNode>(document).Select(item => (item.Kind, item.Span, Parent: item.Parent.Index, Text: item.Text.ToString())).ToArray());
    }

    [Fact]
    public void Cynefin_LastDomainWinsWhileEarlierSourceRemainsAvailable() {
        using var context = new MermaidParserContext();
        var document = context.Parse("cynefin-beta\nclear \"First\"\nclear \"Second\"");
        var domains = All<CynefinDomain>(document);
        Assert.Equal(2, domains.Count);
        Assert.False(domains[0].IsEffective);
        Assert.True(domains[1].IsEffective);
        Assert.Equal(new[] { "First", "Second" }, All<CynefinItem>(document).Select(item => item.Label.ToString()));
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document));
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("Second", svg);
        Assert.DoesNotContain("First", svg);
        Assert.Single(document.Diagnostics.ToArray());
    }

    [Fact]
    public void Radar_SkippedCurveWarningDoesNotAccumulateAcrossRedraws() {
        using var context = new MermaidParserContext();
        var document = context.Parse("radar-beta\naxis a,b,c\ncurve wrong{1,2}\ncurve right{2,3,4}");
        for (int i = 0; i < 3; i++) {
            Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document));
            var warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            Assert.Equal(DiagnosticCode.InvalidCurve, warning.Code);
        }
        Assert.Equal(2, All<RadarCurve>(document).Count);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void Venn_NonpositiveSizesKeepEmptyRenderingAndAuthoredValue(string value) {
        using var context = new MermaidParserContext();
        var document = context.Parse($"venn-beta\nset A: {value}\nset B: 0");
        for (int i = 0; i < 2; i++) {
            var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document));
            string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
            Assert.DoesNotContain("NaN", svg);
            Assert.DoesNotContain("Infinity", svg);
            Assert.Empty(scene.Parts);
            Assert.DoesNotContain(XDocument.Parse(svg).Descendants(), element => element.Name.LocalName is "circle" or "ellipse" or "polygon" or "text");
            Assert.Equal(double.Parse(value, System.Globalization.CultureInfo.InvariantCulture), All<VennArea>(document)[0].Size);
            Assert.Equal(value == "-1" ? 1 : 0, document.Diagnostics.ToArray().Length);
        }
    }

    [Fact]
    public void Packet_QuotedLabelsKeepSourceDelimitersAndReadableText() {
        const string source = "packet-beta\n0-7: 'Single'\n8-15: \"A \\\"quote\\\"\"";
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var fields = All<PacketField>(document);
        Assert.Equal("Single", fields[0].Label.ToString());
        Assert.Equal("A \\\"quote\\\"", fields[1].Label.ToString());
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document));
        var labels = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value).ToArray();
        Assert.Contains("Single", labels);
        Assert.Contains("A \"quote\"", labels);
        Assert.Equal("Single", fields[0].Label.ToString());
    }

    public static TheoryData<string, int> Exports {
        get {
            var result = new TheoryData<string, int>();
            foreach (string type in Types)
                foreach (int width in new[] { 240, 1000 })
                    result.Add(type, width);
            return result;
        }
    }
    [Theory]
    [MemberData(nameof(Exports))]
    public void CoreExports_ReadableSvgFiniteBoundsAndCpuPixels(string type, int width) {
        using var corpus = Corpus(type);
        string source = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == "basic").GetProperty("source").GetString()!;
        foreach (var theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            using var context = new MermaidParserContext();
            var document = context.Parse(source);
            var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme, Width = width }));
            Assert.False(document.HasErrors);
            var labels = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value).ToArray();
            string[] expectedLabels = type switch {
                "quadrant" => ["Priorities", "North", "South", "Low", "High"],
                "radar" => ["Product", "Speed", "Quality", "Cost", "Current", "Target"],
                "sankey" => ["Source", "Build", "Ship", "Waste"],
                "packet" => ["Message", "Header", "Flags", "Payload"],
                "treemap" => ["Products", "Hardware", "Software", "Desktop", "Mobile"],
                "mindmap" => ["Project", "Design", "Research", "Delivery"],
                "ishikawa" => ["Slow delivery", "People", "Training", "Capacity", "Process", "Review"],
                "cynefin" => ["Decisions", "Routine", "Analyze", "Experiment", "Act", "Investigate"],
                "venn" => ["Interests", "Alpha", "Beta"],
                _ => ["Project", "src", "app.cs", "README.md"],
            };
            foreach (string expected in expectedLabels)
                Assert.Contains(labels, label => label.Contains(expected, StringComparison.Ordinal));
            var raster = new RgbaRaster();
            scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
            Assert.InRange(raster.Width, 1, 16384);
            Assert.InRange(raster.Height, 1, 16384);
            var pixels = raster.Pixels.Span;
            bool ink = false;
            for (int i = 4; i < pixels.Length && !ink; i += 4)
                ink = !pixels.Slice(i, 4).SequenceEqual(pixels[..4]);
            Assert.True(ink);
            for (int i = 0; i < scene.Parts.Count; i++) {
                var (min, max) = scene.PartBounds(i);
                Assert.True(float.IsFinite(min.X) && float.IsFinite(min.Y) && float.IsFinite(max.X) && float.IsFinite(max.Y));
                Assert.InRange(min.X, 0, raster.Width);
                Assert.InRange(min.Y, 0, raster.Height);
                Assert.InRange(max.X, min.X, raster.Width);
                Assert.InRange(max.Y, min.Y, raster.Height);
            }
        }
    }
}
