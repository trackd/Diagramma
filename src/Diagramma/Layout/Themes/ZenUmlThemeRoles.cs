namespace Diagramma.Layout.Themes;

/// <summary>
/// Mermaid 13's ZenUML colours (diagram-zenuml theme/table.ts, render/paint.ts) where a theme's rule differs from the theme's
/// own colour for that role; <see langword="null"/> takes the theme's colour, so a host theme built with <c>with</c> still
/// recolours ZenUML. <see cref="Resolve"/> gives every role.
/// </summary>
internal readonly record struct ZenUmlThemeRoles {
    /// <summary><c>zenumlFrameBkg</c>: the frame around the whole drawing and the backing of labels (background).</summary>
    internal int? FrameFill { get; init; }
    /// <summary><c>zenumlFrameBorder</c>: the frame's outline and a group's outline (actorBorder, or the theme's frame border).</summary>
    internal int? FrameBorder { get; init; }
    /// <summary><c>zenumlActorBkg</c>: a participant's box (actorBkg).</summary>
    internal int? ActorFill { get; init; }
    /// <summary><c>zenumlActorBorder</c>: a participant's outline and icon (actorBorder).</summary>
    internal int? ActorBorder { get; init; }
    /// <summary><c>zenumlActorTextColor</c>: participant names, group captions and the title (the theme's label colour).</summary>
    internal int? ActorText { get; init; }
    /// <summary><c>zenumlLifelineColor</c>: the dashed lifelines (actorBorder).</summary>
    internal int? Lifeline { get; init; }
    /// <summary><c>zenumlStarterColor</c>: the starter's dot and glyph (lineColor).</summary>
    internal int? Starter { get; init; }
    /// <summary><c>zenumlMessageColor</c>: message lines and heads (textColor).</summary>
    internal int? Message { get; init; }
    /// <summary><c>zenumlMessageTextColor</c>: message labels (textColor).</summary>
    internal int? MessageText { get; init; }
    /// <summary><c>zenumlActivationBkg</c>: activation bars.</summary>
    internal int? ActivationFill { get; init; }
    /// <summary><c>zenumlActivationBorder</c>: activation bars' outlines.</summary>
    internal int? ActivationBorder { get; init; }
    /// <summary><c>zenumlSequenceColor</c>: message numbers and guard keywords (textColor).</summary>
    internal int? Sequence { get; init; }
    /// <summary><c>zenumlFragmentBkg</c>: a fragment's heading tab and a reference's box (actorBkg).</summary>
    internal int? FragmentFill { get; init; }
    /// <summary><c>zenumlFragmentBorder</c>: a fragment's outline and section lines (the frame border).</summary>
    internal int? FragmentBorder { get; init; }
    /// <summary><c>zenumlFragmentTextColor</c>: a fragment's kind, number and condition (zenumlActorTextColor).</summary>
    internal int? FragmentText { get; init; }
    /// <summary><c>zenumlDividerBkg</c>: a divider's box (clusterBkg).</summary>
    internal int? DividerFill { get; init; }
    /// <summary><c>zenumlDividerBorder</c>: a divider's line and box outline (clusterBorder).</summary>
    internal int? DividerBorder { get; init; }
    /// <summary><c>zenumlDividerTextColor</c>: a divider's label (the theme's label colour).</summary>
    internal int? DividerText { get; init; }
    /// <summary><c>zenumlCommentColor</c>: comments (textColor).</summary>
    internal int? Comment { get; init; }

    /// <summary>
    /// Every role: the rule where the theme has one, else the theme's own colour for it. As in Mermaid 13's root style, a
    /// fragment's tab and outline follow actorBkg and actorBorder, not the ZenUML actor variables, and a divider's label the
    /// theme's label colour; a fragment's text follows zenumlActorTextColor.
    /// </summary>
    internal static ZenUmlThemeRoles Resolve(DiagramTheme theme) {
        ZenUmlThemeRoles rules = theme.ZenUml;
        int actorFill = (rules.ActorFill ?? theme.ActorFill).Rgb, actorText = (rules.ActorText ?? theme.ActorText).Rgb;
        int frameBorder = (rules.FrameBorder ?? theme.ActorStroke).Rgb;
        return new() {
            FrameFill = (rules.FrameFill ?? theme.Background).Rgb,
            FrameBorder = frameBorder,
            ActorFill = actorFill,
            ActorBorder = (rules.ActorBorder ?? theme.ActorStroke).Rgb,
            ActorText = actorText,
            Lifeline = (rules.Lifeline ?? theme.ActorStroke).Rgb,
            Starter = (rules.Starter ?? theme.Line).Rgb,
            Message = (rules.Message ?? theme.Text).Rgb,
            MessageText = (rules.MessageText ?? theme.Text).Rgb,
            ActivationFill = (rules.ActivationFill ?? theme.ActivationFill).Rgb,
            ActivationBorder = (rules.ActivationBorder ?? theme.ActivationStroke).Rgb,
            Sequence = (rules.Sequence ?? theme.Text).Rgb,
            FragmentFill = (rules.FragmentFill ?? theme.ActorFill).Rgb,
            FragmentBorder = (rules.FragmentBorder ?? theme.ActorStroke).Rgb,
            FragmentText = rules.FragmentText ?? actorText,
            DividerFill = (rules.DividerFill ?? theme.ClusterFill).Rgb,
            DividerBorder = (rules.DividerBorder ?? theme.ClusterStroke).Rgb,
            DividerText = (rules.DividerText ?? theme.ActorText).Rgb,
            Comment = (rules.Comment ?? theme.Text).Rgb,
        };
    }
}
