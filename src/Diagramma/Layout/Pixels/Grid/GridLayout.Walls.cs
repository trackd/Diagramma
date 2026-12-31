using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Grid;

internal sealed partial class GridLayout {
    /// <summary>
    /// The boxes and labels a label keeps clear of, in the order they were added, by area: a place is held against those near it, not
    /// against all of them. The answers are a walk's over the whole list.
    /// </summary>
    internal sealed class Walls {
        private readonly List<GridRect> _rects;
        private readonly double _x, _y, _cell;
        private readonly int _columns, _rows;
        // Each cell's rectangles as a chain in the order they were added: _first and _last by cell, _links (rectangle, next) from 1.
        private readonly int[] _first, _last;
        private readonly List<(int Rect, int Next)> _links = [default];
        private int _goneFrom, _goneTo;

        /// <param name="area">Where the rectangles are; one outside it belongs to the cells at its edge.</param>
        /// <param name="capacity">About how many there will be.</param>
        internal Walls(in GridRect area, int capacity) {
            _rects = new List<GridRect>(capacity);
            (_x, _y) = (area.X0, area.Y0);
            double width = Math.Max(1, area.X1 - area.X0), height = Math.Max(1, area.Y1 - area.Y0);
            // About as many cells as rectangles.
            _cell = Math.Max(8, Math.Sqrt(width * height / Math.Max(1, capacity)));
            // A long, narrow drawing has few cells across it and is held to as many along it.
            _cell = Math.Max(_cell, Math.Max(width, height) / Math.Max(16, capacity));
            _columns = (int)(width / _cell) + 1;
            _rows = (int)(height / _cell) + 1;
            _first = new int[_columns * _rows];
            _last = new int[_columns * _rows];
        }

        internal GridRect this[int index] => _rects[index];

        internal int Count => _rects.Count;

        /// <summary>Adds a rectangle; the number of cells it is in.</summary>
        internal int Add(in GridRect rect) {
            int index = _rects.Count;
            _rects.Add(rect);
            (int x0, int y0, int x1, int y1) = CellsOf(rect);
            for (int y = y0; y <= y1; y++) {
                for (int x = x0; x <= x1; x++) {
                    int cell = (y * _columns) + x, link = _links.Count;
                    _links.Add((index, 0));
                    if (_first[cell] == 0)
                        _first[cell] = link;
                    else
                        CollectionsMarshal.AsSpan(_links)[_last[cell]].Next = link;
                    _last[cell] = link;
                }
            }
            return (x1 - x0 + 1) * (y1 - y0 + 1);
        }

        /// <summary>Takes the rectangles from <paramref name="from"/> up to <paramref name="to"/> out; the others keep their index.</summary>
        internal void Remove(int from, int to) => (_goneFrom, _goneTo) = (from, to);

        /// <summary>The first rectangle from <paramref name="from"/> up to <paramref name="count"/> that <paramref name="rect"/> overlaps, or -1, and how many were looked at.</summary>
        internal int First(in GridRect rect, int count, out int looked, int from = 0) {
            int best = count;
            looked = 0;
            (int x0, int y0, int x1, int y1) = CellsOf(rect);
            ReadOnlySpan<GridRect> rects = CollectionsMarshal.AsSpan(_rects);
            ReadOnlySpan<(int Rect, int Next)> links = CollectionsMarshal.AsSpan(_links);
            for (int y = y0; y <= y1; y++) {
                for (int x = x0; x <= x1; x++) {
                    looked++;
                    for (int link = _first[(y * _columns) + x]; link != 0; link = links[link].Next) {
                        int index = links[link].Rect;
                        if (index >= best)
                            break;
                        looked++;
                        if (index < from || (index >= _goneFrom && index < _goneTo))
                            continue;
                        if (Overlaps(rects[index], rect)) {
                            best = index;
                            break;
                        }
                    }
                }
            }
            return best < count ? best : -1;
        }

        private (int X0, int Y0, int X1, int Y1) CellsOf(in GridRect rect) =>
            (Cell(rect.X0 - _x, _columns), Cell(rect.Y0 - _y, _rows), Cell(rect.X1 - _x, _columns), Cell(rect.Y1 - _y, _rows));

        private int Cell(double at, int cells) => (int)Math.Clamp(Math.Floor(at / _cell), 0, cells - 1);
    }

    /// <summary>The smallest rectangle around <paramref name="a"/> and <paramref name="b"/>.</summary>
    private static GridRect Around(in GridRect a, in GridRect b) => new(Math.Min(a.X0, b.X0), Math.Min(a.Y0, b.Y0), Math.Max(a.X1, b.X1), Math.Max(a.Y1, b.Y1));

    private static GridRect Nowhere => new(double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity);

    // Every box of the scene by area, and the boxes by their tops and by their bottoms: what a loop keeps clear of and may go past.
    private Walls? _sceneWalls;
    private (double At, int Box)[] _tops = [], _bottoms = [];

    private void IndexScene() {
        GridRect area = Nowhere;
        foreach (SceneBox box in _boxes)
            area = Around(area, box.R);
        _sceneWalls = new Walls(area, _boxes.Length);
        _tops = new (double, int)[_boxes.Length];
        _bottoms = new (double, int)[_boxes.Length];
        for (int i = 0; i < _boxes.Length; i++) {
            GridRect r = _boxes[i].R;
            AddWall(_sceneWalls, r);
            _tops[i] = (r.Y0, i);
            _bottoms[i] = (r.Y1, i);
        }
        Array.Sort(_tops);
        Array.Sort(_bottoms);
    }

    /// <summary>Whether a loop on box <paramref name="own"/> keeps clear of <paramref name="other"/>: not of itself, its title or a group around it.</summary>
    private bool InTheWay(int other, int own) => other != own && other != _titleOf[own] && !IsAround(other, own);

    /// <summary>Whether <paramref name="bounds"/>, of a loop on box <paramref name="own"/>, comes near another box.</summary>
    private bool Blocked(in GridRect bounds, int own) {
        var room = new GridRect(bounds.X0 - Corner, bounds.Y0 - Corner, bounds.X1 + Corner, bounds.Y1 + Corner);
        for (int from = 0; ;) {
            int hit = _sceneWalls!.First(room, _boxes.Length, out int looked, from);
            Spend(looked);
            if (hit < 0)
                return false;
            if (InTheWay(hit, own))
                return true;
            from = hit + 1;
        }
    }

    /// <summary>
    /// The nearest <see cref="Levels"/> heights a mast on box <paramref name="own"/> may go past: its own top and the tops above it,
    /// upwards, or its own bottom and those below it, downwards.
    /// </summary>
    private void NearLevels(int own, bool up, List<double> output) {
        output.Clear();
        (double At, int Box)[] edges = up ? _tops : _bottoms;
        double last = up ? _boxes[own].R.Y0 : _boxes[own].R.Y1;
        output.Add(last);
        int step = up ? -1 : 1;
        // Past all boxes at the loop's own height, then one height at a time.
        for (int i = Beyond(last); i >= 0 && i < edges.Length && output.Count < Levels;) {
            if (!Spend(1))
                return;
            (double at, int box) = edges[i];
            if (InTheWay(box, own)) {
                output.Add(at);
                i = Beyond(at);
            }
            else {
                i += step;
            }
        }

        // The first place in edges past every one at the height given, in the direction looked.
        int Beyond(double at) {
            int lo = 0, hi = edges.Length;
            while (lo < hi) {
                int mid = (lo + hi) >>> 1;
                if (up ? edges[mid].At < at : edges[mid].At <= at)
                    lo = mid + 1;
                else
                    hi = mid;
            }
            return up ? lo - 1 : lo;
        }
    }

    /// <summary>The ports taken at one place of one side of a box.</summary>
    private struct TakenPlace {
        internal GridSide Side;
        internal double At;
        internal int Count;
    }

    // The places taken on each box, and how many of a pair's own ports are at one: a box with thousands of links has few places, and the
    // price of a port depends on the places alone.
    private List<TakenPlace>?[] _places = [];
    private readonly Dictionary<(int Box, GridSide Side, double At, long Pair), int> _pairsAt = [];

    private void Occupy(int box, in TakenPort port, int by) {
        ref int pairs = ref CollectionsMarshal.GetValueRefOrAddDefault(_pairsAt, (box, port.Side, port.At, port.Pair), out _);
        pairs += by;
        List<TakenPlace> places = _places[box] ??= [];
        Span<TakenPlace> all = CollectionsMarshal.AsSpan(places);
        for (int i = 0; i < all.Length; i++) {
            if (all[i].Side == port.Side && all[i].At == port.At) {
                all[i].Count += by;
                return;
            }
        }
        places.Add(new TakenPlace { Side = port.Side, At = port.At, Count = by });
    }
}
