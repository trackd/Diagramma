using System.Numerics;

namespace Diagramma.Rendering;

public sealed partial class TextScene {
    /// <summary>
    /// Rasterizes into a caller-owned RGBA target in the chosen <see cref="RasterOptions.Mode"/>. Cell mode runs
    /// the cell rasterizer and expands its palette; high-resolution mode draws real
    /// geometry, anti-aliased. Once the target has grown to the largest size
    /// drawn, repeated calls allocate nothing.
    /// </summary>
    public void Rasterize(RgbaRaster target, RasterOptions? options = null) => Paint(options, target);

    internal void Paint(in RasterSettings options, RgbaRaster target) {
        ArgumentNullException.ThrowIfNull(target);
        options.Validate();
        int cellWidth = options.PixelCellWidth;
        int cellHeight = options.PixelCellHeight;
        Span<Vector2> scratch = stackalloc Vector2[StackPoints];
        if (options.Mode == RasterMode.Cells) {
            Raster cells = target.CellScratch;
            Rasterize(cellWidth, cellHeight, cells, options.Background);
            target.Expand(cells, 1, options.Foreground, options.Background);
            if (options.Labels == RasterLabels.Bake) {
                var painter = new PixelPainter(target.PixelSpan, target.Width, target.Height, target.Coverage);
                var labels = new PixelSink(painter, scratch, bake: true, options.Background);
                DrawLabels(ref labels, options, cellWidth, cellHeight);
            }
            return;
        }
        int width = checked(Width * cellWidth);
        int height = checked(Height * cellHeight);
        if ((long)width * height > SecurityProfile.RasterCap(Security))
            throw new InvalidOperationException("Diagram raster exceeds 16 megapixels, or the security profile's pixel cap.");
        var canvas = new PixelPainter(target.Reset(width, height, options.Background), width, height, target.Coverage);
        var sink = new PixelSink(canvas, scratch, options.Labels == RasterLabels.Bake, options.Background);
        DrawFrame(ref sink, options, cellWidth, cellHeight);
    }
}
