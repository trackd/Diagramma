using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;
using static Diagramma.Mermaid.Parsing.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.ThemeReader;
using Setting = Diagramma.Mermaid.Parsing.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Diagrams.Block;

/// <summary>Block padding.</summary>
internal static class BlockConfiguration {
    internal static float? BlockPadding(MermaidDocument document) {
        if (!HasConfiguration(document))
            return null;
        Span<Setting> values = stackalloc Setting[(int)Key.Count];
        values.Clear();
        ReadNumbers(document, values);
        return Length(document, values, Key.BlockPadding);
    }
}
