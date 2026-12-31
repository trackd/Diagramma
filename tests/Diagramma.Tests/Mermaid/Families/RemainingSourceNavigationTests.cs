using System.Numerics;
using Diagramma.Charts;

namespace Diagramma.Tests.Mermaid.Families;

public sealed class RemainingSourceNavigationTests {
    public static TheoryData<bool, string, string, string, string> AuthoredParts() {
        var cases = new TheoryData<bool, string, string, string, string>();
        foreach (bool modern in new[] { false, true }) {
            foreach (string newline in new[] { "\n", "\r\n" }) {
                cases.Add(modern, newline, "cynefin-beta\nclear \"Routine\"", "Routine", "\"Routine\"");
                cases.Add(modern, newline, "journey\nsection Work\nPlan: 5: User\nBuild: 3", "Plan: 5 (User)", "Plan: 5: User");
                cases.Add(modern, newline, "timeline\n2025 : Design\n2026 : Build : Ship", "Design", "Design");
                cases.Add(modern, newline, "railroad-ebnf-beta\nexpr = \"number\";", "number", "\"number\"");
                cases.Add(modern, newline, "venn-beta\nset A[Alpha]: 10\nset B[Beta]: 8\nunion A,B: 3", "Alpha", "set A[Alpha]: 10");
                cases.Add(modern, newline, "pie\n\"Alpha\": 3\n\"Beta\": 7", "Alpha", "\"Alpha\": 3");
                cases.Add(modern, newline, "quadrantChart\nAlpha: [0.2, 0.3]\nBeta: [0.8, 0.7]", "Alpha", "Alpha: [0.2, 0.3]");
                cases.Add(modern, newline, "radar-beta\naxis a[\"Speed\"], b[\"Quality\"], c[\"Cost\"]\ncurve x[\"Current\"]{3,4,5}", "Speed", "3");
                cases.Add(modern, newline, "sankey-beta\nAlpha,Beta,3\nBeta,Gamma,2", "Alpha", "Alpha");
                cases.Add(modern, newline, "xychart-beta\nx-axis [A, B, C]\ny-axis 0 --> 10\nbar [3, 5, 7]", "", "3");
            }
        }
        return cases;
    }

    [Theory]
    [MemberData(nameof(AuthoredParts))]
    public void AuthoredPart_MapsItsVisibleHitToStableSource(bool modern, string newline, string body, string text, string expected) {
        string source = body.Replace("\n", newline, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Arrange(document, modern);
        int index = Assert.Single(Enumerable.Range(0, scene.Parts.Count), i => scene.Parts[i].Text == text
            && scene.Parts[i].SourceSpan is { } span && document.Text(span).ToString() == expected);
        SourceSpan owner = scene.Parts[index].SourceSpan!.Value;
        (Vector2 min, Vector2 max) = scene.PartBounds(index);
        Assert.True(max.X > min.X && max.Y > min.Y);
        // A group can surround later parts. A point part's own center must select it.
        if (scene.Parts[index].Kind != ScenePartKind.Group && !body.StartsWith("pie", StringComparison.Ordinal))
            Assert.True(HasInteriorHit(scene, index, min, max));
        int selected = -1;
        Assert.Equal(0, Allocations.Measure(() => {
            for (int i = 0; i < 100; i++)
                selected = scene.HitTest(min + ((max - min) * (i / 100f)), 0);
        }));
        Assert.InRange(selected, -1, scene.Parts.Count - 1);
        context.ParseReused("pie\n\"Replacement\": 1");
        Assert.Equal(owner, scene.Parts[index].SourceSpan);
        Assert.Equal(expected, source.AsSpan(owner.Start, owner.Length).ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PieDuplicateLabels_KeepFirstDeclarationAndZeroSlicesSelectOnlyTheirLegend(bool modern) {
        const string source = "pie\n\"Alpha\": 3\n\"Alpha\": 9\n\"Zero\": 0\n\"Beta\": 7";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Arrange(document, modern);
        Assert.Equal(new[] { "Alpha", "Zero", "Beta" }, scene.Parts.Select(part => part.Text));
        Assert.Equal("\"Alpha\": 3", document.Text(scene.Parts[0].SourceSpan!.Value).ToString());
        (Vector2 zeroMin, Vector2 zeroMax) = scene.PartBounds(1);
        Assert.True(zeroMax.X > zeroMin.X && zeroMax.Y > zeroMin.Y);
        Assert.Equal(1, scene.HitTest((zeroMin + zeroMax) / 2, 0));
        Assert.True(zeroMin.X > scene.Chart!.Plot.Max.X);
        Assert.Equal("\"Zero\": 0", document.Text(scene.Parts[1].SourceSpan!.Value).ToString());
        // Part bounds also include a disjoint legend. Use a point in the actual plot.
        (Vector2 min, Vector2 max) = scene.Chart.Plot;
        ChartHit? hit = scene.Chart.HitTest(((min + max) / 2) + new Vector2((max.X - min.X) / 4, 0), 0);
        Assert.NotNull(hit);
        Assert.Equal(0, hit.Value.Index);
        Assert.Equal(0, scene.HitTest(hit.Value.Position, 0));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClippedCartesianValues_RetainSourceWithoutInventingGeometry(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("xychart-beta\nx-axis [A, B]\ny-axis 0 --> 10\nbar [3, 5, 7]");
        PixelScene scene = Arrange(document, modern);
        Assert.Equal(4, scene.Parts.Count);
        Assert.Equal(new[] { "3", "5", "7" }, scene.Parts.Skip(1).Select(part => document.Text(part.SourceSpan!.Value).ToString()));
        Assert.Equal(default, scene.PartBounds(3));
        Assert.Equal(new[] { 0, 0, 0 }, scene.Parts.Skip(1).Select(part => part.From));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KeyedRadarValues_FollowAxesInsteadOfSourceOrder(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("radar-beta\naxis a[\"Speed\"], b[\"Quality\"], c[\"Cost\"]\ncurve x[\"Current\"]{c:5,a:3,b:4}");
        PixelScene scene = Arrange(document, modern);
        Assert.Equal(new[] { "Speed", "Quality", "Cost" }, scene.Parts.Skip(4).Select(part => part.Text));
        Assert.Equal(new[] { "a:3", "b:4", "c:5" }, scene.Parts.Skip(4).Select(part => document.Text(part.SourceSpan!.Value).ToString()));
        for (int i = 4; i < 7; i++) {
            (Vector2 min, Vector2 max) = scene.PartBounds(i);
            Assert.Equal(i, scene.HitTest((min + max) / 2, 0));
        }
    }

    [Fact]
    public void DefaultCynefinAndQuadrantRegions_HaveNoInventedSource() {
        using var context = new MermaidParserContext();
        PixelScene cynefin = Arrange(context.ParseReused("cynefin-beta\nclear \"Routine\""), true);
        Assert.All(cynefin.Parts.Where(part => part.Kind == ScenePartKind.Group && part.Id != "clear"), part => Assert.Null(part.SourceSpan));
        Assert.NotNull(Assert.Single(cynefin.Parts, part => part.Id == "clear").SourceSpan);
        MermaidDocument document = context.ParseReused("quadrantChart\nquadrant-1 First\nquadrant-1 Second\nAlpha: [0.2, 0.3]");
        PixelScene quadrant = Arrange(document, true);
        Assert.Equal("quadrant-1 Second", document.Text(quadrant.Parts[0].SourceSpan!.Value).ToString());
        Assert.All(quadrant.Parts.Skip(1).Take(3), part => Assert.Null(part.SourceSpan));
    }

    [Fact]
    public void RepeatedVennDeclaration_UsesTheWinningSourceAndLabel() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("venn-beta\nset A[First]: 10\nset A[Second]: 20");
        PixelScene scene = Arrange(document, true);
        ScenePart part = Assert.Single(scene.Parts);
        Assert.Equal("Second", part.Text);
        Assert.Equal("set A[Second]: 20", document.Text(part.SourceSpan!.Value).ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RepeatedTimelineCaptions_KeepDistinctEventSourcesInBothDirections(bool modern) {
        foreach (string direction in new[] { "", "direction TB\n" }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused("timeline\n" + direction + "section Work\n2025 : Repeat\n2026 : Repeat");
            PixelScene scene = Arrange(document, modern);
            int[] events = Enumerable.Range(0, scene.Parts.Count).Where(i => scene.Parts[i].Text == "Repeat").ToArray();
            Assert.Equal(2, events.Length);
            Assert.NotEqual(scene.Parts[events[0]].SourceSpan, scene.Parts[events[1]].SourceSpan);
            foreach (int i in events) {
                Assert.Equal("Repeat", document.Text(scene.Parts[i].SourceSpan!.Value).ToString());
                (Vector2 min, Vector2 max) = scene.PartBounds(i);
                Assert.Equal(i, scene.HitTest((min + max) / 2, 0));
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SankeyFlows_MapEndpointsAndKeepZeroFlowsUnselectable(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sankey-beta\nAlpha,Beta,3\nAlpha,Gamma,0");
        PixelScene scene = Arrange(document, modern);
        ScenePart[] links = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(2, links.Length);
        Assert.Equal("Alpha,Beta,3", document.Text(links[0].SourceSpan!.Value).ToString());
        Assert.Equal("Alpha,Gamma,0", document.Text(links[1].SourceSpan!.Value).ToString());
        Assert.Equal("Alpha", scene.Parts[links[0].From].Text);
        Assert.Equal("Beta", scene.Parts[links[0].To].Text);
        Assert.Equal("Gamma", scene.Parts[links[1].To].Text);
        Assert.True(links[0].Directed);
        int zero = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i] == links[1]);
        Assert.Equal(default, scene.PartBounds(zero));
        int visible = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i] == links[0]);
        (Vector2 min, Vector2 max) = scene.PartBounds(visible);
        Vector2 point = (min + max) / 2;
        Assert.Equal(visible, scene.HitTest(point, 0));
        Assert.Equal(0, scene.Chart!.HitTest(point, 0)!.Value.Index);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CartesianLine_MapsSegmentsToSeriesAndVerticesToValues(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("xychart-beta\nx-axis [A, B]\ny-axis 0 --> 10\nline [3, 7]");
        PixelScene scene = Arrange(document, modern);
        Assert.Equal(3, scene.Parts.Count);
        (Vector2 minA, Vector2 maxA) = scene.PartBounds(1);
        (Vector2 minB, Vector2 maxB) = scene.PartBounds(2);
        Vector2 a = (minA + maxA) / 2, b = (minB + maxB) / 2;
        Assert.Equal(1, scene.HitTest(a, 0));
        Assert.Equal(2, scene.HitTest(b, 0));
        Assert.Equal(0, scene.HitTest((a + b) / 2, 0.1f));
        SourceSpan?[] spans = scene.Parts.Select(part => part.SourceSpan).ToArray();
        Assert.True(scene.Chart!.Mark(highlight: (0, 1)));
        Assert.Equal(spans, scene.Parts.Select(part => part.SourceSpan));
        Assert.Equal(2, scene.HitTest(b, 0));
    }

    [Fact]
    public void JourneyMergedBands_KeepCreatingSectionAndDistinctTaskSources() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("journey\nsection Work\nRepeat: 3\nsection Work\nRepeat: 3");
        PixelScene scene = Arrange(document, true);
        ScenePart group = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group);
        Assert.Equal(8, group.SourceSpan!.Value.Start);
        ScenePart[] tasks = scene.Parts.Where(part => part.Kind == ScenePartKind.Node).ToArray();
        Assert.Equal(2, tasks.Length);
        Assert.NotEqual(tasks[0].SourceSpan, tasks[1].SourceSpan);
        Assert.All(tasks, part => Assert.Equal("Repeat: 3", document.Text(part.SourceSpan!.Value).ToString()));
    }

    [Fact]
    public void RailroadGeneratedSeparator_HasNoSourceButWrittenEmptyTerminalDoes() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("railroad-ebnf-beta\nexpr = \"a\" - \"b\", \"\";");
        PixelScene scene = Arrange(document, true);
        Assert.Null(Assert.Single(scene.Parts, part => part.Text == "-").SourceSpan);
        ScenePart empty = Assert.Single(scene.Parts, part => part.Text == "ε");
        Assert.Equal("\"\"", document.Text(empty.SourceSpan!.Value).ToString());
        ScenePart owner = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group);
        Assert.StartsWith("expr =", document.Text(owner.SourceSpan!.Value).ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CynefinOverflowBadge_RetainsTheOmittedAuthoredRange(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("cynefin-beta\nconfusion \"One\" \"Two\" \"Three\" \"Four\" \"Five\"\nclear --> complex");
        PixelScene scene = Arrange(document, modern);
        ScenePart badge = Assert.Single(scene.Parts, part => part.Text.StartsWith("+2 more", StringComparison.Ordinal));
        Assert.Equal("\"Four\" \"Five\"", document.Text(badge.SourceSpan!.Value).ToString());
        ScenePart move = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("clear --> complex", document.Text(move.SourceSpan!.Value).ToString());
    }

    private static PixelScene Arrange(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(
        OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 600,
        }));

    private static bool HasInteriorHit(PixelScene scene, int part, Vector2 min, Vector2 max) {
        for (int y = 1; y < 10; y++) {
            for (int x = 1; x < 10; x++) {
                if (scene.HitTest(min + ((max - min) * new Vector2(x / 10f, y / 10f)), 0) == part)
                    return true;
            }
        }
        return false;
    }
}
