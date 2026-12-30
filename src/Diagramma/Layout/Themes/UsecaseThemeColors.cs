namespace Diagramma.Layout.Themes;

/// <summary>
/// Mermaid 13's use case role variables (diagram-usecase theme/table.ts), each set only when the author writes it; unset, a
/// role is drawn in the colour the variable falls back to (actorBkg, mainBkg, clusterBkg, lineColor and their borders).
/// </summary>
internal readonly record struct UsecaseThemeColors {
    /// <summary>The names of actors and use cases: <c>primaryTextColor</c>, which a source's theme sets apart from its page's text.</summary>
    internal int? Text { get; init; }
    internal int? ActorFill { get; init; }
    internal int? ActorStroke { get; init; }
    internal int? UseCaseFill { get; init; }
    internal int? UseCaseStroke { get; init; }
    internal int? BoundaryFill { get; init; }
    internal int? BoundaryStroke { get; init; }
    internal int? IncludeLine { get; init; }
    internal int? ExtendLine { get; init; }
}
