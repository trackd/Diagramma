namespace Diagramma.Layout.Themes;

/// <summary>
/// Mermaid 13's timeline theme variables (diagram-timeline theme/vocabulary.ts), each set only when the author writes it; unset,
/// a timeline draws its theme family's value (theme/table.ts): classic radius 5, label offset half the padding, event shift 0,
/// <c>cScale</c> boxes; redux and indigo radius 0, offset the padding, shift 3, no <c>cScale</c>; indigo tinted.
/// </summary>
internal readonly record struct TimelineThemeVariables {
    /// <summary><c>timelineRadius</c>: the rounding of a box's top corners, in pixels.</summary>
    internal float? Radius { get; init; }
    /// <summary><c>timelineLabelOffset</c>: how far below a section's or period's top its label starts, in pixels or (<see cref="LabelOffsetScaled"/>) in paddings.</summary>
    internal float? LabelOffset { get; init; }
    /// <summary>Whether <see cref="LabelOffset"/> counts the box's padding (<c>padding</c>) rather than pixels.</summary>
    internal bool LabelOffsetScaled { get; init; }
    /// <summary><c>timelineEventLabelShift</c>: added to an event label's half-padding offset, in pixels.</summary>
    internal float? EventLabelShift { get; init; }
    /// <summary><c>timelineScaleColors</c>: whether boxes take the <c>cScale</c> palettes and a rule under each.</summary>
    internal bool? ScaleColors { get; init; }
    /// <summary><c>timelineTintedBoxes</c>: whether boxes not in the <c>cScale</c> palettes fill their slot's tint with its outline.</summary>
    internal bool? TintedBoxes { get; init; }

    /// <summary>The label offset for a box of <paramref name="padding"/>, or <see langword="null"/> where the family's applies.</summary>
    internal float? LabelOffsetFor(float padding) => LabelOffset is { } offset ? LabelOffsetScaled ? offset * padding : offset : null;
}
