using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace Diagramma.Rendering.Painting;

/// <summary>
/// The embedded outline fonts baked labels are drawn with: a proportional sans with Arial's advances and a monospace,
/// both Liberation 2.1.5 outlines (SIL OFL 1.1, see <c>ThirdPartyNotices.txt</c>) for Latin, Greek, Cyrillic and common
/// symbols. <c>tools/GenerateOutlineFont.cs</c> writes the data and describes its format. A grapheme cluster the font
/// lacks draws as a hollow box; invisible characters draw nothing and Box Drawing characters are drawn as lines
/// (<see cref="BoxGlyph"/>). Drawing allocates nothing; the data is loaded once, on first use.
/// </summary>
internal readonly struct OutlineFont {
    private const float UnitsPerEm = 2048;
    /// <summary>Edges one glyph may flatten to; the tests check every glyph fits.</summary>
    internal const int MaxEdges = 1024;
    private const int EntrySize = 8;

    private readonly byte[] _data;
    private readonly int _table;
    private readonly int _count;

    internal static OutlineFont Sans { get; }
    internal static OutlineFont Monospace { get; }

    // Letter << 16 | mark, sorted, and what each composes to. The BCL's normalization allocates on every call.
    private static readonly uint[] s_pairs;
    private static readonly char[] s_composed;

    static OutlineFont() {
        using Stream stream = typeof(OutlineFont).Assembly.GetManifestResourceStream("Diagramma.OutlineFont.bin")
            ?? throw new InvalidOperationException("The outline font resource is missing.");
        byte[] data = new byte[stream.Length];
        stream.ReadExactly(data);
        Sans = new(data, 0);
        Monospace = new(data, Sans.Outlines + (int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(2)));
        List<(uint Pair, char Composed)> pairs = [];
        for (int i = 0; i < Sans.Count; i++) {
            char code = Sans.Code(i);
            if (code.ToString().Normalize(NormalizationForm.FormD) is [char letter, (>= '̀' and <= 'ͯ') and char mark])
                pairs.Add((((uint)letter << 16) | mark, code));
        }
        pairs.Sort();
        s_pairs = new uint[pairs.Count];
        s_composed = new char[pairs.Count];
        for (int i = 0; i < pairs.Count; i++)
            (s_pairs[i], s_composed[i]) = pairs[i];
    }

    private OutlineFont(byte[] data, int start) {
        _data = data;
        _table = start + 6;
        _count = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(start));
    }

    private int Outlines => _table + (_count * EntrySize);
    internal int Count => _count;
    internal char Code(int index) => (char)BinaryPrimitives.ReadUInt16LittleEndian(_data.AsSpan(_table + (index * EntrySize)));
    /// <summary>The advance in 1/1000 em.</summary>
    internal int Advance(int index) => BinaryPrimitives.ReadUInt16LittleEndian(_data.AsSpan(_table + (index * EntrySize) + 2));

    /// <summary>The glyph's index, or -1 when the font lacks it.</summary>
    internal int Find(char value) {
        if (value is >= ' ' and <= '~')
            return value - ' ';
        int low = 0, high = _count - 1;
        while (low <= high) {
            int middle = (low + high) >> 1;
            char code = Code(middle);
            if (code == value)
                return middle;
            if (code < value)
                low = middle + 1;
            else
                high = middle - 1;
        }
        return -1;
    }

    /// <summary>The glyph for one grapheme cluster: its single character, or what a letter and its marks compose to.</summary>
    internal int FindCluster(ReadOnlySpan<char> cluster) {
        if (cluster.Length == 1)
            return Find(cluster[0]);
        char value = Compose(cluster, out int used);
        return used < 0 ? -1 : Find(value);
    }

    /// <summary>The one character that a letter and all its marks are, if the embedded font has it; else 0.</summary>
    internal static char Compose(ReadOnlySpan<char> cluster) {
        char composed = Compose(cluster, out int used);
        return used == cluster.Length ? composed : '\0';
    }

    // Used: how many characters are in the result, up to the first mark that has no place in it; -1 when one is no mark.
    private static char Compose(ReadOnlySpan<char> cluster, out int used) {
        char value = cluster[0];
        used = 1;
        foreach (char mark in cluster[1..]) {
            if (mark is < '̀' or > 'ͯ') {
                used = -1;
                break;
            }
            int pair = s_pairs.AsSpan().BinarySearch(((uint)value << 16) | mark);
            if (pair < 0)
                break;
            value = s_composed[pair];
            used++;
        }
        return value;
    }

    /// <summary>Draws one grapheme cluster of a line in another font.</summary>
    internal void DrawCluster(ref PixelPainter painter, scoped ReadOnlySpan<char> cluster, float x, float baseline, float size, float stretch, float advance, LabelDecoration decoration, PointRotation? rotation) {
        Span<Vector4> edges = stackalloc Vector4[MaxEdges];
        Cluster(ref painter, cluster, x, baseline, size, stretch, advance, edges, decoration, rotation);
    }

    /// <summary>Draws a proportional line stretched from its natural width to <paramref name="width"/> pixels (they differ for bold text).</summary>
    internal static void DrawLine(ref PixelPainter painter, ReadOnlySpan<char> text, float left, float middle, float size, float width, LabelDecoration decoration, PointRotation? rotation = null, float letterSpacing = 0) {
        OutlineFont font = Sans;
        float natural = new LabelFont { Size = size }.Measure(text);
        if (natural <= 0)
            return;
        // Letter spacing follows each character, outside the glyphs' own stretch (CSS letter-spacing); width includes it.
        float stretch = letterSpacing == 0 ? width / natural : MathF.Max(0, width - (LabelFont.Characters(text) * letterSpacing)) / natural;
        float baseline = Baseline(middle, size);
        Span<Vector4> edges = stackalloc Vector4[MaxEdges];
        float x = left;
        while (!text.IsEmpty) {
            int length = TerminalCells.NextClusterLength(text);
            ReadOnlySpan<char> cluster = text[..length];
            float advance = new LabelFont { Size = size }.Measure(cluster) * stretch;
            font.Cluster(ref painter, cluster, x, baseline, size, stretch, advance, edges, decoration, rotation);
            x += letterSpacing == 0 ? advance : advance + (LabelFont.Characters(cluster) * letterSpacing);
            text = text[length..];
        }
        Lines(ref painter, left, width, baseline, size, decoration, rotation);
    }

    /// <summary>Draws a monospace line, every grapheme cluster centered in the cells it takes.</summary>
    internal static void DrawCells(ref PixelPainter painter, ReadOnlySpan<char> text, float left, float middle, float size, float cellWidth, LabelDecoration decoration, PointRotation? rotation = null) {
        float baseline = Baseline(middle, size);
        Span<Vector4> edges = stackalloc Vector4[MaxEdges];
        float x = left;
        while (!text.IsEmpty) {
            int length = TerminalCells.NextClusterLength(text);
            ReadOnlySpan<char> cluster = text[..length];
            float advance = TerminalCells.Measure(cluster) * cellWidth;
            Monospace.Cluster(ref painter, cluster, x, baseline, size, 1, advance, edges, decoration, rotation);
            x += advance;
            text = text[length..];
        }
        Lines(ref painter, left, x - left, baseline, size, decoration, rotation);
    }

    // The middle of the content area (ascent 0.905 em, descent 0.212 em), on a whole pixel so stems and bowls stay sharp.
    private static float Baseline(float middle, float size) => MathF.Round(middle + (0.3465f * size));

    private void Cluster(ref PixelPainter painter, scoped ReadOnlySpan<char> cluster, float x, float baseline, float size, float stretch, float advance, scoped Span<Vector4> edges, LabelDecoration decoration, PointRotation? rotation) {
        if (advance <= 0 || Invisible(cluster[0]))
            return;
        if (cluster.Length == 1 && BoxGlyph.Shape(cluster[0]) is not 0 and int shape) {
            Box(ref painter, shape, x, baseline, advance, size, rotation);
            return;
        }
        if (cluster.Length == 1 && cluster[0] is '●' or '◉' or '○' or '•' or '■' or '□' or '◆' or '▲' or '◎' or '★' or '⊕') {
            Marker(ref painter, cluster[0], x + (advance / 2), baseline - (0.3465f * size), MathF.Min(advance, size), rotation);
            return;
        }
        if (cluster.Length == 1 && cluster[0] is '█' or '▓' or '▒' or '▤') {
            Block(ref painter, cluster[0], x, baseline, advance, size, rotation);
            return;
        }
        int glyph = FindCluster(cluster);
        if (glyph < 0) {
            float stroke = MathF.Max(1, size / 16), inset = stroke;
            Span<Vector2> box = [
                new(x + inset, baseline - (0.7f * size)), new(x + advance - inset, baseline - (0.7f * size)),
                new(x + advance - inset, baseline - (stroke / 2)), new(x + inset, baseline - (stroke / 2)),
            ];
            Rotate(box, rotation);
            painter.StrokePolyline(box, true, stroke, false);
            return;
        }
        x += (advance - (Advance(glyph) * size * stretch / 1000)) / 2;
        float slant = (decoration & LabelDecoration.Italic) != 0 ? 0.2f : 0;
        int count = Flatten(glyph, new(x, baseline), size * stretch, size, slant, edges);
        if (rotation is { } transform)
            Rotate(edges[..count], transform);
        painter.FillEdges(edges[..count]);
        if ((decoration & LabelDecoration.Bold) != 0) {
            float shift = size / 22;
            Vector2 offset = rotation is { } turn ? turn.TurnOffset(new(shift, 0)) : new(shift, 0);
            foreach (ref Vector4 edge in edges[..count])
                edge += new Vector4(offset.X, offset.Y, offset.X, offset.Y);
            painter.FillEdges(edges[..count]);
        }
    }

    /// <summary>The lines under, over and through a text.</summary>
    internal static void Lines(ref PixelPainter painter, float left, float width, float baseline, float size, LabelDecoration decoration, PointRotation? rotation) {
        float thickness = MathF.Max(1, size * 0.073f);
        if ((decoration & LabelDecoration.Underline) != 0) {
            float top = MathF.Round(baseline + (size * 0.07f));
            DecorationLine(ref painter, left, top, width, thickness, rotation);
        }
        if ((decoration & LabelDecoration.Overline) != 0) {
            float top = MathF.Round(baseline - (size * 0.9f));
            DecorationLine(ref painter, left, top, width, thickness, rotation);
        }
        if ((decoration & LabelDecoration.Strikethrough) != 0) {
            float top = MathF.Round(baseline - (size * 0.295f));
            DecorationLine(ref painter, left, top, width, thickness, rotation);
        }
    }

    private static void DecorationLine(ref PixelPainter painter, float left, float top, float width, float thickness, PointRotation? rotation) {
        if (rotation is null) {
            painter.FillRectangle(left, top, left + width, top + thickness);
            return;
        }
        Span<Vector2> points = [new(left, top), new(left + width, top), new(left + width, top + thickness), new(left, top + thickness)];
        Rotate(points, rotation);
        painter.FillPolygon(points);
    }

    private static void Rotate(Span<Vector2> points, PointRotation? rotation) {
        if (rotation is not { } transform)
            return;
        foreach (ref Vector2 point in points)
            point = transform.Turn(point);
    }

    private static void Rotate(Span<Vector4> edges, PointRotation transform) {
        foreach (ref Vector4 edge in edges) {
            Vector2 start = transform.Turn(new(edge.X, edge.Y)), end = transform.Turn(new(edge.Z, edge.W));
            edge = new(start.X, start.Y, end.X, end.Y);
        }
    }

    /// <summary>Writes a glyph's outline as line segments (x1, y1, x2, y2) in pixels; returns the count.</summary>
    internal int Flatten(int index, Vector2 origin, float width, float height, float slant, Span<Vector4> edges) {
        int at = Outlines + (int)BinaryPrimitives.ReadUInt32LittleEndian(_data.AsSpan(_table + (index * EntrySize) + 4));
        int steps = Math.Clamp((int)(MathF.Max(width, height) / 12) + 1, 2, 6);
        int count = 0, x = 0, y = 0;
        for (int contours = Read(ref at); contours > 0; contours--) {
            int points = Read(ref at);
            Vector2 first = default, current = default, control = default;
            bool started = false, pending = false, firstOff = false;
            Vector2 leading = default;
            for (int i = 0; i < points; i++) {
                int packed = Read(ref at);
                x += Unzigzag(packed >> 1);
                y += Unzigzag(Read(ref at));
                Vector2 point = new(origin.X + ((x + (slant * y)) * width / UnitsPerEm), origin.Y - (y * height / UnitsPerEm));
                if ((packed & 1) != 0) {
                    if (!started) {
                        (first, started) = (point, true);
                        current = point;
                        continue;
                    }
                    count = pending ? Curve(edges, count, current, control, point, steps) : Line(edges, count, current, point);
                    (current, pending) = (point, false);
                }
                else if (!started && i == 0) {
                    // The contour starts on a control point: it closes the contour.
                    (leading, firstOff) = (point, true);
                }
                else if (!started) {
                    // Two leading control points: the curve starts between them.
                    current = first = (leading + point) / 2;
                    (control, pending, started) = (point, true, true);
                }
                else {
                    if (pending) {
                        Vector2 between = (control + point) / 2;
                        count = Curve(edges, count, current, control, between, steps);
                        current = between;
                    }
                    (control, pending) = (point, true);
                }
            }
            if (!started)
                continue;
            if (firstOff) {
                if (pending) {
                    Vector2 between = (control + leading) / 2;
                    count = Curve(edges, count, current, control, between, steps);
                    current = between;
                }
                count = Curve(edges, count, current, leading, first, steps);
            }
            else {
                count = pending ? Curve(edges, count, current, control, first, steps) : Line(edges, count, current, first);
            }
        }
        return count;
    }

    private static int Line(Span<Vector4> edges, int count, Vector2 from, Vector2 to) {
        edges[count] = new(from.X, from.Y, to.X, to.Y);
        return count + 1;
    }

    private static int Curve(Span<Vector4> edges, int count, Vector2 start, Vector2 control, Vector2 end, int steps) {
        Vector2 from = start;
        for (int step = 1; step <= steps; step++) {
            float t = step / (float)steps, u = 1 - t;
            Vector2 to = step == steps ? end : (u * u * start) + (2 * u * t * control) + (t * t * end);
            count = Line(edges, count, from, to);
            from = to;
        }
        return count;
    }

    /// <summary>
    /// Whether a cluster starting with this character draws nothing, as in a browser: spaces, line and paragraph separators
    /// (U+2028, U+2029), controls and format characters (zero-width space and joiners, soft hyphen, direction marks).
    /// </summary>
    internal static bool Invisible(char value) =>
        char.IsWhiteSpace(value) || char.GetUnicodeCategory(value) is UnicodeCategory.Control or UnicodeCategory.Format
            or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;

    /// <summary>
    /// A Box Drawing character (<see cref="BoxGlyph"/>): its arms from the centre of the cell to the edges of the content
    /// area, so neighbours join as the font's glyphs do; heavy lines twice as thick, double lines in pairs.
    /// </summary>
    private static void Box(ref PixelPainter painter, int shape, float x, float baseline, float advance, float size, PointRotation? rotation) {
        float top = baseline - (0.905f * size), bottom = baseline + (0.212f * size);
        float cx = x + (advance / 2), cy = baseline - (0.3465f * size);
        float width = MathF.Max(1, size * 0.073f) * ((shape & BoxGlyph.Heavy) != 0 ? 2 : 1);
        if ((shape & BoxGlyph.Diagonal) != 0) {
            Span<Vector2> line = stackalloc Vector2[2];
            for (int diagonal = 1; diagonal <= 2; diagonal++) {
                if ((shape & diagonal) == 0)
                    continue;
                line[0] = new(x, diagonal == 1 ? bottom : top);
                line[1] = new(x + advance, diagonal == 1 ? top : bottom);
                Rotate(line, rotation);
                painter.StrokePolyline(line, false, width, false);
            }
            return;
        }
        bool pair = (shape & BoxGlyph.Double) != 0;
        float gap = pair ? MathF.Max(width * 1.5f, size * 0.12f) : 0, reach = (width / 2) + gap;
        for (int side = pair ? -1 : 0; side <= (pair ? 1 : 0); side += 2) {
            float offset = side * gap;
            if ((shape & (BoxGlyph.Left | BoxGlyph.Right)) != 0) {
                float left = (shape & BoxGlyph.Left) != 0 ? x : cx - reach, right = (shape & BoxGlyph.Right) != 0 ? x + advance : cx + reach;
                DecorationLine(ref painter, left, cy + offset - (width / 2), right - left, width, rotation);
            }
            if ((shape & (BoxGlyph.Up | BoxGlyph.Down)) != 0) {
                float high = (shape & BoxGlyph.Up) != 0 ? top : cy - reach, low = (shape & BoxGlyph.Down) != 0 ? bottom : cy + reach;
                DecorationLine(ref painter, cx + offset - (width / 2), high, width, low - high, rotation);
            }
        }
    }

    private static int Unzigzag(int value) => (value >> 1) ^ -(value & 1);

    private int Read(ref int at) {
        int value = 0;
        for (int shift = 0; ; shift += 7) {
            byte next = _data[at++];
            value |= (next & 0x7F) << shift;
            if (next < 0x80)
                return value;
        }
    }

    /// <summary>A block element fills its cell (a text chart's bar): whole, or in bands for the shades, three quarters, half and a quarter.</summary>
    private static void Block(ref PixelPainter painter, char block, float x, float baseline, float advance, float size, PointRotation? rotation) {
        // The content area: ascent 0.905 em, descent 0.212 em.
        float top = baseline - (0.905f * size), height = 1.117f * size;
        if (block == '█') {
            DecorationLine(ref painter, x, top, advance, height, rotation);
            return;
        }
        const int Bands = 4;
        float pitch = height / Bands, share = block switch { '▓' => 0.75f, '▒' => 0.5f, _ => 0.25f };
        for (int band = 0; band < Bands; band++)
            DecorationLine(ref painter, x, top + (band * pitch), advance, pitch * share, rotation);
    }

    private static void Marker(ref PixelPainter painter, char marker, float cx, float cy, float extent, PointRotation? rotation) {
        float radius = extent * (marker == '•' ? 0.2f : 0.4f);
        if (marker is '■' or '□') {
            if (marker == '■') {
                DecorationLine(ref painter, cx - radius, cy - radius, radius * 2, radius * 2, rotation);
                return;
            }
            float width = MathF.Max(1, radius / 4);
            float inset = radius - (width / 2);
            Span<Vector2> square = [new(cx - inset, cy - inset), new(cx + inset, cy - inset), new(cx + inset, cy + inset), new(cx - inset, cy + inset)];
            Rotate(square, rotation);
            painter.StrokePolyline(square, true, width, false);
            return;
        }
        if (marker is '◆' or '▲') {
            // A text chart's milestone and its third line mark: a filled diamond, a filled triangle.
            Span<Vector2> corners = marker == '◆'
                ? [new(cx, cy - radius), new(cx + radius, cy), new(cx, cy + radius), new(cx - radius, cy)]
                : [new(cx, cy - radius), new(cx + radius, cy + radius), new(cx - radius, cy + radius)];
            Rotate(corners, rotation);
            painter.FillPolygon(corners);
            return;
        }
        if (marker == '★') {
            // A text git graph's cherry-pick: a filled star of five points, the inner corners at 0.382 of the radius.
            Span<Vector2> star = stackalloc Vector2[10];
            for (int i = 0; i < star.Length; i++) {
                (float sin, float cos) = Angle.SinCos(i * MathF.PI / 5);
                float reach = (i & 1) == 0 ? radius : radius * 0.382f;
                star[i] = new(cx + (sin * reach), cy - (cos * reach));
            }
            Rotate(star, rotation);
            painter.FillPolygon(star);
            return;
        }
        Span<Vector2> points = stackalloc Vector2[96];
        int count = PixelPainter.Arc(points, cx, cy, radius, radius, 0, Math.Tau, false);
        Rotate(points[..count], rotation);
        if (marker is '○' or '◉' or '◎' or '⊕')
            painter.StrokePolyline(points[..count], true, MathF.Max(1, radius / 4), false);
        else
            painter.FillPolygon(points[..count]);
        if (marker == '◎') {
            // A text git graph's merge: a ring in a ring.
            count = PixelPainter.Arc(points, cx, cy, radius / 2, radius / 2, 0, Math.Tau, false);
            Rotate(points[..count], rotation);
            painter.StrokePolyline(points[..count], true, MathF.Max(1, radius / 4), false);
        }
        if (marker == '⊕') {
            // A requirement's containment: a cross in a ring.
            Span<Vector2> cross = [new(cx - radius, cy), new(cx + radius, cy), new(cx, cy - radius), new(cx, cy + radius)];
            Rotate(cross, rotation);
            painter.StrokePolyline(cross[..2], false, MathF.Max(1, radius / 4), false);
            painter.StrokePolyline(cross[2..], false, MathF.Max(1, radius / 4), false);
        }
        if (marker == '◉') {
            count = PixelPainter.Arc(points, cx, cy, radius / 2, radius / 2, 0, Math.Tau, false);
            Rotate(points[..count], rotation);
            painter.FillPolygon(points[..count]);
        }
    }
}
