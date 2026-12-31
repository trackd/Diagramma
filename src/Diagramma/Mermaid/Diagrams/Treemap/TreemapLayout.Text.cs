using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;
using static Diagramma.Rendering.Palette;
using Node = Diagramma.Layout.Cells.GraphLayout.Node;

namespace Diagramma.Mermaid.Diagrams.Treemap;

/// <summary>
/// The text drawing, as Mermaid 13's (packages/diagram-treemap/src/ascii.ts): its tiling in pixels, placed in 54 by 16 cells. A tile
/// with room for its name and value has them inside; another is numbered, and listed below the drawing after the sections it is in.
/// </summary>
internal static partial class TreemapLayout {
    private const int PlotColumns = 54, PlotRows = 16;
    /// <summary>A section's padding and its header band, in the tiling's pixels (layout/metrics.ts).</summary>
    private const double SectionPad = 10, HeaderPad = 35;

    private static bool Draw(MermaidDocument document, string? title, List<Node> nodes, List<Entry> entries, int firstRoot, int width, CultureInfo culture, out TextScene? scene) {
        scene = null;
        int count = nodes.Count;
        TreemapConfiguration.TreemapMetrics geometry = TreemapConfiguration.TreemapGeometry(document);
        bool showValues = geometry.ShowValues ?? true;
        TreemapValueFormat format = geometry.ValueFormat ?? TreemapValueFormat.Default;
        double inner = (geometry.Padding ?? 10) / 2d;
        int[] first = new int[count];
        int[] next = new int[count];
        double[] totals = new double[count];
        var areas = new Area[count];
        var cells = new TreemapTiling.Cell[count];
        int root = -1;
        Array.Fill(first, -1);
        Array.Fill(next, -1);
        for (int i = count - 1; i >= 0; i--) {
            totals[i] = entries[i].Total;
            ref int head = ref root;
            if (entries[i].Parent >= 0)
                head = ref first[entries[i].Parent];
            next[i] = head;
            head = i;
        }
        // Leaves take their section's colour, so a section reads as one.
        for (int i = 0, sections = 0; i < count; i++) {
            int parent = entries[i].Parent;
            cells[i] = new(first[i] >= 0 || parent < 0 ? sections++ : cells[parent].X0, 0, 0, 0);
            SceneStyle style = nodes[i].Style;
            if (style.Stroke.IsDefault)
                style = style with { Stroke = TextColor.Of(Behind(nodes, entries, i) is { IsDefault: false } fill ? PixelChart.Contrast(fill.Rgb) : ChartColors[(int)cells[i].X0 % ChartColors.Length]) };
            areas[i] = new(0, 0, 0, 0, nodes[i].Id, nodes[i].Label, entries[i].Total, style, parent) { Outlined = true };
        }
        root = TreemapTiling.Sort(root, first, next, totals);

        int columns = Math.Min(width, PlotColumns), keyColumns = MermaidLimits.TextColumns(width);
        bool drawn = false;
        // The labels in the tiles, and the rows of the list with the length of the number each starts with.
        var labels = new List<SceneLabel>();
        var keys = new List<(string Text, int Number, SceneStyle Style)>();
        var wrapped = new List<string>();
        var path = new StringBuilder();
        int numbered = 0;
        double canvasWidth = geometry.NodeWidth is { } w and > 0 ? w * 10d : geometry.NodeWidth is 0 ? 960 : 1000,
            canvasHeight = geometry.NodeHeight is { } h and > 0 ? h * 10d : geometry.NodeHeight is 0 ? 500 : 400;
        if (!Group(root, firstRoot, new TreemapTiling.Cell(0, 0, canvasWidth, canvasHeight).Inset(SectionPad - inner, HeaderPad - inner, SectionPad - inner, SectionPad - inner), 0, 0, columns, PlotRows))
            return false;

        int rows = drawn ? PlotRows : 0, height = Math.Max(1, rows + keys.Count), across = drawn ? columns : 1;
        foreach ((string text, _, _) in keys)
            across = Math.Max(across, TerminalCells.Measure(text));
        if (!MermaidLimits.FitsText(across, height))
            return false;
        var canvas = new CellCanvas(across, height);
        foreach (Area area in areas) {
            canvas.Area(area, paint: false);
            if (area.Width >= 2 && area.Height >= 2)
                Box(canvas, (int)area.X, (int)area.Y, (int)area.Width, (int)area.Height);
        }
        foreach (SceneLabel label in labels)
            canvas.Label(label.X, label.Y, label.Text, label.Style);
        for (int i = 0; i < keys.Count; i++) {
            (string text, int number, SceneStyle style) = keys[i];
            canvas.Label(0, rows + i, text[..number], style);
            canvas.Label(number, rows + i, text[number..]);
        }
        return canvas.TryBuild(out string built) && SceneComposer.Caption(canvas.Scene(document.SourceMemory, built), title, width, out scene);

        // Tiles a run of siblings in pixels, then puts what they cover together in these cells.
        bool Group(int from, int written, TreemapTiling.Cell room, int x, int y, int wide, int high) {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            TreemapTiling.Squarify(from, next, totals, room, cells);
            double x0 = double.PositiveInfinity, y0 = x0, x1 = double.NegativeInfinity, y1 = x1;
            for (int item = from; item >= 0; item = next[item]) {
                cells[item] = cells[item].Inset(inner);
                x0 = Math.Min(x0, Round(cells[item].X0));
                y0 = Math.Min(y0, Round(cells[item].Y0));
                x1 = Math.Max(x1, Round(cells[item].X1));
                y1 = Math.Max(y1, Round(cells[item].Y1));
            }
            double spanX = x1 > x0 ? x1 - x0 : 1, spanY = y1 > y0 ? y1 - y0 : 1;
            // Numbered in the order they are written, not by size.
            for (int item = written; item >= 0; item = entries[item].Next) {
                TreemapTiling.Cell cell = cells[item];
                int left = Across(cell.X0), top = Down(cell.Y0), tileWidth = Across(cell.X1) - left, tileHeight = Down(cell.Y1) - top;
                areas[item] = areas[item] with { X = left, Y = top, Width = tileWidth, Height = tileHeight };
                drawn |= tileWidth >= 2 && tileHeight >= 2;
                string name = CellText.Clean(nodes[item].Label.Replace('\n', ' '));
                if (!Name(item, name, left, top, tileWidth, tileHeight))
                    return false;
                if (first[item] < 0)
                    continue;
                int before = path.Length;
                path.Append(name).Append(" / ");
                if (!Group(first[item], entries[item].First, cell.Inset(SectionPad - inner, HeaderPad - inner, SectionPad - inner, SectionPad - inner),
                    left + 1, top + 2, Math.Max(0, tileWidth - 2), Math.Max(0, tileHeight - 3))) {
                    return false;
                }

                path.Length = before;
            }
            return true;

            int Across(double value) {
                return x + (int)Round((Round(value) - x0) / spanX * wide);
            }

            int Down(double value) {
                return y + (int)Round((Round(value) - y0) / spanY * high);
            }
        }

        // Writes an item's name and value in its tile, or its number there and all of it in the list.
        bool Name(int item, string name, int x, int y, int tileWidth, int tileHeight) {
            // An item without a value is its name alone, as in Mermaid 13's text; a written 0 stays, which Mermaid 13 leaves out.
            string text = showValues && (totals[item] > 0 || entries[item].Value is not null) ? name + "  " + format.Format(totals[item], culture) : name;
            // With neither there is nothing to say of it.
            if (string.IsNullOrWhiteSpace(text))
                return true;
            SceneStyle own = nodes[item].Style;
            TextColor behind = Behind(nodes, entries, item);
            var style = new SceneStyle {
                Fill = behind,
                Color = !own.Color.IsDefault ? own.Color : behind.IsDefault ? default : TextColor.Of(PixelChart.Contrast(behind.Rgb)),
                Decoration = own.Decorate(first[item] >= 0 ? LabelDecoration.Bold : LabelDecoration.None)
            };
            if (tileWidth >= 2 && tileHeight >= 3 && TerminalCells.Measure(text) <= tileWidth - 2) {
                labels.Add(new(x + 1, y + 1, text, style));
                return true;
            }
            string number = (++numbered).ToString(CultureInfo.InvariantCulture);
            if (tileWidth >= number.Length + 2 && tileHeight >= 3)
                labels.Add(new(x + 1, y + 1, number, style));
            wrapped.Clear();
            int indent = number.Length + 2;
            if (!Wrap(string.Concat(path.ToString(), text), keyColumns - indent, wrapped) || keys.Count + wrapped.Count > MermaidLimits.TextLimits.Rows)
                return false;
            // A number stands in the colours of its tile.
            SceneStyle mark = behind.IsDefault ? new() { Color = areas[item].Style.Stroke } : style;
            for (int i = 0; i < wrapped.Count; i++)
                keys.Add((i == 0 ? number + "  " + wrapped[0] : new string(' ', indent) + wrapped[i], i == 0 ? number.Length : 0, mark));
            return true;
        }

        // JavaScript's `Math.round`.
        static double Round(double value) {
            return Math.Floor(value + 0.5);
        }
    }

    /// <summary>The fill a tile stands on: its own, or that of the nearest section around it with one, or none. One less than half opaque doesn't count.</summary>
    private static TextColor Behind(List<Node> nodes, List<Entry> entries, int item) {
        for (; item >= 0; item = entries[item].Parent) {
            TextColor fill = nodes[item].Style.Fill;
            if (!fill.IsDefault && fill.Alpha >= 128)
                return fill;
        }
        return default;
    }

    private static void Box(CellCanvas canvas, int x, int y, int width, int height) {
        int right = x + width - 1, bottom = y + height - 1;
        for (int column = x + 1; column < right; column++) {
            canvas.Put(column, y, '─');
            canvas.Put(column, bottom, '─');
        }
        for (int row = y + 1; row < bottom; row++) {
            canvas.Put(x, row, '│');
            canvas.Put(right, row, '│');
        }
        canvas.Put(x, y, '┌');
        canvas.Put(right, y, '┐');
        canvas.Put(x, bottom, '└');
        canvas.Put(right, bottom, '┘');
    }
}
