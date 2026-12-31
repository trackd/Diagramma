using System.Numerics;

namespace Diagramma.Layout.Pixels.Drawing;

/// <summary>
/// What chart types draw on: shapes go straight to the scene, text is kept until emitted, and the title is centered
/// over whatever width the chart turns out to have.
/// </summary>
internal sealed partial class PixelChart {
    /// <summary>Grid lines and other quiet ink: the foreground, mostly transparent, so it suits any background.</summary>
    internal static readonly RgbaColor Quiet = new(PixelScene.Foreground, 70);
    /// <summary>A host's chart's grid, which stays behind its marks.</summary>
    internal static readonly RgbaColor Grid = new(PixelScene.Foreground, 36);
    private readonly List<GeometryLabel> _labels = [];
    private int _emittedLabels;
    private readonly string? _caption;
    private PixelText? _title;
    private LabelFont _titleFont;
    private float _titleLineHeight, _titlePadding;
    private bool _titleBold;
    private float? _titleCenter, _titleMiddle;
    private int? _titleColor;
    // Texts of this drawing and of the one before it: a chart that is drawn again mostly writes the same.
    private Dictionary<(string Text, float Width, bool Bold, LabelFont Font, float LineHeight), PixelText>? _texts, _oldTexts;

    private Dictionary<(int Color, bool Given, int Ground), MarkStyle>? _marks;

    /// <summary>A mark's style in this chart's theme (<see cref="MarkStyle.Of"/>), worked out once a colour.</summary>
    internal MarkStyle Mark(int color, bool given = false, int? ground = null) {
        (int color, bool given, int) key = (color, given, ground ?? -1);
        _marks ??= [];
        if (!_marks.TryGetValue(key, out MarkStyle style)) {
            // Colours a host makes up as it goes do not pile up.
            if (_marks.Count >= 256)
                _marks.Clear();
            _marks[key] = style = MarkStyle.Of(color, Options.Theme, given, ground);
        }
        return style;
    }

    /// <summary>Draws a rectangle in a style, its outline inside it; one too thin for both is drawn whole in the strong colour.</summary>
    internal void Mark(Vector2 min, Vector2 max, in MarkStyle style, float radius = 0) {
        float inset = style.Outline * 0.625f;
        if (style.Outline > 0 && MathF.Min(max.X - min.X, max.Y - min.Y) < 4 * inset) {
            Scene.FillRectangle(min, max, 0, new RgbaColor(style.Ink));
            return;
        }
        Scene.FillRectangle(min, max, radius, style.Fill);
        if (style.Outline > 0)
            Scene.StrokeRectangle(min + new Vector2(inset), max - new Vector2(inset), radius, style.Ink, style.Outline);
    }

    /// <summary>The theme's text colour where it reads on a mark's fill, else black or white; the page's own where nothing says what the page is.</summary>
    internal int TextOn(RgbaColor fill) => Options.Theme is not { } theme ? fill.IsOpaque ? ReadableContrast(fill.Rgb) : PixelScene.Foreground
        : ReadableOn(theme.Text.Rgb, fill.IsOpaque ? fill.Rgb : ThemeVariables.Mix(fill.Rgb, theme.Background.Rgb, fill.Alpha / 255.0));

    internal PixelChart(in LayoutSettings options, string? caption) {
        Options = options;
        Scene = new(options.DrawnOnce);
        _caption = caption;
        if (options.CaptionRuns(caption) is { } runs)
            Style(caption!, runs);
    }

    /// <summary>Starts over, keeping what can be used again. Texts are only kept from the second drawing on.</summary>
    internal void Reset(in LayoutSettings options) {
        Scene.Clear();
        _labels.Clear();
        _emittedLabels = 0;
        _title = null;
        Dictionary<(string Text, float Width, bool Bold, LabelFont Font, float LineHeight), PixelText> texts = _oldTexts ?? [];
        (_texts, _oldTexts) = (texts, _texts ?? []);
        texts.Clear();
        if (options.Font != Options.Font)
            _oldTexts.Clear();
        if (!ReferenceEquals(options.Theme, Options.Theme))
            _marks?.Clear();
        if (!Equals(options.Culture, Options.Culture))
            _numbers.Clear();
        Options = options;
    }

    internal LayoutSettings Options { get; private set; }
    internal string? Caption => _caption;
    internal PixelSceneBuilder Scene { get; }
    internal IReadOnlyList<GeometryLabel> Labels => _labels;
    internal Vector2 Size { get; set; }
    internal LabelFont Font => Options.Font;
    internal float Line => Options.Font.LineHeight;
    internal float Margin => Options.Margin;
    internal float TitleWidth => _title?.Size.X ?? 0;
    /// <summary>A length in multiples of the font size, so charts grow with their text.</summary>
    internal float Em(float count) => count * Options.Font.Size;

    /// <summary>The width a host's chart has for its title, which then takes two lines at most and is shortened after them; unset, a title is as wide as it is.</summary>
    internal float TitleRoom { get; set; } = float.PositiveInfinity;

    /// <summary>Sets the title (the diagram's own, else the front matter's) and returns where the chart may start.</summary>
    internal float Begin(string? title, LabelFont? font = null, bool bold = true, float? center = null, float? middle = null, int? color = null, float? lineHeight = null, float? padding = null, float? emptyHeight = null, bool showTitle = true, float wrapWidth = float.PositiveInfinity, IReadOnlyList<PixelTextLine>? runs = null) {
        title = !showTitle ? null : string.IsNullOrEmpty(title) ? _caption : title;
        Scene.Heading = string.IsNullOrEmpty(title) ? null : title;
        _title = null;
        if (string.IsNullOrEmpty(title))
            return emptyHeight ?? Margin;
        _titleFont = font ?? Font;
        _titleLineHeight = lineHeight ?? _titleFont.LineHeight;
        _titlePadding = padding ?? Margin;
        _titleBold = bold;
        (_titleCenter, _titleMiddle, _titleColor) = (center, middle, color);
        _title = runs is not null ? new PixelText(runs, _titleFont, wrapWidth, bold, _titleLineHeight)
            : float.IsFinite(TitleRoom) ? Fit(title, _titleFont, TitleRoom, 2, bold)
            : float.IsFinite(wrapWidth) ? WrapBounded(title, _titleFont, wrapWidth, bold, _titleLineHeight)
            : font is null && lineHeight is null ? Wrap(title, wrapWidth, bold)
            : Wrap(title, _titleFont, wrapWidth, bold, _titleLineHeight);
        return (_titlePadding * 2) + _title.Size.Y;
    }

    /// <summary>The size of the title set by <see cref="Begin"/>, zero without one.</summary>
    internal Vector2 TitleSize => _title?.Size ?? default;

    /// <inheritdoc cref="PixelText.TitleLift"/>
    internal float TitleLift(float topMargin) => _title?.TitleLift(topMargin) ?? 0;

    /// <summary>
    /// Moves the title set by <see cref="Begin"/> so its last line's middle is at <paramref name="lastMiddle"/>, a title of several
    /// lines growing upward from there; returns how far its first line's top is above the drawing's top (0 when it is not).
    /// </summary>
    internal float SetTitleBottom(float lastMiddle) {
        if (_title is null)
            return 0;
        float first = lastMiddle - ((_title.Lines.Count - 1) * _titleLineHeight);
        _titleMiddle = first;
        return MathF.Max(0, (_titleLineHeight / 2) - first);
    }

    /// <summary>Shifts a title placed by <see cref="SetTitleBottom"/> down by <paramref name="by"/>.</summary>
    internal void LowerTitle(float by) => _titleMiddle += by;

    /// <summary>Puts the title set by <see cref="Begin"/> at <paramref name="left"/>, its block centred on <paramref name="middle"/>.</summary>
    internal void PlaceTitle(float left, float middle) {
        if (_title is not null)
            (_titleCenter, _titleMiddle) = (left + (_title.Size.X / 2), middle - ((_title.Size.Y - _titleLineHeight) / 2));
    }

    /// <summary>
    /// Begins a drawing whose type Mermaid draws no title for: none is drawn, and <paramref name="title"/> (or the caption)
    /// stays the scene's heading.
    /// </summary>
    internal float BeginUntitled(string? title, float? emptyHeight) {
        float top = Begin(null, emptyHeight: emptyHeight, showTitle: false);
        string? heading = string.IsNullOrEmpty(title) ? _caption : title;
        Scene.Heading = string.IsNullOrEmpty(heading) ? null : heading;
        return top;
    }

    /// <summary>
    /// Ends the drawing, whose content is <paramref name="width"/> × <paramref name="height"/> including its margins. A title wider
    /// than that widens it, with <paramref name="titleMargin"/> (the drawing's margin unless given) on each side.
    /// </summary>
    internal bool Finish(float width, float height, float? titleCenter = null, float? titleMargin = null) {
        if (_title is not null) {
            width = MathF.Max(width, _title.Size.X + ((titleMargin ?? Margin) * 2));
            if (_title.IsStyled) {
                _title.AppendStyledLabels(_labels, new(titleCenter ?? _titleCenter ?? (width / 2),
                    _titleMiddle is { } middle ? middle + ((_title.Size.Y - _titleLineHeight) / 2) : _titlePadding + (_title.Size.Y / 2)),
                    (_titleColor ?? Options.Theme?.Heading ?? Options.Theme?.Title ?? PixelScene.Foreground).Rgb, _titleBold ? LabelDecoration.Bold : LabelDecoration.None, images: Scene);
                EmitLabels();
                Size = new(width, height);
                return true;
            }
            float y = _titleMiddle ?? (_titlePadding + (_titleLineHeight / 2));
            foreach ((string text, float lineWidth) in _title.Lines) {
                float center = titleCenter is { } requested ? Math.Clamp(requested, lineWidth / 2, width - (lineWidth / 2)) : _titleCenter ?? (width / 2);
                Put(text, _titleFont, center - (lineWidth / 2), y, lineWidth, (_titleColor ?? Options.Theme?.Heading ?? Options.Theme?.Title ?? PixelScene.Foreground).Rgb, _titleBold ? LabelDecoration.Bold : LabelDecoration.None);
                y += _titleLineHeight;
            }
        }
        EmitLabels();
        Size = new(width, height);
        return true;
    }

    /// <summary>A valid diagram with no data retains its caption and an empty canvas.</summary>
    internal bool Empty(string? title = null, IReadOnlyList<PixelTextLine>? runs = null) {
        float top = Begin(title, runs: runs);
        return Finish(MathF.Max(1, Margin * 2), MathF.Max(1, top + Margin));
    }

    /// <summary>Room for this many more labels without growing.</summary>
    internal void ReserveLabels(int additional) => _labels.EnsureCapacity(_labels.Count + additional);

    internal void EmitLabels() {
        while (_emittedLabels < _labels.Count)
            Scene.Label(_labels[_emittedLabels++]);
    }

    /// <summary>Gives the image a size that was asked for.</summary>
    internal void Resize(float width, float height) => Size = new(width, height);

    internal float Width(string text, bool bold = false) => Width(text, Font, bold);

    internal PixelText Wrap(string text, float width, bool bold = false) => Wrap(text, Font, width, bold, Line);

    /// <summary>Wraps constrained chart text, splitting oversized words at grapheme boundaries.</summary>
    internal PixelText WrapBounded(string text, LabelFont font, float width, bool bold = false, float? lineHeight = null) =>
        _runs?.TryGetValue(text, out List<PixelTextLine>? runs) == true ? new(runs, font, width, bold, lineHeight, breakLongWords: true)
            : float.IsFinite(width) && font.Measure(text, bold) > width
            ? new(text.AsMemory(), font, width, bold, lineHeight, breakLongWords: true)
            : Wrap(text, font, width, bold, lineHeight);

    private Dictionary<(string Text, float Width, int Lines, float Size, bool Bold, int Tail), PixelText>? _shortened;

    /// <summary>A text in a width and so many lines: wrapped, a long word broken, and what is over cut off with an ellipsis, but for the last <paramref name="tail"/> characters.</summary>
    internal PixelText Fit(string label, LabelFont font, float width, int lines, bool bold = false, int tail = 0) {
        PixelText text = Wrap(label, font, width, bold, font.LineHeight);
        if (text.Size.X <= width && text.Lines.Count <= lines)
            return text;
        (string label, float width, int lines, float Size, bool bold, int tail) key = (label, width, lines, font.Size, bold, tail);
        _shortened ??= [];
        if (_shortened.TryGetValue(key, out PixelText? known))
            return known;
        if (_shortened.Count >= 1000)
            _shortened.Clear();
        text = WrapBounded(label, font, width, bold);
        for (int low = 0, high = label.Length - tail; text.Lines.Count > lines;) {
            // The longest beginning that fits with its ellipsis.
            int middle = (low + high + 1) / 2;
            int end = middle > 0 && char.IsHighSurrogate(label[middle - 1]) ? middle - 1 : middle;
            PixelText cut = WrapBounded(string.Concat(label.AsSpan(0, end).TrimEnd(), "\u2026", label.AsSpan(label.Length - tail)), font, width, bold);
            if (low == high) {
                // An ending that has no room itself is cut off like the rest.
                text = tail > 0 && (cut.Lines.Count > lines || low == 0) ? Fit(label, font, width, lines, bold) : cut;
                break;
            }
            if (cut.Lines.Count <= lines)
                low = middle;
            else
                high = middle - 1;
        }
        _shortened.Add(key, text);
        return text;
    }

    internal PixelText Wrap(string text, LabelFont font, float width, bool bold = false, float? lineHeight = null) {
        float line = lineHeight ?? font.LineHeight;
        if (_runs?.TryGetValue(text, out List<PixelTextLine>? runs) == true)
            return new(runs, font, width, bold, line);
        if (_texts is null || _oldTexts is null)
            return new(text.AsMemory(), font, width, bold, line);
        (string text, float width, bool bold, LabelFont font, float line) key = (text, width, bold, font, line);
        if (!_texts.TryGetValue(key, out PixelText? block)) {
            if (!_oldTexts.TryGetValue(key, out block))
                block = new(text.AsMemory(), font, width, bold, line);
            _texts.Add(key, block);
        }
        return block;
    }

    /// <summary>One line; <paramref name="y"/> is its middle.</summary>
    internal void Text(string text, float x, float y, GeometryAnchor anchor = GeometryAnchor.Start, int color = PixelScene.Foreground, bool bold = false, byte? alpha = null) {
        if (PutStyled(text, Font, x, y, color, bold ? LabelDecoration.Bold : LabelDecoration.None, anchor, 0, alpha))
            return;
        float width = Width(text, bold);
        Put(text, anchor == GeometryAnchor.Middle ? x - (width / 2) : anchor == GeometryAnchor.End ? x - width : x, y, width, color, bold ? LabelDecoration.Bold : LabelDecoration.None, alpha: alpha);
    }

    /// <summary>A block whose top is <paramref name="top"/>; every line is anchored at <paramref name="x"/>. A block that is <paramref name="turned"/> after draws no images.</summary>
    internal void Block(PixelText text, float x, float top, GeometryAnchor anchor = GeometryAnchor.Start, int color = PixelScene.Foreground, LabelDecoration decoration = LabelDecoration.None, float? lineHeight = null, byte? alpha = null, bool leftAligned = false, bool turned = false) {
        if (text.IsStyled) {
            float center = anchor == GeometryAnchor.Middle ? x : anchor == GeometryAnchor.End ? x - (text.Size.X / 2) : x + (text.Size.X / 2);
            text.AppendStyledLabels(_labels, new(center, top + (text.Size.Y / 2)), color, decoration, alpha, leftAligned, turned ? null : Scene);
            return;
        }
        float line = lineHeight ?? Line;
        float y = top + (line / 2);
        foreach ((string value, float width) in text.Lines) {
            if (Font == text.Font && Font.Face is null) {
                Put(value, anchor == GeometryAnchor.Middle ? x - (width / 2) : anchor == GeometryAnchor.End ? x - width : x, y, width, color, decoration, line, alpha);
            }
            else if (value.Length > 0) {
                LabelFont font = text.Font;
                _labels.Add(new GeometryLabel {
                    X = anchor == GeometryAnchor.Middle ? x - (width / 2) : anchor == GeometryAnchor.End ? x - width : x,
                    Y = y,
                    Anchor = GeometryAnchor.Start,
                    Width = width,
                    FontSize = font.Size,
                    LineHeight = line,
                    FontFamily = font.Family,
                    FontFace = font.Face,
                    Weight = font.Weight,
                    LetterSpacing = font.LetterSpacing,
                    Value = value,
                    Color = new(color, alpha ?? 255),
                    Decoration = decoration,
                });
            }
            y += line;
        }
    }

    /// <summary>The labels put so far: where the next block starts.</summary>
    internal int LabelCount => _labels.Count;

    /// <summary>One line in a font of its own, from its left end; <paramref name="y"/> is its middle.</summary>
    internal void Put(string text, LabelFont font, float x, float y, float width, int color, LabelDecoration decoration = LabelDecoration.None, GeometryAnchor anchor = GeometryAnchor.Start, float rotation = 0, byte? alpha = null, float? lineHeight = null, float letterSpacing = 0) {
        if (text.Length > 0 && !PutStyled(text, font, x, y, color, decoration, anchor, rotation, alpha))
            _labels.Add(new GeometryLabel { X = x, Y = y, Anchor = anchor, Width = width, FontSize = font.Size, LineHeight = lineHeight ?? font.LineHeight, FontFamily = font.Family, FontFace = font.Face, Weight = font.Weight, Value = text, Color = new(color, alpha ?? 255), Decoration = decoration, Rotation = rotation, LetterSpacing = letterSpacing + font.LetterSpacing });
    }

    private void Put(string text, float x, float y, float width, int color, LabelDecoration decoration, float? lineHeight = null, byte? alpha = null) {
        if (text.Length > 0) {
            _labels.Add(new GeometryLabel {
                X = x,
                Y = y,
                Anchor = GeometryAnchor.Start,
                Width = width,
                FontSize = Font.Size,
                LineHeight = lineHeight ?? Line,
                FontFamily = Font.Family,
                FontFace = Font.Face,
                Weight = Font.Weight,
                LetterSpacing = Font.LetterSpacing,
                Value = text,
                Color = new(color, alpha ?? 255),
                Decoration = decoration,
            });
        }
    }

    internal void Fill(float left, float top, float width, float height, int rgb, byte alpha = 255, float radius = 0) =>
        Scene.FillRectangle(new(left, top), new(left + width, top + height), radius, new RgbaColor(rgb, alpha));

    internal void Outline(float left, float top, float width, float height, int rgb = PixelScene.Foreground, float line = 1, float radius = 0, StrokePattern? pattern = null) =>
        Scene.StrokeRectangle(new(left, top), new(left + width, top + height), radius, rgb, line, pattern);

    internal void Rule(float x1, float y1, float x2, float y2) => Scene.StrokeLine(new(x1, y1), new(x2, y2), Quiet, 0.8f);

    internal void Axis(float x1, float y1, float x2, float y2) => Scene.StrokeLine(new(x1, y1), new(x2, y2), PixelScene.Foreground, 1);

    /// <summary>A colored square and a label to its right; returns the height used.</summary>
    internal float Legend(string text, float x, float top, in MarkStyle style, float wrap, int sourcePart = -1) => LegendEntry(Wrap(text, wrap), x, top, style, sourcePart);

    /// <inheritdoc cref="Legend(string, float, float, in MarkStyle, float, int)"/>
    internal float LegendEntry(PixelText block, float x, float top, in MarkStyle style, int sourcePart) {
        Legend(block, x, top, style);
        if (sourcePart >= 0)
            Scene.Area(sourcePart, new(x, top), new(x + (block.Font.Size * 1.3f) + block.Size.X, top + MathF.Max(block.Font.LineHeight, block.Size.Y)));
        return block.Size.Y;
    }

    /// <summary>Paints the measured legend text without wrapping it a second time.</summary>
    internal void Legend(PixelText block, float x, float top, in MarkStyle style, int ink = PixelScene.Foreground) {
        LabelFont font = block.Font;
        float side = font.Size * 0.8f;
        Vector2 corner = new(x, top + ((font.LineHeight - side) / 2));
        Mark(corner, corner + new Vector2(side), style);
        Block(block, x + side + (font.Size * 0.5f), top, color: ink, lineHeight: font.LineHeight);
    }

    internal int Color(int index) => Of(Options.Theme?.Scale, index);
    /// <summary>A radar curve's color: <see cref="DiagramTheme.RadarScale"/> where the theme has one, else <see cref="Color"/>.</summary>
    internal int RadarColor(int index) => Of(Options.Theme?.RadarScale ?? Options.Theme?.Scale, index);
    internal int SeriesColor(int index) => Of(Options.Theme?.Series, index);
    /// <summary>An xychart plot's color: Mermaid 13's plotColorArray while the theme keeps its built-in series, else the series'.</summary>
    internal int PlotColor(int index) =>
        Options.Theme is { XyChartPlotColors: { } plot } theme && ReferenceEquals(theme.Series, DiagramTheme.SharedDefault.Series) ? Of(plot, index) : SeriesColor(index);
    internal int PieColor(int index) => Of(Options.Theme?.Pie, index);
    /// <summary>
    /// A git branch's colour: the theme's git palette round by the branch index, or, where the theme family keeps slot 0 for
    /// the first branch (<paramref name="bordered"/>), round the rest of it (diagram-gitgraph render/paint.ts slot). Without a
    /// theme, the default theme's palette.
    /// </summary>
    internal int GitColor(int index, bool bordered) {
        IReadOnlyList<RgbaColor> colors = (Options.Theme ?? DiagramTheme.Mermaid12).Git;
        if (bordered && colors.Count > 1 && index > 0)
            return colors[1 + ((index - 1) % (colors.Count - 1))].Rgb;
        return colors[index % colors.Count].Rgb;
    }

    private static int Of(IReadOnlyList<RgbaColor>? colors, int index) => colors is null ? Palette.ChartColors[index % Palette.ChartColors.Length] : colors[index % colors.Count].Rgb;

    /// <summary>Black or white, whichever reads on a color.</summary>
    internal static int Contrast(int rgb) => (((rgb >> 16) & 255) * 299) + (((rgb >> 8) & 255) * 587) + ((rgb & 255) * 114) > 140_000 ? 0x000000 : 0xffffff;

    // The crossover where black and white have equal WCAG contrast ratios.
    internal static int ReadableContrast(int rgb) => Luminance(rgb) > Math.Sqrt(0.0525) - 0.05 ? 0x000000 : 0xffffff;

    /// <summary>
    /// What an author's fill puts behind a text, as Mermaid 13's <c>theme.ink</c> measures it (core/src/theme/theme.ts): a
    /// translucent fill over the page, and nothing to measure for one less than half opaque, which keeps the theme's text.
    /// </summary>
    internal static bool Ground(TextColor fill, int page, out int ground) {
        ground = fill.IsDefault ? -1 : fill.Over(page);
        return fill is { IsDefault: false, Alpha: >= 128 };
    }

    /// <summary>The WCAG contrast ratio of two colors, 1 to 21.</summary>
    internal static double ContrastRatio(int first, int second) {
        double a = Luminance(first) + 0.05, b = Luminance(second) + 0.05;
        return Math.Max(a, b) / Math.Min(a, b);
    }

    /// <summary>Mermaid's <c>contrast(ground, ink, contrast(ground, black, white))</c>: the ink where it reaches <paramref name="least"/> to 1 on the ground, else black or white.</summary>
    internal static int ReadableOn(int ink, int ground, double least = 4.5) => ContrastRatio(ink, ground) >= least ? ink : ReadableContrast(ground);

    internal static double Luminance(int rgb) {
        return (0.2126 * Linear((rgb >> 16) & 255)) +
            (0.7152 * Linear((rgb >> 8) & 255)) + (0.0722 * Linear(rgb & 255));

        static double Linear(int channel) {
            double value = channel / 255.0;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
    }

    /// <summary>
    /// A plain number as a chart labels it, in the host's culture or else invariant: six significant digits, and from a million up all of them in
    /// groups. One beside numbers up to <paramref name="largest"/> is written as they are.
    /// </summary>
    internal static string Number(double value, CultureInfo? culture, double largest = 0) {
        string format = NumberFormat(Math.Max(Math.Abs(value), largest));
        return Shown(value, format).ToString(format, DisplayCulture.OrInvariant(culture));
    }

    /// <summary>The format of numbers up to a size. Six digits would round a million and make it 1E+06; past 15 digits a double is not exact.</summary>
    internal static string NumberFormat(double largest) => largest >= 1e15 ? "0.##############E+0;;0" : largest >= 999_999.5 ? "#,0.######" : "G6";

    /// <summary>The value to write: a plain zero for one that would become "-0".</summary>
    internal static double Shown(double value, string format) => value == 0 || (Math.Abs(value) < 5e-7 && format[0] == '#') ? 0 : value;

    private readonly Dictionary<double, string> _numbers = [];
    private string? _numberFormat;

    /// <summary><see cref="Number"/> in the drawing's culture, kept for the next drawing.</summary>
    internal string NumberText(double value, double largest) {
        string format = NumberFormat(largest);
        if (_numbers.Count >= 4096 || _numberFormat != format)
            _numbers.Clear();
        _numberFormat = format;
        if (!_numbers.TryGetValue(value, out string? text))
            _numbers.Add(value, text = Number(value, Options.Culture, largest));
        return text;
    }

    private HashSet<string>? _captions;

    /// <summary>A short text as a string, the same one as before when a drawing wrote it already.</summary>
    internal string Written(ReadOnlySpan<char> text) {
        HashSet<string>.AlternateLookup<ReadOnlySpan<char>> known = (_captions ??= new(StringComparer.Ordinal)).GetAlternateLookup<ReadOnlySpan<char>>();
        if (known.TryGetValue(text, out string? kept))
            return kept;
        if (_captions.Count >= 4096)
            _captions.Clear();
        kept = text.ToString();
        _captions.Add(kept);
        return kept;
    }

    private (int Names, int Values, string Text) _more = (-1, -1, string.Empty);

    /// <summary>What stands for the names, and for the values beside other names, there is no room for.</summary>
    internal string More(int names, int values = 0) {
        if (_more.Names != names || _more.Values != values) {
            string text = values == 0 ? string.Create(CultureInfo.InvariantCulture, $"{names} more")
                : string.Create(CultureInfo.InvariantCulture, $"{(names == 0 ? string.Empty : $"{names} more, ")}{values} more value{(values == 1 ? string.Empty : "s")}");
            _more = (names, values, text);
        }
        return _more.Text;
    }

    /// <summary>Round steps (1, 2 or 5 times a power of ten) inside a range: at most about <paramref name="count"/> of them.</summary>
    internal static List<double> Ticks(double minimum, double maximum, int count) {
        var ticks = new List<double>();
        Ticks(minimum, maximum, count, ticks);
        return ticks;
    }

    internal static void Ticks(double minimum, double maximum, int count, List<double> ticks) {
        ticks.Clear();
        double range = maximum - minimum;
        if (!(range > 0) || !double.IsFinite(range)) {
            ticks.Add(minimum);
            ticks.Add(maximum);
            return;
        }
        double power = Math.Pow(10, Math.Floor(Math.Log10(range / count)));
        double ratio = range / count / power;
        double step = power * (ratio <= 1 + 1e-9 ? 1 : ratio <= 2 + 1e-9 ? 2 : ratio <= 5 + 1e-9 ? 5 : 10);
        double first = Math.Ceiling((minimum / step) - 1e-9);
        for (int i = 0; i <= count * 2; i++) {
            double tick = (first + i) * step;
            if (!double.IsFinite(tick) || tick > maximum + (step * 1e-9))
                break;
            ticks.Add(tick == 0 ? 0 : tick);
        }
        // A range far from zero can be narrower than the step's precision.
        if (step > 0 && double.IsFinite(step) && ticks.Count > 0)
            return;
        ticks.Clear();
        ticks.Add(minimum);
        ticks.Add(maximum);
    }
}
