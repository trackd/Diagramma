using Diagramma.Mermaid;
using System.Globalization;

namespace Diagramma.Tests.Mermaid.Diagrams.Gantt;

/// <summary>
/// The schedule as Mermaid 13 computes it (<c>diagram-gantt/src/schedule/schedule.ts</c>): every expected value here is what
/// Mermaid 13.0.0's own layout gave for the same source, with <c>now</c> on 2026-01-07. A bar is drawn from its start to
/// Mermaid's <c>renderEnd</c>; the axis runs from the earliest start to the latest pushed <c>end</c>, which is also what
/// <c>after</c> and a one-field task start from.
/// </summary>
public sealed class GanttScheduleTests {
    private static readonly DateTime Now = new(2026, 1, 7);

    /// <summary>Each item's drawn start and end, and the axis range, as <c>yyyy-MM-dd HH:mm</c> (the time left out at midnight).</summary>
    private static (string[] Bars, string Axis) Chart(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { Now = Now }));
        ScheduleContent content = Assert.IsType<ScheduleContent>(scene.Chart!.Model.Content);
        return ([.. content.Items.Select(item => Text(item.Start) + ".." + Text(item.End))], Text(content.Minimum!.Value) + ".." + Text(content.Maximum!.Value));
    }

    private static string Text(DateTime time) =>
        time.ToString(time.TimeOfDay == TimeSpan.Zero ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    // ganttDb.spec "should ignore weekends": endTime 02-04, 02-07, 02-20, 02-20, 02-21, 02-18, 02-19.
    [Fact]
    public void Excludes_PushEndsAndDrawBarsToTheRenderEnd() {
        const string source = "gantt\ndateFormat YYYY-MM-DD\nexcludes weekends 2019-02-06,friday\nsection a\ntest1 :id1,2019-02-01,1d\ntest2 :id2,after id1,2d\n"
            + "test3 :id3,after id2,7d\ntest4 :id4,2019-02-01,2019-02-20\ntest5 :id5,after id4,1d\nsection b\ntest6 :id6,2019-02-13,2d\ntest7 :id7,after id6,1d";
        (string[] bars, string axis) = Chart(source);
        Assert.Equal(["2019-02-01..2019-02-02", "2019-02-04..2019-02-06", "2019-02-07..2019-02-20", "2019-02-01..2019-02-20",
            "2019-02-20..2019-02-21", "2019-02-13..2019-02-15", "2019-02-18..2019-02-19"], bars);
        Assert.Equal("2019-02-01..2019-02-21", axis);
        // The terminal schedule keeps Mermaid's endTime: where `after` starts.
        Assert.Equal(["2019-02-04", "2019-02-07", "2019-02-20", "2019-02-20", "2019-02-21", "2019-02-18", "2019-02-19"],
            MermaidDiagram.ArrangeText(source)!.Schedule.ToArray().Select(task => Text(task.End)));
    }

    [Theory]
    // A start on an excluded day stays there, and the start day is never counted: the walk begins the day after.
    [InlineData("excludes weekends\nA :a, 2026-01-10, 1d\nB :b, after a, 1d", "2026-01-10..2026-01-11|2026-01-12..2026-01-13", "2026-01-10..2026-01-13")]
    [InlineData("excludes weekends\nA :a, 2026-01-11, 2d\nB :b, after a, 1d", "2026-01-11..2026-01-13|2026-01-13..2026-01-14", "2026-01-11..2026-01-14")]
    // `weekend friday` makes Friday and Saturday the weekend.
    [InlineData("excludes weekends\nweekend friday\nA :a, 2026-01-07, 3d\nB :b, after a, 1d", "2026-01-07..2026-01-12|2026-01-12..2026-01-13", "2026-01-07..2026-01-13")]
    [InlineData("excludes weekends\nincludes 2026-01-10\nA :a, 2026-01-09, 2d\nB :b, after a, 1d", "2026-01-09..2026-01-11|2026-01-12..2026-01-13", "2026-01-09..2026-01-13")]
    // `until` ends are pushed too.
    [InlineData("excludes weekends\nA :a, 2026-01-08, 1d\nB :b, 2026-01-14, 1d\nC :c, after a, until b", "2026-01-08..2026-01-09|2026-01-14..2026-01-15|2026-01-09..2026-01-16", "2026-01-08..2026-01-16")]
    // An end written as YYYY-MM-DD is not pushed, even under inclusiveEndDates; a duration after it is.
    [InlineData("excludes weekends\nA :a, 2026-01-08, 2026-01-12\nB :b, after a, 1d", "2026-01-08..2026-01-12|2026-01-12..2026-01-13", "2026-01-08..2026-01-13")]
    [InlineData("inclusiveEndDates\nexcludes weekends\nA :a, 2026-01-08, 2026-01-09\nB :b, after a, 1d\nC :c, 2026-01-08, 1d", "2026-01-08..2026-01-10|2026-01-10..2026-01-11|2026-01-08..2026-01-09", "2026-01-08..2026-01-12")]
    // Days round half up, weeks are whole days, months are calendar months (truncated).
    [InlineData("excludes weekends\nA :a, 2026-01-08, 1.5d\nB :b, after a, 0.5w\nC :c, after b, 1.5M", "2026-01-08..2026-01-10|2026-01-12..2026-01-16|2026-01-16..2026-02-28", "2026-01-08..2026-03-02")]
    // An end that is neither a date nor a duration lasts nothing.
    [InlineData("excludes weekends\nA :a, 2026-01-09, soon\nB :b, after a, 1d", "2026-01-09..2026-01-09|2026-01-09..2026-01-10", "2026-01-09..2026-01-12")]
    // A milestone sits at the middle of its pushed span; `after` it starts at that span's end.
    [InlineData("excludes weekends\nA :a, 2026-01-08, 2d\nM :milestone, m, after a, 2d\nB :b, after m, 1d", "2026-01-08..2026-01-10|2026-01-13..2026-01-13|2026-01-14..2026-01-15", "2026-01-08..2026-01-15")]
    public void Excludes_MatchMermaid13(string body, string bars, string axis) {
        (string[] drawn, string range) = Chart("gantt\ndateFormat YYYY-MM-DD\n" + body);
        Assert.Equal(bars.Split('|'), drawn);
        Assert.Equal(axis, range);
    }

    [Fact]
    public void EndDate_WithoutADateFormat_IsReadInTheDefaultFormat() {
        // Deliberate (deliberate-differences.json, Gantt schedule, end date without dateFormat): Mermaid 13 reads an end only in a
        // written format, so every such bar has no length; the end is read as the start is, in YYYY-MM-DD.
        (string[] drawn, _) = Chart("gantt\nA :a, 2024-01-01, 2024-01-05\nB :b, after a, 2024-01-09");
        Assert.Equal(["2024-01-01..2024-01-05", "2024-01-05..2024-01-09"], drawn);
    }

    [Theory]
    // The walk keeps the start's time of day; hours that cross a weekend are not pushed, a day that ends on one is.
    [InlineData("A :a, 2026-01-09 10:00, 1d\nB :b, after a, 5h", "2026-01-09 10:00..2026-01-10 10:00|2026-01-12 10:00..2026-01-12 15:00", "2026-01-09 10:00..2026-01-12 15:00")]
    [InlineData("A :a, 2026-01-09 20:00, 5h\nB :b, after a, 30m\nC :c, after b, 2d", "2026-01-09 20:00..2026-01-10 01:00|2026-01-10 01:00..2026-01-10 01:30|2026-01-10 01:30..2026-01-13 01:30", "2026-01-09 20:00..2026-01-13 01:30")]
    public void Excludes_KeepTheTimeOfDay(string body, string bars, string axis) {
        (string[] drawn, string range) = Chart("gantt\ndateFormat YYYY-MM-DD HH:mm\nexcludes weekends\n" + body);
        Assert.Equal(bars.Split('|'), drawn);
        Assert.Equal(axis, range);
    }

    [Fact]
    public void Excludes_DatesInTheFormatPushAndExclude() {
        (string[] bars, _) = Chart("gantt\ndateFormat DD-MM-YYYY\nexcludes weekends\nA :a, 08-01-2026, 12-01-2026\nB :b, after a, 1d");
        Assert.Equal(["2026-01-08..2026-01-14", "2026-01-14..2026-01-15"], bars);
        (bars, _) = Chart("gantt\ndateFormat DD/MM/YYYY\nexcludes 09/01/2026\nA :a, 08/01/2026, 2d\nB :b, after a, 1d");
        Assert.Equal(["2026-01-08..2026-01-11", "2026-01-11..2026-01-12"], bars);
    }

    [Fact]
    public void Excludes_EveryDayFailsOnlyATaskThatSpansADay() {
        (string[] bars, _) = Chart("gantt\ndateFormat YYYY-MM-DD HH:mm\nexcludes monday, tuesday, wednesday, thursday, friday, weekends\nA: 2020-01-01 10:00, 3h");
        Assert.Equal(["2020-01-01 10:00..2020-01-01 13:00"], bars);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("gantt\nexcludes monday, tuesday, wednesday, thursday, friday, weekends\nA: 2020-01-01, 1d");
        Assert.Null(OrNull.Arrange(document));
        Assert.Contains(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.InvalidValue);
    }
}

public sealed class GanttPartialDateTests {
    // Mermaid's day.js takes the parts a dateFormat leaves out from now: the year; January when only a year is read, else
    // now's month; now's day when neither a year nor a month is read, else the first. Values from Mermaid 13.0.0 with now
    // on 2026-01-07.
    [Theory]
    [InlineData("HH:mm", "A :a, 17:30, 2h\nB :b, 18:00, 19:45", "2026-01-07 17:30..2026-01-07 19:30|2026-01-07 18:00..2026-01-07 19:45")]
    [InlineData("MM-DD", "A :a, 03-04, 2d\nB :b, after a, 03-20", "2026-03-04..2026-03-06|2026-03-06..2026-03-20")]
    [InlineData("DD", "A :a, 03, 2d", "2026-01-03..2026-01-05")]
    [InlineData("YYYY", "A :a, 2024, 2d", "2024-01-01..2024-01-03")]
    [InlineData("YYYY DD", "A :a, 2024 05, 2d", "2024-01-05..2024-01-07")]
    [InlineData("YYYY-MM", "A :a, 2024-05, 2d", "2024-05-01..2024-05-03")]
    public void MissingParts_ComeFromNow(string format, string tasks, string bars) {
        string source = $"gantt\ndateFormat {format}\n{tasks}";
        Assert.Equal(bars.Split('|'), Bars(source, new DateTime(2026, 1, 7)));
        // Another clock moves them; the machine's date never enters.
        string[] later = Bars(source, new DateTime(2031, 8, 20));
        Assert.Equal(format.Contains('Y', StringComparison.Ordinal), later.SequenceEqual(bars.Split('|')));
    }

    [Fact]
    public void MissingParts_ParseDeterministically() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("gantt\ndateFormat HH:mm\nA :a, 17:30, 18:45");
        GanttTask task = default;
        foreach (GanttTask item in document.Descendants<GanttTask>())
            task = item;
        Assert.Equal(new DateTime(2000, 1, 1, 17, 30, 0), task.StartDate);
        Assert.Equal(new DateTime(2000, 1, 1, 18, 45, 0), task.EndDate);
    }

    private static string[] Bars(string source, DateTime now) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { Now = now }));
        ScheduleContent content = Assert.IsType<ScheduleContent>(scene.Chart!.Model.Content);
        return [.. content.Items.Select(item => Text(item.Start) + ".." + Text(item.End))];
    }

    private static string Text(DateTime time) =>
        time.ToString(time.TimeOfDay == TimeSpan.Zero ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}
