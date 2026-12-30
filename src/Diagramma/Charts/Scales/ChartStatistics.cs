namespace Diagramma.Charts.Scales;

/// <summary>The five numbers of a box plot.</summary>
internal readonly record struct BoxSummary(double FirstQuartile, double Median, double ThirdQuartile, double LowerWhisker, double UpperWhisker);

/// <summary>From fullscreen's <c>ChartStatistics</c>: quantiles by linear interpolation (R's type 7) and Tukey's whiskers.</summary>
internal static class ChartStatistics {
    /// <param name="sorted">At least one value, in order.</param>
    internal static BoxSummary Summarize(ReadOnlySpan<double> sorted) {
        double q1 = Quantile(sorted, 0.25), median = Quantile(sorted, 0.5), q3 = Quantile(sorted, 0.75), reach = 1.5 * (q3 - q1);
        int lower = 0, upper = sorted.Length - 1;
        while (lower < upper && sorted[lower] < q1 - reach)
            lower++;
        while (upper > lower && sorted[upper] > q3 + reach)
            upper--;
        return new(q1, median, q3, sorted[lower], sorted[upper]);
    }

    private static double Quantile(ReadOnlySpan<double> sorted, double fraction) {
        double position = (sorted.Length - 1) * fraction;
        int index = (int)position;
        double weight = position - index;
        return (sorted[index] * (1 - weight)) + (sorted[Math.Min(index + 1, sorted.Length - 1)] * weight);
    }
}
