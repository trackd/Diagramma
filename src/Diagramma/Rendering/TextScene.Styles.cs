using System.Buffers;

namespace Diagramma.Rendering;

public sealed partial class TextScene {
    /// <summary>Writes <see cref="ToText()"/> with its colours and decorations, in <see cref="Charset"/>.</summary>
    public void AppendTo<TSink>(TSink builder, TextStyle fallback) where TSink : ITextSink => AppendTo(builder, fallback, Charset);

    /// <summary>Writes the drawing with its colours and decorations in <paramref name="charset"/>.</summary>
    public void AppendTo<TSink>(TSink builder, TextStyle fallback, CellCharset charset) where TSink : ITextSink {
        string cells = ToText(charset);
        // An ASCII drawing laid out apart from the Unicode one need not keep its cells, so the styles are not placed on it.
        if (!HasStyles || (charset == CellCharset.Ascii && AsciiDrawing is not null)) {
            builder.Append(cells, fallback);
            return;
        }
        TextStyle[] rowStyles = ArrayPool<TextStyle>.Shared.Rent(Width);
        try {
            int row = 0;
            int column = 0;
            int start = 0;
            TextStyle previous = fallback;
            ReadOnlySpan<char> text = cells.AsSpan();
            FillRowStyles(0, rowStyles.AsSpan(0, Width), fallback);
            for (int offset = 0; offset < text.Length;) {
                int length = text[offset] == '\n' ? 1 : TerminalCells.NextCellLength(text[offset..]);
                // What takes no cell, such as the end of an isolate after the last column, has the style before it.
                int taken = text[offset] == '\n' ? 0 : TerminalCells.Measure(text.Slice(offset, length));
                TextStyle style = text[offset] == '\n' ? fallback : taken == 0 ? previous : rowStyles[column];
                if (style != previous) {
                    builder.Append(text[start..offset], previous);
                    start = offset;
                    previous = style;
                }
                if (text[offset] == '\n') {
                    row++;
                    column = 0;
                    if (offset + length < text.Length)
                        FillRowStyles(row, rowStyles.AsSpan(0, Width), fallback);
                }
                else {
                    column += taken;
                }
                offset += length;
            }
            builder.Append(text[start..], previous);
        }
        finally {
            ArrayPool<TextStyle>.Shared.Return(rowStyles, clearArray: true);
        }
    }

    internal TextStyle CellStyle(int x, int y, TextStyle fallback) {
        TextStyle result = fallback;
        foreach (ScenePath path in Paths.Span) {
            if (path.Contains(x + 0.5, y + 0.5))
                result = result with { Foreground = SceneStyle.On(result.Foreground, path.Style.Fill, result.Background) };
        }
        foreach (SceneShape shape in Shapes.Span) {
            if (!Contains(shape, x - shape.X, y - shape.Y))
                continue;
            result = ApplyShapeStyle(result, shape.Style, fallback);
        }
        foreach (Sector sector in Sectors.Span) {
            if (x >= sector.X && x < sector.X + sector.Width && y >= sector.Y && y < sector.Y + sector.Height
                && new SectorGeometry(sector).Contains(x, y)) {
                result = result with { Foreground = sector.Color };
            }
        }
        foreach (Area area in Areas.Span) {
            if (!area.Contains(x + 0.5, y + 0.5))
                continue;
            if (area.Outlined)
                result = ApplyShapeStyle(result, area.Style, fallback);
            else if (!area.Style.Fill.IsDefault)
                result = result with { Foreground = SceneStyle.On(result.Foreground, area.Style.Fill, result.Background) };
        }
        foreach (SceneLabel label in Labels.Span) {
            if (y == label.Y && x >= label.X && x < label.X + TerminalCells.Measure(label.Text))
                result = LabelStyle(label.Style, result, fallback);
        }
        return result;
    }

    private void FillRowStyles(int y, Span<TextStyle> styles, TextStyle fallback) {
        styles.Fill(fallback);
        foreach (ScenePath path in Paths.Span)
            path.StyleRow(y, styles);
        foreach (SceneShape shape in Shapes.Span) {
            if (y < shape.Y || y >= shape.Y + shape.Height)
                continue;
            for (int x = shape.X; x < shape.X + shape.Width; x++) {
                if (Contains(shape, x - shape.X, y - shape.Y))
                    styles[x] = ApplyShapeStyle(styles[x], shape.Style, fallback);
            }
        }
        foreach (Sector sector in Sectors.Span) {
            if (y < sector.Y || y >= sector.Y + sector.Height)
                continue;
            var geometry = new SectorGeometry(sector);
            for (int x = sector.X; x < sector.X + sector.Width; x++) {
                if (geometry.Contains(x, y))
                    styles[x] = styles[x] with { Foreground = sector.Color };
            }
        }
        foreach (Area area in Areas.Span) {
            if (y + 0.5 < area.Y || y + 0.5 >= area.Y + area.Height || (area.Style.Fill.IsDefault && !area.Outlined))
                continue;
            int left = Math.Max(0, (int)Math.Floor(area.X));
            int right = Math.Min(Width, (int)Math.Ceiling(area.X + area.Width));
            for (int x = left; x < right; x++) {
                if (area.Contains(x + 0.5, y + 0.5))
                    styles[x] = area.Outlined ? ApplyShapeStyle(styles[x], area.Style, fallback)
                        : styles[x] with { Foreground = SceneStyle.On(styles[x].Foreground, area.Style.Fill, styles[x].Background) };
            }
        }
        foreach (SceneLabel label in Labels.Span) {
            if (label.Y != y)
                continue;
            int end = label.X + TerminalCells.Measure(label.Text);
            for (int x = label.X; x < end; x++)
                styles[x] = LabelStyle(label.Style, styles[x], fallback);
        }
    }

    /// <summary>
    /// A label's cell. A node's label has its box's style: where the box has painted the cell, a translucent fill is there already
    /// and is not mixed in again.
    /// </summary>
    private static TextStyle LabelStyle(SceneStyle style, TextStyle cell, TextStyle fallback) =>
        (style.Fill.Alpha < 255 && cell.Background != fallback.Background ? style with { Fill = default } : style)
            .Resolve(cell with { Foreground = fallback.Foreground, Decoration = fallback.Decoration });

    private static TextStyle ApplyShapeStyle(TextStyle current, SceneStyle style, TextStyle fallback) => current with {
        Background = SceneStyle.On(current.Background, style.Fill, current.Background),
        Foreground = SceneStyle.On(fallback.Foreground, style.Stroke, SceneStyle.On(current.Background, style.Fill, current.Background)),
        Decoration = style.StrokeWidth > 1 ? fallback.Decoration | LabelDecoration.Bold : fallback.Decoration
    };

    private static bool Contains(SceneShape shape, double x, double y, double aspect = 2) {
        if (x < 0 || y < 0 || x > shape.Width - 1 || y > shape.Height - 1)
            return false;
        if (shape.Kind is ShapeKind.RoundedRectangle or ShapeKind.Stadium) {
            double rx = shape.Kind == ShapeKind.Stadium ? Math.Min((shape.Width - 1) / 2.0, (shape.Height - 1) * aspect / 2)
                : Math.Min(1, aspect) / 2;
            double ry = rx / aspect;
            double dx = x < rx ? x - rx : x > shape.Width - 1 - rx ? x - (shape.Width - 1 - rx) : 0;
            double dy = y < ry ? y - ry : y > shape.Height - 1 - ry ? y - (shape.Height - 1 - ry) : 0;
            return (dx * dx / Math.Max(0.001, rx * rx)) + (dy * dy / Math.Max(0.001, ry * ry)) <= 1.001;
        }
        if (shape.Kind == ShapeKind.Cylinder) {
            double ry = Math.Min(0.5, (shape.Height - 1) / 4.0);
            double cy = y < ry ? ry : y > shape.Height - 1 - ry ? shape.Height - 1 - ry : y;
            double rx = (shape.Width - 1) / 2.0;
            double dx = (x - rx) / Math.Max(1, rx);
            double dy = (y - cy) / Math.Max(0.001, ry);
            return (dx * dx) + (dy * dy) <= 1.001;
        }
        if (shape.Kind is ShapeKind.Circle or ShapeKind.DoubleCircle) {
            double rx = (shape.Width - 1) / 2.0;
            double ry = (shape.Height - 1) / 2.0;
            double dx = (x - rx) / Math.Max(1, rx);
            double dy = (y - ry) / Math.Max(1, ry);
            return (dx * dx) + (dy * dy) <= 1.001;
        }
        if (shape.Kind == ShapeKind.Decision) {
            double rx = (shape.Width - 1) / 2.0;
            double ry = (shape.Height - 1) / 2.0;
            return (Math.Abs(x - rx) / Math.Max(1, rx)) + (Math.Abs(y - ry) / Math.Max(1, ry)) <= 1.001;
        }
        Span<(int X, int Y)> vertices = stackalloc (int, int)[6];
        int count = Polygons.GetVertices(shape.Kind, shape.Width, shape.Height, vertices);
        if (count == 0)
            return true;
        bool positive = false;
        bool negative = false;
        for (int i = 0; i < count; i++) {
            (int ax, int ay) = vertices[i];
            (int bx, int by) = vertices[(i + 1) % count];
            double cross = ((bx - ax) * (y - ay)) - ((by - ay) * (x - ax));
            positive |= cross > 0.001;
            negative |= cross < -0.001;
        }
        return !positive || !negative;
    }
}
