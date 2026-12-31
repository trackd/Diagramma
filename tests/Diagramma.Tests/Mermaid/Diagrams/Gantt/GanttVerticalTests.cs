using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Gantt;

public sealed class GanttVerticalTests {
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void VerticalMarkers_KeepIntervalsAndSpanThePlotWithoutTaskRows(bool modern, bool compact) {
        string source = (compact ? "---\ndisplayMode: compact\n---\n" : "") +
            "gantt\ndateFormat YYYY-MM-DD\nInitial : vert, v1, 2026-01-01, 2d\nTask A : 3d\nTask B : 8d\nFinal : vert, v2, 2026-01-18, 4d";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        var tasks = new List<GanttTask>();
        foreach (GanttTask task in document.Descendants<GanttTask>())
            tasks.Add(task);
        Assert.Equal(4, tasks.Count);
        Assert.Equal(GanttTags.Vertical, tasks[0].Tags);
        Assert.Equal("v1", document.Text(tasks[0].IdSpan).ToString());
        Assert.Equal(new DateTime(2026, 1, 1), tasks[0].StartDate);
        Assert.Equal("2026-01-01", document.Text(tasks[0].StartSpan).ToString());
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 600 };
        Assert.True(GanttLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        PixelScene scene = builder.Build(size.X, size.Y);
        Assert.False(document.HasErrors);
        int marker = Assert.Single(scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Id == "v1").Index;
        int final = Assert.Single(scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Id == "v2").Index;
        (Vector2 Min, Vector2 Max) markerBounds = scene.PartBounds(marker);
        (Vector2 Min, Vector2 Max) finalBounds = scene.PartBounds(final);
        Assert.Equal(markerBounds.Min.Y, finalBounds.Min.Y);
        GeometryLabel label = Assert.Single(builder.Labels, label => label.Value == "Initial");
        Assert.True(label.Y > markerBounds.Min.Y);
        Assert.Equal(tasks[0].Node.Span, scene.Parts[marker].SourceSpan);
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("Initial", svg);
        Assert.Contains("Task A", svg);
        Assert.Contains("Final", svg);
        // The marker occupies a line plus its caption, not an ordinary row-height bar.
        Assert.True(markerBounds.Max.Y - markerBounds.Min.Y > 40);
        Assert.True(markerBounds.Min.X < finalBounds.Min.X);
        for (int i = 0; i < 4; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        long allocated = Allocations.Measure(() => context.ParseReused(source));
        MermaidDocument reused = context.ParseReused(source);
        Assert.False(reused.HasErrors);
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void VerticalMarker_InTextIsAColumnTaggedVertical() {
        // Mermaid 13's text gantt draws a vert marker as one cell beside its label tagged [vertical], then its date (diagram-gantt ascii.ts:28, :160).
        TextScene scene = MermaidDiagram.ArrangeText("gantt\ndateFormat YYYY-MM-DD\nTask A : 2026-01-01, 6d\nRelease : vert, v1, 2026-01-04, 0d")!;
        string[] rows = scene.ToText().Split('\n');
        int row = Array.FindIndex(rows, static row => row.StartsWith("Release [vertical]", StringComparison.Ordinal));
        Assert.True(row > 0);
        Assert.EndsWith("│ 2026-01-04", rows[row], StringComparison.Ordinal);
        Assert.Contains("| 2026-01-04", scene.ToText(CellCharset.Ascii), StringComparison.Ordinal);
    }
}
