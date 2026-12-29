using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Diagramma.Charts;
using Diagramma.Imaging;

namespace Diagramma.Tests.Charts;

/// <summary>Heatmaps, waterfalls, Marimekko and Kagi charts, and content: hierarchies, flows, schedules and quadrants.</summary>
[Collection(SerialImaging.Name)]
public sealed class ShapedChartTests {
    private static ChartModel Model(ChartKind kind, params double[][] series) {
        var model = new ChartModel();
        for (int i = 0; i < series.Length; i++)
            model.Series.Add(new ChartSeries(ChartData.From(series[i]), kind, "s" + i));
        return model;
    }

    private static string Svg(ChartView view) {
        string svg = SvgEncoder.EncodeToString(view.Scene, new RasterOptions());
        Assert.DoesNotContain("NaN", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("Infinity", svg, StringComparison.Ordinal);
        return svg;
    }

    private static List<XElement> Elements(ChartView view, string name) => [.. XDocument.Parse(Svg(view)).Descendants().Where(e => e.Name.LocalName == name)];

    private static List<string> Labels(ChartView view) => [.. Elements(view, "text").Select(static e => e.Value)];

    /// <summary>A point by its parts of the plot, from the left and from the top.</summary>
    private static Vector2 At(ChartView view, double across, double down) {
        (Vector2 min, Vector2 max) = view.Plot;
        return new(float.Lerp(min.X, max.X, (float)across), float.Lerp(min.Y, max.Y, (float)down));
    }

    private static void Refused(ChartModel model) => Assert.NotEmpty(Assert.Throws<ArgumentException>(() => model.Arrange()).Message);

    // ----- waterfall

    [Fact]
    public void AWaterfall_StartsEachBarWhereTheLastEnded() {
        ChartModel model = Model(ChartKind.Waterfall, [50, 30, -40, 0, -60, 10]);
        model.XAxis.Scale = ChartScale.Category;
        ChartView view = model.Arrange();
        Assert.Equal((-20, 80), view.YRange);
        double Down(double y) => (80 - y) / 100;
        foreach ((int bar, double y, bool hit) in new[] { (0, 25.0, true), (0, 60, false), (1, 65, true), (1, 25, false), (2, 60, true), (2, 20, false), (4, 10, true), (4, -10, true), (4, 50, false), (5, -15, true), (5, 5, false) })
            Assert.Equal(hit ? bar : null, view.HitTest(At(view, (bar + 0.5) / 6, Down(y)))?.Index);
        // The value is the change, not the total.
        Assert.Equal(-40, view.HitTest(At(view, 2.5 / 6, Down(60)))!.Value.Y);
    }

    [Fact]
    public void AWaterfallsColors_SayWhichWay() {
        string svg = Svg(Model(ChartKind.Waterfall, [5, -3]).Arrange());
        Assert.Contains("#54a24b", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("#e45756", svg, StringComparison.OrdinalIgnoreCase);
        ChartModel own = Model(ChartKind.Waterfall, [5, -3]);
        own.Series[0].Colors = [0x123456];
        svg = Svg(own.Arrange());
        Assert.Contains("#123456", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("#e45756", svg, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AGapInAWaterfall_ChangesNothing() {
        ChartModel model = Model(ChartKind.Waterfall, [10, double.NaN, 5]);
        model.XAxis.Scale = ChartScale.Category;
        ChartView view = model.Arrange();
        Assert.Null(view.HitTest(At(view, 0.5, 0.5)));
        Assert.Equal(2, view.HitTest(At(view, 2.5 / 3, 1 - (12.5 / view.YRange.Maximum)))!.Value.Index);
    }

    // ----- heatmap

    [Fact]
    public void Heatmap_RowsAreSeries_FromTheTop() {
        ChartModel model = Model(ChartKind.Heatmap, [1, 2, 3], [4, double.NaN, 6]);
        ChartView view = model.Arrange();
        foreach ((double x, double y, int series, int index, double value) in new[] { (0.1, 0.2, 0, 0, 1.0), (0.5, 0.2, 0, 1, 2), (0.9, 0.2, 0, 2, 3), (0.1, 0.8, 1, 0, 4), (0.9, 0.8, 1, 2, 6) }) {
            ChartHit hit = view.HitTest(At(view, x, y))!.Value;
            Assert.Equal((series, index, value), (hit.Series, hit.Index, hit.Y));
        }
        Assert.Null(view.HitTest(At(view, 0.5, 0.8)));
        List<string> labels = Labels(view);
        Assert.True(Y("s0") < Y("s1"));
        Assert.Contains("6", labels);

        double Y(string label) => double.Parse(Elements(view, "text").Single(e => e.Value == label).Attribute("y")!.Value, CultureInfo.InvariantCulture);
    }

    [Fact]
    public void HeatmapColors_GoFromLowestToHighest() {
        ChartModel model = Model(ChartKind.Heatmap, [0, 50, 100]);
        (model.HeatColors, model.ShowLegend) = ([0x000000, 0x646464], false);
        string[] fills = [.. Elements(model.Arrange(), "rect").Select(static e => e.Attribute("fill")!.Value)];
        Assert.Equal(["#000000", "#323232", "#646464"], fills);
        // The Y axis's ends are those of the colors.
        (model.YAxis.Minimum, model.YAxis.Maximum) = (-100, 100);
        Assert.Equal(["#323232", "#4b4b4b", "#646464"], Elements(model.Arrange(), "rect").Select(static e => e.Attribute("fill")!.Value));
        (model.YAxis.Minimum, model.YAxis.Maximum) = (10, 5);
        Refused(model);
    }

    [Fact]
    public void HeatmapValues_AreWrittenWhereTheyFit() {
        ChartModel model = Model(ChartKind.Heatmap, [11, 22]);
        (model.ShowValues, model.ShowLegend) = (true, false);
        Assert.Contains("22", Labels(model.Arrange()));
        Assert.DoesNotContain("22", Labels(model.Arrange(new ChartOptions { Width = 40, Height = 40 })));
    }

    [Fact]
    public void Columns_AreNamedAsTheirAxisWould() {
        double start = TimeSeries.ToSeconds(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
        var model = new ChartModel();
        (model.XAxis.Scale, model.XAxis.TimeZone) = (ChartScale.Time, TimeZoneInfo.Utc);
        model.Series.Add(new ChartSeries(ChartData.From(new[] { start, start + 60 }, new double[] { 1, 2 }), ChartKind.Heatmap, "row"));
        Assert.Equal("12:01:00", model.Arrange().DescribeX(new ChartHit(0, 1, 1, 2, default)));
    }

    // ----- Marimekko

    [Fact]
    public void Marimekko_ColumnsAreAsWideAsTheirTotals() {
        ChartModel model = Model(ChartKind.Marimekko, [30, 5], [30, 35]);
        model.XAxis.Categories = ["wide", "other"];
        ChartView view = model.Arrange();
        // 60 and 40 of 100 wide; 50% and 12.5% high.
        foreach ((double x, double y, int series, int index) in new[] { (0.1, 0.9, 0, 0), (0.59, 0.51, 0, 0), (0.59, 0.49, 1, 0), (0.61, 0.95, 0, 1), (0.61, 0.8, 1, 1), (0.99, 0.01, 1, 1) })
            Assert.Equal((series, index), (view.HitTest(At(view, x, y))!.Value.Series, view.HitTest(At(view, x, y))!.Value.Index));
        Assert.Equal((0, 100), view.YRange);
        ChartHit hit = view.HitTest(At(view, 0.9, 0.95))!.Value;
        Assert.Equal(("other", 5.0), (view.DescribeX(hit), hit.Y));
        Assert.Contains("wide", Labels(view));
    }

    // ----- Kagi

    [Fact]
    public void Kagi_TurnsWhenPricesTurnEnough() {
        ChartModel model = Model(ChartKind.Kagi, [10, 12, 11.5, 14, 11, 9, 9.5, 15]);
        (model.Reversal, model.ShowLegend) = (2, false);
        ChartView view = model.Arrange();
        // Up to 14, down to 9, up to 15: three columns, named after the points that start them.
        Assert.Equal(["0", "4", "7"], Elements(view, "text").Where(e => double.Parse(e.Attribute("y")!.Value, CultureInfo.InvariantCulture) > view.Plot.Max.Y).Select(static e => e.Value));
        ChartHit hit = view.HitTest(At(view, 1 / 6.0, 0.5))!.Value;
        Assert.InRange(hit.Index, 0, 3);
        Assert.Equal(7, view.HitTest(At(view, 5 / 6.0, 0.3))!.Value.Index);
        string svg = Svg(view);
        Assert.Contains("#54a24b", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("#e45756", svg, StringComparison.OrdinalIgnoreCase);
        model.Reversal = 100;
        Assert.DoesNotContain("#e45756", Svg(model.Arrange()), StringComparison.OrdinalIgnoreCase);
        model.Reversal = 0;
        Refused(model);
    }

    // ----- what they share

    public static TheoryData<string> Kinds() => [nameof(ChartKind.Waterfall), nameof(ChartKind.Heatmap), nameof(ChartKind.Marimekko), nameof(ChartKind.Kagi)];

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EveryKind_OfAnything_AtEverySize(string kindCase) {
        var kind = Enum.Parse<ChartKind>(kindCase);
        foreach (double[] values in new double[][] { [], [double.NaN], [5], [0, 0], [1, 2, double.NaN, 4], [1e-300, 1e300], [double.MaxValue] }) {
            foreach ((int width, int height) in new[] { (0, 0), (400, 200), (60, 40), (1, 1) }) {
                ChartModel model = Model(kind, values);
                (model.Title, model.ShowValues) = ("Title", true);
                ChartView view = model.Arrange(new ChartOptions { Width = width, Height = height, Highlight = (0, 0), Crosshair = 1 });
                Svg(view);
                (int w, int h) = view.Scene.GetSize();
                Assert.True((width == 0 || w == width) && (height == 0 || h == height));
            }
        }
    }

    [Fact]
    public void WhatDoesNotFit_IsRefused() {
        Refused(Model(ChartKind.Waterfall, [1], [2]));
        Refused(Model(ChartKind.Waterfall, [double.MaxValue, double.MaxValue]));
        Refused(Model(ChartKind.Kagi, [1], [2]));
        Refused(Model(ChartKind.Marimekko, [-1]));
        foreach (ChartKind kind in new[] { ChartKind.Heatmap, ChartKind.Marimekko, ChartKind.Kagi, ChartKind.Waterfall }) {
            ChartModel mixed = Model(kind, [1]);
            mixed.Series.Add(new ChartSeries(ChartData.From(new double[1]), ChartKind.Line));
            Refused(mixed);
        }
        ChartModel turned = Model(ChartKind.Heatmap, [1]);
        turned.Horizontal = true;
        Refused(turned);
        ChartModel noted = Model(ChartKind.Heatmap, [1]);
        noted.Annotations.Add(new ChartAnnotation(0, 0, "x"));
        Refused(noted);
        var apart = new ChartModel();
        apart.Series.Add(new ChartSeries(ChartData.From(new double[] { 0, 1 }, new double[2]), ChartKind.Heatmap));
        apart.Series.Add(new ChartSeries(ChartData.From(new double[] { 0, 2 }, new double[2]), ChartKind.Heatmap));
        Refused(apart);
    }

    // ----- hierarchies

    private static TreeContent Tree(TreeStyle style) {
        var tree = new TreeContent { Style = style };
        foreach ((string name, int parent, double value) in new[] { ("main", -1, 10.0), ("a", 0, 20), ("b", 0, 30), ("a1", 1, 40), ("b", 0, 5), ("b1", 4, 15) })
            tree.Items.Add(new TreeItem(name, parent, value));
        return tree;
    }

    [Fact]
    public void TreemapContent_PreservesChartOpacityDefaults() {
        var tree = new TreeContent();
        tree.Items.Add(new TreeItem("Root", -1, 0));
        tree.Items.Add(new TreeItem("Leaf", 0, 1));
        var fills = Elements(Content(tree), "rect").Where(element => (string?)element.Attribute("fill") is not (null or "none")).ToArray();
        Assert.Equal("0.1", (string?)fills[0].Attribute("fill-opacity"));
        Assert.Equal("0.5", (string?)fills[1].Attribute("fill-opacity"));
    }

    [Fact]
    public void TreemapContent_InheritsParentColor() {
        var tree = new TreeContent();
        tree.Items.Add(new TreeItem("Root", -1, 0, 0xff0000));
        tree.Items.Add(new TreeItem("Leaf", 0, 1));
        var fills = Elements(Content(tree), "rect").Where(element => (string?)element.Attribute("fill") is not (null or "none")).ToArray();
        Assert.Equal(["#ff0000", "#ff0000"], fills.Select(element => (string?)element.Attribute("fill")));
    }

    private static ChartView Content(ChartContent content, int width = 0, int height = 0) => new ChartModel { Content = content }.Arrange(new ChartOptions { Width = width, Height = height });

    [Theory]
    [InlineData(TreeStyle.Flame)]
    [InlineData(TreeStyle.Icicle)]
    public void Frames_AreAsWideAsTheirTotals(object styleCase) {
        var style = (TreeStyle)styleCase;
        ChartView view = Content(Tree(style), 616, 100);
        float row = new ChartOptions().Font.LineHeight;
        // 120 in all: a is 60 and b, twice, 50; a1 is 40 and b1 15.
        foreach ((double x, int level, int? item, double total) in new (double, int, int?, double)[] { (60, 0, 0, 120), (110, 0, 0, 120), (30, 1, 1, 60), (80, 1, 2, 50), (115, 1, null, 0), (20, 2, 3, 40), (50, 2, null, 0), (70, 2, 5, 15), (90, 2, null, 0) }) {
            float y = style == TreeStyle.Icicle ? 8 + (row * (level + 0.5f)) : 92 - (row * (level + 0.5f));
            ChartHit? hit = view.HitTest(new Vector2(8 + ((float)x * 5), y));
            Assert.Equal(item, hit?.Index);
            if (item is not null)
                Assert.Equal((total, Tree(style).Items[item.Value].Name), (hit!.Value.Y, view.DescribeX(hit.Value)));
        }
    }

    [Fact]
    public void Focus_AndSearch() {
        TreeContent tree = Tree(TreeStyle.Icicle);
        tree.Focus = 1;
        ChartView view = Content(tree, 616, 100);
        Assert.Equal(1, view.HitTest(new Vector2(300, 15))!.Value.Index);
        Assert.Equal(3, view.HitTest(new Vector2(390, 36))!.Value.Index);
        Assert.DoesNotContain("main", Labels(view));
        tree.Focus = 99;
        Refused(new ChartModel { Content = tree });
        (tree.Focus, tree.Search) = (null, "B");
        Assert.Contains("#b279e2", Svg(Content(tree)), StringComparison.OrdinalIgnoreCase);
        tree.Search = "nothing";
        Assert.DoesNotContain("#b279e2", Svg(Content(tree)), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Treemaps_AreHoveredInnermostFirst() {
        ChartView view = Content(Tree(TreeStyle.Treemap), 400, 300);
        var seen = new HashSet<int>();
        for (int y = 2; y < 300; y += 4) {
            for (int x = 2; x < 400; x += 4) {
                if (view.HitTest(new Vector2(x, y)) is { } hit)
                    seen.Add(hit.Index);
            }
        }
        Assert.Equal([0, 1, 2, 3, 4, 5], seen.Order());
        Assert.Null(view.HitTest(new Vector2(1, 1)));
    }

    [Theory]
    [InlineData(TreeStyle.Treemap)]
    [InlineData(TreeStyle.Flame)]
    [InlineData(TreeStyle.Icicle)]
    public void Hierarchies_OfAnything(object styleCase) {
        var style = (TreeStyle)styleCase;
        Svg(Content(new TreeContent { Style = style }));
        var zero = new TreeContent { Style = style };
        zero.Items.Add(new TreeItem("nothing", -1, 0));
        Svg(Content(zero));
        var deep = new TreeContent { Style = style };
        for (int i = 0; i < 200; i++)
            deep.Items.Add(new TreeItem("level " + i, i - 1, 1));
        foreach ((int width, int height) in new[] { (0, 0), (300, 100), (20, 20), (1, 1) })
            Svg(Content(deep, width, height));
        foreach (TreeItem bad in new[] { new TreeItem("x", 0, 1), new TreeItem("x", -2, 1), new TreeItem("x", -1, -1), new TreeItem("x", -1, double.NaN), new TreeItem("x", -1, double.PositiveInfinity) }) {
            var tree = new TreeContent { Style = style };
            tree.Items.Add(bad);
            Refused(new ChartModel { Content = tree });
        }
    }

    // ----- flows

    private static FlowContent Flows() {
        var flows = new FlowContent();
        foreach (string place in new[] { "Coal", "Gas", "Power", "Homes" })
            flows.Places.Add(place);
        flows.Flows.Add(new ChartFlow(0, 2, 40));
        flows.Flows.Add(new ChartFlow(1, 2, 20));
        flows.Flows.Add(new ChartFlow(2, 3, 60));
        return flows;
    }

    [Fact]
    public void FlowsAndPlaces_AreFound() {
        foreach ((int width, int height) in new[] { (0, 0), (500, 300), (160, 80) }) {
            ChartView view = Content(Flows(), width, height);
            (int w, int h) = view.Scene.GetSize();
            var seen = new Dictionary<(int, int), string>();
            for (int y = 0; y < h; y += 2) {
                for (int x = 0; x < w; x += 2) {
                    if (view.HitTest(new Vector2(x, y)) is { } hit)
                        seen[(hit.Series, hit.Index)] = view.DescribeX(hit) + " " + view.DescribeY(hit);
                }
            }
            Assert.Equal(["Coal → Power 40", "Gas → Power 20", "Power → Homes 60", "Coal 40", "Gas 20", "Power 60", "Homes 60"], seen.OrderBy(static s => s.Key).Select(static s => s.Value));
        }
    }

    [Fact]
    public void Flows_ThatCannotBe_AreRefused() {
        Svg(Content(new FlowContent()));
        foreach (ChartFlow flow in new[] { new ChartFlow(3, 0, 1), new ChartFlow(0, 0, 1), new ChartFlow(0, 9, 1), new ChartFlow(0, 1, -1), new ChartFlow(0, 1, double.NaN) }) {
            FlowContent flows = Flows();
            flows.Flows.Add(flow);
            Refused(new ChartModel { Content = flows });
        }
        Assert.DoesNotContain(Labels(Content(Flows(), 120, 60)), static label => label.StartsWith("Coal", StringComparison.Ordinal));
    }

    [Fact]
    public void Flows_WriteNameAndValueOnOneLine_WhereThatFits() {
        Assert.Contains(Labels(Content(Flows(), 500, 300)), static label => label.StartsWith("Coal ", StringComparison.Ordinal));
        Assert.Contains("Coal", Labels(Content(Flows(), 260, 300)));
    }

    [Fact]
    public void ProgrammaticZeroFlows_KeepTheirExistingEmptyPresentation() {
        var content = new FlowContent();
        content.Places.Add("Source");
        content.Places.Add("Target");
        content.Flows.Add(new ChartFlow(0, 1, 0));
        var view = Content(content, 400, 200);
        Assert.DoesNotContain("Source", Labels(view));
        Assert.DoesNotContain("Target", Labels(view));
        Assert.Empty(Elements(view, "polygon"));
        Assert.Null(view.HitTest(new Vector2(200, 100)));
    }

    // ----- schedules

    private static readonly DateTime s_day = new(2026, 11, 2);

    private static ScheduleContent Schedule() {
        var schedule = new ScheduleContent { DateFormat = "MM-dd" };
        schedule.Items.Add(new ScheduleItem("Design", s_day, s_day.AddDays(5)) { Section = "One", Progress = 0.5 });
        schedule.Items.Add(new ScheduleItem("Build", s_day.AddDays(5), s_day.AddDays(15)) { Section = "One", Status = ScheduleTaskStatus.Active });
        schedule.Items.Add(new ScheduleItem("Ship", s_day.AddDays(20), s_day.AddDays(20)) { Section = "Two" });
        return schedule;
    }

    [Fact]
    public void Tasks_AreFound_WithHowLongTheyTake() {
        foreach ((int width, int height) in new[] { (0, 0), (500, 160) }) {
            ChartView view = Content(Schedule(), width, height);
            (int w, int h) = view.Scene.GetSize();
            var seen = new SortedDictionary<int, string>();
            for (int y = 0; y < h; y += 2) {
                for (int x = 0; x < w; x += 2) {
                    if (view.HitTest(new Vector2(x, y)) is { } hit)
                        seen[hit.Index] = view.DescribeX(hit) + " " + view.DescribeY(hit);
                }
            }
            Assert.Equal(["Design 5", "Build 10", "Ship 0"], seen.Values);
        }
    }

    [Fact]
    public void Schedules_ScrollToWhatDoesNotFit() {
        var schedule = new ScheduleContent { DateFormat = "MM-dd" };
        for (int i = 0; i < 50; i++)
            schedule.Items.Add(new ScheduleItem("Task " + i, s_day, s_day.AddDays(1)));
        Assert.Contains("Task 0", Labels(Content(schedule, 400, 200)));
        Assert.DoesNotContain("Task 20", Labels(Content(schedule, 400, 200)));
        schedule.First = 18;
        ChartView view = Content(schedule, 400, 200);
        Assert.DoesNotContain("Task 0", Labels(view));
        Assert.Contains("Task 20", Labels(view));
        Assert.Equal(18, view.HitTest(new Vector2(200, 8 + 14))!.Value.Index);
        schedule.First = 500;
        Svg(Content(schedule, 400, 200));
    }

    [Fact]
    public void Schedules_ShowAWindowOfTime() {
        ScheduleContent schedule = Schedule();
        (schedule.Minimum, schedule.Maximum) = (s_day.AddDays(6), s_day.AddDays(12));
        ChartView view = Content(schedule, 500, 160);
        List<string> labels = Labels(view);
        Assert.Contains("Build", labels);
        Assert.DoesNotContain("Design", labels);
        Assert.DoesNotContain("Ship", labels);
        foreach (XElement rect in Elements(view, "rect"))
            Assert.InRange(double.Parse(rect.Attribute("x")?.Value ?? "0", CultureInfo.InvariantCulture), 0, 500);
        (schedule.Minimum, schedule.Maximum) = (s_day, s_day.AddDays(-1));
        Refused(new ChartModel { Content = schedule });
    }

    [Fact]
    public void Dates_AreInTheHostsCulture_OrElseInvariant() {
        CultureInfo before = CultureInfo.CurrentCulture;
        try {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");
            ScheduleContent schedule = Schedule();
            schedule.DateFormat = null;
            Assert.Contains("11/09/2026", Labels(Content(schedule, 600, 160)));
            var options = new ChartOptions { Width = 600, Height = 160, Culture = CultureInfo.GetCultureInfo("sv-SE") };
            Assert.Contains("2026-11-09", Labels(new ChartModel { Content = schedule }.Arrange(options)));
        }
        finally {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void Schedules_OfAnything() {
        foreach ((int width, int height) in new[] { (0, 0), (300, 100), (40, 30), (1, 1) }) {
            Svg(Content(new ScheduleContent(), width, height));
            foreach (bool compact in new[] { false, true }) {
                ScheduleContent schedule = Schedule();
                (schedule.Compact, schedule.TopAxis, schedule.Every, schedule.Unit) = (compact, true, 1, ScheduleUnit.Week);
                Svg(Content(schedule, width, height));
            }
        }
        foreach (Action<ScheduleContent> change in new Action<ScheduleContent>[] {
            static s => s.Items.Add(new ScheduleItem("x", s_day, s_day.AddDays(-1))), static s => s.Items.Add(new ScheduleItem("x", s_day, s_day) { Progress = 2 }),
            static s => s.Items.Add(new ScheduleItem("x", s_day, s_day) { Progress = double.NaN }), static s => s.First = -1, static s => s.Every = -1 }) {
            ScheduleContent schedule = Schedule();
            change(schedule);
            Refused(new ChartModel { Content = schedule });
        }
    }

    // ----- quadrants

    [Fact]
    public void QuadrantPoints_AreFound() {
        var content = new QuadrantContent { XAxis = ("Low", "High"), YAxis = ("Cold", "Hot") };
        content.Items.Add(new QuadrantItem("First", 0.25, 0.75));
        content.Items.Add(new QuadrantItem("Second", 0.75, 0.25) { Color = 0x123456 });
        foreach ((int width, int height) in new[] { (0, 0), (400, 300), (60, 60) }) {
            ChartView view = Content(content, width, height);
            (int w, int h) = view.Scene.GetSize();
            var seen = new SortedDictionary<int, string>();
            for (int y = 0; y < h; y += 2) {
                for (int x = 0; x < w; x += 2) {
                    if (view.HitTest(new Vector2(x, y)) is { } hit)
                        seen[hit.Index] = view.DescribeX(hit);
                }
            }
            Assert.Equal(["First", "Second"], seen.Values);
            Assert.Contains("#123456", Svg(view), StringComparison.OrdinalIgnoreCase);
        }
        content.Items.Add(new QuadrantItem("Out", 1.5, 0));
        Refused(new ChartModel { Content = content });
        Svg(Content(new QuadrantContent()));
    }

    // ----- all content

    [Fact]
    public void Content_AndSeries_AreNotMixed() {
        var model = new ChartModel { Content = Flows() };
        model.Series.Add(new ChartSeries(ChartData.From(new double[1])));
        Refused(model);
    }

    [Fact]
    public void Highlights_OutlineWhatTheyName() {
        foreach (ChartContent content in new ChartContent[] { Tree(TreeStyle.Treemap), Tree(TreeStyle.Flame), Flows(), Schedule() }) {
            var model = new ChartModel { Content = content };
            string plain = Svg(model.Arrange());
            Assert.NotEqual(plain, Svg(model.Arrange(new ChartOptions { Highlight = (0, 1) })));
            Assert.Equal(plain, Svg(model.Arrange(new ChartOptions { Highlight = (7, 1) })));
        }
    }

    [Fact]
    public void Hovering_AllocatesNothing() {
        ChartView[] views = [Content(Tree(TreeStyle.Treemap)), Content(Flows()), Content(Schedule()), Model(ChartKind.Heatmap, [1, 2], [3, 4]).Arrange(), Model(ChartKind.Kagi, [1, 5, 2]).Arrange()];
        var hits = new ChartHit[2];
        Assert.Equal(0, Allocations.Measure(() => {
            foreach (ChartView view in views) {
                view.HitTest(new Vector2(100, 60));
                view.NearestAt(1, hits);
            }
        }));
    }

    [Theory]
    [InlineData("gantt\ndateFormat YYYY-MM-DD\nFirst: a, 2026-11-02, 5d", "First", 5)]
    [InlineData("treemap\n\"All\"\n  \"First\": 5", "First", 5)]
    [InlineData("sankey-beta\na,b,5", "a → b", 5)]
    [InlineData("quadrantChart\nFirst: [0.5, 0.5]", "First", 0.5)]
    public void MermaidsCharts_CanBeHovered(string source, string name, double value) {
        ChartView view = MermaidDiagram.Arrange(source).Chart!;
        (int w, int h) = view.Scene.GetSize();
        var seen = new HashSet<(string, double)>();
        for (int y = 0; y < h; y += 4) {
            for (int x = 0; x < w; x += 4) {
                if (view.HitTest(new Vector2(x, y)) is { } hit)
                    seen.Add((view.DescribeX(hit), hit.Y));
            }
        }
        Assert.Contains((name, value), seen);
    }
}
