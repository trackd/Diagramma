using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using Diagramma.Charts;

namespace Diagramma.Tests.Charts;

/// <summary>What holds for every chart, whatever its kind and data.</summary>
public sealed partial class ChartRuleTests {
    private const string Long = "Donaudampfschifffahrtsgesellschaft and a few more words";

    private static readonly string[] Contents = ["Treemap", "Flame", "Icicle", "Flow", "Schedule", "Quadrant", "Layered", "Network"];

    public static TheoryData<string, bool, bool> Charts() {
        var data = new TheoryData<string, bool, bool>();
        foreach (PlotKind kind in Enum.GetValues<PlotKind>()) {
            foreach (bool horizontal in new[] { false, true }) {
                foreach (bool hard in new[] { false, true }) {
                    if (!horizontal || kind is < PlotKind.Pie or PlotKind.Waterfall)
                        data.Add(kind.ToString(), horizontal, hard);
                }
            }
        }

        foreach (string content in Contents) {
            foreach (bool hard in new[] { false, true })
                data.Add(content, false, hard);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Charts))]
    public void Labels_ClearEachOtherAndStayOnTheCanvas(string kind, bool horizontal, bool hard) {
        foreach ((int width, int height) in new[] { (640, 400), (320, 240), (0, 0) })
            AssertLabels(Model(kind, horizontal, hard).Arrange(new ChartSettings { Width = width, Height = height }), $"{width}x{height}");
    }

    [Theory]
    [MemberData(nameof(Charts))]
    public void Marks_AreSeenAndStayOnTheCanvas_InEveryTheme(string kind, bool horizontal, bool hard) {
        ChartModel model = Model(kind, horizontal, hard);
        foreach (DiagramTheme theme in new[] { DiagramTheme.Classic, DiagramTheme.ClassicDark, DiagramTheme.Default, DiagramTheme.Dark }) {
            foreach ((int width, int height) in new[] { (640, 400), (0, 0) }) {
                ChartView view = model.Arrange(new ChartSettings { Width = width, Height = height, Theme = theme });
                var drawn = new Drawn(theme.Background.Rgb, view.Texts.Size) {
                    // The cells of a map are as strong as their values, and the quarters are the ground of a quadrant; both have rules of their own.
                    Ground = kind == "Heatmap" ? new Vector2(2) : kind == "Quadrant" ? new Vector2(16) : null,
                };
                view.Scene.Draw(new RasterOptions(), ref drawn);
                Assert.True(drawn.Faults.Count == 0, $"{(theme.IsDark == true ? "dark" : "light")} {width}x{height}: {string.Join("; ", drawn.Faults.Distinct().Take(6))}");
            }
        }
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(24f)]
    [InlineData(64f)]
    public void AThickLinesCorners_StayOnTheCanvas(float width) {
        foreach (PlotKind kind in new[] { PlotKind.Line, PlotKind.Step, PlotKind.Area, PlotKind.Radar }) {
            foreach (bool horizontal in new[] { false, true }) {
                if (horizontal && kind == PlotKind.Radar)
                    continue;
                var series = new ChartSeries(ChartData.From(new double[] { 9, 1, 9, 0, 8, 1 }), kind) { Color = 0x0000c0, LineWidth = width };
                ChartView view = new ChartModel { Horizontal = horizontal, Plots = { series } }.Arrange(new ChartSettings { Width = 480, Height = 300, Theme = DiagramTheme.Default });
                var drawn = new Drawn(DiagramTheme.Default.Background.Rgb, view.Texts.Size);
                view.Scene.Draw(new RasterOptions(), ref drawn);
                Assert.True(drawn.Faults.Count == 0, $"{kind} {horizontal}: {string.Join("; ", drawn.Faults.Take(4))}");
            }
        }
    }

    public static TheoryData<bool, bool> Themes() => new() { { false, false }, { false, true }, { true, false }, { true, true } };

    private static DiagramTheme Theme(bool classic, bool dark) =>
        classic ? dark ? DiagramTheme.ClassicDark : DiagramTheme.Classic : dark ? DiagramTheme.Dark : DiagramTheme.Default;

    [Theory]
    [MemberData(nameof(Themes))]
    public void AHeatmap_IsCoveredByCells_AsStrongAsTheirValues(bool classic, bool dark) {
        DiagramTheme theme = Theme(classic, dark);
        double[][] rows = [[0, 7, 3, 10], [5, 1, 9, 2], [4, 8, 6, 11]];
        var model = new ChartModel();
        foreach (double[] row in rows)
            model.Plots.Add(new ChartSeries(ChartData.From(row), PlotKind.Heatmap, "r" + model.Plots.Count));
        ChartView view = model.Arrange(new ChartSettings { Width = 480, Height = 300, Theme = theme });
        var drawn = new Drawn(theme.Background.Rgb, view.Texts.Size) { Ground = new(16) };
        view.Scene.Draw(new RasterOptions(), ref drawn);

        List<(Vector2 Min, Vector2 Max, int Rgb)> cells = drawn.Fills.FindAll(fill => Vector2.Clamp(fill.Min, view.Plot.Min, view.Plot.Max) == fill.Min && Vector2.Clamp(fill.Max, view.Plot.Min, view.Plot.Max) == fill.Max);
        Assert.Equal(12, cells.Count);
        Vector2 plot = view.Plot.Max - view.Plot.Min;
        Assert.InRange(cells.Sum(static cell => (cell.Max.X - cell.Min.X) * (cell.Max.Y - cell.Min.Y)), plot.X * plot.Y * 0.95f, plot.X * plot.Y * 1.001f);
        // Lighter or darker all the way with the value, so it reads without its hues; the ends are far apart.
        double[] light = [.. cells.OrderBy(cell => view.HitTest((cell.Min + cell.Max) / 2)!.Value.Y).Select(static cell => PixelChart.Luminance(cell.Rgb))];
        Assert.True(light.SequenceEqual(light.Order()) || light.SequenceEqual(light.OrderDescending()), string.Join(" ", light));
        Assert.True((Math.Max(light[0], light[^1]) + 0.05) / (Math.Min(light[0], light[^1]) + 0.05) >= 3, $"{light[0]} to {light[^1]}");
    }

    [Theory]
    [MemberData(nameof(Themes))]
    public void AQuadrant_IsFourQuartersInAFrame_WithPointsThatAreSeenOnThem(bool classic, bool dark) {
        DiagramTheme theme = Theme(classic, dark);
        ChartView view = new ChartModel { Content = Content("Quadrant", false) }.Arrange(new ChartSettings { Width = 480, Height = 400, Theme = theme });
        var drawn = new Drawn(theme.Background.Rgb, view.Texts.Size) { Ground = new(16) };
        view.Scene.Draw(new RasterOptions(), ref drawn);

        List<(Vector2 Min, Vector2 Max, int Rgb)> quarters = drawn.Fills.FindAll(static fill => fill.Max.X - fill.Min.X > 60 && fill.Max.Y - fill.Min.Y > 60);
        Assert.Equal(4, quarters.Count);
        Vector2 low = quarters.Aggregate(quarters[0].Min, static (at, fill) => Vector2.Min(at, fill.Min)), high = quarters.Aggregate(quarters[0].Max, static (at, fill) => Vector2.Max(at, fill.Max));
        Assert.Equal((high.X - low.X) * (high.Y - low.Y), quarters.Sum(static fill => (fill.Max.X - fill.Min.X) * (fill.Max.Y - fill.Min.Y)), 1f);
        // The frame goes round them, and both lines between them run from side to side.
        Assert.Contains(drawn.Marks, mark => Near(mark.Min, low) && Near(mark.Max, high));
        Vector2 middle = (low + high) / 2;
        Assert.Contains(drawn.Marks, mark => Near(mark.Min, new(middle.X, low.Y)) && Near(mark.Max, new(middle.X, high.Y)));
        Assert.Contains(drawn.Marks, mark => Near(mark.Min, new(low.X, middle.Y)) && Near(mark.Max, new(high.X, middle.Y)));
        foreach ((Vector2 min, Vector2 max, int rgb) in drawn.Marks) {
            foreach ((Vector2 Min, Vector2 Max, int Rgb) quarter in quarters) {
                if (min.X < quarter.Max.X && max.X > quarter.Min.X && min.Y < quarter.Max.Y && max.Y > quarter.Min.Y)
                    Assert.True(PixelChart.ContrastRatio(rgb, quarter.Rgb) >= 2.95, $"#{rgb:x6} on #{quarter.Rgb:x6}");
            }
        }

        static bool Near(Vector2 a, Vector2 b) {
            return Vector2.Distance(a, b) < 3;
        }
    }

    [Theory]
    [InlineData(nameof(PlotKind.Scatter), 1.8f)]
    [InlineData(nameof(PlotKind.Stem), 1.8f)]
    [InlineData(nameof(PlotKind.ErrorBars), 1.8f)]
    [InlineData(nameof(PlotKind.Bars), 1.8f)]
    [InlineData(nameof(PlotKind.Line), 64f)]
    public void MarksAtTheEnds_StayInThePlot(string kind, float width) {
        foreach (bool horizontal in new[] { false, true }) {
            var series = new ChartSeries(ChartData.From(new double[] { 3, 8, 5, 9 }), Enum.Parse<PlotKind>(kind)) { Color = 0x0000c0, Lower = new double[] { 2, 7, 4, 8 }, Upper = new double[] { 4, 9, 6, 10 }, LineWidth = width };
            var model = new ChartModel { Horizontal = horizontal, XAxis = { Minimum = 0, Maximum = 3 }, Plots = { series } };
            ChartView view = model.Arrange(new ChartSettings { Width = 480, Height = 300, Theme = DiagramTheme.Default });
            var drawn = new Drawn(DiagramTheme.Default.Background.Rgb, view.Texts.Size);
            view.Scene.Draw(new RasterOptions(), ref drawn);
            Vector2 slack = new(5);
            Assert.All(drawn.Marks.FindAll(m => m.Rgb == 0x0000c0), mark => Assert.True(Vector2.Clamp(mark.Min, view.Plot.Min - slack, view.Plot.Max + slack) == mark.Min && Vector2.Clamp(mark.Max, view.Plot.Min - slack, view.Plot.Max + slack) == mark.Max, $"{mark} leaves {view.Plot}"));
        }
    }

    public static TheoryData<string> Kinds() {
        var data = new TheoryData<string>();
        foreach (PlotKind kind in Enum.GetValues<PlotKind>())
            data.Add(kind.ToString());
        foreach (string content in Contents)
            data.Add(content);
        return data;
    }

    // The names along an axis are not here: an axis that names every other slot says which ones it leaves out.
    [Theory]
    [MemberData(nameof(Kinds))]
    public void ANameOrValueThatIsNotDrawn_IsCounted(string kind) {
        foreach (int count in new[] { 6, 40, 60 }) {
            foreach (bool named in new[] { false, true }) {
                (ChartModel model, string[] names, string[] values) = Counted(kind, count, named ? " " + Long : string.Empty);
                foreach ((int width, int height) in new[] { (640, 400), (480, 320), (240, 200), (0, 0) }) {
                    ChartView view = model.Arrange(new ChartSettings { Width = width, Height = height });
                    string what = $"{count} at {width}x{height}";
                    AssertLabels(view, what);
                    (int namesCounted, int valuesCounted) = (0, 0);
                    foreach (GeometryLabel label in view.Texts.Labels) {
                        foreach (Match more in Counts().Matches(label.Value)) {
                            int number = int.Parse(more.Groups[1].Value, CultureInfo.InvariantCulture);
                            (namesCounted, valuesCounted) = more.Groups[2].Success ? (namesCounted, valuesCounted + number) : (namesCounted + number, valuesCounted);
                        }
                    }
                    int nameless = names.Count(name => !view.Texts.Labels.Any(label => label.Value.StartsWith(name, StringComparison.Ordinal)));
                    Assert.True(nameless == namesCounted, $"{what}: {nameless} names are not drawn, {namesCounted} are counted: {string.Join("; ", view.Texts.Labels.Take(20).Select(static label => label.Value))}");
                    // A name that is missing has its value missing with it, but a gauge has it in the middle.
                    // The scale of a heatmap is below it, with two of the values.
                    int valueless = values.Count(value => !view.Texts.Labels.Any(label => Holds(label.Value, value) && (kind != "Heatmap" || label.Y < view.Plot.Max.Y)));
                    Assert.True(valueless == valuesCounted + (values.Length > 0 && kind != "Gauge" ? namesCounted : 0), $"{what}: {valueless} values are not drawn, {valuesCounted} are counted, and {namesCounted} names");
                }
            }
        }

        static bool Holds(string label, string value) {
            return label == value || label.EndsWith(" " + value, StringComparison.Ordinal) || label.EndsWith("[" + value + "]", StringComparison.Ordinal);
        }
    }

    [GeneratedRegex("(\\d+) more( values?)?")]
    private static partial Regex Counts();

    /// <summary>A chart whose names begin with a word and whose values are written like no other number of it.</summary>
    private static (ChartModel Model, string[] Names, string[] Values) Counted(string kind, int count, string more) {
        string[] names = [.. Enumerable.Range(0, count).Select(i => string.Create(CultureInfo.InvariantCulture, $"n{i:00}{more}"))];
        string[] starts = [.. names.Select(static name => name[..3])];
        // Values of three digits and a half, and a zero among them where the kind has one.
        double[] numbers = [.. Enumerable.Range(0, count).Select(static i => 100.5 + (i * 7 % 61))];
        static string[] Written(IEnumerable<double> values) {
            return [.. values.Select(static value => value.ToString("G6", CultureInfo.InvariantCulture))];
        }

        if (Enum.TryParse(kind, out PlotKind plot)) {
            if (plot == PlotKind.Gauge)
                numbers = numbers[..1];
            var series = new ChartSeries(ChartData.From(numbers), plot) { Lower = numbers, Upper = numbers };
            var chart = new ChartModel { ShowValues = true, Title = "Title", Plots = { series } };
            if (plot is PlotKind.Pie or PlotKind.RadialBars or PlotKind.Radar)
                chart.XAxis.Categories = names;
            if (plot is PlotKind.Gauge)
                (chart.XAxis.Categories, starts) = ([names[0]], starts[..1]);
            // A radar and a Kagi chart write no values, a box plot is five of them, and a histogram counts its own.
            bool valued = plot is not (PlotKind.Radar or PlotKind.Kagi or PlotKind.BoxPlot or PlotKind.Histogram);
            return (chart, plot is >= PlotKind.Pie and <= PlotKind.Radar ? starts : [], valued ? Written(numbers) : []);
        }
        ChartContent content;
        string[] values = [];
        switch (kind) {
            case "Flow":
                var flow = new FlowContent();
                foreach (string name in names)
                    flow.Places.Add(name);
                for (int i = 0; i < count / 2; i++)
                    flow.Flows.Add(new ChartFlow(i, (count / 2) + i, numbers[i]));
                content = flow;
                break;
            case "Schedule":
                var schedule = new ScheduleContent();
                for (int i = 0; i < count; i++)
                    schedule.Items.Add(new ScheduleItem(names[i], new DateTime(2026, 1, 1).AddDays(i), new DateTime(2026, 1, 3).AddDays(i)));
                content = schedule;
                break;
            case "Quadrant":
                var quadrant = new QuadrantContent();
                for (int i = 0; i < count; i++)
                    quadrant.Items.Add(new QuadrantItem(names[i], i * 37 % 100 / 100.0, i * 61 % 101 / 100.0));
                content = quadrant;
                break;
            case "Layered" or "Network":
                var graph = new GraphContent { Style = Enum.Parse<GraphStyle>(kind) };
                foreach (string name in names)
                    graph.Nodes.Add(new GraphNode(name));
                for (int i = 1; i < count; i++)
                    graph.Edges.Add(new GraphEdge(i / 2, i));
                content = graph;
                break;
            default:
                var tree = new TreeContent { Style = Enum.Parse<TreeStyle>(kind) };
                // The first is what the next three are in and has a size of its own; the last has none.
                numbers[^1] = 0;
                for (int i = 0; i < count; i++)
                    tree.Items.Add(new TreeItem(names[i], i is > 0 and < 4 ? 0 : -1, numbers[i]));
                if (kind == "Treemap") {
                    numbers[0] += numbers[1] + numbers[2] + numbers[3];
                    values = Written(numbers);
                }
                content = tree;
                break;
        }
        return (new ChartModel { Title = "Title", Content = content }, starts, values);
    }

    [Theory]
    [InlineData(0, 900_000, "0 200,000 400,000 600,000 800,000 1,000,000")]
    [InlineData(0, 1_500_000, "0 500,000 1,000,000 1,500,000")]
    [InlineData(-3e9, 1e9, "-3,000,000,000 -2,000,000,000 -1,000,000,000 0 1,000,000,000")]
    [InlineData(0, 8e15, "0 2E+15 4E+15 6E+15 8E+15")]
    [InlineData(0, 4, "0 1 2 3 4")]
    [InlineData(0, 2, "0 0.5 1 1.5 2")]
    public void TheNumbersOfAnAxis_AreWrittenAlike(double low, double high, string expected) {
        var model = new ChartModel { Plots = { new ChartSeries(ChartData.From(new double[] { low, high })) } };
        ChartView view = model.Arrange(new ChartSettings { Width = 480, Height = 200 });

        Assert.Equal(expected.Split(' '), view.Texts.Labels.Where(label => label.Left < view.Plot.Min.X && label.Y < view.Plot.Max.Y + 1).OrderByDescending(static label => label.Y).Select(static label => label.Value));
    }

    [Theory]
    [InlineData(ChartScale.Linear)]
    [InlineData(ChartScale.Logarithmic)]
    public void NoTwoTicks_HaveTheSameLabel(ChartScale scale) {
        foreach (double low in new[] { 1e-12, 1e-3, 1, 1234.5, 999_999, 1e6, 1e9, 3e12, 1e15, 1e18 }) {
            foreach (double range in new[] { 1e-6, 1e-3, 0.5, 3, 1e5, 1e6, 1e10, 1e16 }) {
                if (range < low * 1e-13)
                    continue; // finer than a double is
                var axis = new AxisScale(new ChartAxis { Scale = scale });
                axis.Fit(low, low + range, 0, 8);
                var ticks = new List<(double Value, string Label)>();
                axis.Ticks(8, ticks, null);
                Assert.True(ticks.Select(static tick => tick.Label).Distinct().Count() == ticks.Select(static tick => tick.Value).Distinct().Count(), $"{low:R} and {range:R} up: {string.Join(" ", ticks.Select(static tick => tick.Label))}");
            }
        }
    }

    [Theory]
    [InlineData(nameof(PlotKind.Bars), "1,250,000", "40,000")]
    [InlineData(nameof(PlotKind.Heatmap), "1,250,000", "40,000")]
    [InlineData(nameof(PlotKind.Pie), "a [1,250,000]", "b [40,000]")]
    public void ValuesAreWrittenAsTheirAxis(string kind, string first, string second) {
        var model = new ChartModel { ShowValues = true, XAxis = { Categories = ["a", "b"] }, Plots = { new ChartSeries(ChartData.From(new double[] { 1_250_000, 40_000 }), Enum.Parse<PlotKind>(kind)) } };
        ChartView view = model.Arrange(new ChartSettings { Width = 640, Height = 400 });

        Assert.Contains(view.Texts.Labels, label => label.Value == first);
        Assert.Contains(view.Texts.Labels, label => label.Value == second);
        if (kind == nameof(PlotKind.Bars)) {
            model.YAxis.Format = "0,.# K";
            Assert.Contains(model.Arrange(new ChartSettings { Width = 640, Height = 400 }).Texts.Labels, static label => label.Value == "1250 K");
        }
    }

    [Fact]
    public void WhatAPartHasOfItsOwn_IsNotGivenToWhatIsInIt() {
        var tree = new TreeContent { Items = { new TreeItem("parent", -1, 60), new TreeItem("nothing", 0, 0), new TreeItem("child", 0, 20) } };
        ChartView view = new ChartModel { Content = tree }.Arrange(new ChartSettings { Width = 480, Height = 320 });

        Assert.DoesNotContain(view.Texts.Labels, static label => label.Value == "nothing");
        Assert.Contains(view.Texts.Labels, static label => label.Value == "1 more");
        int child = 0;
        for (int x = 0; x < 480; x += 4) {
            for (int y = 0; y < 320; y += 4)
                child += view.HitTest(new(x, y))?.Index == 2 ? 1 : 0;
        }

        Assert.InRange(child, 480 * 320 / 16 * 0.12, 480 * 320 / 16 * 0.27);
    }

    [Fact]
    public void ARadarOfTwoValues_DrawsALine() {
        var model = new ChartModel { Plots = { new ChartSeries(ChartData.From(new double[] { 4, 9 }), PlotKind.Radar) { Color = 0x0000c0 } } };
        ChartView view = model.Arrange(new ChartSettings { Width = 320, Height = 240, Theme = DiagramTheme.Default });
        var drawn = new Drawn(DiagramTheme.Default.Background.Rgb, view.Texts.Size);
        view.Scene.Draw(new RasterOptions(), ref drawn);

        Assert.Contains(drawn.Marks, static mark => mark.Rgb == 0x0000c0 && mark.Max.Y - mark.Min.Y > 40);
    }

    [Theory]
    [InlineData("Layered")]
    [InlineData("Network")]
    public void TheGroundOfAnEdgesLabel_IsAsHighAsItsText(string style) {
        DiagramTheme theme = Theme(false, false);
        var graph = new GraphContent { Style = Enum.Parse<GraphStyle>(style), Nodes = { new GraphNode("One"), new GraphNode("Two") }, Edges = { new GraphEdge(0, 1, "glyph") } };
        ChartView view = new ChartModel { Content = graph }.Arrange(new ChartSettings { Width = 480, Height = 400, Theme = theme });
        var drawn = new Drawn(theme.Background.Rgb, view.Texts.Size);
        view.Scene.Draw(new RasterOptions(), ref drawn);

        GeometryLabel label = Assert.Single(view.Texts.Labels.ToArray(), static label => label.Value == "glyph");
        float half = label.FontSize * 0.55f;
        Assert.Contains(drawn.Fills, fill => fill.Rgb == theme.Background && fill.Min.X <= label.Left && fill.Max.X >= label.Left + label.Width && fill.Min.Y <= label.Y - half && fill.Max.Y >= label.Y + half);
    }

    [Fact]
    public void AHeatmap_WritesNoNegativeZero() {
        var model = new ChartModel { ShowValues = true, Plots = { new ChartSeries(ChartData.From(new double[] { -0.0, 1 }), PlotKind.Heatmap) } };

        Assert.DoesNotContain(model.Arrange(new ChartSettings { Width = 320, Height = 240 }).Texts.Labels, static label => label.Value == "-0");
    }

    [Fact]
    public void AnEmptySchedule_ShowsTheHostsDay() {
        ChartView view = new ChartModel { Content = new ScheduleContent { DateFormat = "yyyy-MM-dd" } }.Arrange(new ChartSettings { Width = 400, Now = new DateTimeOffset(2031, 5, 6, 23, 0, 0, TimeSpan.FromHours(9)) });

        AssertLabels(view, "empty");
        Assert.Contains(view.Texts.Labels, l => l.Value.Contains("2031-05-06", StringComparison.Ordinal));
    }

    [Fact]
    public void CloseTicksOfTheHost_KeepTheLabelsThatFit() {
        var model = new ChartModel { Plots = { new ChartSeries(ChartData.From(new double[] { 20, 80 })) } };
        model.YAxis.Ticks = [(20, "low"), (50, "middle"), (51, "nearly"), (80, "high")];
        ChartView view = model.Arrange(new ChartSettings { Width = 480, Height = 300 });

        AssertLabels(view, "ticks");
        Assert.Contains(view.Texts.Labels, l => l.Value == "middle");
        Assert.Contains(view.Texts.Labels, l => l.Value == "high");
        Assert.DoesNotContain(view.Texts.Labels, l => l.Value == "nearly");
    }

    [Theory]
    [InlineData(nameof(PlotKind.Bars))]
    [InlineData(nameof(PlotKind.Line))]
    [InlineData(nameof(PlotKind.Waterfall))]
    public void ShowValues_WritesEachValueThatFits(string kind) {
        var model = new ChartModel { ShowValues = true, YAxis = { Minimum = 0, Maximum = 120 }, Plots = { new ChartSeries(ChartData.From(new double[] { 11, 32, 23, 47 }), Enum.Parse<PlotKind>(kind)) } };
        ChartView view = model.Arrange(new ChartSettings { Width = 480, Height = 300 });

        AssertLabels(view, "values");
        foreach (string value in new[] { "11", "32", "23", "47" })
            Assert.Contains(view.Texts.Labels, l => l.Value == value);
        model.ShowValues = false;
        Assert.DoesNotContain(model.Arrange(new ChartSettings { Width = 480, Height = 300 }).Texts.Labels, l => l.Value == "47");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NoTextStandsOnAThreshold(bool horizontal) {
        var model = new ChartModel { ShowValues = true, Horizontal = horizontal, YAxis = { Minimum = 0, Maximum = 100 }, Plots = { new ChartSeries(ChartData.From(new double[] { 60, 62, 30 }), PlotKind.Bars) } };
        model.Thresholds.Add(new ChartThreshold(64, "goal"));
        model.Thresholds.Add(new ChartThreshold(67, "limit"));
        model.Annotations.Add(new ChartAnnotation(1, 62, "note"));
        ChartView view = model.Arrange(new ChartSettings { Width = 480, Height = 300 });

        AssertLabels(view, "thresholds");
        foreach (string caption in new[] { "goal", "limit", "note" })
            Assert.Contains(view.Texts.Labels, l => l.Value == caption);
        (Vector2 low, Vector2 high) = view.Plot;
        foreach (GeometryLabel label in view.Texts.Labels) {
            Vector2 middle = new(label.Left + (label.Width / 2), label.Y);
            if (middle.X < low.X || middle.Y > high.Y)
                continue;
            foreach (float share in new[] { 0.64f, 0.67f }) {
                float away = horizontal ? MathF.Abs(low.X + ((high.X - low.X) * share) - middle.X) - (label.Width / 2)
                    : MathF.Abs(high.Y - ((high.Y - low.Y) * share) - middle.Y) - (label.FontSize * 0.4f);
                Assert.True(away >= 0, $"a threshold runs through '{label.Value}'");
            }
        }
    }

    private static ChartModel Model(string name, bool horizontal, bool hard) =>
        Enum.TryParse(name, out PlotKind kind) ? Model(kind, horizontal, hard) : new ChartModel { Title = hard ? Long + " in a title that needs more than one line " + Long : "Title", Content = Content(name, hard) };

    private static ChartContent Content(string name, bool hard) {
        int count = hard ? 40 : 6;
        string Name(int i) {
            return (hard ? Long : "n") + i.ToString(CultureInfo.InvariantCulture);
        }

        switch (name) {
            case "Flow":
                var flow = new FlowContent();
                for (int i = 0; i < count; i++)
                    flow.Places.Add(Name(i));
                for (int i = 0; i < count / 2; i++)
                    flow.Flows.Add(new ChartFlow(i, (count / 2) + (i * 7 % (count / 2)), 5 + i));
                return flow;
            case "Schedule":
                var schedule = new ScheduleContent();
                for (int i = 0; i < count; i++) {
                    schedule.Items.Add(new ScheduleItem(Name(i), new DateTime(2026, 1, 1).AddDays(i), new DateTime(2026, 1, 4).AddDays(i * 2)) {
                        Section = hard ? Long + (i / 8) : "s" + (i / 3),
                        Status = (ScheduleTaskStatus)(i % Enum.GetValues<ScheduleTaskStatus>().Length),
                        Progress = i % 3 == 0 ? 0.4 : null,
                    });
                }

                return schedule;
            case "Quadrant":
                var quadrant = new QuadrantContent { XAxis = ("Low " + Name(0), "High " + Name(1)), YAxis = ("Low " + Name(2), "High " + Name(3)) };
                for (int i = 0; i < 4; i++)
                    quadrant.Quarters[i] = "Quarter " + Name(i);
                for (int i = 0; i < count; i++)
                    quadrant.Items.Add(new QuadrantItem(Name(i), i * 37 % 100 / 100.0, i * 61 % 101 / 100.0));
                return quadrant;
            case "Layered" or "Network":
                var graph = new GraphContent { Style = Enum.Parse<GraphStyle>(name) };
                for (int i = 0; i < count; i++)
                    graph.Nodes.Add(new GraphNode(Name(i)));
                for (int i = 1; i < count; i++)
                    graph.Edges.Add(new GraphEdge(i / 2, i, i % 2 == 0 ? "e" + i : null));
                return graph;
            default:
                var tree = new TreeContent { Style = Enum.Parse<TreeStyle>(name) };
                tree.Items.Add(new TreeItem("root", -1, 0));
                for (int i = 1; i <= count; i++)
                    tree.Items.Add(new TreeItem(Name(i), i < 4 ? 0 : (i % 3) + 1, 3 + (i % 5)));
                return tree;
        }
    }

    private static ChartModel Model(PlotKind kind, bool horizontal, bool hard) {
        int count = hard ? 40 : 6;
        double[] values = [.. Enumerable.Range(0, count).Select(i => 40 + (30 * Math.Sin(i * 0.9)))];
        ChartSeries Series(string name, double add) {
            double[] at = [.. values.Select(v => v + add)];
            return new ChartSeries(ChartData.From(at), kind, name) { Lower = at.Select(v => v - 5).ToArray(), Upper = at.Select(v => v + 5).ToArray() };
        }
        var model = new ChartModel { Title = "Title", Horizontal = horizontal, ShowValues = true, Plots = { Series(hard ? Long : "one", 0) } };
        if (kind is not (PlotKind.Histogram or PlotKind.Waterfall or PlotKind.Kagi or PlotKind.Pie or PlotKind.Gauge or PlotKind.RadialBars))
            model.Plots.Add(Series(hard ? Long + " again" : "two", 7));
        if (kind is not (PlotKind.Histogram or PlotKind.BoxPlot or PlotKind.Scatter or PlotKind.ErrorBars)) {
            model.XAxis.Categories = [.. Enumerable.Range(0, count).Select(i => (hard ? Long : "c") + i.ToString(CultureInfo.InvariantCulture))];
            if (kind is < PlotKind.Pie or PlotKind.Waterfall)
                model.XAxis.Scale = ChartScale.Category;
        }
        if (kind is < PlotKind.Pie or PlotKind.Waterfall) {
            foreach (double at in new[] { 40.0, 42, 60 })
                model.Thresholds.Add(new ChartThreshold(at, "limit " + at));
            foreach (double at in new[] { 1.0, 1.1, 5 })
                model.Annotations.Add(new ChartAnnotation(at, 45, hard ? Long : "note"));
        }
        return model;
    }

    private static void AssertLabels(ChartView view, string what) {
        (IReadOnlyList<GeometryLabel> labels, Vector2 size) = view.Texts;
        var boxes = new List<(Vector2 Min, Vector2 Max, string Text)>();
        foreach (GeometryLabel label in labels) {
            Vector2 half = new(label.Width / 2, label.FontSize * 0.45f), middle = new(label.Left + half.X, label.Y);
            if (label.Rotation != 0)
                half = new(half.Y, half.X);
            boxes.Add((middle - half, middle + half, label.Value));
        }
        for (int i = 0; i < boxes.Count; i++) {
            (Vector2 min, Vector2 max, string? text) = boxes[i];
            Assert.True(min.X >= -0.5f && min.Y >= -0.5f && max.X <= size.X + 0.5f && max.Y <= size.Y + 0.5f, $"{what}: '{text}' lies outside the canvas: {min} {max}");
            for (int j = 0; j < i; j++)
                Assert.False(min.X < boxes[j].Max.X - 0.5f && max.X > boxes[j].Min.X + 0.5f && min.Y < boxes[j].Max.Y - 0.5f && max.Y > boxes[j].Min.Y + 0.5f, $"{what}: '{text}' overlaps '{boxes[j].Text}'");
        }
    }

    /// <summary>
    /// Finds what a drawing has outside its canvas, and what is hard to see: a mark needs 3:1 on the page, a pale fill an outline
    /// that has it, and a text 4.5:1 on what is behind it.
    /// </summary>
    private sealed class Drawn(int page, Vector2 size) : IGeometrySink {
        private readonly List<(Vector2 Min, Vector2 Max, Func<Vector2, bool> Holds, RgbaColor From, RgbaColor To)> _fills = [];
        private readonly List<(Vector2 Min, Vector2 Max)> _outlines = [];

        internal List<string> Faults { get; } = [];
        /// <summary>The boxes of all strong lines, with their width, and of the round fills.</summary>
        internal List<(Vector2 Min, Vector2 Max, int Rgb)> Marks { get; } = [];
        /// <summary>Fills this large and larger are what is drawn on, in maps and quadrants.</summary>
        internal Vector2? Ground { get; init; }
        internal List<(Vector2 Min, Vector2 Max, int Rgb)> Fills { get; } = [];

        public bool SupportsGradientFills => true;

        private void Inside(Vector2 min, Vector2 max, string what) {
            if (min.X < -0.5f || min.Y < -0.5f || max.X > size.X + 0.5f || max.Y > size.Y + 0.5f)
                Faults.Add(FormattableString.Invariant($"{what} {min} {max} leaves {size}"));
        }

        private void Fill(Vector2 min, Vector2 max, Func<Vector2, bool> holds, RgbaColor from, RgbaColor to) {
            Inside(min, max, "a fill");
            Fills.Add((min, max, from.Rgb));
            _fills.Add((min, max, holds, from, to));
        }

        private void Stroke(Vector2 min, Vector2 max, in GeometryStroke stroke) {
            Inside(min - new Vector2(stroke.Width / 2), max + new Vector2(stroke.Width / 2), "a line");
            // The grid and quiet rules are to be faint.
            if (stroke.Ink.Alpha <= PixelChart.Quiet.Alpha)
                return;
            _outlines.Add((min, max));
            Marks.Add((min - new Vector2(stroke.Width / 2), max + new Vector2(stroke.Width / 2), stroke.Ink.Rgb));
            Vector2 middle = (min + max) / 2;
            int ink = stroke.Ink.IsOpaque ? stroke.Ink.Rgb : ThemeVariables.Mix(stroke.Ink.Rgb, page, stroke.Ink.Alpha / 255.0);
            if (PixelChart.ContrastRatio(ink, page) < 2.95)
                Faults.Add(FormattableString.Invariant($"a line of #{ink:x6} at {middle} has {PixelChart.ContrastRatio(ink, page):0.0}:1"));
        }

        private static (Vector2 Min, Vector2 Max) Bounds(ReadOnlySpan<Vector2> points) {
            Vector2 min = points[0], max = min;
            foreach (Vector2 point in points)
                (min, max) = (Vector2.Min(min, point), Vector2.Max(max, point));
            return (min, max);
        }

        public void BeginFrame(in GeometryFrame frame) {
        }

        public void FillRectangle(float left, float top, float right, float bottom, RgbaColor ink) => Fill(new(left, top), new(right, bottom), _ => true, ink, ink);
        public void FillRoundedRectangle(float left, float top, float right, float bottom, float radius, RgbaColor ink) => FillRectangle(left, top, right, bottom, ink);
        public void FillPolygon(scoped ReadOnlySpan<Vector2> points, RgbaColor ink) => FillPolygon(points, ink, ink);
        public void FillGradientPolygon(scoped ReadOnlySpan<Vector2> points, in GeometryGradient gradient) => FillPolygon(points, gradient.From, gradient.To);

        private void FillPolygon(scoped ReadOnlySpan<Vector2> points, RgbaColor from, RgbaColor to) {
            (Vector2 min, Vector2 max) = Bounds(points);
            var shape = new ChartShape(min, max, points.ToArray(), 0, 0, 0);
            Fill(min, max, shape.Contains, from, to);
        }

        public void FillEllipse(Vector2 center, Vector2 radii, RgbaColor ink) {
            Marks.Add((center - radii, center + radii, ink.Rgb));
            Fill(center - radii, center + radii, point => ((point - center) / radii).LengthSquared() <= 1, ink, ink);
        }

        public void FillSector(Vector2 center, Vector2 radii, double start, double sweep, RgbaColor ink) {
            var points = new Vector2[34];
            points[0] = sweep >= Math.Tau ? center + new Vector2(radii.X, 0) : center;
            for (int i = 0; i <= 32; i++)
                points[i + 1] = center + (radii * new Vector2((float)Math.Cos(start + (sweep * i / 32)), (float)Math.Sin(start + (sweep * i / 32))));
            FillPolygon(points, ink);
        }

        public void StrokeLine(Vector2 start, Vector2 finish, in GeometryStroke stroke) => Stroke(Vector2.Min(start, finish), Vector2.Max(start, finish), stroke);

        public void StrokePolyline(scoped ReadOnlySpan<Vector2> points, bool closed, in GeometryStroke stroke) {
            (Vector2 min, Vector2 max) = Bounds(points);
            Stroke(min, max, stroke);
            if (stroke.Join == StrokeJoin.Miter && stroke.Ink.Alpha > PixelChart.Quiet.Alpha)
                Miters(points, closed, stroke.Width);
        }

        // A sharp corner of a miter join reaches further than half the stroke: by as much over the sine of half its angle, up to four times.
        private void Miters(scoped ReadOnlySpan<Vector2> points, bool closed, float width) {
            for (int i = closed ? 0 : 1; i < points.Length - (closed ? 0 : 1); i++) {
                Vector2 a = points[(i + points.Length - 1) % points.Length], at = points[i], b = points[(i + 1) % points.Length];
                if (a == at || b == at)
                    continue;
                Vector2 bisector = Vector2.Normalize(at - a) + Vector2.Normalize(at - b);
                float sine = MathF.Sqrt(MathF.Max(0, (1 - Vector2.Dot(Vector2.Normalize(a - at), Vector2.Normalize(b - at))) / 2));
                if (bisector.Length() < 0.01f || sine < 0.25f)
                    continue;
                Vector2 tip = at + (Vector2.Normalize(bisector) * (width / 2 / sine));
                Inside(tip, tip, "a corner");
            }
        }

        // The curves drawn here bend within their ends' box, or their control points are on the canvas too.
        public void StrokeBezier(scoped ReadOnlySpan<Vector2> points, in GeometryStroke stroke) => StrokePolyline(points, false, stroke);
        public void StrokeEllipse(Vector2 center, Vector2 radii, in GeometryStroke stroke) => Stroke(center - radii, center + radii, stroke);
        public void StrokeRoundedRectangle(float left, float top, float right, float bottom, float radius, in GeometryStroke stroke) => Stroke(new(left, top), new(right, bottom), stroke);

        public void StrokeArc(Vector2 center, Vector2 radii, double start, double sweep, in GeometryStroke stroke) {
            var points = new Vector2[33];
            for (int i = 0; i <= 32; i++)
                points[i] = center + (radii * new Vector2((float)Math.Cos(start + (sweep * i / 32)), (float)Math.Sin(start + (sweep * i / 32))));
            StrokePolyline(points, false, stroke);
        }

        public void ClearRectangle(float left, float top, float right, float bottom, int background) {
        }

        public void DrawText(in GeometryText text) {
        }

        public void DrawLabel(in GeometryLabel label) {
            if (string.IsNullOrWhiteSpace(label.Value))
                return;
            Vector2 at = new(label.Left + (label.Width / 2), label.Y);
            int from = page, to = page;
            foreach ((Vector2 Min, Vector2 Max, Func<Vector2, bool> Holds, RgbaColor From, RgbaColor To) fill in _fills) {
                if (Vector2.Clamp(at, fill.Min, fill.Max) == at && fill.Holds(at))
                    (from, to) = (ThemeVariables.Mix(fill.From.Rgb, from, fill.From.Alpha / 255.0), ThemeVariables.Mix(fill.To.Rgb, to, fill.To.Alpha / 255.0));
            }
            double contrast = Math.Min(PixelChart.ContrastRatio(label.Color.Rgb, from), PixelChart.ContrastRatio(label.Color.Rgb, to));
            if (contrast < 4.45)
                Faults.Add(FormattableString.Invariant($"'{label.Value}' in #{label.Color:x6} on #{from:x6}/#{to:x6} has {contrast:0.0}:1"));
        }

        // One line around it, or several that reach all its sides, as a slice's two edges and its arc do.
        private bool Outlined(Vector2 min, Vector2 max) {
            Vector2 low = max, high = min, slack = new(2.5f);
            foreach ((Vector2 from, Vector2 to) in _outlines) {
                if (Vector2.Clamp(from, min - slack, max + slack) == from && Vector2.Clamp(to, min - slack, max + slack) == to)
                    (low, high) = (Vector2.Min(low, from), Vector2.Max(high, to));
            }

            return Vector2.Distance(low, min) < 4 && Vector2.Distance(high, max) < 4;
        }

        public void EndFrame() {
            foreach ((Vector2 min, Vector2 max, _, RgbaColor from, RgbaColor to) in _fills) {
                // Bands, tracks and backings are to be faint, and a cell of a map is as strong as its value.
                if ((Ground is { } large && max.X - min.X >= large.X && max.Y - min.Y >= large.Y) || !from.IsOpaque || !to.IsOpaque || from.Rgb == page)
                    continue;
                double contrast = Math.Min(PixelChart.ContrastRatio(from.Rgb, page), PixelChart.ContrastRatio(to.Rgb, page));
                if (contrast < 2.95 && !Outlined(min, max))
                    Faults.Add(FormattableString.Invariant($"a fill of #{from.Rgb:x6} at {min} {max} has {contrast:0.0}:1 and no outline"));
            }
        }
    }
}
