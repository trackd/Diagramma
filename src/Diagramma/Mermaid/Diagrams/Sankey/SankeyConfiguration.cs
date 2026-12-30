using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;
using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;

namespace Diagramma.Mermaid.Diagrams.Sankey;

/// <summary>Sankey colours, size, labels and alignment.</summary>
internal static class SankeyConfiguration {
    internal static (string? LinkColor, SourceSpan Span, Dictionary<string, string> NodeColors) SankeyColors(MermaidDocument document) {
        Found found = Read(document);
        return (found.SankeyLinkColor, found.SankeySpan, found.SankeyNodeColors);
    }
    internal static (int? Width, int? Height, float? NodeWidth, float? NodePadding) SankeySize(MermaidDocument document) {
        Found found = Read(document);
        // Colours go by a node's name; one value for all of them names none.
        if (found.SankeySizes.TryGetValue("nodeColors", out var colors))
            SequenceWarning(document, colors.Span);
        float? width = Length("width", 1), height = Length("height", 1);
        return (width.HasValue ? (int)Math.Ceiling(width.Value) : null, height.HasValue ? (int)Math.Ceiling(height.Value) : null,
            Length("nodeWidth", 0), Length("nodePadding", 0));

        float? Length(string key, float minimum) {
            if (!found.SankeySizes.TryGetValue(key, out var setting))
                return null;
            if (float.TryParse(setting.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && value >= minimum && value <= 16384)
                return value;
            SequenceWarning(document, setting.Span);
            return null;
        }
    }
    internal static (bool? ShowValues, string? Prefix, string? Suffix) SankeyLabels(MermaidDocument document) {
        Found found = Read(document);
        bool? showValues;
        if (found.SankeyShowValues is not null && found.SankeyShowValuesIsString) {
            SequenceWarning(document, found.SankeyShowValuesSpan);
            showValues = null;
        }
        else
            showValues = ThemeReader.Boolean(document, found.SankeyShowValues, found.SankeyShowValuesSpan).Value;
        return (showValues, Text(found.SankeyPrefix), Text(found.SankeySuffix));

        string? Text((string Value, SourceSpan Span, bool IsString)? setting) {
            if (setting is null)
                return null;
            if (setting.Value.IsString && Renderable(setting.Value.Value))
                return setting.Value.Value;
            SequenceWarning(document, setting.Value.Span);
            return null;
        }

        static bool Renderable(string value) {
            for (int i = 0; i < value.Length; i++) {
                char character = value[i];
                if (character is '\ufffe' or '\uffff' || character < ' ' && character is not ('\t' or '\n' or '\r'))
                    return false;
                if (char.IsHighSurrogate(character)) {
                    if (i + 1 >= value.Length || !char.IsLowSurrogate(value[++i]))
                        return false;
                }
                else if (char.IsLowSurrogate(character))
                    return false;
            }
            return true;
        }
    }
    internal static string? SankeyAlignment(MermaidDocument document) {
        Found found = Read(document);
        if (found.SankeyAlignment is null)
            return null;
        if (found.SankeyAlignment is "justify" or "left" or "right" or "center")
            return found.SankeyAlignment;
        SequenceWarning(document, found.SankeyAlignmentSpan);
        return null;
    }
    /// <summary><c>sankey.labelStyle: outlined</c>: labels beside their node away from the busiest layer; <c>legacy</c> (the default) by canvas half.</summary>
    internal static bool SankeyOutlinedLabels(MermaidDocument document) {
        Found found = Read(document);
        if (found.SankeyLabelStyle is not { } style)
            return false;
        if (style.IsString && style.Value is "outlined" or "legacy")
            return style.Value == "outlined";
        SequenceWarning(document, style.Span);
        return false;
    }
}
