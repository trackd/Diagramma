using System.Globalization;
using System.Numerics;
using Diagramma.Charts;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Charts;

/// <summary>What holds for every chart, whatever its kind and data.</summary>
public sealed class ChartRuleTests {
    private const string Long = "Donaudampfschifffahrtsgesellschaft and a few more words";

    public static TheoryData<string, bool, bool> Charts() {
        var data = new TheoryData<string, bool, bool>();
        foreach (ChartKind kind in Enum.GetValues<ChartKind>())
            foreach (bool horizontal in new[] { false, true })
                foreach (bool hard in new[] { false, true })
                    if (!horizontal || kind is < ChartKind.Pie or ChartKind.Waterfall)
                        data.Add(kind.ToString(), horizontal, hard);
        return data;
    }

    [Theory]
    [MemberData(nameof(Charts))]
    public void Labels_ClearEachOtherAndStayOnTheCanvas(string kind, bool horizontal, bool hard) {
        foreach ((int width, int height) in new[] { (640, 400), (320, 240), (0, 0) })
            AssertLabels(Model(Enum.Parse<ChartKind>(kind), horizontal, hard).Arrange(new ChartOptions { Width = width, Height = height }), $"{width}x{height}");
    }

    [Fact]
    public void CloseTicksOfTheHost_KeepTheLabelsThatFit() {
        var model = new ChartModel { Series = { new ChartSeries(ChartData.From(new double[] { 20, 80 })) } };
        model.YAxis.Ticks = [(20, "low"), (50, "middle"), (51, "nearly"), (80, "high")];
        ChartView view = model.Arrange(new ChartOptions { Width = 480, Height = 300 });

        AssertLabels(view, "ticks");
        Assert.Contains(view.Texts.Labels, l => l.Value == "middle");
        Assert.Contains(view.Texts.Labels, l => l.Value == "high");
        Assert.DoesNotContain(view.Texts.Labels, l => l.Value == "nearly");
    }

    [Theory]
    [InlineData(nameof(ChartKind.Bars))]
    [InlineData(nameof(ChartKind.Line))]
    [InlineData(nameof(ChartKind.Waterfall))]
    public void ShowValues_WritesEachValueThatFits(string kind) {
        var model = new ChartModel { ShowValues = true, YAxis = { Minimum = 0, Maximum = 120 }, Series = { new ChartSeries(ChartData.From(new double[] { 11, 32, 23, 47 }), Enum.Parse<ChartKind>(kind)) } };
        ChartView view = model.Arrange(new ChartOptions { Width = 480, Height = 300 });

        AssertLabels(view, "values");
        foreach (string value in new[] { "11", "32", "23", "47" })
            Assert.Contains(view.Texts.Labels, l => l.Value == value);
        model.ShowValues = false;
        Assert.DoesNotContain(model.Arrange(new ChartOptions { Width = 480, Height = 300 }).Texts.Labels, l => l.Value == "47");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NoTextStandsOnAThreshold(bool horizontal) {
        var model = new ChartModel { ShowValues = true, Horizontal = horizontal, YAxis = { Minimum = 0, Maximum = 100 }, Series = { new ChartSeries(ChartData.From(new double[] { 60, 62, 30 }), ChartKind.Bars) } };
        model.Thresholds.Add(new ChartThreshold(64, "goal"));
        model.Thresholds.Add(new ChartThreshold(67, "limit"));
        model.Annotations.Add(new ChartAnnotation(1, 62, "note"));
        ChartView view = model.Arrange(new ChartOptions { Width = 480, Height = 300 });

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

    private static ChartModel Model(ChartKind kind, bool horizontal, bool hard) {
        int count = hard ? 40 : 6;
        double[] values = [.. Enumerable.Range(0, count).Select(i => 40 + (30 * Math.Sin(i * 0.9)))];
        ChartSeries Series(string name, double add) {
            double[] at = [.. values.Select(v => v + add)];
            return new ChartSeries(ChartData.From(at), kind, name) { Lower = at.Select(v => v - 5).ToArray(), Upper = at.Select(v => v + 5).ToArray() };
        }
        var model = new ChartModel { Title = "Title", Horizontal = horizontal, ShowValues = true, Series = { Series(hard ? Long : "one", 0) } };
        if (kind is not (ChartKind.Histogram or ChartKind.Waterfall or ChartKind.Kagi or ChartKind.Pie or ChartKind.Gauge or ChartKind.RadialBars))
            model.Series.Add(Series(hard ? Long + " again" : "two", 7));
        if (kind is not (ChartKind.Histogram or ChartKind.BoxPlot or ChartKind.Scatter or ChartKind.ErrorBars)) {
            model.XAxis.Categories = [.. Enumerable.Range(0, count).Select(i => (hard ? Long : "c") + i.ToString(CultureInfo.InvariantCulture))];
            if (kind is < ChartKind.Pie or ChartKind.Waterfall)
                model.XAxis.Scale = ChartScale.Category;
        }
        if (kind is < ChartKind.Pie or ChartKind.Waterfall) {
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
            var (min, max, text) = boxes[i];
            Assert.True(min.X >= -0.5f && min.Y >= -0.5f && max.X <= size.X + 0.5f && max.Y <= size.Y + 0.5f, $"{what}: '{text}' lies outside the canvas: {min} {max}");
            for (int j = 0; j < i; j++)
                Assert.False(min.X < boxes[j].Max.X - 0.5f && max.X > boxes[j].Min.X + 0.5f && min.Y < boxes[j].Max.Y - 0.5f && max.Y > boxes[j].Min.Y + 0.5f, $"{what}: '{text}' overlaps '{boxes[j].Text}'");
        }
    }
}
