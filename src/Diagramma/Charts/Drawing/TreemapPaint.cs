using System.Runtime.CompilerServices;

namespace Diagramma.Charts.Drawing;

/// <summary>
/// The paints of a Mermaid 13 treemap (its theme table, <c>diagram-treemap/src/theme/table.ts</c>), resolved for one theme and
/// its authored variables. A section's palette slot gives its fill and outline and its leaves' fill, outline and ink; a leaf
/// directly on the page has no slot.
/// </summary>
internal struct TreemapPaint {
    /// <summary>The palette slots, <c>cScale0</c> to <c>cScale11</c>; a twelfth section and those after it start over.</summary>
    internal const int Slots = 12;

    /// <summary>One color per palette slot.</summary>
    [InlineArray(Slots)]
    internal struct SlotColors {
        private int _element;
    }

    /// <summary>Mermaid 13's default and dark themes' item outlines (<c>borderColorArray</c>, Tailwind 400).</summary>
    internal static ReadOnlySpan<int> Outlines => [0xe879f9, 0x2dd4bf, 0xfb923c, 0x22d3ee, 0x4ade80, 0xa78bfa, 0xf87171, 0xfacc15, 0x818cf8, 0xa3e635, 0x38bdf8, 0xfb7185];

    /// <summary>Mermaid 13's default theme's pale item fills (<c>bkgColorArray</c>, Tailwind 50); its dark theme has none.</summary>
    internal static ReadOnlySpan<int> Tints => [0xfdf4ff, 0xf0fdfa, 0xfff7ed, 0xecfeff, 0xf0fdf4, 0xf5f3ff, 0xfef2f2, 0xfefce8, 0xeef2ff, 0xf7fee7, 0xf0f9ff, 0xfff1f2];

    /// <summary>"Tint and outline": opaque pale rects outlined in the slot's color, as the default and dark themes draw.</summary>
    internal bool Tinted;
    internal SlotColors SectionFill, SectionStroke, LeafFill, LeafStroke, LeafLabel;
    /// <summary>The ink of section labels and values.</summary>
    internal SlotColors SectionLabel;
    /// <summary>The ink of a leaf directly on the page (<c>treemapLeafLabelColor</c>), and its outline.</summary>
    internal int PageLeafLabel, PageLeafStroke;
    internal int TitleColor;
    internal float TitleFontSize, SectionStrokeWidth, LeafStrokeWidth;
    internal byte SectionFillAlpha, SectionStrokeAlpha, LeafFillAlpha;

    /// <summary>The leaf share of the slot color a leaf in a section is drawn on, behind its text: <c>1 - (1 - 0.6) × (1 - 0.3)</c>.</summary>
    private const double LeafFillShare = 0.72;

    /// <summary>
    /// Resolves the table. <paramref name="authored"/> holds what the source sets; unset entries follow the theme's family:
    /// Mermaid's default and dark themes tint (<paramref name="indigo"/>), the classic themes draw v12's translucent rects.
    /// </summary>
    internal static TreemapPaint Resolve(DiagramTheme theme, bool indigo, in TreemapAuthored authored) {
        bool dark = theme.IsDark == true, tinted = authored.Tinted ?? indigo;
        // The labels are in the text colour on tints; on the colour scale in `scaleLabelColor`, which only the classic family sets
        // apart from the node text.
        int background = (authored.Background ?? theme.Background).Rgb, text = (authored.Text ?? theme.Text).Rgb;
        int ink = authored.ScaleLabel ?? (indigo ? text : theme.SlotInk);
        var paint = new TreemapPaint {
            Tinted = tinted,
            TitleColor = (authored.TitleColor ?? authored.Title ?? theme.Title).Rgb,
            TitleFontSize = authored.TitleFontSize ?? 14,
            SectionStrokeWidth = authored.SectionStrokeWidth ?? (indigo ? 1.5f : 2),
            LeafStrokeWidth = authored.LeafStrokeWidth ?? (indigo ? 1.5f : 3),
            SectionFillAlpha = Alpha(authored.SectionFillOpacity ?? (indigo ? 1 : 0.6f)),
            SectionStrokeAlpha = Alpha(authored.SectionStrokeOpacity ?? (indigo ? 1 : 0.4f)),
            LeafFillAlpha = Alpha(authored.LeafFillOpacity ?? (indigo ? 1 : 0.3f)),
            PageLeafLabel = authored.LeafLabel ?? ink,
            PageLeafStroke = theme.NodeStroke.Rgb,
        };
        IReadOnlyList<RgbaColor> scale = theme.Scale;
        for (int i = 0; i < Slots; i++) {
            int fill = (authored.Scale[i] ?? (scale.Count > 0 ? scale[i % scale.Count] : theme.NodeFill)).Rgb;
            bool scaleSet = (authored.ScaleSet & (1 << i)) != 0;
            int outline = scaleSet ? fill : Outlines[i];
            int peer = authored.Peer[i] is { } p ? p : indigo ? outline : ThemeVariables.Adjust(fill, 0, 0, theme.DarkRules ? 10 : -10);
            if (paint.Tinted) {
                paint.SectionFill[i] = authored.SectionFill[i] ?? (indigo
                    ? scaleSet ? fill : dark ? ThemeVariables.Mix(Outlines[i], background, 0.12) : Tints[i]
                    : fill);
                paint.LeafFill[i] = authored.LeafFill[i] ?? (indigo ? ThemeVariables.Mix(outline, background, dark ? 0.34 : 0.26) : fill);
                paint.LeafStroke[i] = peer;
            }
            else
                paint.SectionFill[i] = paint.LeafFill[i] = paint.LeafStroke[i] = fill;
            paint.SectionStroke[i] = peer;
            paint.SectionLabel[i] = tinted ? authored.SectionLabel ?? ink : SectionInk(theme, i, fill, ThemeVariables.Mix(fill, background, paint.SectionFillAlpha / 255.0), text);
            paint.LeafLabel[i] = authored.LeafLabels[i] ?? authored.LeafLabel ?? (indigo ? ink : Layout.Pixels.Drawing.PixelChart.ReadableOn(ink, ThemeVariables.Mix(fill, background, LeafFillShare)));
        }
        return paint;
    }

    /// <summary>
    /// A section's label in <c>cScaleLabel&lt;n&gt;</c> (render/paint.ts). Not Mermaid's: where that does not reach 4.5 to 1 on the
    /// section's translucent fill, as classic's white on its first slot, the text colour, or black or white
    /// (deliberate-differences.json, treemap section labels). An author's own is drawn as written.
    /// </summary>
    private static int SectionInk(DiagramTheme theme, int slot, int fill, int ground, int text) {
        int ink = ThemeVariables.ScaleLabel(theme, slot, fill);
        return theme.TimelineSlots?[36 + slot] is not null || Layout.Pixels.Drawing.PixelChart.ContrastRatio(ink, ground) >= 4.5 ? ink
            : Layout.Pixels.Drawing.PixelChart.ReadableOn(text, ground);
    }

    private static byte Alpha(float opacity) => (byte)MathF.Round(Math.Clamp(opacity, 0, 1) * 255, MidpointRounding.AwayFromZero);

}

/// <summary>The treemap theme variables a source sets; <see langword="null"/> where it sets none.</summary>
internal struct TreemapAuthored {
    /// <summary>One optional color per palette slot.</summary>
    [InlineArray(TreemapPaint.Slots)]
    internal struct SlotOverrides {
        private int? _element;
    }

    /// <summary>The slots whose <c>cScale</c> the source sets, one bit each.</summary>
    internal int ScaleSet;
    internal SlotOverrides Scale, Peer, SectionFill, LeafFill, LeafLabels;
    /// <summary>The base colors the table reads: <c>background</c>, <c>textColor</c> and <c>titleColor</c>.</summary>
    internal int? Background, Text, Title;
    internal int? ScaleLabel, SectionLabel, LeafLabel, TitleColor;
    internal bool? Tinted;
    internal float? TitleFontSize, SectionStrokeWidth, LeafStrokeWidth, SectionFillOpacity, SectionStrokeOpacity, LeafFillOpacity;
}
