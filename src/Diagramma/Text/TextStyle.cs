namespace Diagramma.Text;

[Flags]
public enum LabelDecoration : ushort {
    None = 0,
    Italic = 1,
    Bold = 2,
    Underline = 4,
    Strikethrough = 8,
    Dim = 16,
    SlowBlink = 32,
    Invert = 64,
    Conceal = 128,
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

    public TextStyle WithForeground(TextColor color) => this with { Foreground = color };
    public TextStyle WithBackground(TextColor color) => this with { Background = color };
    public TextStyle WithDecoration(LabelDecoration decoration) => this with { Decoration = decoration };
    /// <summary>An OSC 8 hyperlink. Control characters are refused; the scheme is not checked, so a URL from diagram text goes through <see cref="Rendering.SceneLink.TryGetSafeUrl"/> first.</summary>
    public TextStyle WithHyperlink(string? uri) => this with { Hyperlink = uri };
}
