using static Diagramma.Rendering.Palette;

namespace Diagramma.Mermaid.Diagrams.Quadrant;

/// <summary>
/// The quadrant chart as text, as Mermaid 13 writes it (diagram-quadrant's ascii.ts): the title and the upper end of the y axis
/// over a frame of four boxes, each with its name (<c>Q1</c>–<c>Q4</c> where it has none), the lower end of the y axis and the
/// two ends of the x axis below it, then a numbered key of the points. A point is its key's number in the frame; points that
/// share a cell share a number.
/// </summary>
internal static partial class QuadrantLayout {
    /// <summary>The rows of a quadrant between two rules.</summary>
    private const int QuadrantRows = 5;

    /// <summary>The cell of a point's number and the points written there, in source order.</summary>
    private struct KeyCell {
        internal int X, Y, First, Count;
    }

    private static bool Draw(MermaidDocument document, string? title, string[] quadrants, string xLow, string xHigh, string yLow, string yHigh, bool xArrow, bool yArrow,
        List<(string Label, double X, double Y)> points, List<int> pointRows, Point[] styles, int width, CultureInfo? culture, out TextScene? scene) {
        TextDrops.Accessibility(document);
        // Mermaid's frame: a box wide enough for its widest name and for three keys, half the asked width at most.
        int digits = Digits(Math.Max(1, points.Count)), names = 14;
        for (int i = 0; i < 4; i++) {
            quadrants[i] = OneLine(quadrants[i]);
            names = Math.Max(names, quadrants[i].Length == 0 ? 2 : TerminalCells.Measure(quadrants[i]));
        }
        int halfWidth = Math.Max(digits * 3, Math.Min(names, (width - 3) / 2));
        title = OneLine(title);
        (xLow, xHigh, yLow, yHigh) = (OneLine(xLow), OneLine(xHigh), OneLine(yLow), OneLine(yHigh));
        int top = (title.Length > 0 ? 1 : 0) + (yHigh.Length > 0 ? 1 : 0), middle = top + QuadrantRows + 1, bottom = middle + QuadrantRows + 1;
        // The points of each cell, in the order the cells are first written to.
        var cells = new List<KeyCell>();
        int[] next = new int[points.Count];
        for (int i = 0; i < points.Count; i++) {
            (int x, int y) = Position(points[i].X, points[i].Y);
            next[i] = -1;
            int at = 0;
            while (at < cells.Count && (cells[at].X != x || cells[at].Y != y))
                at++;
            if (at == cells.Count) {
                cells.Add(new KeyCell { X = x, Y = y, First = i, Count = 1 });
                continue;
            }
            int last = cells[at].First;
            while (next[last] >= 0)
                last = next[last];
            next[last] = i;
        }
        // Each coordinate as it was written (Mermaid keeps `0.40` and `0.000`), its decimal mark the host culture's.
        string[] written = new string[points.Count * 2];
        for (int i = 0; i < points.Count; i++) {
            ref QuadrantPointData data = ref document.Data<QuadrantPointData>(pointRows[i]);
            written[i * 2] = DisplayCulture.Marks(document.Text(data.XText).ToString(), culture);
            written[(i * 2) + 1] = DisplayCulture.Marks(document.Text(data.YText).ToString(), culture);
        }
        string ascii = Sketch(true).Write();
        return Sketch(false).Arrange(document, ascii, out scene);

        // Mermaid's position: each half is quantized by itself, so a value beside a boundary stays in its quadrant, and a
        // value on one sits on the rule.
        (int X, int Y) Position(double x, double y) {
            int centre = halfWidth + 1, column = centre, row = middle;
            if (x < 0.5)
                column = 1 + (Round(((halfWidth / digits) - 1) * (x * 2)) * digits);
            else if (x > 0.5)
                column = centre + digits + (Round((((halfWidth + 1 - digits) / digits) - 1) * ((x * 2) - 1)) * digits);
            if (y > 0.5)
                row = Round(top + 2 + ((middle - top - 3) * (2 - (y * 2))));
            else if (y < 0.5)
                row = Round(middle + 2 + ((bottom - middle - 3) * (1 - (y * 2))));
            return (column, row);
        }

        CellSketch Sketch(bool plain) {
            var sketch = new CellSketch(plain);
            int y = 0, centre = halfWidth + 1, right = centre * 2;
            if (title.Length > 0)
                sketch.Text(0, y++, title);
            if (yHigh.Length > 0)
                sketch.Text(0, y, yHigh);
            for (int row = top; row <= bottom; row++) {
                bool rule = row == top || row == middle || row == bottom;
                for (int x = 0; x <= right; x++) {
                    bool post = x == 0 || x == centre || x == right;
                    if (!rule && !post)
                        continue;
                    int arms = (rule && x > 0 ? CellSketch.Arm(CellSketch.Left) : 0) | (rule && x < right ? CellSketch.Arm(CellSketch.Right) : 0)
                        | (post && row > top ? CellSketch.Arm(CellSketch.Up) : 0) | (post && row < bottom ? CellSketch.Arm(CellSketch.Down) : 0);
                    sketch.Put(x, row, CellSketch.GlyphFor(arms, plain));
                }
            }
            Span<char> fallback = ['Q', '0'];
            for (int quadrant = 0; quadrant < 4; quadrant++) {
                // Q1 is top right, Q2 top left, Q3 bottom left, Q4 bottom right. A name wider than its box is written below.
                string name = quadrants[quadrant];
                fallback[1] = (char)('1' + quadrant);
                sketch.Text(quadrant is 0 or 3 ? centre + 1 : 1, (quadrant >= 2 ? middle : top) + 1,
                    name.Length == 0 || TerminalCells.Measure(name) > halfWidth ? fallback : name);
            }
            y = bottom + 1;
            if (yLow.Length > 0)
                Axis(sketch, 0, y++, yLow, yArrow, plain);
            if (xLow.Length > 0 || xHigh.Length > 0) {
                int end = Axis(sketch, 0, y, xLow, xArrow, plain);
                sketch.Text(Math.Max(end + 1, right + 1 - TerminalCells.Measure(xHigh)), y++, xHigh);
            }
            for (int quadrant = 0; quadrant < 4; quadrant++) {
                if (TerminalCells.Measure(quadrants[quadrant]) <= halfWidth)
                    continue;
                fallback[1] = (char)('1' + quadrant);
                sketch.Text(0, y, fallback);
                sketch.Text(4, y++, quadrants[quadrant]);
            }
            y++;
            Buffer16<char> numberBuffer = default;
            Span<char> number = numberBuffer[..10];
            for (int key = 0; key < cells.Count; key++, y++) {
                KeyCell cell = cells[key];
                (key + 1).TryFormat(number, out int length, default, CultureInfo.InvariantCulture);
                // The number takes its first point's colour, in the frame and in the key: its style's, else the chart's.
                var color = TextColor.Of(styles[cell.First].Color ?? ChartColors[cell.First % ChartColors.Length]);
                for (int i = 0; i < length; i++) {
                    sketch.Mark(cell.X + i, cell.Y, number[i], color);
                    sketch.Mark(i, y, number[i], color);
                }
                int x = length + 2;
                for (int point = cell.First; point >= 0; point = next[point]) {
                    // Mermaid 13 writes a cell's points on one line, however long; past the cell path's width they go on
                    // under it, so that many points at one place still draw.
                    if (point != cell.First && x + 3 + Entry(point) > SceneParser.MaxCellColumns) {
                        y++;
                        x = length + 2;
                    }
                    else if (point != cell.First) {
                        x = sketch.Text(x, y, " / ");
                    }

                    x = sketch.Text(x, y, OneLine(points[point].Label));
                    x = sketch.Text(x, y, " (");
                    x = sketch.Text(x, y, written[point * 2]);
                    x = sketch.Text(x, y, ", ");
                    x = sketch.Text(x, y, written[(point * 2) + 1]);
                    x = sketch.Text(x, y, ")");
                }
            }
            return sketch;
        }

        int Entry(int point) {
            return TerminalCells.Measure(OneLine(points[point].Label)) + TerminalCells.Measure(written[point * 2])
            + TerminalCells.Measure(written[(point * 2) + 1]) + 5;
        }
    }

    /// <summary>
    /// An axis end at a cell; the column after it. An arrow written with nothing after it is drawn on the start label: Mermaid's
    /// <c>⟶</c>, and <c>--&gt;</c> where the drawing is ASCII.
    /// </summary>
    private static int Axis(CellSketch sketch, int x, int y, string label, bool arrow, bool plain) {
        if (!arrow)
            return sketch.Text(x, y, label);
        x = label.Length == 0 ? x : sketch.Text(x, y, label) + 1;
        return sketch.Text(x, y, plain ? "-->" : "⟶");
    }

    /// <summary>A label on one row: Mermaid lays these out without wrapping, a line break a space.</summary>
    private static string OneLine(string? label) => string.IsNullOrWhiteSpace(label) ? string.Empty : label.Contains('\n') ? label.Replace('\n', ' ').Trim() : label.Trim();

    /// <summary>JavaScript's <c>Math.round</c>.</summary>
    private static int Round(double value) => (int)Math.Floor(value + 0.5);

    private static int Digits(int value) => value < 10 ? 1 : value < 100 ? 2 : 3;
}
