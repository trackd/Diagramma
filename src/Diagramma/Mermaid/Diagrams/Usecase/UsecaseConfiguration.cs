using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;
using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Diagrams.Usecase;

/// <summary>Use case colour scheme and geometry.</summary>
internal static class UsecaseConfiguration {
    internal enum UsecaseColorScheme : byte { Role, Rotate }
    internal readonly record struct UsecaseMetrics(float? MinimumWidth, float? ActorFontSize, int? ActorWeight, float? FontSize, int? Weight, float? RankSpacing, float? Margin, UsecaseColorScheme ColorScheme = default,
        float? NodeSpacing = null, float? WrapWidth = null);
    internal static UsecaseMetrics UsecaseGeometry(MermaidDocument document) {
        if (!HasConfiguration(document))
            return default;
        Span<Setting> values = stackalloc Setting[(int)Key.Count];
        values.Clear();
        ReadNumbers(document, values);
        Setting scheme = values[(int)Key.UsecaseColorScheme];
        if (scheme.Kind == Kind.Invalid)
            SequenceWarning(document, scheme.Span);
        return new(Length(document, values, Key.UsecaseMinimumWidth), PositiveLength(document, values, Key.UsecaseActorFontSize),
            C4Weight(document, values[(int)Key.UsecaseActorFontWeight]), PositiveLength(document, values, Key.UsecaseFontSize),
            C4Weight(document, values[(int)Key.UsecaseFontWeight]), Length(document, values, Key.UsecaseRankSpacing), Length(document, values, Key.UsecaseDiagramPadding),
            scheme.Kind == Kind.Rotate ? UsecaseColorScheme.Rotate : UsecaseColorScheme.Role,
            Length(document, values, Key.UsecaseNodeSpacing), Length(document, values, Key.UsecaseWrappingWidth));
    }

    /// <summary>
    /// <c>usecase.actorFontFamily</c> and <c>usecase.usecaseFontFamily</c>: the family of an actor's and of a use case's
    /// label, the theme's <c>fontFamily</c> when unset (diagram-usecase config.ts, layout/prepare.ts fontOf).
    /// </summary>
    internal static (LabelFont? Actor, LabelFont? UseCase) UsecaseFamilies(MermaidDocument document, in Layout.LayoutSettings options) {
        if (!HasConfiguration(document))
            return default;
        Span<Setting> values = stackalloc Setting[(int)Key.Count];
        values.Clear();
        ReadNumbers(document, values);
        FamilyCache cache = default;
        return (Family(document, values[(int)Key.UsecaseActorFontFamily], options.Font, options.FontResolver, ref cache),
            Family(document, values[(int)Key.UsecaseFontFamily], options.Font, options.FontResolver, ref cache));
    }
}
