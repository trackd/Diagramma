using System.Text;

namespace Diagramma.Imaging;

/// <summary>SVG-specific settings; geometry, colors and labels come from <see cref="RasterOptions"/>.</summary>
public readonly record struct SvgOptions {
    /// <summary>The default label font: <c>ui-monospace, Consolas, monospace</c>.</summary>
    public static string DefaultFontFamily => "ui-monospace, Consolas, monospace";

    /// <summary>Creates options with the default font family.</summary>
    public SvgOptions() {
    }

    /// <summary>CSS font-family list for labels. Labels sit on monospace cells, so a monospace family fits best. Null or empty means <see cref="DefaultFontFamily"/>.</summary>
    public string? FontFamily { get; init; } = DefaultFontFamily;
    /// <summary>Omits SVG links and hover tooltips. Pixel scenes retain their interaction metadata.</summary>
    public bool DisableInteractions { get; init; }
    /// <summary>Allows only relative SVG links; the default also permits HTTP, HTTPS and mail links.</summary>
    public bool RelativeLinksOnly { get; init; }
    /// <summary>
    /// The id of the root <c>&lt;svg&gt;</c>, which also prefixes every other id the SVG writes (the label mask and the
    /// gradients), as Mermaid 13's <c>render(id)</c> does; give each SVG inlined in one HTML page its own. An id that is not a
    /// letter or <c>_</c> followed by up to 63 letters, digits, <c>_</c> and <c>-</c> prefixes the other ids as
    /// <c>p-</c> and its FNV-1a hash in base 36, as Mermaid's does. Null or empty writes no root id and the
    /// <c>diagramma-</c> prefix.
    /// </summary>
    public string? IdPrefix { get; init; }
    /// <summary>
    /// Writes Mermaid 13's <c>data-ast</c> ids on a transparent region per part of a pixel scene, mapping what is drawn to
    /// the source: <c>n:A</c> for node <c>A</c>, <c>s:one</c> for group <c>one</c>, <c>e:A&gt;B</c> and <c>e:A&gt;B#2</c> for
    /// edges, as Mermaid's <c>output.dataAst</c> does. Mermaid writes them by default and calls them experimental; Diagramma
    /// draws no element per part, so they are opt-in here and the default output has no region it does not need.
    /// </summary>
    public bool DataAst { get; init; }
    /// <summary>
    /// Writes a pixel scene the way Mermaid 13's default <c>output.cssVariables</c> does, for a host page to re-theme it: a
    /// colour that is one of the scene's <see cref="PixelScene.Theme"/> variables is written <c>var(--mermaid-&lt;name&gt;,#rrggbb)</c> (<c>mainBkg</c>,
    /// <c>nodeBorder</c>, <c>nodeTextColor</c>, <c>lineColor</c>, <c>pie1</c>, <c>cScale0</c>, …), the root has Mermaid's
    /// <c>mermaid mermaid-&lt;type&gt;</c> classes and each part's region its kept class (<c>node</c>, <c>cluster</c>,
    /// <c>edge flowchart-link</c>, <c>statediagram-state</c>, …). Off, colours are static, as Mermaid's
    /// <c>cssVariables: false</c> writes them for rasterizers. A colour two variables share follows the first; a colour Mermaid
    /// derives from a variable is written as computed.
    /// </summary>
    public bool CssVariables { get; init; }
    /// <summary>What text does with BiDi controls: the stricter of the scene's profile and the writer's (<see cref="SecurityProfile.Apply"/>).</summary>
    internal BidiPolicy Bidi { get; init; }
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
    public static void Encode(IBufferWriter<byte> output, TextScene scene, in RasterSettings raster, in SvgOptions svg = default) {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(scene);
        SvgOptions options = scene.Security?.Apply(svg) ?? svg;
        string family = string.IsNullOrEmpty(svg.FontFamily) ? SvgOptions.DefaultFontFamily : svg.FontFamily;
        var writer = new SvgWriter(output, family, accessibleTitle: scene.AuthoredTitle, accessibleDescription: scene.AuthoredDescription, options: options);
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
            options.DisableInteractions && !options.DataAst && !options.CssVariables || scene.Cells is not null ? null : scene, options.RelativeLinksOnly, raster.Scale,
            options,
            options.CssVariables && scene.Cells is null ? scene : null);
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
