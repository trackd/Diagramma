namespace Diagramma.Rendering.Cells;

/// <summary>
/// Mermaid 13's text canvas (core <c>ascii/canvas.ts</c>, <c>glyphs.ts</c> and <c>draw.ts</c>), for the drawings that Mermaid lays out
/// in each charset apart: a grid that grows to what is written, a line glyph drawn over another merged arm by arm
/// (<c>junction</c>), text written grapheme by grapheme, wide ones in two cells, and the rows written with their trailing spaces
/// trimmed. A layout draws one sketch per charset and <see cref="Arrange"/> makes the scene from the Unicode one, with the ASCII
/// one as its <see cref="TextScene.AsciiDrawing"/>.
/// </summary>
internal sealed class CellSketch(bool ascii) {
    /// <summary>One cell: a glyph, or a grapheme of more than one code unit, or the right half of a wide one.</summary>
    private struct Cell {
        internal char Glyph;
        internal string? Cluster;
        internal bool Continuation;
        internal bool Label;
        internal Diagramma.Text.TextColor Color;
    }

    /// <summary>The most cells a sketch takes, as Mermaid's cell work limit bounds its canvas.</summary>
    internal const int MaxCells = 1 << 20;

    // Mermaid's BOX table (glyphs.ts): the box-drawing glyph of each packed set of arms, up·64 + right·16 + down·4 + left, each arm
    // 0 none, 1 light, 2 heavy, 3 double; a space where Unicode has none.
    private const string Box =
        " ╴╸ ╷┐┑╕╻┒┓  ╖ ╗╶─╾ ┌┬┭ ┎┰┱ ╓╥  ╺╼━ ┍┮┯ ┏┲┳        ═╒  ╤    ╔  ╦" +
        "╵┘┙╛│┤┥╡╽┧┪     └┴┵ ├┼┽ ┟╁╅     ┕┶┷ ┝┾┿ ┢╆╈     ╘  ╧╞  ╪        " +
        "╹┚┛ ╿┦┩ ┃┨┫     ┖┸┹ ┞╀╃ ┠╂╉     ┗┺┻ ┡╄╇ ┣╊╋                     " +
        " ╜ ╝        ║╢ ╣╙╨          ╟╫                  ╚  ╩        ╠  ╬";

    internal const int Up = 0, Right = 1, Down = 2, Left = 3;

    private readonly List<Cell[]> _rows = [];
    private int _width;
    private bool _valid = true;

    internal bool Ascii => ascii;
    internal int Columns => _width;
    internal int Rows => _rows.Count;

    /// <summary>One light (<paramref name="weight"/> 1), heavy (2) or double (3) arm pointing <paramref name="direction"/>, packed as <see cref="Box"/> reads it.</summary>
    internal static int Arm(int direction, int weight = 1) => weight << (6 - (2 * direction));

    /// <summary>The line glyph with exactly <paramref name="arms"/> (Mermaid's <c>glyphFor</c>), or <c>'\0'</c> when there is none.</summary>
    internal static char GlyphFor(int arms, bool ascii) {
        if (!ascii) {
            char glyph = (uint)arms < Box.Length ? Box[arms] : ' ';
            return glyph == ' ' ? '\0' : glyph;
        }
        bool vertical = (arms & 0xcc) != 0, horizontal = (arms & 0x33) != 0;
        if (vertical && horizontal)
            return '+';
        bool heavy = (arms & 0xaa) != 0;
        return horizontal ? heavy ? '=' : '-' : vertical ? heavy ? 'I' : '|' : '\0';
    }

    /// <summary>The packed arms of a line glyph, or -1 when it is none, in the charset its glyph belongs to.</summary>
    private static int Arms(char glyph, bool asciiSet) {
        if (asciiSet) {
            return glyph switch {
                '-' or '.' => 0x11,
                '=' => 0x22,
                '|' or ':' => 0x44,
                'I' => 0x88,
                '+' => 0x55,
                _ => -1,
            };
        }
        switch (glyph) {
            case '╭': return 0x14;
            case '╮': return 0x05;
            case '╰': return 0x50;
            case '╯': return 0x41;
            case '┄' or '┈' or '╌': return 0x11;
            case '┅' or '┉' or '╍': return 0x22;
            case '┆' or '┊' or '╎': return 0x44;
            case '┇' or '┋' or '╏': return 0x88;
            case ' ': return -1;
        }
        int code = Box.LastIndexOf(glyph);
        return code > 0 ? code : -1;
    }

    private static bool IsAsciiLine(char glyph) => glyph is '-' or '.' or '=' or '|' or ':' or 'I' or '+';

    /// <summary>
    /// Mermaid's <c>junction</c>: <paramref name="b"/> drawn over <paramref name="a"/>. Two line glyphs merge arm by arm, each arm keeping the
    /// heavier weight; anything else, or a mix with no glyph, gives <paramref name="b"/>.
    /// </summary>
    internal static char Junction(char a, char b) {
        if (a == b)
            return a;
        bool asciiSet = IsAsciiLine(a) || IsAsciiLine(b);
        int x = Arms(a, asciiSet), y = Arms(b, asciiSet);
        if (x < 0 || y < 0)
            return b;
        int merged = 0;
        for (int shift = 0; shift < 8; shift += 2)
            merged |= Math.Max((x >> shift) & 3, (y >> shift) & 3) << shift;
        char glyph = GlyphFor(merged, asciiSet);
        return glyph == '\0' ? b : glyph;
    }

    /// <summary>The glyph at a cell: a space when empty or outside, the first code unit of a longer grapheme.</summary>
    internal char At(int x, int y) {
        if (x < 0 || y < 0 || y >= _rows.Count || x >= _width)
            return ' ';
        ref Cell cell = ref _rows[y][x];
        return cell.Continuation ? '\0' : cell.Cluster is { } cluster ? cluster[0] : cell.Glyph == '\0' ? ' ' : cell.Glyph;
    }

    /// <summary>Writes a glyph at a cell, growing the grid to fit; cells left of or above the origin are dropped.</summary>
    internal void Put(int x, int y, char glyph) => Set(x, y, glyph, null, 1, label: false);

    /// <summary>Writes a glyph in a colour of its own (a series mark, a branch's commit): the scene keeps the colour, the text is the same.</summary>
    internal void Mark(int x, int y, char glyph, Diagramma.Text.TextColor color) {
        Set(x, y, glyph, null, 1, label: true);
        if (x >= 0 && y >= 0 && y < _rows.Count && x < _width)
            _rows[y][x].Color = color;
    }

    /// <summary>Draws a line glyph, merging it with the one already there (Mermaid's <c>canvas.draw</c>).</summary>
    internal void Draw(int x, int y, char glyph) => Put(x, y, Junction(At(x, y), glyph));

    /// <summary>
    /// Writes <paramref name="text"/> from (<paramref name="x"/>, <paramref name="y"/>), one row per line, as label text: a wide
    /// grapheme takes two cells, one of no width joins the cell before it; in <paramref name="color"/> when it has one (a branch's
    /// name). Returns the column after the longest line.
    /// </summary>
    internal int Text(int x, int y, ReadOnlySpan<char> text, Diagramma.Text.TextColor color = default) {
        Layout.WorkWatch.Check();
        int end = x;
        foreach (Range range in text.Split('\n')) {
            ReadOnlySpan<char> line = text[range];
            if (line.EndsWith('\r'))
                line = line[..^1];
            if (line.IndexOfAny(BidiText.Controls) >= 0)
                line = BidiText.ForCells(line.ToString());
            int column = x, last = -1, lead = 0;
            for (int at = 0; at < line.Length;) {
                int length = Diagramma.Text.TerminalCells.NextCellLength(line[at..]);
                ReadOnlySpan<char> cluster = line.Slice(at - lead, lead + length);
                int cells = Diagramma.Text.TerminalCells.Measure(cluster);
                at += length;
                if (cells == 0) {
                    // A BiDi control before the first character belongs to that character's cell.
                    if (last < 0 && BidiText.Controls.Contains(cluster[^1])) {
                        lead += length;
                        continue;
                    }
                    lead = 0;
                    if (last >= 0)
                        Join(last, y, cluster);
                    continue;
                }
                if (cluster.Length == 1)
                    Set(column, y, cluster[0], null, cells, label: true);
                else
                    Set(column, y, '\0', cluster.ToString(), cells, label: true);
                if (!color.IsDefault && column >= 0 && y >= 0 && y < _rows.Count && column < _width)
                    _rows[y][column].Color = color;
                last = column;
                lead = 0;
                column += cells;
            }
            end = Math.Max(end, column);
            y++;
        }
        return end;
    }

    /// <summary>Mermaid's <c>drawFrame</c>: a rectangle's border in one stroke, merged with what is drawn.</summary>
    internal void Frame(int x, int y, int width, int height, ReadOnlySpan<char> stroke) {
        // stroke: horizontal, vertical, top-left, top-right, bottom-left, bottom-right.
        int right = x + width - 1, bottom = y + height - 1;
        for (int i = x + 1; i < right; i++) {
            Draw(i, y, stroke[0]);
            Draw(i, bottom, stroke[0]);
        }
        for (int j = y + 1; j < bottom; j++) {
            Draw(x, j, stroke[1]);
            Draw(right, j, stroke[1]);
        }
        Draw(x, y, stroke[2]);
        Draw(right, y, stroke[3]);
        Draw(x, bottom, stroke[4]);
        Draw(right, bottom, stroke[5]);
    }

    /// <summary>Mermaid's <c>drawBox</c> in light lines, square or with rounded corners (<c>+</c> in ASCII); smaller than 2 × 2 is not drawn.</summary>
    internal void BoxFrame(int x, int y, int width, int height, bool rounded = false) {
        if (width < 2 || height < 2)
            return;
        if (rounded && !ascii)
            Frame(x, y, width, height, "─│╭╮╰╯");
        else
            Frame(x, y, width, height, ascii ? "-|++++" : "─│┌┐└┘");
    }

    /// <summary>
    /// Mermaid's <c>finish</c> (shared/ascii/diagram.ts) for a drawing written from its first row and column: the title's lines above
    /// it, each wrapped at the wider of the drawing and <paramref name="maxWidth"/> and centred over the drawing.
    /// </summary>
    internal void Heading(string? title, int maxWidth) {
        int width = 0;
        for (int y = 0; y < _rows.Count; y++) {
            Cell[] row = _rows[y];
            int end = _width;
            while (end > width && !row[end - 1].Continuation && row[end - 1].Cluster is null && row[end - 1].Glyph is '\0' or ' ')
                end--;
            width = Math.Max(width, end);
        }
        if (CellText.TitleLines(title, width, maxWidth) is not { } lines)
            return;
        int rows = 1;
        for (int i = 0; i < lines.Count; i++)
            rows = lines[i].Length > 0 ? i + 1 : rows;
        if ((long)(_rows.Count + rows) * Math.Max(_width, 1) > MaxCells) {
            _valid = false;
            return;
        }
        for (int i = 0; i < rows; i++)
            _rows.Insert(0, new Cell[Math.Max(_width, 8)]);
        for (int i = 0; i < rows; i++) {
            if (i < lines.Count && lines[i].Length > 0)
                Text(Math.Max(0, (width - Diagramma.Text.TerminalCells.Measure(lines[i])) / 2), i, lines[i]);
        }
    }

    /// <summary>Rows joined with <c>\n</c>, each without its trailing spaces.</summary>
    internal string Write() {
        Layout.WorkWatch.Check();
        var builder = new System.Text.StringBuilder(_rows.Count * (_width + 1));
        for (int y = 0; y < _rows.Count; y++) {
            if (y > 0)
                builder.Append('\n');
            int start = builder.Length;
            Cell[] row = _rows[y];
            for (int x = 0; x < _width; x++) {
                ref Cell cell = ref row[x];
                if (cell.Continuation)
                    continue;
                if (cell.Cluster is { } cluster)
                    builder.Append(cluster);
                else
                    builder.Append(cell.Glyph == '\0' ? ' ' : cell.Glyph);
            }
            int end = builder.Length;
            while (end > start && builder[end - 1] == ' ')
                end--;
            builder.Length = end;
        }
        return builder.ToString();
    }

    /// <summary>
    /// The scene of this (Unicode) sketch: each run of label cells a label, each other cell a glyph, strokes under the line glyphs,
    /// and <paramref name="asciiDrawing"/> as its ASCII drawing. An empty sketch is no scene and says so (Mermaid 13 writes the
    /// empty string: a railroad with no rules, an ishikawa with no effect); one too large, or holding what a cell cannot, fails the document.
    /// </summary>
    internal bool Arrange(MermaidDocument document, string asciiDrawing, out TextScene? scene) {
        scene = null;
        int height = _rows.Count;
        if (_width == 0)
            return document.FailEmpty();
        if (!_valid || (long)_width * height > MaxCells)
            return document.Fail(default, DiagnosticCode.DrawingTooLarge);
        ReadOnlyMemory<char> source = document.SourceMemory;
        var canvas = new CellCanvas(_width, height);
        var run = new System.Text.StringBuilder();
        for (int y = 0; y < height; y++) {
            Cell[] row = _rows[y];
            int start = -1;
            Diagramma.Text.TextColor color = default;
            for (int x = 0; x <= _width; x++) {
                bool label = x < _width && (row[x].Label || (row[x].Continuation && start >= 0));
                // A run ends where the colour changes.
                if (label && start >= 0 && !row[x].Continuation && row[x].Color != color) {
                    canvas.LabelAsDrawn(start, y, run.ToString(), color.IsDefault ? default : new() { Color = color });
                    run.Clear();
                    start = -1;
                }
                if (label) {
                    if (start < 0)
                        color = row[x].Color;
                    if (start < 0)
                        start = x;
                    if (row[x].Continuation)
                        continue;
                    if (row[x].Cluster is { } cluster)
                        run.Append(cluster);
                    else
                        run.Append(row[x].Glyph == '\0' ? ' ' : row[x].Glyph);
                    continue;
                }
                if (start >= 0) {
                    canvas.LabelAsDrawn(start, y, run.ToString(), color.IsDefault ? default : new() { Color = color });
                    run.Clear();
                    start = -1;
                }
                if (x < _width && !row[x].Continuation && row[x].Glyph is not ('\0' or ' '))
                    canvas.Put(x, y, row[x].Glyph);
            }
        }
        canvas.GlyphStrokes();
        if (!canvas.TryBuild(out string text))
            return document.Fail(default, DiagnosticCode.DrawingTooLarge);
        scene = canvas.Scene(source, text, outlineGlyphs: false).WithAscii(asciiDrawing);
        return true;
    }

    private void Join(int x, int y, ReadOnlySpan<char> mark) {
        ref Cell cell = ref _rows[y][x];
        cell.Cluster = string.Concat(cell.Cluster ?? cell.Glyph.ToString(), mark);
        cell.Glyph = '\0';
    }

    /// <summary>Mermaid's <c>canvas.set</c>: a wide grapheme partly overwritten is blanked rather than left torn.</summary>
    private void Set(int x, int y, char glyph, string? cluster, int width, bool label) {
        if (x < 0 || y < 0)
            return;
        width = Math.Max(width, 1);
        if (!Grow(x + width, y + 1))
            return;
        Cell[] row = _rows[y];
        int head = x;
        while (head > 0 && row[head].Continuation)
            head--;
        for (int i = head; i < x; i++)
            row[i] = default;
        row[x] = new Cell { Glyph = glyph, Cluster = cluster, Label = label };
        for (int i = x + 1; i < x + width; i++)
            row[i] = new Cell { Continuation = true, Label = label };
        for (int tail = x + width; tail < _width && row[tail].Continuation; tail++)
            row[tail] = default;
    }

    private bool Grow(int columns, int rows) {
        Layout.WorkWatch.Check();
        if (columns <= _width && rows <= _rows.Count)
            return true;
        if ((long)Math.Max(columns, _width) * Math.Max(rows, _rows.Count) > MaxCells) {
            _valid = false;
            return false;
        }
        if (columns > _width) {
            for (int i = 0; i < _rows.Count; i++) {
                if (_rows[i].Length < columns) {
                    Cell[] wider = new Cell[Math.Max(columns, _rows[i].Length * 2)];
                    _rows[i].AsSpan().CopyTo(wider);
                    _rows[i] = wider;
                }
            }
            _width = columns;
        }
        while (_rows.Count < rows)
            _rows.Add(new Cell[Math.Max(_width, 8)]);
        return true;
    }
}
