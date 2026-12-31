using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;

namespace Diagramma.Mermaid.Diagrams.Cynefin;

/// <summary>Cynefin descriptions, canvas and boundaries.</summary>
internal static class CynefinConfiguration {
    internal static bool? CynefinDescriptions(MermaidDocument document) {
        Found found = Read(document);
        if (found.CynefinDescriptions is not { } setting)
            return null;
        if (setting.IsString)
            return setting.Value.Length > 0;
        if (setting.Value is "false" or "null" || setting.Value.Length == 0)
            return false;
        return !double.TryParse(setting.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) || number != 0;
    }
    internal static (float Width, float Height, float Padding)? CynefinCanvas(MermaidDocument document) {
        Found found = Read(document);
        bool configured = false;
        float width = Length("width", 800, 1), height = Length("height", 600, 1), padding = Length("padding", 40, 0);
        return configured ? (width, height, padding) : null;

        float Length(string key, float fallback, float minimum) {
            if (!found.CynefinSizes.TryGetValue(key, out (string Value, SourceSpan Span, bool IsString) setting))
                return fallback;
            if (!setting.IsString && float.TryParse(setting.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) &&
                float.IsFinite(value) && value >= minimum && value <= 10000) {
                configured = true;
                return value;
            }
            SequenceWarning(document, setting.Span);
            return fallback;
        }
    }
    internal static (float? Amplitude, double? Seed) CynefinBoundaries(MermaidDocument document) {
        Found found = Read(document);
        float? amplitude = null;
        double? seed = null;
        if (found.CynefinBoundaryOptions.TryGetValue("boundaryAmplitude", out (string Value, SourceSpan Span, bool IsString) wave)) {
            if (!wave.IsString && double.TryParse(wave.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && !double.IsNaN(value)) {
                double clamped = Math.Clamp(value, 0, 50);
                amplitude = (float)clamped;
                if (clamped != value)
                    SequenceWarning(document, wave.Span);
            }
            else {
                SequenceWarning(document, wave.Span);
            }
        }
        if (found.CynefinBoundaryOptions.TryGetValue("seed", out (string Value, SourceSpan Span, bool IsString) random)) {
            if (!random.IsString && double.TryParse(random.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && double.IsFinite(value))
                seed = value;
            else
                SequenceWarning(document, random.Span);
        }
        return (amplitude, seed);
    }
}
