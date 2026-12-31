using System.Text;

namespace Diagramma.Imaging;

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
            options.Links == LinkPolicy.None && scene.ClassNames?.AstIds is null && !options.CssVariables || scene.Cells is not null ? null : scene, options.Links == LinkPolicy.RelativeOnly, raster.Scale,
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
