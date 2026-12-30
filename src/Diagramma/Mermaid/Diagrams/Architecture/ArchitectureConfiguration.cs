using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;
using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Diagrams.Architecture;

/// <summary>Architecture geometry.</summary>
internal static class ArchitectureConfiguration {
    internal static (float? Padding, float? IconSize) ArchitectureGeometry(MermaidDocument document) {
        if (!HasConfiguration(document))
            return default;
        Span<Setting> values = stackalloc Setting[(int)Key.Count];
        values.Clear();
        ReadNumbers(document, values);
        return (Length(document, values, Key.ArchitecturePadding), Length(document, values, Key.ArchitectureIconSize));
    }
}
