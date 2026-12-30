using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;
using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;

namespace Diagramma.Mermaid.Diagrams.Ishikawa;

/// <summary>Ishikawa padding.</summary>
internal static class IshikawaConfiguration {
    internal static float? IshikawaPadding(MermaidDocument document) {
        Found found = Read(document);
        if (!found.IshikawaOptions.TryGetValue("diagramPadding", out var setting))
            return null;
        if (TryNonNegativeNumber(setting.Value, out float value) && value <= 10000)
            return value;
        SequenceWarning(document, setting.Span);
        return null;
    }
}
