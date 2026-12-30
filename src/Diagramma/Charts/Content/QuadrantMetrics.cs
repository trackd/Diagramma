namespace Diagramma.Charts.Content;

internal enum QuadrantAxisPosition : byte { Unspecified, Top, Bottom, Left, Right }

/// <summary>Source-authored overrides; null retains the chart appearance's default.</summary>
internal readonly record struct QuadrantMetrics {
    internal float? Width { get; init; }
    internal float? Height { get; init; }
    internal float? TitleFontSize { get; init; }
    internal float? TitlePadding { get; init; }
    internal float? Padding { get; init; }
    internal float? XAxisPadding { get; init; }
    internal float? YAxisPadding { get; init; }
    internal float? XAxisFontSize { get; init; }
    internal float? YAxisFontSize { get; init; }
    internal float? QuadrantFontSize { get; init; }
    internal float? QuadrantTopPadding { get; init; }
    internal float? PointTextPadding { get; init; }
    internal float? PointFontSize { get; init; }
    internal float? PointRadius { get; init; }
    internal float? InternalBorderWidth { get; init; }
    internal float? ExternalBorderWidth { get; init; }
    internal QuadrantAxisPosition XAxisPosition { get; init; }
    internal QuadrantAxisPosition YAxisPosition { get; init; }
}
