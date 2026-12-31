namespace Diagramma.Charts;

/// <summary>How a <see cref="ChartModel"/> is drawn: its size, colours, font and the way it writes numbers and times. Everything left out is the chart's own.</summary>
public sealed record ChartOptions {
    /// <summary>The width of the image in pixels, 1–16384, or null for what the chart needs. A chart that does not fit gives up its legend, then its title, then its axes.</summary>
    public int? Width { get; init; }
    /// <summary>The height of the image in pixels, 1–16384, or null for what the chart needs.</summary>
    public int? Height { get; init; }
    /// <summary>The colours, or null for a built-in palette on the background of the page or terminal, as <see cref="DiagramTheme.Terminal"/>.</summary>
    public DiagramTheme? Theme { get; init; }
    /// <summary>The font of the labels, or null for the built-in one at 14 pixels.</summary>
    public LabelFont? Font { get; init; }
    /// <summary>The culture numbers and times are written in, or null for the invariant one, so a chart is the same on every machine.</summary>
    public CultureInfo? Culture { get; init; }
    /// <summary>The zone times are shown in, or null for UTC, so a chart is the same on every machine.</summary>
    public TimeZoneInfo? TimeZone { get; init; }
}

/// <summary>The options inside the library. Distances are pixels before <see cref="RasterOptions.Scale"/>.</summary>
internal readonly record struct ChartSettings {
    /// <summary>Creates options for a chart of its own size.</summary>
    public ChartSettings() {
    }

    /// <summary>What a host asked for; a theme and a size of their own go before those in its options.</summary>
    internal static ChartSettings From(ChartOptions? options, DiagramTheme? theme = null, int? width = null, int? height = null) {
        ChartSettings settings = new() {
            Width = Side(width, nameof(width)) ?? Side(options?.Width, nameof(ChartOptions.Width)) ?? 0,
            Height = Side(height, nameof(height)) ?? Side(options?.Height, nameof(ChartOptions.Height)) ?? 0,
            Theme = DiagramTheme.ForLayout(theme ?? options?.Theme),
            Culture = options?.Culture,
            TimeZone = options?.TimeZone,
        };
        return options?.Font is { } font ? settings with { Font = font } : settings;

        // Zero is "as the chart needs" inside, and a mistake outside.
        static int? Side(int? size, string name) {
            return size is < 1 or > 16384
            ? throw new ArgumentOutOfRangeException(name, size, "A chart is from 1 to 16384 pixels wide and high.") : size;
        }
    }

    /// <summary>The image's width, or 0 for what the chart needs. A chart that does not fit gives up its legend, then its title, then its axes.</summary>
    public int Width { get; init; }
    /// <summary>The image's height, or 0 for what the chart needs.</summary>
    public int Height { get; init; }
    /// <summary>The font of the labels.</summary>
    public LabelFont Font { get; init; } = new() { Size = 14 };
    /// <summary>Space around the drawing, 0–1000.</summary>
    public float Margin { get; init; } = 8;
    /// <summary>The colors, or null for the host's and a built-in palette.</summary>
    public DiagramTheme? Theme { get; init; }
    /// <summary>
    /// The culture for the chart's tick labels, value labels and dates; null, the default, is the invariant one, so a chart is
    /// the same on every machine.
    /// </summary>
    public CultureInfo? Culture { get; init; }
    /// <summary>The zone times are shown in; null is UTC.</summary>
    public TimeZoneInfo? TimeZone { get; init; }
    /// <summary>The time that is now for the host, whose date an empty schedule shows; null takes the clock's, in UTC.</summary>
    internal DateTimeOffset? Now { get; init; }
    /// <summary>An X coordinate to mark with a line across the plot, as where the pointer is.</summary>
    public double? Crosshair { get; init; }
    /// <summary>A point to mark, as what the pointer is on.</summary>
    public (int Series, int Index)? Highlight { get; init; }

    internal void Validate() {
        Font.Validate();
        Theme?.Validate();
        if (Width is < 0 or > 16384)
            throw new ArgumentOutOfRangeException(nameof(Width));
        if (Height is < 0 or > 16384)
            throw new ArgumentOutOfRangeException(nameof(Height));
        if (Margin is not (>= 0 and <= 1000))
            throw new ArgumentOutOfRangeException(nameof(Margin));
    }
}
