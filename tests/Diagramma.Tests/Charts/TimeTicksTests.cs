using Diagramma.Charts;

namespace Diagramma.Tests.Charts;

/// <summary>
/// Mermaid 13's gantt axis ticks (<c>diagram-gantt/src/dates/axis.ts</c>): every case is one of Mermaid's own
/// <c>dates.spec.ts</c> "axis ticks" expectations, months counted from 1 here.
/// </summary>
public sealed class TimeTicksTests {
    private static DateTime Day(int year, int month, int day, int hour = 0, int minute = 0) => new(year, month, day, hour, minute, 0);

    private static List<DateTime> Auto(DateTime start, DateTime stop, int count = TimeTicks.AutoCount) {
        var ticks = new List<DateTime>();
        TimeTicks.Auto(ticks, start, stop, count);
        return ticks;
    }

    private static List<DateTime> Interval(DateTime start, DateTime stop, int step, TimeTicks.Unit unit, DayOfWeek weekStart = DayOfWeek.Sunday) {
        var ticks = new List<DateTime>();
        Assert.True(TimeTicks.Interval(ticks, start, stop, step, unit, weekStart));
        return ticks;
    }

    [Fact]
    public void Auto_WeeksStartOnSunday() =>
        // gantt.md's first example: Mermaid ticks 01-05, 01-12, ...; a Monday week gave 01-06, 01-13.
        Assert.Equal([.. Enumerable.Range(0, 7).Select(k => Day(2014, 1, 5).AddDays(7 * k))], Auto(Day(2014, 1, 1), Day(2014, 2, 20)));

    [Fact]
    public void Auto_PicksRoundStepsForTheSpan() {
        Assert.Equal([.. Enumerable.Range(9, 10).Select(h => Day(2024, 1, 10, h))], Auto(Day(2024, 1, 10, 9), Day(2024, 1, 10, 18)));
        Assert.Equal([.. Enumerable.Range(0, 13).Select(k => Day(1900 + (10 * k), 1, 1))], Auto(Day(1900, 1, 1), Day(2020, 1, 1)));
        Assert.Equal([.. Enumerable.Range(1, 7).Select(m => Day(2024, m, 1))], Auto(Day(2024, 1, 1), Day(2024, 7, 31), 7));
        var epoch = new DateTime(1970, 1, 1);
        Assert.Equal([.. Enumerable.Range(0, 15).Select(k => epoch.AddSeconds(5 * k))], Auto(epoch, epoch.AddMilliseconds(71000)));
        Assert.Equal([.. Enumerable.Range(0, 16).Select(k => epoch.AddMilliseconds(2 * k))], Auto(epoch, epoch.AddMilliseconds(30)));
        // A one-instant domain has its one tick.
        Assert.Equal([Day(2025, 7, 4, 20, 30)], Auto(Day(2025, 7, 4, 20, 30), Day(2025, 7, 4, 20, 30)));
    }

    [Fact]
    public void Interval_FollowsTheWeekdayWeeksStartOn() {
        DateTime start = Day(2024, 1, 1), stop = Day(2024, 1, 31);
        Assert.Equal([Day(2024, 1, 1), Day(2024, 1, 8), Day(2024, 1, 15), Day(2024, 1, 22), Day(2024, 1, 29)], Interval(start, stop, 1, TimeTicks.Unit.Week, DayOfWeek.Monday));
        Assert.Equal([Day(2024, 1, 7), Day(2024, 1, 14), Day(2024, 1, 21), Day(2024, 1, 28)], Interval(start, stop, 1, TimeTicks.Unit.Week));
        Assert.Equal([Day(2024, 1, 4), Day(2024, 1, 11), Day(2024, 1, 18), Day(2024, 1, 25)], Interval(start, stop, 1, TimeTicks.Unit.Week, DayOfWeek.Thursday));
        Assert.True(Interval(start, stop, 2, TimeTicks.Unit.Week, DayOfWeek.Monday).Count <= 3);
    }

    [Fact]
    public void Interval_CountsStepsWithinTheirCycle() {
        DateTime start = Day(2024, 1, 1);
        // A day step restarts each month, a month step each year, as d3's `every` filters by the field.
        Assert.Equal([Day(2024, 1, 1), Day(2024, 1, 11), Day(2024, 1, 21), Day(2024, 1, 31)], Interval(start, Day(2024, 1, 31), 10, TimeTicks.Unit.Day));
        Assert.Equal([Day(2024, 1, 1), Day(2024, 2, 1), Day(2024, 3, 1), Day(2024, 4, 1)], Interval(start, Day(2024, 4, 2), 1, TimeTicks.Unit.Month));
        Assert.Equal([.. Enumerable.Range(0, 5).Select(k => start.AddHours(6 * k))], Interval(start, Day(2024, 1, 2), 6, TimeTicks.Unit.Hour));
        Assert.Equal([.. Enumerable.Range(1, 4).Select(k => Day(2024, 1, 1, 9).AddMinutes(15 * k))], Interval(Day(2024, 1, 1, 9, 5), Day(2024, 1, 1, 10), 15, TimeTicks.Unit.Minute));
    }

    [Fact]
    public void Add_FallsBackToAutomaticTicksPastTheLimit() {
        var ticks = new List<DateTime>();
        TimeTicks.Add(ticks, Day(2000, 1, 1), Day(2024, 1, 1), 1, TimeTicks.Unit.Second, DayOfWeek.Sunday);
        Assert.Equal([.. Enumerable.Range(0, 13).Select(k => Day(2000 + (2 * k), 1, 1))], ticks);
    }

    [Fact]
    public void Gantt_AxisLabelsAreMermaidsTicks() {
        PixelScene scene = MermaidDiagram.Arrange("gantt\ndateFormat YYYY-MM-DD\nsection S\nA task :a1, 2014-01-01, 30d\nAnother :after a1, 20d", new PixelLayoutOptions { AvailableWidth = 800 });
        string svg = Diagramma.Imaging.SvgEncoder.EncodeToString(scene, new RasterOptions());
        foreach (string day in (ReadOnlySpan<string>)["2014-01-05", "2014-01-12", "2014-01-19", "2014-01-26", "2014-02-02", "2014-02-09", "2014-02-16"])
            Assert.Contains(">" + day + "<", svg, StringComparison.Ordinal);
        Assert.DoesNotContain(">2014-01-06<", svg, StringComparison.Ordinal);
    }
}
