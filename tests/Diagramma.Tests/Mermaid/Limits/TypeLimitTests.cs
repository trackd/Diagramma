using System.Diagnostics;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Diagrams;

namespace Diagramma.Tests.Mermaid.Limits;

/// <summary>
/// The pixel budgets per type and engine (deliberate-differences.json, "Size limits"): a type that draws Mermaid 13's limits
/// within two seconds takes them when the host sets none; the others keep the shared defaults; a budget the host sets applies
/// to every type; and a type's own cap applies below both. Clock time is only a hang guard here, never a pass condition.
/// </summary>
public sealed class TypeLimitTests {
    private static readonly TimeSpan HangGuard = TimeSpan.FromSeconds(60);

    private static string Front(string layout, string body) => layout.Length == 0 ? body : $"---\nconfig:\n  layout: {layout}\n---\n{body}";
    private static string Lines(string header, int count, Func<int, string> line) =>
        header + "\n" + string.Concat(Enumerable.Range(0, count).Select(i => line(i) + "\n"));

    private static (PixelScene? Scene, DiagnosticCode[] Errors) Arrange(string source, PixelLayoutOptions options) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var clock = Stopwatch.StartNew();
        PixelScene? scene = OrNull.Arrange(document, options);
        Assert.True(clock.Elapsed < HangGuard, $"arranging took {clock.Elapsed}");
        return (scene, [.. document.Diagnostics.ToArray().Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.Code)]);
    }

    [Fact]
    public void SharedDefaults_AreUnchanged() {
        var options = new LayoutSettings();
        Assert.Equal((2000, 4000, 32), (options.MaxNodes, options.MaxEdges, options.MaxDepth));
        var set = new LayoutSettings { MaxNodes = 2000, MaxEdges = 4000, MaxDepth = 32 };
        Assert.Equal((10_000, 5_000, 100), (options.WithTypeDefaults(10_000, 5_000, 100).MaxNodes, options.WithTypeDefaults(10_000, 5_000, 100).MaxEdges, options.WithTypeDefaults(10_000, 5_000, 100).MaxDepth));
        Assert.Equal((2000, 4000, 32), (set.WithTypeDefaults(10_000, 5_000, 100).MaxNodes, set.WithTypeDefaults(10_000, 5_000, 100).MaxEdges, set.WithTypeDefaults(10_000, 5_000, 100).MaxDepth));
    }

    [Theory]
    [InlineData("flowchart TD", "", 10_000, 5_000)]
    [InlineData("flowchart TD", "tidy-tree", 10_000, 5_000)]
    [InlineData("flowchart TD", "compass", 10_000, 5_000)]
    [InlineData("flowchart TD", "elk", 10_000, 5_000)]
    [InlineData("flowchart TD", "grid", 0, 0)]
    [InlineData("flowchart TD", "swimlane", 0, 0)]
    [InlineData("swimlane LR", "", 0, 0)]
    [InlineData("classDiagram", "", 10_000, 5_000)]
    [InlineData("classDiagram", "dagre", 10_000, 5_000)]
    [InlineData("classDiagram", "grid", 0, 0)]
    [InlineData("classDiagram", "swimlane", 0, 0)]
    [InlineData("stateDiagram-v2", "compass", 10_000, 5_000)]
    [InlineData("stateDiagram-v2", "grid", 0, 0)]
    [InlineData("erDiagram", "", 10_000, 4_000)]
    [InlineData("erDiagram", "tidy-tree", 10_000, 4_000)]
    [InlineData("erDiagram", "grid", 0, 0)]
    [InlineData("erDiagram", "swimlane", 0, 0)]
    [InlineData("requirementDiagram", "", 10_000, 4_000)]
    [InlineData("requirementDiagram", "swimlane", 0, 0)]
    [InlineData("usecase", "swimlane", 10_000, 5_000)]
    [InlineData("usecase", "grid", 0, 0)]
    [InlineData("agentflow", "", 10_000, 4_000)]
    [InlineData("agentflow", "compass", 10_000, 5_000)]
    [InlineData("erDiagram", "compass", 10_000, 5_000)]
    [InlineData("requirementDiagram", "compass", 10_000, 5_000)]
    [InlineData("json", "grid", 10_000, 5_000)]
    [InlineData("mindmap", "cose-bilkent", 10_000, 5_000)]
    [InlineData("mindmap", "grid", 0, 0)]
    [InlineData("architecture-beta", "", 0, 0)]
    [InlineData("architecture-beta", "layered", 10_000, 5_000)]
    [InlineData("architecture-beta", "grid", 0, 0)]
    [InlineData("C4Context", "", 0, 0)]
    [InlineData("block-beta", "", 10_000, 5_000)]
    [InlineData("zenuml", "", 0, 0)]
    [InlineData("sequenceDiagram", "", 10_000, 5_000)]
    [InlineData("gitGraph", "", 10_000, 5_000)]
    [InlineData("kanban", "", 10_000, 5_000)]
    public void TypeDefaults_FollowTheTypeAndEngine(string header, string layout, int nodes, int edges) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Front(layout, header + "\n"));
        LayoutSettings options = MermaidLimits.TypeDefaults(document, LayoutEngines.Choose(document, new LayoutSettings()));
        (int Nodes, int Edges, int Depth) expected = nodes == 0 ? (2000, 4000, 32) : (nodes, edges, 100);
        Assert.Equal(expected, (options.MaxNodes, options.MaxEdges, options.MaxDepth));
        // A budget the host sets is kept whatever the type.
        LayoutSettings set = MermaidLimits.TypeDefaults(document, LayoutEngines.Choose(document, new LayoutSettings { MaxNodes = 50, MaxEdges = 60, MaxDepth = 7 }));
        Assert.Equal((50, 60, 7), (set.MaxNodes, set.MaxEdges, set.MaxDepth));
    }

    [Theory]
    [InlineData((int)GraphEngine.Default, 10_000, 4_000)]
    [InlineData((int)GraphEngine.TidyTree, 10_000, 2_000)]
    [InlineData((int)GraphEngine.Compass, 10_000, 5_000)]
    [InlineData((int)GraphEngine.Grid, 2_000, 2_000)]
    [InlineData((int)GraphEngine.Swimlane, 2_000, 2_000)]
    public void ErAndRequirementCaps_FollowTheEngine(int asked, int nodes, int edges) {
        var engine = (GraphEngine)asked;
        Assert.Equal((nodes, edges), EntityLayout.Caps(true, engine));
        Assert.Equal((nodes, edges), RequirementLayout.Caps(true, engine));
        Assert.Equal((2_000, 2_000), EntityLayout.Caps(false, engine));
        Assert.Equal((2_000, 2_000), RequirementLayout.Caps(false, engine));
        Assert.Equal(engine is GraphEngine.TidyTree or GraphEngine.Swimlane ? 10_000 : 2_000, ArchitectureLayout.Caps(engine));
    }

    [Fact]
    public void FlowchartAtMermaidsNodeLimit_DrawsWithDefaultOptions() {
        Assert.NotNull(Arrange(Lines("flowchart TD", 10_000, i => $"n{i}"), new PixelLayoutOptions()).Scene);
        (PixelScene? scene, DiagnosticCode[]? errors) = Arrange(Lines("flowchart TD", 10_001, i => $"n{i}"), new PixelLayoutOptions());
        Assert.Null(scene);
        Assert.Contains(DiagnosticCode.TooManyNodes, errors);
    }

    [Fact]
    public void HostBudget_AppliesToARaisedType() {
        (PixelScene? scene, DiagnosticCode[]? errors) = Arrange(Lines("flowchart TD", 2_001, i => $"n{i}"), new PixelLayoutOptions { MaxNodes = 2000 });
        Assert.Null(scene);
        Assert.Contains(DiagnosticCode.TooManyNodes, errors);
    }

    [Fact]
    public void TypesThatDoNotFit_KeepTheSharedDefaults() {
        (PixelScene? scene, DiagnosticCode[]? errors) = Arrange(Lines("C4Context", 2_001, i => $"Person(p{i},\"P\")"), new PixelLayoutOptions());
        Assert.Null(scene);
        Assert.Contains(DiagnosticCode.TooManyNodes, errors);
        (scene, errors) = Arrange(Front("grid", Lines("flowchart TD", 2_001, i => $"n{i}")), new PixelLayoutOptions());
        Assert.Null(scene);
        Assert.Contains(DiagnosticCode.TooManyNodes, errors);
    }

    [Fact]
    public void ErAtItsLayeredCap_DrawsWithDefaultOptions_AndOneMoreRelationshipIsRefused() {
        static string Er(int relationships, string layout = "") {
            return Front(layout, Lines("erDiagram", 10_000, i => $"E{i}") + string.Concat(Enumerable.Range(0, relationships).Select(i => $"E{i} ||--o{{ E{((i * 7) + 1) % 10_000} : r\n")));
        }

        Assert.NotNull(Arrange(Er(4_000), new PixelLayoutOptions()).Scene);
        (PixelScene? scene, DiagnosticCode[]? errors) = Arrange(Er(4_001), new PixelLayoutOptions { MaxEdges = 5_000 });
        Assert.Null(scene);
        Assert.Contains(DiagnosticCode.TooManyEdges, errors);
        // Grid keeps 2,000 entities whatever the host asks.
        (scene, errors) = Arrange(Er(0, "grid"), new PixelLayoutOptions { MaxNodes = 10_000 });
        Assert.Null(scene);
        Assert.Contains(DiagnosticCode.TooManyNodes, errors);
    }

    [Fact]
    public void RequirementPastItsOldCap_DrawsUnderLayered_AndNotUnderSwimlane() {
        static string Requirements(string layout) {
            return Front(layout, Lines("requirementDiagram", 2_001, i => $"requirement r{i} {{\n}}"));
        }

        Assert.NotNull(Arrange(Requirements(""), new PixelLayoutOptions()).Scene);
        (PixelScene? scene, DiagnosticCode[]? errors) = Arrange(Requirements("swimlane"), new PixelLayoutOptions { MaxNodes = 10_000 });
        Assert.Null(scene);
        Assert.Contains(DiagnosticCode.TooManyNodes, errors);
    }

    [Fact]
    public void ArchitectureUnderCompass_KeepsItsCap() {
        static string Services(string layout, int count) {
            return Front(layout, Lines("architecture-beta", count, i => $"service s{i}(server)[S]"));
        }

        (PixelScene? scene, DiagnosticCode[]? errors) = Arrange(Services("", 2_001), new PixelLayoutOptions { MaxNodes = 10_000 });
        Assert.Null(scene);
        Assert.Contains(DiagnosticCode.TooManyNodes, errors);
        Assert.NotNull(Arrange(Services("layered", 2_001), new PixelLayoutOptions()).Scene);
    }

    // Whether an item is in a group was asked by a walk over all groups between, for every two: 5,000 took minutes.
    [Theory]
    [InlineData("swimlane-beta TB")]
    [InlineData("---\nconfig:\n  layout: swimlane\n---\nflowchart TB")]
    public void DeepGroupsUnderSwimlane_AreDrawnInTime(string header) {
        string source = Lines(header, 5_000, static i => $"subgraph g{i}") + "a --> b\n" + string.Concat(Enumerable.Repeat("end\n", 5_000));
        (PixelScene? scene, DiagnosticCode[]? errors) = Arrange(source, new PixelLayoutOptions { MaxNodes = 100_000, MaxDepth = 100_000 });
        Assert.NotNull(scene);
        Assert.Empty(errors);
    }

    [Fact]
    public void SwimlaneLayoutPastItsWorkBudget_IsRefusedAsALimit_NotAHang() {
        // A host may raise the edge budget past what lanes can lay out: the work budget stops it, reported as a limit.
        var wide = new PixelLayoutOptions { MaxNodes = 100_000, MaxEdges = 100_000 };
        string lanes = Lines("swimlane LR\nsubgraph A\na0\nend\nsubgraph B\nb0\nend", 40_000, i => $"n{i % 2000}-->n{((i * 7) + 1) % 2000}");
        (PixelScene? scene, DiagnosticCode[]? errors) = Arrange(lanes, wide);
        Assert.Null(scene);
        Assert.Equal([DiagnosticCode.TooManyEdges], errors);
        Assert.True(errors[0].IsLimit());
        // What every link takes at least is known: it stops as soon as that is more than is left, not when all is spent.
        Assert.InRange(LaneWork.Spent, 1, LaneWork.Budget * 3 / 5);
        string classes = Front("swimlane", Lines("classDiagram", 40_000, i => $"C{i % 2000} --> C{((i * 7) + 1) % 2000}"));
        (scene, errors) = Arrange(classes, wide);
        Assert.Null(scene);
        Assert.Equal([DiagnosticCode.TooManyEdges], errors);
        Assert.InRange(LaneWork.Spent, 1, LaneWork.Budget * 3 / 5);
        // The swimlane type's largest generated source and a graph type under the engine at Mermaid's limits still draw.
        Assert.NotNull(Arrange(Lines("swimlane LR\nsubgraph A\na0\nend\nsubgraph B\nb0\nend", 4_000, i => $"n{i % 1000}-->n{((i * 7) + 1) % 1000}"), new PixelLayoutOptions()).Scene);
        Assert.NotNull(Arrange(Front("swimlane", Lines("classDiagram", 4_000, i => $"C{i % 2000} --> C{((i * 7) + 1) % 2000}")), new PixelLayoutOptions()).Scene);
    }
}
