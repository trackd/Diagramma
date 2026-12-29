using System.Numerics;
using Diagramma.Charts;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Rendering;

namespace Diagramma.Tests.Charts;

/// <summary>The charts as a host sees them, by public names alone.</summary>
public class PublicChartTests {
    private static readonly ChartOptions s_sized = new() { Width = 480, Height = 300 };
    private static readonly DateTimeOffset s_noon = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);

    public static TheoryData<ChartKind> Kinds => [.. Enum.GetValues<ChartKind>()];

    private static string Svg(ChartView view) => new ImageRenderer().RenderSvg(view.Scene);

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EveryKind_IsDrawnInEveryFormat(ChartKind kind) {
        var chart = new ChartModel { Title = "Load" };
        ChartSeries series = chart.Add(kind, "web", [1, 3, 2, 5]);
        Assert.Same(series, Assert.Single(chart.Series));
        string svg = chart.ToSvg(DiagramTheme.Mermaid13, 480, 300);
        Assert.StartsWith("<svg", svg, StringComparison.Ordinal);
        Assert.Contains("Load", svg, StringComparison.Ordinal);
        Assert.Equal(svg, chart.ToSvg(options: s_sized with { Theme = DiagramTheme.Mermaid13 }));
        Assert.Equal("PNG"u8.ToArray(), chart.ToPng(width: 200, height: 100)[1..4]);
        Assert.StartsWith("\eP", chart.ToTerminal(width: 200, height: 100), StringComparison.Ordinal);
        Assert.StartsWith("\e_G", chart.ToTerminal(protocol: ImageProtocol.Kitty), StringComparison.Ordinal);
    }

    [Fact]
    public void ThemeWidthAndHeight_GoBeforeThoseInTheOptions() {
        var chart = new ChartModel();
        chart.Add(ChartKind.Line, null, [1, 2]);
        var options = new ChartOptions { Width = 200, Height = 100, Theme = DiagramTheme.Mermaid13 };
        Assert.Equal(chart.ToSvg(DiagramTheme.Mermaid13Dark, 300, 100), chart.ToSvg(DiagramTheme.Mermaid13Dark, 300, options: options));
        Assert.Equal((200, 100), chart.Arrange(options).Scene.GetSize());
    }

    [Fact]
    public void TheKindOfASeries_CanChange() {
        var chart = new ChartModel();
        ChartSeries series = chart.Add(ChartKind.Line, "web", [1, 3, 2, 5]);
        ChartView view = chart.Arrange(s_sized);
        foreach (ChartKind kind in (ChartKind[])[.. Enum.GetValues<ChartKind>(), ChartKind.Line]) {
            series.Kind = kind;
            Assert.Equal(kind, series.Kind);
            view.Update();
            var same = new ChartModel();
            same.Add(kind, "web", [1, 3, 2, 5]);
            Assert.Equal(Svg(same.Arrange(s_sized)), Svg(view));
        }
    }

    [Fact]
    public void AKindThatDoesNotFit_IsRefusedAndChangesNothing() {
        ChartSeries slice = ChartModel.Pie(["a"], [1], null).Series[0];
        Assert.Null(slice.Kind);
        Assert.Throws<InvalidOperationException>(() => slice.Kind = ChartKind.Bars);
        var chart = new ChartModel();
        ChartSeries placed = chart.Add(ChartKind.Line, null, [1, 2], [3, 4]);
        Assert.Throws<ArgumentException>(() => placed.Kind = ChartKind.Histogram);
        Assert.Throws<ArgumentNullException>(() => placed.Kind = null);
        Assert.Throws<ArgumentOutOfRangeException>(() => placed.Kind = (ChartKind)99);
        Assert.Equal(ChartKind.Line, placed.Kind);
        // Two histograms can be of times and of numbers, but one axis cannot show both.
        var counts = new ChartModel();
        ChartSeries numbers = counts.Add(ChartKind.Histogram, null, [1, 2, 2]), times = counts.Add(ChartKind.Histogram, null, new TimeSeries());
        numbers.Kind = ChartKind.Line;
        Assert.Throws<InvalidOperationException>(() => counts.Arrange());
        Assert.Throws<ArgumentException>(() => times.Kind = ChartKind.Line);
    }

    [Fact]
    public void TheLatestTime_IsThatOfTheNewestSample() {
        var history = new TimeSeries();
        Assert.Null(history.Latest);
        history.Add(s_noon, 1);
        history.Add(s_noon.AddMinutes(5), null);
        history.Add(s_noon.AddMinutes(2), 1);
        Assert.Equal(s_noon.AddMinutes(5), history.Latest);
        history.Clear();
        Assert.Null(history.Latest);
    }

    // ----- hits

    [Theory]
    [MemberData(nameof(Kinds))]
    public void NearestByX_FindsAValueAllOverThePlot(ChartKind kind) {
        foreach (bool horizontal in new[] { false, true }) {
            var chart = new ChartModel { Horizontal = horizontal };
            chart.Add(kind, "a", [1, 2, 3, 9]);
            ChartView view = chart.Arrange(s_sized);
            (Vector2 low, Vector2 high) = view.Plot;
            foreach (float along in new[] { 0.02f, 0.3f, 0.6f, 0.98f }) {
                Vector2 share = horizontal ? new(0.97f, along) : new(along, 0.03f);
                Vector2 position = low + ((high - low) * share);
                ChartHit hit = Assert.NotNull(view.NearestByX(position));
                Assert.Equal(hit, Assert.NotNull(view.NearestByX(Vector2.Clamp(hit.Position + (horizontal ? new Vector2(-1, 0) : new Vector2(0, 1)), low, high))));
                float away = horizontal ? MathF.Abs(hit.Position.Y - position.Y) : MathF.Abs(hit.Position.X - position.X);
                Assert.InRange(away, 0, (horizontal ? high.Y - low.Y : high.X - low.X) / 4);
            }
            Assert.Null(view.NearestByX(new(-5, 100)));
        }
    }

    [Fact]
    public void NearestByX_TakesTheSeriesNearestToThePointer() {
        var chart = new ChartModel();
        chart.Add(ChartKind.Line, "low", [1, 1, 1]);
        chart.Add(ChartKind.Line, "high", [9, 9, 9]);
        chart.Add(ChartKind.Line, "none", []).Visible = false;
        ChartView view = chart.Arrange(s_sized);
        (Vector2 low, Vector2 high) = view.Plot;
        Assert.Equal(0, view.NearestByX(new((low.X + high.X) / 2, high.Y - 2))!.Value.Series);
        Assert.Equal(1, view.NearestByX(new((low.X + high.X) / 2, low.Y + 2))!.Value.Series);
        Assert.Equal(0, ChartModel.Pie(["a", "b"], [1, 1], null).Arrange(s_sized) is var pie ? pie.NearestByX(((pie.Plot.Min + pie.Plot.Max) / 2) + new Vector2(20, 0))!.Value.Index : -1);
    }

    [Theory]
    [InlineData(ChartKind.Line)]
    [InlineData(ChartKind.Area)]
    [InlineData(ChartKind.Step)]
    [InlineData(ChartKind.Scatter)]
    [InlineData(ChartKind.Bars)]
    public void AHit_IsTheSeriesTheIndexAndItsOwnCoordinates(ChartKind kind) {
        var chart = new ChartModel();
        chart.Add(kind, "a", [10, 20, 40], [1, 2, 3]);
        chart.Add(kind, "b", [10, 20, 40], [7, 8, 9]);
        ChartView view = chart.Arrange(s_sized);
        Assert.Equal((1, 2, 40.0, 9.0), Named(Find(view, 1, 2)));
        Assert.Equal((0, 1, 20.0, 2.0), Named(Find(view, 0, 1)));
        ChartHit hit = Find(view, 1, 2);
        Assert.Equal(hit, view.HitTest(hit.Position + (kind == ChartKind.Bars ? new Vector2(0, 1) : default)));
        Assert.Equal("b, 40: 9", view.Describe(hit));
        Assert.Null(view.HitTest(new(-50, -50)));
    }

    [Fact]
    public void AHitOfAStackedBar_HasItsOwnValue() {
        var chart = new ChartModel { Stacking = ChartStacking.Percent };
        chart.XAxis.Categories = ["x", "y"];
        chart.Add(ChartKind.Bars, "a", [1, 2]);
        chart.Add(ChartKind.Bars, "b", [3, 6]);
        ChartView view = chart.Arrange(s_sized);
        Assert.Equal((1, 1, 1.0, 6.0), Named(Find(view, 1, 1)));
        Assert.Equal("b, y: 6", view.Describe(Find(view, 1, 1)));
    }

    [Fact]
    public void AHitOfAHistogram_IsARangeAndItsCount() {
        var chart = new ChartModel();
        chart.Add(ChartKind.Histogram, null, [0, 1, 1, 10]);
        ChartView view = chart.Arrange(s_sized);
        // Four values are in two ranges, from 0 and from 5.
        Assert.Equal((0, 0, 0.0, 3.0), Named(Find(view, 0, 0)));
        Assert.Equal((0, 1, 5.0, 1.0), Named(Find(view, 0, 1)));
    }

    [Fact]
    public void AHitOfAPie_IsASliceAndItsValue() {
        ChartView view = ChartModel.Pie(["Paid", "Open"], [42, 8], "Orders").Arrange(s_sized);
        Assert.Equal((0, 1, 1.0, 8.0), Named(Find(view, 0, 1)));
        Assert.Equal("Paid: 42", view.Describe(Find(view, 0, 0)));
    }

    [Fact]
    public void AHitOnATimeAxis_HasItsTime() {
        var chart = new ChartModel();
        chart.Add(ChartKind.Line, null, [s_noon, s_noon.AddMinutes(5)], [1, 2]);
        ChartView view = chart.Arrange(s_sized);
        ChartHit hit = Find(view, 0, 1);
        Assert.Equal(s_noon.AddMinutes(5), TimeSeries.ToTime(hit.X));
        Assert.Equal("12:05:00: 2", view.Describe(hit));
        view.Update(s_sized with { TimeZone = TimeZoneInfo.CreateCustomTimeZone("x", TimeSpan.FromHours(3), "x", "x") });
        Assert.Equal("15:05:00: 2", view.Describe(hit));
    }

    private static (int, int, double, double) Named(ChartHit hit) => (hit.Series, hit.Index, hit.X, hit.Y);

    /// <summary>A hit found by looking everywhere, as a pointer would.</summary>
    private static ChartHit Find(ChartView view, int series, int index) {
        for (int y = 0; y < 300; y += 2) {
            for (int x = 0; x < 480; x += 2) {
                if (view.HitTest(new(x, y)) is { } hit && hit.Series == series && hit.Index == index)
                    return hit;
            }
        }
        throw new Xunit.Sdk.XunitException($"Nothing finds value {index} of series {series}.");
    }

    // ----- scale by the data

    [Fact]
    public void TheXAxis_FollowsTheData_UnlessItsScaleIsSet() {
        var named = new ChartModel();
        named.XAxis.Categories = ["red", "green"];
        named.Add(ChartKind.Bars, null, [1, 2]);
        Assert.Contains("green", named.ToSvg(), StringComparison.Ordinal);
        named.XAxis.Categories = [];
        Assert.Equal(named.ToSvg(), Same(ChartKind.Bars, [1, 2]).ToSvg());

        var timed = new ChartModel();
        timed.Add(ChartKind.Line, null, [s_noon, s_noon.AddHours(1)], [1, 2]);
        Assert.Contains("12:30", timed.ToSvg(), StringComparison.Ordinal);
        timed.XAxis.Scale = ChartScale.Linear;
        Assert.DoesNotContain("12:30", timed.ToSvg(), StringComparison.Ordinal);

        static ChartModel Same(ChartKind kind, double[] values) {
            var chart = new ChartModel();
            chart.Add(kind, null, values);
            return chart;
        }
    }

    [Fact]
    public void EmptyTexts_AreNone() {
        ChartModel Chart(string? text) {
            var chart = new ChartModel { Title = text };
            (chart.XAxis.Title, chart.YAxis.Title, chart.YAxis.Unit, chart.YAxis.Format) = (text, text, text, text);
            chart.Add(ChartKind.Line, text, [1, 2]).Name = text;
            chart.Add(ChartKind.Line, text, [2, 3]);
            Assert.All(chart.Series, static series => Assert.Null(series.Name));
            return chart;
        }
        Assert.Equal(Chart(null).ToSvg(), Chart("").ToSvg());
    }

    // ----- mistakes

    [Fact]
    public void WrongData_ThrowsWhereItIsGiven() {
        var chart = new ChartModel();
        Says<ArgumentException>("3 for 2", () => chart.Add(ChartKind.Line, null, [1.0, 2, 3], [1, 2]));
        Says<ArgumentException>("1 for 2", () => chart.Add(ChartKind.Line, null, [s_noon], [1, 2]));
        Says<ArgumentException>("histogram", () => chart.Add(ChartKind.Histogram, null, [1.0], [1]));
        Says<ArgumentException>("histogram", () => chart.Add(ChartKind.Histogram, null, [s_noon], [1]));
        Says<ArgumentOutOfRangeException>("kind", () => chart.Add((ChartKind)6, null, [1]));
        Assert.Throws<ArgumentNullException>(() => chart.Add(ChartKind.Line, null, (double[])null!));
        Assert.Throws<ArgumentNullException>(() => chart.Add(ChartKind.Line, null, (TimeSeries)null!));
        Assert.Throws<ArgumentNullException>(() => chart.Add(ChartKind.Line, null, (double[])null!, [1]));
        Assert.Throws<ArgumentNullException>(() => chart.Add(ChartKind.Line, null, (DateTimeOffset[])null!, [1]));
        Assert.Empty(chart.Series);

        ChartSeries line = chart.Add(ChartKind.Line, null, [1]);
        Says<ArgumentException>("times", () => chart.Add(ChartKind.Line, null, [s_noon], [1]));
        Says<ArgumentException>("times", () => chart.Add(ChartKind.Area, null, new TimeSeries()));
        Says<ArgumentException>("histogram", () => chart.Add(ChartKind.Histogram, null, [1]));
        Says<ArgumentException>("2 for 1", () => line.SetValues([1.0, 2], [1]));
        Says<ArgumentOutOfRangeException>("0xFFFFFF", () => line.Color = -1);
        Assert.Single(chart.Series);
        // Alone, it may change to times.
        line.SetValues([s_noon], [1]);
        ChartSeries live = chart.Add(ChartKind.Area, null, new TimeSeries());
        Says<InvalidOperationException>("TimeSeries", () => live.SetValues([1]));
        Says<ArgumentException>("times", () => line.SetValues([1]));

        Says<ArgumentException>("Horizontal", () => chart.YAxis.Categories = ["a"]);
        Says<ArgumentException>("Horizontal", () => chart.YAxis.Scale = ChartScale.Category);
        Says<ArgumentException>("Name 1", () => chart.XAxis.Categories = ["a", null!]);
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.XAxis.Minimum = double.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.XAxis.Scale = (ChartScale)9);
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.Stacking = (ChartStacking)9);
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.ToSvg(width: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.Arrange(new ChartOptions { Height = 20000 }));
    }

    [Fact]
    public void WrongSlices_ThrowWhereTheyAreGiven() {
        Says<ArgumentException>("2 for 1", () => ChartModel.Pie(["a", "b"], [1]));
        Says<ArgumentException>("-1", () => ChartModel.Pie(["a", "b"], [1, -1]));
        Says<ArgumentException>("NaN", () => ChartModel.Pie(["a"], [double.NaN]));
        ChartModel pie = ChartModel.Pie(["a", "b"], [1, 2]);
        Says<ArgumentException>("one series", () => pie.Add(ChartKind.Line, null, [1]));
        Says<ArgumentException>("2 for 3", () => pie.Series[0].SetValues([1, 2, 3]));
        Says<ArgumentException>("coordinates", () => pie.Series[0].SetValues([1.0, 2], [1, 2]));
        pie.XAxis.Categories = ["a", "b", "c"];
        pie.Series[0].SetValues([1, 2, 3]);
        Assert.Equal(ChartModel.Pie(["a", "b", "c"], [1, 2, 3]).ToSvg(), pie.ToSvg());
    }

    [Fact]
    public void SettingsThatDoNotFitEachOther_ThrowWhenDrawn() {
        var chart = new ChartModel { Stacking = ChartStacking.Stacked };
        chart.Add(ChartKind.Bars, null, [1, 2]);
        chart.YAxis.Scale = ChartScale.Logarithmic;
        Says<InvalidOperationException>("logarithmic", () => chart.ToSvg());
        chart.YAxis.Scale = null;
        (chart.YAxis.Minimum, chart.YAxis.Maximum) = (5, 1);
        Says<InvalidOperationException>("minimum", () => chart.ToSvg());
        (chart.YAxis.Minimum, chart.YAxis.Maximum) = (null, null);
        chart.YAxis.Format = "Q";
        Says<InvalidOperationException>("\"Q\"", () => chart.ToSvg());
        chart.YAxis.Format = "0.0";
        Assert.Contains("1.5", chart.ToSvg(), StringComparison.Ordinal);

        var times = new ChartModel();
        times.Add(ChartKind.Line, null, [s_noon], [1]);
        times.XAxis.Categories = ["a"];
        Says<InvalidOperationException>("categories", () => times.ToSvg());
    }

    private static void Says<T>(string part, Action wrong) where T : Exception => Assert.Contains(part, Assert.Throws<T>(wrong).Message, StringComparison.Ordinal);
    private static void Says<T>(string part, Func<object?> wrong) where T : Exception => Says<T>(part, () => { wrong(); });

    // ----- live

    [Fact]
    public void AHostsArray_IsReadAgainByAnUpdate() {
        double[] values = [1, 2, 3];
        var chart = new ChartModel();
        ChartSeries series = chart.Add(ChartKind.Line, null, values);
        ChartView view = chart.Arrange(s_sized);
        PixelScene scene = view.Scene;
        string first = Svg(view);
        values[1] = 9;
        Assert.Equal(first, Svg(view));
        view.Update();
        Assert.Same(scene, view.Scene);
        Assert.NotEqual(first, Svg(view));
        Assert.Equal(chart.ToSvg(options: s_sized), Svg(view));
        series.SetValues([4, 5]);
        view.Update();
        Assert.Equal(chart.ToSvg(options: s_sized), Svg(view));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void ALiveHistory_IsDrawnWithoutAllocating(ChartKind kind) {
        var history = new TimeSeries(120, TimeSpan.FromMinutes(1));
        var chart = new ChartModel { Title = "CPU" };
        chart.Add(kind, "cpu", history);
        (chart.YAxis.Minimum, chart.YAxis.Maximum) = (0, 100);
        if (kind != ChartKind.Histogram)
            (chart.XAxis.Minimum, chart.XAxis.Maximum) = (TimeSeries.ToSeconds(s_noon), TimeSeries.ToSeconds(s_noon.AddMinutes(1)));
        ChartView view = chart.Arrange(s_sized);
        for (int i = 0; i < 200; i++)
            Tick(i);
        int at = 200;
        Assert.Equal(0, Allocations.Measure(() => Tick(at++)));

        // The same minute again and again, so the labels of the times are the same.
        void Tick(int i) {
            if (i % 60 == 0)
                history.Clear();
            history.Add(s_noon.AddSeconds(i % 60), 50 + (i % 7));
            view.Update();
        }
    }

    [Fact]
    public void AMark_StaysOnItsSample_WhileTheHistoryMoves() {
        var history = new TimeSeries(4);
        for (int i = 0; i < 4; i++)
            history.Add(s_noon.AddSeconds(i), i);
        var chart = new ChartModel();
        chart.Add(ChartKind.Line, null, history);
        ChartView view = chart.Arrange(s_sized), other = chart.Arrange(s_sized);
        ChartHit third = Find(view, 0, 2);
        Assert.True(view.Mark(third));
        Assert.False(view.Mark(third));
        history.Add(s_noon.AddSeconds(4), 4);
        view.Update();
        other.Update();
        Assert.NotEqual(Svg(other), Svg(view));
        other.Mark(Find(other, 0, 1));
        Assert.Equal(Svg(other), Svg(view));
        // Two more, and it is gone.
        history.Add(s_noon.AddSeconds(5), 5);
        history.Add(s_noon.AddSeconds(6), 6);
        view.Update();
        Assert.False(view.Mark(null));
        Assert.Equal(chart.ToSvg(options: s_sized), Svg(view));
    }
}
