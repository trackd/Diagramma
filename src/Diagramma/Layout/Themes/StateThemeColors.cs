namespace Diagramma.Layout.Themes;

/// <summary>
/// Mermaid 13's state role variables (diagram-state theme/table.ts), each set only when the author writes it; unset, a role
/// is drawn in the colour the variable falls back to (mainBkg, the node text, the canvas, the title and the line colours).
/// </summary>
internal readonly record struct StateThemeColors {
    /// <summary>Mermaid 13 dark's composite body, nested body and title band (diagram-state theme/table.ts, redux dark and indigo dark).</summary>
    internal const int ModernDarkComposite = 0x16141f;
    /// <summary>Mermaid 13 default's body of a composite nested in an odd number of others (altBackground, the redux family's value).</summary>
    internal const int ModernAltComposite = 0xf9f9fb;
    /// <summary>neo's and neo-dark's <c>altBackground</c> (diagram-state theme/table.ts neo).</summary>
    internal const int NeoAltComposite = 0xf0f0f0, NeoDarkAltComposite = 0x404040;

    /// <summary><c>stateBkg</c>: a state's box, a choice's diamond and an end state's ring.</summary>
    internal int? StateFill { get; init; }
    /// <summary><c>stateLabelColor</c>: a state's text, and in the classic family a composite's title.</summary>
    internal int? StateText { get; init; }
    /// <summary><c>compositeBackground</c>: a composite state's body.</summary>
    internal int? CompositeFill { get; init; }
    /// <summary><c>compositeTitleBackground</c>: a composite state's title band.</summary>
    internal int? CompositeTitleFill { get; init; }
    /// <summary><c>altBackground</c>: the body of a composite state nested in another (Mermaid's <c>statediagram-cluster-alt</c>).</summary>
    internal int? AltFill { get; init; }
    /// <summary><c>compositeTitleColor</c>: a composite state's title.</summary>
    internal int? CompositeTitleText { get; init; }
    /// <summary><c>transitionColor</c>: a transition's line, its arrowhead and the border of its label.</summary>
    internal int? TransitionLine { get; init; }
    /// <summary><c>transitionLabelColor</c>: a transition's label text.</summary>
    internal int? TransitionText { get; init; }
    /// <summary><c>stateChoiceRadius</c>: the rounding of a choice's corners, in pixels.</summary>
    internal float? ChoiceRadius { get; init; }
    /// <summary><c>stateCompositePalette</c>: whether composites take the theme's palette slots, where the theme has a palette.</summary>
    internal bool? CompositePalette { get; init; }
    /// <summary><c>stateEmbedFrameBkg</c>: the frame of an embedded diagram; unset or <c>currentColor</c>, the theme's own.</summary>
    internal int? EmbedFrameFill { get; init; }
    /// <summary>Whether <c>stateEmbedFrameBkg</c> is written <c>currentColor</c>: the frame takes the state's fill.</summary>
    internal bool EmbedFrameCurrent { get; init; }
    /// <summary>
    /// The palette slot of each painted composite, by id, set while a diagram is arranged: its title band (null for a palette with
    /// no fills) and the outline the composite had before the slot, which the band is otherwise derived from.
    /// </summary>
    internal IReadOnlyDictionary<string, (int? Band, int Stroke)>? CompositeSlots { get; init; }
}
