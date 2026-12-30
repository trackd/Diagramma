using System.Buffers;
using System.Numerics;

namespace Diagramma.Layout.Pixels.Routing;

/// <summary>
/// Rectangles by where they lie, so that those near a place are found without a look at all of them: a tree of
/// <see cref="Fan"/> children a node, packed by the rectangles' middles. A rectangle that moves leaves the tree for a smaller one
/// of moved rectangles; those are packed together as they grow, each into one at least as large as it was, so that a move costs
/// no more than a few packings of its rectangle.
/// </summary>
internal sealed class RectTree : IDisposable {
    private const int Fan = 8;

    // The leaves in packed order, then each level of nodes over them, the root last.
    private (Vector2 Min, Vector2 Max)[] _nodes;
    private Vector2[] _sizes;
    private int[] _items, _slots;
    private readonly int _count, _levels;

    // The trees of moved rectangles, larger ones first; the last moves, in none yet; and, for the first tree, where each
    // rectangle is by now: in the tree of this number, 0 for the first, or -1 for among the last moves.
    private List<RectTree>? _moved;
    private List<int>? _last;
    private (Vector2 Min, Vector2 Max)[] _current = [];
    private int[] _ids = [];
    private const int MostLast = 16;
    private readonly LevelStarts _starts;

    [System.Runtime.CompilerServices.InlineArray(12)]
    private struct LevelStarts {
        private int _first;
    }

    /// <summary>Packs rectangles by where they lie.</summary>
    /// <param name="places">By rectangle, the place it is packed by.</param>
    /// <param name="rects">The rectangles; one with Min past Max is nowhere yet.</param>
    /// <param name="sizes">By rectangle, a size to pass over the small ones by; empty for none.</param>
    internal RectTree(ReadOnlySpan<Vector2> places, ReadOnlySpan<(Vector2 Min, Vector2 Max)> rects, ReadOnlySpan<Vector2> sizes) {
        WorkWatch.Check();
        _count = rects.Length;
        int total = _count;
        _levels = 1;
        for (int width = _count; width > 1; _levels++) {
            width = (width + Fan - 1) / Fan;
            _starts[_levels] = total;
            total += width;
        }
        _starts[_levels] = total;
        _nodes = ArrayPool<(Vector2, Vector2)>.Shared.Rent(Math.Max(1, total));
        _sizes = sizes.IsEmpty ? [] : ArrayPool<Vector2>.Shared.Rent(Math.Max(1, total));
        _items = ArrayPool<int>.Shared.Rent(Math.Max(1, _count));
        _slots = ArrayPool<int>.Shared.Rent(Math.Max(1, _count));
        float[] keys = ArrayPool<float>.Shared.Rent(Math.Max(1, _count));
        Span<int> items = _items.AsSpan(0, _count);
        for (int i = 0; i < _count; i++)
            (items[i], keys[i]) = (i, places[i].X);
        // Columns by X, each then by Y.
        keys.AsSpan(0, _count).Sort(items);
        int column = Math.Max(Fan, Fan * (int)MathF.Ceiling(MathF.Sqrt(_count / (float)Fan)));
        for (int start = 0; start < _count; start += column) {
            Span<int> part = items.Slice(start, Math.Min(column, _count - start));
            for (int i = 0; i < part.Length; i++)
                keys[i] = places[part[i]].Y;
            keys.AsSpan(0, part.Length).Sort(part);
        }
        ArrayPool<float>.Shared.Return(keys);
        for (int slot = 0; slot < _count; slot++) {
            _slots[items[slot]] = slot;
            _nodes[slot] = rects[items[slot]];
            if (_sizes.Length > 0)
                _sizes[slot] = sizes[items[slot]];
        }
        for (int level = 1; level < _levels; level++) {
            for (int node = _starts[level]; node < _starts[level + 1]; node++) {
                int first = _starts[level - 1] + ((node - _starts[level]) * Fan), last = Math.Min(first + Fan, _starts[level]);
                (Vector2 min, Vector2 max) = _nodes[first];
                for (int child = first + 1; child < last; child++)
                    (min, max) = (Vector2.Min(min, _nodes[child].Min), Vector2.Max(max, _nodes[child].Max));
                _nodes[node] = (min, max);
                if (_sizes.Length == 0)
                    continue;
                Vector2 size = _sizes[first];
                for (int child = first + 1; child < last; child++)
                    size = Vector2.Max(size, _sizes[child]);
                _sizes[node] = size;
            }
        }
    }

    /// <summary>Moves a rectangle.</summary>
    internal void Set(int item, Vector2 min, Vector2 max) {
        if (_last is null) {
            (_last, _moved) = (new(MostLast), []);
            _current = ArrayPool<(Vector2, Vector2)>.Shared.Rent(_count);
            for (int i = 0; i < _count; i++)
                _current[i] = _nodes[_slots[i]];
        }
        _current[item] = (min, max);
        if (_last.Contains(item))
            return;
        TakeOut(item);
        foreach (RectTree tree in _moved!)
            if (tree._ids.AsSpan(0, tree._count).IndexOf(item) is var at and >= 0)
                tree.TakeOut(at);
        _last.Add(item);
        if (_last.Count < MostLast)
            return;
        List<int> items = [.. _last];
        _last.Clear();
        while (_moved.Count > 0 && _moved[^1]._count <= items.Count) {
            RectTree tree = _moved[^1];
            for (int i = 0; i < tree._count; i++)
                if (tree._nodes[tree._slots[i]] != Nowhere)
                    items.Add(tree._ids[i]);
            tree.Dispose();
            _moved.RemoveAt(_moved.Count - 1);
        }
        var rects = new (Vector2 Min, Vector2 Max)[items.Count];
        var places = new Vector2[items.Count];
        Vector2[] sizes = _sizes.Length > 0 ? new Vector2[items.Count] : [];
        for (int i = 0; i < rects.Length; i++) {
            rects[i] = _current[items[i]];
            places[i] = (rects[i].Min + rects[i].Max) / 2;
            if (sizes.Length > 0)
                sizes[i] = Size(items[i]);
        }
        _moved.Add(new RectTree(places, rects, sizes) { _ids = [.. items] });
    }

    private static readonly (Vector2 Min, Vector2 Max) Nowhere = (new(float.PositiveInfinity), new(float.NegativeInfinity));

    // The nodes over it shrink to what is left in them.
    private void TakeOut(int item) {
        int slot = _slots[item];
        if (_nodes[slot] == Nowhere)
            return;
        _nodes[slot] = Nowhere;
        for (int level = 1; level < _levels; level++) {
            slot /= Fan;
            int first = _starts[level - 1] + (slot * Fan), last = Math.Min(first + Fan, _starts[level]);
            (Vector2 min, Vector2 max) = Nowhere;
            for (int child = first; child < last; child++)
                (min, max) = (Vector2.Min(min, _nodes[child].Min), Vector2.Max(max, _nodes[child].Max));
            _nodes[_starts[level] + slot] = (min, max);
        }
    }

    internal (Vector2 Min, Vector2 Max) Rect(int item) => _last is null ? _nodes[_slots[item]] : _current[item];

    internal Vector2 Size(int item) => _sizes[_slots[item]];

    /// <summary>
    /// The rectangles, or lines as rectangles without breadth, that reach into the one from <paramref name="min"/> to
    /// <paramref name="max"/>. One that only touches it does not: a whole row of links may lie along its edge.
    /// </summary>
    internal Walk Near(Vector2 min, Vector2 max) => new(this, min, max);

    public void Dispose() {
        if (_nodes.Length == 0)
            return;
        ArrayPool<(Vector2, Vector2)>.Shared.Return(_nodes);
        if (_sizes.Length > 0)
            ArrayPool<Vector2>.Shared.Return(_sizes);
        ArrayPool<int>.Shared.Return(_items);
        ArrayPool<int>.Shared.Return(_slots);
        if (_current.Length > 0)
            ArrayPool<(Vector2, Vector2)>.Shared.Return(_current);
        foreach (RectTree tree in _moved ?? [])
            tree.Dispose();
        (_nodes, _sizes, _items, _slots, _current, _moved, _last) = ([], [], [], [], [], null, null);
    }

    /// <summary>Goes over the rectangles near a place, one step at a time.</summary>
    internal struct Walk {
        private readonly RectTree _first;
        private readonly Vector2 _min, _max;
        private RectTree _tree;
        private int _level, _node, _next;

        internal Walk(RectTree tree, Vector2 min, Vector2 max) {
            (_first, _tree, _min, _max) = (tree, tree, min, max);
            (_level, _node) = (tree._levels - 1, tree._count == 0 ? -1 : 0);
        }

        /// <summary>The next rectangle, or -1 past the last. <paramref name="tests"/> goes up by the nodes looked at.</summary>
        /// <param name="tests">The work so far.</param>
        /// <param name="wider">Passes over the rectangles whose size is no larger than this either way; negative for none.</param>
        internal int Next(ref int tests, Vector2 wider) {
            while (true) {
                int found = InTree(ref tests, wider);
                if (found >= 0)
                    return _tree == _first ? found : _tree._ids[found];
                // Then the trees of moved rectangles, then the last moves.
                if (_first._moved is not { } moved)
                    return -1;
                if (_next < moved.Count) {
                    _tree = moved[_next++];
                    (_level, _node) = (_tree._levels - 1, 0);
                    continue;
                }
                List<int> last = _first._last!;
                while (_next < moved.Count + last.Count) {
                    int item = last[_next++ - moved.Count];
                    tests++;
                    if (Meets(in _first._current[item]) && (_first._sizes.Length == 0 || _first.Size(item).X > wider.X || _first.Size(item).Y > wider.Y))
                        return item;
                }
                return -1;
            }
        }

        private readonly bool Meets(in (Vector2 Min, Vector2 Max) rect) =>
            rect.Min.X < _max.X && rect.Max.X > _min.X && rect.Min.Y < _max.Y && rect.Max.Y > _min.Y;

        private int InTree(ref int tests, Vector2 wider) {
            while (_node >= 0) {
                tests++;
                int at = _tree._starts[_level] + _node;
                bool meets = Meets(in _tree._nodes[at])
                    && (_tree._sizes.Length == 0 || _tree._sizes[at].X > wider.X || _tree._sizes[at].Y > wider.Y);
                if (meets && _level > 0) {
                    _level--;
                    _node *= Fan;
                    continue;
                }
                int found = meets ? _tree._items[_node] : -1;
                Advance();
                if (found >= 0)
                    return found;
            }
            return -1;
        }

        internal int Next(ref int tests) => Next(ref tests, new(-1));

        // To the next node in depth-first order: the sibling, or that of the nearest node above that has one.
        private void Advance() {
            while (true) {
                int width = _tree._starts[_level + 1] - _tree._starts[_level];
                if (_level == _tree._levels - 1) {
                    _node = -1;
                    return;
                }
                if ((_node + 1) % Fan != 0 && _node + 1 < width) {
                    _node++;
                    return;
                }
                _node /= Fan;
                _level++;
            }
        }
    }
}
