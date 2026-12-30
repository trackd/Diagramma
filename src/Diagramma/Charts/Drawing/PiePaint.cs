using Diagramma.Rendering;

namespace Diagramma.Charts.Drawing;

/// <summary>
/// The author's pie outline variables (Mermaid 13 <c>diagram-pie/src/render/paint.ts</c>, D909): a slot's own outline
/// (<c>pieStroke1</c>…<c>pieStroke12</c>), the outer circle of a pie with no slice to draw (<c>pieEmptyStrokeColor</c>)
/// and a legend swatch's outline width where its slot has an outline of its own (<c>pieLegendStrokeWidth</c>).
/// Unset entries leave the theme family's rule.
/// </summary>
internal sealed class PiePaint {
    /// <summary>The number of colour slots Mermaid's pie cycles through.</summary>
    internal const int Slots = 12;

    /// <summary>No authored outline: every entry is the theme family's.</summary>
    internal static PiePaint None { get; } = new();

    private readonly RgbaColor?[] _strokes = new RgbaColor?[Slots];

    /// <summary><c>pieEmptyStrokeColor</c>, if the author set it.</summary>
    internal RgbaColor? EmptyStroke { get; set; }

    /// <summary><c>pieLegendStrokeWidth</c> in CSS pixels, if the author set it.</summary>
    internal float? LegendStrokeWidth { get; set; }

    /// <summary><c>pieStrokeWidth</c>, the slices' outline, in CSS pixels, if the author set it.</summary>
    internal float? StrokeWidth { get; set; }

    /// <summary><c>pieOuterStrokeWidth</c>, the outer circle's outline, in CSS pixels, if the author set it.</summary>
    internal float? OuterStrokeWidth { get; set; }

    /// <summary><c>pieTitleTextSize</c>, <c>pieSectionTextSize</c> and <c>pieLegendTextSize</c> in CSS pixels, if the author set them.</summary>
    internal float? TitleSize { get; set; }
    internal float? SectionSize { get; set; }
    internal float? LegendSize { get; set; }

    /// <summary>Whether any slot has an authored outline.</summary>
    internal bool AnyStroke { get; private set; }

    /// <summary>The authored <c>pieStroke&lt;n&gt;</c> of the slot that drawn slice <paramref name="index"/> takes.</summary>
    internal RgbaColor? Stroke(int index) => _strokes[index % Slots];

    internal void SetStroke(int slot, RgbaColor ink) {
        _strokes[slot] = ink;
        AnyStroke = true;
    }
}
