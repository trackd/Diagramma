using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Diagramma.Charts;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Charts;

/// <summary>The chart engine: data, axes, every kind's geometry, sizes and hovering.</summary>
[Collection(SerialImaging.Name)]
public sealed class ChartTests {
    private static readonly RasterOptions s_raster = new();

    private static ChartModel Model(PlotKind kind, params double[] values) {
        var model = new ChartModel();
        model.Plots.Add(new ChartSeries(ChartData.From(values), kind, "s") {
            Lower = kind == PlotKind.ErrorBars ? values.Select(static v => v - 1).ToArray() : default,
            Upper = kind == PlotKind.ErrorBars ? values.Select(static v => v + 1).ToArray() : default,
        });
        return model;
    }

    private static ChartModel Categories(ChartStacking stacking, params double[][] series) {
        var model = new ChartModel { Stacking = stacking };
        model.XAxis.Scale = ChartScale.Category;
        foreach (double[] values in series)
            model.Plots.Add(new ChartSeries(ChartData.From(values), PlotKind.Bars));
        return model;
    }

    private static string Svg(ChartView view) {
        string svg = SvgEncoder.EncodeToString(view.Scene, s_raster);
        Assert.NotNull(XDocument.Parse(svg).Root);
        Assert.DoesNotContain("NaN", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("Infinity", svg, StringComparison.Ordinal);
        return svg;
    }

    private static List<string> Labels(ChartView view) => [.. XDocument.Parse(Svg(view)).Descendants().Where(static e => e.Name.LocalName == "text").Select(static e => e.Value)];

    public static TheoryData<string> Kinds() => [.. Enum.GetValues<PlotKind>().Where(static kind => kind is not (PlotKind.Heatmap or PlotKind.Marimekko or PlotKind.Kagi)).Select(static kind => kind.ToString())];

    // ----- drawing

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EveryKind_IsDrawn_BothWays_AtEverySize(string kindCase) {
        var kind = Enum.Parse<PlotKind>(kindCase);
        foreach (bool horizontal in new[] { false, true }) {
            foreach ((int width, int height) in new[] { (0, 0), (600, 200), (120, 60), (40, 20), (8, 8), (1, 1), (600, 0), (0, 200) }) {
                ChartModel model = Model(kind, 3, 1, double.NaN, 4, 1.5, kind == PlotKind.Pie ? 2 : -2, 6);
                (model.Title, model.Horizontal, model.XAxis.Title, model.YAxis.Title) = ("Title", horizontal, "X", "Y");
                ChartView view = model.Arrange(new ChartSettings { Width = width, Height = height });
                Svg(view);
                (int w, int h) = view.Scene.GetSize(s_raster);
                Assert.True((width == 0 || w == width) && (height == 0 || h == height), $"{w}x{h} instead of {width}x{height}");
                (Vector2 min, Vector2 max) = view.Plot;
                Assert.True(max.X > min.X && max.Y > min.Y);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EveryKind_TakesNothing_AndOnlyGaps_AndExtremes(string kindCase) {
        var kind = Enum.Parse<PlotKind>(kindCase);
        foreach (double[] values in new double[][] { [], [double.NaN], [double.NaN, double.NaN], [5], [0], [double.PositiveInfinity, 1], [-1e300, 1e300], [double.MaxValue], [1e-300, 2e-300], [1e15, 1e15 + 1] })
            Svg(Model(kind, kind == PlotKind.Pie ? [.. values.Select(Math.Abs)] : values).Arrange(new ChartSettings { Width = 300, Height = 200 }));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EveryKind_StaysInItsPlot(string kindCase) {
        var kind = Enum.Parse<PlotKind>(kindCase);
        ChartModel model = Model(kind, kind == PlotKind.Pie ? 50 : -50, 80, 20, 300, kind == PlotKind.Pie ? 90 : -90, 40, 1000);
        (model.YAxis.Minimum, model.YAxis.Maximum, model.ShowAxes, model.ShowLegend) = (0, 100, false, false);
        ChartView view = model.Arrange(new ChartSettings { Width = 200, Height = 120, Margin = 30 });
        var raster = new RgbaRaster();
        view.Scene.Rasterize(raster, new RasterOptions { Background = 0 });
        (Vector2 min, Vector2 max) = view.Plot;
        for (int y = 0; y < raster.Height; y++) {
            for (int x = 0; x < raster.Width; x++) {
                int at = ((y * raster.Width) + x) * 4;
                bool ink = (raster.Pixels.Span[at] | raster.Pixels.Span[at + 1] | raster.Pixels.Span[at + 2]) != 0;
                // A marker or a line's width may reach past the edge, no more.
                Assert.False(ink && (x < min.X - 5 || x > max.X + 5 || y < min.Y - 5 || y > max.Y + 5), $"ink at {x},{y}, outside {min}..{max}");
            }
        }
    }

    [Fact]
    public void Text_IsInsideTheImage() {
        foreach (int width in new[] { 80, 160, 300, 700 }) {
            ChartModel model = Model(PlotKind.Line, 1, 2, 3);
            (model.XAxis.Minimum, model.XAxis.Maximum) = (0, 123456);
            ChartView view = model.Arrange(new ChartSettings { Width = width, Height = 200 });
            foreach (XElement text in XDocument.Parse(Svg(view)).Descendants().Where(static e => e.Name.LocalName == "text"))
                Assert.InRange(double.Parse(text.Attribute("x")!.Value, CultureInfo.InvariantCulture), 0, width);
        }
    }

    [Fact]
    public void SmallCharts_GiveUpTheLegend_ThenTheTitle_ThenTheAxes() {
        ChartModel model = Model(PlotKind.Line, 1, 2, 3);
        (model.Title, model.Plots[0].Name) = ("Title", "Name");
        model.Plots.Add(new ChartSeries(ChartData.From(new double[] { 2, 3, 1 }), PlotKind.Line, "Other"));
        string Shown(int height) {
            List<string> labels = Labels(model.Arrange(new ChartSettings { Width = 300, Height = height }));
            return (labels.Contains("Name") ? "L" : "") + (labels.Contains("Title") ? "T" : "") + (labels.Any(static label => char.IsDigit(label[0])) ? "A" : "");
        }
        Assert.Equal("LTA", Shown(200));
        string[] steps = [.. Enumerable.Range(0, 100).Select(i => Shown(200 - (i * 2))).Distinct()];
        Assert.Equal(["LTA", "TA", "A", "T", ""], steps.Append("T").Distinct().OrderBy(static s => s switch { "LTA" => 0, "TA" => 1, "A" => 2, "T" => 3, _ => 4 }));
    }

    [Fact]
    public void Legends_SayWhatTheTitleDoesNot() {
        ChartModel model = Model(PlotKind.Line, 1, 2, 3);
        model.Plots[0].Name = "Name";
        Assert.Contains("Name", Labels(model.Arrange()));
        model.Title = "Title";
        Assert.DoesNotContain("Name", Labels(model.Arrange()));
        model.Plots.Add(new ChartSeries(ChartData.From(new double[] { 2, 3, 1 }), PlotKind.Line, "Other"));
        ChartView wide = model.Arrange(new ChartSettings { Width = 640, Height = 400 }), narrow = model.Arrange(new ChartSettings { Width = 240, Height = 400 });
        Assert.All(wide.Texts.Labels.Where(static l => l.Value is "Name" or "Other"), l => Assert.True(l.Left > wide.Plot.Max.X));
        Assert.All(narrow.Texts.Labels.Where(static l => l.Value is "Name" or "Other"), l => Assert.True(l.Y > narrow.Plot.Max.Y));
        Assert.Equal(["42"], Labels(new ChartModel { Plots = { new ChartSeries(ChartData.From(new double[] { 42 }), PlotKind.Gauge) } }.Arrange()));
    }

    [Fact]
    public void Colors_AreTheSeriesOwn_ThenThePalettes() {
        ChartModel model = Categories(ChartStacking.None, [1], [2]);
        model.Plots[1].Color = 0x123456;
        Assert.Contains("#4c78a8", Svg(model.Arrange()), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("#123456", Svg(model.Arrange()), StringComparison.OrdinalIgnoreCase);
        string themed = Svg(model.Arrange(new ChartSettings { Theme = DiagramTheme.ClassicDark }));
        Assert.Contains("#3498db", themed, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("#333333", themed, StringComparison.OrdinalIgnoreCase);
        // Hiding a series does not recolor the others.
        ChartModel hidden = Categories(ChartStacking.None, [1], [2]);
        hidden.Plots[0].Visible = false;
        Assert.Contains("#f58518", Svg(hidden.Arrange()), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("#4c78a8", Svg(hidden.Arrange()), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ManyPoints_AreThinnedToWhatCanBeSeen() {
        double[] values = [.. Enumerable.Range(0, 100_000).Select(static i => Math.Sin(i / 50.0))];
        values[54_321] = 40;
        values[76_543] = -40;
        ChartModel model = Model(PlotKind.Line, values);
        ChartView view = model.Arrange(new ChartSettings { Width = 400, Height = 200 });
        string svg = Svg(view);
        Assert.InRange(svg.Length, 1000, 60_000);
        // The lone extremes are still there.
        var raster = new RgbaRaster();
        view.Scene.Rasterize(raster, new RasterOptions { Background = 0 });
        foreach (double value in new[] { 33.0, -33.0 }) {
            (Vector2 min, Vector2 max) = view.Plot;
            int y = (int)(max.Y - ((value - view.YRange.Minimum) / (view.YRange.Maximum - view.YRange.Minimum) * (max.Y - min.Y)));
            int found = 0;
            for (int x = (int)min.X + 2; x < max.X - 2; x++)
                found += raster.Pixels.Span[(((y * raster.Width) + x) * 4) + 2] > 60 ? 1 : 0;
            Assert.InRange(found, 1, 12);
        }
    }

    // ----- what is wrong is said

    [Fact]
    public void WhatDoesNotFit_IsRefused() {
        Assert.Throws<ArgumentException>(() => ChartData.From(new double[2], new double[3]));
        Refused(Model((PlotKind)99, 1));
        ChartModel mixed = Model(PlotKind.Histogram, 1);
        mixed.Plots.Add(new ChartSeries(ChartData.From(new double[] { 1 })));
        Refused(mixed);
        ChartModel bounds = Model(PlotKind.Line, 1);
        (bounds.YAxis.Minimum, bounds.YAxis.Maximum) = (5, 5);
        Refused(bounds);
        (bounds.YAxis.Minimum, bounds.YAxis.Maximum) = (6, 5);
        Refused(bounds);
        ChartModel logarithm = Model(PlotKind.Line, 1);
        (logarithm.YAxis.Scale, logarithm.YAxis.Minimum) = (ChartScale.Logarithmic, 0);
        Refused(logarithm);
        Refused(Categories(ChartStacking.Percent, [1], [-1]));
        ChartModel areas = Model(PlotKind.Area, 1, -1);
        areas.Stacking = ChartStacking.Stacked;
        Refused(areas);
        ChartModel brackets = Model(PlotKind.ErrorBars, 1, 2);
        brackets.Plots[0].Lower = new double[1];
        Refused(brackets);
        ChartModel bins = Model(PlotKind.Histogram, 1);
        bins.Bins = 0;
        Refused(bins);
        Assert.Throws<ArgumentOutOfRangeException>(() => Model(PlotKind.Line, 1).Arrange(new ChartSettings { Width = -1 }));

        static void Refused(ChartModel model) => Assert.NotEmpty(Assert.Throws<InvalidOperationException>(() => model.Arrange()).Message);
    }

    // ----- axes

    [Theory]
    [InlineData(0, 97, "0", "100")]
    [InlineData(0, 7, "0", "7")]
    [InlineData(-3, 12, "-4", "12")]
    [InlineData(1000, 1100, "1000", "1100")]
    public void NiceEnds_AreTicks(double low, double high, string first, string last) {
        ChartModel model = Model(PlotKind.Line, low, high);
        (model.ShowLegend, model.XAxis.Ticks) = (false, []);
        List<string> labels = Labels(model.Arrange());
        Assert.Contains(first, labels);
        Assert.Contains(last, labels);
    }

    [Fact]
    public void BarsStartAtZero_AndLinesNeedNot() {
        Assert.Equal(0, Model(PlotKind.Bars, 50, 60).Arrange().YRange.Minimum);
        Assert.Equal(0, Model(PlotKind.Area, 50, 60).Arrange().YRange.Minimum);
        Assert.Equal(50, Model(PlotKind.Line, 50, 60).Arrange().YRange.Minimum);
    }

    [Fact]
    public void SetEnds_AreKept() {
        ChartModel model = Model(PlotKind.Line, 3, 8);
        (model.YAxis.Minimum, model.YAxis.Maximum, model.XAxis.Minimum, model.XAxis.Maximum) = (-7, 33, -1, 4);
        Assert.Equal((-7, 33), model.Arrange().YRange);
        Assert.Equal((-1, 4), model.Arrange().XRange);
        (model.YAxis.Minimum, model.YAxis.Maximum) = (100, null);
        Assert.True(model.Arrange().YRange is (100, > 100));
        (model.YAxis.Minimum, model.YAxis.Maximum) = (null, -100);
        Assert.True(model.Arrange().YRange is ( < -100, -100));
    }

    [Fact]
    public void Logarithms() {
        ChartModel model = Model(PlotKind.Line, 1, 10, 0, -5, 1000);
        (model.YAxis.Scale, model.ShowLegend, model.XAxis.Ticks) = (ChartScale.Logarithmic, false, []);
        ChartView view = model.Arrange();
        Assert.Equal((1, 1000), view.YRange);
        Assert.Equal(["1000", "100", "10", "1"], Labels(view).OrderByDescending(double.Parse));
        // Values it cannot show are gaps.
        Assert.Equal(1, view.HitTest(view.HitTest(Where(view, 1, 10))!.Value.Position)!.Value.Index);
        Assert.Null(view.HitTest(Where(view, 2, 1)));
        Assert.Equal(10, view.ToData(Where(view, 1, 10))!.Value.Y, 4);
    }

    [Fact]
    public void Units_Formats_AndOwnTicks() {
        ChartModel model = Model(PlotKind.Line, 0, 100);
        (model.YAxis.Unit, model.YAxis.Format, model.XAxis.Ticks, model.ShowLegend) = ("%", "F0", [(0, "start"), (1, "end"), (5, "outside")], false);
        List<string> labels = Labels(model.Arrange());
        Assert.Contains("100 %", labels);
        Assert.Contains("start", labels);
        Assert.Contains("end", labels);
        Assert.DoesNotContain("outside", labels);
    }

    [Fact]
    public void Culture_IsTheHosts_OrElseInvariant() {
        CultureInfo before = CultureInfo.CurrentCulture;
        try {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");
            double start = TimeSeries.ToSeconds(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
            var model = new ChartModel { ShowLegend = false };
            (model.XAxis.Scale, model.YAxis.Format) = (ChartScale.Time, "0.0");
            model.Plots.Add(new ChartSeries(ChartData.From(new double[] { start, start + (86400 * 300) }, new double[] { 1, 2 })));
            CultureInfo custom = Diagramma.Tests.Mermaid.DisplayCultureTests.Custom();
            List<string> chosen = Labels(model.Arrange(new ChartSettings { Width = 700, Height = 200, Culture = custom }));
            Assert.Contains(chosen, label => label.Contains("Ja! 2027", StringComparison.Ordinal));
            Assert.Contains(chosen, label => label.Length == 3 && label[1] == '\u066B');
            List<string> invariant = Labels(model.Arrange(new ChartSettings { Width = 700, Height = 200 }));
            Assert.Contains(invariant, label => label.Contains("Jan 2027", StringComparison.Ordinal));
            Assert.Contains(invariant, label => label.Length == 3 && label[1] == '.');
        }
        finally {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Theory]
    [InlineData(20, "sv-SE", "12:00:05")]
    [InlineData(1200, "sv-SE", "12:05")]
    [InlineData(1200, "en-US", "12:05 PM")]
    [InlineData(86400 * 6, "sv-SE", "02")]
    [InlineData(86400 * 300, "sv-SE", "jan. 2027")]
    [InlineData(86400.0 * 366 * 9, "sv-SE", "2030")]
    public void Times_AreLabeledInTheCulture_AsTheirStepsNeed(double seconds, string culture, string expected) {
        double start = TimeSeries.ToSeconds(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
        var model = new ChartModel { ShowLegend = false };
        (model.XAxis.Scale, model.YAxis.Ticks) = (ChartScale.Time, []);
        model.Plots.Add(new ChartSeries(ChartData.From(new double[] { start, start + seconds }, new double[] { 1, 2 })));
        List<string> labels = Labels(model.Arrange(new ChartSettings { Width = 700, Height = 200, Culture = CultureInfo.GetCultureInfo(culture) }));
        Assert.Contains(labels, label => label.Replace('\u202F', ' ').Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void Times_AreInUtc_UnlessTheHostGivesAZone() {
        double noon = TimeSeries.ToSeconds(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
        var model = new ChartModel();
        model.XAxis.Scale = ChartScale.Time;
        model.Plots.Add(new ChartSeries(ChartData.From(new double[] { noon, noon + 1200 }, new double[] { 1, 2 })));
        Assert.Equal("12:00:00", model.Arrange().DescribeX(new ChartHit(0, 0, noon, 1, default)));
        TimeZoneInfo zone = TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(5), "test", "test");
        Assert.Equal("17:00:00", model.Arrange(new ChartOptions { TimeZone = zone }).DescribeX(new ChartHit(0, 0, noon, 1, default)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bars_AreAtLeastAPixelWide(bool horizontal) {
        var model = new ChartModel { Horizontal = horizontal };
        model.Plots.Add(new ChartSeries(ChartData.From(new[] { 0, 0.000001, 100 }, new double[] { 3, 5, 4 }), PlotKind.Bars));
        model.Plots.Add(new ChartSeries(ChartData.From(new[] { 0, 0.000001, 100 }, new double[] { 2, 6, 1 }), PlotKind.Bars));
        ChartView view = model.Arrange(new ChartSettings { Width = 480, Height = 320 });
        (Vector2 min, Vector2 max) = view.Plot;
        for (int s = 0; s < 2; s++) {
            for (int i = 0; i < 3; i++) {
                (Vector2 from, Vector2 to) = view.BarAt(s, i);
                Vector2 size = to - from;
                Assert.True((horizontal ? size.Y : size.X) >= 0.99f && (horizontal ? size.X : size.Y) > 1, $"{s}/{i}: {size}");
                Assert.True(from.X >= min.X - 0.01f && from.Y >= min.Y - 0.01f && to.X <= max.X + 0.01f && to.Y <= max.Y + 0.01f, $"{s}/{i}: {from} {to}");
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHostsTicks_WidenTheAxisOfTheValues(bool horizontal) {
        ChartModel model = Model(PlotKind.Line, 25, 50, 70);
        model.Horizontal = horizontal;
        model.YAxis.Ticks = [(20, "low"), (50, "middle"), (80, "high")];
        model.XAxis.Ticks = [(0, "first"), (1, "at"), (2, "last")];
        ChartView view = model.Arrange(new ChartSettings { Width = 500, Height = 300 });
        Assert.Equal(((20, 80), (0, 2)), (view.YRange, view.XRange));
        string svg = Svg(view);
        Assert.All(["low", "middle", "high", "first", "at", "last"], label => Assert.Contains(">" + label + "<", svg, StringComparison.Ordinal));
        // An end that is set stays.
        model.YAxis.Maximum = 60;
        Assert.Equal((20, 60), model.Arrange().YRange);
    }

    [Fact]
    public void WeeklyTicks_AreMondays_InTheAxissZone() {
        var zone = TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(5), "test", "test");
        double start = TimeSeries.ToSeconds(new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero));
        var axis = new ChartAxis { Scale = ChartScale.Time };
        var scale = new AxisScale(axis) { Zone = zone };
        scale.Fit(start, start + (86400 * 60), 0, 8);
        List<(double Value, string Label)> ticks = [];
        scale.Ticks(10, ticks, null);
        Assert.InRange(ticks.Count, 7, 10);
        Assert.All(ticks, tick => {
            DateTimeOffset local = TimeSeries.ToTime(tick.Value).ToOffset(TimeSpan.FromHours(5));
            Assert.Equal((DayOfWeek.Monday, TimeSpan.Zero), (local.DayOfWeek, local.TimeOfDay));
        });
    }

    [Fact]
    public void TimeTicks_SurviveEveryRange() {
        double start = TimeSeries.ToSeconds(new DateTimeOffset(2026, 3, 1, 5, 17, 3, TimeSpan.Zero));
        for (double range = 0.001; range < 86400.0 * 366 * 7000; range *= 1.7) {
            var scale = new AxisScale(new ChartAxis { Scale = ChartScale.Time });
            scale.Fit(start, start + range, 0, 8);
            List<(double Value, string Label)> ticks = [];
            scale.Ticks(8, ticks, null);
            Assert.InRange(ticks.Count, 1, 17);
            Assert.All(ticks, tick => Assert.InRange(tick.Value, start - 1e-4, start + range + 1e-3));
            Assert.Equal(ticks.Count, ticks.Select(static tick => tick.Value).Distinct().Count());
        }
    }

    // ----- stacking and statistics

    private static Vector2 Where(ChartView view, double x, double y) {
        (Vector2 min, Vector2 max) = view.Plot;
        double fx = (x - view.XRange.Minimum) / (view.XRange.Maximum - view.XRange.Minimum);
        if (view.Model.Look is null)
            fx = view.XPadding + (fx * (1 - (2 * view.XPadding)));
        double fy = view.Model.YAxis.Scale == ChartScale.Logarithmic
            ? Math.Log(y / view.YRange.Minimum) / Math.Log(view.YRange.Maximum / view.YRange.Minimum)
            : (y - view.YRange.Minimum) / (view.YRange.Maximum - view.YRange.Minimum);
        return view.Model.Horizontal
            ? new(float.Lerp(min.X, max.X, (float)fy), float.Lerp(min.Y, max.Y, (float)fx))
            : new(float.Lerp(min.X, max.X, (float)fx), float.Lerp(max.Y, min.Y, (float)fy));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StackedBars_StandOnEachOther(bool horizontal) {
        ChartModel model = Categories(ChartStacking.Stacked, [2, -1], [3, -2], [4, 5]);
        model.Horizontal = horizontal;
        ChartView view = model.Arrange();
        Assert.Equal((-4, 10), (Math.Floor(view.YRange.Minimum), view.YRange.Maximum));
        foreach ((double y, int category, int series) in new[] { (1.0, 0, 0), (3, 0, 1), (7, 0, 2), (-0.5, 1, 0), (-2, 1, 1), (2, 1, 2) }) {
            ChartHit hit = view.HitTest(Where(view, category, y))!.Value;
            Assert.Equal((series, category), (hit.Series, hit.Index));
        }
        Assert.Null(view.HitTest(Where(view, 0, 9.6)));
    }

    [Fact]
    public void Percentages_AddUpToAHundred() {
        ChartView view = Categories(ChartStacking.Percent, [1, 0], [3, 0]).Arrange();
        Assert.Equal((0, 100), view.YRange);
        Assert.Equal(0, view.HitTest(Where(view, 0, 24))!.Value.Series);
        Assert.Equal(1, view.HitTest(Where(view, 0, 26))!.Value.Series);
        // The value is the data's, not the percentage.
        Assert.Equal(3, view.HitTest(Where(view, 0, 26))!.Value.Y);
        Assert.Null(view.HitTest(Where(view, 1, 50)));
    }

    [Fact]
    public void GroupedBars_StandSideBySide() {
        ChartView view = Categories(ChartStacking.None, [5, 5], [5, 5]).Arrange();
        Assert.Equal(0, view.HitTest(Where(view, 0 - 0.2, 2))!.Value.Series);
        Assert.Equal(1, view.HitTest(Where(view, 0 + 0.2, 2))!.Value.Series);
        Assert.Null(view.HitTest(Where(view, 0.5, 2)));
    }

    [Fact]
    public void Histograms_CountEveryValueOnce() {
        double[] values = [.. Enumerable.Range(0, 1000).Select(static i => (i * 37 % 1000) / 10.0)];
        foreach (int bins in new[] { 1, 7, 10, 100 }) {
            ChartModel model = Model(PlotKind.Histogram, values);
            model.Bins = bins;
            ChartView view = model.Arrange();
            double total = 0;
            for (int i = 0; i < bins; i++) {
                var hits = new ChartHit[1];
                Assert.Equal(1, view.NearestAt(view.XRange.Minimum + ((view.XRange.Maximum - view.XRange.Minimum) * (i + 0.5) / bins), hits));
                Assert.Equal(i, hits[0].Index);
                Assert.Equal(view.XRange.Minimum + ((view.XRange.Maximum - view.XRange.Minimum) * i / bins), hits[0].X, 6);
                total += hits[0].Y;
            }
            Assert.Equal(1000, total);
        }
    }

    [Fact]
    public void Quartiles() {
        BoxSummary box = ChartStatistics.Summarize([1, 2, 3, 4, 5, 6, 7, 8, 100]);
        Assert.Equal((3, 5, 7, 1, 8), (box.FirstQuartile, box.Median, box.ThirdQuartile, box.LowerWhisker, box.UpperWhisker));
        Assert.Equal(new BoxSummary(4, 4, 4, 4, 4), ChartStatistics.Summarize([4]));
        ChartModel model = Model(PlotKind.BoxPlot, 8, 1, 5, 2, 100, 3, 7, 4, 6);
        ChartHit hit = model.Arrange().HitTest(Where(model.Arrange(), 0, 4))!.Value;
        Assert.Equal((0, 5), (hit.Series, hit.Y));
    }

    // ----- hovering

    [Theory]
    [InlineData(PlotKind.Line)]
    [InlineData(PlotKind.Area)]
    [InlineData(PlotKind.Step)]
    [InlineData(PlotKind.Scatter)]
    [InlineData(PlotKind.Stem)]
    [InlineData(PlotKind.ErrorBars)]
    public void HitTest_FindsThePointUnderThePointer(object kindCase) {
        var kind = (PlotKind)kindCase;
        foreach (bool horizontal in new[] { false, true }) {
            ChartModel model = Model(kind, 3, 8, double.NaN, 5);
            model.Horizontal = horizontal;
            ChartView view = model.Arrange();
            foreach ((int index, double value) in new[] { (0, 3.0), (1, 8), (3, 5) }) {
                Vector2 at = Where(view, index, value);
                ChartHit hit = view.HitTest(at + new Vector2(5, -4))!.Value;
                Assert.Equal((0, index, index, value), (hit.Series, hit.Index, hit.X, hit.Y));
                Assert.Equal(at.X, hit.Position.X, 0.1f);
                Assert.Equal(at.Y, hit.Position.Y, 0.1f);
            }
            Assert.Null(view.HitTest(Where(view, 2, 6)));
            Assert.Null(view.HitTest(new Vector2(-100, -100)));
        }
    }

    [Fact]
    public void Hits_AreFoundByTerminalCell() {
        ChartView view = Model(PlotKind.Line, 3, 8, 5).Arrange(new ChartSettings { Width = 600, Height = 300 });
        var options = new RasterOptions { CellWidth = 10, CellHeight = 20, Scale = 2 };
        Vector2 at = Where(view, 1, 8);
        Assert.Equal(1, view.HitTestCell((int)(at.X / 10), (int)(at.Y / 20), options)!.Value.Index);
        Assert.Null(view.HitTestCell(59, 14, options));
    }

    [Fact]
    public void ToData_IsTheWayBack() {
        foreach (bool horizontal in new[] { false, true }) {
            ChartModel model = Model(PlotKind.Line, 3, 8, 5);
            model.Horizontal = horizontal;
            ChartView view = model.Arrange();
            (double x, double y) = view.ToData(Where(view, 1.25, 6.5))!.Value;
            Assert.Equal(1.25, x, 0.01);
            Assert.Equal(6.5, y, 0.02);
            Assert.Null(view.ToData(new Vector2(-1, -1)));
        }
    }

    [Fact]
    public void NearestAt_GivesEachVisibleSeries() {
        ChartModel model = Model(PlotKind.Line, 1, 2, double.NaN, 4);
        model.Plots.Add(new ChartSeries(ChartData.From(new double[] { 10, 20, 30, 40 })));
        model.Plots.Add(new ChartSeries(ChartData.From(new double[] { 0, 0, 0, 0 })) { Visible = false });
        ChartView view = model.Arrange();
        var hits = new ChartHit[4];
        Assert.Equal(2, view.NearestAt(2.2, hits));
        // Past the gap to the next value there is.
        Assert.Equal((0, 3, 4.0), (hits[0].Series, hits[0].Index, hits[0].Y));
        Assert.Equal((1, 2, 30.0), (hits[1].Series, hits[1].Index, hits[1].Y));
        Assert.Equal(1, view.NearestAt(2.2, hits.AsSpan(0, 1)));
    }

    [Fact]
    public void Hits_AreDescribedAsTheAxisWould() {
        ChartModel model = Categories(ChartStacking.None, [12.5]);
        (model.XAxis.Categories, model.YAxis.Unit) = (["January"], "ms");
        ChartView view = model.Arrange();
        ChartHit hit = view.HitTest(Where(view, 0, 5))!.Value;
        Assert.Equal(("January", "12.5 ms"), (view.DescribeX(hit), view.DescribeY(hit)));
    }

    [Fact]
    public void Highlights_AndCrosshairs_AreDrawn_AndBadOnesIgnored() {
        foreach (PlotKind kind in Enum.GetValues<PlotKind>().Where(static kind => kind is not (PlotKind.Heatmap or PlotKind.Marimekko or PlotKind.Kagi))) {
            ChartModel model = Model(kind, 1, 2, 3);
            string plain = Svg(model.Arrange());
            Assert.NotEqual(plain, Svg(model.Arrange(new ChartSettings { Highlight = (0, 0) })));
            Assert.Equal(plain, Svg(model.Arrange(new ChartSettings { Highlight = (4, 0) })));
            Assert.Equal(plain, Svg(model.Arrange(new ChartSettings { Highlight = (0, 999) })));
            if (kind is < PlotKind.Pie or PlotKind.Waterfall)
                Assert.NotEqual(plain, Svg(model.Arrange(new ChartSettings { Crosshair = kind == PlotKind.BoxPlot ? 0 : 1.5 })));
            Assert.Equal(plain, Svg(model.Arrange(new ChartSettings { Crosshair = 1e9 })));
        }
    }

    [Fact]
    public void Hovering_AllocatesNothing() {
        ChartView view = Categories(ChartStacking.Stacked, [2, 1, 5], [3, 2, 1]).Arrange();
        ChartView line = Model(PlotKind.Line, [.. Enumerable.Range(0, 500).Select(static i => (double)(i % 17))]).Arrange();
        var hits = new ChartHit[4];
        Assert.Equal(0, Allocations.Measure(() => {
            view.HitTest(new Vector2(100, 100));
            line.HitTest(new Vector2(100, 100));
            line.HitTestCell(10, 5, s_raster);
            line.NearestAt(7, hits);
            line.ToData(new Vector2(100, 100));
        }));
    }

    // ----- Mermaid's charts are these charts

    [Fact]
    public void Xychart_IsAChart_ThatCanBeHovered() {
        PixelScene scene = MermaidDiagram.Arrange("xychart\nx-axis [jan, feb]\nbar \"Sales\" [5, 9]\nline [4, 8]");
        ChartView view = scene.Chart!;
        Assert.Same(scene, view.Scene);
        Assert.Equal((4d, 9d), view.YRange);
        ChartHit hit = view.HitTest(Where(view, 1, 6))!.Value;
        Assert.Equal((0, 1, 9.0, "feb"), (hit.Series, hit.Index, hit.Y, view.DescribeX(hit)));
        Assert.Equal("Sales", view.Model.Plots[hit.Series].Name);
        Assert.Null(MermaidDiagram.Arrange("flowchart TD\nA --> B").Chart);
    }
}
