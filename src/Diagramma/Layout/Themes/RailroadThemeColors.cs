namespace Diagramma.Layout.Themes;

/// <summary>
/// Mermaid 13's railroad theme variables (diagram-railroad theme/table.ts), each set only when the author writes it; unset, the
/// railroad draws in the colour the variable falls back to.
/// </summary>
internal readonly record struct RailroadThemeColors {
    internal int? TerminalFill { get; init; }
    internal int? TerminalStroke { get; init; }
    internal int? TerminalText { get; init; }
    internal int? NonTerminalFill { get; init; }
    internal int? NonTerminalStroke { get; init; }
    internal int? NonTerminalText { get; init; }
    internal int? Line { get; init; }
    internal int? MarkerFill { get; init; }
    internal int? SpecialFill { get; init; }
    internal int? SpecialStroke { get; init; }
    internal int? RuleName { get; init; }
}
