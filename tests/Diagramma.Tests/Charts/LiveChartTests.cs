using System.Globalization;
using System.Numerics;
using Diagramma.Charts;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Charts;

/// <summary>Charts that are arranged again in place, and marks that move without arranging.</summary>
[Collection(SerialImaging.Name)]
public sealed class LiveChartTests {
    private static readonly ChartSettings s_sized = new() { Width = 420, Height = 240 };

    private static string Svg(ChartView view) => SvgEncoder.EncodeToString(view.Scene, new RasterOptions());

    /// <summary>One model of every kind and content, several of some.</summary>
    private static List<ChartModel> Models() {
        var models = new List<ChartModel>();
        double[] a = [3, 1, 4, 1, 5, 9, 2, 6], b = [2, 7, 1, 8, 2, 8, 1, 8], gaps = [1, double.NaN, 3, double.NaN, double.NaN, 2, 1, 4];
        foreach (PlotKind kind in Enum.GetValues<PlotKind>()) {
            var model = new ChartModel { Title = kind.ToString(), ShowValues = true, InnerRadius = 0.3f };
            model.XAxis.Title = "across";
            model.Plots.Add(new ChartSeries(ChartData.From(a), kind, "one") { Lower = new double[8], Upper = a });
            if (kind is not (PlotKind.Pie or PlotKind.Gauge or PlotKind.RadialBars or PlotKind.Waterfall or PlotKind.Kagi))
                model.Plots.Add(new ChartSeries(ChartData.From(b), kind, "two") { Lower = new double[8], Upper = b });
            models.Add(model);
        }
        foreach (ChartStacking stacking in new[] { ChartStacking.Stacked, ChartStacking.Percent }) {
            foreach (PlotKind kind in new[] { PlotKind.Area, PlotKind.Bars }) {
                var model = new ChartModel { Stacking = stacking, Horizontal = kind == PlotKind.Bars };
                model.Plots.Add(new ChartSeries(ChartData.From(gaps), kind, "one"));
                model.Plots.Add(new ChartSeries(ChartData.From(b), kind, "two"));
                models.Add(model);
            }
        }
        var marked = new ChartModel();
        marked.Plots.Add(new ChartSeries(ChartData.From(gaps), PlotKind.Area, "one"));
        marked.Plots.Add(new ChartSeries(ChartData.From(a), PlotKind.Bars, "two"));
        marked.Thresholds.Add(new ChartThreshold(4, "limit"));
        marked.Bands.Add(new ChartBand(5, 8, 0xff0000));
        marked.Annotations.Add(new ChartAnnotation(5, 9, "peak"));
        marked.YAxis.Unit = "ms";
        models.Add(marked);
        var powers = new ChartModel();
        powers.Plots.Add(new ChartSeries(ChartData.From(new double[] { 1, 20, 300, 4000 })));
        powers.YAxis.Scale = ChartScale.Logarithmic;
        models.Add(powers);
        foreach (GraphStyle style in new[] { GraphStyle.Layered, GraphStyle.Network }) {
            var graph = new GraphContent { Style = style };
            graph.Nodes.Add(new GraphNode("from"));
            graph.Nodes.Add(new GraphNode("to"));
            graph.Edges.Add(new GraphEdge(0, 1, "way"));
            models.Add(new ChartModel { Title = "graph", Content = graph });
        }
        var tree = new TreeContent();
        tree.Items.Add(new TreeItem("all", -1, 0));
        tree.Items.Add(new TreeItem("some", 0, 3));
        models.Add(new ChartModel { Content = tree });
        return models;
    }

    private static readonly DiagramTheme?[] s_themes = [null, DiagramTheme.ClassicDark];

    [Fact]
    public void Updates_DrawWhatArrangingDraws() {
        foreach (ChartModel model in Models()) {
            ChartView view = model.Arrange();
            PixelScene scene = view.Scene;
            foreach (DiagramTheme? theme in s_themes) {
                foreach ((int width, int height, float font) in new[] { (0, 0, 14f), (420, 240, 14f), (90, 60, 14f), (420, 240, 10f), (0, 200, 14f), (0, 0, 14f) }) {
                    var options = new ChartSettings { Width = width, Height = height, Theme = theme, Font = new() { Size = font } };
                    view.Update(options);
                    Assert.Equal(Svg(model.Arrange(options)), Svg(view));
                    view.Update();
                    Assert.Equal(Svg(model.Arrange(options)), Svg(view));
                }
            }
            Assert.Same(scene, view.Scene);
            Assert.Same(view, scene.Chart);
        }
    }

    /// <summary>Nothing of one kind's drawing is left in the next one's.</summary>
    [Fact]
    public void OneView_CanShowEveryModel() {
        var shared = new ChartModel();
        ChartView view = shared.Arrange(s_sized);
        var random = new Random(3);
        List<ChartModel> models = Models();
        for (int round = 0; round < 300; round++) {
            ChartModel other = models[random.Next(models.Count)];
            shared.Plots.Clear();
            foreach (ChartSeries series in other.Series)
                shared.Plots.Add(series);
            foreach ((IList<ChartThreshold> to, IList<ChartThreshold> from) in new[] { (shared.Thresholds, other.Thresholds) }) {
                to.Clear();
                foreach (ChartThreshold threshold in from)
                    to.Add(threshold);
            }
            shared.Bands.Clear();
            foreach (ChartBand band in other.Bands)
                shared.Bands.Add(band);
            shared.Annotations.Clear();
            foreach (ChartAnnotation note in other.Annotations)
                shared.Annotations.Add(note);
            (shared.Title, shared.Content, shared.Horizontal, shared.Stacking) = (other.Title, other.Content, other.Horizontal, other.Stacking);
            (shared.ShowValues, shared.InnerRadius) = (other.ShowValues, other.InnerRadius);
            (shared.XAxis.Title, shared.YAxis.Unit, shared.YAxis.Scale) = (other.XAxis.Title, other.YAxis.Unit, other.YAxis.Scale);
            ChartSettings options = s_sized with { Highlight = (random.Next(2), random.Next(9)), Crosshair = random.Next(9) };
            view.Update(options);
            ChartView fresh = other.Arrange(options);
            Assert.Equal(Svg(fresh), Svg(view));
            Assert.Equal(other.Title, view.Scene.AccessibleTitle);
            for (int i = 0; i < 40; i++) {
                Vector2 at = new(random.Next(420), random.Next(240));
                ChartHit? hit = fresh.HitTest(at);
                Assert.Equal(hit, view.HitTest(at));
                if (hit is { } found)
                    Assert.Equal((fresh.DescribeX(found), fresh.DescribeY(found)), (view.DescribeX(found), view.DescribeY(found)));
            }
        }
    }

    [Fact]
    public void Marks_AreAsIfArrangedWithThem() {
        foreach (ChartModel model in Models()) {
            foreach (int? background in (int?[])[null, 0x202020]) {
                var raster = new RasterOptions { Background = background };
                ChartView view = model.Arrange(s_sized);
                string plain = SvgEncoder.EncodeToString(view.Scene, raster);
                for (int i = 0; i < 4; i++) {
                    Assert.True(view.Mark(i, (i % 2, i)));
                    Assert.False(view.Mark(i, (i % 2, i)));
                    Assert.Equal(SvgEncoder.EncodeToString(model.Arrange(s_sized with { Crosshair = i, Highlight = (i % 2, i) }).Scene, raster), SvgEncoder.EncodeToString(view.Scene, raster));
                }
                view.Mark(null, (99, 99));
                Assert.Equal(plain, SvgEncoder.EncodeToString(view.Scene, raster));
                view.Mark();
                Assert.Equal(plain, SvgEncoder.EncodeToString(view.Scene, raster));
            }
        }
    }

    [Fact]
    public void Marks_StayOverUpdates_UntilOptionsSayOtherwise() {
        var series = new TimeSeries(100);
        DateTimeOffset start = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
        var model = new ChartModel();
        model.XAxis.Scale = ChartScale.Time;
        model.Plots.Add(new ChartSeries(series));
        for (int i = 0; i < 10; i++)
            series.Add(start.AddSeconds(i), i);
        ChartView view = model.Arrange(s_sized);
        double at = TimeSeries.ToSeconds(start.AddSeconds(5));
        view.Mark(at, (0, 5));
        series.Add(start.AddSeconds(10), 3);
        view.Update();
        Assert.Equal(Svg(model.Arrange(s_sized with { Crosshair = at, Highlight = (0, 5) })), Svg(view));
        view.Update(s_sized);
        Assert.Equal(Svg(model.Arrange(s_sized)), Svg(view));
    }

    [Fact]
    public void Labels_FollowTheCultureFormatAndUnit() {
        var model = new ChartModel();
        model.XAxis.Scale = ChartScale.Time;
        double day = TimeSeries.ToSeconds(new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero));
        model.Plots.Add(new ChartSeries(ChartData.From(new[] { day, day + (86400 * 5) }, new double[] { 1, 2 })));
        ChartSettings options = s_sized with { Culture = CultureInfo.GetCultureInfo("en-US") };
        ChartView view = model.Arrange(options);
        view.Update();
        string first = Svg(view);
        foreach (Action change in new Action[] {
            () => options = options with { Culture = CultureInfo.GetCultureInfo("sv-SE") }, () => model.YAxis.Unit = "ms", () => model.YAxis.Format = "0.000",
            () => options = options with { TimeZone = TimeZoneInfo.CreateCustomTimeZone("x", TimeSpan.FromHours(3), "x", "x") },
        }) {
            change();
            view.Update(options);
            Assert.Equal(Svg(model.Arrange(options)), Svg(view));
            Assert.NotEqual(first, Svg(view));
            first = Svg(view);
        }
    }

    [Fact]
    public void FailedUpdates_LeaveAnEmptyChart_ThatCanRecover() {
        foreach (ChartModel model in Models()) {
            ChartView view = model.Arrange(s_sized);
            view.Mark(1, (0, 1));
            ChartContent? content = model.Content;
            if (content is not null)
                model.Plots.Add(new ChartSeries(ChartData.From(new double[1])));
            else
                model.Plots[0].LineWidth = 99;
            Assert.Throws<InvalidOperationException>(() => view.Update());
            Assert.DoesNotContain("<text", Svg(view), StringComparison.Ordinal);
            for (int i = 0; i < 100; i++)
                Assert.Null(view.HitTest(new Vector2(i * 4, i * 2)));
            Assert.Equal(0, view.NearestAt(1, new ChartHit[4]));
            Assert.Null(view.ToData(new Vector2(50, 50)));
            view.Mark(2, (0, 2));
            Svg(view);
            if (content is not null)
                model.Plots.Clear();
            else
                model.Plots[0].LineWidth = 1.8f;
            view.Update(s_sized with { Crosshair = 1, Highlight = (0, 1) });
            Assert.Equal(Svg(model.Arrange(s_sized with { Crosshair = 1, Highlight = (0, 1) })), Svg(view));
        }
    }

    [Fact]
    public void ChangesToTheModel_AreNotSeenUntilTheUpdate() {
        foreach (ChartModel model in Models()) {
            ChartView view = model.Arrange(s_sized);
            var hits = new List<ChartHit?>();
            for (int i = 0; i < 2000; i++)
                hits.Add(view.HitTest(new Vector2(i * 37 % 420, i * 11 % 240)));
            view.Mark(1, (0, 1));
            string marked = Svg(view);
            view.Mark();
            foreach (ChartSeries series in model.Plots)
                (series.Plot, series.Visible) = (series.Plot == PlotKind.Pie ? PlotKind.Line : PlotKind.Pie, !series.Visible);
            (model.Horizontal, model.InnerRadius, model.Content, model.Stacking, model.XAxis.Scale) = (!model.Horizontal, 0.9f, null, ChartStacking.Percent, ChartScale.Logarithmic);
            model.YAxis.Scale = model.YAxis.Scale == ChartScale.Linear ? ChartScale.Logarithmic : ChartScale.Linear;
            model.Plots.Clear();
            for (int i = 0; i < 2000; i++)
                Assert.Equal(hits[i], view.HitTest(new Vector2(i * 37 % 420, i * 11 % 240)));
            view.Mark(1, (0, 1));
            Assert.Equal(marked, Svg(view));
        }
    }

    [Fact]
    public void MermaidsCharts_CanBeMarked_ButNotUpdated() {
        foreach (string source in new[] { "xychart-beta\ny-axis 0 --> 3\nbar [1, 2, 3]", "pie\n\"a\": 1\n\"b\": 2", "quadrantChart\nFirst: [0.5, 0.5]" }) {
            PixelScene scene = MermaidDiagram.Arrange(source);
            string plain = SvgEncoder.EncodeToString(scene, new RasterOptions());
            Assert.True(scene.Chart!.Mark(null, (0, 0)));
            Assert.NotEqual(plain, SvgEncoder.EncodeToString(scene, new RasterOptions()));
            scene.Chart.Mark();
            Assert.Equal(plain, SvgEncoder.EncodeToString(scene, new RasterOptions()));
            Assert.Throws<InvalidOperationException>(() => scene.Chart.Update());
            Assert.Equal(plain, SvgEncoder.EncodeToString(scene, new RasterOptions()));
        }
    }

    [Fact]
    public void WrongOptions_ChangeNothing() {
        ChartView view = Models()[0].Arrange(s_sized);
        string before = Svg(view);
        Assert.Throws<ArgumentOutOfRangeException>(() => view.Update(s_sized with { Width = -1 }));
        Assert.Equal(before, Svg(view));
    }

    [Fact]
    public void MovingMarks_AllocatesNothing() {
        ChartView[] views = [.. Models().Select(static model => model.Arrange(s_sized))];
        int at = 0;
        Assert.Equal(0, Allocations.Measure(() => {
            foreach (ChartView view in views)
                view.Mark(at % 8, (at % 2, at % 8));
            at++;
        }));
    }

    // Every kind with axes; the others write their values into labels, or make lists of them.
    [Theory]
    [InlineData(PlotKind.Line, ChartStacking.None)]
    [InlineData(PlotKind.Area, ChartStacking.None)]
    [InlineData(PlotKind.Bars, ChartStacking.None)]
    [InlineData(PlotKind.Step, ChartStacking.None)]
    [InlineData(PlotKind.Scatter, ChartStacking.None)]
    [InlineData(PlotKind.Stem, ChartStacking.None)]
    [InlineData(PlotKind.ErrorBars, ChartStacking.None)]
    [InlineData(PlotKind.Histogram, ChartStacking.None)]
    [InlineData(PlotKind.BoxPlot, ChartStacking.None)]
    [InlineData(PlotKind.Waterfall, ChartStacking.None)]
    [InlineData(PlotKind.Area, ChartStacking.Stacked)]
    [InlineData(PlotKind.Bars, ChartStacking.Stacked)]
    [InlineData(PlotKind.Bars, ChartStacking.Percent)]
    public void Updates_AllocateNothing_WhenLabelsStay(object kindCase, object stackingCase) {
        var kind = (PlotKind)kindCase;
        var stacking = (ChartStacking)stackingCase;
        double[] one = new double[240], two = new double[240];
        var model = new ChartModel { Title = "load", Stacking = stacking };
        model.YAxis.Maximum = stacking == ChartStacking.Percent ? 100 : 400;
        model.Plots.Add(new ChartSeries(ChartData.From(one), kind, "one") { Lower = one, Upper = one });
        if (kind != PlotKind.Waterfall)
            model.Plots.Add(new ChartSeries(ChartData.From(two), kind, "two") { Lower = two, Upper = two });
        model.Thresholds.Add(new ChartThreshold(40, "limit"));
        model.Bands.Add(new ChartBand(20, 30, 0xff0000));
        if (kind == PlotKind.Histogram)
            (model.XAxis.Minimum, model.XAxis.Maximum, model.Bins) = (0, 100, 12);
        ChartView view = model.Arrange(s_sized);
        int round = 0;
        Assert.Equal(0, Allocations.Measure(() => {
            for (int i = 0; i < one.Length; i++)
                (one[i], two[i]) = (1 + ((i + round) % 90), 1 + ((i * 7) + round) % 80);
            round++;
            view.Update();
        }, warmup: 300));
        Assert.Equal(Svg(model.Arrange(s_sized)), Svg(view));
    }

    [Theory]
    [InlineData(nameof(PlotKind.Pie))]
    [InlineData(nameof(PlotKind.Gauge))]
    [InlineData(nameof(PlotKind.RadialBars))]
    [InlineData(nameof(PlotKind.Radar))]
    [InlineData(nameof(PlotKind.Heatmap))]
    [InlineData(nameof(PlotKind.Marimekko))]
    [InlineData(nameof(PlotKind.Kagi))]
    public void UpdatesOfRoundAndShapedCharts_AllocateNothing_WhenLabelsStay(string kindCase) {
        PlotKind kind = Enum.Parse<PlotKind>(kindCase);
        double[] one = new double[8], two = new double[8];
        var model = new ChartModel { Title = "load", ShowValues = !(kind is >= PlotKind.Pie and <= PlotKind.Radar), YAxis = { Minimum = 0, Maximum = 100 }, XAxis = { Categories = ["a", "b", "c", "d", "e", "f", "g", "h"] } };
        model.Plots.Add(new ChartSeries(ChartData.From(one), kind, "one"));
        if (kind is PlotKind.Radar or PlotKind.Heatmap or PlotKind.Marimekko)
            model.Plots.Add(new ChartSeries(ChartData.From(two), kind, "two"));
        ChartView view = model.Arrange(s_sized);
        int round = 0;
        Assert.Equal(0, Allocations.Measure(() => {
            // Few values, so that their labels come again, and the same turns.
            for (int i = 0; i < one.Length; i++)
                (one[i], two[i]) = (10 + (i % 2 * 40) + (round % 2), 60 - (round % 2));
            round++;
            view.Update();
        }));
    }

    [Fact]
    public void UpdatesOfATimeSeries_OnlyAllocateNewLabels() {
        var series = new TimeSeries(240);
        DateTimeOffset start = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
        var model = new ChartModel();
        (model.XAxis.Scale, model.YAxis.Minimum, model.YAxis.Maximum) = (ChartScale.Time, 0, 100);
        model.Plots.Add(new ChartSeries(series, PlotKind.Area, "load"));
        int second = 0;
        for (; second < 240; second++)
            series.Add(start.AddSeconds(second), second % 100);
        ChartView view = model.Arrange(s_sized);
        long bytes = Allocations.Measure(() => {
            series.Add(start.AddSeconds(second++), second % 100);
            view.Update();
        }, warmup: 300);
        // One label a minute, at most: 32 seconds pass.
        Assert.InRange(bytes, 0, 2000);
        Assert.Equal(Svg(model.Arrange(s_sized)), Svg(view));
    }
}
