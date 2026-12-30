using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;
using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Diagrams.Gantt;

/// <summary>Gantt options.</summary>
internal static class GanttConfiguration {
    /// <param name="Compact"><c>gantt.displayMode</c> is <c>compact</c>.</param>
    /// <param name="TopAxis"><c>gantt.topAxis</c>.</param>
    /// <param name="TickInterval">A <c>gantt.tickInterval</c>; a count of 0 for one that is not <c>&lt;n&gt;&lt;unit&gt;</c>, which draws automatic ticks.</param>
    /// <param name="Weekday">The first day of a week of <c>gantt.tickInterval</c> ticks.</param>
    /// <param name="Metrics">The bar, padding, font and section metrics, each Mermaid 13's default unless the source sets it.</param>
    /// <param name="UseWidth">A <c>gantt.useWidth</c>: the chart's width when the host sets none.</param>
    internal readonly record struct GanttSettings(bool? Compact, bool? TopAxis, (int Every, Charts.Content.ScheduleUnit Unit)? TickInterval = null, DayOfWeek? Weekday = null,
        Charts.Content.GanttMetrics? Metrics = null, float? UseWidth = null);
    /// <summary>
    /// <c>gantt.displayMode</c>, <c>gantt.topAxis</c>, <c>gantt.tickInterval</c>, <c>gantt.weekday</c>, <c>gantt.useWidth</c> and the
    /// metrics of <see cref="Charts.Content.GanttMetrics"/> (diagram-gantt layout/env.ts:115-180). A front matter's
    /// top-level <c>displayMode</c>, when it is not empty, replaces <c>gantt.displayMode</c>, as Mermaid 13's front matter reader
    /// moves it there.
    /// </summary>
    internal static GanttSettings GanttOptions(MermaidDocument document, float fontBasis = 16) {
        bool? compact = null, top = null;
        (int, Charts.Content.ScheduleUnit)? interval = null;
        DayOfWeek? weekday = null;
        Charts.Content.GanttMetrics metrics = Charts.Content.GanttMetrics.Default;
        float? useWidth = null;
        if (HasConfiguration(document)) {
            Span<Setting> values = stackalloc Setting[(int)Key.Count];
            values.Clear();
            ReadNumbers(document, values);
            (compact, top) = (ThemeReader.Boolean(document, values[(int)Key.GanttDisplayMode]), ThemeReader.Boolean(document, values[(int)Key.GanttTopAxis]));
            if (values[(int)Key.GanttTickInterval] is { Kind: not Kind.Missing } every)
                interval = ((int)every.Value, (Charts.Content.ScheduleUnit)values[(int)Key.GanttTickUnit].Value);
            if (values[(int)Key.GanttWeekday] is { Kind: Kind.Number } day)
                weekday = (DayOfWeek)(int)day.Value;
            metrics = new(Length(document, values, Key.GanttBarHeight, metrics.BarHeight), Length(document, values, Key.GanttBarGap, metrics.BarGap), Length(document, values, Key.GanttTopPadding, metrics.TopPadding),
                Length(document, values, Key.GanttLeftPadding, metrics.LeftPadding), Length(document, values, Key.GanttRightPadding, metrics.RightPadding),
                Length(document, values, Key.GanttGridLineStartPadding, metrics.GridLineStartPadding), Length(document, values, Key.GanttTitleTopMargin, metrics.TitleTopMargin),
                Size(document, values, Key.GanttFontSize, fontBasis, metrics.FontSize), Size(document, values, Key.GanttSectionFontSize, fontBasis, metrics.SectionFontSize),
                (int)MathF.Floor(Length(document, values, Key.GanttNumberSectionStyles, metrics.NumberSectionStyles)));
            if (Length(document, values, Key.GanttUseWidth, -1) is >= 0 and var width)
                useWidth = width;
        }
        if (document.TryGetFrontMatter(out FrontMatter matter) && matter.TryGetEntry("displayMode", out FrontMatterEntry mode) && !mode.DecodedValue.IsEmpty)
            compact = mode.DecodedValue is "compact";
        return new(compact, top, interval, weekday, metrics, useWidth);

        static float Length(MermaidDocument document, ReadOnlySpan<Setting> values, Key key, float fallback) => values[(int)key] switch {
            { Kind: Kind.Number } setting => setting.Value,
            { Kind: Kind.Missing } => fallback,
            var setting => Ignored(document, setting, fallback),
        };
        // A number, or a CSS size against the theme's (diagram-gantt layout/env.ts sizeOf).
        static float Size(MermaidDocument document, ReadOnlySpan<Setting> values, Key key, float basis, float fallback) => values[(int)key] switch {
            { Kind: Kind.Missing } => fallback,
            { Kind: Kind.Number } setting => setting.Value,
            { Kind: Kind.FontSize } setting when setting.Font.Resolve(basis) is > 0 and <= 10_000 and var size => size,
            var setting => Ignored(document, setting, fallback),
        };
        static float Ignored(MermaidDocument document, Setting setting, float fallback) {
            SequenceWarning(document, setting.Span);
            return fallback;
        }
    }
}
