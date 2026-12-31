using System.Numerics;

namespace Diagramma.Layout.Pixels.C4;

/// <summary>
/// A uniform grid of buckets over a drawing, for the C4 router and label placer: boxes and line stretches go in by number, and
/// a query hands back, once each, the numbers whose cells meet a box. The cells only narrow the search: every candidate is
/// tested as the full scan tested it, and where the scan summed, the candidates are summed in the scan's order, so the answers
/// are the same to the bit. Cells are at least as wide as a box, so a box falls in a few of them; anything past the grid's
/// bounds falls in its outer cells. The arrays are kept from one drawing to the next.
/// </summary>
internal sealed class C4SpatialGrid {
    // Room around every cell range, so that a stretch the float tests count as crossing a box is always in one of its cells.
    private const float Slack = 1;
    private const int MaxCells = 1 << 20;

    private Vector2 _origin;
    private float _size = 1;
    private int _columns = 1, _rows = 1;
    private int[] _heads = [];
    // Per entry: its cell, the item, and the entry below it in its cell.
    private int[] _cells = [], _items = [], _next = [];
    private int _entries;
    // Per item: the last query that handed it out.
    private int[] _seen = [];
    private int _query;
    // After Pack: where each cell's run starts in _cells, which then holds the items, cell by cell, in the order each cell's
    // list hands them out, so that a query reads them in a row rather than chasing the list through the whole drawing.
    private int[] _start = [];
    private bool _isPacked;

    /// <summary>Cells and entries the queries of a grid that is not packed have read, those handed out before too: what a budget counts.</summary>
    internal long Walked { get; private set; }

    /// <summary>How many entries are in: a mark that <see cref="Truncate"/> goes back to.</summary>
    internal int Entries => _entries;

    /// <summary>Empties the grid and lays its cells over <paramref name="min"/> to <paramref name="max"/>, cells of about <paramref name="size"/>.</summary>
    internal void Reset(Vector2 min, Vector2 max, float size, int items) {
        var extent = Vector2.Max(max - min, Vector2.One);
        size = MathF.Max(size, MathF.Sqrt(extent.X * extent.Y / MaxCells) + 1);
        if (!float.IsFinite(size) || !float.IsFinite(min.X) || !float.IsFinite(min.Y)) {
            (min, size) = (Vector2.Zero, float.MaxValue);
            extent = Vector2.One;
        }
        _origin = min;
        _size = size;
        _columns = Math.Clamp((int)(extent.X / size) + 1, 1, MaxCells);
        _rows = Math.Clamp((int)(extent.Y / size) + 1, 1, MaxCells / _columns);
        int cells = _columns * _rows;
        if (_heads.Length < cells)
            _heads = new int[Math.Max(cells, _heads.Length * 2)];
        _heads.AsSpan(0, cells).Fill(-1);
        _entries = 0;
        _isPacked = false;
        Grow(items);
        _seen.AsSpan().Clear();
        _query = 0;
    }

    private void Grow(int items) {
        if (_seen.Length < items)
            Array.Resize(ref _seen, Math.Max(items, _seen.Length * 2));
    }

    /// <summary>Makes room for <paramref name="entries"/> entries in all, and items numbered below <paramref name="items"/>.</summary>
    internal void Reserve(int entries, int items) {
        Grow(items);
        if (_items.Length < entries) {
            Array.Resize(ref _cells, entries);
            Array.Resize(ref _items, entries);
            Array.Resize(ref _next, entries);
        }
    }

    /// <summary>Puts item <paramref name="item"/> in the cells its box meets.</summary>
    internal void Box(int item, Vector2 min, Vector2 max) {
        Grow(item + 1);
        (int left, int right) = Span(min.X, max.X, _origin.X, _columns);
        (int top, int bottom) = Span(min.Y, max.Y, _origin.Y, _rows);
        for (int i = left; i <= right; i++) {
            for (int j = top; j <= bottom; j++)
                Add((i * _rows) + j, item);
        }
    }

    /// <summary>Puts item <paramref name="item"/> in the cells the stretch from <paramref name="from"/> to <paramref name="to"/> passes.</summary>
    internal void Stretch(int item, Vector2 from, Vector2 to) {
        Grow(item + 1);
        Stretch(item, from, to, true);
    }

    /// <summary>How many cells the stretch passes: the entries <see cref="Stretch(int, Vector2, Vector2)"/> puts in for it.</summary>
    internal int Cells(Vector2 from, Vector2 to) => Stretch(0, from, to, false);

    private int Stretch(int item, Vector2 from, Vector2 to, bool add) {
        int cells = 0;
        Vector2 delta = to - from;
        (int left, int right) = Span(MathF.Min(from.X, to.X), MathF.Max(from.X, to.X), _origin.X, _columns);
        for (int i = left; i <= right; i++) {
            float low = MathF.Min(from.Y, to.Y), high = MathF.Max(from.Y, to.Y);
            // Where the stretch is within this column; a steep or upright one, wherever it runs.
            if (MathF.Abs(delta.X) > 1e-3f && left < right) {
                // The outer columns also hold everything past the grid's bounds.
                float x0 = i == 0 ? float.NegativeInfinity : _origin.X + (i * _size) - Slack;
                float x1 = i == _columns - 1 ? float.PositiveInfinity : _origin.X + ((i + 1) * _size) + Slack;
                float t0 = Math.Clamp((x0 - from.X) / delta.X, 0, 1), t1 = Math.Clamp((x1 - from.X) / delta.X, 0, 1);
                float y0 = from.Y + (delta.Y * t0), y1 = from.Y + (delta.Y * t1);
                (low, high) = (MathF.Max(low, MathF.Min(y0, y1)), MathF.Min(high, MathF.Max(y0, y1)));
            }
            (int top, int bottom) = Span(low, high, _origin.Y, _rows);
            cells += bottom - top + 1;
            for (int j = top; add && j <= bottom; j++)
                Add((i * _rows) + j, item);
        }
        return cells;
    }

    /// <summary>
    /// Lays each cell's items out in one run, in the order the cell's list holds them, for a grid that takes no more entries
    /// until its next <see cref="Reset"/>: a query then hands out the same items in the same order, reading them in a row.
    /// The runs take the place of the entries' cells, which only <see cref="Truncate"/> reads.
    /// </summary>
    internal void Pack() {
        int cells = _columns * _rows;
        if (_start.Length < cells + 1)
            _start = new int[Math.Max(cells + 1, _start.Length * 2)];
        int at = 0;
        for (int cell = 0; cell < cells; cell++) {
            _start[cell] = at;
            for (int entry = _heads[cell]; entry >= 0; entry = _next[entry])
                _cells[at++] = _items[entry];
        }
        _start[cells] = at;
        _isPacked = true;
    }

    private void Add(int cell, int item) {
        System.Diagnostics.Debug.Assert(!_isPacked, "A packed grid takes no entries until it is reset.");
        if (_entries == _items.Length) {
            int length = Math.Max(256, _items.Length * 2);
            Array.Resize(ref _cells, length);
            Array.Resize(ref _items, length);
            Array.Resize(ref _next, length);
        }
        _cells[_entries] = cell;
        _items[_entries] = item;
        _next[_entries] = _heads[cell];
        _heads[cell] = _entries++;
    }

    /// <summary>Takes out the entries put in after <paramref name="mark"/>, the last first.</summary>
    internal void Truncate(int mark) {
        System.Diagnostics.Debug.Assert(!_isPacked, "A packed grid keeps its entries until it is reset.");
        while (_entries > mark) {
            _entries--;
            _heads[_cells[_entries]] = _next[_entries];
        }
    }

    /// <summary>
    /// The items whose cells meet the box, each once, in no order, one at a time, so that a search can stop at the first that
    /// answers it. No other query of this grid may run until it is done.
    /// </summary>
    internal Items Over(Vector2 min, Vector2 max) => new(this, min, max, 0, false);

    /// <summary>The items whose cells come within <paramref name="room"/> of the stretch, each once, in no order, one at a time.</summary>
    internal Items Along(Vector2 from, Vector2 to, float room) => new(this, from, to, room, true);

    /// <summary>The cells of a box or a stretch, column by column, and the items in them not handed out before.</summary>
    internal ref struct Items {
        private readonly C4SpatialGrid _grid;
        private readonly Vector2 _from, _to;
        private readonly float _room;
        private readonly bool _stretch;
        private readonly int _right, _query;
        private int _column, _row, _bottom, _entry, _end, _current;

        internal Items(C4SpatialGrid grid, Vector2 from, Vector2 to, float room, bool stretch) {
            (_grid, _from, _to, _room, _stretch) = (grid, from, to, room, stretch);
            if (++grid._query == int.MaxValue) {
                grid._seen.AsSpan().Clear();
                grid._query = 1;
            }
            _query = grid._query;
            (_column, _right) = grid.Span(MathF.Min(from.X, to.X) - room, MathF.Max(from.X, to.X) + room, grid._origin.X, grid._columns);
            _entry = grid._isPacked ? 0 : -1;
            Rows();
        }

        public readonly int Current => _current;

        public readonly Items GetEnumerator() => this;

        public bool MoveNext() {
            C4SpatialGrid grid = _grid;
            if (grid._isPacked) {
                int[] packed = grid._cells, seen = grid._seen;
                while (true) {
                    while (_entry >= _end) {
                        if (++_row > _bottom) {
                            if (++_column > _right)
                                return false;
                            Rows();
                            continue;
                        }
                        int cell = (_column * grid._rows) + _row;
                        (_entry, _end) = (grid._start[cell], grid._start[cell + 1]);
                    }
                    int item = packed[_entry++];
                    if (seen[item] != _query) {
                        seen[item] = _query;
                        _current = item;
                        return true;
                    }
                }
            }
            while (true) {
                grid.Walked++;
                if (_entry >= 0)
                    _entry = grid._next[_entry];
                while (_entry < 0) {
                    grid.Walked++;
                    if (++_row > _bottom) {
                        if (++_column > _right)
                            return false;
                        Rows();
                        continue;
                    }
                    _entry = grid._heads[(_column * grid._rows) + _row];
                }
                ref int seen = ref grid._seen[grid._items[_entry]];
                if (seen != _query) {
                    seen = _query;
                    _current = grid._items[_entry];
                    return true;
                }
            }
        }

        // The rows of the current column: the box's, or where the stretch runs within the column.
        private void Rows() {
            C4SpatialGrid grid = _grid;
            Vector2 from = _from, to = _to, delta = to - from;
            float low = MathF.Min(from.Y, to.Y), high = MathF.Max(from.Y, to.Y);
            if (_stretch && MathF.Abs(delta.X) > 1e-3f) {
                float x0 = _column == 0 ? float.NegativeInfinity : grid._origin.X + (_column * grid._size) - Slack - _room;
                float x1 = _column == grid._columns - 1 ? float.PositiveInfinity : grid._origin.X + ((_column + 1) * grid._size) + Slack + _room;
                float t0 = Math.Clamp((x0 - from.X) / delta.X, 0, 1), t1 = Math.Clamp((x1 - from.X) / delta.X, 0, 1);
                float y0 = from.Y + (delta.Y * t0), y1 = from.Y + (delta.Y * t1);
                (low, high) = (MathF.Max(low, MathF.Min(y0, y1)), MathF.Min(high, MathF.Max(y0, y1)));
            }
            (int top, _bottom) = grid.Span(low - _room, high + _room, grid._origin.Y, grid._rows);
            _row = top - 1;
        }
    }

    private (int First, int Last) Span(float low, float high, float origin, int count) =>
        float.IsNaN(low) || float.IsNaN(high) ? (0, count - 1)
            : (Cell(MathF.Min(low, high) - Slack, origin, count), Cell(MathF.Max(low, high) + Slack, origin, count));

    private int Cell(float at, float origin, int count) {
        float cell = (at - origin) / _size;
        return cell <= 0 ? 0 : cell >= count - 1 ? count - 1 : (int)cell;
    }
}
