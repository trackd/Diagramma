using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;
using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Diagrams.Pie;

/// <summary>Pie options, opacity and paint.</summary>
internal static class PieConfiguration {
    internal static (float Hole, float TextPosition, string LegendPosition, string Highlight) PieOptions(MermaidDocument document) {
        Found found = Read(document);
        string position = "right";
        if (found.PieOptions.TryGetValue("legendPosition", out var legend)) {
            if (legend.IsString && legend.Value is "top" or "bottom" or "left" or "right" or "center")
                position = legend.Value;
            else
                document.Report(DiagnosticSeverity.Warning, legend.Span, DiagnosticCode.NotRendered);
        }
        string highlight = "";
        if (found.PieOptions.TryGetValue("highlightSlice", out var selected)) {
            if (selected.IsString)
                highlight = selected.Value;
            // `hover` is taken, but a drawing has no hover styles, which Mermaid 13 says too (diagram-pie render/render.ts).
            if (!selected.IsString || highlight == "hover")
                document.Report(DiagnosticSeverity.Warning, selected.Span, DiagnosticCode.NotRendered);
        }
        return (Setting("donutHole", 0, true), Setting("textPosition", 0.75f, false), position, highlight);

        float Setting(string key, float fallback, bool hole) {
            if (!found.PieOptions.TryGetValue(key, out var setting))
                return fallback;
            if (!setting.IsString && float.TryParse(setting.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                && float.IsFinite(value) && (!hole || value >= 0 && value <= 0.9f))
                return value;
            document.Report(DiagnosticSeverity.Warning, setting.Span, DiagnosticCode.NotRendered);
            return fallback;
        }
    }
    /// <summary>The <c>pie1</c>…<c>pie12</c> theme variables, by slot.</summary>
    private static readonly string[] s_slotKeys = ["pie1", "pie2", "pie3", "pie4", "pie5", "pie6", "pie7", "pie8", "pie9", "pie10", "pie11", "pie12"];

    /// <summary>Mermaid 13's <c>redux</c> and <c>neo</c> <c>seriesColorArray</c> slots 0–11 (core/src/theme/specs/redux.ts REDUX_SERIES).</summary>
    private static ReadOnlySpan<int> ReduxSeries => [0xececfe, 0xe9e9f1, 0xffffff, 0xbcbcfb, 0xcacadd, 0xfcfccf, 0xfbbcfb, 0xbcfbfb, 0xfeecec, 0xf98bf9, 0x8bf9f9, 0xfbbcbc];

    /// <summary><c>redux-color</c>'s slots 0–11: its Tailwind-300 <c>cScale</c> (core/src/theme/specs/palettes.ts TAILWIND_300).</summary>
    private static ReadOnlySpan<int> Tailwind300 => [0xf4a8ff, 0x46ecd5, 0xffb86a, 0xdab2ff, 0x7bf1a8, 0xc4b4ff, 0xffa2a2, 0xffdf20, 0xa3b3ff, 0xbbf451, 0x74d4ff, 0xffa1ad];

    /// <summary>
    /// Under the light <c>redux</c>, <c>neo</c> and <c>redux-color</c> themes a slice is the theme's series colour (diagram-pie
    /// theme/table.ts: <c>pie&lt;n&gt;</c> is <c>seriesColorArray&lt;n-1&gt;</c>, with the classic sizes, 0.7 opacity and black
    /// outlines), which those themes write themselves; Diagramma draws them on the classic default otherwise. An author's
    /// <c>pie&lt;n&gt;</c> keeps its slot.
    /// </summary>
    internal static LayoutSettings FamilyPalette(MermaidDocument document, in LayoutSettings options) {
        if (!options.ReadsSourceTheme || options.Theme is not { } theme || !HasConfiguration(document))
            return options;
        Found found = Read(document);
        ReadOnlySpan<int> series = found.Theme switch {
            "redux" or "neo" => ReduxSeries,
            "redux-color" => Tailwind300,
            _ => default,
        };
        if (series.IsEmpty)
            return options;
        var variables = options.ResolvedThemeVariables ?? found.Variables;
        var pie = new int[series.Length];
        for (int i = 0; i < pie.Length; i++)
            pie[i] = variables.ContainsKey(s_slotKeys[i]) ? theme.Pie[i % theme.Pie.Count] : series[i];
        return options with { Theme = theme with { Pie = pie } };
    }

    /// <summary>The author's <c>pieOpacity</c>, 0 to 1, if set and readable; an unreadable value warns.</summary>
    internal static float? PieOpacity(MermaidDocument document, in LayoutSettings options) {
        if (!options.ReadsSourceTheme || !HasConfiguration(document))
            return null;
        Found found = Read(document);
        if (!(options.ResolvedThemeVariables ?? found.Variables).TryGetValue("pieOpacity", out string? value))
            return null;
        float? opacity = null;
        if (VariableOpacity(value, ref opacity))
            return opacity;
        VariableWarning(document, found, "pieOpacity");
        return null;
    }
    /// <summary>
    /// The author's <c>pieStroke1</c>…<c>pieStroke12</c>, <c>pieEmptyStrokeColor</c> and <c>pieLegendStrokeWidth</c>;
    /// an unreadable value warns and leaves its entry to the theme family.
    /// </summary>
    internal static Charts.Drawing.PiePaint PiePaint(MermaidDocument document, in LayoutSettings options) {
        if (!options.ReadsSourceTheme || !HasConfiguration(document))
            return Charts.Drawing.PiePaint.None;
        Found found = Read(document);
        IReadOnlyDictionary<string, string> variables = options.ResolvedThemeVariables ?? found.Variables;
        Charts.Drawing.PiePaint? paint = null;
        foreach ((string key, string value) in variables) {
            if (!key.StartsWith("pie", StringComparison.Ordinal))
                continue;
            ReadOnlySpan<char> name = key.AsSpan(3);
            bool read;
            if (name is "EmptyStrokeColor") {
                read = ThemeVariables.TryColorComponents(value, out int rgb, out double alpha);
                if (read)
                    (paint ??= new()).EmptyStroke = Ink(rgb, alpha);
            }
            else if (name is "StrokeWidth" or "OuterStrokeWidth" or "TitleTextSize" or "SectionTextSize" or "LegendTextSize") {
                // diagram-pie theme/table.ts SIZES, read by layout/layout.ts: the fonts and the two outlines.
                float? size = null;
                read = VariableSize(value, ref size);
                if (read) {
                    paint ??= new();
                    _ = name switch {
                        "StrokeWidth" => paint.StrokeWidth = size,
                        "OuterStrokeWidth" => paint.OuterStrokeWidth = size,
                        "TitleTextSize" => paint.TitleSize = size,
                        "SectionTextSize" => paint.SectionSize = size,
                        _ => paint.LegendSize = size,
                    };
                }
            }
            else if (name is "LegendStrokeWidth") {
                float? width = null;
                read = VariableSize(value, ref width);
                if (read)
                    (paint ??= new()).LegendStrokeWidth = width;
            }
            else if (name.StartsWith("Stroke") && int.TryParse(name[6..], NumberStyles.None, CultureInfo.InvariantCulture, out int slot)
                && slot is >= 1 and <= Charts.Drawing.PiePaint.Slots) {
                read = ThemeVariables.TryColorComponents(value, out int rgb, out double alpha);
                if (read)
                    (paint ??= new()).SetStroke(slot - 1, Ink(rgb, alpha));
            }
            else
                continue;
            if (!read)
                VariableWarning(document, found, key);
        }
        return paint ?? Charts.Drawing.PiePaint.None;

        static Rendering.RgbaColor Ink(int rgb, double alpha) => new(rgb, (byte)Math.Round(Math.Clamp(alpha, 0, 1) * 255));
    }
}
