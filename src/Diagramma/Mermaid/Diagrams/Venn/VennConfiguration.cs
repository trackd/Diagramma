using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;

namespace Diagramma.Mermaid.Diagrams.Venn;

/// <summary>Venn canvas settings.</summary>
internal static class VennConfiguration {
    internal static (float Width, float Height, float Padding, bool Debug) VennCanvas(MermaidDocument document) {
        Found found = Read(document);
        return (Length("width", 800, 1), Length("height", 450, 1), Length("padding", 15, 0),
            found.VennOptions.TryGetValue("useDebugLayout", out (string Value, SourceSpan Span, bool IsString) debug) && !debug.IsString && debug.Value == "true");

        float Length(string key, float fallback, float minimum) {
            if (!found.VennOptions.TryGetValue(key, out (string Value, SourceSpan Span, bool IsString) setting))
                return fallback;
            if (TryNonNegativeNumber(setting.Value, out float value) && value >= minimum && value <= 10000)
                return value;
            SequenceWarning(document, setting.Span);
            return fallback;
        }
    }
}
