using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;
using QuadrantAxisPosition = Diagramma.Charts.Content.QuadrantAxisPosition;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Diagrams.Quadrant;

/// <summary>Quadrant chart geometry.</summary>
internal static class QuadrantConfiguration {
    internal static QuadrantMetrics? QuadrantGeometry(MermaidDocument document) {
        if (!HasConfiguration(document))
            return null;
        Span<Setting> values = stackalloc Setting[(int)Key.Count];
        values.Clear();
        ReadNumbers(document, values);
        var metrics = new QuadrantMetrics {
            Width = Held(document, values, Key.ChartWidth),
            Height = Held(document, values, Key.ChartHeight),
            TitleFontSize = Held(document, values, Key.TitleFontSize),
            TitlePadding = Held(document, values, Key.TitlePadding),
            Padding = Held(document, values, Key.QuadrantPadding),
            XAxisPadding = Held(document, values, Key.XAxisPadding),
            YAxisPadding = Held(document, values, Key.YAxisPadding),
            XAxisFontSize = Held(document, values, Key.XAxisFontSize),
            YAxisFontSize = Held(document, values, Key.YAxisFontSize),
            QuadrantFontSize = Held(document, values, Key.QuadrantFontSize),
            QuadrantTopPadding = Held(document, values, Key.QuadrantTopPadding),
            PointTextPadding = Held(document, values, Key.PointTextPadding),
            PointFontSize = Held(document, values, Key.PointFontSize),
            PointRadius = Held(document, values, Key.PointRadius),
            InternalBorderWidth = Held(document, values, Key.InternalBorderWidth),
            ExternalBorderWidth = Held(document, values, Key.ExternalBorderWidth),
            XAxisPosition = Side(document, values[(int)Key.XAxisPosition], Kind.Top, Kind.Bottom),
            YAxisPosition = Side(document, values[(int)Key.YAxisPosition], Kind.Left, Kind.Right),
        };
        return metrics == default ? null : metrics;
    }
    // Mermaid 13 takes any non-negative number (diagram-quadrant config.ts, NON_NEGATIVE); the reader has already held each to its
    // key's range with a ValueOutOfRange warning ("configuration numbers" in deliberate-differences.json), so no lower cap applies.
    private static float? Held(MermaidDocument document, ReadOnlySpan<Setting> values, Key key) => Length(document, values, key, float.PositiveInfinity);
    private static QuadrantAxisPosition Side(MermaidDocument document, Setting setting, Kind first, Kind second) {
        if (setting.Kind == Kind.Missing)
            return default;
        if (setting.Kind == first || setting.Kind == second)
            return setting.Kind switch { Kind.Top => QuadrantAxisPosition.Top, Kind.Bottom => QuadrantAxisPosition.Bottom, Kind.Left => QuadrantAxisPosition.Left, _ => QuadrantAxisPosition.Right };
        SequenceWarning(document, setting.Span);
        return default;
    }
}
