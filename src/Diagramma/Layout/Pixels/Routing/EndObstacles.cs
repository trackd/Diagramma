using System.Numerics;

namespace Diagramma.Layout.Pixels.Routing;

/// <summary>
/// What a label at the end of a link keeps clear of: the boxes, the links' own labels, in a class diagram the lines, and the end
/// labels placed before it. Past a few, they are in a grid of cells, so that a place looks at what is near it and not at the whole
/// drawing. The storage is kept from one drawing to the next.
/// </summary>
internal sealed class EndObstacles {
    // Fewer are looked at one by one: laying the cells out costs more.
    private const int Few = 64;
    // What a line keeps from a label, and a box.
    private const float LineRoom = 2, BoxRoom = 1;

    private enum Kind : byte { Line, Box, Label }

    /// <summary>A stretch of line from A to B; or a box or a label around A, half as large as B.</summary>
    private readonly record struct Item(Kind Kind, Vector2 A, Vector2 B);

    private readonly List<Item> _items = [];
    private readonly C4SpatialGrid _grid = new();
    private Vector2 _shift;
    private bool _cells;

    /// <summary>Whether this drawing's lines, boxes and labels are in.</summary>
    internal bool Filled { get; private set; }

    /// <summary>Empties it for the next drawing.</summary>
    internal void Clear() {
        _items.Clear();
        (Filled, _cells) = (false, false);
    }

    internal void AddLine(Vector2 from, Vector2 to) => _items.Add(new(Kind.Line, from, to));

    /// <summary>A box where the layout has it: the drawing's shift is added as it is looked at.</summary>
    internal void AddBox(Vector2 center, Vector2 half) => _items.Add(new(Kind.Box, center, half));

    /// <summary>A label where it is drawn; also after <see cref="Fill"/>.</summary>
    internal void AddLabel(Vector2 center, Vector2 half) {
        _items.Add(new(Kind.Label, center, half));
        if (_cells)
            Put(_items.Count - 1);
        else if (Filled && _items.Count > Few)
            LayCells();
    }

    /// <summary>Everything but the end labels to come is in; the drawing is shifted by <paramref name="shift"/>.</summary>
    internal void Fill(Vector2 shift) {
        (Filled, _shift) = (true, shift);
        if (_items.Count > Few)
            LayCells();
    }

    private void LayCells() {
        Vector2 low = new(float.PositiveInfinity), high = new(float.NegativeInfinity);
        foreach (ref readonly Item item in System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_items)) {
            Vector2 at = item.Kind == Kind.Box ? item.A + _shift : item.A;
            (low, high) = (Vector2.Min(low, at), Vector2.Max(high, at));
        }
        var extent = Vector2.Max(high - low, Vector2.One);
        _grid.Reset(low, high, MathF.Max(16, MathF.Sqrt(extent.X * extent.Y / _items.Count)), _items.Count);
        _cells = true;
        for (int i = 0; i < _items.Count; i++)
            Put(i);
    }

    private void Put(int index) {
        Item item = _items[index];
        if (item.Kind == Kind.Line) {
            _grid.Stretch(index, item.A, item.B);
            return;
        }
        Vector2 at = item.Kind == Kind.Box ? item.A + _shift : item.A, half = item.Kind == Kind.Box ? item.B + new Vector2(BoxRoom) : item.B;
        _grid.Box(index, at - half, at + half);
    }

    /// <summary>Whether a label of half size <paramref name="half"/> at <paramref name="center"/> is clear of all of them.</summary>
    internal bool IsClear(Vector2 center, Vector2 half) {
        Vector2 min = center - half - new Vector2(LineRoom), max = center + half + new Vector2(LineRoom);
        ReadOnlySpan<Item> items = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_items);
        if (_cells) {
            foreach (int index in _grid.Over(min, max)) {
                if (Meets(items[index], center, half, min, max))
                    return false;
            }

            return true;
        }
        foreach (ref readonly Item item in items) {
            if (Meets(item, center, half, min, max))
                return false;
        }

        return true;
    }

    private bool Meets(in Item item, Vector2 center, Vector2 half, Vector2 min, Vector2 max) => item.Kind switch {
        Kind.Line => PixelRoutes.Meets(item.A, item.B, min, max),
        Kind.Box => MathF.Abs(center.X - item.A.X - _shift.X) < half.X + item.B.X + BoxRoom
            && MathF.Abs(center.Y - item.A.Y - _shift.Y) < half.Y + item.B.Y + BoxRoom,
        _ => MathF.Abs(center.X - item.A.X) < half.X + item.B.X && MathF.Abs(center.Y - item.A.Y) < half.Y + item.B.Y,
    };
}
