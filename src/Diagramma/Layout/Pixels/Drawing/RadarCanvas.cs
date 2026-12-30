namespace Diagramma.Layout.Pixels.Drawing;

/// <summary>Authored Radar plot dimensions and outer margins, distinct from a host's whole-image budget.</summary>
internal readonly record struct RadarCanvas(float Width, float Height, float Top, float Right, float Bottom, float Left) {
    /// <summary>Mermaid 13's defaults: a 600 px plot with 50 px margins (diagram-radar generated/config-defaults.ts).</summary>
    internal static RadarCanvas Mermaid => new(600, 600, 50, 50, 50, 50);
}
