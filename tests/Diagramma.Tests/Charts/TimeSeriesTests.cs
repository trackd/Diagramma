using Diagramma.Charts;

namespace Diagramma.Tests.Charts;

/// <summary>The history behind monitoring charts.</summary>
[Collection(SerialAllocations.Name)]
public sealed class TimeSeriesTests {
    private static readonly DateTimeOffset s_start = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private static DateTimeOffset At(double seconds) => s_start.AddSeconds(seconds);

    private static double?[] Values(TimeSeries series) => [.. Enumerable.Range(0, series.Count).Select(i => series[i].Value)];

    [Fact]
    public void KeepsTheNewest() {
        var series = new TimeSeries(3);
        Assert.Null(series.Latest);
        for (int i = 0; i < 10; i++)
            Assert.True(series.Add(At(i), i));
        Assert.Equal([7, 8, 9], Values(series));
        Assert.Equal((At(9), At(7)), (series.Latest, series[0].Time));
    }

    [Fact]
    public void KeepsItsWindow() {
        var series = new TimeSeries(100, TimeSpan.FromSeconds(5));
        for (int i = 0; i < 20; i++)
            series.Add(At(i), i);
        Assert.Equal([14, 15, 16, 17, 18, 19], Values(series));
        // A long pause leaves the newest alone.
        series.Add(At(1000), 1);
        Assert.Equal([1], Values(series));
    }

    [Fact]
    public void ReplacesTheNewest_AndIgnoresOlderOnes() {
        var series = new TimeSeries();
        series.Add(At(1), 1);
        Assert.True(series.Add(At(1), 2));
        Assert.False(series.Add(At(0), 3));
        Assert.Equal([2], Values(series));
    }

    [Fact]
    public void WhatIsNotAValue_IsAGap() {
        var series = new TimeSeries();
        foreach ((double? value, int i) in new double?[] { 1, null, double.NaN, double.PositiveInfinity, -2 }.Select(static (v, i) => (v, i)))
            series.Add(At(i), value);
        Assert.Equal([1, null, null, null, -2], Values(series));
    }

    [Fact]
    public void Nearest() {
        var series = new TimeSeries(4);
        Assert.Equal(-1, series.Nearest(At(0)));
        for (int i = 0; i < 6; i++)
            series.Add(At(i * 10), i);
        foreach ((double seconds, int index) in new[] { (-100.0, 0), (20, 0), (24, 0), (25, 0), (26, 1), (44, 2), (50, 3), (1000, 3) })
            Assert.Equal(index, series.Nearest(At(seconds)));
    }

    [Fact]
    public void CopiesInOrder_AcrossTheRingsEnd() {
        var series = new TimeSeries(5);
        double[] x = [], y = [];
        Assert.Equal(0, series.CopyTo(ref x, ref y));
        for (int i = 0; i < 8; i++)
            series.Add(At(i), i);
        Assert.Equal(5, series.CopyTo(ref x, ref y));
        Assert.Equal([3, 4, 5, 6, 7], y.Take(5));
        Assert.Equal(Enumerable.Range(3, 5).Select(i => TimeSeries.ToSeconds(At(i))), x.Take(5));
    }

    [Fact]
    public void VersionChanges_AndClearForgets() {
        var series = new TimeSeries();
        long before = series.Version;
        series.Add(At(0), 1);
        Assert.NotEqual(before, before = series.Version);
        series.Add(At(-1), 1);
        Assert.Equal(before, series.Version);
        series.Clear();
        Assert.NotEqual(before, series.Version);
        Assert.Equal(0, series.Count);
    }

    [Fact]
    public void Seconds_AreExactToAMicrosecond() {
        foreach (DateTimeOffset time in new[] { s_start, s_start.AddMicroseconds(16), DateTimeOffset.MinValue, new DateTimeOffset(9999, 12, 31, 0, 0, 0, TimeSpan.Zero) })
            Assert.InRange((TimeSeries.ToTime(TimeSeries.ToSeconds(time)) - time).Duration(), TimeSpan.Zero, TimeSpan.FromMicroseconds(40));
        Assert.Equal(TimeSpan.Zero, TimeSeries.ToTime(double.MaxValue).Offset);
    }

    [Fact]
    public void RefusesWhatIsTooSmall() {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TimeSeries(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TimeSeries(10, TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TimeSeries()[0]);
    }

    [Fact]
    public void AddingAndCopying_AllocateNothing() {
        var series = new TimeSeries(64, TimeSpan.FromSeconds(30));
        double[] x = new double[64], y = new double[64];
        int i = 0;
        Assert.Equal(0, Allocations.Measure(() => {
            series.Add(At(i++), i);
            series.CopyTo(ref x, ref y);
        }));
    }

    [Fact]
    public async Task ManyThreads_MayAdd_WhileOthersDraw() {
        var series = new TimeSeries(512);
        var model = new ChartModel();
        (model.XAxis.Scale, model.ShowLegend) = (ChartScale.Time, false);
        model.Series.Add(new ChartSeries(series, ChartKind.Area));
        using var stop = new CancellationTokenSource();
        Task[] writers = [.. Enumerable.Range(0, 3).Select(_ => Task.Run(() => {
            for (int i = 0; !stop.IsCancellationRequested; i++)
                series.Add(DateTimeOffset.UtcNow, i % 100);
        }))];
        for (int i = 0; i < 100; i++)
            model.Arrange(new ChartOptions { Width = 300, Height = 100 });
        await stop.CancelAsync();
        await Task.WhenAll(writers);
        double[] x = [], y = [];
        int count = series.CopyTo(ref x, ref y);
        Assert.Equal(x.Take(count).Order(), x.Take(count));
    }
}
