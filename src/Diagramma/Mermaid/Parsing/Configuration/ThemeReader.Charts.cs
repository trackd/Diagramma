using Diagramma.Layout.Pixels;
using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;

namespace Diagramma.Mermaid.Parsing.Configuration;

/// <summary>Chart helpers the per-type readers share, and the xychart visibility the configuration scan caches.</summary>
internal static partial class ThemeReader {
    internal readonly record struct CartesianVisibilityValues(bool? ShowTitle, bool? ShowLegend,
        Charts.ChartAxisParts XHidden = default, Charts.ChartAxisParts YHidden = default, Charts.Drawing.CartesianTypography? Typography = null,
        bool? ShowDataLabels = null, bool? OutsideDataLabels = null, SourceSpan DataLabelSpan = default, float? PlotReservedSpacePercent = null);

    /// <summary>The palette slot a variable named <paramref name="name"/> followed by a slot number names, below twelve.</summary>
    internal static bool VariableSlot(ReadOnlySpan<char> key, ReadOnlySpan<char> name, out int slot) {
        slot = -1;
        if (!key.StartsWith(name, StringComparison.Ordinal))
            return false;
        ReadOnlySpan<char> digits = key[name.Length..];
        // Mermaid names slots without leading zeros: cScale3, not cScale03.
        return digits is [>= '0' and <= '9'] or ['1', >= '0' and <= '9'] && int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out slot) &&
            slot < Charts.Drawing.TreemapPaint.Slots;
    }

    /// <summary>Reads a color variable into <paramref name="color"/>; <see langword="false"/> when it is unreadable.</summary>
    internal static bool VariableColor(ReadOnlySpan<char> value, int background, ref int? color) {
        if (!ThemeVariables.TryColor(value, background, out int rgb))
            return false;
        color = rgb;
        return true;
    }

    /// <summary>Reads a size in pixels, bare or with <c>px</c>, into <paramref name="size"/>; <see langword="false"/> when unreadable.</summary>
    internal static bool VariableSize(ReadOnlySpan<char> value, ref float? size) {
        if (value.EndsWith("px"))
            value = value[..^2];
        if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) || !float.IsFinite(number) || number is < 0 or > 256)
            return false;
        size = number;
        return true;
    }

    /// <summary>Reads an opacity, a number or a percentage, clamped to 0–1, into <paramref name="opacity"/>; <see langword="false"/> when unreadable.</summary>
    internal static bool VariableOpacity(ReadOnlySpan<char> value, ref float? opacity) {
        value = value.Trim();
        bool percent = value.EndsWith('%');
        if (percent)
            value = value[..^1];
        if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) || !float.IsFinite(number))
            return false;
        opacity = Math.Clamp(percent ? number / 100 : number, 0, 1);
        return true;
    }
}
