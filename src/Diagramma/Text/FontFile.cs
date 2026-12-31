using System.Buffers;
using System.Globalization;
using System.Numerics;
using System.Text;
using Diagramma.Rendering;
using Diagramma.Rendering.Painting;
using Diagramma.Text.Fonts;

namespace Diagramma;

/// <summary>
/// A font from a file, for the labels of a diagram: a TrueType or OpenType font (<c>.ttf</c>, <c>.otf</c>) or one of a collection
/// (<c>.ttc</c>). Give it as the <c>FontResolver</c> of the options, or as the <see cref="LabelFont.Face"/> of a font.
/// </summary>
/// <remarks>
/// <para>
/// As a resolver it is the font of every label, whatever font the diagram names, but for text in a monospace font, which keeps the built-in one
/// unless this one is monospace too.
/// </para>
/// <para>
/// A character that the font lacks comes from <see cref="Fallback"/>, then from the built-in font. Characters are drawn one after another:
/// scripts whose letters join or change place, such as Arabic and Hindi, need an SVG, and so do emoji in colors. A variable font is
/// drawn in its default style.
/// </para>
/// <para>
/// An SVG has the name of the font, not the font: who looks at it needs it installed, or loaded by the web page. A font is read
/// once and never changes, so keep one and share it between threads.
/// </para>
/// </remarks>
/// <example><code>
/// var font = new FontFile("Inter-Regular.ttf") {
///     Bold = new FontFile("Inter-Bold.ttf"),
///     Fallback = new FontFile("NotoSansSC-Regular.otf"),
/// };
/// byte[] png = MermaidDiagram.ToPng("flowchart LR\nA[Hello] --> B[你好]", layout: new PixelLayoutOptions { FontResolver = font });
/// </code></example>
public sealed class FontFile : ILabelFontFace, ILabelFontResolver {
    private readonly OpenTypeFont _font;

    /// <summary>Reads a font from a file.</summary>
    /// <param name="path">The file.</param>
    /// <param name="index">Which font of a collection, from 0.</param>
    /// <exception cref="InvalidDataException">The file is not a font that can be drawn; the message says why.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The collection has no font with this <paramref name="index"/>.</exception>
    public FontFile(string path, int index = 0) : this(File.ReadAllBytes(path), index) {
    }

    /// <summary>Reads a font that is in memory, such as a resource of your program.</summary>
    /// <param name="data">The bytes of the file. They are not copied: leave them as they are.</param>
    /// <param name="index">Which font of a collection, from 0.</param>
    /// <exception cref="InvalidDataException">The bytes are not a font that can be drawn; the message says why.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The collection has no font with this <paramref name="index"/>.</exception>
    public FontFile(ReadOnlyMemory<byte> data, int index = 0) {
        _font = new OpenTypeFont(data, index);
        string stack = _font.IsFixedPitch ? LabelFont.MonospaceStack : LabelFont.SansStack;
        Family = _font.Name.Length == 0 ? stack : $"\"{_font.Name}\", {stack}";
    }

    /// <summary>
    /// Finds a font that is installed on this computer, with its bold and italic fonts. It gives the first of the families that is there, or null when none
    /// is; a <c>FontResolver</c> that is null leaves the built-in font.
    /// </summary>
    /// <param name="families">Names of font families, such as <c>Segoe UI</c>, in any case. Name one for each system that your program runs on.</param>
    /// <remarks>
    /// It looks through the font folders of Windows, macOS or Linux at each call, so keep the font. A picture has other sizes with another font, and
    /// servers and containers often have none: give a file where it must be the same everywhere.
    /// </remarks>
    /// <example><code>
    /// var layout = new PixelLayoutOptions { FontResolver = FontFile.FromSystem("Segoe UI", "Helvetica Neue", "DejaVu Sans") };
    /// byte[] png = MermaidDiagram.ToPng("flowchart LR\nCart --&gt; Pay", layout: layout);
    /// </code></example>
    public static FontFile? FromSystem(params string[] families) {
        ArgumentNullException.ThrowIfNull(families);
        string[] folders = SystemFonts.Folders();
        foreach (string family in families)
            if (SystemFonts.Find(family, folders) is { } font)
                return font;
        return null;
    }

    /// <summary>The font for bold text. Without it, bold text is this font drawn thicker.</summary>
    public FontFile? Bold { get; init; }
    /// <summary>The font for italic text. Without it, italic text is this font slanted.</summary>
    public FontFile? Italic { get; init; }
    /// <summary>The font for text that is bold and italic. Without it, <see cref="Bold"/> is slanted, or <see cref="Italic"/> drawn thicker.</summary>
    public FontFile? BoldItalic { get; init; }
    /// <summary>The font for the characters that this one lacks. It may have a fallback of its own.</summary>
    public FontFile? Fallback { get; init; }

    /// <summary>The name of the font as the file has it, then the names of the built-in ones, in the form of CSS.</summary>
    public string Family { get; }

    /// <inheritdoc />
    ILabelFontFace? ILabelFontResolver.Resolve(string family, LabelFontKind fallbackKind) =>
        fallbackKind != LabelFontKind.Monospace || _font.IsFixedPitch ? this : null;

    /// <inheritdoc />
    public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) {
        float width = 0;
        while (!text.IsEmpty) {
            int length = TerminalCells.NextClusterLength(text);
            ReadOnlySpan<char> cluster = text[..length];
            width += Advance(cluster, size, Find(cluster, decoration));
            text = text[length..];
        }
        return width;
    }

    /// <inheritdoc />
    public bool HasGlyph(ReadOnlySpan<char> text) {
        if (text.IsEmpty)
            return false;
        if (Find(text, LabelDecoration.None).Font is not { } font)
            return OutlineFont.Sans.FindCluster(text) >= 0;
        foreach (Rune rune in text.EnumerateRunes())
            if (!IsInvisible(rune) && !font.HasInk(font.Glyph(rune.Value)))
                return false;
        return true;
    }

    /// <inheritdoc />
    public LabelInkBounds GetInkBounds(in GeometryLabel label) {
        (Vector2 min, Vector2 max) = label.BoxBounds(MathF.Max(1, _font.Ascent + _font.Descent) * label.FontSize);
        return new(min, max);
    }

    /// <inheritdoc />
    public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) {
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        ArgumentOutOfRangeException.ThrowIfNegative(height);
        int length = checked(width * height * 4);
        ArgumentOutOfRangeException.ThrowIfLessThan(coverage.Length, length / 4, nameof(coverage));
        if (length == 0 || string.IsNullOrEmpty(label.Value))
            return;
        byte[] pixels = ArrayPool<byte>.Shared.Rent(length);
        float[] row = ArrayPool<float>.Shared.Rent(width + 2);
        try {
            pixels.AsSpan(0, length).Clear();
            var painter = new PixelPainter(pixels.AsSpan(0, length), width, height, row);
            painter.SetInk(0);
            DrawLine(ref painter, label.Value, label, label.Rotation == 0 ? null : new PointRotation(label.Rotation, new(label.X, label.Y)));
            for (int i = 0, alpha = 3; alpha < length; i++, alpha += 4)
                coverage[i] = pixels[alpha];
        }
        finally {
            ArrayPool<byte>.Shared.Return(pixels);
            ArrayPool<float>.Shared.Return(row);
        }
    }

    /// <summary>Draws a label's line in the painter's ink, as wide as the label says.</summary>
    internal void DrawLine(ref PixelPainter painter, ReadOnlySpan<char> text, in GeometryLabel label, PointRotation? rotation) {
        (float size, LabelDecoration decoration, float spacing) = (label.FontSize, label.Decoration, label.LetterSpacing);
        float natural = Measure(text, size, decoration);
        if (natural <= 0)
            return;
        float stretch = MathF.Max(0, spacing == 0 ? label.Width : label.Width - (LabelFont.Characters(text) * spacing)) / natural;
        // The middle of the line is that of the font's own height. A whole pixel keeps the letters' feet sharp.
        float x = label.Left, baseline = MathF.Round(label.Y + (size * (_font.Ascent - _font.Descent) / 2));
        var pen = new GlyphPen();
        try {
            while (!text.IsEmpty) {
                int length = TerminalCells.NextClusterLength(text);
                ReadOnlySpan<char> cluster = text[..length];
                Choice choice = Find(cluster, decoration);
                float advance = Advance(cluster, size, choice) * stretch;
                if (choice.Font is null)
                    OutlineFont.Sans.DrawCluster(ref painter, cluster, x, baseline, size, stretch, advance, decoration, rotation);
                else
                    Draw(ref painter, ref pen, cluster, choice, new(x, baseline), size, stretch, rotation);
                x += spacing == 0 ? advance : advance + (LabelFont.Characters(cluster) * spacing);
                text = text[length..];
            }
        }
        finally {
            pen.Dispose();
        }
        OutlineFont.Lines(ref painter, label.Left, label.Width, baseline, size, decoration, rotation);
    }

    private static void Draw(ref PixelPainter painter, ref GlyphPen pen, ReadOnlySpan<char> cluster, in Choice choice, Vector2 at, float size, float stretch, PointRotation? rotation) {
        OpenTypeFont font = choice.Font!;
        float scale = size / font.UnitsPerEm;
        char composed = choice.Composed;
        foreach (Rune rune in (composed != '\0' ? new ReadOnlySpan<char>(in composed) : cluster).EnumerateRunes()) {
            if (IsInvisible(rune))
                continue;
            int glyph = font.Glyph(rune.Value);
            pen.Begin(new(new(scale * stretch, 0), new(choice.IsSlanted ? 0.2f * scale * stretch : 0, -scale), at), size);
            font.Draw(glyph, ref pen);
            Span<Vector4> edges = pen.Edges;
            if (rotation is { } turn)
                foreach (ref Vector4 edge in edges) {
                    Vector2 start = turn.Turn(new(edge.X, edge.Y)), end = turn.Turn(new(edge.Z, edge.W));
                    edge = new(start.X, start.Y, end.X, end.Y);
                }
            painter.FillEdges(edges);
            if (choice.IsThickened) {
                var shift = new Vector2(size / 22, 0);
                if (rotation is { } turned)
                    shift = turned.TurnOffset(shift);
                foreach (ref Vector4 edge in edges)
                    edge += new Vector4(shift, shift.X, shift.Y);
                painter.FillEdges(edges);
            }
            at.X += font.Advance(glyph) * size * stretch;
        }
    }

    private static float Advance(ReadOnlySpan<char> cluster, float size, in Choice choice) {
        if (choice.Font is not { } font)
            return new LabelFont { Size = size }.Measure(cluster);
        float width = 0;
        char composed = choice.Composed;
        foreach (Rune rune in (composed != '\0' ? new ReadOnlySpan<char>(in composed) : cluster).EnumerateRunes())
            if (!IsInvisible(rune))
                width += font.Advance(font.Glyph(rune.Value));
        return width * size;
    }

    /// <summary>
    /// The font that draws a character, null for the built-in one, and what is made up of a style that the font is not in. Composed is the one
    /// character that a letter and its marks are, where the font has that; else 0.
    /// </summary>
    private readonly record struct Choice(OpenTypeFont? Font, bool IsThickened, bool IsSlanted, char Composed);

    private Choice Find(ReadOnlySpan<char> cluster, LabelDecoration decoration) {
        bool bold = (decoration & LabelDecoration.Bold) != 0, italic = (decoration & LabelDecoration.Italic) != 0;
        char composed = cluster.Length > 1 ? OutlineFont.Compose(cluster) : '\0';
        for (FontFile? file = this; file is not null; file = file.Fallback) {
            Choice styled = (bold, italic) switch {
                (true, true) when file.BoldItalic is { } face => new(face._font, false, false, composed),
                (true, _) when file.Bold is { } face => new(face._font, false, italic, composed),
                (_, true) when file.Italic is { } face => new(face._font, bold, false, composed),
                _ => new(file._font, bold, italic, composed),
            };
            if (Has(ref styled, cluster))
                return styled;
            // A style may have fewer characters than the font it goes with.
            if (styled.Font != file._font) {
                styled = new(file._font, bold, italic, composed);
                if (Has(ref styled, cluster))
                    return styled;
            }
        }
        return default;
    }

    private static bool Has(ref Choice choice, ReadOnlySpan<char> cluster) {
        OpenTypeFont font = choice.Font!;
        if (choice.Composed != '\0') {
            if (font.Glyph(choice.Composed) != 0)
                return true;
            choice = choice with { Composed = '\0' };
        }
        foreach (Rune rune in cluster.EnumerateRunes())
            if (!IsInvisible(rune) && font.Glyph(rune.Value) == 0)
                return false;
        return true;
    }

    /// <summary>What says how other characters are shown and draws nothing: controls, joiners, and the choice between a sign and an emoji.</summary>
    private static bool IsInvisible(Rune rune) => rune.Value >= ' ' && rune.Value < 127 ? false
        : rune.Value is (>= 0xFE00 and <= 0xFE0F) or (>= 0xE0100 and <= 0xE01EF) or 0x2028 or 0x2029
            || Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.Format;
}
