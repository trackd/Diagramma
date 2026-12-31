using System.Numerics;

namespace Diagramma.Rendering.Painting;

/// <summary>
/// The high-resolution rasterizer as an <see cref="IGeometrySink"/>: flattens curves into a scratch buffer and draws
/// with <see cref="PixelPainter"/>. Translucent labels use a pooled compositing buffer.
/// </summary>
internal ref struct PixelSink : IGeometrySink {
    private PixelPainter _painter;
    private readonly Span<Vector2> _points;
    private readonly bool _bake;
    private readonly int _background;

    /// <param name="painter">The target.</param>
    /// <param name="points">Curve scratch; its length decides the flattening, so it is always 512 points.</param>
    /// <param name="bake">Draw labels with the embedded outline font.</param>
    /// <param name="background">RGB background, or -1, painted behind baked labels without a fill.</param>
    internal PixelSink(PixelPainter painter, Span<Vector2> points, bool bake, int background) {
        _painter = painter;
        _points = points;
        _bake = bake;
        _background = background;
    }

    /// <summary>The next stroke runs from the gradient's one color to its other, left to right.</summary>
    internal void OutlineWith(in GeometryGradient gradient) => _painter.SetGradient(gradient);

    // What is under the open group, with its place and what it keeps of its shapes.
    private byte[]? _under;
    private int _groupLeft, _groupTop, _groupRight, _groupBottom;
    private byte _groupShare;

    /// <summary>The shapes from here to <see cref="CloseGroup"/>, all between these corners, are faded as one picture.</summary>
    internal void OpenGroup(Vector2 min, Vector2 max, byte share) {
        if (!_painter.Inside(min, max, out _groupLeft, out _groupTop, out _groupRight, out _groupBottom))
            return;
        _under = ArrayPool<byte>.Shared.Rent(4 * (_groupRight - _groupLeft) * (_groupBottom - _groupTop));
        _groupShare = share;
        _painter.Keep(_groupLeft, _groupTop, _groupRight, _groupBottom, _under);
    }

    internal void CloseGroup() {
        if (_under is null)
            return;
        _painter.Fade(_groupLeft, _groupTop, _groupRight, _groupBottom, _under, _groupShare);
        ArrayPool<byte>.Shared.Return(_under);
        _under = null;
    }

    /// <inheritdoc cref="PixelPainter.Cover"/>
    internal void Cover(int left, int top, int right, int bottom) => _painter.Cover(left, top, right, bottom);

    public readonly bool SupportsGradientFills => true;
    public readonly bool SupportsMultiplyBlend => true;
    public readonly bool SupportsImages => true;

    public void DrawImage(in GeometryImage image, Vector2 min, Vector2 max) => _painter.Image(image, min, max);

    public readonly void BeginFrame(in GeometryFrame frame) {
    }

    public readonly void EndFrame() {
    }

    public void FillRectangle(float left, float top, float right, float bottom, RgbaColor ink) {
        _painter.SetInk(ink);
        _painter.FillRectangle(left, top, right, bottom);
    }

    public void FillPolygon(scoped ReadOnlySpan<Vector2> points, RgbaColor ink) {
        _painter.SetInk(ink);
        _painter.FillPolygon(points);
    }

    public readonly void FillGradientPolygon(scoped ReadOnlySpan<Vector2> points, in GeometryGradient gradient) =>
        _painter.FillPolygon(points, gradient);

    public void FillMultiplyPolygon(scoped ReadOnlySpan<Vector2> points, RgbaColor ink) {
        _painter.SetInk(ink);
        _painter.FillPolygon(points, multiply: true);
    }

    public readonly void FillMultiplyGradientPolygon(scoped ReadOnlySpan<Vector2> points, in GeometryGradient gradient) =>
        _painter.FillPolygon(points, gradient, multiply: true);

    public void FillEllipse(Vector2 center, Vector2 radii, RgbaColor ink) {
        int count = PixelPainter.Arc(_points, center.X, center.Y, radii.X, radii.Y, 0, Math.Tau, false);
        FillPolygon(_points[..count], ink);
    }

    public void FillRoundedRectangle(float left, float top, float right, float bottom, float radius, RgbaColor ink) {
        int count = RoundedRectangle(left, top, right, bottom, radius);
        FillPolygon(_points[..count], ink);
    }

    public void FillSector(Vector2 center, Vector2 radii, double start, double sweep, RgbaColor ink) {
        // As the SVG writer: an arc whose ends are one point is the whole ellipse.
        bool full = ArcSweep.IsWholeTurn(radii, sweep);
        int count = PixelPainter.Arc(_points, center.X, center.Y, radii.X, radii.Y, start, full ? Math.Tau : sweep, !full);
        FillPolygon(_points[..count], ink);
    }

    public void StrokeLine(Vector2 start, Vector2 finish, in GeometryStroke stroke) {
        _painter.SetInk(stroke.Ink);
        if (stroke.Ends is not { } ends || !stroke.IsCut || !_painter.StrokeJoined([start, finish], false, stroke.Width, stroke.Join, ends))
            _painter.StrokeSegment(start.X, start.Y, finish.X, finish.Y, stroke.Width, stroke.Dotted, stroke.Pattern);
        _painter.ClearGradient();
    }

    public void StrokePolyline(scoped ReadOnlySpan<Vector2> points, bool closed, in GeometryStroke stroke) {
        _painter.SetInk(stroke.Ink);
        if (!stroke.IsCut || (stroke.Ends is null && !HasCorner(points, closed)) || !_painter.StrokeJoined(points, closed, stroke.Width, stroke.Join, stroke.Ends ?? StrokeCap.Round))
            _painter.StrokePolyline(points, closed, stroke.Width, stroke.Dotted, stroke.Pattern, stroke.Join);
        _painter.ClearGradient();
    }

    /// <summary>Whether two runs meet at more than the slight turn between the runs of a flattened curve, where any join looks the same.</summary>
    private static bool HasCorner(scoped ReadOnlySpan<Vector2> points, bool closed) {
        if (points.Length < 3)
            return false;
        Vector2 previous = points[0], before = closed ? previous - points[^1] : default;
        for (int i = 1; i <= points.Length; i++) {
            if (i == points.Length && !closed)
                break;
            Vector2 point = points[i < points.Length ? i : 0], along = point - previous;
            float length = along.LengthSquared();
            // Points on top of each other have no direction; the run before them goes on.
            if (length < 1e-8f)
                continue;
            float dot = Vector2.Dot(before, along);
            // The cosine of the turn is under 0.98, compared without its square roots.
            if (before != default && (dot <= 0 || dot * dot < 0.9604f * length * before.LengthSquared()))
                return true;
            (previous, before) = (point, along);
        }
        return false;
    }

    public void StrokeBezier(scoped ReadOnlySpan<Vector2> points, in GeometryStroke stroke) {
        // A wide line with corners of its own shows each step of a tight bend at its outer side.
        float wide = (stroke.IsCut || stroke.Dotted) && stroke.Width > 8 ? stroke.Width : 0;
        int count = 1;
        for (int i = 1; i + 2 < points.Length; i += 3)
            count += Steps(points.Slice(i - 1, 4), wide);
        if (count == 1)
            return;
        // The whole route is one stroke, so it is flattened before anything is drawn.
        Vector2[]? rented = count > _points.Length ? ArrayPool<Vector2>.Shared.Rent(count) : null;
        Span<Vector2> flat = rented ?? _points;
        flat[0] = points[0];
        int written = 1;
        for (int i = 1; i + 2 < points.Length; i += 3) {
            ReadOnlySpan<Vector2> curve = points.Slice(i - 1, 4);
            int steps = Steps(curve, wide);
            for (int step = 1; step <= steps; step++) {
                flat[written++] = Between.Cubic(curve[0], curve[1], curve[2], curve[3], step / (float)steps);
            }
        }
        StrokePolyline(flat[..written], false, stroke);
        if (rented is not null)
            ArrayPool<Vector2>.Shared.Return(rented);
    }

    /// <summary>The straight runs for a curve: one to four pixels, and for a line <paramref name="wide"/> pixels wide as many as keep its outer side within a fifth of a pixel.</summary>
    private static int Steps(scoped ReadOnlySpan<Vector2> curve, float wide) {
        Vector2 first = curve[1] - curve[0], middle = curve[2] - curve[1], last = curve[3] - curve[2];
        int steps = (int)MathF.Ceiling((first.Length() + middle.Length() + last.Length()) / 4);
        if (wide > 0)
            steps = Math.Max(steps, (int)MathF.Ceiling((Turn(first, middle) + Turn(middle, last)) * MathF.Sqrt(wide / 2)));
        return Math.Clamp(steps, 1, 512);

        static float Turn(Vector2 before, Vector2 after) {
            return MathF.Abs(Angle.Atan2((before.X * after.Y) - (before.Y * after.X), Vector2.Dot(before, after)));
        }
    }

    public void StrokeEllipse(Vector2 center, Vector2 radii, in GeometryStroke stroke) {
        // An SVG ellipse without a radius is not drawn, outline included.
        if (radii.X <= 0 || radii.Y <= 0)
            return;
        int count = PixelPainter.Arc(_points, center.X, center.Y, radii.X, radii.Y, 0, Math.Tau, false);
        StrokePolyline(_points[..count], true, stroke);
    }

    public void StrokeRoundedRectangle(float left, float top, float right, float bottom, float radius, in GeometryStroke stroke) {
        // An SVG rect without a width or a height is not drawn, outline included.
        if (left == right || top == bottom)
            return;
        if (stroke.Dotted) {
            // Dashes are counted from where an SVG rect's outline starts, clockwise from its top left as the SVG writes it.
            (left, right) = (MathF.Min(left, right), MathF.Max(left, right));
            (top, bottom) = (MathF.Min(top, bottom), MathF.Max(top, bottom));
        }
        int count = RoundedRectangle(left, top, right, bottom, radius);
        if (stroke.Dotted && radius > 0) {
            // The outline is written from the top right corner and ends where the top side begins: that point goes first.
            Span<Vector2> outline = _points[..count];
            outline[..^1].CopyTo(outline[1..]);
            outline[0] = StrokeDashes.RectangleStart(left, top, MathF.Min(radius, (right - left) / 2));
        }
        StrokePolyline(_points[..count], true, stroke);
    }

    public void StrokeArc(Vector2 center, Vector2 radii, double start, double sweep, in GeometryStroke stroke) {
        int count = PixelPainter.Arc(_points, center.X, center.Y, radii.X, radii.Y, start, sweep, false);
        StrokePolyline(_points[..count], false, stroke);
    }

    public readonly void ClearRectangle(float left, float top, float right, float bottom, int background) =>
        _painter.Clear((int)left, (int)top, (int)right, (int)bottom, background < 0 ? 0 : RgbaRaster.Pack(background));

    public void DrawText(in GeometryText text) {
        if (!_bake)
            return;
        int left = (int)text.Left, top = (int)text.Top, cellWidth = (int)text.CellWidth, cellHeight = (int)text.CellHeight;
        // Terminal text paints its cell background: the label's fill, else the image background.
        int behind = text.Fill >= 0 ? text.Fill : _background;
        _painter.Clear(left, top, left + (text.Cells * cellWidth), top + cellHeight, behind < 0 ? 0 : RgbaRaster.Pack(behind));
        _painter.SetInk(new RgbaColor(text.Color));
        float size = GeometryText.FontSize(cellWidth, cellHeight);
        ReadOnlySpan<char> value = text.Value;
        char[]? rented = null;
        if (value.Contains('\t')) {
            // The SVG keeps this text's white space, where a tab shows as a space.
            // Pooled, not on the stack: the painter is passed by reference and may not take what lives here.
            Span<char> shown = rented = ArrayPool<char>.Shared.Rent(value.Length);
            value = shown[..Shown(value, true, shown)];
        }
        OutlineFont.DrawCells(ref _painter, value, left, top + (cellHeight / 2f), size, cellWidth, text.Decoration);
        if (rented is not null)
            ArrayPool<char>.Shared.Return(rented);
    }

    /// <summary>
    /// A text with tabs as a browser shows it in an SVG text element, written into <paramref name="shown"/> (as long as the
    /// text at least); returns its length. With <paramref name="preserved"/> white space (<c>xml:space="preserve"</c>) each tab
    /// is a space. Without, white space collapses: a run with a tab in it is one space, and none at either end.
    /// </summary>
    private static int Shown(ReadOnlySpan<char> value, bool preserved, Span<char> shown) {
        int length = 0;
        foreach (char c in value) {
            if (c is not ('\t' or ' '))
                shown[length++] = c;
            else if (preserved || (length > 0 && shown[length - 1] != ' '))
                shown[length++] = ' ';
        }
        return preserved || length == 0 || shown[length - 1] != ' ' ? length : length - 1;
    }

    /// <summary>Whether the SVG writer keeps a label's white space: it does when the label starts or ends with a space or has two in a row.</summary>
    private static bool KeepsSpaces(string value) => value.StartsWith(' ') || value.EndsWith(' ') || value.Contains("  ", StringComparison.Ordinal);

    /// <summary>Bakes a pixel-placed label using its host face or the embedded font.</summary>
    public void DrawLabel(in GeometryLabel label) {
        // Out of the clip, with room for slants and letters that reach out of their line.
        (Vector2 min, Vector2 max) = label.InkBounds();
        if (string.IsNullOrEmpty(label.Value) || _painter.Misses(min.X, min.Y, max.X, max.Y))
            return;
        if (label.Color.Alpha == 0)
            return;
        if (label.FontFace is { } face and not FontFile) {
            DrawHostLabel(label, face, min, max);
            return;
        }
        if (!label.Color.IsOpaque) {
            DrawTranslucentLabel(label, min, max);
            return;
        }
        _painter.SetInk(label.Color);
        PointRotation? rotation = label.Rotation == 0 ? null : new PointRotation(label.Rotation, new(label.X, label.Y));
        ReadOnlySpan<char> value = label.Value;
        char[]? rented = null;
        if (value.Contains('\t')) {
            // A tab is white space to the SVG's text element: what a browser shows of it is drawn.
            // Pooled, not on the stack: the painter is passed by reference and may not take what lives here.
            Span<char> shown = rented = ArrayPool<char>.Shared.Rent(value.Length);
            value = shown[..Shown(value, KeepsSpaces(label.Value), shown)];
        }
        int cells;
        if (label.FontFace is FontFile file)
            file.DrawLine(ref _painter, value, label, rotation);
        else if (label.FontFamily != LabelFont.MonospaceFamily)
            OutlineFont.DrawLine(ref _painter, value, label.Left, label.Y, label.FontSize, label.Width, label.Decoration, rotation, label.LetterSpacing);
        else if ((cells = TerminalCells.Measure(label.Value)) > 0)
            OutlineFont.DrawCells(ref _painter, value, label.Left, label.Y, label.FontSize, label.Width / cells, label.Decoration, rotation);
        if (rented is not null)
            ArrayPool<char>.Shared.Return(rented);
    }

    private void DrawHostLabel(in GeometryLabel label, ILabelFontFace face, Vector2 min, Vector2 max) {
        if (!LabelBox(min, max, out int left, out int top, out int width, out int height))
            return;
        int length = checked(width * height);
        byte[] coverage = ArrayPool<byte>.Shared.Rent(length);
        try {
            Span<byte> mask = coverage.AsSpan(0, length);
            mask.Clear();
            face.Rasterize(label with { X = label.X - left, Y = label.Y - top, Color = label.Color.Rgb }, mask, width, height);
            BlendLabel(label, mask, 1, left, top, width, height);
        }
        finally {
            ArrayPool<byte>.Shared.Return(coverage);
        }
    }

    private void DrawTranslucentLabel(in GeometryLabel label, Vector2 min, Vector2 max) {
        if (!LabelBox(min, max, out int left, out int top, out int width, out int height))
            return;
        int length = checked(width * height * 4);
        byte[] pixels = ArrayPool<byte>.Shared.Rent(length);
        float[] coverage = ArrayPool<float>.Shared.Rent(width + 2);
        try {
            pixels.AsSpan(0, length).Clear();
            var target = new PixelPainter(pixels.AsSpan(0, length), width, height, coverage);
            var sink = new PixelSink(target, _points, false, -1);
            sink.DrawLabel(label with { X = label.X - left, Y = label.Y - top, Color = label.Color.Rgb });
            // The alpha channel of what was drawn is the label's coverage.
            BlendLabel(label, pixels.AsSpan(3, length - 3), 4, left, top, width, height);
        }
        finally {
            ArrayPool<byte>.Shared.Return(pixels);
            ArrayPool<float>.Shared.Return(coverage);
        }
    }

    /// <summary>The pixels a label may touch: its ink bounds and two more each way, inside the image. False when that is nothing.</summary>
    private readonly bool LabelBox(Vector2 min, Vector2 max, out int left, out int top, out int width, out int height) {
        left = (int)Math.Clamp(MathF.Floor(min.X) - 2, 0, _painter.Width);
        top = (int)Math.Clamp(MathF.Floor(min.Y) - 2, 0, _painter.Height);
        int right = (int)Math.Clamp(MathF.Ceiling(max.X) + 2, 0, _painter.Width);
        int bottom = (int)Math.Clamp(MathF.Ceiling(max.Y) + 2, 0, _painter.Height);
        (width, height) = (right - left, bottom - top);
        return width > 0 && height > 0;
    }

    /// <summary>Blends a label's color through its coverage, one byte for each pixel of the box, <paramref name="step"/> bytes apart.</summary>
    private void BlendLabel(in GeometryLabel label, ReadOnlySpan<byte> coverage, int step, int left, int top, int width, int height) {
        _painter.SetInk(label.Color);
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++)
                _painter.Blend(left + x, top + y, coverage[((y * width) + x) * step] / 255f);
        }
    }

    /// <summary>
    /// Writes a rounded rectangle's outline (four quarter arcs, or four corners at radius 0) into the scratch. A radius over
    /// half a side is brought down to it on that axis, as SVG does with <c>rx</c> and <c>ry</c>, so the corners never cross.
    /// </summary>
    private readonly int RoundedRectangle(float left, float top, float right, float bottom, float radius) {
        Span<Vector2> points = _points;
        if (radius <= 0) {
            points[0] = new(left, top);
            points[1] = new(right, top);
            points[2] = new(right, bottom);
            points[3] = new(left, bottom);
            return 4;
        }
        float rx = MathF.Min(radius, MathF.Abs(right - left) / 2), ry = MathF.Min(radius, MathF.Abs(bottom - top) / 2);
        int quarter = points.Length / 4;
        int count = PixelPainter.Arc(points[..quarter], right - rx, top + ry, rx, ry, -Math.PI / 2, Math.PI / 2, false);
        count += PixelPainter.Arc(points.Slice(count, quarter), right - rx, bottom - ry, rx, ry, 0, Math.PI / 2, false);
        count += PixelPainter.Arc(points.Slice(count, quarter), left + rx, bottom - ry, rx, ry, Math.PI / 2, Math.PI / 2, false);
        count += PixelPainter.Arc(points.Slice(count, quarter), left + rx, top + ry, rx, ry, Math.PI, Math.PI / 2, false);
        return count;
    }
}
