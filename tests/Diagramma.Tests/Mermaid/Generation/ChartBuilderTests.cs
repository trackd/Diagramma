using System.Globalization;

namespace Diagramma.Tests.Mermaid.Generation;

public sealed class ChartBuilderTests {
    private static readonly DateOnly s_monday = new(2026, 1, 5);

    [Fact]
    public void Gantt_WritesTasksSectionsAndSettings() {
        GanttBuilder plan = MermaidDiagram.Gantt()
            .Title("Release")
            .AxisFormat("%d %b")
            .Exclude(weekends: true, new DateOnly(2026, 1, 6))
            .Section("Build", build => build
                .Task("Write it", s_monday, TimeSpan.FromDays(3), GanttTags.Done)
                .Task("test", "Test: all of it", GanttStart.After("Write it"), TimeSpan.FromHours(36), GanttTags.Active | GanttTags.Critical))
            .Section("Ship", ship => ship.Milestone("Out", GanttStart.After("test", "Write it")))
            .Task("Plan", new DateTime(2026, 1, 2, 9, 30, 0), new DateTime(2026, 1, 2, 17, 0, 0));
        Assert.Equal("""
            ---
            title: "Release"
            ---
            gantt
            dateFormat YYYY-MM-DD HH:mm:ss
            Plan :Plan, 2026-01-02 09:30:00, 2026-01-02 17:00:00
            section Build
              Write it :done, Write_it, 2026-01-05 00:00:00, 3d
              Test#58; all of it :active, crit, test, after Write_it, 36h
            section Ship
              Out :milestone, Out, after test Write_it, 0d
            axisFormat %d %b
            excludes weekends, 2026-01-06

            """, plan.ToMermaid(), ignoreLineEndingDifferences: true);
        List<GanttTask> tasks = GeneratedDiagram.All<GanttTask>(plan);
        Assert.Equal(["Plan", "Write_it", "test", "Out"], tasks.Select(task => task.Id.ToString()));
        Assert.Equal([GanttTags.None, GanttTags.Done, GanttTags.Active | GanttTags.Critical, GanttTags.Milestone], tasks.Select(task => task.Tags));
        Assert.Equal((new DateTime(2026, 1, 2, 9, 30, 0), new DateTime(2026, 1, 2, 17, 0, 0)), (tasks[0].StartDate, tasks[0].EndDate));
        Assert.NotEmpty(plan.Arrange().Parts);
    }

    [Theory]
    [InlineData(0, "0d")]
    [InlineData(1, "1ms")]
    [InlineData(1000, "1s")]
    [InlineData(90_000, "90s")]
    [InlineData(5_400_000, "90m")]
    [InlineData(7_200_000, "2h")]
    [InlineData(172_800_000, "2d")]
    [InlineData(172_800_001, "172800001ms")]
    public void Lengths_AreExact(long milliseconds, string written) {
        GanttBuilder chart = MermaidDiagram.Gantt().Task("a", s_monday, TimeSpan.FromMilliseconds(milliseconds));
        Assert.EndsWith(", " + written + "\n", chart.ToMermaid(), StringComparison.Ordinal);
        Assert.Equal(TimeSpan.FromMilliseconds(milliseconds), Assert.Single(GeneratedDiagram.All<GanttTask>(chart)).Duration);
    }

    [Fact]
    public void GanttTasks_StandInTheSectionOfTheirBuilder() {
        GanttBuilder chart = MermaidDiagram.Gantt();
        chart.Section("One", one => {
            one.Task("a", s_monday, TimeSpan.FromDays(1));
            chart.Task("top", s_monday, TimeSpan.FromDays(1));
            chart.Section("Two", two => two.Task("b", s_monday, TimeSpan.FromDays(1)));
            one.Task("c", s_monday, TimeSpan.FromDays(1));
            Assert.Throws<InvalidOperationException>(() => one.InSection("Three"));
        });
        _ = chart.ToMermaid();
        chart.InSection("Two").Task("One", s_monday, TimeSpan.FromDays(1));
        chart.Task("top2", s_monday, TimeSpan.FromDays(1));
        string[] lines = chart.ToMermaid().Split('\n');
        Assert.Equal(["top", "top2", "section One", "  a", "  c", "section Two", "  b", "  One"], lines[2..^1].Select(line => line.Split(" :")[0]));
        GeneratedDiagram.Parse(chart);
    }

    [Fact]
    public void GanttCollections_AddTasksInSections() {
        (string Name, string Team, DateOnly Start, int Days)[] jobs = [("a", "One", s_monday, 1), ("b", "Two", s_monday, 2), ("c", "One", s_monday, 3)];
        GanttBuilder chart = MermaidDiagram.Gantt().Sections(jobs.GroupBy(job => job.Team), team => team.Key, static (section, team) => section
            .Tasks(team, job => job.Name, job => job.Start, job => TimeSpan.FromDays(job.Days), job => job.Days > 2 ? GanttTags.Critical : GanttTags.None));
        Assert.Equal(["One", "Two"], GeneratedDiagram.All<GanttSection>(chart).Select(section => section.Name.ToString()));
        Assert.Equal(["a", "c", "b"], GeneratedDiagram.All<GanttTask>(chart).Select(task => task.Id.ToString()));
    }

    [Theory]
    [InlineData("section one")]
    [InlineData("Title")]
    [InlineData("excludes")]
    [InlineData("click")]
    [InlineData("gantt")]
    public void GanttTasks_AreNeverReadAsSettings(string name) {
        GanttBuilder chart = MermaidDiagram.Gantt().Section(name, section => section.Task(name, s_monday, TimeSpan.FromDays(1)));
        Assert.Single(GeneratedDiagram.All<GanttTask>(chart));
        Assert.Contains(GeneratedDiagram.WithoutSpace(name), GeneratedDiagram.DrawnText(chart), StringComparison.Ordinal);
    }

    [Fact]
    public void GanttMisuse_IsReportedBeforeChangingAnything() {
        var day = TimeSpan.FromDays(1);
        GanttBuilder chart = MermaidDiagram.Gantt().Task("a", s_monday, day).Exclude(weekends: true);
        string before = chart.ToMermaid();
        Assert.Throws<ArgumentException>(() => chart.Task("a", s_monday, day));
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.Task("b", default, day));
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.Task("b", s_monday, -day));
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.Task("b", s_monday, new DateTime(2026, 1, 4)));
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.Task("b", s_monday, day, (GanttTags)64));
        Assert.Throws<ArgumentException>(() => GanttStart.After());
        Assert.Throws<ArgumentNullException>(() => GanttStart.After("a", null!));
        Assert.Throws<ArgumentException>(() => chart.AxisFormat("%d\nsection x"));
        Assert.Throws<InvalidOperationException>(() => chart.Exclude(weekends: true));
        Assert.Equal(before, chart.ToMermaid());
        Assert.Contains("did you mean 'a'", Assert.Throws<InvalidOperationException>(() => chart.Task("b", GanttStart.After("A"), day).ToMermaid()).Message, StringComparison.Ordinal);
        chart.Clear();
        Assert.Equal("gantt\ndateFormat YYYY-MM-DD HH:mm:ss\nexcludes weekends\n", chart.Exclude(weekends: true).ToMermaid());
    }

    [Fact]
    public void XyChart_WritesAxesAndSeries() {
        XyChartBuilder chart = MermaidDiagram.XyChart().Title("Sales")
            .XAxis("Month", "Jan", "Feb", "Mar")
            .YAxis("Revenue", 0, 12.5)
            .Bar("2026", 5, 7.25, 1e-7)
            .Line("", 4, -6, 1e21);
        Assert.Equal("""
            ---
            title: "Sales"
            ---
            xychart
            x-axis "Month" ["Jan", "Feb", "Mar"]
            y-axis "Revenue" 0 --> 12.5
            bar "2026" [5, 7.25, 0.0000001]
            line [4, -6, 1000000000000000000000]

            """, chart.ToMermaid(), ignoreLineEndingDifferences: true);
        List<CartesianSeries> series = GeneratedDiagram.All<CartesianSeries>(chart);
        Assert.Equal([CartesianSeriesKind.Bar, CartesianSeriesKind.Line], series.Select(item => item.Kind));
        Assert.Equal(3, GeneratedDiagram.All<CartesianCategory>(chart).Count);
        Assert.NotEmpty(chart.Arrange().Parts);
    }

    [Fact]
    public void XyChartAxes_HaveEveryForm() {
        static string Axis(XyChartBuilder chart) {
            return chart.Bar("", 1).ToMermaid().Split('\n')[1];
        }

        Assert.Equal("x-axis \"T\"", Axis(MermaidDiagram.XyChart().XAxis("T")));
        Assert.Equal("x-axis [\"a\"]", Axis(MermaidDiagram.XyChart().XAxis("", "a")));
        Assert.Equal("x-axis 1 --> 5", Axis(MermaidDiagram.XyChart().XAxis("", 1, 5)));
        Assert.Equal("y-axis \"T\"", Axis(MermaidDiagram.XyChart().YAxis("T")));
        Assert.Equal("bar [1]", Axis(MermaidDiagram.XyChart(horizontal: true).XAxis("").YAxis("")));
        Assert.StartsWith("xychart horizontal\n", MermaidDiagram.XyChart(horizontal: true).Bar("", 1).ToMermaid(), StringComparison.Ordinal);
    }

    [Fact]
    public void XyChartCollections_GiveCategoriesAndValues() {
        (string Month, int Orders, decimal Revenue)[] months = [("Jan", 3, 10.5m), ("Feb", 4, 12m)];
        CultureInfo previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try {
            XyChartBuilder chart = MermaidDiagram.XyChart().XAxis("Month", months, month => month.Month).Bar("Orders", months, month => month.Orders).Line("Revenue", months, month => month.Revenue);
            Assert.Equal("xychart\nx-axis \"Month\" [\"Jan\", \"Feb\"]\nbar \"Orders\" [3, 4]\nline \"Revenue\" [10.5, 12]\n", chart.ToMermaid());
            GeneratedDiagram.Parse(chart);
        }
        finally {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void XyChartMisuse_IsReported() {
        XyChartBuilder chart = MermaidDiagram.XyChart().XAxis("x");
        Assert.Contains("no values", Assert.Throws<InvalidOperationException>(chart.ToMermaid).Message, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => chart.ToSvg());
        Assert.Throws<InvalidOperationException>(() => chart.XAxis("again"));
        Assert.Throws<ArgumentException>(() => chart.Bar("none"));
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.Bar("b", double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.YAxis("y", 0, double.PositiveInfinity));
        Assert.Throws<ArgumentNullException>(() => chart.Line(null!, 1));
        Assert.Equal("xychart\nx-axis \"x\"\nline [1]\n", chart.Line("", 1).ToMermaid());
        chart.Clear();
        Assert.Equal("xychart\nx-axis \"again\"\nbar [1]\n", chart.XAxis("again").Bar("", 1).ToMermaid());
    }
}
