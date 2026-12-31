using System.Numerics;
using System.Xml.Linq;
using Diagramma.Charts;
using Diagramma.Imaging;

namespace Diagramma.Tests.Charts;

/// <summary>Pies, gauges, radial bars and radars.</summary>
[Collection(SerialImaging.Name)]
public sealed class RadialChartTests {
    private static ChartModel Model(PlotKind kind, params double[] values) {
        var model = new ChartModel();
        model.XAxis.Categories = [.. values.Select(static (_, i) => "n" + i)];
        model.Plots.Add(new ChartSeries(ChartData.From(values), kind, "series"));
        return model;
    }

    private static string Svg(ChartView view) => SvgEncoder.EncodeToString(view.Scene, new RasterOptions());

    private static List<string> Labels(ChartView view) => [.. XDocument.Parse(Svg(view)).Descendants().Where(static e => e.Name.LocalName == "text").Select(static e => e.Value)];

    private static (Vector2 Center, float Radius) Circle(ChartView view, bool half = false) {
        (Vector2 min, Vector2 max) = view.Plot;
        return (half ? new((min.X + max.X) / 2, max.Y) : (min + max) / 2, (max.X - min.X) / 2);
    }

    /// <summary>A point by how much of a turn it is from the top, clockwise, and how far out.</summary>
    private static Vector2 At(ChartView view, double turn, double out_, bool half = false) {
        (Vector2 center, float radius) = Circle(view, half);
        (double sin, double cos) = Math.SinCos(turn * Math.Tau);
        return center + (new Vector2((float)sin, (float)-cos) * radius * (float)out_);
    }

    // ----- pie

    [Fact]
    public void Slices_AreFoundByWhereTheyAre() {
        ChartView view = Model(PlotKind.Pie, 1, 2, 0, double.NaN, 5).Arrange();
        foreach ((double turn, int slice) in new[] { (0.001, 0), (0.12, 0), (0.13, 1), (0.37, 1), (0.38, 4), (0.5, 4), (0.75, 4), (0.999, 4) }) {
            foreach (double reach in new[] { 0.05, 0.5, 0.98 }) {
                ChartHit hit = view.HitTest(At(view, turn, reach))!.Value;
                Assert.Equal((0, slice), (hit.Series, hit.Index));
            }
        }
        Assert.Null(view.HitTest(At(view, 0.5, 1.02)));
    }

    [Fact]
    public void AHole_HasNothingInIt() {
        ChartModel model = Model(PlotKind.Pie, 1, 1);
        model.InnerRadius = 0.5f;
        ChartView view = model.Arrange();
        Assert.Null(view.HitTest(At(view, 0.25, 0.45)));
        Assert.Equal(0, view.HitTest(At(view, 0.25, 0.55))!.Value.Index);
        Assert.Equal(1, view.HitTest(At(view, 0.75, 0.95))!.Value.Index);
        Vector2 position = view.HitTest(At(view, 0.75, 0.95))!.Value.Position;
        Assert.Equal(0.75, Vector2.Distance(position, Circle(view).Center) / Circle(view).Radius, 0.01);
    }

    [Theory]
    [InlineData(new double[] { }, 0)]
    [InlineData(new double[] { 0, 0 }, 0)]
    [InlineData(new[] { double.NaN }, 0)]
    [InlineData(new[] { 5.0 }, 1)]
    [InlineData(new[] { double.MaxValue, double.MaxValue, double.MaxValue }, 3)]
    [InlineData(new[] { double.Epsilon, double.Epsilon }, 2)]
    [InlineData(new[] { 1e-300, 1 }, 1)]
    public void Pies_OfAnything(double[] values, int slices) {
        foreach (float hole in new[] { 0, 0.4f }) {
            ChartModel model = Model(PlotKind.Pie, values);
            model.InnerRadius = hole;
            ChartView view = model.Arrange();
            Assert.DoesNotContain("NaN", Svg(view), StringComparison.Ordinal);
            Assert.Equal(slices, Enumerable.Range(0, 1000).Select(i => view.HitTest(At(view, (i + 0.5) / 1000, 0.8))?.Index).Where(static i => i is not null).Distinct().Count());
        }
    }

    [Fact]
    public void Legends_NameTheValues() {
        ChartModel model = Model(PlotKind.Pie, 60, 40);
        Assert.Equal(["60%", "40%", "n0", "n1"], Labels(model.Arrange()));
        model.ShowValues = true;
        Assert.Contains("n0 [60]", Labels(model.Arrange()));
        model.ShowLegend = false;
        Assert.Equal(["60%", "40%"], Labels(model.Arrange()));
    }

    [Fact]
    public void Colors_AreEachValuesOwn_ThenTheSeries_ThenThePalettes() {
        ChartModel model = Model(PlotKind.Pie, 1, 1);
        Assert.Contains("#4c78a8", Svg(model.Arrange()), StringComparison.OrdinalIgnoreCase);
        model.Plots[0].Colors = [0x123456];
        string svg = Svg(model.Arrange());
        Assert.Contains("#123456", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("#f58518", svg, StringComparison.OrdinalIgnoreCase);
        model.Plots[0].Color = 0x654321;
        Assert.Contains("#654321", Svg(model.Arrange()), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("#ececff", Svg(Model(PlotKind.Pie, 1, 1).Arrange(new ChartSettings { Theme = DiagramTheme.Classic })), StringComparison.OrdinalIgnoreCase);
    }

    // ----- gauges and radial bars

    [Fact]
    public void Gauges_AreHalfRings_FromTheLeft() {
        ChartView view = Model(PlotKind.Gauge, 50).Arrange();
        Assert.Equal((0, 100), view.YRange);
        Assert.Equal(0, view.HitTest(At(view, 0.9, 0.85, half: true))!.Value.Index);
        Assert.Equal(0, view.HitTest(At(view, 0.1, 0.85, half: true))!.Value.Index);
        Assert.Null(view.HitTest(At(view, 0.5, 0.85, half: true)));
        Assert.Null(view.HitTest(At(view, 0.9, 0.4, half: true)));
        var raster = new RgbaRaster();
        view.Scene.Rasterize(raster, new RasterOptions { Background = 0 });
        // The left of the ring is filled to the top, and the right is not.
        Assert.True(Ink(0.8) > 70 && Ink(0.97) > 70 && Ink(0.03) < 40 && Ink(0.2) < 40);

        int Ink(double turn) {
            Vector2 at = At(view, turn, 0.85, half: true);
            int i = (((int)at.Y * raster.Width) + (int)at.X) * 4;
            return Math.Max(raster.Pixels.Span[i], Math.Max(raster.Pixels.Span[i + 1], raster.Pixels.Span[i + 2]));
        }
    }

    [Theory]
    [InlineData(PlotKind.Gauge)]
    [InlineData(PlotKind.RadialBars)]
    public void Lanes_GoFromTheEdgeInward(object kindCase) {
        var kind = (PlotKind)kindCase;
        bool half = kind == PlotKind.Gauge;
        ChartView view = Model(kind, 10, double.NaN, 30, 40).Arrange();
        foreach ((double reach, int? lane) in new (double, int?)[] { (0.95, 0), (0.75, null), (0.55, 2), (0.35, 3), (0.1, null), (0.82, null) })
            Assert.Equal(lane, view.HitTest(At(view, 0.05, reach, half))?.Index);
    }

    [Theory]
    [InlineData(PlotKind.Gauge)]
    [InlineData(PlotKind.RadialBars)]
    public void LoadsBeyondTheAxis_AreMarked(object kindCase) {
        var kind = (PlotKind)kindCase;
        string full = Svg(Model(kind, 100).Arrange());
        Assert.NotEqual(full, Svg(Model(kind, 101).Arrange()));
        Assert.NotEqual(Svg(Model(kind, 0).Arrange()), Svg(Model(kind, -1).Arrange()));
    }

    [Fact]
    public void Axes_SetTheRange() {
        ChartModel model = Model(PlotKind.Gauge, 5);
        model.YAxis.Maximum = 8;
        Assert.Equal((0, 8), model.Arrange().YRange);
        (model.YAxis.Minimum, model.YAxis.Maximum) = (-20, null);
        Assert.Equal((-20, 100), model.Arrange().YRange);
        (model.YAxis.Minimum, model.YAxis.Maximum) = (200, null);
        Assert.Equal((200, 300), model.Arrange().YRange);
        (model.YAxis.Minimum, model.YAxis.Maximum) = (null, -5);
        Assert.Equal((-105, -5), model.Arrange().YRange);
        (model.YAxis.Minimum, model.YAxis.Maximum) = (5, 5);
        Assert.Throws<InvalidOperationException>(() => model.Arrange());
    }

    [Theory]
    [InlineData(30, "#54a24b")]
    [InlineData(70, "#eeca3b")]
    [InlineData(95, "#e45756")]
    public void AGaugesColor_SaysHowBadItIs(double load, string color) {
        Assert.Contains(color, Svg(Model(PlotKind.Gauge, load).Arrange()), StringComparison.OrdinalIgnoreCase);
        ChartModel model = Model(PlotKind.Gauge, load);
        model.Bands.Add(new ChartBand(0, 50, 0x111111));
        model.Bands.Add(new ChartBand(100, 50, 0x222222));
        Assert.Contains(load < 50 ? "#111111" : "#222222", Svg(model.Arrange()), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void OneValue_IsWrittenInTheMiddle() {
        ChartModel model = Model(PlotKind.Gauge, 42);
        (model.YAxis.Unit, model.ShowLegend) = ("%", false);
        Assert.Equal(["42 %"], Labels(model.Arrange()));
        model.ShowAxes = false;
        Assert.Empty(Labels(model.Arrange()));
        ChartModel two = Model(PlotKind.RadialBars, 42, 43);
        Assert.Equal(["n0", "n1"], Labels(two.Arrange()));
        two.ShowValues = true;
        Assert.Equal(["n0: 42", "n1: 43"], Labels(two.Arrange()));
    }

    // ----- radar

    [Fact]
    public void RadarPoints_AreOnTheirSpokes() {
        ChartModel model = Model(PlotKind.Radar, 2, 4, 1, 3);
        model.YAxis.Maximum = 4;
        ChartView view = model.Arrange();
        for (int i = 0; i < 4; i++) {
            double value = new[] { 2.0, 4, 1, 3 }[i];
            ChartHit hit = view.HitTest(At(view, i / 4.0, value / 4) + new Vector2(2, 2))!.Value;
            Assert.Equal((i, value, "n" + i), (hit.Index, hit.Y, view.DescribeX(hit)));
        }
        Assert.Null(view.HitTest(At(view, 0.125, 0.95)));
        var hits = new ChartHit[2];
        Assert.Equal(1, view.NearestAt(2.4, hits));
        Assert.Equal(2, hits[0].Index);
        Assert.Equal(0, view.NearestAt(17, hits));
    }

    [Fact]
    public void RadarValuesBeyondTheAxis_AreOnItsEnds() {
        ChartModel model = Model(PlotKind.Radar, 200, -50, 50);
        (model.YAxis.Minimum, model.YAxis.Maximum) = (0, 100);
        ChartView view = model.Arrange();
        Assert.Equal(1, Vector2.Distance(view.HitTest(At(view, 0, 1))!.Value.Position, Circle(view).Center) / Circle(view).Radius, 0.01);
        Assert.Equal(1, view.HitTest(At(view, 1 / 3.0, 0.02))!.Value.Index);
    }

    [Fact]
    public void AMissingRadarValue_LeavesTheOutlineOpen() {
        Assert.Contains("fill-opacity", Svg(Model(PlotKind.Radar, 1, 2, 3, 4).Arrange()), StringComparison.Ordinal);
        ChartModel model = Model(PlotKind.Radar, 1, double.NaN, 3, 4);
        model.ShowLegend = false;
        Assert.DoesNotContain("fill-opacity", Svg(model.Arrange()), StringComparison.Ordinal);
        model.Plots.Add(new ChartSeries(ChartData.From(new double[] { 1, 2 }), PlotKind.Radar, "short"));
        ChartView view = model.Arrange();
        Assert.DoesNotContain("NaN", Svg(view), StringComparison.Ordinal);
        var hits = new ChartHit[4];
        Assert.Equal(1, view.NearestAt(1, hits));
        Assert.Equal(1, hits[0].Series);
    }

    [Fact]
    public void TwoSpokes_CanBePointedAt() {
        ChartView view = Model(PlotKind.Radar, 1, 2).Arrange();
        Assert.NotNull(view.HitTest(Circle(view).Center, 1000));
        Assert.Equal(1, view.NearestAt(0, new ChartHit[1]));
    }

    [Fact]
    public void Rings_AreRoundOrPolygons() {
        ChartModel model = Model(PlotKind.Radar, 1, 2, 3);
        (model.Rings, model.YAxis.Maximum) = (3, 3);
        int Ellipses() {
            return XDocument.Parse(Svg(model.Arrange())).Descendants().Count(static e => e.Name.LocalName is "ellipse" or "circle");
        }

        Assert.Equal(3, Ellipses());
        model.PolygonRings = true;
        Assert.Equal(0, Ellipses());
    }

    // ----- every round chart

    public static TheoryData<string> Kinds() => [nameof(PlotKind.Pie), nameof(PlotKind.Gauge), nameof(PlotKind.RadialBars), nameof(PlotKind.Radar)];

    [Theory]
    [MemberData(nameof(Kinds))]
    public void TheCircleAndItsTexts_FitInTheImage(string kindCase) {
        PlotKind kind = Enum.Parse<PlotKind>(kindCase);
        foreach ((int width, int height) in new[] { (600, 400), (300, 300), (200, 80), (80, 200), (60, 60) }) {
            ChartModel model = Model(kind, 10, 20, 30, 40);
            (model.Title, model.ShowValues) = ("Title", true);
            ChartView view = model.Arrange(new ChartSettings { Width = width, Height = height });
            (Vector2 min, Vector2 max) = view.Plot;
            Assert.True(min.X >= -0.5f && min.Y >= -0.5f && max.X <= width + 0.5f && max.Y <= height + 0.5f, $"{min}..{max} in {width}x{height}");
            foreach (XElement text in XDocument.Parse(Svg(view)).Descendants().Where(static e => e.Name.LocalName == "text")) {
                Assert.InRange(double.Parse(text.Attribute("x")!.Value, System.Globalization.CultureInfo.InvariantCulture), -0.5, width);
                Assert.InRange(double.Parse(text.Attribute("y")!.Value, System.Globalization.CultureInfo.InvariantCulture), -0.5, height + 0.5);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void AHitsPosition_IsOnWhatItHits(string kindCase) {
        PlotKind kind = Enum.Parse<PlotKind>(kindCase);
        ChartView view = Model(kind, 10, 20, 30, 40).Arrange();
        var hits = new ChartHit[1];
        for (int i = 0; i < 4; i++) {
            Assert.Equal(1, view.NearestAt(i, hits));
            Assert.Equal(i, view.HitTest(hits[0].Position)!.Value.Index);
        }
        Assert.Null(view.ToData(Circle(view).Center));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Hovering_AllocatesNothing(string kindCase) {
        PlotKind kind = Enum.Parse<PlotKind>(kindCase);
        ChartView view = Model(kind, 10, 20, 30, 40).Arrange();
        var hits = new ChartHit[2];
        Assert.Equal(0, Allocations.Measure(() => {
            view.HitTest(new Vector2(60, 60));
            view.NearestAt(1, hits);
        }));
    }

    [Fact]
    public void WhatDoesNotFit_IsRefused() {
        Refused(static model => model.Plots.Add(new ChartSeries(ChartData.From(new double[1]), PlotKind.Pie)));
        Refused(static model => model.Plots.Add(new ChartSeries(ChartData.From(new double[1]), PlotKind.Radar)));
        Refused(static model => model.Plots.Add(new ChartSeries(ChartData.From(new double[1]))));
        Refused(static model => model.InnerRadius = 1);
        Refused(static model => model.Rings = -1);
        Refused(static model => model.Annotations.Add(new ChartAnnotation(0, 0, "x")));
        Refused(static model => model.Thresholds.Add(new ChartThreshold(1)));
        Refused(static model => model.YAxis.Scale = ChartScale.Logarithmic);
        Assert.Throws<InvalidOperationException>(() => Model(PlotKind.Pie, 1, -1).Arrange());
        ChartModel gauge = Model(PlotKind.Gauge, 1);
        gauge.Thresholds.Add(new ChartThreshold(80));
        gauge.Arrange();
        gauge.Thresholds.Add(new ChartThreshold(80, OnX: true));
        Assert.Throws<InvalidOperationException>(() => gauge.Arrange());

        static void Refused(Action<ChartModel> change) {
            ChartModel model = Model(PlotKind.Pie, 1, 2);
            change(model);
            Assert.NotEmpty(Assert.Throws<InvalidOperationException>(() => model.Arrange()).Message);
        }
    }

    // ----- Mermaid's

    [Fact]
    public void MermaidsPieAndRadar_CanBeHovered() {
        ChartView pie = MermaidDiagram.Arrange("pie\n\"Cats\": 25\n\"Dogs\": 75").Chart!;
        ChartHit hit = pie.HitTest(At(pie, 0.5, 0.5))!.Value;
        Assert.Equal(("Dogs", 75.0), (pie.DescribeX(hit), hit.Y));
        ChartView radar = MermaidDiagram.Arrange("radar-beta\naxis a[\"Speed\"], b, c\ncurve x[\"Car\"]{1, 2, 3}\nmax 4").Chart!;
        hit = radar.HitTest(At(radar, 0, 0.25))!.Value;
        Assert.Equal(("Speed", 1.0, "Car"), (radar.DescribeX(hit), hit.Y, radar.Model.Plots[hit.Series].Name));
    }

    [Fact]
    public void ARingsSlice_IsWrittenAsArcs() {
        ChartModel model = Model(PlotKind.Pie, 3, 1);
        model.InnerRadius = 0.5f;
        string[] slices = [.. XDocument.Parse(Svg(model.Arrange())).Descendants(XName.Get("path", "http://www.w3.org/2000/svg"))
            .Select(static path => path.Attribute("d")!.Value).Where(static d => d.EndsWith(" Z", StringComparison.Ordinal))];
        const string point = @"-?[\d.]+,-?[\d.]+", radii = @"[\d.]+,[\d.]+";
        // The outer arc clockwise, a line in, the inner arc back: more than half a turn takes the long way round.
        Assert.Equal(2, slices.Length);
        Assert.Matches($"^M{point} A{radii} 0 1 1 {point} L{point} A{radii} 0 1 0 {point} Z$", slices[0]);
        Assert.Matches($"^M{point} A{radii} 0 0 1 {point} L{point} A{radii} 0 0 0 {point} Z$", slices[1]);
    }

    [Fact]
    public void AWholeRing_IsTwoCircles() {
        ChartModel model = Model(PlotKind.Pie, 5);
        model.InnerRadius = 0.4f;
        string ring = Assert.Single(XDocument.Parse(Svg(model.Arrange())).Descendants(XName.Get("path", "http://www.w3.org/2000/svg"))
            .Select(static path => path.Attribute("d")!.Value), static d => d.EndsWith(" Z", StringComparison.Ordinal));
        // An arc back to where it starts draws nothing, so each circle is two half turns; the inner one runs the other way.
        const string point = @"-?[\d.]+,-?[\d.]+", radii = @"[\d.]+,[\d.]+";
        Assert.Matches($"^M{point} A{radii} 0 1 1 {point} A{radii} 0 1 1 {point} Z M{point} A{radii} 0 1 0 {point} A{radii} 0 1 0 {point} Z$", ring);
    }

    [Fact]
    public void ARing_IsFilledAsItsOutline() {
        // What is not SVG fills the outline a ring always had, point for point, at any scale and inside another drawing.
        (Vector2 center, float inner, float outer, double start, double end) = (new(150.5f, 140.25f), 61.5f, 123, 1 / 3.0, 0.1 + 0.7);
        var outline = new Vector2[RingOutline.PointCount(outer, start, end)];
        RingOutline.Fill(center, inner, outer, start, end, outline);
        var ring = new PixelSceneBuilder();
        ring.FillRing(center, inner, outer, start, end, new RgbaColor(0x336699, 200));
        var polygon = new PixelSceneBuilder();
        polygon.FillPolygon(outline, new RgbaColor(0x336699, 200));
        var renderer = new ImageRenderer();
        foreach (int scale in new[] { 1, 2, 3 }) {
            var options = new ImageOptions { Raster = new RasterOptions { Scale = scale } };
            Assert.Equal(renderer.RenderPng(polygon.Build(300, 280), options), renderer.RenderPng(ring.Build(300, 280), options));
        }
        var around = new PixelSceneBuilder();
        around.Include(ring, new(7.25f, 3));
        var aroundPolygon = new PixelSceneBuilder();
        aroundPolygon.Include(polygon, new(7.25f, 3));
        Assert.Equal(renderer.RenderPng(aroundPolygon.Build(310, 290)), renderer.RenderPng(around.Build(310, 290)));
        Assert.Contains(" A123,123 0 0 1 ", SvgEncoder.EncodeToString(ring.Build(300, 280), new RasterOptions()), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1 / 3.0, 0.1 + 0.2)]
    [InlineData(-0.25, 0.25)]
    [InlineData(1e-20, 0.99999999999999989)]
    [InlineData(0.000123456789, 123456.789012345)]
    public void ARingsTurn_IsKeptAsItIs(double start, double end) {
        Span<Vector2> points = stackalloc Vector2[RingOutline.TurnPoints];
        Assert.True(RingOutline.Keep(start, end, points));
        Assert.Equal((start, end), RingOutline.Kept(points));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(1e300)]
    [InlineData(1e-300)]
    public void ATurnNoPointsKeep_IsDrawnAsItsOutline(double end) {
        Span<Vector2> points = stackalloc Vector2[RingOutline.TurnPoints];
        Assert.False(RingOutline.Keep(0, end, points));
        var builder = new PixelSceneBuilder();
        builder.FillRing(new(50, 50), 10, 40, 0, end, new RgbaColor(0));
        Assert.Equal(PixelCommandKind.FillPolygon, builder.Commands[0].Kind);
        Assert.Equal(RingOutline.PointCount(40, 0, end), builder.Commands[0].Count);
    }
}
