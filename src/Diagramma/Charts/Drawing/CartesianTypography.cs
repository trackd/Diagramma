namespace Diagramma.Charts.Drawing;

/// <summary>Source-authored metrics only; absent values keep each appearance's defaults.</summary>
internal sealed record CartesianTypography(float? TitleFontSize, float? TitlePadding,
    float? LegendFontSize, float? LegendPadding, CartesianAxisTypography X, CartesianAxisTypography Y);

internal readonly record struct CartesianAxisTypography(float? LabelFontSize, float? LabelPadding, float? TitleFontSize, float? TitlePadding,
    float LabelRotation = 0, float? TickLength = null, float? TickWidth = null, float? AxisLineWidth = null);
