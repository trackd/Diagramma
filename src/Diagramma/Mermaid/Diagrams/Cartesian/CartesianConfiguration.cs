using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;
using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Diagrams.Cartesian;

/// <summary>XY chart visibility, typography, size and orientation.</summary>
internal static class CartesianConfiguration {
    internal static CartesianVisibilityValues CartesianVisibility(MermaidDocument document) {
        if (!HasConfiguration(document))
            return default;
        if (document.Filled<CartesianVisibilityValues>() is not { } cache) {
            using var caching = document.CacheConfiguration();
            cache = document.Table<CartesianVisibilityValues>();
            if (!cache.Filled) {
                cache.Items.Clear();
                Span<Setting> values = stackalloc Setting[(int)Key.Count];
                values.Clear();
                ReadNumbers(document, values);
                cache.Items.Add(CartesianVisibility(document, values));
                cache.Filled = true;
            }
        }
        return cache.Items[0];
    }
    internal static CartesianVisibilityValues CartesianVisibility(MermaidDocument document, ReadOnlySpan<Setting> values) =>
        new(ThemeReader.Boolean(document, values[(int)Key.CartesianShowTitle]), ThemeReader.Boolean(document, values[(int)Key.CartesianShowLegend]),
            CartesianHidden(document, values, Key.CartesianXShowTitle), CartesianHidden(document, values, Key.CartesianYShowTitle),
            CartesianTypography(document, values), ThemeReader.Boolean(document, values[(int)Key.CartesianShowDataLabel]),
            ThemeReader.Boolean(document, values[(int)Key.CartesianOutsideDataLabel]), values[(int)Key.CartesianShowDataLabel].Span,
            Length(document, values, Key.CartesianPlotReservedSpacePercent, 100));
    private static Charts.Drawing.CartesianTypography? CartesianTypography(MermaidDocument document, ReadOnlySpan<Setting> values) {
        float? title = Metric(Key.CartesianTitleFontSize, values), titlePadding = Metric(Key.CartesianTitlePadding, values, true);
        float? legend = Metric(Key.CartesianLegendFontSize, values), legendPadding = Metric(Key.CartesianLegendPadding, values, true);
        var x = new Charts.Drawing.CartesianAxisTypography(Metric(Key.CartesianXLabelFontSize, values), Metric(Key.CartesianXLabelPadding, values, true),
            Metric(Key.CartesianXTitleFontSize, values), Metric(Key.CartesianXTitlePadding, values, true), Angle(Key.CartesianXLabelRotation, values),
            Metric(Key.CartesianXTickLength, values, true), Metric(Key.CartesianXTickWidth, values, stroke: true), Metric(Key.CartesianXAxisLineWidth, values, stroke: true));
        var y = new Charts.Drawing.CartesianAxisTypography(Metric(Key.CartesianYLabelFontSize, values), Metric(Key.CartesianYLabelPadding, values, true),
            Metric(Key.CartesianYTitleFontSize, values), Metric(Key.CartesianYTitlePadding, values, true), Angle(Key.CartesianYLabelRotation, values),
            Metric(Key.CartesianYTickLength, values, true), Metric(Key.CartesianYTickWidth, values, stroke: true), Metric(Key.CartesianYAxisLineWidth, values, stroke: true));
        return title.HasValue || titlePadding.HasValue || legend.HasValue || legendPadding.HasValue || x != default || y != default
            ? new(title, titlePadding, legend, legendPadding, x, y) : null;

        float? Metric(Key key, ReadOnlySpan<Setting> settings, bool padding = false, bool stroke = false) {
            Setting setting = settings[(int)key];
            if (setting.Kind == Kind.Missing)
                return null;
            if (setting.Kind == Kind.Number && (padding ? setting.Value is >= 0 and <= 10000
                : stroke ? setting.Value is >= 0 and <= 256 : setting.Value is >= 1 and <= 256))
                return setting.Value;
            SequenceWarning(document, setting.Span);
            return null;
        }

        float Angle(Key key, ReadOnlySpan<Setting> settings) {
            Setting setting = settings[(int)key];
            if (setting.Kind == Kind.Invalid)
                SequenceWarning(document, setting.Span);
            return setting.Kind == Kind.Number ? setting.Value : 0;
        }
    }
    private static Charts.ChartAxisParts CartesianHidden(MermaidDocument document, ReadOnlySpan<Setting> values, Key first) {
        Charts.ChartAxisParts hidden = default;
        for (int i = 0; i < 4; i++)
            if (ThemeReader.Boolean(document, values[(int)first + i]) is false)
                hidden |= (Charts.ChartAxisParts)(1 << i);
        return hidden;
    }
    internal static (int Width, int Height) CartesianSize(MermaidDocument document) => CartesianSize(document, out _);
    internal static (int Width, int Height) CartesianSize(MermaidDocument document, out bool authoredWidth) {
        Found found = Read(document);
        int width = Dimension(found.CartesianWidth, found.CartesianWidthSpan, 700, out authoredWidth);
        return (width, Dimension(found.CartesianHeight, found.CartesianHeightSpan, 500, out _));

        int Dimension(string? value, SourceSpan span, int fallback, out bool valid) {
            valid = false;
            if (value is null)
                return fallback;
            if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) && number is >= 1 and <= 16384) {
                valid = true;
                return (int)Math.Ceiling(number);
            }
            SequenceWarning(document, span);
            return fallback;
        }
    }
    internal static bool? CartesianHorizontal(MermaidDocument document) {
        Found found = Read(document);
        if (found.CartesianOrientation is null)
            return null;
        if (found.CartesianOrientation == "horizontal")
            return true;
        if (found.CartesianOrientation != "vertical")
            SequenceWarning(document, found.CartesianOrientationSpan);
        return false;
    }
}
