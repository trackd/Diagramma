using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Diagrams.Mindmap;

/// <summary>Mindmap colouring.</summary>
internal static class MindmapConfiguration {
    /// <summary><c>mindmap.colorBy: depth</c>: every node at one depth takes the same colour section.</summary>
    internal static bool MindmapColorByDepth(MermaidDocument document) {
        if (!HasConfiguration(document))
            return false;
        Span<Setting> values = stackalloc Setting[(int)Key.Count];
        values.Clear();
        ReadNumbers(document, values);
        return Boolean(document, values[(int)Key.MindmapColorBy]) == true;
    }

    /// <summary>
    /// How a mindmap is painted (packages/diagram-mindmap/src/theme/table.ts, render/paint.ts): its look flags, the root's ring and
    /// label weight under the tint, and per slot the authored <c>mindmapSectionFill&lt;k&gt;</c> and <c>mindmapSectionBorder&lt;k&gt;</c>.
    /// </summary>
    internal readonly record struct MindmapLook(bool Rounded, bool Outlined, bool BorderEdges, bool Tinted, float RootStrokeWidth, bool RootBold, int? RootFill, int? RootInk, int AuthoredScale);

    /// <summary>
    /// The theme family's mindmap tokens (classic: plain filled nodes and section edges; the Mermaid 13 themes: rounded, outlined and
    /// tinted nodes, edges in <c>lineColor</c>, a 3 px root ring and a semibold root label) with the author's variables over them.
    /// <paramref name="fills"/> and <paramref name="borders"/> receive the authored section colours by slot, -1 where unset.
    /// </summary>
    internal static MindmapLook MindmapTheme(MermaidDocument document, in LayoutSettings options, DiagramTheme theme, Span<int> fills, Span<int> borders) {
        // The redux and neo families outline their nodes in the slot colours, untinted (mindmapTintedNodes false), with a 2 px
        // root ring and a regular root label; neo's nodes are square and light neo's edges the section's (diagram-mindmap theme/table.ts mindmapBorderEdges).
        // A theme without an item palette paints every slot as its box (DiagramTheme.SlotStyle), so it takes the tinted path.
        bool modern = theme.Tokens.Family != ThemeFamily.Classic, indigo = theme.Tokens.Family == ThemeFamily.Indigo;
        bool neo = theme.Tokens.Family == ThemeFamily.Neo;
        bool rounded = modern && !neo, outlined = modern, borderEdges = modern && !(neo && theme.IsDark != true), tinted = indigo || theme.MonochromeSlots;
        float rootWidth = indigo ? 3 : modern ? 2 : 1;
        bool bold = indigo;
        int? root = null, rootInk = null;
        int scale = 0;
        fills.Fill(-1);
        borders.Fill(-1);
        if (options.ReadsSourceTheme && HasConfiguration(document)) {
            foreach ((string key, string value) in options.ResolvedThemeVariables ?? Read(document).Variables) {
                int? color = null;
                float? size = null;
                if (key == "git0" && VariableColor(value, theme.Background.Rgb, ref color))
                    root = color;
                else if (key == "gitBranchLabel0" && VariableColor(value, theme.Background.Rgb, ref color))
                    rootInk = color;
                else if (Slot(key, "cScale", out int set) && set < 12)
                    scale |= 1 << set;
                if (!key.StartsWith("mindmap", StringComparison.Ordinal))
                    continue;
                if (Slot(key, "mindmapSectionFill", out int slot) && slot is > 0 and < 12) {
                    if (VariableColor(value, theme.Background.Rgb, ref color))
                        fills[slot] = color!.Value;
                }
                else if (Slot(key, "mindmapSectionBorder", out slot) && slot is > 0 and < 12) {
                    if (VariableColor(value, theme.Background.Rgb, ref color))
                        borders[slot] = color!.Value;
                }
                else if (value is "true" or "false") {
                    bool on = value == "true";
                    switch (key) {
                        case "mindmapRoundedNodes":
                            rounded = on;
                            break;
                        case "mindmapOutlinedNodes":
                            outlined = on;
                            break;
                        case "mindmapBorderEdges":
                            borderEdges = on;
                            break;
                        case "mindmapTintedNodes":
                            tinted = on;
                            break;
                    }
                }
                else if (key == "mindmapRootStrokeWidth" && VariableSize(value, ref size)) {
                    rootWidth = size!.Value;
                }
                else if (key == "mindmapRootFontWeight") {
                    bold = value is "bold" or "bolder" || (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int weight) && weight >= 600);
                }
            }
        }
        // paint.ts: edges in nodeBorder only on outlined nodes; the tint only over the rounded, outlined look.
        // The Mermaid 13 themes' git0 (specs/redux.ts): #7373f8, white under the dark theme; the classic family's is the theme's.
        // gitBranchLabel0 labels the root; over an author's own git0 the theme's could vanish, so its text is picked to read there.
        rootInk ??= root is null ? theme.GitRootLabel : null;
        root ??= theme.MonochromeSlots ? theme.NodeFill.Rgb : modern ? theme.IsDark == true ? 0xffffff : 0x7373f8 : null;
        return new(rounded, outlined, outlined && borderEdges, outlined && rounded && tinted && theme.Gradient is null, rootWidth, bold, root, rootInk, scale);

        static bool Slot(string key, string name, out int slot) {
            slot = 0;
            return key.Length > name.Length && key.StartsWith(name, StringComparison.Ordinal) &&
                int.TryParse(key.AsSpan(name.Length), NumberStyles.None, CultureInfo.InvariantCulture, out slot) && slot is >= 0 and <= 11 &&
                (key[name.Length] != (char)48 || key.Length == name.Length + 1);
        }
    }
}
