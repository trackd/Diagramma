using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Diagrams.TreeView;

/// <summary>Tree view settings, paint and icon mappings.</summary>
internal static class TreeViewConfiguration {
    internal readonly record struct TreeViewMetrics(float? RowIndent, float? PaddingX, float? PaddingY, float? LineThickness, bool? ShowIcons);

    internal static TreeViewMetrics TreeViewGeometry(MermaidDocument document) {
        if (!HasConfiguration(document))
            return default;
        Span<Setting> values = stackalloc Setting[(int)Key.Count];
        values.Clear();
        ReadNumbers(document, values);
        return new(Length(document, values, Key.TreeViewRowIndent), Length(document, values, Key.TreeViewPaddingX),
            Length(document, values, Key.TreeViewPaddingY), Length(document, values, Key.TreeViewLineThickness),
            Boolean(document, values[(int)Key.TreeViewShowIcons]));
    }

    internal static TreeViewAppearance TreeViewPaint(MermaidDocument document, in LayoutSettings options) {
        TreeViewAppearance paint = default;
        if (!options.ReadsSourceTheme || !HasConfiguration(document))
            return paint;
        foreach (RoleSetting<TreeViewAppearance.Role> setting in RoleSettings(document, TreeViewAppearance.Parse)) {
            if (setting.Value is not { } value)
                continue;
            value = Resolved(options, TreeViewAppearance.Name(setting.Role), value);
            if (setting.Role == TreeViewAppearance.Role.LabelSize) {
                if (TryFontSize(value, options.Font.Size, out float size))
                    paint.FontSize = size;
                else
                    SequenceWarning(document, setting.Span);
            }
            else if (value.Equals("transparent", StringComparison.OrdinalIgnoreCase)) {
                paint[setting.Role] = default(RgbaColor);
            }
            else if (ThemeVariables.TryColorComponents(value, out int rgb, out double alpha)) {
                paint[setting.Role] = new RgbaColor(rgb, (byte)Math.Round(alpha * 255, MidpointRounding.AwayFromZero));
            }
            else {
                SequenceWarning(document, setting.Span);
            }
        }
        return paint;
    }

    internal static ReadOnlySpan<TreeViewIconMapping> TreeViewIconMappings(MermaidDocument document) {
        if (!HasConfiguration(document))
            return default;
        if (document.Filled<TreeViewIconMapping>() is not { } cache) {
            // Reads the icons too: a configuration read under a profile that ignores it has none.
            ReadSource(document);
            cache = document.Table<TreeViewIconMapping>();
        }
        foreach (TreeViewIconMapping mapping in cache.Items.Span) {
            if (mapping.Icon == TreeViewIcon.Invalid)
                SequenceWarning(document, mapping.Span);
        }
        return cache.Items.Span[1..];
    }

    internal static TreeViewIcon DetectTreeViewIcon(ReadOnlySpan<TreeViewIconMapping> mappings, ReadOnlySpan<char> name, out SourceSpan span) => DetectTreeViewIcon(mappings, name, out span, out _);

    internal static TreeViewIcon DetectTreeViewIcon(ReadOnlySpan<TreeViewIconMapping> mappings, ReadOnlySpan<char> name, out SourceSpan span, out string? decodedReference) {
        decodedReference = null;
        foreach (TreeViewIconMapping mapping in mappings) {
            if (!mapping.Extension && mapping.Name is not null && mapping.Icon is not (TreeViewIcon.Missing or TreeViewIcon.Invalid) && name.SequenceEqual(mapping.Name)) {
                span = mapping.Span;
                decodedReference = mapping.DecodedReference;
                return mapping.Icon;
            }
        }
        int dot = name.LastIndexOf('.');
        if (dot > 0) {
            ReadOnlySpan<char> extension = name[dot..];
            for (int pass = 0; pass < 2; pass++) {
                // The second pass drops the dot. Slicing before that pass, not after each one, never slices an empty
                // extension: a name ending in `.` has an extension of only the dot.
                if (pass == 1)
                    extension = extension[1..];
                foreach (TreeViewIconMapping mapping in mappings) {
                    // Extension keys are authored literally; only the filename extension is folded.
                    if (mapping.Extension && mapping.Name is { } key && mapping.Icon is not (TreeViewIcon.Missing or TreeViewIcon.Invalid) && LowercaseExtensionEquals(extension, key)) {
                        span = mapping.Span;
                        decodedReference = mapping.DecodedReference;
                        return mapping.Icon;
                    }
                }
            }
        }
        span = default;
        return TreeViewIcon.Missing;
    }

    internal static ReadOnlySpan<char> TreeViewIconReference(MermaidDocument document, SourceSpan span) {
        ReadOnlySpan<char> token = document.Text(span);
        return token.Length >= 2 && token[0] is '\'' or '"' ? token[1..^1] : token;
    }

    private static bool LowercaseExtensionEquals(ReadOnlySpan<char> extension, ReadOnlySpan<char> key) {
        if (extension.Length != key.Length)
            return false;
        for (int i = 0; i < extension.Length; i++) {
            if (char.ToLowerInvariant(extension[i]) != key[i])
                return false;
        }

        return true;
    }
}
