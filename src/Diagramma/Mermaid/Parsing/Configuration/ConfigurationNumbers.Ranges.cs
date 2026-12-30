namespace Diagramma.Mermaid.Parsing.Configuration;

/// <summary>
/// The range each configuration number from the diagram text is held to (security audit finding 5). Front matter and
/// <c>%%{init}%%</c> can set any finite number, and some reach the layout unclamped: 120 bytes of <c>gantt.barHeight: 1e7</c> asked for
/// gigapixels. Mermaid 13's schema (core/schema/config.schema.yaml) has only minimums of 0, which its runtime does not enforce and
/// which the readers already apply where they read a non-negative number; the caps here are only what no drawing needs, recorded
/// in deliberate-differences.json ("Size limits", "configuration numbers").
/// </summary>
internal static partial class ConfigurationNumbers {
    /// <summary>The longest length a setting takes: the side of the largest raster, 16,384 px.</summary>
    internal const float MaxLength = 16_384;
    /// <summary>The largest font size a setting takes, in pixels.</summary>
    internal const float MaxFontSize = 1_024;

    private static readonly (float Min, float Max)[] s_ranges = Ranges();

    private static (float Min, float Max)[] Ranges() {
        var ranges = new (float Min, float Max)[(int)Key.Count];
        Key[] keys = Enum.GetValues<Key>();
        foreach (Key key in keys) {
            if (key is Key.None or Key.Count)
                continue;
            ranges[(int)key] = key switch {
                // Counts draw nothing larger (C4 reads a row count past the diagram as one row), and json.maxValueWidth has
                // its own range, 1 to 1,000,000, with its own warning.
                Key.C4ShapesPerRow or Key.C4BoundariesPerRow or Key.GitMainBranchOrder or Key.GanttNumberSectionStyles or Key.JsonCollapseDepth
                    or Key.JsonMaxValueWidth => (float.NegativeInfinity, float.PositiveInfinity),
                _ => Measure(key.ToString()),
            };
        }
        return ranges;
    }

    /// <summary>A key's range by what its name measures; unbounded for flags, choices and other kinds.</summary>
    private static (float Min, float Max) Measure(string name) =>
        name.EndsWith("FontSize", StringComparison.Ordinal) || name.EndsWith("IconSize", StringComparison.Ordinal) ? (-MaxFontSize, MaxFontSize)
        : name.EndsWith("Width", StringComparison.Ordinal) || name.EndsWith("Height", StringComparison.Ordinal) || name.Contains("Margin", StringComparison.Ordinal)
            || name.Contains("Padding", StringComparison.Ordinal) || name.EndsWith("Spacing", StringComparison.Ordinal) || name.EndsWith("Gap", StringComparison.Ordinal)
            || name.EndsWith("Radius", StringComparison.Ordinal) || name.EndsWith("Indent", StringComparison.Ordinal) || name.EndsWith("Offset", StringComparison.Ordinal)
            || name.EndsWith("Separation", StringComparison.Ordinal) || name.EndsWith("Thickness", StringComparison.Ordinal) || name.EndsWith("Length", StringComparison.Ordinal)
            ? (-MaxLength, MaxLength)
        : (float.NegativeInfinity, float.PositiveInfinity);

    /// <summary>The range of <paramref name="key"/>; unbounded for a key that measures nothing.</summary>
    internal static (float Min, float Max) Range(Key key) => (uint)key < (uint)s_ranges.Length ? s_ranges[(int)key] : (float.NegativeInfinity, float.PositiveInfinity);

    /// <summary>
    /// Holds every number of <paramref name="numbers"/> to its key's range: one outside is set to the nearer bound and reported as a
    /// <see cref="DiagnosticCode.ValueOutOfRange"/> warning at its value. The configuration readers call it once their numbers are read.
    /// </summary>
    internal static void ClampRanges(MermaidDocument document, Span<Setting> numbers) {
        for (int i = 1; i < numbers.Length && i < s_ranges.Length; i++) {
            ref Setting setting = ref numbers[i];
            if (setting.Kind != Kind.Number)
                continue;
            (float min, float max) = s_ranges[i];
            if (setting.Value >= min && setting.Value <= max)
                continue;
            setting = setting with { Value = Math.Clamp(setting.Value, min, max) };
            document.WarnOnce(setting.Span, DiagnosticCode.ValueOutOfRange);
        }
    }
}
