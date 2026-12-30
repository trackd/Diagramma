namespace Diagramma.Rendering.Scenes;

internal enum SeriesKind { Bar, Line }
internal sealed record Series(SeriesKind Kind, string? Name, ReadOnlyMemory<double> Values, TextColor Color) {
    internal int SourceRow { get; init; } = -1;
}

/// <summary>The interpolation a chart axis places its values with.</summary>
internal static class CartesianPlot {
    internal static double Ratio(double from, double to, double value) {
        double denominator = to - from;
        double numerator = value - from;
        if (double.IsFinite(denominator) && double.IsFinite(numerator))
            return numerator / denominator;
        double scale = Math.Max(1, Math.Max(Math.Abs(from), Math.Abs(to)));
        return ((value / scale) - (from / scale)) / ((to / scale) - (from / scale));
    }

    internal static double Lerp(double from, double to, double fraction) => (from * (1 - fraction)) + (to * fraction);
}
