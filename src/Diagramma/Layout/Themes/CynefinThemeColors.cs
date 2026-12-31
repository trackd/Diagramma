namespace Diagramma.Layout.Themes;

/// <summary>
/// Mermaid 13's fifteen cynefin variables (diagram-cynefin theme/table.ts, render/paint.ts), resolved: each the author's flat
/// <c>cynefin*</c> variable, else its nested <c>cynefin.*</c> key, else the table's rule (v12's light backgrounds and cliff, the
/// dark theme's own; the boundaries and arrows in canvasLineColor, text in textColor, labels in canvasTextColor; the five lengths
/// 16, 12, 2, 4 and 2). Unset (<see cref="IsSet"/> false) on a host-built theme, which then draws in its own colours.
/// </summary>
internal readonly record struct CynefinThemeColors {
    internal bool IsSet { get; init; }
    /// <summary>The theme's background, line and text the slot was resolved with: a host theme that changes them (<c>with</c> on a
    /// calculated theme) draws in its own colours instead.</summary>
    internal (int Background, int Line, int Text) Canvas { get; init; }
    /// <summary><c>cynefinComplexBg</c>, <c>cynefinComplicatedBg</c>, <c>cynefinClearBg</c>, <c>cynefinChaoticBg</c> and
    /// <c>cynefinConfusionBg</c>, in the layout's domain order: a domain's quadrant or ellipse and its item badges.</summary>
    internal IReadOnlyList<int> Backgrounds { get; init; }
    /// <summary><c>cynefinBoundaryColor</c>: the fold, the horizon, the ellipse and the badge outlines.</summary>
    internal int Boundary { get; init; }
    /// <summary><c>cynefinCliffColor</c>: the cliff.</summary>
    internal int Cliff { get; init; }
    /// <summary><c>cynefinArrowColor</c>: a transition's line and head.</summary>
    internal int Arrow { get; init; }
    /// <summary><c>cynefinTextColor</c>: subtitles, item text and transition labels.</summary>
    internal int Text { get; init; }
    /// <summary><c>cynefinLabelColor</c>: domain labels and the title.</summary>
    internal int Label { get; init; }
    /// <summary><c>cynefinDomainFontSize</c>: domain labels; the title is 2 px larger.</summary>
    internal float DomainFontSize { get; init; }
    /// <summary><c>cynefinItemFontSize</c>: item badges; subtitles and transition labels are 1 px smaller.</summary>
    internal float ItemFontSize { get; init; }
    /// <summary><c>cynefinBoundaryWidth</c>: the fold's and the horizon's stroke.</summary>
    internal float BoundaryWidth { get; init; }
    /// <summary><c>cynefinCliffWidth</c>: the cliff's stroke.</summary>
    internal float CliffWidth { get; init; }
    /// <summary><c>cynefinArrowWidth</c>: a transition's stroke, which also scales its head.</summary>
    internal float ArrowWidth { get; init; }

    /// <summary>The table's rules over the canvas colours, before any author variable.</summary>
    internal static CynefinThemeColors FromCanvas(int line, int text, int label, bool dark) => new() {
        IsSet = true,
        Canvas = (dark ? 0 : 0xffffff, line, text),
        Backgrounds = dark ? [0x1b5e20, 0x0d47a1, 0xf57f17, 0xbf360c, 0x4a148c] : [0xe8f5e9, 0xe3f2fd, 0xfff8e1, 0xfbe9e7, 0xf3e5f5],
        Boundary = line,
        Cliff = dark ? 0xff6b6b : 0x8b0000,
        Arrow = line,
        Text = text,
        Label = label,
        DomainFontSize = 16,
        ItemFontSize = 12,
        BoundaryWidth = 2,
        CliffWidth = 4,
        ArrowWidth = 2,
    };
}
