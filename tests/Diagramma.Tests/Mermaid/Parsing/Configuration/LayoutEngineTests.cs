using System.Numerics;
using Diagramma.Imaging;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Mermaid.Parsing.Configuration;

/// <summary>
/// The <c>layout</c> key as Mermaid 13 resolves it (mermaid-base/src/registry.ts <c>layoutName</c> and <c>#find</c>,
/// draw-context.ts <c>warnLayout</c>), with <c>tidy-tree</c> and <c>grid</c> built in.
/// </summary>
public sealed class LayoutEngineTests {
    [Theory]
    [InlineData("layered", LayoutEngines.Kind.Graph, GraphEngine.Default, DiagnosticCode.None, null)]
    [InlineData("dagre", LayoutEngines.Kind.Graph, GraphEngine.Default, DiagnosticCode.None, null)]
    [InlineData("dagre", LayoutEngines.Kind.Mindmap, GraphEngine.Layered, DiagnosticCode.None, null)]
    [InlineData("layered", LayoutEngines.Kind.Architecture, GraphEngine.Layered, DiagnosticCode.None, null)]
    [InlineData("tidy-tree", LayoutEngines.Kind.Graph, GraphEngine.TidyTree, DiagnosticCode.None, null)]
    [InlineData("tidy-tree", LayoutEngines.Kind.Mindmap, GraphEngine.TidyTree, DiagnosticCode.None, null)]
    [InlineData("tree", LayoutEngines.Kind.Mindmap, GraphEngine.Default, DiagnosticCode.None, null)]
    [InlineData("cose-bilkent", LayoutEngines.Kind.Mindmap, GraphEngine.Default, DiagnosticCode.None, null)]
    [InlineData("compass", LayoutEngines.Kind.Graph, GraphEngine.Compass, DiagnosticCode.None, null)]
    [InlineData("compass", LayoutEngines.Kind.Mindmap, GraphEngine.Compass, DiagnosticCode.None, null)]
    [InlineData("compass", LayoutEngines.Kind.Architecture, GraphEngine.Default, DiagnosticCode.None, null)]
    [InlineData("swimlane", LayoutEngines.Kind.Graph, GraphEngine.Swimlane, DiagnosticCode.None, null)]
    [InlineData("swimlane", LayoutEngines.Kind.Mindmap, GraphEngine.Swimlane, DiagnosticCode.None, null)]
    // Architecture's own engine is compass; its swimlane is the swimlane engine (which draws no lanes for it, and says so).
    [InlineData("swimlane", LayoutEngines.Kind.Architecture, GraphEngine.Swimlane, DiagnosticCode.None, null)]
    // `tree` is a lazy first-party engine only mindmap declares (D285).
    [InlineData("tree", LayoutEngines.Kind.Graph, GraphEngine.Default, DiagnosticCode.LayoutUnknown, "Unknown layout \"tree\"; using the built-in layered engine.")]
    [InlineData("cose-bilkent", LayoutEngines.Kind.Graph, GraphEngine.Default, DiagnosticCode.LayoutUnknown, "Unknown layout \"cose-bilkent\"; using the built-in layered engine.")]
    [InlineData("tala", LayoutEngines.Kind.Graph, GraphEngine.Default, DiagnosticCode.LayoutUnknown, "Unknown layout \"tala\"; using the built-in layered engine.")]
    [InlineData("nope", LayoutEngines.Kind.Mindmap, GraphEngine.Default, DiagnosticCode.LayoutUnknown, "Unknown layout \"nope\"; using the built-in tree engine.")]
    [InlineData("tree", LayoutEngines.Kind.Architecture, GraphEngine.Default, DiagnosticCode.LayoutUnknown, "Unknown layout \"tree\"; using the built-in compass engine.")]
    [InlineData("elk", LayoutEngines.Kind.Graph, GraphEngine.Default, DiagnosticCode.ElkNotInstalled, "Layout \"elk\" is not supported; using the built-in layered engine.")]
    [InlineData("elk.stress", LayoutEngines.Kind.Mindmap, GraphEngine.Default, DiagnosticCode.ElkNotInstalled, "Layout \"elk.stress\" is not supported; using the built-in tree engine.")]
    [InlineData("grid", LayoutEngines.Kind.Graph, GraphEngine.Grid, DiagnosticCode.None, null)]
    [InlineData("elkish", LayoutEngines.Kind.Graph, GraphEngine.Default, DiagnosticCode.LayoutUnknown, "Unknown layout \"elkish\"; using the built-in layered engine.")]
    internal void Names_ResolveAsMermaid13Does(string name, LayoutEngines.Kind kind, GraphEngine engine, DiagnosticCode warning, string? message) {
        LayoutEngines.Resolution resolution = LayoutEngines.Resolve(name, kind);
        Assert.Equal((engine, warning, message), (resolution.Engine, resolution.Warning, resolution.Message));
    }

    /// <summary>
    /// The diagram's own config section sets <c>layout</c> too, over the top-level key (core/src/config/resolve.ts
    /// <c>resolveAppearance</c>): front matter and <c>%%{init}%%</c> merge into one layer of diagram text, in which a string
    /// <c>&lt;section&gt;.layout</c> beats <c>layout</c> wherever each was written; a later one of each kind beats an earlier.
    /// A <c>layout:</c> at the front matter's top level, outside <c>config</c>, is no config (core/src/preprocess/frontmatter.ts).
    /// </summary>
    [Theory]
    [InlineData("---\nconfig:\n  class:\n    layout: swimlane\n---\nclassDiagram\n  A --> B\n", GraphEngine.Swimlane)]
    [InlineData("---\nconfig:\n  layout: compass\n  class:\n    layout: swimlane\n---\nclassDiagram\n  A --> B\n", GraphEngine.Swimlane)]
    [InlineData("---\nconfig:\n  class:\n    layout: swimlane\n---\n%%{init: {\"layout\": \"compass\"}}%%\nclassDiagram\n  A --> B\n", GraphEngine.Swimlane)]
    [InlineData("---\nconfig:\n  class:\n    layout: swimlane\n---\n%%{init: {\"class\": {\"layout\": \"tidy-tree\"}}}%%\nclassDiagram\n  A --> B\n", GraphEngine.TidyTree)]
    [InlineData("%%{init: {\"layout\": \"compass\", \"state\": {\"layout\": \"swimlane\"}}}%%\nstateDiagram-v2\n  A --> B\n", GraphEngine.Swimlane)]
    [InlineData("---\nconfig:\n  state:\n    layout: swimlane\n---\nclassDiagram\n  A --> B\n", GraphEngine.Default)]
    [InlineData("---\nconfig:\n  layout: compass\n  class:\n    layout: 5\n---\nclassDiagram\n  A --> B\n", GraphEngine.Compass)]
    [InlineData("---\nlayout: swimlane\n---\nclassDiagram\n  A --> B\n", GraphEngine.Default)]
    [InlineData("---\nconfig:\n  flowchart:\n    layout: tidy-tree\n---\nflowchart TD\n  A --> B\n", GraphEngine.TidyTree)]
    [InlineData("---\nconfig:\n  er:\n    layout: compass\n---\nerDiagram\n  A ||--o{ B : has\n", GraphEngine.Compass)]
    [InlineData("---\nconfig:\n  requirement:\n    layout: swimlane\n---\nrequirementDiagram\n  requirement r {\n    id: 1\n  }\n", GraphEngine.Swimlane)]
    [InlineData("---\nconfig:\n  usecase:\n    layout: compass\n---\nusecase-beta\nactor User\nUser --> (Sign in)\n", GraphEngine.Compass)]
    [InlineData("---\nconfig:\n  mindmap:\n    layout: tidy-tree\n---\nmindmap\n  root\n    A\n", GraphEngine.TidyTree)]
    [InlineData("---\nconfig:\n  architecture:\n    layout: layered\n---\narchitecture-beta\n  service a(server)[A]\n", GraphEngine.Layered)]
    [InlineData("---\nconfig:\n  layout: layered\n  architecture:\n    layout: compass\n---\narchitecture-beta\n  service a(server)[A]\n", GraphEngine.Default)]
    [InlineData("---\nconfig:\n  swimlane:\n    layout: compass\n  flowchart:\n    layout: tidy-tree\n---\nswimlane-beta TD\n  A --> B\n", GraphEngine.Compass)]
    internal void SectionLayout_SetsTheEngine_OverTheTopLevelKey(string source, GraphEngine engine) {
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.Equal(engine, LayoutEngines.Choose(document, new PixelLayoutOptions()).Engine);
    }

    private static MermaidDocument Arranged(string source, out PixelScene? scene) {
        MermaidDocument document = SceneParser.Parse(source);
        scene = SceneParser.Arrange(document, new PixelLayoutOptions());
        return document;
    }

    [Theory]
    [InlineData("flowchart TB\n  A --> B", "elk.layered", DiagnosticCode.ElkNotInstalled)]
    [InlineData("classDiagram\n  A <|-- B", "tala", DiagnosticCode.LayoutUnknown)]
    [InlineData("stateDiagram-v2\n  [*] --> A", "elk", DiagnosticCode.ElkNotInstalled)]
    [InlineData("mindmap\n  root\n    A", "dagre-d3", DiagnosticCode.LayoutUnknown)]
    public void PixelOutput_WarnsOnceAtTheName_AndStillDraws(string body, string name, DiagnosticCode code) {
        string source = $"---\nconfig:\n  layout: {name}\n---\n{body}\n";
        using MermaidDocument document = Arranged(source, out PixelScene? scene);
        Assert.NotNull(scene);
        SceneParser.Arrange(document, new PixelLayoutOptions());
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), d => d.Code == code);
        Assert.Equal((DiagnosticSeverity.Warning, name), (warning.Severity, document.Text(warning.Span).ToString()));
    }

    public static TheoryData<string, string> PeerPairs() {
        var data = new TheoryData<string, string>();
        foreach (string name in (string[])["swimlane", "compass"])
            foreach (string body in Tests.Layout.Pixels.Swimlanes.LaneLayoutTests.GraphTypes)
                data.Add(name, body);
        return data;
    }

    [Theory]
    [MemberData(nameof(PeerPairs))]
    public void PeerLayouts_LayEveryGraphTypeOut_WarningOnlyOfLanesNotDrawn(string name, string body) {
        // PEER_LAYOUTS: `swimlane` and `compass` are open to every graph diagram, so the key changes the drawing. Only a flowchart
        // draws lanes; under swimlane every other type warns SWIMLANE_LANES_NOT_DRAWN once (draw-context.ts chooseLayout).
        using MermaidDocument plain = Arranged(body, out PixelScene? expected);
        using MermaidDocument named = Arranged($"---\nconfig:\n  layout: {name}\n---\n{body}", out PixelScene? actual);
        Assert.NotNull(expected);
        Assert.NotNull(actual);
        var renderer = new Diagramma.Imaging.ImageRenderer();
        Assert.NotEqual(renderer.RenderSvg(expected, new Diagramma.Imaging.ImageOptions()), renderer.RenderSvg(actual, new Diagramma.Imaging.ImageOptions()));
        Diagnostic[] warnings = [.. named.Diagnostics.ToArray().Where(d => d.Severity == DiagnosticSeverity.Warning)];
        if (name != "swimlane" || body.StartsWith("flowchart", StringComparison.Ordinal)) {
            Assert.Empty(warnings);
            return;
        }
        Diagnostic warning = Assert.Single(warnings);
        Assert.Equal((DiagnosticCode.SwimlaneLanesNotDrawn, "swimlane"), (warning.Code, named.Text(warning.Span).ToString()));
    }

    /// <summary>c4-beta reads <c>layout</c>, its section's first, only to say that <c>layered</c> draws it (diagram-c4/src/beta/layout.ts).</summary>
    [Theory]
    [InlineData("layout: compass", "compass")]
    [InlineData("layout: nothing", "nothing")]
    [InlineData("layout: layered\n  c4:\n    layout: elk", "elk")]
    [InlineData("layout: layered", null)]
    [InlineData("layout: dagre", null)]
    public void C4Beta_OtherLayout_WarnsThatItIsIgnored(string config, string? name) {
        string source = $"---\nconfig:\n  {config}\n---\nc4-beta\nlegend off\nperson a \"A\"\n";
        using MermaidDocument drawn = Arranged(source, out PixelScene? scene), text = SceneParser.Parse(source);
        Assert.NotNull(scene);
        Assert.True(SceneParser.TryArrange(text, 80, null, null, out _));
        foreach (MermaidDocument document in (MermaidDocument[])[drawn, text]) {
            Diagnostic[] warnings = [.. document.Diagnostics.ToArray().Where(d => d.Severity == DiagnosticSeverity.Warning)];
            if (name is null) {
                Assert.Empty(warnings);
                continue;
            }
            Diagnostic warning = Assert.Single(warnings);
            Assert.Equal((DiagnosticCode.C4BetaLayoutIgnored, $"c4-beta is laid out with \"layered\"; layout \"{name}\" is ignored.", name),
                (warning.Code, warning.Message, document.Text(warning.Span).ToString()));
        }
    }

    [Fact]
    public void LegacyC4_OtherLayout_WarnsNothing() {
        using MermaidDocument document = Arranged("---\nconfig:\n  layout: compass\n---\nC4Context\nPerson(a, \"A\")\n", out _);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.C4BetaLayoutIgnored);
    }

    /// <summary>The warning names the type by its plugin id, as Mermaid 13's message does.</summary>
    [Theory]
    [InlineData("classDiagram\n  A --> B\n", "class")]
    [InlineData("stateDiagram-v2\n  A --> B\n", "state")]
    [InlineData("erDiagram\n  A ||--o{ B : has\n", "er")]
    [InlineData("mindmap\n  root\n    A\n", "mindmap")]
    [InlineData("architecture-beta\n  service a(server)[A]\n", "architecture")]
    public void Swimlane_OnATypeWithoutLanes_SaysItDrawsNone(string body, string id) {
        using MermaidDocument document = Arranged($"---\nconfig:\n  layout: swimlane\n---\n{body}", out _);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.SwimlaneLanesNotDrawn);
        Assert.Equal($"Layout \"swimlane\" draws lanes only for flowchart; this {id} diagram's groups are placed side by side as plain groups.", warning.Message);
    }

    /// <summary>An event model has lanes of its own under swimlane and warns of nothing; any other engine's name leaves its layout as it is.</summary>
    [Theory]
    [InlineData("swimlane", false)]
    [InlineData("layered", true)]
    public void AnEventModel_HasALayoutInLanes(string layout, bool same) {
        const string Body = "eventmodeling\ntf 01 ui CartUI\ntf 02 cmd AddItem\ntf 03 evt ItemAdded\n";
        using MermaidDocument plain = Arranged(Body, out PixelScene? expected);
        using MermaidDocument document = Arranged($"---\nconfig:\n  layout: {layout}\n---\n{Body}", out PixelScene? actual);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.NotNull(expected);
        Assert.NotNull(actual);
        var renderer = new Diagramma.Imaging.ImageRenderer();
        Assert.Equal(same, renderer.RenderSvg(expected, new Diagramma.Imaging.ImageOptions()) == renderer.RenderSvg(actual, new Diagramma.Imaging.ImageOptions()));
    }

    [Theory]
    [InlineData("flowchart TD\n  A --> B\n")]
    [InlineData("swimlane-beta TD\n  A --> B\n")]
    public void Swimlane_OnAFlowchart_WarnsNothing(string body) {
        using MermaidDocument document = Arranged($"---\nconfig:\n  layout: swimlane\n---\n{body}", out _);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.SwimlaneLanesNotDrawn);
    }

    [Theory]
    [InlineData("flowchart TB\n  A --> B", "elk", "Text output lays out with the built-in layered engine; layout \"elk\" is not used.")]
    [InlineData("classDiagram\n  A <|-- B", "grid", "Text output lays out with the built-in layered engine; layout \"grid\" is not used.")]
    [InlineData("stateDiagram-v2\n  [*] --> A", "tidy-tree", "Text output lays out with the built-in layered engine; layout \"tidy-tree\" is not used.")]
    [InlineData("mindmap\n  root\n    A", "layered", "Text output lays out with the built-in tree engine; layout \"layered\" is not used.")]
    [InlineData("architecture-beta\n  service a[A]", "grid", "Text output lays out with the built-in compass engine; layout \"grid\" is not used.")]
    public void TextOutput_LaysOutWithItsOwnEngine_AndSaysSo(string body, string name, string message) {
        using MermaidDocument document = SceneParser.Parse($"---\nconfig:\n  layout: {name}\n---\n{body}\n");
        Assert.True(SceneParser.TryArrange(document, 80, null, null, out TextScene? scene));
        Assert.NotNull(scene);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), d => d.Code is DiagnosticCode.ElkNotInstalled or DiagnosticCode.LayoutUnknown);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.AsciiDropped);
        Assert.Equal((DiagnosticSeverity.Warning, message, name), (warning.Severity, warning.Message, document.Text(warning.Span).ToString()));
    }

    [Theory]
    [InlineData("flowchart TB\n  A --> B", "layered")]
    [InlineData("flowchart TB\n  A --> B", "dagre")]
    [InlineData("mindmap\n  root\n    A", "tree")]
    [InlineData("mindmap\n  root\n    A", "cose-bilkent")]
    [InlineData("architecture-beta\n  service a[A]", "compass")]
    public void TextOutput_OwnEngine_DoesNotWarn(string body, string name) {
        using MermaidDocument document = SceneParser.Parse($"---\nconfig:\n  layout: {name}\n---\n{body}\n");
        Assert.True(SceneParser.TryArrange(document, 80, null, null, out TextScene? scene));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.AsciiDropped);
    }

    [Theory]
    [InlineData("compass", "classDiagram\n  namespace N {\n    class A\n  }\n  A --> B")]
    [InlineData("swimlane", "stateDiagram-v2\n  [*] --> A\n  A --> B")]
    [InlineData("swimlane", "flowchart TB\n  subgraph L\n    A --> B\n  end")]
    [InlineData("compass", "erDiagram\n  A ||--o{ B : has")]
    public void TextOutput_LaysThePeersOutWithItsCellLayout_AndSaysSo(string name, string body) {
        // Mermaid 13's text output places cells with its own layout whatever `layout` names, and warns ASCII_DROPPED that the
        // peer is not used (mermaid-base/src/ascii.ts): the cells match the drawing without the key.
        using MermaidDocument plain = SceneParser.Parse(body + "\n");
        using MermaidDocument named = SceneParser.Parse($"---\nconfig:\n  layout: {name}\n---\n{body}\n");
        Assert.True(SceneParser.TryArrange(plain, 80, null, null, out TextScene? expected));
        Assert.True(SceneParser.TryArrange(named, 80, null, null, out TextScene? actual));
        Assert.Equal(expected!.ToText(), actual!.ToText());
        Diagnostic warning = Assert.Single(named.Diagnostics.ToArray(), d => d.Severity == DiagnosticSeverity.Warning);
        Assert.Equal(DiagnosticCode.AsciiDropped, warning.Code);
        Assert.Equal(name, named.Text(warning.Span).ToString());
    }

    [Fact]
    public void TypesThatAreNoGraph_IgnoreTheName() {
        using MermaidDocument document = Arranged("---\nconfig:\n  layout: nope\n---\npie\n  \"a\": 1\n", out PixelScene? scene);
        Assert.NotNull(scene);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.LayoutUnknown);
    }

    [Theory]
    [InlineData("'sideways'", "Ignored tidyTree.orientation ('sideways'): expected 'auto', 'two-sided', 'TB', 'BT', 'LR', or 'RL'; using 'auto'.")]
    [InlineData("3", "Ignored tidyTree.orientation (3): expected 'auto', 'two-sided', 'TB', 'BT', 'LR', or 'RL'; using 'auto'.")]
    public void TidyTreeOrientation_UnknownValue_WarnsAndUsesAuto(string value, string message) {
        using MermaidDocument document = Arranged($"---\nconfig:\n  layout: tidy-tree\n  tidyTree:\n    orientation: {value}\n---\nflowchart TB\n  A --> B\n", out PixelScene? scene);
        Assert.NotNull(scene);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.TidyTreeConfigIgnored);
        Assert.Equal(message, warning.Message);
    }

    [Theory]
    [InlineData("flowchart TB\n  R --> A\n  R --> B\n  A --> C")]
    [InlineData("flowchart LR\n  R -->|label| A\n  R --> B\n  subgraph G [Group]\n    A --> C\n  end\n  C --> R")]
    [InlineData("classDiagram\n  Animal <|-- Duck\n  Animal <|-- Fish")]
    [InlineData("stateDiagram-v2\n  [*] --> Still\n  Still --> Moving\n  Moving --> Still")]
    [InlineData("erDiagram\n  CUSTOMER ||--o{ ORDER : places\n  ORDER ||--|{ ITEM : contains")]
    [InlineData("mindmap\n  root\n    A\n      A1\n    B\n    C")]
    [InlineData("requirementDiagram\n  requirement r {\n    id: 1\n  }\n  element e {\n    type: x\n  }\n  e - satisfies -> r")]
    [InlineData("json\n{\"a\": {\"b\": 1}, \"c\": [1, 2]}")]
    public void TidyTree_DrawsEveryGraphType(string body) {
        using MermaidDocument document = Arranged($"---\nconfig:\n  layout: tidy-tree\n---\n{body}\n", out PixelScene? scene);
        Assert.NotNull(scene);
        Assert.False(document.HasErrors);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), d => d.Code is DiagnosticCode.LayoutUnknown or DiagnosticCode.TidyTreeConfigIgnored);
    }

    [Theory]
    [InlineData("tidy-tree", "erDiagram\n  subgraph s [Shop]\n    A\n    B\n  end\n  A ||--o{ s : has\n  s ||--o{ B : \"longer label\"\n  A ||--|| B : x", 20)]
    [InlineData("grid", "erDiagram\n  subgraph s [Shop]\n    A\n    B\n  end\n  A ||--o{ s : has\n  s ||--o{ B : \"longer label\"\n  A ||--|| B : x", 20)]
    [InlineData("tidy-tree", "flowchart LR\n  subgraph s [Shop]\n    A --> B\n  end\n  A -->|has| s\n  s -->|longer label| B", 4)]
    [InlineData("grid", "flowchart LR\n  subgraph s [Shop]\n    A --> B\n  end\n  A -->|has| s\n  s -->|longer label| B", 4)]
    public void LinksToTheirOwnGroup_ShowTheirLineOnBothSidesOfTheLabel(string layout, string body, float least) {
        using MermaidDocument document = Arranged($"---\nconfig:\n  layout: {layout}\n---\n{body}\n", out PixelScene? scene);
        Assert.False(document.HasErrors);
        int links = 0;
        for (int i = 0; i < scene!.Parts.Count; i++) {
            ScenePart part = scene.Parts[i];
            if (part.Kind != ScenePartKind.Edge || (scene.Parts[part.From].Kind != ScenePartKind.Group && scene.Parts[part.To].Kind != ScenePartKind.Group))
                continue;
            links++;
            (Vector2 Min, Vector2 Max) label = default, line = (new(float.MaxValue), new(float.MinValue));
            foreach (SceneArea area in scene.PartAreas) {
                if (area.Part != i)
                    continue;
                if (area.Line)
                    line = (Vector2.Min(line.Min, area.Min), Vector2.Max(line.Max, area.Max));
                else
                    label = (area.Min, area.Max);
            }
            Assert.True(label.Max.X > label.Min.X, $"{part.Text} has no label");
            bool level = line.Max.X - line.Min.X > line.Max.Y - line.Min.Y;
            Vector2 before = label.Min - line.Min, after = line.Max - label.Max;
            Assert.True((level ? before.X : before.Y) >= least, $"{part.Text}: {before} before the label");
            Assert.True((level ? after.X : after.Y) >= least, $"{part.Text}: {after} after the label");
            for (int k = 0; k < scene.Parts.Count; k++) {
                (Vector2 min, Vector2 max) = scene.PartBounds(k);
                if (scene.Parts[k].Kind == ScenePartKind.Group)
                    Assert.True(label.Min.X >= min.X && label.Min.Y >= min.Y && label.Max.X <= max.X && label.Max.Y <= max.Y, $"{part.Text} leaves the frame");
                else if (scene.Parts[k].Kind == ScenePartKind.Node)
                    Assert.False(label.Min.X < max.X && min.X < label.Max.X && label.Min.Y < max.Y && min.Y < label.Max.Y, $"{part.Text} covers {scene.Parts[k].Id}");
            }
        }
        Assert.Equal(2, links);
    }

    /// <summary>The frame's room for its own links follows how their labels fill it, not their number, and has an end.</summary>
    [Theory]
    [InlineData("tidy-tree", 5, 410, 200)]
    [InlineData("tidy-tree", 100, 410, 800)]
    [InlineData("tidy-tree", 400, 410, 800)]
    [InlineData("grid", 5, 700, 400)]
    [InlineData("grid", 100, 820, 520)]
    [InlineData("grid", 400, 1150, 850)]
    public void ManyLinksToTheirOwnGroup_KeepThePageSmall(string layout, int links, int width, int height) {
        string lines = string.Concat(Enumerable.Range(0, links).Select(static i => $"a -->|l{i}| g\n"));
        using MermaidDocument document = Arranged($"---\nconfig:\n  layout: {layout}\n---\nflowchart TB\nsubgraph g [Shop]\na\nb\nend\n{lines}", out PixelScene? scene);
        Assert.False(document.HasErrors);
        (int pageWidth, int pageHeight) = scene!.GetSize();
        Assert.InRange(pageWidth, 1, width);
        Assert.InRange(pageHeight, 1, height);
    }

    /// <summary>A crow's foot at the top of the frame keeps off the title there.</summary>
    [Fact]
    public void TidyTree_MarkBelowAGroupsTitle_IsClearOfIt() {
        using MermaidDocument document = Arranged("---\nconfig:\n  layout: tidy-tree\n---\nerDiagram\nsubgraph g [Shop]\nA\nend\nA ||--o{ g : has\n", out PixelScene? scene);
        int group = 0, link = 0;
        for (int i = 0; i < scene!.Parts.Count; i++) {
            group = scene.Parts[i].Kind == ScenePartKind.Group ? i : group;
            link = scene.Parts[i].Kind == ScenePartKind.Edge ? i : link;
        }
        float top = float.MaxValue;
        foreach (SceneArea area in scene.PartAreas) {
            if (area.Part == link && area.Line)
                top = MathF.Min(top, area.Min.Y);
        }
        Assert.InRange(top - scene.PartBounds(group).Min.Y, 24, 32);
    }

    private static readonly DiagnosticCode[] GridCodes = [
        DiagnosticCode.GridInvalidCoordinate, DiagnosticCode.GridCellAlignmentConflict, DiagnosticCode.GridRouteNotFound,
        DiagnosticCode.GridRouteBudgetExhausted, DiagnosticCode.GridRouteThroughLabel, DiagnosticCode.GridPlacementUnknownId,
        DiagnosticCode.GridPlacementExtra, DiagnosticCode.CurveUnknown, DiagnosticCode.LayoutUnknown,
    ];

    [Theory]
    [InlineData("flowchart TB\n  R --> A\n  R --> B\n  A --> C")]
    [InlineData("flowchart LR\n  R -->|label| A\n  R --> B\n  subgraph G [Group]\n    A --> C\n  end\n  C --> R")]
    [InlineData("classDiagram\n  Animal <|-- Duck\n  Animal <|-- Fish")]
    [InlineData("stateDiagram-v2\n  [*] --> Still\n  Still --> Moving\n  Moving --> Still")]
    [InlineData("erDiagram\n  CUSTOMER ||--o{ ORDER : places\n  ORDER ||--|{ ITEM : contains")]
    [InlineData("requirementDiagram\n  requirement r {\n    id: 1\n  }\n  element e {\n    type: x\n  }\n  e - satisfies -> r")]
    [InlineData("json\n{\"a\": {\"b\": 1}, \"c\": [1, 2]}")]
    [InlineData("mindmap\n  root\n    A\n      A1\n    B\n    C")]
    [InlineData("architecture-beta\n  group api(cloud)[API]\n  service db(database)[Database] in api\n  service server(server)[Server] in api\n  db:L -- R:server")]
    public void Grid_DrawsEveryGraphType(string body) {
        using MermaidDocument document = Arranged($"---\nconfig:\n  layout: grid\n---\n{body}\n", out PixelScene? scene);
        Assert.NotNull(scene);
        Assert.False(document.HasErrors);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), d => GridCodes.Contains(d.Code));
    }

    [Fact]
    public void Grid_PlacesInRowsAndColumns() {
        // Two columns: A and B on the first row, C under A.
        using MermaidDocument document = Arranged("---\nconfig:\n  layout: grid\n  grid:\n    columns: 2\n---\nflowchart TB\n  A --> B\n  A --> C\n", out PixelScene? scene);
        Assert.NotNull(scene);
        Assert.False(document.HasErrors);
        var a = Center(scene!, "A");
        var b = Center(scene!, "B");
        var c = Center(scene!, "C");
        Assert.Equal(a.Y, b.Y, 1);
        Assert.True(b.X > a.X);
        Assert.Equal(a.X, c.X, 1);
        Assert.True(c.Y > a.Y);
    }

    [Fact]
    public void Grid_Placements_MoveItemsToTheirCells() {
        using MermaidDocument document = Arranged(
            "---\nconfig:\n  layout: grid\n  grid:\n    placements:\n      A: { row: 1, column: 2 }\n      B: { row: 0, column: 0 }\n---\nflowchart TB\n  A --> B\n", out PixelScene? scene);
        Assert.NotNull(scene);
        Assert.False(document.HasErrors);
        var a = Center(scene!, "A");
        var b = Center(scene!, "B");
        Assert.True(a.Y > b.Y);
        Assert.True(a.X > b.X);
    }

    [Fact]
    public void Grid_PlacementWarnings_UseMermaidsMessages() {
        using MermaidDocument document = Arranged(
            "%%{init: {\"layout\": \"grid\", \"grid\": {\"placements\": {\"Z\": {\"row\": 0}, \"A\": [{\"row\": 0}, {\"row\": 1}]}}}}%%\nflowchart TB\n  A --> B\n", out PixelScene? scene);
        Assert.NotNull(scene);
        Diagnostic unknown = Assert.Single(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.GridPlacementUnknownId);
        Assert.Equal("grid.placements names \"Z\", which is no node or group of this diagram; ignored.", unknown.Message);
        Diagnostic extra = Assert.Single(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.GridPlacementExtra);
        Assert.Equal("grid.placements has 2 entries for \"A\", which occurs 1 time(s); the last 1 are ignored.", extra.Message);
    }

    [Fact]
    public void Grid_InvalidCoordinate_IsAnError() {
        using MermaidDocument document = Arranged(
            "---\nconfig:\n  layout: grid\n  grid:\n    placements:\n      A: { row: 1.5 }\n---\nflowchart TB\n  A --> B\n", out PixelScene? scene);
        Assert.Null(scene);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.GridInvalidCoordinate);
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.Equal("Invalid row for placement \"A\": expected a safe integer; received 1.5 (number).", error.Message);
    }

    [Theory]
    [InlineData("'wiggly'", "Unknown curve \"wiggly\" in grid.curve: edges are drawn with the default curve (curve: rounded)")]
    public void Grid_UnknownCurve_Warns(string value, string message) {
        using MermaidDocument document = Arranged($"---\nconfig:\n  layout: grid\n  grid:\n    curve: {value}\n---\nflowchart TB\n  A --> B\n", out PixelScene? scene);
        Assert.NotNull(scene);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.CurveUnknown);
        Assert.Equal(message, warning.Message);
    }

    [Fact]
    public void Mindmap_Layered_RanksFromTheRootDown() {
        using MermaidDocument document = Arranged("---\nconfig:\n  layout: layered\n---\nmindmap\n  root\n    A\n    B\n", out PixelScene? scene);
        Assert.NotNull(scene);
        Assert.False(document.HasErrors);
        var root = Center(scene!, "root");
        Assert.True(Center(scene!, "A").Y > root.Y);
        Assert.True(Center(scene!, "B").Y > root.Y);
    }

    [Fact]
    public void Grid_FlowchartsOwnPlacements_AreReadOverTheMap() {
        // plugin.spec.ts FLOW, and placements-render.spec.ts: inline values win over grid.placements key by key.
        using MermaidDocument document = Arranged(
            "---\nconfig:\n  layout: grid\n  grid:\n    placements:\n      A: { row: 1, column: 4 }\n---\nflowchart LR\n  A@{ row: 2, column: 1 } --> B@{ row: 1, column: 1 }\n",
            out PixelScene? scene);
        Assert.Empty(document.Diagnostics.ToArray());
        System.Numerics.Vector2 a = Center(scene!, "A"), b = Center(scene!, "B");
        Assert.Equal(a.X, b.X, 0.5f);
        Assert.True(b.Y < a.Y);
    }

    [Theory]
    [InlineData("layered")]
    [InlineData("tidy-tree")]
    public void OwnPlacements_UnderAnotherLayout_AreIgnoredWithoutAWord(string layout) {
        // placements-render.spec.ts 'reads no placement and rejects nothing under another layout'.
        using MermaidDocument document = Arranged(
            $"---\nconfig:\n  layout: {layout}\n  grid:\n    placements:\n      A: {{ row: \"x\" }}\n---\nflowchart TB\n  A@{{ row: 1.5, horizontalAlign: right }} --> B\n",
            out PixelScene? scene);
        Assert.NotNull(scene);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("      service:\n        - { row: 1, column: 1 }\n        - { row: 1, column: 2 }\n")]
    [InlineData("      service:\n        - row: 1\n          column: 1\n        - row: 1\n          column: 2\n")]
    [InlineData("      service:\n      - row: 1\n        column: 1\n      - { row: 1, column: 2 }\n")]
    public void Grid_YamlBlockLists_PlaceEachOccurrence(string placements) {
        using MermaidDocument document = Arranged(
            "---\nconfig:\n  layout: grid\n  grid:\n    placements:\n" + placements + "---\nmindmap\n  root((Services))\n    service[API]\n    service[Worker]\n    service[Auto]\n",
            out PixelScene? scene);
        Assert.Empty(document.Diagnostics.ToArray());
        System.Numerics.Vector2 api = Center(scene!, "API"), worker = Center(scene!, "Worker"), root = Center(scene!, "Services");
        Assert.Equal(api.Y, worker.Y, 0.5f);
        Assert.True(api.X < worker.X);
        Assert.True(root.Y > api.Y);
    }

    [Fact]
    public void Grid_MindmapNodeWithoutAnId_IsNamedByItsText() {
        // The grid-layout docs' mindmap sample: Plan, Build, Test and Deploy have no id of their own.
        using MermaidDocument document = Arranged(
            "---\nconfig:\n  layout: grid\n  grid:\n    placements:\n      root: {row: 2, column: 2}\n      Plan: {row: 1, column: 1}\n      Deploy: {row: 3, column: 3}\n---\nmindmap\n  root((Release))\n    Plan\n    Deploy\n",
            out PixelScene? scene);
        Assert.Empty(document.Diagnostics.ToArray());
        System.Numerics.Vector2 plan = Center(scene!, "Plan"), root = Center(scene!, "Release"), deploy = Center(scene!, "Deploy");
        Assert.True(plan.X < root.X && root.X < deploy.X);
        Assert.True(plan.Y < root.Y && root.Y < deploy.Y);
    }

    [Fact]
    public void Compass_LineAloneOnItsSide_MeetsTheMiddle() {
        // Taking the lines apart moves the end at Node 2 along its side.
        using MermaidDocument document = Arranged(
            "---\nconfig:\n  layout: compass\n---\nflowchart LR\n  n0[Node 0]\n  n1[Node 1]\n  n2[Node 2]\n  n3[Node 3]\n  n4[Node 4]\n  n5[Node 5]\n"
            + "  subgraph g0[Group 0]\n    n1\n    n4\n    n5\n  end\n  subgraph g1[Group 1]\n    n3\n  end\n"
            + "  n0 --> n1\n  n1 --> n2\n  n1 -->|lab 2| n3\n  n1 --> n4\n  n2 --> n5\n  n4 --> n3\n  n2 --> n3\n  n5 --> n4\n",
            out PixelScene? scene);
        System.Numerics.Vector2 box = Center(scene!, "n2");
        int line = 0;
        while (scene!.Parts[line].Kind != ScenePartKind.Edge || scene.Parts[scene.Parts[line].To].Id != "n2")
            line++;
        SceneArea route = Assert.Single(scene.PartAreas.ToArray(), area => area.Line && area.Part == line);
        Assert.Equal(box.Y, route.Points![^1].Y, 0.5f);
    }

    private static System.Numerics.Vector2 Center(PixelScene scene, string id) {
        for (int i = 0; i < scene.Parts.Count; i++) {
            if (scene.Parts[i].Kind != ScenePartKind.Node || scene.Parts[i].Id != id && scene.Parts[i].Text != id)
                continue;
            foreach (SceneArea area in scene.PartAreas) {
                if (area.Part == i && !area.Line)
                    return (area.Min + area.Max) / 2;
            }
        }
        throw new Xunit.Sdk.XunitException(string.Concat("No node ", id));
    }
}
