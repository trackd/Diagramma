using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Diagrams.Gantt;

public sealed class GanttUnixDateTests {
    [Theory]
    [InlineData("X", "-1.25", "2.5", -1250, 2500)]
    [InlineData("x", "-1250", "2500", -1250, 2500)]
    [InlineData("X", "0", "71", 0, 71000)]
    public void UnixDates_PreserveValuesSpansAndReadableAxis(string format, string from, string to, int startMilliseconds, int endMilliseconds) {
        string source = "gantt\ndateFormat " + format + "\naxisFormat %s\nTask : task, " + from + ", " + to;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        GanttTask task = default;
        int count = 0;
        foreach (GanttTask item in document.Descendants<GanttTask>()) {
            task = item;
            count++;
        }
        Assert.Equal(1, count);
        DateTime epoch = DateTime.SpecifyKind(DateTime.UnixEpoch, DateTimeKind.Unspecified);
        Assert.Equal(epoch.AddMilliseconds(startMilliseconds), task.StartDate);
        Assert.Equal(epoch.AddMilliseconds(endMilliseconds), task.EndDate);
        Assert.Equal(from, document.Text(task.StartSpan).ToString());
        Assert.Equal(to, document.Text(task.EndSpan).ToString());
        foreach (DiagramTheme theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme, Width = 600 }));
            Assert.Contains("Task", SvgEncoder.EncodeToString(scene, new RasterOptions()));
        }
        for (int i = 0; i < 4; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        long allocated = Allocations.Measure(() => context.ParseReused(source));
        MermaidDocument reused = context.ParseReused(source);
        Assert.False(reused.HasErrors);
        Assert.Equal(0, allocated);
    }

    [Theory]
    [InlineData("X", "9999999999999999999999999")]
    [InlineData("X", "-62135596801")]
    [InlineData("x", "253402300800000")]
    [InlineData("X", "NaN")]
    public void InvalidUnixDate_IsAWarningAndTheChartIsNotDrawn(string format, string invalid) {
        // Mermaid 13 reads dates when it schedules, after parsing: its schedule rejects the start, not its parser.
        string source = "gantt\ndateFormat " + format + "\nBad : " + invalid + ", 1s\nGood : 0, 1s";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCode.InvalidDate), (diagnostic.Severity, diagnostic.Code));
        Assert.Equal(invalid, document.Text(diagnostic.Span).ToString());
        var kinds = new List<GanttStartKind>();
        foreach (GanttTask task in document.Descendants<GanttTask>())
            kinds.Add(task.StartKind);
        Assert.Equal([GanttStartKind.Invalid, GanttStartKind.Date], kinds);
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    // Mermaid 13 e2e gantt cases (issue #5496, tick-is-2-seconds, vert-tag): a format of times alone is read on the current
    // date as day.js reads it; a three-digit year is V8's; a start the format reads only loosely ("0" for "ss") is the
    // number it names, where Mermaid's V8 fallback would make it the year 2000.
    [Theory]
    [InlineData("dateFormat ss\naxisFormat %Ss\ntickInterval 2second\nA task : a1, 00, 6s\nAnother : after a1, 6s", 2)]
    [InlineData("dateFormat ss\naxisFormat %Ss\nA task : a1, 00, 6s\nMilestone : vert, 01, 0s", 2)]
    [InlineData("tickInterval 1second\ndateFormat ss\naxisFormat %s\nRTT : rtt, 0, 20", 1)]
    [InlineData("dateFormat YYYY-MM-DD\ntickInterval 1week\naxisFormat %m-%d\nLondon : 2024-12-01, 7d\nLondon : 202-12-01, 7d", 2)]
    public void MermaidReads_TimeOnlyAndOddDates(string body, int tasks) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("gantt\n" + body);
        Assert.False(document.HasErrors);
        var read = new List<GanttTask>();
        foreach (GanttTask item in document.Descendants<GanttTask>())
            read.Add(item);
        Assert.Equal(tasks, read.Count);
        Assert.NotEqual(default, read[0].StartDate);
        if (body.Contains("RTT", StringComparison.Ordinal))
            Assert.Equal(TimeSpan.FromSeconds(20), read[0].EndDate - read[0].StartDate);
        if (body.Contains("202-12-01", StringComparison.Ordinal))
            Assert.Equal(new DateTime(202, 12, 1), read[1].StartDate);
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 800 }));
    }
}
