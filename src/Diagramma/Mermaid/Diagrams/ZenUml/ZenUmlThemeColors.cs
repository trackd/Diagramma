namespace Diagramma.Mermaid.Diagrams.ZenUml;

/// <summary>
/// The source's own <c>zenuml*</c> colour variables (diagram-zenuml theme/generated/variables.ts), read with their spans so an
/// unreadable one is reported. The per-render value stays inline and never owns a palette array; what is unset falls back to
/// the theme's resolved <see cref="ZenUmlThemeRoles"/>.
/// </summary>
internal struct ZenUmlThemeColors {
    internal enum Role : byte {
        None, ActorFill, ActorBorder, ActorText, Lifeline, Starter, Message, MessageText,
        ActivationFill, ActivationBorder, FragmentFill, FragmentBorder, FragmentText,
        DividerFill, DividerBorder, DividerText, FrameFill, FrameBorder, Comment, Sequence,
    }

    [InlineArray(20)]
    private struct Slots {
        private TextColor _first;
    }
    private Slots _colors;

    internal TextColor this[Role role] { readonly get => _colors[(int)role]; set => _colors[(int)role] = value; }
    internal readonly int Get(Role role, int fallback) => this[role].IsDefault ? fallback : this[role].Rgb;

    internal static Role Parse(string name) => name switch {
        "zenumlActorBkg" => Role.ActorFill,
        "zenumlActorBorder" => Role.ActorBorder,
        "zenumlActorTextColor" => Role.ActorText,
        "zenumlLifelineColor" => Role.Lifeline,
        "zenumlStarterColor" => Role.Starter,
        "zenumlMessageColor" => Role.Message,
        "zenumlMessageTextColor" => Role.MessageText,
        "zenumlActivationBkg" => Role.ActivationFill,
        "zenumlActivationBorder" => Role.ActivationBorder,
        "zenumlFragmentBkg" => Role.FragmentFill,
        "zenumlFragmentBorder" => Role.FragmentBorder,
        "zenumlFragmentTextColor" => Role.FragmentText,
        "zenumlDividerBkg" => Role.DividerFill,
        "zenumlDividerBorder" => Role.DividerBorder,
        "zenumlDividerTextColor" => Role.DividerText,
        "zenumlFrameBkg" => Role.FrameFill,
        "zenumlFrameBorder" => Role.FrameBorder,
        "zenumlCommentColor" => Role.Comment,
        "zenumlSequenceColor" => Role.Sequence,
        _ => Role.None,
    };

    internal static string Name(Role role) => role switch {
        Role.ActorFill => "zenumlActorBkg",
        Role.ActorBorder => "zenumlActorBorder",
        Role.ActorText => "zenumlActorTextColor",
        Role.Lifeline => "zenumlLifelineColor",
        Role.Starter => "zenumlStarterColor",
        Role.Message => "zenumlMessageColor",
        Role.MessageText => "zenumlMessageTextColor",
        Role.ActivationFill => "zenumlActivationBkg",
        Role.ActivationBorder => "zenumlActivationBorder",
        Role.FragmentFill => "zenumlFragmentBkg",
        Role.FragmentBorder => "zenumlFragmentBorder",
        Role.FragmentText => "zenumlFragmentTextColor",
        Role.DividerFill => "zenumlDividerBkg",
        Role.DividerBorder => "zenumlDividerBorder",
        Role.DividerText => "zenumlDividerTextColor",
        Role.FrameFill => "zenumlFrameBkg",
        Role.FrameBorder => "zenumlFrameBorder",
        Role.Comment => "zenumlCommentColor",
        Role.Sequence => "zenumlSequenceColor",
        _ => string.Empty,
    };
}
