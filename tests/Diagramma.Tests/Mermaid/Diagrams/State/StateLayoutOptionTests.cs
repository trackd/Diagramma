using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

[Collection(SerialImaging.Name)]
public sealed class StateLayoutOptionTests {
    [Fact]
    public void TypedGeometryReadsAndScalarWrites_DoNotAllocateAfterWarmup() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'wrappingWidth':60,'minNodeWidth':320"));
        var values = new ConfigurationNumbers.Setting[(int)ConfigurationNumbers.Key.Count];
        for (int i = 0; i < 10; i++) {
            StateConfiguration.StateGeometry(document);
            ConfigurationNumbers.Take(values, ConfigurationNumbers.Key.StateWrappingWidth, "60", true, new(12, 2));
            ConfigurationNumbers.Take(values, ConfigurationNumbers.Key.StateMinNodeWidth, "320", true, new(22, 3));
        }
        float total = 0;
        long allocated = Allocations.Measure(() => {
            total = 0;
            for (int i = 0; i < 100; i++) {
                (float? WrappingWidth, float? MinNodeWidth, float? NodeSpacing, float? RankSpacing, ThemeReader.CurveSetting Curve) geometry = StateConfiguration.StateGeometry(document);
                total += geometry.WrappingWidth!.Value + geometry.MinNodeWidth!.Value;
                ConfigurationNumbers.Take(values, ConfigurationNumbers.Key.StateWrappingWidth, "60", true, new(12, 2));
                ConfigurationNumbers.Take(values, ConfigurationNumbers.Key.StateMinNodeWidth, "320", true, new(22, 3));
            }
        });
        Assert.Equal(0, allocated);
        Assert.Equal(38000, total);
        Assert.Equal(60, values[(int)ConfigurationNumbers.Key.StateWrappingWidth].Value);
        Assert.Equal(320, values[(int)ConfigurationNumbers.Key.StateMinNodeWidth].Value);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void EffectiveSettings_LeaveRawConfigurationRowsAndNodeCountUnchanged() {
        string source = "---\nconfig:\n  state:\n    minNodeWidth: 600\n---\n%%{init:{'state':{'minNodeWidth':320}}}%%\n%%{init:{'state':{'minNodeWidth':null,'wrappingWidth':60}}}%%\n" + Body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(document.TryGetFrontMatter(out FrontMatter matter));
        string rawFrontMatter = matter.Content.ToString();
        int nodes = document.NodeCount;
        PixelGraph? graph = StateLayout.Arrange(document, Options(true));
        Assert.NotNull(graph);
        Assert.Equal(336, graph.Graph.Items[0].Width, 3);
        Assert.Equal(nodes, document.NodeCount);
        Assert.Equal(rawFrontMatter, matter.Content.ToString());
        Assert.Contains("600", rawFrontMatter, StringComparison.Ordinal);
        var directives = new List<string>();
        foreach (Directive directive in document.Descendants<Directive>())
            directives.Add(directive.Arguments.ToString());
        Assert.Equal(new[] { "{'state':{'minNodeWidth':320}}", "{'state':{'minNodeWidth':null,'wrappingWidth':60}}" }, directives);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ReusedDocument_KeepsHostFontDependentSizingPerRender() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'wrappingWidth':60,'minNodeWidth':320"));
        PixelGraph? small = StateLayout.Arrange(document, Options(true));
        PixelGraph? large = StateLayout.Arrange(document, Options(true) with { Font = new LabelFont { Size = 32 } });
        Assert.NotNull(small);
        Assert.NotNull(large);
        Assert.Equal(336, small.Graph.Items[0].Width, 3);
        Assert.Equal(352, large.Graph.Items[0].Width, 3);
        Assert.True(large.Graph.Items[0].Height > small.Graph.Items[0].Height);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void RepeatedArrange_KeepsOneDiagnosticAtTheInvalidSource() {
        using var context = new MermaidParserContext();
        string source = Init("'minNodeWidth':-1");
        MermaidDocument document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.Arrange(document, Options(true)));
        Assert.NotNull(MermaidDiagram.Arrange(document, Options(true) with { Theme = DiagramTheme.Default }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
        Assert.Equal("-1", document.Text(diagnostic.Span).ToString());
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConfiguredMembers_StayInsideCompositeGroupsWithTheirConnections(bool modern) {
        const string body = "stateDiagram-v2\nstate Outer {\nstate \"Handling a request with several detailed steps\" as Active\nActive --> Done\n}\nOuter --> Finished";
        using var context = new MermaidParserContext();
        PixelGraph graph = Graph(context, Init("'wrappingWidth':60,'minNodeWidth':320", body), modern);
        PixelScene scene = Scene(graph, modern);
        int group = scene.Parts.ToList().FindIndex(part => part.Id == "Outer");
        int member = scene.Parts.ToList().FindIndex(part => part.Id == "Active");
        (Vector2 Min, Vector2 Max) outer = scene.PartBounds(group);
        (Vector2 Min, Vector2 Max) inner = scene.PartBounds(member);
        Assert.True(inner.Min.X >= outer.Min.X && inner.Min.Y >= outer.Min.Y && inner.Max.X <= outer.Max.X && inner.Max.Y <= outer.Max.Y);
        Assert.True(inner.Max.X - inner.Min.X >= 336);
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Edge && scene.Parts[part.From].Id == "Outer" && scene.Parts[part.To].Id == "Finished");
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Edge && scene.Parts[part.From].Id == "Active" && scene.Parts[part.To].Id == "Done");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WrappingOverride_WinsOverHostWidthOnlyForOrdinaryStates(bool useSourceTheme) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'wrappingWidth':600,'minNodeWidth':320"));
        PixelLayoutOptions options = Options(true) with { WrapWidth = 30, Theme = useSourceTheme ? null : DiagramTheme.Default };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        PixelGraph? graph = StateLayout.Arrange(document, options);
        Assert.NotNull(graph);
        Assert.Single(Assert.Single(graph.Boxes, box => box.Id == "Active").Text.Lines.ToArray());
        Assert.True(Assert.Single(graph.Boxes, box => box.IsNote).Text.Lines.Count > 1);
        Assert.Equal(336, graph.Graph.Items[0].Width, 3);
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == "Active"));
        Assert.True(bounds.Max.X - bounds.Min.X >= 336);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void OtherFamilySettings_DoNotChangeStateGeometry() {
        using var context = new MermaidParserContext();
        PixelScene baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Body, Options(true)));
        MermaidDocument document = context.ParseReused("%%{init:{'flowchart':{'wrappingWidth':20,'minNodeWidth':800}}}%%\n" + Body);
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true)));
        Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ReusedContext_DropsPreviousGeometrySettings() {
        using var context = new MermaidParserContext();
        PixelGraph configured = Graph(context, Init("'wrappingWidth':60,'minNodeWidth':320"), true);
        PixelGraph plain = Graph(context, Body, true);
        Assert.Equal(336, configured.Graph.Items[0].Width, 3);
        Assert.True(plain.Graph.Items[0].Width < 336);
        Assert.True(configured.Boxes[0].Text.Lines.Count > plain.Boxes[0].Text.Lines.Count);
        PixelGraph wide = Graph(context, Init("'wrappingWidth':600,'minNodeWidth':24"), true);
        Assert.Single(wide.Boxes[0].Text.Lines.ToArray());
    }

    private const string Label = "Handling a request with several detailed steps";
    private const string Body = "stateDiagram-v2\nstate \"" + Label + "\" as Active\nActive --> Done: Transition text remains separate\nnote right of Active: Note text remains separate";
    private static string Init(string settings, string body = Body) => "%%{init:{'state':{" + settings + "}}}%%\n" + body;
    private static PixelLayoutOptions Options(bool modern) => new() { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Padding = 8, WrapWidth = 200 };
    private static PixelGraph Graph(MermaidParserContext context, string source, bool modern) {
        MermaidDocument document = context.ParseReused(source);
        PixelGraph? graph = StateLayout.Arrange(document, Options(modern));
        Assert.NotNull(graph);
        Assert.Empty(document.Diagnostics.ToArray());
        return graph;
    }
    private static PixelScene Scene(PixelGraph graph, bool modern) {
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null);
        return builder.Build(size.X, size.Y, theme: modern ? DiagramTheme.Default : DiagramTheme.Classic);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WrappingWidth_ChangesStateRowsWithoutChangingNotesOrTransitions(bool modern) {
        using var context = new MermaidParserContext();
        PixelGraph narrow = Graph(context, Init("'wrappingWidth':60"), modern);
        PixelGraph wide = Graph(context, Init("'wrappingWidth':600"), modern);
        PixelGraph.Box small = Assert.Single(narrow.Boxes, box => box.Id == "Active");
        PixelGraph.Box large = Assert.Single(wide.Boxes, box => box.Id == "Active");
        Assert.True(small.Text.Lines.Count > large.Text.Lines.Count);
        Assert.Single(large.Text.Lines.ToArray());
        Assert.Equal(Label, string.Join(' ', small.Text.Lines.ToArray().Select(line => line.Text)));
        Assert.Equal(Label, large.Text.Lines[0].Text);
        Assert.Equal(Assert.Single(narrow.Boxes, box => box.IsNote).Text.Lines.ToArray(), Assert.Single(wide.Boxes, box => box.IsNote).Text.Lines.ToArray());
        Assert.Equal(Assert.Single(narrow.Lines, line => line.Label.Length > 0).Text!.Lines.ToArray(), Assert.Single(wide.Lines, line => line.Label.Length > 0).Text!.Lines.ToArray());
        foreach (PixelScene? scene in new[] { Scene(narrow, modern), Scene(wide, modern) }) {
            ScenePart transition = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text.Length > 0);
            Assert.Equal("Active", scene.Parts[transition.From].Id);
            Assert.Equal("Done", scene.Parts[transition.To].Id);
            Assert.True(transition.Directed);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MinimumWidth_ReservesLabelRoomPlusBothPaddingSides(bool modern) {
        using var context = new MermaidParserContext();
        PixelGraph graph = Graph(context, Init("'minNodeWidth':320", "stateDiagram-v2\nA: Go\nA --> B"), modern);
        Assert.Equal(336, graph.Graph.Items[0].Width, 3);
        Assert.Equal(336, graph.Graph.Items[1].Width, 3);
        PixelScene scene = Scene(graph, modern);
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Equal(new[] { "Go", "B" }, svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.InRange(raster.Width, 336, 2000);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MinimumWidth_LeavesPseudoStatesChoiceAndBarsAtTheirOwnSizes(bool modern) {
        const string body = "stateDiagram-v2\n[*] --> A\nstate Gate <<choice>>\nstate Fork <<fork>>\nstate Join <<join>>\nA --> Gate\nGate --> [*]";
        using var context = new MermaidParserContext();
        PixelGraph baseline = Graph(context, body, modern);
        PixelGraph configured = Graph(context, Init("'minNodeWidth':320", body), modern);
        for (int i = 0; i < baseline.Boxes.Count; i++) {
            if (baseline.Boxes[i].Id == "A") {
                Assert.Equal(336, configured.Graph.Items[i].Width, 3);
                continue;
            }
            Assert.Equal(baseline.Boxes[i].Shape, configured.Boxes[i].Shape);
            Assert.Equal(baseline.Graph.Items[i].Width, configured.Graph.Items[i].Width);
            Assert.Equal(baseline.Graph.Items[i].Height, configured.Graph.Items[i].Height);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DescriptionBlocks_KeepTheirHostWrappingAndHonorMinimumWidth(bool modern) {
        const string body = "stateDiagram-v2\nA: Processing\nA: Validate request and record audit information\nA --> B";
        using var context = new MermaidParserContext();
        PixelGraph narrow = Graph(context, Init("'wrappingWidth':20,'minNodeWidth':320", body), modern);
        PixelGraph wide = Graph(context, Init("'wrappingWidth':600,'minNodeWidth':320", body), modern);
        PixelGraph.Box small = Assert.Single(narrow.Boxes, box => box.Id == "A");
        PixelGraph.Box large = Assert.Single(wide.Boxes, box => box.Id == "A");
        Assert.Equal(small.Text.Lines.ToArray(), large.Text.Lines.ToArray());
        Assert.Equal(small.Description!.Lines.ToArray(), large.Description!.Lines.ToArray());
        Assert.Equal(336, narrow.Graph.Items[0].Width, 3);
        Assert.Equal(narrow.Graph.Items[0].Width, wide.Graph.Items[0].Width);
        Assert.Equal(narrow.Graph.Items[0].Height, wide.Graph.Items[0].Height);
    }

    [Theory]
    [InlineData("%%{init:{'state':{'wrappingWidth':'60','minNodeWidth':'320'}}}%%")]
    [InlineData("---\nconfig:\n  state:\n    wrappingWidth: 60\n    minNodeWidth: 320\n---")]
    [InlineData("---\nconfig: {state: {wrappingWidth: 60, minNodeWidth: 320}}\n---")]
    [InlineData("---\nconfig:\n  state:\n    minNodeWidth: 600\n---\n%%{init:{'state':{'minNodeWidth':320,'wrappingWidth':60}}}%%\n%%{init:{'state':{'minNodeWidth':null,'wrappingWidth':null}}}%%")]
    public void SettingsFormsAndPrecedence_PreserveSourceAndEffectiveValues(string preamble) {
        using var context = new MermaidParserContext();
        string source = preamble + "\n" + Body;
        MermaidDocument document = context.ParseReused(source);
        PixelGraph? graph = StateLayout.Arrange(document, Options(true));
        Assert.NotNull(graph);
        Assert.Equal(336, graph.Graph.Items[0].Width, 3);
        Assert.True(graph.Boxes[0].Text.Lines.Count > 1);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ZeroWidths_KeepWholeWordsAndRemoveTheDefaultMinimum(bool modern) {
        using var context = new MermaidParserContext();
        PixelGraph graph = Graph(context, Init("'wrappingWidth':0,'minNodeWidth':0"), modern);
        PixelGraph.Box state = Assert.Single(graph.Boxes, box => box.Id == "Active");
        Assert.Equal(Label.Split(' '), state.Text.Lines.ToArray().Select(line => line.Text));
        int index = graph.Boxes.ToList().IndexOf(state);
        Assert.True(graph.Graph.Items[index].Width < 136);
    }

    public static TheoryData<string, string> InvalidSettings() {
        var data = new TheoryData<string, string>();
        foreach (string key in new[] { "wrappingWidth", "minNodeWidth" }) {
            foreach (string value in new[] { "-1", "false", "'bad'", "[20]", "{'bad':1}", "'NaN'" })
                data.Add(key, value);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(InvalidSettings))]
    public void InvalidSettings_WarnAtTheirSourceAndKeepTheDefaultRender(string key, string value) {
        using var context = new MermaidParserContext();
        PixelScene baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Body, Options(true)));
        string source = Init("'" + key + "':" + value);
        MermaidDocument document = context.ParseReused(source);
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true)));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.InRange(diagnostic.Span.Start, source.IndexOf(value, StringComparison.Ordinal), source.IndexOf(value, StringComparison.Ordinal) + value.Length - 1);
        Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start + 1, source.IndexOf(value, StringComparison.Ordinal) + value.Length);
        Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
        Assert.Equal(source, document.SourceText);
    }

    [Fact]
    public void PixelSettings_DoNotChangeTheExistingCellRender() {
        using var context = new MermaidParserContext();
        string plain = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(Body, new TextLayoutOptions { Width = 160 })).ToText();
        MermaidDocument document = context.ParseReused(Init("'wrappingWidth':60,'minNodeWidth':320"));
        TextScene cells = Assert.IsType<TextScene>(OrNull.ArrangeText(document, new TextLayoutOptions { Width = 160 }));
        Assert.Equal(plain, cells.ToText());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    /// <summary>
    /// Unset, `state.wrappingWidth` is Mermaid 13's 120 (diagram-state layout/prepare.ts): "a long state name that should wrap here"
    /// is drawn on four lines in 13.0.0 (Edge, classic) and three in default, as here, each under 120 px. A host that sets its own
    /// wrap width keeps it.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnsetWrappingWidth_WrapsAt120UnlessTheHostSetsItsOwn(bool modern) {
        const string source = "stateDiagram-v2\nstate \"a long state name that should wrap here\" as C\nC --> D";
        using var context = new MermaidParserContext();
        PixelGraph unset = Assert.IsType<PixelGraph>(StateLayout.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        PixelText text = Assert.Single(unset.Boxes, static box => box.Id == "C").Text;
        Assert.Equal(modern ? 3 : 4, text.Lines.Count);
        Assert.InRange(text.Size.X, 1, 120);
        PixelGraph host = Assert.IsType<PixelGraph>(StateLayout.Arrange(context.ParseReused(source), Options(modern) with { WrapWidth = 400 }));
        Assert.Single(Assert.Single(host.Boxes, static box => box.Id == "C").Text.Lines.ToArray());
    }
}
