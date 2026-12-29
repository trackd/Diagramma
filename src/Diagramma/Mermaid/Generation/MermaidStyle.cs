
namespace Diagramma.Mermaid;

/// <summary>Colours and lines of an element. What is left out keeps the look of the theme.</summary>
/// <remarks>Colours are numbers, <c>0xRRGGBB</c>.</remarks>
public readonly record struct MermaidStyle {
    private readonly int _fill, _stroke, _text; // one more than the colour, so that zero is none

    /// <summary>The colour of the background.</summary>
    public int? Fill { get => Get(_fill); init => _fill = Set(value); }

    /// <summary>The colour of the outline, or of the line of an edge.</summary>
    public int? Stroke { get => Get(_stroke); init => _stroke = Set(value); }

    /// <summary>The colour of the text.</summary>
    public int? Text { get => Get(_text); init => _text = Set(value); }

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
        WriteColor(output, ref separator, "fill:", _fill);
        WriteColor(output, ref separator, "stroke:", _stroke);
        WriteColor(output, ref separator, "color:", _text);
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
        WriteColor(output, ref separator, " color: ", _fill);
        WriteColor(output, ref separator, " stroke-color: ", _stroke);
        if (StrokeWidth > 0) {
            output.Write(separator);
            output.Write(" stroke-width: ");
            output.Write(StrokeWidth);
            output.Write("px");
        }
    }

    /// <summary>Throws if anything is set that <paramref name="what"/> has not.</summary>
    internal void ThrowIfOther(string what, bool hasText, bool hasStroke = true, string parameter = "style") {
        if (Dashed || Bold || (!hasText && _text != 0) || (!hasStroke && (_stroke != 0 || StrokeWidth > 0)))
            throw new ArgumentException($"{what} can have a {nameof(Fill)}{(hasText ? $", a {nameof(Text)}" : "")}{(hasStroke ? $", a {nameof(Stroke)} and a {nameof(StrokeWidth)}" : "")} only.", parameter);
    }

    private static void WriteColor(SourceText output, ref string separator, string property, int stored) {
        if (stored == 0)
            return;
        output.Write(separator);
        output.Write(property);
        WriteColor(output, stored - 1);
        separator = ",";
    }

    private static void WriteColor(SourceText output, ref char separator, string property, int stored) {
        if (stored == 0)
            return;
        output.Write(separator);
        output.Write(property);
        WriteColor(output, stored - 1);
        separator = ',';
    }

    /// <summary>Writes a colour as <c>#rrggbb</c>.</summary>
    internal static void WriteColor(SourceText output, int rgb) {
        output.Write('#');
        Span<char> digits = stackalloc char[6];
        _ = rgb.TryFormat(digits, out _, "x6", CultureInfo.InvariantCulture);
        output.Write(digits);
    }

    private static int? Get(int stored) => stored == 0 ? null : stored - 1;

    private static int Set(int? value) {
        if (value is not { } color)
            return 0;
        ArgumentOutOfRangeException.ThrowIfNegative(color, nameof(value));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(color, 0xffffff, nameof(value));
        return color + 1;
    }
}
