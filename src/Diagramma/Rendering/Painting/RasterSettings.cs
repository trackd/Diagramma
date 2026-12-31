namespace Diagramma.Rendering.Painting;

/// <summary><see cref="RasterOptions"/> as the painters pass them: a value, so that a scene's theme changes them without allocating. No color is -1.</summary>
internal readonly record struct RasterSettings {
    public RasterSettings() {
    }

    /// <summary>The host's options, or the defaults for null.</summary>
    public static implicit operator RasterSettings(RasterOptions? host) {
        RasterOptions options = host ?? RasterOptions.Default;
        return new RasterSettings {
            Mode = options.Mode,
            CellWidth = options.CellWidth,
            CellHeight = options.CellHeight,
            Scale = options.Scale,
            LineWidth = options.LineWidth,
            Labels = options.Labels,
            Foreground = options.Foreground is { IsOpaque: true, Rgb: var ink } ? ink : int.MinValue,
            Background = Color(options.Background),
            Matte = Color(options.Matte),
        };
    }

    /// <summary>-1 is no color in here only: a host's own negative one stays out of range, and so does a half transparent one.</summary>
    private static int Color(RgbaColor? host) => host switch {
        null or { Rgb: >= 0 and <= 0xffffff, Alpha: 0 } => -1,
        { Rgb: >= 0, IsOpaque: true } color => color.Rgb,
        _ => int.MinValue,
    };

    public RasterMode Mode { get; init; } = RasterMode.HighResolution;
    public int CellWidth { get; init; } = 10;
    public int CellHeight { get; init; } = 20;
    public float Scale { get; init; } = 1;
    public float LineWidth { get; init; } = 1.25f;
    public RasterLabels Labels { get; init; }
    public int Foreground { get; init; } = 0xd4d4d4;
    public int Background { get; init; } = -1;
    public int Matte { get; init; } = -1;

    internal int QuantizerMatte => Background >= 0 ? Background : Matte;
    internal int PixelCellWidth => Pixels(CellWidth);
    internal int PixelCellHeight => Pixels(CellHeight);

    private int Pixels(int side) => Math.Max(1, (int)MathF.Round(side * Scale));

    internal const string ScaleRange = "The scale is a number above 0 and at most 8.";

    internal static bool IsScale(float scale) => scale is > 0 and <= 8;

    internal void Validate() {
        if (CellWidth is < 1 or > 128)
            throw new ArgumentOutOfRangeException(nameof(CellWidth));
        if (CellHeight is < 1 or > 256)
            throw new ArgumentOutOfRangeException(nameof(CellHeight));
        if (!IsScale(Scale))
            throw new ArgumentOutOfRangeException(nameof(Scale), Scale, ScaleRange);
        if (Mode == RasterMode.Cells && (PixelCellWidth > 128 || PixelCellHeight > 256))
            throw new ArgumentOutOfRangeException(nameof(Scale), "Cell mode supports at most 128×256 pixel cells.");
        if (LineWidth is not (> 0 and <= 64))
            throw new ArgumentOutOfRangeException(nameof(LineWidth));
        if ((uint)Foreground > 0xffffff)
            throw new ArgumentOutOfRangeException(nameof(Foreground));
        if (Background is < -1 or > 0xffffff)
            throw new ArgumentOutOfRangeException(nameof(Background));
        if (Matte is < -1 or > 0xffffff)
            throw new ArgumentOutOfRangeException(nameof(Matte));
        if (Mode > RasterMode.Cells)
            throw new ArgumentOutOfRangeException(nameof(Mode));
        if (Labels > RasterLabels.Bake)
            throw new ArgumentOutOfRangeException(nameof(Labels));
    }
}
