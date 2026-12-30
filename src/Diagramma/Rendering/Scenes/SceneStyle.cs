namespace Diagramma.Rendering;

/// <summary>How a shape, a line or a label is drawn where it is not drawn as the theme says. What is not set is the theme's.</summary>
public readonly record struct SceneStyle {
    /// <summary>The outline's or the line's color; unset by default.</summary>
    public TextColor Stroke { get; init; }

    /// <summary>The color inside the outline; unset by default.</summary>
    public TextColor Fill { get; init; }

    /// <summary>The text's color; unset by default.</summary>
    public TextColor Color { get; init; }

    /// <summary>Bold, italic and the lines on the text, or null when unspecified.</summary>
    public LabelDecoration? Decoration { get; init; }

    /// <summary>The outline's or the line's width in whole pixels, or null when unspecified.</summary>
    public byte? StrokeWidth { get; init; }

    /// <summary>The dash pattern (<c>stroke-dasharray</c>), or null when unspecified. One that adds up to nothing (<see cref="StrokePattern.IsSolid"/>) selects a solid border.</summary>
    public StrokePattern? StrokeDash { get; init; }

    /// <summary>The properties few styles have, or null.</summary>
    internal StyleExtras? More { get; init; }

    /// <summary>An authored <c>stroke-dashoffset</c> in pixels, which <see cref="StrokeDash"/> already starts at; null when unspecified.</summary>
    internal float? DashOffset => More?.DashOffset;

    /// <summary>An authored <c>stroke-linecap</c>, for the lines that read it; null when unspecified.</summary>
    internal StrokeCap? LineCap { get; init; }

    /// <summary>
    /// A line's dashes: the authored ones, else <paramref name="own"/> from the authored offset, ending in the authored cap, else
    /// <paramref name="cap"/>. Null for a solid line.
    /// </summary>
    internal StrokePattern? Dashes(StrokePattern? own, StrokeCap cap) =>
        (StrokeDash ?? own?.WithOffset(DashOffset ?? 0)) is { IsSolid: false } pattern ? pattern.WithCap(LineCap ?? cap) : null;

    /// <summary>The width in pixels where <see cref="StrokeWidth"/> cannot say it, a fraction or one above 8; 0 otherwise.</summary>
    internal float ExactWidth { get; init; }

    /// <summary>The outline's width in pixels as authored, or null when unspecified.</summary>
    internal float? Width => StrokeWidth is not { } whole ? null : ExactWidth > 0 && Whole(ExactWidth) == whole ? ExactWidth : whole;

    /// <summary>This outline's width as a scene records it: the authored one, else <paramref name="pixels"/>.</summary>
    internal float LineWidth(float pixels) => (Width ?? pixels) * PixelScene.LinePixel;

    internal SceneStyle WithWidth(float pixels) {
        byte whole = Whole(pixels);
        return this with { StrokeWidth = whole, ExactWidth = pixels == whole ? 0 : pixels };
    }

    private static byte Whole(float pixels) => pixels > 0 ? (byte)Math.Clamp(MathF.Round(pixels), 1, 8) : (byte)0;

    internal byte? FillOpacity { get; init; }
    /// <summary>An authored <c>opacity</c>, of a whole shape or line and of its text; a terminal cell has none.</summary>
    internal byte? Opacity { get; init; }
    /// <summary>Explicitly cleared decoration properties; later authored sets override matching clears.</summary>
    internal LabelDecoration DecorationReset { get; init; }

    /// <summary>
    /// An authored <c>font-size</c>: pixels when positive, a negated multiple of the inherited size (<c>em</c>, <c>%</c>, <c>larger</c>)
    /// when negative, and 0 when unspecified.
    /// </summary>
    internal float FontSize { get; init; }

    /// <summary>
    /// <paramref name="inherited"/> at the authored size, which Mermaid 13 measures and draws a label in when it is above 0 and
    /// below 1000 px (shared/src/svg/graph.ts <c>textStyle</c>). <paramref name="scale"/> is the host's font over 16 px.
    /// </summary>
    internal LabelFont Font(LabelFont inherited, float scale) {
        if (FontSize != 0) {
            float size = FontSize < 0 ? -FontSize * inherited.Size : FontSize * scale;
            if (size > 0 && size < 1000 * scale)
                inherited = inherited with { Size = size };
        }
        return More is null ? inherited : More.Apply(inherited);
    }

    internal LabelDecoration Decorate(LabelDecoration inherited) => (inherited & ~DecorationReset) | (Decoration ?? LabelDecoration.None);

    internal SceneStyle Merge(in SceneStyle other) => new() {
            Stroke = other.Stroke.IsDefault ? Stroke : other.Stroke,
            Fill = other.Fill.IsDefault ? Fill : other.Fill,
            Color = other.Color.IsDefault ? Color : other.Color,
            Decoration = Decoration is null && other.Decoration is null && other.DecorationReset == LabelDecoration.None ? null : other.Decorate(Decoration ?? LabelDecoration.None),
            StrokeWidth = other.StrokeWidth ?? StrokeWidth,
            StrokeDash = (other.DashOffset ?? DashOffset) is { } offset ? (other.StrokeDash ?? StrokeDash)?.WithOffset(offset) : other.StrokeDash ?? StrokeDash,
            More = StyleExtras.Merge(More, other.More, (((other.Decoration ?? LabelDecoration.None) | other.DecorationReset) & LabelDecoration.Bold) != 0),
            LineCap = other.LineCap ?? LineCap,
            FillOpacity = other.FillOpacity ?? FillOpacity,
            Opacity = other.Opacity ?? Opacity,
            FontSize = other.FontSize == 0 ? FontSize : other.FontSize,
            ExactWidth = other.StrokeWidth is null ? ExactWidth : other.ExactWidth,
            DecorationReset = (DecorationReset | other.DecorationReset) & ~(other.Decoration ?? LabelDecoration.None),
        };

    /// <summary>
    /// The style of a terminal cell, which has no opacity: a translucent fill is mixed over the cell's own background, and the text
    /// over the result. A transparent color leaves the cell as it is.
    /// </summary>
    internal TextStyle Resolve(TextStyle fallback) => new(
        On(fallback.Foreground, Color, On(fallback.Background, Fill, fallback.Background)),
        On(fallback.Background, Fill, fallback.Background),
        DecorationReset == LabelDecoration.None ? Decoration ?? fallback.Decoration : Decorate(fallback.Decoration), fallback.Hyperlink);

    /// <summary>A terminal cell's color: <paramref name="color"/> over <paramref name="ground"/>, or <paramref name="own"/> where it is unset or transparent.</summary>
    internal static int On(int own, TextColor color, int ground) => color.IsDefault || color.Alpha == 0 ? own : color.Over(ground);

    /// <inheritdoc cref="On(int, TextColor, int)"/>
    internal static TextColor On(TextColor own, TextColor color, TextColor ground) =>
        color.IsDefault || color.Alpha == 0 ? own : color.Alpha == 255 ? color : TextColor.FromRgb(color.Over(ground.Rgb));
}
