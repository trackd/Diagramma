namespace Diagramma.Rendering;

internal enum ShapeKind {
    Rectangle, RoundedRectangle, Decision, Stadium, Subroutine, Cylinder, Circle, DoubleCircle,
    Hexagon, Parallelogram, ParallelogramAlternate, Trapezoid, TrapezoidAlternate, Cluster, InitialState, FinalState, Actor, Class, Entity, Activation, Text, ForkState, JoinState
}
internal enum RelationKind { Flow, Association, Dependency, Inheritance, Realization, Composition, Aggregation, EntityRelationship }
/// <summary>An entity relationship's end. <see cref="Parent"/> is the <c>u</c> end: no mark in pixels, a diamond in Mermaid 13's text output.</summary>
internal enum EdgeCardinality { Unspecified, ExactlyOne, ZeroOrOne, ZeroOrMore, OneOrMore, Parent }
/// <summary>One straight run of an edge's route, in cells.</summary>
internal readonly record struct SceneStroke(int X1, int Y1, int X2, int Y2, bool Dotted);
/// <summary>A node or frame's box, in cells; <see cref="Id"/> names the node.</summary>
internal readonly record struct SceneShape(int X, int Y, int Width, int Height, ShapeKind Kind, string Id) {
    public int HeaderRows { get; init; }
    public SceneStyle Style { get; init; }
}
/// <summary>
/// Semantic edge and its contiguous route in Strokes. Endpoints index Shapes.
/// <see cref="FirstStroke"/>, <see cref="StrokeCount"/> and the ports describe the drawn route.
/// </summary>
internal readonly record struct Link(int From, int To, string Label, bool Directed, bool Dotted, int FirstStroke, int StrokeCount,
    RelationKind Relation = RelationKind.Flow) {
    public EdgeCardinality FromCardinality { get; init; }
    public EdgeCardinality ToCardinality { get; init; }
    public string? FromMultiplicity { get; init; }
    public string? ToMultiplicity { get; init; }
    public char FromPort { get; init; }
    public char ToPort { get; init; }
    public bool FromArrow { get; init; }
}
internal readonly record struct SceneLabel(int X, int Y, string Text, SceneStyle Style = default);
/// <summary>An arrowhead or edge end drawn at a cell; <see cref="Direction"/> is the glyph, in the Unicode charset.</summary>
internal readonly record struct Arrow(int X, int Y, char Direction, bool AtTip = false);

/// <summary>A diagram laid out as text, from <c>MermaidDiagram.ArrangeText</c>: write it with <see cref="ToText()"/>, as often as you like.</summary>
public sealed partial class TextScene {
    private readonly ReadOnlyMemory<char> _source;
    private string? _sourceText;
    /// <summary>The number of columns that the drawing takes.</summary>
    public int Width { get; }
    /// <summary>The number of rows that the drawing takes.</summary>
    public int Height { get; }
    /// <summary>The Mermaid text that was drawn.</summary>
    public string Source => _sourceText ??= _source.ToString();
    internal ReadOnlyMemory<char> SourceMemory => _source;
    private readonly string _drawing;
    private string? _ascii;
    /// <summary>
    /// The drawing as text, rows joined by <c>\n</c>, in <see cref="Charset"/>: the source's <c>ascii.charset</c>, or Unicode.
    /// Use <see cref="ToText(CellCharset)"/> for another charset.
    /// </summary>
    public string ToText() => Charset == CellCharset.Ascii ? _ascii ??= AsciiDrawing ?? Write(CellCharset.Ascii) : _drawing;
    /// <summary>The charset <see cref="ToText()"/> is written in: Mermaid 13's <c>ascii.charset</c> from the source, Unicode by default.</summary>
    public CellCharset Charset { get; private init; }
    /// <summary>
    /// Whether the ASCII drawing writes a tee as <c>|</c>, a last branch as <c>`</c> and a full mark as <c>*</c>, as Mermaid 13's text-only
    /// outputs do (an outline's connectors, a journey's score), rather than the graph table's <c>+</c> and <c>o</c>.
    /// </summary>
    internal bool OutlineGlyphs { get; init; }
    /// <summary>
    /// Whether the ASCII drawing writes a class relationship's marks as Mermaid 13's class diagram does (diagram-class's ascii/edges.ts): an
    /// aggregation's <c>◇</c> as <c>O</c> and an inheritance's open triangle as <c>T</c>, not the graph table's <c>*</c> and arrowheads.
    /// </summary>
    internal bool ClassGlyphs { get; init; }
    /// <summary>Whether the drawing is text only (an outline, rows or columns of labels): a raster draws its strokes as they are, not extended to touch the labels.</summary>
    internal bool TextOnly { get; init; }
    /// <summary>Whether the diagram drew a title of its own, which the front matter's is not written over.</summary>
    internal bool Titled { get; set; }
    /// <summary>
    /// The drawing in ASCII as the layout laid it out itself, where Mermaid 13's text output lays out the two charsets apart (a
    /// railroad terminal's <c>/ \</c> corners, a venn mark's <c>x</c>, a cynefin arrow's <c>-&gt;</c>), so it is not the Unicode drawing
    /// mapped cell by cell; null for every other drawing.
    /// </summary>
    internal string? AsciiDrawing { get; private init; }
    /// <summary>The drawing in Unicode, which layout draws and composition reads.</summary>
    internal string Drawing => _drawing;
    internal ReadOnlyMemory<SceneStroke> Strokes { get; }
    internal ReadOnlyMemory<SceneShape> Shapes { get; }
    internal ReadOnlyMemory<SceneLabel> Labels { get; }
    internal ReadOnlyMemory<Arrow> Arrows { get; }
    internal ReadOnlyMemory<Link> Links { get; }
    internal ReadOnlyMemory<Sector> Sectors { get; }
    internal ReadOnlyMemory<ScheduleTask> Schedule { get; }
    internal ReadOnlyMemory<Area> Areas { get; }
    internal ReadOnlyMemory<ScenePath> Paths { get; }
    /// <summary>The accessible title or the caption, if any, without the control characters that a terminal obeys.</summary>
    public string? AccessibleTitle => ControlText.Accessible(AuthoredTitle);
    /// <summary>The accessible description, if any, without the control characters that a terminal obeys.</summary>
    public string? AccessibleDescription => ControlText.Accessible(AuthoredDescription);
    /// <summary>The title as the source has it, for SVG, which keeps every character that XML may hold, as Mermaid 13 does.</summary>
    internal string? AuthoredTitle { get; private init; }
    /// <summary>The description as the source has it, for SVG.</summary>
    internal string? AuthoredDescription { get; private init; }
    /// <summary>The profile this was drawn under; what writes it applies its output limits too.</summary>
    internal SecurityProfile? Security { get; set; }
    internal bool HasStyles { get; }

    internal TextScene(int width, int height, string source, string cells, SceneStroke[] strokes,
        SceneShape[] shapes, SceneLabel[] labels, Arrow[] arrows, Link[] links, ReadOnlyMemory<Sector> sectors = default,
        ReadOnlyMemory<ScheduleTask> schedule = default, ReadOnlyMemory<Area> areas = default, ReadOnlyMemory<ScenePath> paths = default)
        : this(width, height, source, cells, (ReadOnlyMemory<SceneStroke>)strokes, shapes, labels, arrows, links, sectors, schedule, areas, paths) {
    }

    internal TextScene(int width, int height, string source, string cells, ReadOnlyMemory<SceneStroke> strokes,
        ReadOnlyMemory<SceneShape> shapes, ReadOnlyMemory<SceneLabel> labels, ReadOnlyMemory<Arrow> arrows, ReadOnlyMemory<Link> links,
        ReadOnlyMemory<Sector> sectors = default, ReadOnlyMemory<ScheduleTask> schedule = default, ReadOnlyMemory<Area> areas = default, ReadOnlyMemory<ScenePath> paths = default) {
        _source = source.AsMemory();
        _sourceText = source;
        Width = width;
        Height = height;
        _drawing = BidiText.CloseRows(TerminalSafe(cells));
        Strokes = strokes;
        Shapes = shapes;
        Labels = labels;
        Arrows = arrows;
        Links = links;
        Sectors = sectors;
        Schedule = schedule;
        Areas = areas;
        Paths = paths;
        bool styled = !paths.IsEmpty || !sectors.IsEmpty || !areas.IsEmpty;
        foreach (SceneShape shape in shapes.Span)
            styled |= shape.Style != default;
        foreach (SceneLabel label in labels.Span)
            styled |= label.Style != default;
        HasStyles = styled;
    }

    internal TextScene(int width, int height, ReadOnlyMemory<char> source, string cells, SceneStroke[] strokes,
        SceneShape[] shapes, SceneLabel[] labels, Arrow[] arrows, Link[] links, ReadOnlyMemory<Sector> sectors = default,
        ReadOnlyMemory<ScheduleTask> schedule = default, ReadOnlyMemory<Area> areas = default, ReadOnlyMemory<ScenePath> paths = default)
        : this(width, height, source, cells, (ReadOnlyMemory<SceneStroke>)strokes, shapes, labels, arrows, links, sectors, schedule, areas, paths) {
    }

    internal TextScene(int width, int height, ReadOnlyMemory<char> source, string cells, ReadOnlyMemory<SceneStroke> strokes,
        ReadOnlyMemory<SceneShape> shapes, ReadOnlyMemory<SceneLabel> labels, ReadOnlyMemory<Arrow> arrows, ReadOnlyMemory<Link> links,
        ReadOnlyMemory<Sector> sectors = default, ReadOnlyMemory<ScheduleTask> schedule = default, ReadOnlyMemory<Area> areas = default, ReadOnlyMemory<ScenePath> paths = default) {
        _source = source;
        Width = width;
        Height = height;
        _drawing = BidiText.CloseRows(TerminalSafe(cells));
        Strokes = strokes;
        Shapes = shapes;
        Labels = labels;
        Arrows = arrows;
        Links = links;
        Sectors = sectors;
        Schedule = schedule;
        Areas = areas;
        Paths = paths;
        bool styled = !paths.IsEmpty || !sectors.IsEmpty || !areas.IsEmpty;
        foreach (SceneShape shape in shapes.Span)
            styled |= shape.Style != default;
        foreach (SceneLabel label in labels.Span)
            styled |= label.Style != default;
        HasStyles = styled;
    }

    /// <summary>The C0 controls but line feed, DEL and the C1 controls: what a terminal could read as a control sequence.</summary>
    private static readonly SearchValues<char> s_terminalControls = SearchValues.Create(
        "\u0000\u0001\u0002\u0003\u0004\u0005\u0006\u0007\u0008\u0009\u000B\u000C\u000D\u000E\u000F\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001A\u001B\u001C\u001D\u001E\u001F"
        + "\u007F\u0080\u0081\u0082\u0083\u0084\u0085\u0086\u0087\u0088\u0089\u008A\u008B\u008C\u008D\u008E\u008F\u0090\u0091\u0092\u0093\u0094\u0095\u0096\u0097\u0098\u0099\u009A\u009B\u009C\u009D\u009E\u009F");

    /// <summary>
    /// The one gate of cell text: every scene's cells pass here, so no control a terminal acts on (ESC, CSI, the 8-bit CSI U+009B and
    /// OSC U+009D, BEL) reaches <see cref="ToText()"/> or <see cref="ToText(CellCharset)"/>, whichever parser or layout made the text. Each becomes
    /// U+FFFD, one cell wide, so the grid keeps its shape. The parsers already reject them; this holds when a new path does not.
    /// </summary>
    internal static string TerminalSafe(string cells) {
        int first = cells.AsSpan().IndexOfAny(s_terminalControls);
        if (first < 0)
            return cells;
        return string.Create(cells.Length, (cells, first), static (destination, state) => {
            state.cells.AsSpan().CopyTo(destination);
            destination[state.first..].ReplaceAny(s_terminalControls, '\uFFFD');
        });
    }

    internal TextScene WithMetadata(ReadOnlyMemory<char> source, string? title, string? description) =>
        new(Width, Height, source, _drawing, Strokes, Shapes, Labels, Arrows, Links, Sectors, Schedule, Areas, Paths) {
            AuthoredTitle = title,
            AuthoredDescription = description,
            Charset = Charset,
            OutlineGlyphs = OutlineGlyphs,
            ClassGlyphs = ClassGlyphs,
            TextOnly = TextOnly,
            Security = Security,
            AsciiDrawing = AsciiDrawing
        };

    /// <summary>This scene with <see cref="ToText()"/> written in <paramref name="charset"/>.</summary>
    internal TextScene WithCharset(CellCharset charset) => charset == Charset ? this :
        new(Width, Height, SourceMemory, _drawing, Strokes, Shapes, Labels, Arrows, Links, Sectors, Schedule, Areas, Paths) {
            AuthoredTitle = AuthoredTitle,
            AuthoredDescription = AuthoredDescription,
            Charset = charset,
            OutlineGlyphs = OutlineGlyphs,
            ClassGlyphs = ClassGlyphs,
            TextOnly = TextOnly,
            Security = Security,
            AsciiDrawing = AsciiDrawing
        };

    /// <summary>This scene with the schedule its drawing shows.</summary>
    internal TextScene WithSchedule(ReadOnlyMemory<ScheduleTask> schedule) =>
        new(Width, Height, SourceMemory, _drawing, Strokes, Shapes, Labels, Arrows, Links, Sectors, schedule, Areas, Paths) {
            AuthoredTitle = AuthoredTitle,
            AuthoredDescription = AuthoredDescription,
            Charset = Charset,
            OutlineGlyphs = OutlineGlyphs,
            ClassGlyphs = ClassGlyphs,
            TextOnly = TextOnly,
            Security = Security,
            AsciiDrawing = AsciiDrawing
        };

    /// <summary>This scene with its ASCII drawing laid out by the layout (<see cref="AsciiDrawing"/>), through the same terminal gate as the cells.</summary>
    internal TextScene WithAscii(string ascii) =>
        new(Width, Height, SourceMemory, _drawing, Strokes, Shapes, Labels, Arrows, Links, Sectors, Schedule, Areas, Paths) {
            AuthoredTitle = AuthoredTitle,
            AuthoredDescription = AuthoredDescription,
            Charset = Charset,
            OutlineGlyphs = OutlineGlyphs,
            ClassGlyphs = ClassGlyphs,
            TextOnly = TextOnly,
            Security = Security,
            AsciiDrawing = BidiText.CloseRows(TerminalSafe(ascii))
        };

    /// <summary>
    /// The drawing as text in <paramref name="charset"/>. ASCII maps every drawn glyph (lines, corners, arrowheads, marks) through
    /// one table, as Mermaid 13 does, and keeps label text as written; the cells line up with the Unicode drawing.
    /// </summary>
    public string ToText(CellCharset charset) => charset switch {
        CellCharset.Unicode => _drawing,
        CellCharset.Ascii => _ascii ??= AsciiDrawing ?? Write(CellCharset.Ascii),
        _ => throw new ArgumentOutOfRangeException(nameof(charset)),
    };

    /// <summary>The Unicode drawing with every cell outside label text mapped through <see cref="CellGlyphs.Ascii(char, bool, bool)"/>.</summary>
    private string Write(CellCharset charset) {
        _ = charset;
        string ascii = string.Create(_drawing.Length, this, static (destination, scene) => {
            ReadOnlySpan<char> text = scene._drawing;
            ReadOnlySpan<SceneLabel> labels = scene.Labels.Span;
            int row = 0, column = 0, next = 0;
            for (int offset = 0; offset < text.Length;) {
                char c = text[offset];
                if (c == '\n') {
                    destination[offset++] = c;
                    row++;
                    column = 0;
                    continue;
                }
                int length = TerminalCells.NextCellLength(text[offset..]);
                ReadOnlySpan<char> cluster = text.Slice(offset, length);
                // Labels are sorted by row, then column; skip those that end before this cell.
                while (next < labels.Length && (labels[next].Y < row || (labels[next].Y == row && labels[next].X + TerminalCells.Measure(labels[next].Text) <= column)))
                    next++;
                bool inLabel = false;
                for (int i = next; i < labels.Length && labels[i].Y == row && labels[i].X <= column; i++)
                    inLabel |= column < labels[i].X + TerminalCells.Measure(labels[i].Text) && !CellGlyphs.IsMark(labels[i].Text, scene.OutlineGlyphs);
                // A character that takes no cell, such as a zero-width space, is label text: no glyph is drawn so.
                int cells = TerminalCells.Measure(cluster);
                if (inLabel || length != 1 || cells == 0)
                    cluster.CopyTo(destination[offset..]);
                else
                    destination[offset] = CellGlyphs.Ascii(c, scene.OutlineGlyphs, scene.ClassGlyphs);
                column += cells;
                offset += length;
            }
        });
        // A class diagram's marks are one cell in ASCII too.
        return ClassGlyphs ? ascii : WideMarks(ascii);
    }

    /// <summary>
    /// The ends Mermaid 13 writes with more than one cell in ASCII, over the line they stand on: a generalization's hollow triangle is
    /// <c>|&gt;</c> (<c>-</c> over <c>v</c> down a line; diagram-usecase's ascii/draw.ts), and a requirement's containment <c>(+)</c>,
    /// centred across a vertical line (diagram-requirement's ascii/draw.ts). An entity's crow's foot under its box, a <c>V</c> among the
    /// labels, is <c>v</c>. A cell that holds anything else keeps it.
    /// </summary>
    private string WideMarks(string ascii) {
        string[]? rows = null;
        foreach (Arrow arrow in Arrows.Span) {
            (int dx, int dy) = arrow.Direction switch { '▷' => (1, 0), '◁' => (-1, 0), '▽' => (0, 1), '△' => (0, -1), _ => (0, 0) };
            if (dx != 0)
                Write(arrow.X - dx, arrow.Y, "-", "|");
            else if (dy != 0)
                Write(arrow.X, arrow.Y - dy, "|", "-");
        }
        foreach (Link link in Links.Span) {
            if (link.Relation != RelationKind.Composition || link.StrokeCount == 0)
                continue;
            ReadOnlySpan<SceneStroke> strokes = Strokes.Span.Slice(link.FirstStroke, link.StrokeCount);
            int first = 0;
            while (first < strokes.Length - 1 && strokes[first].X1 == strokes[first].X2 && strokes[first].Y1 == strokes[first].Y2)
                first++;
            SceneStroke start = strokes[first];
            // Along a horizontal line it runs outwards from the box, over a corner or a crossing there, which are a + too, and across
            // a vertical one to both sides.
            switch (Math.Sign(start.X2 - start.X1)) {
                case 0:
                    Write(start.X1 - 1, start.Y1, " ⊕ ", "(+)");
                    break;
                case 1:
                    Write(start.X1, start.Y1, "⊕~~", "(+)");
                    break;
                default:
                    Write(start.X1 - 2, start.Y1, "~~⊕", "(+)");
                    break;
            }
            Write(start.X1, start.Y1, "⊕", "+"); // no room for three cells
        }
        foreach (SceneLabel label in Labels.Span) {
            // Only at a link's end, under the tee where the line leaves the box: any other V is text.
            if (label.Text == "V" && EndsAt(label.X, label.Y) && Write(label.X, label.Y - 1, "+", "+"))
                Write(label.X, label.Y, "V", "v");
        }
        return rows is null ? ascii : string.Join('\n', rows);

        bool EndsAt(int x, int y) {
            foreach (Link link in Links.Span) {
                if (link.StrokeCount == 0)
                    continue;
                SceneStroke first = Strokes.Span[link.FirstStroke], last = Strokes.Span[link.FirstStroke + link.StrokeCount - 1];
                if ((first.X1 == x && first.Y1 == y) || (last.X2 == x && last.Y2 == y))
                    return true;
            }
            return false;
        }

        // Puts a mark where the row has what it stands on (~ for a line, a corner, a crossing or a blank): a row ends at its last
        // glyph, with blanks after it.
        bool Write(int x, int y, ReadOnlySpan<char> under, string mark) {
            rows ??= ascii.Split('\n');
            if (x < 0 || (uint)y >= (uint)rows.Length)
                return false;
            ReadOnlySpan<char> row = rows[y];
            int at = 0;
            for (int column = 0; column < x;) {
                if (at >= row.Length)
                    return false;
                int length = TerminalCells.NextCellLength(row[at..]);
                column += TerminalCells.Measure(row.Slice(at, length));
                at += length;
            }
            ReadOnlySpan<char> held = row.Slice(at, Math.Min(under.Length, row.Length - at));
            for (int i = 0; i < under.Length; i++) {
                char cell = i < held.Length ? held[i] : ' ';
                if (cell != under[i] && !(under[i] == '~' && cell is '-' or '+' or ' '))
                    return false;
            }
            rows[y] = string.Concat(row[..at], mark, row[(at + held.Length)..]);
            return true;
        }
    }

    /// <summary>Rasterizes geometry only. Draw Labels with the host's native text renderer.</summary>
    internal Raster Rasterize(int cellWidth, int cellHeight) {
        var target = new Raster();
        Rasterize(cellWidth, cellHeight, target);
        return target;
    }

    /// <summary>
    /// Rasterizes geometry into a caller-owned raster, reusing its buffers. Once the target has grown to the
    /// largest size drawn, repeated calls allocate nothing. Pixels and Palette views taken earlier are overwritten.
    /// </summary>
    /// <summary>Fills a closed path by the even-odd rule, a pixel row at a time.</summary>
    private static void FillPath(in ScenePath path, byte ink, byte[] pixels, int width, int height, int cellWidth, int cellHeight) {
        Buffer256<double> scratch = default;
        var crossings = new ScenePath.Crossings(scratch);
        try {
            (double top, double bottom) = path.VerticalBounds();
            int firstRow = Math.Clamp((int)Math.Floor(top * cellHeight), 0, height);
            int lastRow = Math.Clamp((int)Math.Ceiling(bottom * cellHeight), firstRow, height);
            for (int y = firstRow; y < lastRow; y++) {
                ReadOnlySpan<double> intersections = crossings.Of(path, (y + 0.5) / cellHeight);
                for (int i = 0; i + 1 < intersections.Length; i += 2) {
                    int left = Math.Clamp((int)Math.Ceiling((intersections[i] * cellWidth) - 0.5), 0, width);
                    int right = Math.Clamp((int)Math.Ceiling((intersections[i + 1] * cellWidth) - 0.5), left, width);
                    pixels.AsSpan((y * width) + left, right - left).Fill(ink);
                }
            }
        }
        finally {
            crossings.Dispose();
        }
    }

    internal void Rasterize(int cellWidth, int cellHeight, Raster target) => Rasterize(cellWidth, cellHeight, target, -1);

    // A palette has no opacity: a translucent color is mixed over the background, white where it is not known (-1).
    internal void Rasterize(int cellWidth, int cellHeight, Raster target, int background) {
        ArgumentNullException.ThrowIfNull(target);
        if (cellWidth is < 1 or > 128)
            throw new ArgumentOutOfRangeException(nameof(cellWidth));
        if (cellHeight is < 1 or > 256)
            throw new ArgumentOutOfRangeException(nameof(cellHeight));
        int width = checked(Width * cellWidth);
        int height = checked(Height * cellHeight);
        if ((long)width * height > SecurityProfile.RasterCap(Security))
            throw MermaidException.TooLarge("Diagram raster exceeds 16 megapixels, or the security profile's pixel cap.");
        byte[] pixels = target.Reset(width, height);
        byte ink = 1;
        int thickness = 1;
        foreach (ScenePath path in Paths.Span) {
            if (!path.Style.Fill.IsDefault && path.Style.Fill.Alpha > 0) {
                ink = ColorIndex(path.Style.Fill);
                FillPath(path, ink, pixels, width, height, cellWidth, cellHeight);
            }
            if (path.Style.Stroke.IsDefault)
                continue;
            ink = ColorIndex(path.Style.Stroke);
            thickness = path.Style.StrokeWidth ?? 1;
            ReadOnlySpan<ScenePoint> points = path.Points.Span;
            int segments = path.Closed ? points.Length : points.Length - 1;
            for (int i = 0; i < segments; i++) {
                ScenePoint a = points[i];
                ScenePoint b = points[(i + 1) % points.Length];
                Line((int)Math.Round(((a.X + path.OffsetX) * cellWidth) - 0.5),
                    (int)Math.Round(((a.Y + path.OffsetY) * cellHeight) - 0.5),
                    (int)Math.Round(((b.X + path.OffsetX) * cellWidth) - 0.5),
                    (int)Math.Round(((b.Y + path.OffsetY) * cellHeight) - 0.5), false);
            }
        }
        foreach (Area area in Areas.Span) {
            if (area.Width <= 0 || area.Height <= 0)
                continue;
            int left = Math.Clamp((int)Math.Floor(area.X * cellWidth), 0, width - 1);
            int right = Math.Clamp((int)Math.Ceiling((area.X + area.Width) * cellWidth), left + 1, width);
            int top = Math.Clamp((int)Math.Floor(area.Y * cellHeight), 0, height - 1);
            int bottom = Math.Clamp((int)Math.Ceiling((area.Y + area.Height) * cellHeight), top + 1, height);
            if (!area.Style.Fill.IsDefault && area.Style.Fill.Alpha > 0) {
                ink = ColorIndex(area.Style.Fill);
                for (int y = top; y < bottom; y++)
                    pixels.AsSpan((y * width) + left, right - left).Fill(ink);
            }
            ink = ColorIndex(area.Style.Stroke);
            thickness = area.Style.StrokeWidth ?? 1;
            Line(left, top, right - 1, top, false);
            Line(left, bottom - 1, right - 1, bottom - 1, false);
            Line(left, top, left, bottom - 1, false);
            Line(right - 1, top, right - 1, bottom - 1, false);
        }
        thickness = 1;
        foreach (Sector sector in Sectors.Span) {
            ink = ColorIndex(sector.Color);
            var geometry = new SectorGeometry(sector);
            int left = X(sector.X);
            int right = X(sector.X + sector.Width - 1);
            int top = Y(sector.Y);
            int bottom = Y(sector.Y + sector.Height - 1);
            for (int y = top; y <= bottom; y++) {
                for (int x = left; x <= right; x++) {
                    if (geometry.Contains((x / (double)cellWidth) - 0.5, (y / (double)cellHeight) - 0.5))
                        Set(x, y);
                }
            }
        }
        foreach (SceneShape shape in Shapes.Span) {
            if (shape.Style.Fill.IsDefault || shape.Style.Fill.Alpha == 0)
                continue;
            ink = ColorIndex(shape.Style.Fill);
            int left = X(shape.X);
            int right = X(shape.X + shape.Width - 1);
            int top = Y(shape.Y);
            int bottom = Y(shape.Y + shape.Height - 1);
            for (int y = top; y <= bottom; y++) {
                for (int x = left; x <= right; x++) {
                    if (Contains(shape, (x - left) / (double)cellWidth, (y - top) / (double)cellHeight, cellHeight / (double)cellWidth))
                        Set(x, y);
                }
            }
        }
        ink = 1;
        foreach (SceneStroke stroke in Strokes.Span) {
            Line(X(stroke.X1), Y(stroke.Y1), X(stroke.X2), Y(stroke.Y2), stroke.Dotted);
            Extend(stroke.X1, stroke.Y1, stroke.Dotted);
            Extend(stroke.X2, stroke.Y2, stroke.Dotted);
        }
        Span<(int X, int Y)> vertices = stackalloc (int, int)[6];
        foreach (SceneShape shape in Shapes.Span) {
            if (shape.Kind == ShapeKind.Text)
                continue;
            ink = ColorIndex(shape.Style.Stroke);
            thickness = shape.Style.StrokeWidth ?? 1;
            int left = X(shape.X);
            int right = X(shape.X + shape.Width - 1);
            int top = Y(shape.Y);
            int bottom = Y(shape.Y + shape.Height - 1);
            int cx = (left + right) / 2;
            int cy = (top + bottom) / 2;
            int vertexCount = Polygons.GetVertices(shape.Kind, shape.Width, shape.Height, vertices);
            if (shape.Kind is ShapeKind.ForkState or ShapeKind.JoinState) {
                thickness = Math.Max(2, cellHeight / 4);
                Line(left, cy, right, cy, false);
            }
            else if (shape.Kind == ShapeKind.Actor) {
                Line(cx, Y(shape.Y + 2), cx, Y(shape.Y + 3), false);
                Line(cx - cellWidth, Y(shape.Y + 2), cx + cellWidth, Y(shape.Y + 2), false);
                Line(cx, Y(shape.Y + 3), cx - cellWidth, Y(shape.Y + 4), false);
                Line(cx, Y(shape.Y + 3), cx + cellWidth, Y(shape.Y + 4), false);
            }
            else if (vertexCount != 0) {
                for (int i = 0; i < vertexCount; i++) {
                    (int x1, int y1) = vertices[i];
                    (int x2, int y2) = vertices[(i + 1) % vertexCount];
                    Line(X(shape.X + x1), Y(shape.Y + y1), X(shape.X + x2), Y(shape.Y + y2), false);
                }
            }
            else if (shape.Kind == ShapeKind.Decision) {
                Line(cx, top, right, cy, false);
                Line(right, cy, cx, bottom, false);
                Line(cx, bottom, left, cy, false);
                Line(left, cy, cx, top, false);
            }
            else if (shape.Kind is ShapeKind.Circle or ShapeKind.DoubleCircle or ShapeKind.InitialState or ShapeKind.FinalState) {
                Ellipse(left, top, right, bottom, false);
                if (shape.Kind == ShapeKind.DoubleCircle) {
                    int inset = Math.Min(cellWidth, cellHeight);
                    Ellipse(left + inset, top + inset, right - inset, bottom - inset, false);
                }
            }
            else if (shape.Kind == ShapeKind.Cylinder) {
                int radius = Math.Min(cellHeight / 2, (bottom - top) / 4);
                Ellipse(left, top, right, top + (radius * 2), false);
                Ellipse(left, bottom - (radius * 2), right, bottom, true);
                Line(left, top + radius, left, bottom - radius, false);
                Line(right, top + radius, right, bottom - radius, false);
            }
            else {
                int radius = shape.Kind == ShapeKind.RoundedRectangle ? Math.Min(cellWidth, cellHeight) / 2
                    : shape.Kind == ShapeKind.Stadium ? Math.Min((right - left) / 2, (bottom - top) / 2) : 0;
                Line(left + radius, top, right - radius, top, false);
                Line(left + radius, bottom, right - radius, bottom, false);
                Line(left, top + radius, left, bottom - radius, false);
                Line(right, top + radius, right, bottom - radius, false);
                for (int y = 0; y <= radius; y++) {
                    int x = radius - (int)Math.Round(Math.Sqrt(Math.Max(0, (radius * radius) - ((radius - y) * (radius - y)))));
                    Set(left + x, top + y);
                    Set(right - x, top + y);
                    Set(left + x, bottom - y);
                    Set(right - x, bottom - y);
                }
                if (shape.Kind == ShapeKind.Subroutine) {
                    int inset = Math.Min(cellWidth, (right - left) / 3);
                    Line(left + inset, top, left + inset, bottom, false);
                    Line(right - inset, top, right - inset, bottom, false);
                }
                if (shape.Kind is ShapeKind.Class or ShapeKind.Entity && shape.HeaderRows > 0) {
                    int divider = Y(shape.Y + shape.HeaderRows + 1);
                    foreach ((int row, int column) in DividersOf(shape)) {
                        if (column < 0)
                            Line(left, Y(row), right, Y(row), false);
                        else
                            Line(X(column), divider, X(column), bottom, false);
                    }
                }
            }
        }
        ink = 1;
        thickness = 1;
        foreach (Arrow arrow in Arrows.Span) {
            (int dx, int dy) = ArrowStep(arrow.Direction);
            int x = X(arrow.X);
            int y = Y(arrow.Y);
            // Arrow glyphs occupy the cell immediately outside a node; pixel tips reach its border.
            int tipX = x + (arrow.AtTip ? 0 : dx * cellWidth);
            int tipY = y + (arrow.AtTip ? 0 : dy * cellHeight);
            Line(x, y, tipX, tipY, false);
            int size = Math.Max(2, Math.Min(cellWidth, cellHeight));
            Line(tipX, tipY, tipX - (dx * size) + (dy * size / 2), tipY - (dy * size) - (dx * size / 2), false);
            Line(tipX, tipY, tipX - (dx * size) - (dy * size / 2), tipY - (dy * size) + (dx * size / 2), false);
        }
        // Keep native glyph cells free of graphics, including combining marks and wide clusters.
        foreach (SceneLabel label in Labels.Span) {
            int left = label.X * cellWidth;
            int count = TerminalCells.Measure(label.Text) * cellWidth;
            for (int y = label.Y * cellHeight; y < (label.Y + 1) * cellHeight; y++)
                pixels.AsSpan((y * width) + left, count).Clear();
        }
        return;

        byte ColorIndex(TextColor color) {
            return color.IsDefault || color.Alpha == 0 ? (byte)1 : target.ColorIndex(color.Over(background));
        }

        void Ellipse(int left, int top, int right, int bottom, bool lowerOnly) {
            if (left > right || top > bottom)
                return;
            double cx = (left + right) / 2.0;
            double cy = (top + bottom) / 2.0;
            double rx = (right - left) / 2.0;
            double ry = (bottom - top) / 2.0;
            int steps = Math.Clamp((right - left + bottom - top) / 4, 32, 512);
            int previousX = right;
            int previousY = (int)Math.Round(cy);
            for (int step = 1; step <= steps; step++) {
                double angle = step * (lowerOnly ? Math.PI : Math.Tau) / steps;
                (double sine, double cosine) = Math.SinCos(angle);
                int x = (int)Math.Round(cx + (rx * cosine));
                int y = (int)Math.Round(cy + (ry * sine));
                Line(previousX, previousY, x, y, false);
                previousX = x;
                previousY = y;
            }
        }

        int X(int column) {
            return (column * cellWidth) + (cellWidth / 2);
        }

        int Y(int row) {
            return (row * cellHeight) + (cellHeight / 2);
        }

        void Set(int x, int y) {
            if (thickness == 1) {
                if (x >= 0 && x < width && y >= 0 && y < height)
                    pixels[(y * width) + x] = ink;
                return;
            }
            int before = (thickness - 1) / 2;
            int after = thickness / 2;
            for (int dy = -before; dy <= after; dy++) {
                for (int dx = -before; dx <= after; dx++) {
                    int column = x + dx;
                    int row = y + dy;
                    if (column >= 0 && column < width && row >= 0 && row < height)
                        pixels[(row * width) + column] = ink;
                }
            }
        }
        void Extend(int column, int row, bool dotted) {
            foreach ((int toColumn, int toRow) in BorderCellsBeside(column, row))
                Line(X(column), Y(row), X(toColumn), Y(toRow), dotted);
        }
        void Line(int x1, int y1, int x2, int y2, bool dotted) {
            int dx = Math.Abs(x2 - x1);
            int dy = -Math.Abs(y2 - y1);
            int sx = x1 < x2 ? 1 : -1;
            int sy = y1 < y2 ? 1 : -1;
            int error = dx + dy;
            int step = 0;
            while (true) {
                if (!dotted || step++ % (GeometryStroke.CellDash * 2) < GeometryStroke.CellDash)
                    Set(x1, y1);
                if (x1 == x2 && y1 == y2)
                    break;
                int twice = error * 2;
                if (twice >= dy) {
                    error += dy;
                    x1 += sx;
                }
                if (twice <= dx) {
                    error += dx;
                    y1 += sy;
                }
            }
        }
    }
}

/// <summary>Owned indexed pixels: zero is transparent, one is diagram ink. Reusable as a Rasterize target.</summary>
internal sealed class Raster {
    private byte[] _pixels = [];
    private int[]? _palette;
    private int _paletteCount;

    /// <summary>Creates an empty raster to pass to <see cref="TextScene.Rasterize(int, int, Raster)"/>.</summary>
    public Raster() {
    }

    internal Raster(int width, int height, byte[] pixels, int[]? palette = null) {
        Width = width;
        Height = height;
        _pixels = pixels;
        _palette = palette;
        _paletteCount = palette?.Length ?? 0;
    }

    public int Width { get; private set; }
    public int Height { get; private set; }
    public ReadOnlyMemory<byte> Pixels => _pixels.AsMemory(0, Width * Height);
    /// <summary>Optional indexed RGB colors. Index zero is transparent; -1 inherits the output foreground.</summary>
    public ReadOnlyMemory<int> Palette => _palette.AsMemory(0, _paletteCount);

    /// <summary>Encodes geometry as Sixel. The host must place native Labels separately.</summary>
    public string ToSixel(int foreground = 0xd4d4d4) => SixelRenderer.EncodeSixel(this, foreground);

    /// <summary>Sizes and clears the pixel buffer, growing it only when the new raster is larger.</summary>
    internal byte[] Reset(int width, int height) {
        int length = width * height;
        if (_pixels.Length < length)
            _pixels = new byte[length];
        else
            _pixels.AsSpan(0, length).Clear();
        Width = width;
        Height = height;
        _paletteCount = 0;
        return _pixels;
    }

    /// <summary>Sets the palette length and returns it for writing; the buffer grows to 256 entries at most once.</summary>
    internal Span<int> ResetPalette(int count) {
        if (_palette is not { Length: 256 })
            Array.Resize(ref _palette, 256);
        _paletteCount = count;
        return _palette.AsSpan(0, count);
    }

    /// <summary>Returns the palette index for an RGB color, adding it on first use. Indices 0 and 1 are reserved.</summary>
    /// <summary>
    /// The color an index of at least one stands for: the foreground when there is no palette (a mask) or the entry is the
    /// default ink, else the entry. What an index past the palette means is each reader's own rule.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int InkOf(ReadOnlySpan<int> palette, int index, int foreground) => palette.IsEmpty || palette[index] < 0 ? foreground : palette[index];

    internal byte ColorIndex(int rgb) {
        if (_paletteCount == 0) {
            if (_palette is not { Length: >= 4 })
                _palette = new int[4];
            _palette[0] = -1;
            _palette[1] = -1;
            _paletteCount = 2;
        }
        int index = _palette.AsSpan(0, _paletteCount).IndexOf(rgb);
        if (index >= 0)
            return (byte)index;
        if (_paletteCount >= 256)
            throw new InvalidOperationException("Diagram palette exceeds 255 colors.");
        // Grow geometrically so one-shot rasters stay small; a reused target keeps its largest palette.
        if (_paletteCount == _palette!.Length)
            Array.Resize(ref _palette, Math.Min(_palette.Length * 2, 256));
        _palette[_paletteCount] = rgb;
        return (byte)_paletteCount++;
    }
}
