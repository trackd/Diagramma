using System.Buffers;
using System.Numerics;

namespace Diagramma.Text.Fonts;

/// <summary>
/// Where the points of a glyph go: what a step to the right and a step up of one unit become, and where the zero point is. It is written out because the
/// runtime's matrices round otherwise on some processors.
/// </summary>
internal readonly record struct Placement(Vector2 Right, Vector2 Up, Vector2 Origin) {
    internal Vector2 Step(Vector2 by) => (Right * by.X) + (Up * by.Y);

    internal Vector2 this[Vector2 point] => Step(point) + Origin;

    /// <summary>This one first, then the other.</summary>
    internal Placement Then(in Placement outer) => new(outer.Step(Right), outer.Step(Up), outer[Origin]);
}

/// <summary>
/// Takes a glyph's outline in font units and keeps it as straight edges (x1, y1, x2, y2) in pixels, for
/// <see cref="Rendering.Painting.PixelPainter.FillEdges"/>. Its memory is rented, and grows for a glyph that needs more.
/// </summary>
internal struct GlyphPen() : IDisposable {
    /// <summary>More edges than any real glyph has: what comes after them in a broken font is left out.</summary>
    private const int MaxEdges = 1 << 16;

    private Vector4[] _edges = ArrayPool<Vector4>.Shared.Rent(256);
    private int _count;
    private int _steps;
    private Vector2 _start, _at;
    private bool _open;

    /// <summary>Font units to pixels.</summary>
    public Placement Placement { get; set; }

    public readonly Span<Vector4> Edges => _edges.AsSpan(0, _count);

    /// <summary>Begins a glyph at a size in pixels, which says how many edges a curve gets.</summary>
    public void Begin(in Placement placement, float size) {
        (Placement, _count, _open) = (placement, 0, false);
        _steps = Math.Clamp((int)(size / 12) + 1, 2, 6);
    }

    public void MoveTo(Vector2 point) {
        Close();
        (_start, _at, _open) = (point, point, true);
    }

    public void LineTo(Vector2 point) {
        Edge(_at, point);
        _at = point;
    }

    public void QuadraticTo(Vector2 control, Vector2 end) {
        Vector2 start = _at;
        for (int step = 1; step <= _steps; step++) {
            float t = step / (float)_steps, u = 1 - t;
            LineTo(step == _steps ? end : (u * u * start) + (2 * u * t * control) + (t * t * end));
        }
    }

    public void CubicTo(Vector2 first, Vector2 second, Vector2 end) {
        Vector2 start = _at;
        for (int step = 1; step <= _steps; step++) {
            float t = step / (float)_steps, u = 1 - t;
            LineTo(step == _steps ? end : (u * u * u * start) + (3 * u * u * t * first) + (3 * u * t * t * second) + (t * t * t * end));
        }
    }

    public void Close() {
        if (_open && _at != _start)
            Edge(_at, _start);
        _open = false;
    }

    private void Edge(Vector2 from, Vector2 to) {
        if (_count == _edges.Length && !Grow())
            return;
        (from, to) = (Placement[from], Placement[to]);
        _edges[_count++] = new(from.X, from.Y, to.X, to.Y);
    }

    private bool Grow() {
        if (_count >= MaxEdges)
            return false;
        Vector4[] larger = ArrayPool<Vector4>.Shared.Rent(_count * 2);
        _edges.AsSpan(0, _count).CopyTo(larger);
        Dispose();
        _edges = larger;
        return true;
    }

    public void Dispose() {
        ArrayPool<Vector4>.Shared.Return(_edges);
        _edges = [];
    }
}
