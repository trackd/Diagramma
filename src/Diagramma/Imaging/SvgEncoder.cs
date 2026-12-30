using System.Text;

namespace Diagramma.Imaging;

/// <summary>Settings that only an SVG has. Its size, colors and labels come from <see cref="RasterOptions"/>.</summary>
public readonly record struct SvgOptions {
    /// <summary>The default label font: <c>ui-monospace, Consolas, monospace</c>.</summary>
    public static string DefaultFontFamily => "ui-monospace, Consolas, monospace";

    /// <summary>Creates options with the default font family.</summary>
    public SvgOptions() {
    }

    /// <summary>CSS font-family list for labels. Labels sit on monospace cells, so a monospace family fits best. Null or empty means <see cref="DefaultFontFamily"/>.</summary>
    public string? FontFamily { get; init; } = DefaultFontFamily;
    /// <summary>Whether to leave the links and tooltips of the diagram out of the SVG.</summary>
    public bool DisableInteractions { get; init; }
    /// <summary>Allows only relative SVG links; the default also permits HTTP, HTTPS and mail links.</summary>
    public bool RelativeLinksOnly { get; init; }
    /// <summary>
    /// The id of the <c>&lt;svg&gt;</c>, which the other ids in it start with. Give each SVG in one HTML page its own. Null or empty takes
    /// <see cref="Layout.PixelLayoutOptions.IdPrefix"/>.
    /// </summary>
    /// <remarks>
    /// A good id is a letter or <c>_</c>, then up to 63 letters, digits, <c>_</c> and <c>-</c>. With any other, the ids inside start with <c>p-</c>
    /// and a hash of it, as in Mermaid 13. Without an id here and in the layout, the <c>&lt;svg&gt;</c> has none, and the others start with
    /// <c>diagramma-</c> and are the same in two drawings only for what is the same in both.
    /// </remarks>
    public string? IdPrefix { get; init; }
    /// <summary>
    /// Whether the SVG writes its colors as CSS variables, so that the page around it can change them, as Mermaid 13 does by default. Off by default.
    /// </summary>
    /// <remarks>
    /// <para>A color of the scene's <see cref="PixelScene.Theme"/> is written as <c>var(--mermaid-&lt;name&gt;,#rrggbb)</c>, with the name of the theme
    /// variable: <c>mainBkg</c>, <c>nodeBorder</c>, <c>lineColor</c>, <c>pie1</c> and so on. When two variables have the same color, the first is used.
    /// A color that Mermaid works out from a variable is written as a color.</para>
    /// <para>The SVG also gets Mermaid's class names, for style sheets: <c>mermaid mermaid-&lt;type&gt;</c> on the root, and names such as <c>node</c>,
    /// <c>cluster</c> and <c>edge flowchart-link</c> on its parts.</para>
    /// </remarks>
    public bool CssVariables { get; init; }
    /// <summary>What text does with BiDi controls: the stricter of the scene's profile and the writer's (<see cref="SecurityProfile.Apply"/>).</summary>
    internal BidiPolicy Bidi { get; init; }
    /// <summary>The hosts that links and images may name (<see cref="SecurityProfile.AllowedHosts"/>), or null for all.</summary>
    internal HostList? Hosts { get; init; }
    /// <summary>The label images the SVG may name (<see cref="SecurityProfile.References"/>): whoever opens the SVG fetches them.</summary>
    internal ReferencePolicy References { get; init; }
}

/// <summary>
/// Writes a <see cref="TextScene"/> as an SVG document: the same geometry as the high-resolution rasterizer, from the
/// same <see cref="TextScene.Draw{TSink}(in RasterSettings, ref TSink)"/> walk, so coordinates, stroke widths, dashes,
/// colors and arrowheads match its pixels. Labels are <c>&lt;text&gt;</c> on the rasterizer's label cells under every
/// <see cref="RasterLabels"/> value; <see cref="RasterLabels.Reserve"/> also clears those cells first.
/// <see cref="RasterOptions.Mode"/> is ignored. Geometry-only encoding into a reused buffer allocates nothing;
/// embedded images use pooled scratch and the PNG compressor's per-image state.
/// </summary>
internal static class SvgEncoder {
    /// <summary>Writes UTF-8 SVG (no BOM, no XML declaration) into <paramref name="output"/>.</summary>
    public static void Encode(IBufferWriter<byte> output, TextScene scene, in RasterSettings raster, in SvgOptions svg = default, string? source = null) {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(scene);
        SvgOptions options = scene.Security?.Apply(svg) ?? svg;
        string family = string.IsNullOrEmpty(svg.FontFamily) ? SvgOptions.DefaultFontFamily : svg.FontFamily;
        var writer = new SvgWriter(output, family, accessibleTitle: scene.AuthoredTitle, accessibleDescription: scene.AuthoredDescription, options: options) { Source = source };
        try {
            scene.Draw(raster, ref writer);
        }
        finally {
            writer.Dispose();
        }
    }

    /// <summary>
    /// Writes a <see cref="PixelScene"/> as UTF-8 SVG. Pixel-layout labels name their own font family;
    /// <paramref name="svg"/>'s applies to a cell scene.
    /// </summary>
    public static void Encode(IBufferWriter<byte> output, PixelScene scene, in RasterSettings raster, in SvgOptions svg = default) {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(scene);
        SvgOptions options = scene.Security?.Apply(svg) ?? svg;
        var writer = new SvgWriter(output, string.IsNullOrEmpty(svg.FontFamily) ? SvgOptions.DefaultFontFamily : svg.FontFamily,
            scene.UseMaxWidth == true, scene.AuthoredTitle, scene.AuthoredDescription,
            options.DisableInteractions && scene.ClassNames?.AstIds is null && !options.CssVariables || scene.Cells is not null ? null : scene, options.RelativeLinksOnly, raster.Scale,
            options,
            options.CssVariables && scene.Cells is null ? scene : null) { Source = scene.Source };
        try {
            scene.Draw(raster, ref writer);
        }
        finally {
            writer.Dispose();
        }
    }

    /// <summary>Writes a <see cref="PixelScene"/> to a new SVG string.</summary>
    public static string EncodeToString(PixelScene scene, in RasterSettings raster, in SvgOptions svg = default) {
        using var buffer = new Utf8Chunks();
        Encode(buffer, scene, raster, svg);
        return buffer.ToString();
    }

    /// <summary>Writes SVG to a new string.</summary>
    public static string EncodeToString(TextScene scene, in RasterSettings raster, in SvgOptions svg = default) {
        using var buffer = new Utf8Chunks();
        Encode(buffer, scene, raster, svg);
        return buffer.ToString();
    }
}
