
namespace Diagramma.Mermaid;

/// <summary>Colours and lines of an element. What is left out keeps the look of the theme.</summary>
/// <remarks>Colours are numbers, <c>0xRRGGBB</c>, or <c>new(0xRRGGBB, 128)</c> for a half transparent one.</remarks>
public readonly record struct MermaidStyle {
    // Not three RgbaColor?, which are twice as long.
    private readonly int _fill, _stroke, _text;
    private readonly byte _fillAlpha, _strokeAlpha, _textAlpha;
    private readonly Colors _given;

    [Flags]
    private enum Colors : byte { None, Fill = 1, Stroke = 2, Text = 4 }

    /// <summary>The colour of the background.</summary>
    public RgbaColor? Fill {
        get => (_given & Colors.Fill) == 0 ? null : new RgbaColor(_fill, _fillAlpha);
        init {
            RgbaColor color = Checked(value);
            (_fill, _fillAlpha) = (color.Rgb, color.Alpha);
            _given = value is null ? _given & ~Colors.Fill : _given | Colors.Fill;
        }
    }

    /// <summary>The colour of the outline, or of the line of an edge.</summary>
    public RgbaColor? Stroke {
        get => (_given & Colors.Stroke) == 0 ? null : new RgbaColor(_stroke, _strokeAlpha);
        init {
            RgbaColor color = Checked(value);
            (_stroke, _strokeAlpha) = (color.Rgb, color.Alpha);
            _given = value is null ? _given & ~Colors.Stroke : _given | Colors.Stroke;
        }
    }

    /// <summary>The colour of the text.</summary>
    public RgbaColor? Text {
        get => (_given & Colors.Text) == 0 ? null : new RgbaColor(_text, _textAlpha);
        init {
            RgbaColor color = Checked(value);
            (_text, _textAlpha) = (color.Rgb, color.Alpha);
            _given = value is null ? _given & ~Colors.Text : _given | Colors.Text;
        }
    }

    /// <summary>The width of the outline or line in pixels; 0 for the theme's.</summary>
    public int StrokeWidth {
        get;
        init {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 100);
            field = value;
        }
    }

    /// <summary>Draws the outline or line dashed.</summary>
    public bool Dashed { get; init; }

    /// <summary>Draws the text bold.</summary>
    public bool Bold { get; init; }

    internal bool IsDefault => this == default;

    /// <param name="output">Where to.</param>
    /// <param name="dashes">The pattern of a dashed line.</param>
    internal void WriteTo(SourceText output, string dashes = "5 5") {
        char separator = ' ';
        WriteColor(output, ref separator, "fill:", Fill);
        WriteColor(output, ref separator, "stroke:", Stroke);
        WriteColor(output, ref separator, "color:", Text);
        if (StrokeWidth > 0) {
            output.Write(separator);
            output.Write("stroke-width:");
            output.Write(StrokeWidth);
            output.Write("px");
            separator = ',';
        }
        if (Dashed) {
            output.Write(separator);
            output.Write("stroke-dasharray:");
            output.Write(dashes);
            separator = ',';
        }
        if (Bold) {
            output.Write(separator);
            output.Write("font-weight:bold");
        }
        output.Write('\n');
    }

    /// <summary>Writes the colours and the width as the values that a point has behind its place.</summary>
    /// <param name="output">Where to.</param>
    /// <param name="separator">What stands before the first of them.</param>
    internal void WritePoint(SourceText output, string separator) {
        WriteColor(output, ref separator, " color: ", Fill);
        WriteColor(output, ref separator, " stroke-color: ", Stroke);
        if (StrokeWidth > 0) {
            output.Write(separator);
            output.Write(" stroke-width: ");
            output.Write(StrokeWidth);
            output.Write("px");
        }
    }

    /// <summary>Throws if a colour lets something through, where Mermaid takes six digits only.</summary>
    internal void ThrowIfTranslucent(string what, string parameter = "style") {
        if (Fill is { IsOpaque: false } || Stroke is { IsOpaque: false } || Text is { IsOpaque: false })
            throw new ArgumentException($"{what} can have opaque colours only.", parameter);
    }

    /// <summary>Throws if anything is set that <paramref name="what"/> has not.</summary>
    internal void ThrowIfOther(string what, bool hasText, bool hasStroke = true, string parameter = "style") {
        if (Dashed || Bold || (!hasText && Text is not null) || (!hasStroke && (Stroke is not null || StrokeWidth > 0)))
            throw new ArgumentException($"{what} can have a {nameof(Fill)}{(hasText ? $", a {nameof(Text)}" : "")}{(hasStroke ? $", a {nameof(Stroke)} and a {nameof(StrokeWidth)}" : "")} only.", parameter);
    }

    private static void WriteColor(SourceText output, ref string separator, string property, RgbaColor? given) {
        if (given is not { } color)
            return;
        output.Write(separator);
        output.Write(property);
        WriteColor(output, color);
        separator = ",";
    }

    private static void WriteColor(SourceText output, ref char separator, string property, RgbaColor? given) {
        if (given is not { } color)
            return;
        output.Write(separator);
        output.Write(property);
        WriteColor(output, color);
        separator = ',';
    }

    /// <summary>Writes a colour as <c>#rrggbb</c>, or as <c>#rrggbbaa</c> when it is not opaque: <c>rgba(…)</c> has commas, which end a style.</summary>
    internal static void WriteColor(SourceText output, RgbaColor color) {
        output.Write('#');
        Span<char> digits = stackalloc char[8];
        _ = color.Rgb.TryFormat(digits, out int written, "x6", CultureInfo.InvariantCulture);
        if (!color.IsOpaque) {
            _ = color.Alpha.TryFormat(digits[written..], out int more, "x2", CultureInfo.InvariantCulture);
            written += more;
        }
        output.Write(digits[..written]);
    }

    private static RgbaColor Checked(RgbaColor? value) {
        if (value is not { } color)
            return default;
        RgbaColor.ThrowIfNone(color, nameof(value));
        return color;
    }
}
