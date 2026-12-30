namespace Diagramma.Rendering;

/// <summary>How <see cref="TextScene"/> geometry becomes pixels.</summary>
public enum RasterMode : byte {
    /// <summary>Anti-aliased pixel geometry: fractional lines, real outlines, arcs and filled polygons. The default.</summary>
    HighResolution,
    /// <summary>The cell rasterizer: one-pixel lines between cell centers. The fallback.</summary>
    Cells,
}

/// <summary>What happens to the labels in the pixels.</summary>
public enum RasterLabels : byte {
    /// <summary>Label cells are cleared to the background so the host's terminal text reads over the image. The default, as in the cell rasterizer.</summary>
    Reserve,
    /// <summary>Geometry under labels is kept; the host draws text above the image (for example kitty with a negative z-index).</summary>
    Overlay,
    /// <summary>Labels are drawn into the pixels using their host font face or the embedded outline font, so a PNG file is self-contained. The embedded font has no CJK or emoji; see <c>SOURCES.md</c>.</summary>
    Bake,
}

/// <summary>
/// How a scene becomes pixels. New options have the defaults: high resolution, 10×20 pixel cells, scale 1, reserved labels, transparent
/// background.
/// </summary>
public sealed record RasterOptions {
    /// <summary>What a call without options draws with.</summary>
    internal static readonly RasterOptions Default = new();

    /// <summary>The defaults at a scale, which is checked here, before anything is laid out.</summary>
    internal static RasterOptions At(float scale) => scale == 1 ? Default : RasterSettings.IsScale(scale) ? new() { Scale = scale }
        : throw new ArgumentOutOfRangeException(nameof(scale), scale, RasterSettings.ScaleRange);

    /// <summary>Cell or high-resolution rasterizer.</summary>
    public RasterMode Mode { get; init; } = RasterMode.HighResolution;
    /// <summary>Width of one scene cell in pixels before <see cref="Scale"/>, 1–128.</summary>
    public int CellWidth { get; init; } = 10;
    /// <summary>Height of one scene cell in pixels before <see cref="Scale"/>, 1–256.</summary>
    public int CellHeight { get; init; } = 20;
    /// <summary>
    /// How many times larger the picture is: above 0 and at most 8, where 2 is right for a screen of high resolution. A cell is
    /// <c>CellWidth × Scale</c> pixels wide, rounded to a whole pixel.
    /// </summary>
    public float Scale { get; init; } = 1;
    /// <summary>Stroke width in pixels before <see cref="Scale"/> for unstyled geometry (high resolution only).</summary>
    public float LineWidth { get; init; } = 1.25f;
    /// <summary>Label treatment.</summary>
    public RasterLabels Labels { get; init; }
    /// <summary>The opaque color for default ink and baked label text (the cell raster's "inherit foreground").</summary>
    public RgbaColor Foreground { get; init; } = 0xd4d4d4;
    /// <summary>
    /// The opaque color behind the drawing, as <c>0xFFFFFF</c>. Null and <see cref="RgbaColor.Transparent"/> leave it transparent, and nothing
    /// between is allowed.
    /// </summary>
    public RgbaColor? Background { get; init; }
    /// <summary>
    /// The opaque color a transparent image will sit on (a terminal's background), or null when unknown. It is never painted: formats
    /// whose pixels are only transparent or opaque (sixel, indexed PNG) blend soft edges onto it instead of cutting them off.
    /// Ignored when <see cref="Background"/> is set.
    /// </summary>
    public RgbaColor? Matte { get; init; }
}
