using System.Numerics;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

/// <summary>
/// Architecture under every <c>layout</c> (Mermaid 13's diagram-architecture/src/layout/engine.ts and engine.spec.ts):
/// compass is its own; <c>layered</c>, <c>dagre</c>, <c>tidy-tree</c> and <c>grid</c> place services by their own rules and
/// the lines are drawn again from the sides they name, with one <c>ARCHITECTURE_PLACEMENT_IGNORED</c> warning; swimlane
/// reads the sides itself, draws no lanes, and says so.
/// </summary>
public sealed class ArchitectureEngineTests {
    private const string Source = "architecture-beta\n service a(server)[A]\n service b(server)[B]\n a:R --> L:b\n";

    // Every placement a flow engine leaves out: sides, a `{group}` end and an `align` row.
    private const string All = "architecture-beta\n group g(cloud)[G]\n service a(server)[A] in g\n service b(server)[B] in g\n service c(server)[C]\n a:R --> L:b\n b{group}:R --> L:c\n align row a b\n";

    private static string WithLayout(string layout, string source = Source) => $"---\nconfig:\n  layout: {layout}\n---\n{source}";

    private static string Sides(string name) =>
        $"Layout \"{name}\" does not place services on the sides their edges name (L, R, T, B); the sides only set where lines attach.";

    private static MermaidDocument Arranged(string source, out PixelScene? scene) {
        MermaidDocument document = SceneParser.Parse(source);
        scene = SceneParser.Arrange(document, new PixelLayoutOptions());
        return document;
    }

    private static Diagnostic[] Ignored(MermaidDocument document) =>
        [.. document.Diagnostics.ToArray().Where(d => d.Code == DiagnosticCode.ArchitecturePlacementIgnored)];

    [Theory]
    [InlineData("layered", GraphEngine.Layered)]
    [InlineData("dagre", GraphEngine.Layered)]
    [InlineData("tidy-tree", GraphEngine.TidyTree)]
    [InlineData("grid", GraphEngine.Grid)]
    [InlineData("swimlane", GraphEngine.Swimlane)]
    [InlineData("compass", GraphEngine.Default)]
    internal void Names_ResolveToTheirEngines(string name, GraphEngine engine) =>
        Assert.Equal(engine, LayoutEngines.Resolve(name, LayoutEngines.Kind.Architecture).Engine);

    [Fact]
    public void Default_RaisesNothing() {
        using MermaidDocument document = Arranged(Source, out PixelScene? scene);
        Assert.NotNull(scene);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("layered")]
    [InlineData("dagre")]
    [InlineData("tidy-tree")]
    [InlineData("grid")]
    public void AFlowEngine_WarnsOnceAtTheName(string name) {
        using MermaidDocument document = Arranged(WithLayout(name), out PixelScene? scene);
        Assert.NotNull(scene);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticCode.ArchitecturePlacementIgnored, DiagnosticSeverity.Warning, Sides(name), name),
            (warning.Code, warning.Severity, warning.Message, document.Text(warning.Span).ToString()));
    }

    [Fact]
    public void TheWarning_NamesGroupEndsAndAlignToo_WhenTheDiagramHasThem() {
        using MermaidDocument document = Arranged(WithLayout("layered", All), out _);
        Diagnostic warning = Assert.Single(Ignored(document));
        Assert.Equal($"{Sides("layered")} It also ignores `{{group}}` on an edge end (the line meets the service, not the group border) and `align` rows and columns.", warning.Message);
    }

    [Fact]
    public void TheWarning_NamesAlignAlone_WhenTheDiagramHasNoEdge() {
        using MermaidDocument document = Arranged(WithLayout("dagre", "architecture-beta\n service a(server)[A]\n service b(server)[B]\n align row a b\n"), out _);
        Assert.Equal("Layout \"dagre\" ignores `align` rows and columns.", Assert.Single(Ignored(document)).Message);
    }

    [Fact]
    public void TheWarning_IsNotRaised_WhenTheEngineHasNothingToLeaveOut() {
        using MermaidDocument document = Arranged(WithLayout("layered", "architecture-beta\n service a(server)[A]\n"), out PixelScene? scene);
        Assert.NotNull(scene);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("compass")]
    [InlineData("elk")]
    [InlineData("elk.layered")]
    [InlineData("swimlane")]
    [InlineData("my-engine")]
    public void TheWarning_IsNotRaised_ForAnEngineThatReadsSides_OrANameThatFoundNone(string name) {
        using MermaidDocument document = Arranged(WithLayout(name, All), out PixelScene? scene);
        Assert.NotNull(scene);
        Assert.Empty(Ignored(document));
    }

    [Fact]
    public void Swimlane_SaysItDrawsNoLanes() {
        using MermaidDocument document = Arranged(WithLayout("swimlane"), out PixelScene? scene);
        Assert.NotNull(scene);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticCode.SwimlaneLanesNotDrawn, "Layout \"swimlane\" draws lanes only for flowchart; this architecture diagram's groups are placed side by side as plain groups.", "swimlane"),
            (warning.Code, warning.Message, document.Text(warning.Span).ToString()));
    }

    [Fact]
    public void Compass_ByName_DrawsAsTheDefaultDoes() {
        string source = "architecture-beta\n group api(cloud)[API]\n service db(database)[Database] in api\n service server(server)[Server] in api\n junction j\n db:L -[reads]-> R:server\n server:B -- T:j\n";
        Assert.Equal(Svg(source), Svg(WithLayout("compass", source)));
    }

    private static string Svg(string source) {
        using MermaidDocument document = Arranged(source, out PixelScene? scene);
        return new Diagramma.Imaging.ImageRenderer().RenderSvg(scene!, new Diagramma.Imaging.ImageOptions());
    }

    // The docs' sample with groups, a junction and a label, under each engine.
    private const string Sample = "architecture-beta\n group api(cloud)[API]\n service db(database)[Database] in api\n service disk1(disk)[Storage] in api\n service disk2(disk)[Storage] in api\n service server(server)[Server] in api\n service gateway(internet)[Gateway]\n junction j\n db:L -[reads]- R:server\n disk1:T -- B:server\n disk2:T -- B:db\n server:T -- B:gateway\n gateway:R -- L:j\n";

    [Theory]
    [InlineData("layered")]
    [InlineData("tidy-tree")]
    [InlineData("grid")]
    [InlineData("swimlane")]
    public void EachEngine_DrawsEveryServiceGroupAndLine(string name) {
        using MermaidDocument document = Arranged(WithLayout(name, Sample), out PixelScene? scene);
        Assert.NotNull(scene);
        Assert.False(document.HasErrors);
        foreach (string id in new[] { "db", "disk1", "disk2", "server", "gateway", "j" })
            Assert.True(Box(scene!, id).Max.X > Box(scene!, id).Min.X, id);
        Assert.Equal(5, Lines(scene!).Count);
        // Every service sits inside the group it is in.
        (Vector2 Min, Vector2 Max) api = Box(scene!, "api", ScenePartKind.Group);
        foreach (string id in new[] { "db", "disk1", "disk2", "server" }) {
            (Vector2 min, Vector2 max) = Box(scene!, id);
            Assert.True(min.X >= api.Min.X && min.Y >= api.Min.Y && max.X <= api.Max.X && max.Y <= api.Max.Y, id);
        }
        // The lines stay in the drawing.
        foreach (Vector2[] line in Lines(scene!))
            foreach (Vector2 point in line)
                Assert.True(point.X >= 0 && point.Y >= 0 && float.IsFinite(point.X) && float.IsFinite(point.Y));
    }

    [Theory]
    [InlineData("layered")]
    [InlineData("dagre")]
    [InlineData("tidy-tree")]
    [InlineData("grid")]
    public void AFlowEngine_DrawsEachLineOutOfTheSidesItNames(string name) {
        using MermaidDocument document = Arranged(WithLayout(name, Sample), out PixelScene? scene);
        Assert.NotNull(scene);
        // In the order written: db:L to server:R, disk1:T to server:B, disk2:T to db:B, server:T to gateway:B, gateway:R to j:L.
        (string From, char FromSide, string To, char ToSide)[] edges = [
            ("db", 'L', "server", 'R'), ("disk1", 'T', "server", 'B'), ("disk2", 'T', "db", 'B'), ("server", 'T', "gateway", 'B'), ("gateway", 'R', "j", 'L'),
        ];
        List<Vector2[]> lines = Lines(scene!);
        for (int e = 0; e < edges.Length; e++) {
            Vector2[] line = lines[e];
            AssertOnSide(Box(scene!, edges[e].From), edges[e].FromSide, line[0], line[1]);
            // A junction's area is its point; its line meets its icon's square, as a service's does.
            if (edges[e].To != "j")
                AssertOnSide(Box(scene!, edges[e].To), edges[e].ToSide, line[^1], line[^2]);
            for (int i = 1; i < line.Length; i++)
                Assert.True(MathF.Abs(line[i].X - line[i - 1].X) < 0.01f || MathF.Abs(line[i].Y - line[i - 1].Y) < 0.01f, $"edge {e} leg {i} is not square");
        }
    }

    [Fact]
    public void Layered_RanksDownTheFlow_WhateverTheSidesSay() {
        // layered puts b under a for a:R --> L:b (layout.ts), and the line still leaves a on its right, enters b on its left.
        using MermaidDocument document = Arranged(WithLayout("layered"), out PixelScene? scene);
        (Vector2 Min, Vector2 Max) a = Box(scene!, "a"), b = Box(scene!, "b");
        Assert.True(b.Min.Y >= a.Max.Y);
        Vector2[] line = Assert.Single(Lines(scene!));
        AssertOnSide(a, 'R', line[0], line[1]);
        AssertOnSide(b, 'L', line[^1], line[^2]);
    }

    [Fact]
    public void Layered_SpreadsTheLinesOnOneSide_AndKeepsEachLabelBesideItsLine() {
        // e2e layout-layered-spreads-lines-on-one-side.mmd (D718).
        using MermaidDocument document = Arranged(WithLayout("layered",
            "architecture-beta\n service hub(server)[Hub]\n service a(database)[A]\n service b(database)[B]\n service c(disk)[C]\n service d(internet)[D]\n hub:L -[reads]- R:a\n hub:L -- R:b\n hub:R -[writes]- L:c\n hub:R -- L:d\n"), out PixelScene? scene);
        List<Vector2[]> lines = Lines(scene!);
        Assert.NotEqual(lines[0][0], lines[1][0]);
        Assert.NotEqual(lines[2][0], lines[3][0]);
        Assert.Equal(lines[0][0].X, lines[1][0].X);
        Assert.Equal(lines[2][0].X, lines[3][0].X);
    }

    [Fact]
    public void Swimlane_PutsEachTopmostGroupInALaneOfItsOwn() {
        using MermaidDocument document = Arranged(WithLayout("swimlane",
            "architecture-beta\n group g0(cloud)[G0]\n service a(server)[A] in g0\n service b(server)[B] in g0\n group g1(cloud)[G1]\n service d(server)[D] in g1\n a:R --> L:b\n b:R --> L:d\n"), out PixelScene? scene);
        (Vector2 Min, Vector2 Max) g0 = Box(scene!, "g0", ScenePartKind.Group), g1 = Box(scene!, "g1", ScenePartKind.Group);
        Assert.True(g1.Min.X >= g0.Max.X - 0.5f);
        Assert.Equal(g0.Min.Y, g1.Min.Y, 1);
        // In a lane, a group's nodes stack one a rank.
        Assert.True(Box(scene!, "b").Min.Y >= Box(scene!, "a").Max.Y);
    }

    // A junction is not drawn: a line that stopped at its box would end in nothing. 13.0.0 runs it on along the side written, which lanes do not read.
    [Fact]
    public void Swimlane_LeadsLinesOnToTheMiddleOfAJunction_AndToANarrowIcon() {
        using MermaidDocument document = Arranged(WithLayout("swimlane",
            "architecture-beta\n group g(cloud)[G]\n group h(cloud)[H]\n service a(server)[A] in g\n service b(server)[B] in g\n service c(server)[A service of a long name] in h\n junction j in g\n a:R -- L:j\n j:B -- T:b\n a:R --> L:c\n"), out PixelScene? scene);
        List<Vector2[]> lines = Lines(scene!);
        (Vector2 min, Vector2 max) = Box(scene!, "j");
        Assert.True(Vector2.Distance(lines[0][^1], (min + max) / 2) < 0.1f, $"{lines[0][^1]} in {min} {max}");
        Assert.Equal(lines[0][^1], lines[1][0]);
        // The label makes the service wider than its icon of 80 px, which is what the line meets.
        (min, max) = Box(scene!, "c");
        Assert.True(max.X - min.X > 90);
        Assert.Equal(((min.X + max.X) / 2) - 40, lines[2][^1].X, 0.1f);
    }

    // 13.0.0 lays a level edge out without its label, which then lies on the border between two lanes.
    [Fact]
    public void Swimlane_KeepsALabelOffTheBorderBetweenTwoLanes() {
        using MermaidDocument document = Arranged(WithLayout("swimlane",
            "architecture-beta\n group g(cloud)[G]\n group h(cloud)[H]\n service a(server)[A] in g\n service b(server)[B] in h\n a:R -[reads from]- L:b\n"), out PixelScene? scene);
        (Vector2 Min, Vector2 Max) g = Box(scene!, "g", ScenePartKind.Group), h = Box(scene!, "h", ScenePartKind.Group);
        Assert.Equal(g.Max.X, h.Min.X, 0.1f);
        int link = Enumerable.Range(0, scene!.Parts.Count).Single(i => scene.Parts[i].Kind == ScenePartKind.Edge);
        SceneArea label = default;
        foreach (SceneArea area in scene.PartAreas)
            if (area.Part == link && !area.Line)
                label = area;
        Assert.True(label.Max.X > label.Min.X);
        Assert.True(label.Max.X < g.Max.X - 2 || label.Min.X > g.Max.X + 2, $"{label.Min} {label.Max} at {g.Max.X}");
    }

    [Theory]
    [InlineData("layered")]
    [InlineData("tidy-tree")]
    [InlineData("grid")]
    [InlineData("swimlane")]
    public void NestedGroupsAndJunctions_DrawUnderEachEngine(string name) {
        string source = "architecture-beta\n group api[API]\n group public[Public API] in api\n group private[Private API] in api\n service serv1(server)[Server] in public\n service serv2(server)[Server] in private\n service db(database)[Database] in private\n junction j in api\n serv1:B -- T:serv2\n serv2:L -- R:db\n serv1:L -- R:j\n db:B --> T:j\n";
        using MermaidDocument document = Arranged(WithLayout(name, source), out PixelScene? scene);
        Assert.NotNull(scene);
        Assert.False(document.HasErrors);
        (Vector2 Min, Vector2 Max) api = Box(scene!, "api", ScenePartKind.Group), inner = Box(scene!, "private", ScenePartKind.Group);
        Assert.True(inner.Min.X >= api.Min.X && inner.Max.X <= api.Max.X && inner.Min.Y >= api.Min.Y && inner.Max.Y <= api.Max.Y);
        Assert.Equal(4, Lines(scene!).Count);
    }

    /// <summary>
    /// A group without a title has none in pixels: Mermaid 13's prepare.ts measures a label only for a title, so the group's
    /// band holds its icon alone. Text output still names the group by its id, as Mermaid's cell drawing does.
    /// </summary>
    [Fact]
    public void UntitledGroup_ShowsNoTitleInPixels_AndItsIdInText() {
        const string Untitled = "architecture-beta\n group gone(cloud)\n group gtwo\n group gthree[Titled]\n service a(server)[A] in gone\n service b(server)[B] in gtwo\n service c(server)[C] in gthree\n a:R --> L:b\n";
        string svg = Svg(Untitled);
        Assert.DoesNotContain(">gone<", svg, StringComparison.Ordinal);
        Assert.DoesNotContain(">gtwo<", svg, StringComparison.Ordinal);
        Assert.Contains(">Titled<", svg, StringComparison.Ordinal);
        Assert.True(MermaidDiagram.TryArrangeText(Untitled, out TextScene? text));
        Assert.Contains("gone", text.ToText(), StringComparison.Ordinal);
        Assert.Contains("gtwo", text.ToText(), StringComparison.Ordinal);
    }

    /// <summary>A tree of 1,950 services spread across 50 groups (2,000 items, the cap) draws under tidy-tree, finite.</summary>
    [Fact]
    public void TidyTree_DrawsATreeSpreadAcrossFiftyGroups() {
        var source = new System.Text.StringBuilder("architecture-beta\n");
        for (int g = 0; g < 50; g++)
            source.Append(System.Globalization.CultureInfo.InvariantCulture, $" group g{g}(cloud)[G{g}]\n");
        for (int i = 0; i < 1950; i++)
            source.Append(System.Globalization.CultureInfo.InvariantCulture, $" service s{i}(server)[S{i}] in g{i % 50}\n");
        for (int i = 1; i < 1950; i++)
            source.Append(System.Globalization.CultureInfo.InvariantCulture, $" s{(i - 1) / 3}:B --> T:s{i}\n");
        using MermaidDocument document = Arranged(WithLayout("tidy-tree", source.ToString()), out PixelScene? scene);
        Assert.False(document.HasErrors, string.Join(", ", document.Diagnostics.ToArray().Select(d => d.Code)));
        Assert.NotNull(scene);
        (int width, int height) = scene.GetSize(new Diagramma.Rendering.RasterOptions());
        Assert.True(width > 0 && height > 0 && width < 1_000_000, $"{width} x {height}");
    }

    private static void AssertOnSide((Vector2 Min, Vector2 Max) box, char side, Vector2 end, Vector2 next) {
        const float e = 0.01f;
        switch (side) {
            case 'L':
                Assert.Equal(box.Min.X, end.X, e);
                Assert.True(next.X < end.X);
                break;
            case 'R':
                Assert.Equal(box.Max.X, end.X, e);
                Assert.True(next.X > end.X);
                break;
            case 'T':
                Assert.Equal(box.Min.Y, end.Y, e);
                Assert.True(next.Y < end.Y);
                break;
            default:
                Assert.Equal(box.Max.Y, end.Y, e);
                Assert.True(next.Y > end.Y);
                break;
        }
    }

    // A node's or group's drawn box, from its area.
    private static (Vector2 Min, Vector2 Max) Box(PixelScene scene, string id, ScenePartKind kind = ScenePartKind.Node) {
        for (int i = 0; i < scene.Parts.Count; i++) {
            if (scene.Parts[i].Kind != kind || scene.Parts[i].Id != id)
                continue;
            foreach (SceneArea area in scene.PartAreas) {
                if (area.Part == i && !area.Line)
                    return (area.Min, area.Max);
            }
        }
        throw new Xunit.Sdk.XunitException(string.Concat("No ", kind.ToString(), " ", id));
    }

    // The lines, in the order the edges were written.
    private static List<Vector2[]> Lines(PixelScene scene) {
        var lines = new List<Vector2[]>();
        foreach (SceneArea area in scene.PartAreas) {
            if (area.Line && area.Points is { } points && scene.Parts[area.Part].Kind == ScenePartKind.Edge)
                lines.Add(points);
        }
        return lines;
    }
}
