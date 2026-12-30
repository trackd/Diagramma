namespace Diagramma.Rendering.Scenes;

internal readonly record struct ScenePoint(double X, double Y);

/// <summary>A retained polyline or filled polygon in fractional cell coordinates.</summary>
internal readonly record struct ScenePath(ReadOnlyMemory<ScenePoint> Points, SceneStyle Style, bool Closed = false,
    string? Name = null, string? From = null, string? To = null, double? Value = null) {
    public double OffsetX { get; init; }
    public double OffsetY { get; init; }

    internal (double Top, double Bottom) VerticalBounds() {
        double top = double.PositiveInfinity;
        double bottom = double.NegativeInfinity;
        foreach (ScenePoint point in Points.Span) {
            top = Math.Min(top, point.Y + OffsetY);
            bottom = Math.Max(bottom, point.Y + OffsetY);
        }
        return (top, bottom);
    }

    /// <summary>
    /// Where the row at <paramref name="y"/> crosses the outline, in order. Returns how many crossings there are: when that is
    /// more than <paramref name="intersections"/> holds, nothing in it is meaningful and the caller asks again with room.
    /// </summary>
    private int Intersections(double y, Span<double> intersections) {
        ReadOnlySpan<ScenePoint> points = Points.Span;
        if (!Closed || points.Length < 3)
            return 0;
        int count = 0;
        ScenePoint previous = points[^1];
        y -= OffsetY;
        foreach (ScenePoint point in points) {
            if ((previous.Y <= y && point.Y > y) || (point.Y <= y && previous.Y > y)) {
                if (count < intersections.Length)
                    intersections[count] = previous.X + ((y - previous.Y) / (point.Y - previous.Y) * (point.X - previous.X)) + OffsetX;
                count++;
            }
            previous = point;
        }
        if (count <= intersections.Length)
            intersections[..count].Sort();
        return count;
    }

    /// <summary>
    /// The crossings of one row after another, on the caller's scratch while a row has no more than it holds (256 wherever it
    /// is used), and on one rented buffer past that. <see cref="Dispose"/> returns the buffer.
    /// </summary>
    internal ref struct Crossings(Span<double> scratch) {
        private readonly Span<double> _scratch = scratch;
        private double[]? _rented;

        /// <summary>The row's crossings in order; valid until the next call.</summary>
        public ReadOnlySpan<double> Of(in ScenePath path, double y) {
            Span<double> room = _rented ?? _scratch;
            int count = path.Intersections(y, room);
            if (count > room.Length) {
                // The old one goes back first: two rents of a size are never held together.
                if (_rented is not null)
                    ArrayPool<double>.Shared.Return(_rented);
                _rented = null;
                room = _rented = ArrayPool<double>.Shared.Rent(count);
                count = path.Intersections(y, room);
            }
            return room[..count];
        }

        public void Dispose() {
            if (_rented is not null)
                ArrayPool<double>.Shared.Return(_rented);
            _rented = null;
        }
    }

    internal bool Contains(double x, double y) {
        if (Style.Fill.IsDefault)
            return false;
        Buffer256<double> scratch = default;
        var crossings = new Crossings(scratch);
        try {
            ReadOnlySpan<double> intersections = crossings.Of(this, y);
            for (int i = 0; i + 1 < intersections.Length; i += 2) {
                if (x >= intersections[i] && x < intersections[i + 1])
                    return true;
            }
            return false;
        }
        finally {
            crossings.Dispose();
        }
    }

    internal void PaintCells(Span<CellCanvas.CellSlot> cells, int width, int height) {
        Buffer256<double> scratch = default;
        var crossings = new Crossings(scratch);
        try {
            (double top, double bottom) = VerticalBounds();
            int firstRow = Math.Clamp((int)Math.Floor(top), 0, height);
            int lastRow = Math.Clamp((int)Math.Ceiling(bottom), firstRow, height);
            for (int y = firstRow; y < lastRow && !Style.Fill.IsDefault; y++) {
                ReadOnlySpan<double> intersections = crossings.Of(this, y + 0.5);
                for (int i = 0; i + 1 < intersections.Length; i += 2) {
                    int left = Math.Clamp((int)Math.Ceiling(intersections[i] - 0.5), 0, width);
                    int right = Math.Clamp((int)Math.Ceiling(intersections[i + 1] - 0.5), left, width);
                    foreach (ref CellCanvas.CellSlot cell in cells.Slice((y * width) + left, right - left))
                        cell.Glyph = '█';
                }
            }
        }
        finally {
            crossings.Dispose();
        }
        if (Style.Stroke.IsDefault)
            return;
        ReadOnlySpan<ScenePoint> points = Points.Span;
        int segments = Closed ? points.Length : points.Length - 1;
        for (int i = 0; i < segments; i++) {
            ScenePoint a = points[i];
            ScenePoint b = points[(i + 1) % points.Length];
            int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y)) * 2));
            for (int step = 0; step <= steps; step++) {
                int x = (int)Math.Floor(a.X + ((b.X - a.X) * step / steps) + OffsetX);
                int y = (int)Math.Floor(a.Y + ((b.Y - a.Y) * step / steps) + OffsetY);
                if ((uint)x < width && (uint)y < height)
                    cells[(y * width) + x].Glyph = '•';
            }
        }
    }

    private void FillRow(int y, Span<TextStyle> styles) {
        Buffer256<double> scratch = default;
        var crossings = new Crossings(scratch);
        try {
            ReadOnlySpan<double> intersections = crossings.Of(this, y + 0.5);
            for (int i = 0; i + 1 < intersections.Length; i += 2) {
                int left = Math.Clamp((int)Math.Ceiling(intersections[i] - 0.5), 0, styles.Length);
                int right = Math.Clamp((int)Math.Ceiling(intersections[i + 1] - 0.5), left, styles.Length);
                for (int x = left; x < right; x++)
                    styles[x] = styles[x] with { Foreground = SceneStyle.On(styles[x].Foreground, Style.Fill, styles[x].Background) };
            }
        }
        finally {
            crossings.Dispose();
        }
    }

    internal void StyleRow(int y, Span<TextStyle> styles) {
        if (!Style.Fill.IsDefault)
            FillRow(y, styles);
        if (Style.Stroke.IsDefault)
            return;
        ReadOnlySpan<ScenePoint> points = Points.Span;
        int segments = Closed ? points.Length : points.Length - 1;
        for (int i = 0; i < segments; i++) {
            ScenePoint a = points[i];
            ScenePoint b = points[(i + 1) % points.Length];
            if (y < Math.Floor(Math.Min(a.Y, b.Y) + OffsetY) || y > Math.Floor(Math.Max(a.Y, b.Y) + OffsetY))
                continue;
            int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y)) * 2));
            for (int step = 0; step <= steps; step++) {
                int py = (int)Math.Floor(a.Y + ((b.Y - a.Y) * step / steps) + OffsetY);
                int x = (int)Math.Floor(a.X + ((b.X - a.X) * step / steps) + OffsetX);
                if (py == y && (uint)x < styles.Length)
                    styles[x] = styles[x] with { Foreground = SceneStyle.On(styles[x].Foreground, Style.Stroke, styles[x].Background) };
            }
        }
    }
}
