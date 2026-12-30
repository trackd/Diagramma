using Diagramma.Rendering;

namespace Diagramma.Layout.Cells;

internal static partial class GraphLayout {
    /// <summary>The columns of an attribute table: type, name, keys and comment.</summary>
    internal const int TableColumns = 4;

    /// <summary>Whether a node is drawn as a table: an entity with attributes.</summary>
    internal static bool IsTable(Node node) => node.Shape == ShapeKind.Entity && node.Table is { Count: > 0 };

    /// <summary>An entity table's name: its label without the attribute rows after it.</summary>
    internal static ReadOnlySpan<char> TableHeader(Node node) {
        ReadOnlySpan<char> label = node.Label;
        int lines = label.Count('\n') + 1 - node.Table!.Count, start = 0;
        if (lines <= 0)
            return [];
        // The name ends at the newline before the first attribute row.
        for (int line = 1; line < lines; line++)
            start += label[start..].IndexOf('\n') + 1;
        int end = label[start..].IndexOf('\n');
        return end < 0 ? label : label[..(start + end)];
    }

    /// <summary>
    /// Lays out an entity table's columns as Mermaid 13's text output does (v12's <c>erBox</c>): each as wide as its widest cell
    /// and a blank each side, shared by every row; the keys or comment column left out when no row fills it; a name wider than the
    /// columns spreads the difference over the columns in use, the remainder to the last. <paramref name="widths"/> gets each
    /// column's width (0 when left out); with <paramref name="box"/> wider than the table, the room left is spread the same way.
    /// Returns the table's own width, borders and dividers included.
    /// </summary>
    internal static int TableWidths(Node node, int headerWidth, Span<int> widths, int box = 0) {
        List<string[]> table = node.Table!;
        for (int column = 0; column < TableColumns; column++) {
            int widest = 0;
            foreach (string[] row in table)
                widest = Math.Max(widest, column < row.Length ? TerminalCells.Measure(row[column]) : 0);
            widths[column] = column < 2 || widest > 0 ? widest + 2 : 0;
        }
        int used = 0, inner = -1;
        foreach (int width in widths[..TableColumns]) {
            used += width > 0 ? 1 : 0;
            inner += width > 0 ? width + 1 : 0;
        }
        Spread(widths, headerWidth + 2 - inner, used);
        int natural = used + 1;
        foreach (int width in widths[..TableColumns])
            natural += width;
        Spread(widths, box - natural, used);
        return natural;

        static void Spread(Span<int> widths, int spare, int used) {
            if (spare <= 0)
                return;
            int share = spare / used, last = 0;
            for (int column = 0; column < TableColumns; column++) {
                if (widths[column] == 0)
                    continue;
                widths[column] += share;
                spare -= share;
                last = column;
            }
            widths[last] += spare;
        }
    }

    /// <summary>The widest line of a table's name.</summary>
    internal static int TableHeaderWidth(Node node) {
        int widest = 0;
        ReadOnlySpan<char> header = TableHeader(node);
        foreach (Range line in header.Split('\n'))
            widest = Math.Max(widest, TerminalCells.Measure(header[line]));
        return widest;
    }
}
