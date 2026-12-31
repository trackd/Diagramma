using System.Numerics;

namespace Diagramma.Tests.Mermaid.Families;

public sealed class ChartSourceNavigationTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TreemapParts_RetainSourceHierarchyAndSelectTheVisibleLeaf(bool modern) {
        const string source = "---\r\ntitle: Budget\r\n---\r\ntreemap\r\n\"Root\"\r\n  \"Group\"\r\n    \"Alpha\": 6\r\n    \"Beta\": 4\r\n  \"Gamma\": 5";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var spans = new List<SourceSpan>();
        foreach (TreemapItem item in document.Descendants<TreemapItem>())
            spans.Add(item.Node.Span);
        PixelScene scene = Arrange(document, modern);
        Assert.Equal(new[] { "Root", "Group", "Alpha", "Beta", "Gamma" }, scene.Parts.Select(part => part.Text));
        Assert.Equal(spans, scene.Parts.Select(part => part.SourceSpan!.Value));
        Assert.Equal(new[] { -1, 0, 1, 1, 0 }, scene.Parts.Select(part => part.From));
        Assert.Equal(new[] { ScenePartKind.Group, ScenePartKind.Group, ScenePartKind.Node, ScenePartKind.Node, ScenePartKind.Node }, scene.Parts.Select(part => part.Kind));
        foreach (int leaf in new[] { 2, 3, 4 }) {
            (Vector2 min, Vector2 max) = scene.PartBounds(leaf);
            Assert.True(max.X > min.X && max.Y > min.Y);
            Vector2 point = (min + max) / 2;
            Assert.Equal(leaf, scene.HitTest(point, 0));
            Assert.Equal(leaf, scene.Chart!.HitTest(point)!.Value.Index);
        }
        context.ParseReused("treemap\n\"Different\": 9");
        Assert.Equal(spans, scene.Parts.Select(part => part.SourceSpan!.Value));
        Assert.Contains("\"Alpha\": 6", source.AsSpan(scene.Parts[2].SourceSpan!.Value.Start, scene.Parts[2].SourceSpan!.Value.Length).ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GanttParts_MapBarsAndMilestonesToTheirOwningTasks(bool modern) {
        const string source = "gantt\r\ndateFormat YYYY-MM-DD\r\ntodayMarker off\r\nsection Work\r\nPrepare : prep, 2026-01-01, 2d\r\nRelease : milestone, release, after prep, 0d\r\nReview : review, after prep, 3d";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var spans = new List<SourceSpan>();
        foreach (GanttTask task in document.Descendants<GanttTask>())
            spans.Add(task.Node.Span);
        PixelScene scene = Arrange(document, modern);
        Assert.Equal(new[] { "prep", "release", "review" }, scene.Parts.Select(part => part.Id));
        Assert.Equal(new[] { "Prepare", "Release", "Review" }, scene.Parts.Select(part => part.Text));
        Assert.Equal(spans, scene.Parts.Select(part => part.SourceSpan!.Value));
        for (int i = 0; i < scene.Parts.Count; i++) {
            (Vector2 min, Vector2 max) = scene.PartBounds(i);
            Assert.True(max.X > min.X && max.Y > min.Y);
            Vector2 point = (min + max) / 2;
            Assert.Equal(i, scene.HitTest(point, 0));
            Assert.Equal(i, scene.Chart!.HitTest(point)!.Value.Index);
        }
        if (modern) {
            (Vector2 min, Vector2 _) = scene.PartBounds(1);
            Assert.NotEqual(1, scene.HitTest(min + new Vector2(0.1f), 0));
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ZeroSizedTreemapItems_RetainTheirSourceWithoutInventingAHitArea(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("treemap\n\"Root\"\n  \"Zero\": 0\n  \"Visible\": 10");
        PixelScene scene = Arrange(document, modern);
        Assert.Equal(3, scene.Parts.Count);
        Assert.Equal("Zero", scene.Parts[1].Text);
        Assert.Contains("\"Zero\": 0", document.Text(scene.Parts[1].SourceSpan!.Value).ToString(), StringComparison.Ordinal);
        Assert.Equal(default, scene.PartBounds(1));
        (Vector2 min, Vector2 max) = scene.PartBounds(2);
        Assert.Equal(2, scene.HitTest((min + max) / 2, 0));
    }

    [Theory]
    [InlineData(false, 240)]
    [InlineData(false, 1000)]
    [InlineData(true, 240)]
    [InlineData(true, 1000)]
    public void BoundaryMilestones_KeepTheirDrawnDiamondAndHitRegionInsideTheCanvas(bool modern, int width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("gantt\ntodayMarker off\nStart: milestone, start, 2026-01-01, 0d\nWork: work, 2026-01-01, 2d\nEnd: milestone, end, 2026-01-03, 0d");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = width,
        }));
        (int Width, int Height) size = scene.GetSize();
        Assert.Equal(3, scene.Parts.Count);
        foreach (int i in new[] { 0, 2 }) {
            (Vector2 min, Vector2 max) = scene.PartBounds(i);
            Assert.InRange(min.X, 0, size.Width);
            Assert.InRange(max.X, min.X, size.Width);
            Assert.Equal(i, scene.HitTest((min + max) / 2, 0));
            Assert.Equal(i, scene.Chart!.HitTest((min + max) / 2)!.Value.Index);
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompactTasks_OnTheSameRowKeepDistinctSourceHits(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"gantt\":{\"displayMode\":\"compact\"}}}%%\ngantt\ntodayMarker off\nFirst: first, 2026-01-01, 2d\nSecond: second, 2026-01-04, 2d");
        PixelScene scene = Arrange(document, modern);
        Assert.Equal(2, scene.Parts.Count);
        Assert.Equal(scene.PartBounds(0).Min.Y, scene.PartBounds(1).Min.Y);
        for (int i = 0; i < 2; i++) {
            (Vector2 min, Vector2 max) = scene.PartBounds(i);
            Assert.Equal(i, scene.HitTest((min + max) / 2, 0));
            Assert.StartsWith(i == 0 ? "First:" : "Second:", document.Text(scene.Parts[i].SourceSpan!.Value).ToString());
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("\"wrong\"")]
    [InlineData("false")]
    public void InvalidCompactMode_WarnsAtItsValueAndKeepsSeparateTaskRows(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"gantt\":{\"displayMode\":" + value + "}}}%%\ngantt\ntodayMarker off\nFirst: first, 2026-01-01, 2d\nSecond: second, 2026-01-04, 2d");
        for (int retry = 0; retry < 2; retry++) {
            PixelScene scene = Arrange(document, true);
            Assert.NotEqual(scene.PartBounds(0).Min.Y, scene.PartBounds(1).Min.Y);
            Assert.Equal(value, document.Text(Assert.Single(document.Diagnostics.ToArray()).Span).ToString());
        }
    }

    private static PixelScene Arrange(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(
        OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Now = new DateTime(2026, 1, 7),
            Width = 600
        }));
}
