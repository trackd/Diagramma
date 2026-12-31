using System.Numerics;

namespace Diagramma.Rendering;

public sealed partial class TextScene {
    private const int StackPoints = 512;

    /// <summary>
    /// Walks the scene's geometry once and sends it to <paramref name="sink"/> as pixel-space drawing commands, in the
    /// cell rasterizer's paint order: paths, areas, sectors, shape fills, strokes, shape outlines,
    /// arrowheads, then labels. <see cref="RasterOptions.Mode"/> is ignored; cell size, scale, line width, colors and
    /// <see cref="RasterOptions.Labels"/> apply. The high-resolution rasterizer and SVG are both sinks of this walk.
    /// Allocates nothing for scenes whose paths have at most 512 points (longer paths rent from the shared pool).
    /// </summary>
    internal void Draw<TSink>(in RasterSettings options, ref TSink sink) where TSink : IGeometrySink, allows ref struct {
        options.Validate();
        int cellWidth = options.PixelCellWidth;
        int cellHeight = options.PixelCellHeight;
        _ = checked(Width * cellWidth) + checked(Height * cellHeight);
        DrawFrame(ref sink, options, cellWidth, cellHeight);
    }

    private void DrawFrame<TSink>(ref TSink sink, in RasterSettings options, int cellWidth, int cellHeight) where TSink : IGeometrySink, allows ref struct {
        bool clearsToTransparent = options.Labels == RasterLabels.Reserve && options.Background < 0 && !Labels.IsEmpty;
        sink.BeginFrame(new GeometryFrame(Width * cellWidth, Height * cellHeight, options.Background, clearsToTransparent, clearsToTransparent ? ClearedKey(cellWidth, cellHeight) : 0));
        DrawGeometry(ref sink, options, cellWidth, cellHeight);
        DrawLabels(ref sink, options, cellWidth, cellHeight);
        sink.EndFrame();
    }

    /// <summary>A hash of the cells that <see cref="DrawLabels"/> clears (<see cref="GeometryFrame.ClearedKey"/>).</summary>
    private uint ClearedKey(int cellWidth, int cellHeight) {
        uint key = Fnv.Add(Fnv.Add(Fnv.Add(Fnv.Add(Fnv.Start, (uint)Width), (uint)Height), (uint)cellWidth), (uint)cellHeight);
        foreach (SceneLabel label in Labels.Span)
            key = Fnv.Add(Fnv.Add(Fnv.Add(key, (uint)label.X), (uint)label.Y), (uint)TerminalCells.Measure(label.Text));
        return key;
    }

    /// <summary>Label commands: under <see cref="RasterLabels.Reserve"/> every label's cells are cleared first; then every label's text.</summary>
    private void DrawLabels<TSink>(ref TSink sink, in RasterSettings options, int cellWidth, int cellHeight) where TSink : IGeometrySink, allows ref struct {
        ReadOnlySpan<SceneLabel> labels = Labels.Span;
        if (options.Labels == RasterLabels.Reserve) {
            foreach (SceneLabel label in labels) {
                float left = label.X * cellWidth, top = label.Y * cellHeight;
                sink.ClearRectangle(left, top, left + (TerminalCells.Measure(label.Text) * cellWidth), top + cellHeight, options.Background);
            }
        }
        foreach (SceneLabel label in labels) {
            WorkWatch.Check();
            sink.DrawText(new GeometryText {
                Left = label.X * cellWidth,
                Top = label.Y * cellHeight,
                CellWidth = cellWidth,
                CellHeight = cellHeight,
                Cells = TerminalCells.Measure(label.Text),
                Value = label.Text,
                Color = SceneStyle.On(options.Foreground, label.Style.Color, SceneStyle.On(options.Background, label.Style.Fill, options.Background)),
                Fill = SceneStyle.On(-1, label.Style.Fill, options.Background),
                Decoration = label.Style.Decoration ?? LabelDecoration.None,
            });
        }
    }

    private void DrawGeometry<TSink>(ref TSink sink, in RasterSettings options, int cellWidth, int cellHeight) where TSink : IGeometrySink, allows ref struct {
        int foreground = options.Foreground;
        float line = options.LineWidth * options.Scale;
        Span<Vector2> points = stackalloc Vector2[StackPoints];

        foreach (ScenePath path in Paths.Span) {
            ReadOnlySpan<ScenePoint> source = path.Points.Span;
            if (source.IsEmpty)
                continue;
            Vector2[]? rented = source.Length > StackPoints ? ArrayPool<Vector2>.Shared.Rent(source.Length) : null;
            Span<Vector2> projected = rented is null ? points[..source.Length] : rented.AsSpan(0, source.Length);
            for (int i = 0; i < source.Length; i++)
                projected[i] = new Vector2((float)((source[i].X + path.OffsetX) * cellWidth), (float)((source[i].Y + path.OffsetY) * cellHeight));
            if (path.Closed && !path.Style.Fill.IsDefault)
                sink.FillPolygon(projected, Ink(path.Style.Fill));
            if (!path.Style.Stroke.IsDefault)
                sink.StrokePolyline(projected, path.Closed, new GeometryStroke(Ink(path.Style.Stroke), line * (path.Style.StrokeWidth ?? 1), false));
            if (rented is not null)
                ArrayPool<Vector2>.Shared.Return(rented);
        }

        foreach (Area area in Areas.Span) {
            if (area.Width <= 0 || area.Height <= 0)
                continue;
            float left = (float)(area.X * cellWidth), right = (float)((area.X + area.Width) * cellWidth);
            float top = (float)(area.Y * cellHeight), bottom = (float)((area.Y + area.Height) * cellHeight);
            if (!area.Style.Fill.IsDefault)
                sink.FillRectangle(left, top, right, bottom, Ink(area.Style.Fill));
            float stroke = line * (area.Style.StrokeWidth ?? 1);
            float inset = stroke / 2;
            sink.StrokeRoundedRectangle(left + inset, top + inset, right - inset, bottom - inset, 0, new GeometryStroke(Ink(area.Style.Stroke), stroke, false));
        }

        foreach (Sector sector in Sectors.Span) {
            if (sector.SweepAngle <= 0)
                continue;
            float rx = (sector.Width - 1) / 2f * cellWidth;
            float ry = (sector.Height - 1) / 2f * cellHeight;
            float cx = ((sector.X + 0.5f) * cellWidth) + rx;
            float cy = ((sector.Y + 0.5f) * cellHeight) + ry;
            sink.FillSector(new Vector2(cx, cy), new Vector2(rx, ry), sector.StartAngle, sector.SweepAngle, Ink(sector.Color));
        }

        foreach (SceneShape shape in Shapes.Span) {
            WorkWatch.Check();
            if (shape.Style.Fill.IsDefault || shape.Kind is ShapeKind.Actor or ShapeKind.ForkState or ShapeKind.JoinState or ShapeKind.Text)
                continue;
            FillOutline(ref sink, shape, points, cellWidth, cellHeight, Ink(shape.Style.Fill));
        }

        var plain = new GeometryStroke(new RgbaColor(foreground), line, false);
        GeometryStroke dotted = plain with { Dotted = true };
        foreach (SceneStroke stroke in Strokes.Span) {
            GeometryStroke style = stroke.Dotted ? dotted : plain;
            sink.StrokeLine(CellCenter(stroke.X1, stroke.Y1), CellCenter(stroke.X2, stroke.Y2), style);
            Extend(ref sink, stroke.X1, stroke.Y1, style, cellWidth, cellHeight);
            Extend(ref sink, stroke.X2, stroke.Y2, style, cellWidth, cellHeight);
        }

        foreach (SceneShape shape in Shapes.Span) {
            if (shape.Kind == ShapeKind.Text)
                continue;
            RgbaColor ink = Ink(shape.Style.Stroke);
            var stroke = new GeometryStroke(ink, line * (shape.Style.StrokeWidth ?? 1), false);
            float left = CenterX(shape.X), right = CenterX(shape.X + shape.Width - 1);
            float top = CenterY(shape.Y), bottom = CenterY(shape.Y + shape.Height - 1);
            float cx = (left + right) / 2, cy = (top + bottom) / 2;
            switch (shape.Kind) {
                case ShapeKind.ForkState or ShapeKind.JoinState: {
                    float bar = MathF.Max(2, cellHeight / 4f);
                    sink.FillRectangle(left, cy - (bar / 2), right, cy + (bar / 2), ink);
                    break;
                }
                case ShapeKind.Actor: {
                    float shoulders = CenterY(shape.Y + 2), hips = CenterY(shape.Y + 3), feet = CenterY(shape.Y + 4);
                    sink.StrokeLine(new Vector2(cx, shoulders), new Vector2(cx, hips), stroke);
                    sink.StrokeLine(new Vector2(cx - cellWidth, shoulders), new Vector2(cx + cellWidth, shoulders), stroke);
                    sink.StrokeLine(new Vector2(cx, hips), new Vector2(cx - cellWidth, feet), stroke);
                    sink.StrokeLine(new Vector2(cx, hips), new Vector2(cx + cellWidth, feet), stroke);
                    break;
                }
                case ShapeKind.Cylinder: {
                    StrokeOutline(ref sink, shape, points, cellWidth, cellHeight, stroke);
                    // The front rim: the lower half of the top ellipse.
                    float radius = MathF.Min(cellHeight / 2f, (bottom - top) / 4);
                    sink.StrokeArc(new Vector2(cx, top + radius), new Vector2((right - left) / 2, radius), 0, Math.PI, stroke);
                    break;
                }
                default: {
                    StrokeOutline(ref sink, shape, points, cellWidth, cellHeight, stroke);
                    if (shape.Kind == ShapeKind.DoubleCircle) {
                        float inset = Math.Min(cellWidth, cellHeight);
                        sink.StrokeEllipse(new Vector2(cx, cy), new Vector2(MathF.Max(0, ((right - left) / 2) - inset), MathF.Max(0, ((bottom - top) / 2) - inset)), stroke);
                    }
                    else if (shape.Kind == ShapeKind.Subroutine) {
                        float inset = MathF.Min(cellWidth, (right - left) / 3);
                        sink.StrokeLine(new Vector2(left + inset, top), new Vector2(left + inset, bottom), stroke);
                        sink.StrokeLine(new Vector2(right - inset, top), new Vector2(right - inset, bottom), stroke);
                    }
                    else if (shape.Kind is ShapeKind.Class or ShapeKind.Entity && shape.HeaderRows > 0) {
                        float divider = CenterY(shape.Y + shape.HeaderRows + 1);
                        foreach ((int row, int column) in DividersOf(shape)) {
                            if (column < 0)
                                sink.StrokeLine(new Vector2(left, CenterY(row)), new Vector2(right, CenterY(row)), stroke);
                            else
                                sink.StrokeLine(new Vector2(CenterX(column), divider), new Vector2(CenterX(column), bottom), stroke);
                        }
                    }
                    break;
                }
            }
        }

        var head = new RgbaColor(foreground);
        foreach (Arrow arrow in Arrows.Span) {
            (int dx, int dy) = ArrowStep(arrow.Direction);
            float x = CenterX(arrow.X), y = CenterY(arrow.Y);
            float tipX = x + (arrow.AtTip ? 0 : dx * cellWidth);
            float tipY = y + (arrow.AtTip ? 0 : dy * cellHeight);
            float size = MathF.Max(3, Math.Min(cellWidth, cellHeight) * 0.8f);
            float baseX = tipX - (dx * size), baseY = tipY - (dy * size);
            sink.StrokeLine(new Vector2(x, y), new Vector2(baseX, baseY), plain);
            points[0] = new(tipX, tipY);
            points[1] = new(baseX + (dy * size / 2), baseY - (dx * size / 2));
            points[2] = new(baseX - (dy * size / 2), baseY + (dx * size / 2));
            if (arrow.Direction is '▷' or '◁' or '▽' or '△')
                sink.StrokePolyline(points[..3], true, plain);
            else
                sink.FillPolygon(points[..3], head);
        }
        return;

        float CenterX(int column) {
            return Center(column, cellWidth);
        }

        float CenterY(int row) {
            return Center(row, cellHeight);
        }

        Vector2 CellCenter(int column, int row) {
            return new(Center(column, cellWidth), Center(row, cellHeight));
        }

        RgbaColor Ink(TextColor color) {
            return new(color.IsDefault ? foreground : color.Rgb, color.Alpha);
        }
    }

    /// <summary>Row <paramref name="row"/> of the drawing, without its line break; empty past the last.</summary>
    private ReadOnlySpan<char> Row(int row) {
        ReadOnlySpan<char> text = _drawing;
        for (int index = 0; index < row; index++) {
            int next = text.IndexOf('\n');
            if (next < 0)
                return [];
            text = text[(next + 1)..];
        }
        int end = text.IndexOf('\n');
        return end < 0 ? text : text[..end];
    }

    /// <summary>The glyph in cell <paramref name="column"/> of a drawing's row, or a blank past its end or inside a wide grapheme.</summary>
    private static char Glyph(ReadOnlySpan<char> row, int column) {
        int at = TerminalCells.Fit(row, column);
        return at < row.Length && TerminalCells.Measure(row[..at]) == column ? row[at] : ' ';
    }

    /// <summary>Carries a stroke that ends next to a shape on into the shape's border cell.</summary>
    private void Extend<TSink>(ref TSink sink, int column, int row, in GeometryStroke stroke, int cellWidth, int cellHeight) where TSink : IGeometrySink, allows ref struct {
        var here = new Vector2(Center(column, cellWidth), Center(row, cellHeight));
        foreach ((int toColumn, int toRow) in BorderCellsBeside(column, row))
            sink.StrokeLine(here, new Vector2(Center(toColumn, cellWidth), Center(toRow, cellHeight)), stroke);
    }

    /// <summary>The step an arrow's glyph points along, in cells.</summary>
    private static (int Dx, int Dy) ArrowStep(char direction) => (
        direction is '▶' or '►' or '▷' ? 1 : direction is '◀' or '◄' or '◁' ? -1 : 0,
        direction is '▼' or '▽' ? 1 : direction is '▲' or '△' ? -1 : 0);

    /// <summary>The border cells of the shapes a cell lies just outside of: where a stroke that ends in the cell is carried on to.</summary>
    private BorderCells BorderCellsBeside(int column, int row) => new(TextOnly ? default : Shapes.Span, column, row);

    /// <summary>The rules inside a class or entity box that has header rows, as the cell rasterizer and the geometry both draw them.</summary>
    private Dividers DividersOf(in SceneShape shape) => new(this, shape);

    private ref struct BorderCells(ReadOnlySpan<SceneShape> shapes, int column, int row) {
        private readonly ReadOnlySpan<SceneShape> _shapes = shapes;
        private int _next;

        public (int Column, int Row) Current { get; private set; }

        public readonly BorderCells GetEnumerator() => this;

        public bool MoveNext() {
            while (_next < _shapes.Length * 4) {
                ref readonly SceneShape shape = ref _shapes[_next >> 2];
                bool across = column >= shape.X && column < shape.X + shape.Width, down = row >= shape.Y && row < shape.Y + shape.Height;
                if (!across && !down) {
                    _next = (_next | 3) + 1;
                    continue;
                }
                switch (_next++ & 3) {
                    case 0 when across && row == shape.Y - 1:
                        Current = (column, shape.Y);
                        return true;
                    case 1 when across && row == shape.Y + shape.Height:
                        Current = (column, row - 1);
                        return true;
                    case 2 when down && column == shape.X - 1:
                        Current = (shape.X, row);
                        return true;
                    case 3 when down && column == shape.X + shape.Width:
                        Current = (column - 1, row);
                        return true;
                }
            }
            return false;
        }
    }

    /// <summary>A rule across the box at <c>Row</c> when <c>Column</c> is negative, else a column divider from the first rule's row to the bottom.</summary>
    private ref struct Dividers(TextScene scene, SceneShape shape) {
        private readonly int _first = shape.Y + shape.HeaderRows + 1;
        private ReadOnlySpan<char> _rule;
        private int _state, _at;

        public (int Row, int Column) Current { get; private set; }

        public readonly Dividers GetEnumerator() => this;

        public bool MoveNext() {
            if (_state == 0) {
                Current = (_first, -1);
                (_state, _at) = (1, _first + 1);
                return true;
            }
            if (_state == 1) {
                // A class's rule above its methods, where the drawing has one on the box's left border.
                while (shape.Kind == ShapeKind.Class && _at < shape.Y + shape.Height - 1) {
                    int row = _at++;
                    if (Glyph(scene.Row(row), shape.X) is '├' or '┼') {
                        Current = (row, -1);
                        return true;
                    }
                }
                (_state, _at) = (2, shape.X + 1);
                _rule = shape.Kind == ShapeKind.Entity ? scene.Row(_first) : default;
            }
            // An entity table's column dividers, from the rule to the bottom, where the drawing has them.
            while (shape.Kind == ShapeKind.Entity && _at < shape.X + shape.Width - 1) {
                int column = _at++;
                if (Glyph(_rule, column) == '┬') {
                    Current = (_first, column);
                    return true;
                }
            }
            return false;
        }
    }

    /// <summary>A cell's center on a pixel center: the cell rasterizer's X and Y plus half a pixel, so axis-aligned lines stay crisp.</summary>
    private static float Center(int cell, int cellSize) => (cell * cellSize) + (cellSize / 2) + 0.5f;

    /// <summary>The kinds of outline a shape has; <see cref="None"/> for the actor, fork and join bars and text.</summary>
    private enum OutlineKind : byte { None, Polygon, Ellipse, RoundedRectangle }

    /// <summary>
    /// A shape's outline in pixels. Polygons (diamonds, <see cref="Polygons"/>, and cylinders flattened into two half
    /// ellipses) are written into <paramref name="points"/>; ellipses and rounded rectangles come back as their bounds.
    /// </summary>
    private static OutlineKind Outline(SceneShape shape, Span<Vector2> points, int cellWidth, int cellHeight, out int count, out float radius) {
        float left = Center(shape.X, cellWidth), right = Center(shape.X + shape.Width - 1, cellWidth);
        float top = Center(shape.Y, cellHeight), bottom = Center(shape.Y + shape.Height - 1, cellHeight);
        float cx = (left + right) / 2, cy = (top + bottom) / 2;
        float rx = (right - left) / 2, ry = (bottom - top) / 2;
        radius = 0;
        count = 0;
        Span<(int X, int Y)> vertices = stackalloc (int, int)[6];
        int vertexCount = Polygons.GetVertices(shape.Kind, shape.Width, shape.Height, vertices);
        if (vertexCount != 0) {
            for (int i = 0; i < vertexCount; i++)
                points[i] = new(Center(shape.X + vertices[i].X, cellWidth), Center(shape.Y + vertices[i].Y, cellHeight));
            count = vertexCount;
            return OutlineKind.Polygon;
        }
        switch (shape.Kind) {
            case ShapeKind.Decision:
                points[0] = new(cx, top);
                points[1] = new(right, cy);
                points[2] = new(cx, bottom);
                points[3] = new(left, cy);
                count = 4;
                return OutlineKind.Polygon;
            case ShapeKind.Circle or ShapeKind.DoubleCircle or ShapeKind.InitialState or ShapeKind.FinalState:
                return OutlineKind.Ellipse;
            case ShapeKind.Cylinder: {
                float cap = MathF.Min(cellHeight / 2f, ry / 2);
                count = PixelPainter.Arc(points[..(points.Length / 2)], cx, top + cap, rx, cap, Math.PI, Math.PI, false);
                count += PixelPainter.Arc(points[count..], cx, bottom - cap, rx, cap, 0, Math.PI, false);
                return OutlineKind.Polygon;
            }
            case ShapeKind.Actor or ShapeKind.ForkState or ShapeKind.JoinState or ShapeKind.Text:
                return OutlineKind.None;
            default:
                radius = shape.Kind == ShapeKind.RoundedRectangle ? Math.Min(cellWidth, cellHeight) / 2f
                    : shape.Kind == ShapeKind.Stadium ? MathF.Min(rx, ry) : 0;
                return OutlineKind.RoundedRectangle;
        }
    }

    private static void FillOutline<TSink>(ref TSink sink, SceneShape shape, scoped Span<Vector2> points, int cellWidth, int cellHeight, RgbaColor ink)
        where TSink : IGeometrySink, allows ref struct {
        OutlineKind kind = Outline(shape, points, cellWidth, cellHeight, out int count, out float radius);
        GetBounds(shape, cellWidth, cellHeight, out float left, out float top, out float right, out float bottom);
        switch (kind) {
            case OutlineKind.Polygon:
                sink.FillPolygon(points[..count], ink);
                break;
            case OutlineKind.Ellipse:
                sink.FillEllipse(new Vector2((left + right) / 2, (top + bottom) / 2), new Vector2((right - left) / 2, (bottom - top) / 2), ink);
                break;
            case OutlineKind.RoundedRectangle:
                sink.FillRoundedRectangle(left, top, right, bottom, radius, ink);
                break;
        }
    }

    private static void StrokeOutline<TSink>(ref TSink sink, SceneShape shape, scoped Span<Vector2> points, int cellWidth, int cellHeight, in GeometryStroke stroke)
        where TSink : IGeometrySink, allows ref struct {
        OutlineKind kind = Outline(shape, points, cellWidth, cellHeight, out int count, out float radius);
        GetBounds(shape, cellWidth, cellHeight, out float left, out float top, out float right, out float bottom);
        switch (kind) {
            case OutlineKind.Polygon:
                sink.StrokePolyline(points[..count], true, stroke);
                break;
            case OutlineKind.Ellipse:
                sink.StrokeEllipse(new Vector2((left + right) / 2, (top + bottom) / 2), new Vector2((right - left) / 2, (bottom - top) / 2), stroke);
                break;
            case OutlineKind.RoundedRectangle:
                sink.StrokeRoundedRectangle(left, top, right, bottom, radius, stroke);
                break;
        }
    }

    private static void GetBounds(SceneShape shape, int cellWidth, int cellHeight, out float left, out float top, out float right, out float bottom) {
        left = Center(shape.X, cellWidth);
        right = Center(shape.X + shape.Width - 1, cellWidth);
        top = Center(shape.Y, cellHeight);
        bottom = Center(shape.Y + shape.Height - 1, cellHeight);
    }
}
