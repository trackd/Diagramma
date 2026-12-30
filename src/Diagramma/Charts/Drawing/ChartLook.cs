using Diagramma.Layout.Pixels;
using Diagramma.Rendering;

namespace Diagramma.Charts.Drawing;

/// <summary>What a Mermaid diagram's configuration and theme say about a chart, by type; a host's chart has none.</summary>
internal abstract class ChartLook;

/// <summary>An xychart's own sizes. A chart with this look also bounds its texts to the room they have.</summary>
internal sealed class XyChartLook : ChartLook {
    internal CartesianTypography? Typography { get; init; }
    /// <summary>The least part of the height the plot keeps, in percent.</summary>
    internal float PlotReservedSpacePercent { get; init; } = 50;
    internal bool ShowTitle { get; init; } = true;
}

/// <summary>A pie's configuration and outlines.</summary>
internal sealed class PieLook : ChartLook {
    internal static PieLook None { get; } = new();
    /// <summary>The lines of each slice's name that draws styled runs, by slice; null for one that is plain text, or when all are.</summary>
    internal IReadOnlyList<List<PixelTextLine>?>? Labels { get; init; }
    /// <summary>The lines of a title that draws styled runs, or null.</summary>
    internal List<PixelTextLine>? Title { get; init; }
    internal float TextPosition { get; init; } = 0.75f;
    internal string LegendPosition { get; init; } = "right";
    /// <summary><c>highlightSlice</c>: the slice drawn opaque and 1.05 times as large about the centre, or -1.</summary>
    internal int Highlight { get; init; } = -1;
    /// <summary>The author's <c>pieOpacity</c> for the slices; unset, the theme family's (0.7 classic, opaque tints otherwise).</summary>
    internal float? Opacity { get; init; }
    /// <summary>The author's pie outlines: <c>pieStroke&lt;n&gt;</c>, <c>pieEmptyStrokeColor</c> and <c>pieLegendStrokeWidth</c>.</summary>
    internal PiePaint Paint { get; init; } = PiePaint.None;
}

/// <summary>A radar's configuration and theme tokens.</summary>
internal sealed class RadarLook : ChartLook {
    internal static RadarLook None { get; } = new();
    internal float? AxisScaleFactor { get; init; }
    internal float? AxisLabelFactor { get; init; }
    internal float? CurveTension { get; init; }
    internal RadarCanvas? Canvas { get; init; }
    /// <summary>Stroke widths, opacities, the axis and legend font sizes and the legend swatch.</summary>
    internal RadarPaint Paint { get; init; } = RadarPaint.Default;
    /// <summary><c>min</c> and <c>max</c>, which place a value by <see cref="ChartView.RadarShare"/>, even when <c>max</c> is not above <c>min</c>.</summary>
    internal (double Minimum, double Maximum)? Range { get; init; }
}

/// <summary>A treemap's configuration and colours.</summary>
internal sealed class TreemapLook {
    internal float? Padding { get; init; }
    internal float? NodeWidth { get; init; }
    internal float? NodeHeight { get; init; }
    internal bool? ShowValues { get; init; }
    internal TreemapValueFormat? ValueFormat { get; init; }
    internal TreemapPaint? Paint { get; init; }
}

internal enum SankeyLinkColor : byte { Gradient, Source, Target, Fixed }

/// <summary>A sankey's configuration, and the styled lines of its names.</summary>
internal sealed class SankeyLook {
    internal float? NodeWidth { get; set; }
    internal float? NodePadding { get; set; }
    internal bool? ShowValues { get; set; }
    /// <summary>
    /// <c>labelStyle: outlined</c>: a node's label goes left of it in the layers before the one holding the
    /// largest node, right of it from there on (instead of by which half of the canvas the node is in).
    /// </summary>
    internal bool OutlinedLabels { get; set; }
    internal string Prefix { get; set; } = string.Empty;
    internal string Suffix { get; set; } = string.Empty;
    internal string? Alignment { get; set; }
    internal SankeyLinkColor LinkColor { get; set; }
    internal int FixedLinkColor { get; set; }
    internal int?[]? NodeColors { get; set; }
    /// <summary>The styled lines of the labels that have any (tags, line breaks, a markdown string), by place; null where the name is the label.</summary>
    internal List<List<PixelTextLine>?>? Labels { get; set; }
}

/// <summary>A gantt's configuration.</summary>
internal sealed class GanttLook {
    /// <summary>How the axis format writes a date.</summary>
    internal required Func<DateTime, string> Label { get; init; }
    internal DateTime? CurrentTime { get; init; }
    internal RgbaColor CurrentTimeInk { get; init; }
    internal float CurrentTimeWidth { get; init; }
    /// <summary>
    /// The host's width is less than Mermaid 13's own 1,200 px, which has no rule for one: the title and the section names wrap to
    /// their room, a task's name stands where it can be read, and the grid stops at a name beside its bar.
    /// </summary>
    internal bool Narrow { get; init; }
    /// <summary>The bar, padding, font and section metrics (<c>gantt.*</c>).</summary>
    internal GanttMetrics Metrics { get; init; }
}

/// <summary>A quadrant chart's configuration.</summary>
internal sealed class QuadrantLook {
    internal QuadrantMetrics? Metrics { get; init; }
}

/// <summary>Which scene parts a chart's areas are recorded for. They change nothing that is drawn.</summary>
internal sealed class ChartSourceParts {
    /// <summary>The first spoke's part of a radar, or the first quarter's of a quadrant chart; the others follow.</summary>
    internal int AxisFirst { get; set; } = -1;
    /// <summary>For each series its own part, or -1, and its first value's; the other values' follow.</summary>
    internal List<(int Group, int First)> Series { get; } = [];
    /// <summary>For each annotation its part.</summary>
    internal List<int> Notes { get; } = [];
}
