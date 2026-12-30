using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;
using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Diagrams.Wardley;

/// <summary>Wardley geometry and plot padding.</summary>
internal static class WardleyConfiguration {
    internal readonly record struct WardleyMetrics(float? Width, float? Height, float? Padding, float? NodeRadius, float? LabelOffset, float? AxisFontSize, float? LabelFontSize, bool? ShowGrid, SourceSpan PaddingSpan);
    internal static WardleyMetrics WardleyGeometry(MermaidDocument document) {
        if (!HasConfiguration(document))
            return default;
        Span<Setting> values = stackalloc Setting[(int)Key.Count];
        values.Clear();
        ReadNumbers(document, values);
        return new(PositiveLength(document, values, Key.WardleyWidth), PositiveLength(document, values, Key.WardleyHeight),
            Length(document, values, Key.WardleyPadding), PositiveLength(document, values, Key.WardleyNodeRadius),
            Length(document, values, Key.WardleyLabelOffset), PositiveLength(document, values, Key.WardleyAxisFontSize),
            PositiveLength(document, values, Key.WardleyLabelFontSize), ThemeReader.Boolean(document, values[(int)Key.WardleyShowGrid]), values[(int)Key.WardleyPadding].Span);
    }
    internal static float WardleyPlotPadding(MermaidDocument document, in WardleyMetrics geometry, float width, float height) {
        float padding = geometry.Padding ?? 48;
        if (padding * 2 < MathF.Min(width, height))
            return padding;
        if (geometry.Padding.HasValue)
            SequenceWarning(document, geometry.PaddingSpan);
        return MathF.Min(width, height) > 96 ? 48 : 0;
    }
}
