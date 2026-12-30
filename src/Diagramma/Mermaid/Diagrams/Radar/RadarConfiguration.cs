using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;
using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;

namespace Diagramma.Mermaid.Diagrams.Radar;

/// <summary>Radar factors, canvas and paint.</summary>
internal static class RadarConfiguration {
    /// <summary>
    /// The axis and label factors and the curve tension. A value that is not a number, or is below 0, or a tension past 1,
    /// warns and keeps Mermaid 13's default (config.ts RANGES). A factor past 10, which Mermaid 13 draws as written, is held to
    /// 10 with a <see cref="DiagnosticCode.ValueOutOfRange"/> warning: ten radii already reach past the largest raster.
    /// </summary>
    internal static (float? AxisScale, float? LabelScale, float? Tension) RadarFactors(MermaidDocument document) {
        Found found = Read(document);
        return (Factor("axisScaleFactor", 10, true), Factor("axisLabelFactor", 10, true), Factor("curveTension", 1, false));

        float? Factor(string key, float maximum, bool held) {
            if (!found.RadarFactors.TryGetValue(key, out var setting))
                return null;
            if (TryNonNegativeNumber(setting.Value, out float value) && (value <= maximum || held)) {
                if (value <= maximum)
                    return value;
                document.WarnOnce(setting.Span, DiagnosticCode.ValueOutOfRange);
                return maximum;
            }
            SequenceWarning(document, setting.Span);
            return null;
        }
    }
    internal static Layout.Pixels.Drawing.RadarCanvas? RadarCanvas(MermaidDocument document) {
        Found found = Read(document);
        bool configured = false;
        float width = Length("width", 600, 1), height = Length("height", 600, 1);
        float top = Length("marginTop", 50, 0), right = Length("marginRight", 50, 0);
        float bottom = Length("marginBottom", 50, 0), left = Length("marginLeft", 50, 0);
        return configured ? new(width, height, top, right, bottom, left) : null;

        float Length(string key, float fallback, float minimum) {
            if (!found.RadarFactors.TryGetValue(key, out var setting))
                return fallback;
            if (TryNonNegativeNumber(setting.Value, out float value) && value >= minimum) {
                configured = true;
                if (value <= MaxLength)
                    return value;
                // A length past the largest raster's side is held to it ("configuration numbers").
                document.WarnOnce(setting.Span, DiagnosticCode.ValueOutOfRange);
                return MaxLength;
            }
            SequenceWarning(document, setting.Span);
            return fallback;
        }
    }
    /// <summary>
    /// The radar tokens with the author's <c>radar*</c> theme variables over Mermaid 13's defaults; an
    /// unreadable value (not a number, a negative size, an opacity past 1) warns and keeps the default.
    /// </summary>
    internal static Charts.Drawing.RadarPaint RadarPaint(MermaidDocument document, in LayoutSettings options) {
        Charts.Drawing.RadarPaint paint = Charts.Drawing.RadarPaint.Default;
        if (!options.ReadsSourceTheme || !HasConfiguration(document))
            return paint;
        Found found = Read(document);
        IReadOnlyDictionary<string, string> variables = options.ResolvedThemeVariables ?? found.Variables;
        return paint with {
            AxisStrokeWidth = Number("radarAxisStrokeWidth", "radar.axisStrokeWidth", paint.AxisStrokeWidth, size: true),
            AxisLabelFontSize = Number("radarAxisLabelFontSize", "radar.axisLabelFontSize", paint.AxisLabelFontSize, size: true),
            CurveOpacity = Number("radarCurveOpacity", "radar.curveOpacity", paint.CurveOpacity, size: false),
            CurveStrokeWidth = Number("radarCurveStrokeWidth", "radar.curveStrokeWidth", paint.CurveStrokeWidth, size: true),
            GraticuleOpacity = Number("radarGraticuleOpacity", "radar.graticuleOpacity", paint.GraticuleOpacity, size: false),
            GraticuleStrokeWidth = Number("radarGraticuleStrokeWidth", "radar.graticuleStrokeWidth", paint.GraticuleStrokeWidth, size: true),
            LegendBoxSize = Number("radarLegendBoxSize", "radar.legendBoxSize", paint.LegendBoxSize, size: true),
            LegendFontSize = Number("radarLegendFontSize", "radar.legendFontSize", paint.LegendFontSize, size: true),
        };

        // The flat variable, or the nested themeVariables.radar one Mermaid 13 also reads (theming.md's `radar:` block).
        float Number(string flat, string nested, float fallback, bool size) {
            string name = variables.ContainsKey(flat) ? flat : nested;
            if (!variables.TryGetValue(name, out string? value))
                return fallback;
            // A size may be written in px and an opacity in per cent.
            ReadOnlySpan<char> text = value.AsSpan().Trim();
            bool percent = !size && text.EndsWith('%');
            text = percent ? text[..^1] : size && text.EndsWith("px") ? text[..^2] : text;
            if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) && float.IsFinite(number)
                && number >= 0 && number <= (size ? 1000 : percent ? 100 : 1))
                return percent ? number / 100 : number;
            VariableWarning(document, found, name);
            return fallback;
        }
    }
}
