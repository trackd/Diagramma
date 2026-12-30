namespace Diagramma.Charts.Drawing;

/// <summary>
/// Mermaid 13's radar tokens (<c>radar*</c> theme variables), the same in every family: widths and
/// sizes in CSS pixels, opacities from 0 to 1.
/// </summary>
internal readonly record struct RadarPaint(float AxisStrokeWidth, float AxisLabelFontSize, float CurveOpacity, float CurveStrokeWidth,
    float GraticuleOpacity, float GraticuleStrokeWidth, float LegendBoxSize, float LegendFontSize) {
    /// <summary>Mermaid 13's defaults (<c>diagram-radar/src/theme/table.ts</c>).</summary>
    internal static RadarPaint Default { get; } = new(2, 12, 0.5f, 2, 0.3f, 1, 12, 12);

    /// <summary>The scene widens a stroke by 1.25; this is the width to ask for to draw <paramref name="css"/> pixels.</summary>
    internal static float Stroke(float css) => css * 0.8f;

    /// <summary>An opacity as an 8-bit alpha.</summary>
    internal static byte Alpha(float opacity) => (byte)MathF.Round(Math.Clamp(opacity, 0, 1) * 255);
}
