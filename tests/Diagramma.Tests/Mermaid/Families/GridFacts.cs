using System.Text;
using System.Text.Json;

namespace Diagramma.Tests.Mermaid.Families;

/// <summary>
/// What a flowchart's text drawing says, read from the characters alone: the node
/// boxes and their labels, the edges with their ends, stroke and label, the group titles and what each group holds. It
/// reads Mermaid 13's drawings and Diagramma's alike, in both character sets: Unicode box drawing and ASCII
/// (<c>- | + . : = I</c>). Each fact is a string, so two drawings compare as multisets.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>A node is <c>node A</c>, with its label's white space removed.</item>
/// <item>An edge is <c>edge A ---&gt; B |label|</c>: the start mark (<c>&lt; o x</c>, or the stroke), the stroke twice
/// (<c>-</c> solid, <c>.</c> dotted, <c>=</c> thick), the end mark (<c>&gt; o x</c>, or the stroke). An edge with marks at one
/// end only is written towards that end; otherwise its ends are sorted. Edges that share a line (a merged trunk) are
/// written once per pair of ends, and their labels as <c>label x</c>.</item>
/// <item>A group is <c>group T</c>; nesting is <c>in T: A</c> for every node or group whose innermost frame is T.</item>
/// <item>An ER drawing (<c>er</c>) is read the same way, with two more: an entity table, a box with a rule across it, is
/// <c>node A</c> for the name above the rule and <c>row A: type|name|keys|comment</c> for each row below it, its cells split at
/// the column dividers; a relationship is <c>rel A ||--o{ B |label|</c>, each end read from the entity outwards (the end cell
/// a bar, crow's foot or <c>◇</c>, the cell before it a bar or ring), the stroke <c>--</c> or <c>..</c>, the ends in order.</item>
/// </list>
/// Lines run straight through crossings and frame borders. A label joins a line when the line runs into it, from the
/// side across at most one space or from above or below.
/// </remarks>
internal static class GridFacts {
    private const int Up = 1, Right = 2, Down = 4, Left = 8, All = 15;
    private static readonly (int Dx, int Dy, int Arm, int Back)[] Directions = [(0, -1, Up, Down), (1, 0, Right, Left), (0, 1, Down, Up), (-1, 0, Left, Right)];

    // Mermaid 13's box-drawing table (packages/core/src/ascii/glyphs.ts): index = up·64 + right·16 + down·4 + left, two
    // bits per arm (1 light, 2 heavy, 3 double).
    private const string Box =
        " ╴╸ ╷┐┑╕╻┒┓  ╖ ╗╶─╾ ┌┬┭ ┎┰┱ ╓╥  ╺╼━ ┍┮┯ ┏┲┳        ═╒  ╤    ╔  ╦" +
        "╵┘┙╛│┤┥╡╽┧┪     └┴┵ ├┼┽ ┟╁╅     ┕┶┷ ┝┾┿ ┢╆╈     ╘  ╧╞  ╪        " +
        "╹┚┛ ╿┦┩ ┃┨┫     ┖┸┹ ┞╀╃ ┠╂╉     ┗┺┻ ┡╄╇ ┣╊╋                     " +
        " ╜ ╝        ║╢ ╣╙╨          ╟╫                  ╚  ╩        ╠  ╬";

    private static readonly Dictionary<char, int> Packed = BuildPacked();

    private static Dictionary<char, int> BuildPacked() {
        var packed = new Dictionary<char, int>();
        for (int code = 1; code < 256; code++) {
            if (Box[code] != ' ')
                packed[Box[code]] = code;
        }

        foreach ((string glyphs, int code) in new[] { ("╭", 0x14), ("╮", 0x05), ("╰", 0x50), ("╯", 0x41), ("┄┈╌", 0x11), ("┅┉╍", 0x22), ("┆┊╎", 0x44), ("┇┋╏", 0x88) }) {
            foreach (char glyph in glyphs)
                packed[glyph] = code;
        }

        return packed;
    }

    private enum Weight : byte { None, Solid, Dotted, Thick }
    private enum Kind : byte { Space, Line, Label, Node, Frame }

    /// <summary>The four arms of a cell (or 0) and the stroke weight it shows.</summary>
    private static (int Arms, Weight Weight) Glyph(string cell) {
        if (cell.Length != 1)
            return (0, Weight.None);
        char c = cell[0];
        switch (c) {
            case '-':
                return (Left | Right, Weight.Solid);
            case '|':
                return (Up | Down, Weight.Solid);
            case '.':
                return (Left | Right, Weight.Dotted);
            case ':':
                return (Up | Down, Weight.Dotted);
            case '=':
                return (Left | Right, Weight.Thick);
            case 'I':
                return (Up | Down, Weight.Thick);
            case '+':
                return (All, Weight.None);
            // Mermaid 13's class diagram draws a crossing of two relationships so.
            case '×':
                return (All, Weight.None);
        }
        if (c is '┄' or '┈' or '╌' or '┅' or '┉' or '╍')
            return (Left | Right, Weight.Dotted);
        if (c is '┆' or '┊' or '╎' or '┇' or '┋' or '╏')
            return (Up | Down, Weight.Dotted);
        if (Packed.TryGetValue(c, out int code)) {
            int arms = 0, heavy = 0;
            if (((code >> 6) & 3) != 0)
                arms |= Up;
            if (((code >> 4) & 3) != 0)
                arms |= Right;
            if (((code >> 2) & 3) != 0)
                arms |= Down;
            if ((code & 3) != 0)
                arms |= Left;
            for (int shift = 0; shift < 8; shift += 2)
                heavy |= ((code >> shift) & 3) >= 2 ? 1 : 0;
            return (arms, heavy != 0 ? Weight.Thick : Weight.Solid);
        }
        return Head(cell) switch {
            Left or Right => (Left | Right, Weight.None),
            Up or Down => (Up | Down, Weight.None),
            All => (All, Weight.None),
            _ => (0, Weight.None),
        };
    }

    /// <summary>The direction an arrowhead points, <see cref="All"/> for a circle or cross end, or 0.</summary>
    private static int Head(string cell) => cell switch {
        ">" or "►" or "▶" or "▷" => Right,
        "<" or "◄" or "◀" or "◁" => Left,
        "^" or "▲" or "△" => Up,
        "v" or "▼" or "▽" => Down,
        "o" or "x" or "●" or "✕" => All,
        _ => 0,
    };

    private static char EndMark(string cell, bool start) => cell switch {
        "o" or "●" => 'o',
        "x" or "✕" => 'x',
        _ when Head(cell) is Up or Right or Down or Left => start ? '<' : '>',
        _ => '\0',
    };

    private static bool IsWord(string cell) => cell.Length > 0 && (char.IsLetterOrDigit(cell[0]) || char.IsSurrogate(cell[0]) || cell[0] > '\u2fff');

    private static bool TopLeft(string c) => c is "┌" or "╭" or "┏" or "╔" or "╒" or "╓" or "+" or "◇" or "*";
    private static bool TopRight(string c) => c is "┐" or "╮" or "┓" or "╗" or "╕" or "╖" or "+" or "◇" or "*";
    private static bool BottomLeft(string c) => c is "└" or "╰" or "┗" or "╚" or "╘" or "╙" or "+" or "◇" or "*";
    private static bool BottomRight(string c) => c is "┘" or "╯" or "┛" or "╝" or "╛" or "╜" or "+" or "◇" or "*";

    private readonly record struct Rect(int X, int Y, int X2, int Y2) {
        public bool Contains(Rect other) => other != this && other.X >= X && other.X2 <= X2 && other.Y >= Y && other.Y2 <= Y2;
        public bool Holds(int x, int y) => x >= X && x <= X2 && y >= Y && y <= Y2;
        public bool OnBorder(int x, int y) => Holds(x, y) && (x == X || x == X2 || y == Y || y == Y2);
    }

    internal static string Squash(string text) {
        var builder = new StringBuilder(text.Length);
        foreach (char c in text) {
            if (!char.IsWhiteSpace(c))
                builder.Append(c);
        }

        return builder.ToString();
    }

    /// <summary>An edge as a fact; <paramref name="start"/> and <paramref name="end"/> are <c>&lt; &gt; o x</c> or <c>\0</c>.</summary>
    internal static string Edge(string from, string to, char start, char end, char stroke, string? label) {
        if ((start != '\0' && end == '\0') || (start == end && string.CompareOrdinal(from, to) > 0)) {
            (from, to) = (to, from);
            (start, end) = (end, start);
        }
        char left = start switch { '\0' => stroke, '>' => '<', _ => start };
        char right = end switch { '\0' => stroke, '<' => '>', _ => end };
        string text = $"edge {from} {left}{stroke}{stroke}{right} {to}";
        return string.IsNullOrEmpty(label) ? text : $"{text} |{label}|";
    }

    /// <summary>A relationship as a fact: the marks of each end read from its entity outwards (<c>||</c>, <c>|o</c>, <c>}|</c>, <c>}o</c>, <c>◇</c>).</summary>
    internal static string Relationship(string from, string to, string fromMark, string toMark, char stroke, string? label) {
        if (string.CompareOrdinal(from + "\0" + fromMark, to + "\0" + toMark) > 0) {
            (from, to) = (to, from);
            (fromMark, toMark) = (toMark, fromMark);
        }
        string mirrored = new([.. toMark.Reverse().Select(static c => c switch { '}' => '{', _ => c })]);
        string text = $"rel {from} {fromMark}{stroke}{stroke}{mirrored} {to}";
        return string.IsNullOrEmpty(label) ? text : $"{text} |{label}|";
    }

    /// <summary>An ER end's marks from its cardinality, read from the entity outwards.</summary>
    private static string Cardinality(string cardinality) => cardinality switch {
        "onlyOne" => "||",
        "zeroOrOne" => "|o",
        "oneOrMore" => "}|",
        "zeroOrMore" => "}o",
        "mdParent" => "◇",
        _ => "",
    };

    /// <summary>What an ER mark cell is: <c>m</c> many, <c>b</c> bar, <c>r</c> ring, <c>p</c> parent, or <c>\0</c>.</summary>
    private static char MarkKind(string cell) => cell switch {
        "V" or "Λ" or "v" or "^" or "}" or "{" => 'm',
        "╪" or "=" or "|" => 'b',
        "o" => 'r',
        "◇" or "*" => 'p',
        _ => '\0',
    };

    /// <summary>A class relationship's end mark from its cell, in either charset: <c>O * T &gt; o</c>, or <c>\0</c>.</summary>
    private static char ClassMark(string cell) => cell switch {
        "◇" or "O" => 'O',
        "◆" or "*" => '*',
        "△" or "▽" or "◁" or "▷" or "T" => 'T',
        "▲" or "▼" or "◀" or "▶" or "►" or "◄" or "^" or "v" or "<" or ">" => '>',
        "○" or "o" => 'o',
        _ => '\0',
    };

    /// <summary>A class relationship as a fact: each end's mark and multiplicity (<c>[O:1]</c>), its stroke, its label; its ends in order.</summary>
    internal static string ClassRelationship(string from, string to, string fromEnd, string toEnd, char stroke, string? label) {
        if (string.CompareOrdinal(from + "\0" + fromEnd, to + "\0" + toEnd) > 0) {
            (from, to) = (to, from);
            (fromEnd, toEnd) = (toEnd, fromEnd);
        }
        string text = $"rel {from} [{fromEnd}] {stroke}{stroke} [{toEnd}] {to}";
        return string.IsNullOrEmpty(label) ? text : $"{text} |{label}|";
    }

    private static string ClassEnd(char mark, string? multiplicity) => (mark == '\0' ? "" : mark.ToString()) + (string.IsNullOrEmpty(multiplicity) ? "" : ":" + Squash(multiplicity));

    /// <summary>
    /// Takes Mermaid 13's class key off the end of a drawing (diagram-class's ascii.ts: a blank row, then a line per marker drawn,
    /// <c>─◇ aggregation (whole)</c>, and per relationship at each crossing, <c>× (3,7) A to B (label)</c>), as facts.
    /// </summary>
    private static string StripKey(string drawing, List<string> facts) {
        string[] lines = drawing.Replace("\r\n", "\n").Split('\n');
        int blank = Array.FindLastIndex(lines, line => line.Trim().Length == 0);
        if (blank < 0 || blank == lines.Length - 1)
            return drawing;
        var found = new List<string>();
        for (int i = blank + 1; i < lines.Length; i++) {
            string line = lines[i];
            if (line.Length > 3 && line[0] is '×' or 'x' && line[1] == ' ' && line[2] == '(' && line.IndexOf(") ", StringComparison.Ordinal) is > 0 and var close)
                found.Add("crossing " + line[(close + 2)..]);
            else if (line.Length > 3 && line[0] is '─' or '-' or '┄' or '.' && ClassMark(line[1].ToString()) is not '\0' and var mark && line[2] == ' ')
                found.Add($"key {(line[0] is '┄' or '.' ? '.' : '-')}{mark} {line[3..]}");
            else
                return drawing;
        }
        facts.AddRange(found);
        return string.Join('\n', lines[..blank]);
    }

    internal static List<string> Read(string drawing, bool er = false, bool cls = false) {
        var keyFacts = new List<string>();
        if (cls)
            drawing = StripKey(drawing, keyFacts);
        var rows = new List<string[]>();
        foreach (string line in drawing.Replace("\r\n", "\n").Split('\n')) {
            var row = new List<string>();
            for (int i = 0; i < line.Length;) {
                int length = Math.Max(1, TerminalCells.NextClusterLength(line.AsSpan(i)));
                string cluster = line.Substring(i, length);
                row.Add(cluster);
                for (int extra = TerminalCells.Measure(cluster); extra > 1; extra--)
                    row.Add("");
                i += length;
            }
            rows.Add([.. row]);
        }
        int height = rows.Count, width = rows.Count == 0 ? 0 : rows.Max(row => row.Length);
        string At(int x, int y) {
            return y >= 0 && y < height && x >= 0 && x < rows[y].Length ? rows[y][x] : " ";
        }

        bool Blank(int x, int y) {
            return At(x, y) is " " or "";
        }

        // ASCII letters and punctuation that double as line glyphs are text when a word touches them.
        bool LineGlyph(int x, int y) {
            string cell = At(x, y);
            if (Glyph(cell).Arms == 0)
                return false;
            bool wordLeft = IsWord(At(x - 1, y)), wordRight = IsWord(At(x + 1, y));
            return cell switch {
                "v" or "o" or "x" or "I" => !wordLeft && !wordRight,
                "." or ":" or "-" or "=" or "^" or "<" or ">" => !(wordLeft && wordRight),
                _ => true,
            };
        }

        // Boxes: four corners joined by borders. A side or bottom is never blank; the top may hold a title with single
        // spaces round its words.
        // An ER mark: a mark glyph with no text beside it (a ring beside a crow's foot, o{, is two marks, not a word).
        bool Mark(int x, int y) {
            return MarkKind(At(x, y)) != '\0' && !Text(At(x - 1, y)) && !Text(At(x + 1, y));
        }

        static bool Text(string cell) {
            return IsWord(cell) && MarkKind(cell) == '\0';
        }

        bool BorderCell(int x, int y) {
            return At(x, y) != " " || (At(x - 1, y) != " " && At(x + 1, y) != " ");
        }

        bool Side(int x, int y) {
            return !Blank(x, y) && (LineGlyph(x, y) || At(x, y) is "*" or "◇" or "<" or ">" or "╱" or "╲");
        }

        bool Bottom(int x, int y) {
            return !Blank(x, y) && (LineGlyph(x, y) || At(x, y) is "*" or "◇");
        }

        var boxes = new List<Rect>();
        var titled = new HashSet<Rect>();
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < rows[y].Length; x++) {
                if (!TopLeft(At(x, y)))
                    continue;
                bool found = false;
                for (int x2 = x + 2; !found && x2 < rows[y].Length && BorderCell(x2 - 1, y); x2++) {
                    if (!TopRight(At(x2, y)) || !Side(x2, y + 1))
                        continue;
                    // A crossing on a side looks like a corner too: try every corner down the side.
                    for (int y2 = y + 2; !found && y2 < height && Side(x, y2 - 1); y2++) {
                        if (!BottomLeft(At(x, y2)) || !BottomRight(At(x2, y2)))
                            continue;
                        bool closed = true;
                        for (int i = y + 1; i < y2 && closed; i++)
                            closed = Side(x2, i);
                        for (int i = x + 1; i < x2 && closed; i++)
                            closed = Bottom(i, y2);
                        // An ER self-loop's marks are no box border.
                        for (int i = x + 1; i < x2 && closed && er; i++)
                            closed = !Mark(i, y) && !Mark(i, y2);
                        if (closed) {
                            var box = new Rect(x, y, x2, y2);
                            boxes.Add(box);
                            for (int i = x + 1; i < x2; i++) {
                                if (IsWord(At(i, y)))
                                    titled.Add(box);
                            }

                            found = true;
                        }
                    }
                }
            }
        }
        // An entity table drawn in ASCII reads as a box over the rule and one under it (and a box per column): one box.
        bool RuleRow(Rect box, int y) {
            if (y <= box.Y || y >= box.Y2 || At(box.X, y) is not ("├" or "+") || At(box.X2, y) is not ("┤" or "+"))
                return false;
            for (int x = box.X + 1; x < box.X2; x++) {
                if (At(x, y) is not ("─" or "┬" or "-" or "+"))
                    return false;
            }

            return true;
        }
        if (er) {
            // The name's box over a row of column boxes that fill its width.
            for (bool merged = true; merged;) {
                merged = false;
                foreach (Rect upper in boxes) {
                    var columns = boxes.Where(lower => lower.Y == upper.Y2 && lower.X >= upper.X && lower.X2 <= upper.X2).OrderBy(lower => lower.X).ToList();
                    bool fills = columns.Count > 0 && columns[0].X == upper.X && columns[^1].X2 == upper.X2 && columns.All(column => column.Y2 == columns[0].Y2)
                        && columns.Zip(columns.Skip(1)).All(pair => pair.First.X2 == pair.Second.X);
                    if (!fills)
                        continue;
                    boxes.Remove(upper);
                    boxes.RemoveAll(columns.Contains);
                    boxes.Add(new(upper.X, upper.Y, upper.X2, columns[0].Y2));
                    merged = true;
                    break;
                }
            }
            boxes.RemoveAll(cell => boxes.Any(table => table.Contains(cell) && cell.Y2 == table.Y2 && RuleRow(table, cell.Y)));
        }
        // A class box drawn in ASCII reads as a box per compartment, each rule a bottom and a top: one box.
        for (bool merged = cls; merged;) {
            merged = false;
            foreach (Rect upper in boxes) {
                int lower = boxes.FindIndex(box => box.X == upper.X && box.X2 == upper.X2 && box.Y == upper.Y2);
                if (lower < 0)
                    continue;
                Rect whole = new(upper.X, upper.Y, upper.X2, boxes[lower].Y2);
                boxes.RemoveAt(lower);
                boxes.Remove(upper);
                boxes.Add(whole);
                merged = true;
                break;
            }
        }
        // Lines that cross a frame close a box with its lower part: keep the frame. A box of lines alone holds nothing.
        boxes.RemoveAll(box => boxes.Any(other => other.X == box.X && other.X2 == box.X2 && other.Y2 == box.Y2 && other.Y < box.Y)
            || (!titled.Contains(box) && !Enumerable.Range(box.Y + 1, box.Y2 - box.Y - 1).Any(y => Enumerable.Range(box.X + 1, box.X2 - box.X - 1).Any(x => !Blank(x, y)))));
        // A box with text on its top border is a group, even an empty one.
        var frames = boxes.Where(box => titled.Contains(box) || boxes.Any(box.Contains)).ToList();
        var nodes = boxes.Where(box => !frames.Contains(box)).ToList();

        var kind = new Kind[width, height];
        int[,] owner = new int[width, height];
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                owner[x, y] = -1;
                kind[x, y] = Blank(x, y) ? Kind.Space : LineGlyph(x, y) ? Kind.Line : Kind.Label;
            }
        }

        var facts = new List<string>();
        Rect? Parent(Rect box) {
            Rect? best = null;
            foreach (Rect frame in frames) {
                if (frame.Contains(box) && (best is not { } b || b.Contains(frame)))
                    best = frame;
            }

            return best;
        }
        bool InChild(Rect box, int x, int y) {
            return boxes.Any(other => box.Contains(other) && other.Holds(x, y));
        }
        // Frame titles: the text on the top border (Mermaid 13), or else on the first row inside (Diagramma).
        var titles = new Dictionary<Rect, string>();
        foreach (Rect frame in frames) {
            var title = new StringBuilder();
            for (int x = frame.X + 1; x < frame.X2; x++) {
                if (kind[x, frame.Y] == Kind.Label)
                    title.Append(At(x, frame.Y));
            }

            if (title.Length == 0) {
                for (int x = frame.X + 1; x < frame.X2; x++) {
                    if (kind[x, frame.Y + 1] == Kind.Label && !InChild(frame, x, frame.Y + 1)) {
                        title.Append(At(x, frame.Y + 1));
                        kind[x, frame.Y + 1] = Kind.Frame;
                    }
                }
            }
            titles[frame] = Squash(title.ToString());
            for (int y = frame.Y; y <= frame.Y2; y++) {
                for (int x = frame.X; x <= frame.X2; x++) {
                    if (frame.OnBorder(x, y))
                        kind[x, y] = Kind.Frame;
                }
            }
        }
        string[] labels = new string[nodes.Count];
        for (int i = 0; i < nodes.Count; i++) {
            Rect node = nodes[i];
            // An entity table's name is above its rule; its rows are below it.
            int rule = node.Y2;
            for (int y = node.Y + 1; (er || cls) && y < node.Y2 && rule == node.Y2; y++) {
                if (RuleRow(node, y))
                    rule = y;
            }

            var label = new StringBuilder();
            for (int y = node.Y; y <= node.Y2; y++) {
                for (int x = node.X; x <= node.X2; x++) {
                    owner[x, y] = i;
                    if (!node.OnBorder(x, y) && !Blank(x, y) && y < rule)
                        label.Append(At(x, y));
                    kind[x, y] = Kind.Node;
                }
            }

            labels[i] = Squash(label.ToString());
            // A class annotation, `«x»` in Unicode and `<<x>>` in ASCII.
            if (cls)
                labels[i] = labels[i].Replace("<<", "«").Replace(">>", "»");
            facts.Add("node " + labels[i]);
            // A class box's members: each line under the name's rule, but the rules between compartments.
            for (int y = rule + 1; cls && y < node.Y2; y++) {
                var member = new StringBuilder();
                for (int x = node.X + 1; x < node.X2 && !RuleRow(node, y); x++)
                    member.Append(At(x, y));
                if (Squash(member.ToString()) is { Length: > 0 } text)
                    facts.Add($"member {labels[i]}: {text}");
            }
            for (int y = rule + 1; !cls && y < node.Y2; y++) {
                var cells = new List<string>();
                var cell = new StringBuilder();
                for (int x = node.X + 1; x < node.X2; x++) {
                    if (At(x, rule) is "┬" or "+") {
                        cells.Add(Squash(cell.ToString()));
                        cell.Clear();
                    }
                    else if (!Blank(x, y)) {
                        cell.Append(At(x, y));
                    }
                }
                cells.Add(Squash(cell.ToString()));
                facts.Add($"row {labels[i]}: {string.Join('|', cells)}");
            }
        }
        foreach (Rect frame in frames)
            facts.Add("group " + titles[frame]);
        for (int i = 0; i < nodes.Count; i++) {
            if (Parent(nodes[i]) is { } parent)
                facts.Add($"in {titles[parent]}: {labels[i]}");
        }

        foreach (Rect frame in frames) {
            if (Parent(frame) is { } parent)
                facts.Add($"in {titles[parent]}: {titles[frame]}");
        }

        // A class relationship's end marks: a mark glyph between the end of a line and a box's border, or for a lollipop between the
        // line and a blank, past which its interface's name is written. Each joins the line only; a lollipop's interface is found later.
        var classMarks = new Dictionary<(int X, int Y), (char Mark, int Arms, int Into)>();
        for (int y = 0; cls && y < height; y++) {
            for (int x = 0; x < width; x++) {
                char letter = ClassMark(At(x, y));
                if (letter == '\0' || kind[x, y] is Kind.Node or Kind.Frame)
                    continue;
                foreach ((int Dx, int Dy, int Arm, int Back) d in Directions) {
                    // d leads into the box (or the interface); the line comes from the other way.
                    int lx = x - d.Dx, ly = y - d.Dy, nx = x + d.Dx, ny = y + d.Dy;
                    if (lx < 0 || ly < 0 || lx >= width || ly >= height || nx < 0 || ny < 0 || nx >= width || ny >= height)
                        continue;
                    bool line = kind[lx, ly] == Kind.Line && (Glyph(At(lx, ly)).Arms & d.Arm) != 0;
                    bool box = kind[nx, ny] == Kind.Node
                        || (letter == 'o' && Blank(nx, ny) && nx + d.Dx >= 0 && ny + d.Dy >= 0 && nx + d.Dx < width && ny + d.Dy < height && kind[nx + d.Dx, ny + d.Dy] == Kind.Label);
                    if (!line || !box)
                        continue;
                    classMarks[(x, y)] = (letter, kind[nx, ny] == Kind.Node ? d.Arm | d.Back : d.Back, d.Arm);
                    kind[x, y] = Kind.Line;
                    break;
                }
            }
        }
        // A multiplicity's dots and star run on from its text (0..*, 1..*).
        for (int y = 0; cls && y < height; y++) {
            for (int x = 1; x < width; x++) {
                if (kind[x - 1, y] == Kind.Label && kind[x, y] == Kind.Line && At(x, y) is "." or "*" && !classMarks.ContainsKey((x, y)))
                    kind[x, y] = Kind.Label;
            }
        }
        // A wide character's second cell, and a space between two words, belong to the label.
        for (int y = 0; y < height; y++) {
            for (int x = 1; x < width; x++) {
                if (kind[x, y] == Kind.Space && kind[x - 1, y] == Kind.Label && (At(x, y).Length == 0 || (x + 1 < width && kind[x + 1, y] == Kind.Label)))
                    kind[x, y] = Kind.Label;
            }
        }

        // Arms. An ASCII '+' turns or crosses toward the lines beside it; four arms cross, so the two ways stay apart.
        int[,] arms = new int[width, height];
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                if (kind[x, y] == Kind.Line)
                    arms[x, y] = Glyph(At(x, y)).Arms;
            }
        }

        foreach (((int x, int y), (_, int markArms, _)) in classMarks)
            arms[x, y] = markArms;
        // ER marks sit on the line: each takes the arms of the lines, marks and tees beside it. A '|' is a bar only across a
        // line, and an '=' only along a vertical one; otherwise they are lines.
        bool[,] mark = new bool[width, height];
        if (er) {
            // A mark drawn over a frame's border is a mark too; a frame's own '|' or '=' is not.
            bool Candidate(int x, int y) {
                return x >= 0 && y >= 0 && x < width && y < height && Mark(x, y)
                && (kind[x, y] is Kind.Line or Kind.Label || (kind[x, y] == Kind.Frame && At(x, y) is not ("|" or "=" or "╪")));
            }

            var found = new List<(int X, int Y, int Arms)>();
            for (int y = 0; y < height; y++) {
                for (int x = 0; x < width; x++) {
                    if (!Candidate(x, y))
                        continue;
                    // A bar or crow's foot lies along its line; it turns only into a line glyph (Mermaid 13 draws a bar on a
                    // turn, └──╪), never into an ASCII '+', which may be another line's corner.
                    int joined = 0, through = 0, axis = At(x, y) switch {
                        "╪" or "=" or "V" or "Λ" or "v" or "^" => Up | Down,
                        "|" or "}" or "{" => Left | Right,
                        _ => 0,
                    };
                    foreach ((int Dx, int Dy, int Arm, int Back) d in Directions) {
                        int nx = x + d.Dx, ny = y + d.Dy;
                        if (nx < 0 || ny < 0 || nx >= width || ny >= height)
                            continue;
                        bool beside = Candidate(nx, ny);
                        // A frame joins a mark at a tee only (where a relationship ends on its group), never along its side.
                        bool tee = kind[nx, ny] != Kind.Frame || Count(Glyph(At(nx, ny)).Arms) >= 3;
                        if (beside || (kind[nx, ny] is Kind.Line or Kind.Node or Kind.Frame && tee && (Glyph(At(nx, ny)).Arms & d.Back) != 0))
                            through |= d.Arm;
                        if (axis != 0 && (d.Arm & axis) == 0 && (beside || At(nx, ny) == "+"))
                            continue;
                        if (beside || (kind[nx, ny] is Kind.Line or Kind.Node or Kind.Frame && tee && (Glyph(At(nx, ny)).Arms & d.Back) != 0))
                            joined |= d.Arm;
                    }
                    string cell = At(x, y);
                    // A line running through a '|' (or an ASCII '=' across) is that line.
                    if (joined == 0 || (cell == "|" && ((joined & (Left | Right)) == 0 || (through & (Up | Down)) == (Up | Down)))
                        || (cell == "=" && ((joined & (Up | Down)) == 0 || (through & (Left | Right)) == (Left | Right)))) {
                        continue;
                    }

                    found.Add((x, y, joined));
                }
            }

            foreach ((int x, int y, int joined) in found) {
                kind[x, y] = Kind.Line;
                arms[x, y] = joined;
                mark[x, y] = true;
            }
        }
        (int X, int Y)? Step(int x, int y, (int Dx, int Dy, int Arm, int Back) d) {
            int nx = x + d.Dx, ny = y + d.Dy;
            while (nx >= 0 && ny >= 0 && nx < width && ny < height && kind[nx, ny] == Kind.Frame) {
                nx += d.Dx;
                ny += d.Dy;
            }
            return nx < 0 || ny < 0 || nx >= width || ny >= height ? null : (nx, ny);
        }
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                if (kind[x, y] != Kind.Line || At(x, y) != "+")
                    continue;
                int resolved = 0;
                foreach ((int Dx, int Dy, int Arm, int Back) d in Directions) {
                    if (Step(x, y, d) is { } n && kind[n.X, n.Y] == Kind.Line && ((mark[n.X, n.Y] ? arms[n.X, n.Y] : Glyph(At(n.X, n.Y)).Arms) & d.Back) != 0)
                        resolved |= d.Arm;
                }

                arms[x, y] = resolved;
            }
        }
        // Two turning '+' side by side, each with three arms, are two corners of two lines: no line has a T.
        static int Count(int arms) {
            return System.Numerics.BitOperations.PopCount((uint)arms);
        }

        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                if (kind[x, y] != Kind.Line || At(x, y) != "+" || Count(arms[x, y]) != 3)
                    continue;
                if (x + 1 < width && At(x + 1, y) == "+" && kind[x + 1, y] == Kind.Line && Count(arms[x + 1, y]) == 3 && (arms[x, y] & Right) != 0) {
                    arms[x, y] &= ~Right;
                    arms[x + 1, y] &= ~Left;
                }
                else if (y + 1 < height && At(x, y + 1) == "+" && kind[x, y + 1] == Kind.Line && Count(arms[x, y + 1]) == 3 && (arms[x, y] & Down) != 0) {
                    arms[x, y] &= ~Down;
                    arms[x, y + 1] &= ~Up;
                }
            }
        }

        // Union-find over lanes: a crossing cell has a horizontal and a vertical lane, any other line cell one, and each
        // label run one.
        int[,,] lane = new int[width, height, 2];
        var sets = new List<int>();
        int NewSet() {
            sets.Add(sets.Count);
            return sets.Count - 1;
        }
        int Find(int a) {
            while (sets[a] != a)
                a = sets[a] = sets[sets[a]];
            return a;
        }
        void Union(int a, int b) {
            sets[Find(a)] = Find(b);
        }

        bool Crossing(int x, int y) {
            return arms[x, y] == All && (Head(At(x, y)) != All || (cls && At(x, y) == "x")) && !mark[x, y];
        }

        int LaneOf(int x, int y, int arm) {
            return Crossing(x, y) && arm is Up or Down ? lane[x, y, 1] : lane[x, y, 0];
        }

        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                if (kind[x, y] == Kind.Line) {
                    lane[x, y, 0] = NewSet();
                    lane[x, y, 1] = Crossing(x, y) ? NewSet() : lane[x, y, 0];
                }
            }
        }
        // Label runs: label cells side by side on a row.
        var runs = new List<(int Y, int X1, int X2, int Set)>();
        int[,] runOf = new int[width, height];
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                runOf[x, y] = -1;
                if (kind[x, y] != Kind.Label)
                    continue;
                if (x > 0 && kind[x - 1, y] == Kind.Label) {
                    runOf[x, y] = runOf[x - 1, y];
                    runs[runOf[x, y]] = runs[runOf[x, y]] with { X2 = x };
                    continue;
                }
                runOf[x, y] = runs.Count;
                runs.Add((y, x, x, NewSet()));
            }
        }

        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                if (kind[x, y] != Kind.Line)
                    continue;
                foreach ((int Dx, int Dy, int Arm, int Back) d in Directions) {
                    if ((arms[x, y] & d.Arm) == 0 || Step(x, y, d) is not { } n)
                        continue;
                    if (kind[n.X, n.Y] == Kind.Line && (arms[n.X, n.Y] & d.Back) != 0)
                        Union(LaneOf(x, y, d.Arm), LaneOf(n.X, n.Y, d.Back));
                    else if (kind[n.X, n.Y] == Kind.Label)
                        Union(LaneOf(x, y, d.Arm), runs[runOf[n.X, n.Y]].Set);
                    else if (kind[n.X, n.Y] == Kind.Space && d.Dy == 0 && n.X + d.Dx >= 0 && n.X + d.Dx < width && kind[n.X + d.Dx, n.Y] == Kind.Label)
                        Union(LaneOf(x, y, d.Arm), runs[runOf[n.X + d.Dx, n.Y]].Set);
                }
                // An ER label one or two blanks beside a line down (Mermaid 13 writes a self-loop's so) is that line's, when no
                // other line is as near it.
                foreach ((int Dx, int Dy, int Arm, int Back) d in Directions) {
                    if (!er || d.Dy != 0 || arms[x, y] != (Up | Down) || Beside(x, y, d.Dx) is not { } run || Beside(d.Dx > 0 ? runs[run].X2 : runs[run].X1, y, d.Dx, run) is not null)
                        continue;
                    Union(LaneOf(x, y, Up), runs[run].Set);
                }
            }
        }
        // The label run one or two blanks from (x, y) toward dx; from a run (except), the line one or two blanks from its end.
        int? Beside(int x, int y, int dx, int except = -1) {
            for (int blanks = 1; blanks <= 2; blanks++) {
                int at = x + ((blanks + 1) * dx);
                if (at < 0 || at >= width || kind[x + (blanks * dx), y] != Kind.Space)
                    return null;
                if (except < 0 && kind[at, y] == Kind.Label)
                    return Alone(runOf[at, y]) ? runOf[at, y] : null;
                if (except >= 0 && kind[at, y] == Kind.Line && arms[at, y] == (Up | Down))
                    return at;
            }
            return null;
        }
        // A label no line runs into: none on the cells above, below or at its ends.
        bool Alone(int run) {
            (int y, int x1, int x2, _) = runs[run];
            bool Line(int x, int row) {
                return x >= 0 && row >= 0 && x < width && row < height && kind[x, row] == Kind.Line;
            }

            for (int x = x1; x <= x2; x++) {
                if (Line(x, y - 1) || Line(x, y + 1))
                    return false;
            }

            return !Line(x1 - 1, y) && !Line(x2 + 1, y);
        }
        // A run right above or below another, overlapping it, is the next line of the same label.
        foreach ((int Y, int X1, int X2, int Set) run in runs) {
            for (int x = run.X1; x <= run.X2; x++) {
                if (run.Y + 1 < height && runOf[x, run.Y + 1] is >= 0 and var below) {
                    Union(run.Set, runs[below].Set);
                    break;
                }
            }
        }

        // Ends: a lane that runs into a node's border.
        var ends = new Dictionary<int, List<(string Node, char Mark)>>();
        var marks = new Dictionary<int, List<string>>();
        var weights = new Dictionary<int, int[]>();
        // A class relationship's ends: its mark, the end cell and the way into the box.
        var classEnds = new Dictionary<int, List<(char Mark, int X, int Y, int Dx, int Dy)>>();
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                if (kind[x, y] != Kind.Line)
                    continue;
                (_, Weight weight) = Glyph(At(x, y));
                if (weight != Weight.None && !Crossing(x, y) && !mark[x, y]) {
                    int set = Find(lane[x, y, 0]);
                    if (!weights.TryGetValue(set, out int[]? counts))
                        weights[set] = counts = new int[4];
                    counts[(int)weight]++;
                }
                foreach ((int Dx, int Dy, int Arm, int Back) d in Directions) {
                    if ((arms[x, y] & d.Arm) == 0 || Step(x, y, d) is not { } n)
                        continue;
                    // An ER relationship can end on a group: a tee on its border with no line going on inside.
                    string? group = er && kind[x + d.Dx, y + d.Dy] == Kind.Frame && (Glyph(At(x + d.Dx, y + d.Dy)).Arms & d.Back) != 0
                        && !(kind[n.X, n.Y] == Kind.Line && (arms[n.X, n.Y] & d.Back) != 0)
                        ? frames.Where(frame => frame.OnBorder(x + d.Dx, y + d.Dy)).Select(frame => titles[frame]).FirstOrDefault() : null;
                    if (kind[n.X, n.Y] != Kind.Node && group is null)
                        continue;
                    // A turning ASCII '+' next to a box is a corner of the line, not its end.
                    if (At(x, y) == "+" && arms[x, y] != d.Arm && Count(arms[x, y]) > 1)
                        continue;
                    int head = Head(At(x, y));
                    char end = !er && (head == d.Arm || head == All) ? EndMark(At(x, y), false) : '\0';
                    int key = Find(LaneOf(x, y, d.Arm));
                    if (!ends.TryGetValue(key, out List<(string Node, char Mark)>? list))
                        ends[key] = list = [];
                    list.Add((group ?? labels[owner[n.X, n.Y]], end));
                    if (cls) {
                        if (!classEnds.TryGetValue(key, out List<(char Mark, int X, int Y, int Dx, int Dy)>? found))
                            classEnds[key] = found = [];
                        found.Add((classMarks.TryGetValue((x, y), out (char Mark, int Arms, int Into) classMark) ? classMark.Mark : '\0', x, y, d.Dx, d.Dy));
                    }
                    if (er) {
                        // The end cell, then the one before it along the line.
                        char first = mark[x, y] ? MarkKind(At(x, y)) : '\0';
                        char second = first != '\0' && x - d.Dx >= 0 && y - d.Dy >= 0 && mark[x - d.Dx, y - d.Dy] ? MarkKind(At(x - d.Dx, y - d.Dy)) : '\0';
                        if (!marks.TryGetValue(key, out List<string>? found))
                            marks[key] = found = [];
                        found.Add((first, second) switch {
                            ('m', 'r') => "}o",
                            ('m', _) => "}|",
                            ('b', 'r') => "|o",
                            ('b', _) => "||",
                            ('p', _) => "◇",
                            _ => "",
                        });
                    }
                }
            }
        }

        var labelText = new Dictionary<int, List<string>>();
        foreach ((int Y, int X1, int X2, int Set) run in runs.OrderBy(run => run.Y).ThenBy(run => run.X1)) {
            int key = Find(run.Set);
            if (!labelText.TryGetValue(key, out List<string>? texts))
                labelText[key] = texts = [];
            var text = new StringBuilder();
            for (int x = run.X1; x <= run.X2; x++)
                text.Append(At(x, run.Y));
            texts.Add(text.ToString());
        }
        // A lollipop's interface: the name past the blank beyond its circle.
        var interfaces = new HashSet<int>();
        foreach (((int x, int y), (char letter, int markArms, int into)) in classMarks) {
            if ((markArms & into) != 0)
                continue;
            (int Dx, int Dy, int Arm, int Back) d = Directions.First(direction => direction.Arm == into);
            int run = runOf[x + (2 * d.Dx), y + (2 * d.Dy)], key = Find(LaneOf(x, y, d.Back)), set = Find(runs[run].Set);
            string name = Squash(string.Concat(labelText[set]));
            if (!ends.TryGetValue(key, out List<(string Node, char Mark)>? list))
                ends[key] = list = [];
            list.Add((name, '\0'));
            if (!classEnds.TryGetValue(key, out List<(char Mark, int X, int Y, int Dx, int Dy)>? found))
                classEnds[key] = found = [];
            found.Add((letter, x, y, d.Dx, d.Dy));
            interfaces.Add(set);
            facts.Add("interface " + name);
        }
        // Each class end's multiplicity: a label that no line runs into, one blank beside the line, as near the end as there is one.
        var multiplicities = new Dictionary<(int Key, int End), string>();
        var taken = new HashSet<int>();
        foreach ((int key, int end, int x, int y, int dx, int dy) in classEnds.SelectMany(pair => pair.Value.Select((end, index) => (pair.Key, index, end.X, end.Y, end.Dx, end.Dy))).OrderBy(end => end.Y).ThenBy(end => end.X).ToList()) {
            for (int k = 0; k <= 8 && !multiplicities.ContainsKey((key, end)); k++) {
                foreach ((int cx, int cy, bool fromLeft) in dx == 0
                    ? new[] { (x + 2, y - (dy * k), true), (x - 2, y - (dy * k), false) }
                    : [(x - (dx * k), y + 2, dx < 0), (x - (dx * k), y - 2, dx < 0)]) {
                    if (cx < 0 || cy < 0 || cx >= width || cy >= height || (runOf[cx, cy] is var run && (run < 0 || !taken.Add(run))))
                        continue;
                    int set = Find(runs[run].Set);
                    if ((fromLeft ? runs[run].X1 : runs[run].X2) != cx || ends.ContainsKey(set) || interfaces.Contains(set)) {
                        taken.Remove(run);
                        continue;
                    }
                    var text = new StringBuilder();
                    for (int i = runs[run].X1; i <= runs[run].X2; i++)
                        text.Append(At(i, runs[run].Y));
                    multiplicities[(key, end)] = text.ToString();
                    break;
                }
            }
        }
        facts.AddRange(keyFacts);
        foreach ((int key, List<(string Node, char Mark)>? list) in ends) {
            char stroke = '-';
            if (weights.TryGetValue(key, out int[]? counts)) {
                stroke = counts[(int)Weight.Thick] > Math.Max(counts[(int)Weight.Solid], counts[(int)Weight.Dotted]) ? '='
                    : counts[(int)Weight.Dotted] > counts[(int)Weight.Solid] ? '.' : '-';
            }

            string label = labelText.TryGetValue(key, out List<string>? texts) ? Squash(string.Concat(texts)) : "";
            // An ER relationship's turns are solid even when the line is dashed.
            if (er && counts is not null && counts[(int)Weight.Dotted] > 0)
                stroke = '.';
            if (er && list.Count == 2) {
                facts.Add(Relationship(list[0].Node, list[1].Node, marks[key][0], marks[key][1], stroke == '.' ? '.' : '-', label));
                continue;
            }
            if (cls && list.Count == 2) {
                List<(char Mark, int X, int Y, int Dx, int Dy)> at = classEnds[key];
                facts.Add(ClassRelationship(list[0].Node, list[1].Node, ClassEnd(at[0].Mark, multiplicities.GetValueOrDefault((key, 0))),
                    ClassEnd(at[1].Mark, multiplicities.GetValueOrDefault((key, 1))), stroke == '.' ? '.' : '-', label));
                continue;
            }
            if (list.Count == 2) {
                facts.Add(Edge(list[0].Node, list[1].Node, list[0].Mark == '\0' ? '\0' : MarkAtStart(list[0].Mark), list[1].Mark, stroke, label));
                continue;
            }
            if (list.Count < 2) {
                facts.Add($"loose end {list[0].Node}");
                continue;
            }
            // A trunk shared by several edges: every unmarked end to every marked one.
            var plain = list.Where(end => end.Mark == '\0').ToList();
            var marked = list.Where(end => end.Mark != '\0').ToList();
            if (plain.Count == 0 || marked.Count == 0) {
                for (int i = 0; i < list.Count; i++) {
                    for (int j = i + 1; j < list.Count; j++)
                        facts.Add(Edge(list[i].Node, list[j].Node, MarkAtStart(list[i].Mark), list[j].Mark, stroke, null));
                }
            }
            else {
                foreach ((string Node, char Mark) from in plain) {
                    foreach ((string Node, char Mark) to in marked)
                        facts.Add(Edge(from.Node, to.Node, '\0', to.Mark, stroke, null));
                }
            }
            if (label.Length > 0)
                facts.Add($"label {label}");
        }
        facts.Sort(StringComparer.Ordinal);
        return facts;

        static char MarkAtStart(char mark) {
            return mark == '>' ? '<' : mark;
        }
    }

    /// <summary>The same facts from Mermaid's model of the diagram, as recorded in the goldens fixture.</summary>
    internal static List<string> FromModel(JsonElement model) {
        var facts = new List<string>();
        foreach (JsonElement node in model.GetProperty("nodes").EnumerateArray()) {
            string label = Squash(node.GetProperty("label").GetString()!);
            facts.Add("node " + label);
            if (node.TryGetProperty("rows", out JsonElement rows)) {
                foreach (JsonElement row in rows.EnumerateArray())
                    facts.Add($"row {label}: {string.Join('|', row.EnumerateArray().Select(cell => Squash(cell.GetString()!)))}");
            }

            if (node.TryGetProperty("parent", out JsonElement parent))
                facts.Add($"in {Squash(parent.GetString()!)}: {label}");
        }
        foreach (JsonElement group in model.GetProperty("groups").EnumerateArray()) {
            string label = Squash(group.GetProperty("label").GetString()!);
            facts.Add("group " + label);
            if (group.TryGetProperty("parent", out JsonElement parent))
                facts.Add($"in {Squash(parent.GetString()!)}: {label}");
        }
        foreach (JsonElement edge in model.GetProperty("edges").EnumerateArray()) {
            string stroke = edge.GetProperty("stroke").GetString()!;
            if (stroke == "invisible")
                continue;
            static char Mark(string end, bool start) {
                return end switch {
                    "arrow_point" => start ? '<' : '>',
                    "arrow_circle" => 'o',
                    "arrow_cross" => 'x',
                    _ => '\0',
                };
            }

            facts.Add(Edge(Squash(edge.GetProperty("from").GetString()!), Squash(edge.GetProperty("to").GetString()!),
                Mark(edge.GetProperty("start").GetString()!, true), Mark(edge.GetProperty("end").GetString()!, false),
                stroke switch { "dotted" => '.', "thick" => '=', _ => '-' }, Squash(edge.GetProperty("label").GetString()!)));
        }
        // A class diagram: its classes' members, its lollipops' interfaces, its relations and the key of the markers they draw.
        foreach (JsonElement node in model.GetProperty("nodes").EnumerateArray()) {
            if (node.TryGetProperty("members", out JsonElement members)) {
                foreach (JsonElement member in members.EnumerateArray())
                    facts.Add($"member {Squash(node.GetProperty("label").GetString()!)}: {Squash(member.GetString()!)}");
            }
        }

        if (model.TryGetProperty("interfaces", out JsonElement interfaces)) {
            foreach (JsonElement name in interfaces.EnumerateArray())
                facts.Add("interface " + Squash(name.GetString()!));
        }

        if (model.TryGetProperty("relations", out JsonElement relations)) {
            var key = new List<string>();
            foreach (JsonElement relation in relations.EnumerateArray()) {
                bool dashed = relation.GetProperty("line").GetString() == "dashed";
                static char Mark(string marker) {
                    return marker switch {
                        "aggregation" => 'O',
                        "composition" => '*',
                        "extension" => 'T',
                        "dependency" => '>',
                        "lollipop" => 'o',
                        _ => '\0',
                    };
                }

                string? Text(string name) {
                    return relation.TryGetProperty(name, out JsonElement text) ? text.GetString() : null;
                }

                string start = relation.GetProperty("start").GetString()!, end = relation.GetProperty("end").GetString()!;
                facts.Add(ClassRelationship(Squash(Text("from")!), Squash(Text("to")!), ClassEnd(Mark(start), Text("startLabel")), ClassEnd(Mark(end), Text("endLabel")),
                    dashed ? '.' : '-', Squash(Text("label") ?? "")));
                // diagram-class's ascii/edges.ts markerKey: each marker once, by the line it is drawn on.
                foreach (string marker in new[] { start, end }) {
                    string? description = marker switch {
                        "aggregation" => "aggregation (whole)",
                        "composition" => "composition (owner)",
                        "lollipop" => "lollipop interface",
                        "extension" => dashed ? "realization" : "inheritance",
                        "dependency" => dashed ? "dependency" : "association",
                        _ => null,
                    };
                    if (description is not null && $"key {(dashed ? '.' : '-')}{Mark(marker)} {description}" is var line && !key.Contains(line))
                        key.Add(line);
                }
            }
            facts.AddRange(key);
        }
        if (model.TryGetProperty("relationships", out JsonElement relationships)) {
            foreach (JsonElement relationship in relationships.EnumerateArray()) {
                facts.Add(Relationship(Squash(relationship.GetProperty("from").GetString()!), Squash(relationship.GetProperty("to").GetString()!),
                    Cardinality(relationship.GetProperty("fromCardinality").GetString()!), Cardinality(relationship.GetProperty("toCardinality").GetString()!),
                    relationship.GetProperty("identifying").GetBoolean() ? '-' : '.', Squash(relationship.GetProperty("label").GetString()!)));
            }
        }

        facts.Sort(StringComparer.Ordinal);
        return facts;
    }

    /// <summary>Multiset difference: <c>-x</c> in <paramref name="expected"/> only, <c>+x</c> in <paramref name="actual"/> only.</summary>
    internal static string[] Compare(IEnumerable<string> expected, IEnumerable<string> actual) {
        var left = expected.ToList();
        var findings = new List<string>();
        foreach (string item in actual) {
            if (!left.Remove(item))
                findings.Add("+" + item);
        }

        findings.AddRange(left.Select(item => "-" + item));
        findings.Sort(StringComparer.Ordinal);
        return [.. findings];
    }
}
