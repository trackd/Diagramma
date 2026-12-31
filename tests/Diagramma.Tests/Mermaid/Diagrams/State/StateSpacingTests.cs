using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

[Collection(SerialImaging.Name)]
public sealed class StateSpacingTests {
    public static TheoryData<bool, string> Directions() {
        var data = new TheoryData<bool, string>();
        foreach (bool modern in new[] { false, true }) {
            foreach (string direction in new[] { "TB", "BT", "LR", "RL" })
                data.Add(modern, direction);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Directions))]
    public void NodeSpacing_SeparatesSiblingsAcrossTheAuthoredDirection(bool modern, string direction) {
        using var context = new MermaidParserContext();
        string body = Body(direction, "A --> B\nA --> C");
        PixelGraph baseline = Graph(context.ParseReused(body), Options(modern));
        MermaidDocument document = context.ParseReused(Init("'nodeSpacing':180", body));
        PixelGraph actual = Graph(document, Options(modern));
        Assert.Equal(30, Gap(baseline, "B", "C", AcrossX(direction)), 3);
        Assert.Equal(180, Gap(actual, "B", "C", AcrossX(direction)), 3);
        Assert.Equal(Size(baseline, "B"), Size(actual, "B"));
        Assert.Equal(Size(baseline, "C"), Size(actual, "C"));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    // 13.0.0: a state's label without text has no height, so its box is the padding alone; an invisible character keeps its line.
    [Theory]
    [InlineData("``", 16)]
    [InlineData("` `", 16)]
    [InlineData("#nbsp;", 32.1f)]
    public void Mermaid13_LabelWithoutText_HasNoHeight(string label, float height) {
        using var context = new MermaidParserContext();
        PixelGraph graph = Graph(context.ParseReused($"stateDiagram-v2\nstate \"{label}\" as A"), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.Equal(136, Size(graph, "A").Width, 0.05f);
        Assert.Equal(height, Size(graph, "A").Height, 0.05f);
    }

    [Theory]
    [MemberData(nameof(Directions))]
    public void RankSpacing_SeparatesConnectedStatesAlongTheAuthoredDirection(bool modern, string direction) {
        using var context = new MermaidParserContext();
        string body = Body(direction, "A --> B");
        PixelGraph baseline = Graph(context.ParseReused(body), Options(modern));
        MermaidDocument document = context.ParseReused(Init("'rankSpacing':240", body));
        PixelGraph actual = Graph(document, Options(modern));
        Assert.Equal(60, Gap(baseline, "A", "B", !AcrossX(direction)), 3);
        Assert.Equal(240, Gap(actual, "A", "B", !AcrossX(direction)), 3);
        Assert.Equal(Size(baseline, "A"), Size(actual, "A"));
        Assert.Equal(Size(baseline, "B"), Size(actual, "B"));
        PixelScene scene = Scene(document, Options(modern));
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("A", scene.Parts[edge.From].Id);
        Assert.Equal("B", scene.Parts[edge.To].Id);
        Assert.True(edge.Directed);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("%%{init:{'state':{'nodeSpacing':'180','rankSpacing':'240'}}}%%")]
    [InlineData("---\nconfig:\n  state:\n    nodeSpacing: 180\n    rankSpacing: 240\n---")]
    [InlineData("---\nconfig: {state: {nodeSpacing: 180, rankSpacing: 240}}\n---")]
    [InlineData("---\nconfig: {state: {nodeSpacing: 800, rankSpacing: 900}}\n---\n%%{init:{'state':{'nodeSpacing':180,'rankSpacing':240}}}%%\n%%{init:{'state':{'nodeSpacing':null,'rankSpacing':null}}}%%")]
    public void SettingsFormsAndNullPrecedence_KeepEffectiveValuesAndOriginalSource(string preamble) {
        using var context = new MermaidParserContext();
        string source = preamble + "\n" + Body("TB", "A --> B\nA --> C");
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Graph(document, Options(true));
        Assert.Equal(180, Gap(graph, "B", "C", true), 3);
        Assert.Equal(240, Gap(graph, "A", "B", false), 3);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    public static TheoryData<string, string> InvalidValues() {
        var data = new TheoryData<string, string>();
        foreach (string key in new[] { "nodeSpacing", "rankSpacing" }) {
            foreach (string value in new[] { "-1", "false", "'bad'", "[20]", "{'bad':1}", "'NaN'", "'Infinity'", "10001" })
                data.Add(key, value);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(InvalidValues))]
    public void InvalidSpacing_WarnsAtItsValueAndPreservesHostGeometry(string key, string value) {
        using var context = new MermaidParserContext();
        string body = Body("TB", "A --> B\nA --> C");
        string baseline = Svg(Scene(context.ParseReused(body), Options(true)));
        MermaidDocument document = context.ParseReused(Init("'" + key + "':" + value, body));
        Assert.Equal(baseline, Svg(Scene(document, Options(true))));
        _ = Scene(document, Options(true));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(value, document.Text(diagnostic.Span).ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ZeroSpacing_IsAnExplicitCompactLayoutRatherThanTheDefault(bool modern) {
        using var context = new MermaidParserContext();
        string body = Body("TB", "A --> B\nA --> C");
        MermaidDocument document = context.ParseReused(Init("'nodeSpacing':0,'rankSpacing':0", body));
        PixelGraph graph = Graph(document, Options(modern));
        Assert.Equal(0, Gap(graph, "B", "C", true), 3);
        // A rank gap with tracks grows to hold them (Mermaid 13's stepped routing): the fan's one track and its margins.
        Assert.Equal(OrthogonalRoutes.TrackRoom(1), Gap(graph, "A", "B", false), 3);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ScopedSpacing_KeepsNestedMembersAndTransitionsInsideTheirComposite(bool modern) {
        const string body = "stateDiagram-v2\nstate Outer {\nA --> B\nA --> C\n}\nOuter --> Finished";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'nodeSpacing':180,'rankSpacing':240", body));
        PixelGraph graph = Graph(document, Options(modern));
        Assert.Equal(180, Gap(graph, "B", "C", true), 3);
        Assert.Equal(240, Gap(graph, "A", "B", false), 3);
        PixelScene scene = Scene(document, Options(modern));
        (Vector2 Min, Vector2 Max) outer = scene.PartBounds(Index(scene, "Outer"));
        foreach (string id in new[] { "A", "B", "C" }) {
            (Vector2 Min, Vector2 Max) inner = scene.PartBounds(Index(scene, id));
            Assert.True(inner.Min.X >= outer.Min.X && inner.Min.Y >= outer.Min.Y && inner.Max.X <= outer.Max.X && inner.Max.Y <= outer.Max.Y);
        }
        Assert.Equal(3, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(scene.GetSize(), (raster.Width, raster.Height));
        foreach (string id in new[] { "Outer", "A", "B", "C", "Finished" })
            Assert.Contains(XDocument.Parse(Svg(scene)).Descendants(), element => element.Name.LocalName == "text" && element.Value == id);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void CachedSourceValues_DoNotCaptureHostSpacingAndContextReuseDropsThem() {
        using var context = new MermaidParserContext();
        string body = Body("TB", "A --> B\nA --> C");
        MermaidDocument document = context.ParseReused(Init("'rankSpacing':240", body));
        PixelGraph first = Graph(document, Options(true));
        PixelGraph second = Graph(document, Options(true) with { NodeSpacing = 90, RankSpacing = 120 });
        Assert.Equal(30, Gap(first, "B", "C", true), 3);
        Assert.Equal(90, Gap(second, "B", "C", true), 3);
        Assert.Equal(240, Gap(second, "A", "B", false), 3);
        PixelGraph plain = Graph(context.ParseReused(body), Options(true));
        Assert.Equal(60, Gap(plain, "A", "B", false), 3);
    }

    [Fact]
    public void DirectGeometryReads_KeepSpacingWhenSourcePalettesAreDisabled() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'nodeSpacing':180,'rankSpacing':240", Body("TB", "A --> B\nA --> C")));
        (float? WrappingWidth, float? MinNodeWidth, float? NodeSpacing, float? RankSpacing, ThemeReader.CurveSetting Curve) geometry = StateConfiguration.StateGeometry(document);
        Assert.Equal(180, geometry.NodeSpacing);
        Assert.Equal(240, geometry.RankSpacing);
        PixelGraph graph = Graph(document, Options(true) with { Theme = DiagramTheme.Default });
        Assert.Equal(180, Gap(graph, "B", "C", true), 3);
        Assert.Equal(240, Gap(graph, "A", "B", false), 3);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void SpacingLengthBounds_AcceptTheFiniteUpperBoundary() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'nodeSpacing':10000,'rankSpacing':'10000'", Body("TB", "A --> B")));
        (float? WrappingWidth, float? MinNodeWidth, float? NodeSpacing, float? RankSpacing, ThemeReader.CurveSetting Curve) geometry = StateConfiguration.StateGeometry(document);
        Assert.Equal(10000, geometry.NodeSpacing);
        Assert.Equal(10000, geometry.RankSpacing);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void WarmedSpacingReads_ReuseTypedPooledSettingsWithoutAllocations() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'nodeSpacing':180,'rankSpacing':240", Body("TB", "A --> B")));
        PixelLayoutOptions options = Options(true);
        _ = Scene(document, options);
        float? read = null;
        void Read() {
            (float? WrappingWidth, float? MinNodeWidth, float? NodeSpacing, float? RankSpacing, ThemeReader.CurveSetting Curve) geometry = StateConfiguration.StateGeometry(document);
            read = geometry.NodeSpacing + geometry.RankSpacing;
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.Equal(420, read);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void OtherFamilySpacing_LeavesStateGeometryAndCellsUnchanged() {
        using var context = new MermaidParserContext();
        string body = Body("TB", "A --> B\nA --> C");
        string baseline = Svg(Scene(context.ParseReused(body), Options(true)));
        MermaidDocument document = context.ParseReused("%%{init:{'flowchart':{'nodeSpacing':180,'rankSpacing':240}}}%%\n" + body);
        Assert.Equal(baseline, Svg(Scene(document, Options(true))));
        string cells = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(body, new TextLayoutOptions { Width = 160 })).ToText();
        Assert.Equal(cells, Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(Init("'nodeSpacing':180,'rankSpacing':240", body), new TextLayoutOptions { Width = 160 })).ToText());
    }

    private static bool AcrossX(string direction) => direction is "TB" or "BT";
    private static string Body(string direction, string body) => "stateDiagram-v2\ndirection " + direction + "\n" + body;
    private static string Init(string settings, string body) => "%%{init:{'state':{" + settings + "}}}%%\n" + body;
    private static PixelLayoutOptions Options(bool modern) => new() { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, NodeSpacing = 30, RankSpacing = 60 };
    private static PixelGraph Graph(MermaidDocument document, PixelLayoutOptions options) => Assert.IsType<PixelGraph>(StateLayout.Arrange(document, options));
    private static PixelScene Scene(MermaidDocument document, PixelLayoutOptions options) => Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
    private static string Svg(PixelScene scene) => SvgEncoder.EncodeToString(scene, new RasterOptions());
    private static int Index(PixelScene scene, string id) => scene.Parts.ToList().FindIndex(part => part.Id == id);
    private static LayeredGraph.Item Item(PixelGraph graph, string id) => graph.Graph.Items[graph.Boxes.ToList().FindIndex(box => box.Id == id)];
    private static (float Width, float Height) Size(PixelGraph graph, string id) {
        LayeredGraph.Item item = Item(graph, id);
        return (item.Width, item.Height);
    }
    private static float Gap(PixelGraph graph, string first, string second, bool x) {
        LayeredGraph.Item a = Item(graph, first);
        LayeredGraph.Item b = Item(graph, second);
        return x ? MathF.Abs(a.X - b.X) - ((a.Width + b.Width) / 2) : MathF.Abs(a.Y - b.Y) - ((a.Height + b.Height) / 2);
    }

    /// <summary>A title is 18 px and not bold, 25 px above the drawing with 8 around it (diagram-state render.ts, D652): 50 px in all in 13.0.0.</summary>
    [Fact]
    public void ATitle_IsMermaidsSizeWeightAndPlace() {
        const string body = "stateDiagram\n[*] --> Idle\nIdle --> Run";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        using var context = new MermaidParserContext();
        Assert.True(((IPixelLayout)context.ParseReused(body).Parser!).Arrange(context.ParseReused(body), options, null, out _, out Vector2 plain));
        MermaidDocument document = context.ParseReused(body);
        Assert.True(((IPixelLayout)document.Parser!).Arrange(document, options, "Mail box", out PixelSceneBuilder? scene, out Vector2 titled));
        GeometryLabel title = Assert.Single(scene.Labels, label => label.Value == "Mail box");
        Assert.Equal((18f, LabelDecoration.None), (title.FontSize, title.Decoration));
        Assert.Equal(new Vector2(plain.X, plain.Y + 50), titled);
    }

    /// <summary>Mermaid 13.0.0's sizes with a page 380 px wide: half the node gap, three quarters of the rank gap, 0.6 of a group's padding.</summary>
    [Theory]
    [InlineData("stateDiagram-v2\nstate A {\na --> b\n--\nc --> d\n--\ne --> f\n}", "644 199", "546 165")]
    [InlineData("stateDiagram-v2\ndirection LR\nA --> B\nB --> C", "524 49", "152 213")]
    [InlineData("erDiagram\nsubgraph g[\"Group\"]\nA\nB\nC\nend\nA ||--o{ D : has", "460 309", "404 274")]
    [InlineData("requirementDiagram\nelement a {\ntype: x\n}\nelement b {\ntype: x\n}\nelement c {\ntype: x\n}\nelement d {\ntype: x\n}", "583 105", "508 105")]
    public void APageTooWide_IsLaidOutTightly(string body, string natural, string narrow) {
        using var context = new MermaidParserContext();
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        Assert.Contains("viewBox=\"0 0 " + natural + "\"", Svg(Scene(context.ParseReused(body), options)));
        Assert.Contains("viewBox=\"0 0 " + narrow + "\"", Svg(Scene(context.ParseReused(body), options with { Width = 380 })));
    }

    /// <summary>Mermaid 13.0.0's sizes: an empty title takes no line, a composite's leaves an empty band, not its id.</summary>
    [Theory]
    [InlineData("state \" \" as A {\nb --> c\n}", "0 0 192 171")]
    [InlineData("state \" \" as A {\nb --> c\n}\nstate A {\nd\n}", "0 0 378 171")]
    [InlineData("state \" \" as A {\nb --> c\n--\nd --> e\n}", "0 0 418 191")]
    [InlineData("state \"``\" as A\nA : second", "0 0 152 57")]
    [InlineData("state \"#nbsp;\" as A\nA : second\nA : third", "0 0 152 89")]
    public void AnEmptyTitle_HasNoHeightAndIsNotTheId(string body, string viewBox) {
        using var context = new MermaidParserContext();
        string svg = Svg(Scene(context.ParseReused("stateDiagram-v2\n" + body), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Contains("viewBox=\"" + viewBox + "\"", svg);
        Assert.DoesNotContain(">A<", svg);
        // The frame has the states' outline, not the dashes of a region.
        Assert.Contains("#6a6fdc", svg);
    }

    /// <summary>13.0.0 leaves blank lines out of a state's texts, however they are written.</summary>
    [Theory]
    [InlineData("state \"One\n\ntwo\" as A\nA --> B\n", "152 147")]
    [InlineData("state \"One\n   \n\n  two  \" as A\nA --> B : x\n", "152 171")]
    [InlineData("state \"One\\n\\ntwo\" as A\nA : d1\nA : d2\n", "152 105")]
    [InlineData("state \"One\n\ntwo\" as A {\nB --> C\n}\n", "192 215")]
    [InlineData("state \"`One\n\ntwo`\" as A\nA --> B\n", "152 147")]
    [InlineData("A --> B : x\\n\\ny\nstate \"a\n\nb\" as A\nA : c<br><br>d\nA : e\n", "152 243")]
    public void BlankLines_AreLeftOut(string body, string viewBox) {
        using var context = new MermaidParserContext();
        Assert.Contains("viewBox=\"0 0 " + viewBox + "\"", Svg(Scene(context.ParseReused("stateDiagram-v2\n" + body), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })));
    }
}
