namespace Diagramma.Text;

/// <summary>How a run of text is decorated; the values combine. SVG and PNG draw bold, italic and the lines; the rest is for a terminal.</summary>
[Flags]
public enum LabelDecoration : ushort {
    /// <summary>Plain text.</summary>
    None = 0,
    /// <summary>Slanted text.</summary>
    Italic = 1,
    /// <summary>Bold text.</summary>
    Bold = 2,
    /// <summary>A line below the text.</summary>
    Underline = 4,
    /// <summary>A line through the text.</summary>
    Strikethrough = 8,
    /// <summary>Fainter text.</summary>
    Dim = 16,
    /// <summary>Text that blinks slowly.</summary>
    SlowBlink = 32,
    /// <summary>Text with its foreground and background swapped.</summary>
    Invert = 64,
    /// <summary>Text that takes its room but is not shown.</summary>
    Conceal = 128,
    /// <summary>Text that blinks fast.</summary>
    RapidBlink = 256,
    /// <summary>A line above the text, which SVG and raster output draw; a terminal cell has none.</summary>
    Overline = 512
}

/// <summary>The colours, decoration and link of terminal text. The default value has the terminal's own colours and no decoration.</summary>
public readonly record struct TextStyle {
    /// <summary>Creates a style; what is left out is the terminal's own.</summary>
    public TextStyle(TextColor foreground = default, TextColor background = default, LabelDecoration decoration = LabelDecoration.None, string? hyperlink = null) {
        Foreground = foreground;
        Background = background;
        Decoration = decoration;
        Hyperlink = hyperlink;
    }

    /// <summary>The default value: the terminal's own colours, without decoration or link.</summary>
    public static TextStyle Plain => default;
    /// <summary>The colour of the text; the default is the terminal's own.</summary>
    public TextColor Foreground { get; init => field = value.Opaque; }
    /// <summary>The colour behind the text; the default is the terminal's own.</summary>
    public TextColor Background { get; init => field = value.Opaque; }
    /// <summary>Bold, italic, lines and the like.</summary>
    public LabelDecoration Decoration { get; init; }
    /// <summary>The OSC 8 hyperlink, or null. Control characters are refused, as in <see cref="WithHyperlink"/>.</summary>
    /// <exception cref="ArgumentException">The link has a control character, which could end the sequence it is written in.</exception>
    public string? Hyperlink {
        get;
        init {
            if (value is not null) {
                foreach (char character in value) {
                    if (char.IsControl(character))
                        throw new ArgumentException("Links cannot contain control characters.", nameof(value));
                }
            }
            field = value;
        }
    }

    /// <summary>The same style with another colour of the text.</summary>
    /// <param name="color">The new colour.</param>
    public TextStyle WithForeground(TextColor color) => this with { Foreground = color };
    /// <summary>The same style with another colour behind the text.</summary>
    /// <param name="color">The new colour.</param>
    public TextStyle WithBackground(TextColor color) => this with { Background = color };
    /// <summary>The same style with another decoration, which replaces the one it had.</summary>
    /// <param name="decoration">The new decoration, or several joined with <c>|</c>.</param>
    public TextStyle WithDecoration(LabelDecoration decoration) => this with { Decoration = decoration };
    /// <summary>An OSC 8 hyperlink. Control characters are refused; the scheme is not checked, so a URL from diagram text goes through <see cref="Rendering.SceneLink.TryGetSafeUrl"/> first.</summary>
    public TextStyle WithHyperlink(string? uri) => this with { Hyperlink = uri };
}
