using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Swimlanes;

// The lines the routes share and the search over them (router.ts steps 3 and 4, gridSearch.ts, routedSegmentIndex.ts).
internal sealed partial class LaneRouter {
    /// <summary>What a step costs beside its length: a route it crosses, a turn, and a px the wrong way along the flow or across it.</summary>
    private const double CrossingCost = 1000, BendCost = 50, WrongAlong = 100, WrongAcross = 50;

    /// <summary>A line routes run on (Mermaid's pipe), in the order they were made, with its first and last track (-1: none).</summary>
    private struct SharedLine {
        internal double Coord;
        internal bool Upright;
        internal int FirstTrack, LastTrack;
    }

    private readonly List<SharedLine> _lines = [];
    /// <summary>The lines of each direction by coordinate; no two are within 1 of each other.</summary>
    private readonly List<(double Coord, int Line)> _uprights = [], _levels = [];
    /// <summary>The runs routed so far.</summary>
    private readonly RoutedRuns _routedUpright = new(), _routedLevel = new();
    /// <summary>What the steps between two neighbouring lines of a search cost, noted for all of them once the first is asked for.</summary>
    private readonly Gaps _sideways = new(), _onward = new();
    /// <summary>
    /// The search's states: the crossings of its lines, upright line by upright line, then the points beside the lines that an end
    /// of the edge brings in, which <see cref="_beside"/> holds. One counts only when <see cref="State.Search"/> is this search's.
    /// </summary>
    private State[] _states = [];
    private int _search, _crossings, _turn;
    private readonly List<(long X, long Y, LanePoint At)> _beside = [];
    /// <summary>Crossings opened at a point that is theirs only to a tenth, and states reached from one: by state, that point.</summary>
    private readonly Dictionary<int, LanePoint> _opened = [], _reached = [];
    /// <summary>The open states as a heap: the least total first, then the one that had its turn first.</summary>
    private readonly List<(double Total, int Turn, int State)> _open = [];

    /// <summary>The most crossings of lines a search takes on; an edge with more goes without one.</summary>
    private const int MostCrossings = 2_000_000;

    /// <summary>For every gap between two neighbouring lines of one direction, what a step across it on each line of the other crosses.</summary>
    private sealed class Gaps {
        internal const int Blocked = -1;
        private int[]?[] _costs = [];
        private bool[] _known = [];

        internal void Begin(int gaps) {
            if (_known.Length < gaps) {
                Array.Resize(ref _costs, gaps);
                Array.Resize(ref _known, gaps);
            }
            _known.AsSpan(0, gaps).Clear();
        }

        internal bool TryGet(int gap, int line, out int cost) {
            cost = _known[gap] ? _costs[gap]![line] : 0;
            return _known[gap];
        }

        /// <summary>The place for a gap's costs, one a line and one more, all zero.</summary>
        internal Span<int> Note(int gap, int lines) {
            _known[gap] = true;
            ref int[]? costs = ref _costs[gap];
            if (costs is null || costs.Length <= lines) {
                if (costs is not null)
                    ArrayPool<int>.Shared.Return(costs);
                costs = ArrayPool<int>.Shared.Rent(lines + 1);
            }
            costs.AsSpan(0, lines + 1).Clear();
            return costs.AsSpan(0, lines + 1);
        }

        internal void Release() {
            foreach (ref int[]? costs in _costs.AsSpan()) {
                if (costs is not null)
                    ArrayPool<int>.Shared.Return(costs);
                costs = null;
            }
        }
    }

    private struct State {
        internal double Cost;
        /// <summary>The state it was reached from and its place in the heap, -1 for none; and the search it belongs to.</summary>
        internal int From, Heap, Search;
        internal bool Upright, Moved, OpenedBeside, ReachedBeside;
    }

    /// <summary>Makes room for so many states, the first <paramref name="kept"/> as they are and the others of no search.</summary>
    private void GrowStates(int length, int kept) {
        State[] states = ArrayPool<State>.Shared.Rent(length);
        _states.AsSpan(0, kept).CopyTo(states);
        states.AsSpan(kept).Clear();
        if (_states.Length > 0)
            ArrayPool<State>.Shared.Return(_states);
        _states = states;
    }

    /// <summary>
    /// Gives back what the searches worked in, which grows with the lines both ways: tens of megabytes for a thousand links that
    /// share no line. An ordinary drawing's is kept for the next.
    /// </summary>
    private void ReleaseSearch() {
        if (_states.Length <= MostKeptStates)
            return;
        ArrayPool<State>.Shared.Return(_states);
        _states = [];
        _sideways.Release();
        _onward.Release();
    }

    private const int MostKeptStates = 16_384;

    private void ResetLines() {
        _lines.Clear();
        _uprights.Clear();
        _levels.Clear();
        _routedUpright.Clear();
        _routedLevel.Clear();
        _segments.Clear();
        _tracks.Clear();
        _linkSegments.Clear();
        CollectionsMarshal.SetCount(_linkSegments, _linkCount);
        CollectionsMarshal.AsSpan(_linkSegments).Clear();
    }

    /// <summary>The first of the sorted lines at <paramref name="at"/> or beyond.</summary>
    private static int FirstAtLeast(List<(double Coord, int Line)> lines, double at) {
        int low = 0, high = lines.Count;
        while (low < high) {
            int middle = (low + high) >>> 1;
            if (lines[middle].Coord < at)
                low = middle + 1;
            else
                high = middle;
        }
        return low;
    }

    /// <summary>The line of a direction within 1 of a coordinate, the one made first where there are two; a new one for none.</summary>
    private int Line(bool upright, double coord) {
        List<(double Coord, int Line)> lines = upright ? _uprights : _levels;
        int at = FirstAtLeast(lines, coord), found = -1;
        for (int i = Math.Max(0, at - 1); i <= at && i < lines.Count; i++) {
            if (Math.Abs(lines[i].Coord - coord) < 1 && (found < 0 || lines[i].Line < found))
                found = lines[i].Line;
        }

        if (found >= 0)
            return found;
        lines.Insert(at, (coord, _lines.Count));
        _lines.Add(new() { Coord = coord, Upright = upright, FirstTrack = -1, LastTrack = -1 });
        return _lines.Count - 1;
    }

    /// <summary>The place among the sorted <paramref name="lines"/> of the first within 1 of a coordinate, or -1.</summary>
    private static int Near(ReadOnlySpan<(double Coord, int Line)> lines, double at) {
        int low = 0, high = lines.Length;
        while (low < high) {
            int middle = (low + high) >>> 1;
            if (lines[middle].Coord - at > -1)
                high = middle;
            else
                low = middle + 1;
        }
        return low < lines.Length && Math.Abs(lines[low].Coord - at) < 1 ? low : -1;
    }

    /// <summary>The routed runs of one direction: the places they lie at, sorted, and at each where its runs begin and where they end, sorted too.</summary>
    private sealed class RoutedRuns {
        private readonly List<(double Coord, int Slot)> _places = [];
        private readonly List<(List<double> From, List<double> To)> _slots = [];

        internal void Clear() => _places.Clear();

        internal void Add(double coord, double from, double to) {
            int at = Place(coord);
            if (at == _places.Count || _places[at].Coord != coord) {
                int slot = _places.Count;
                if (slot == _slots.Count)
                    _slots.Add(([], []));
                _slots[slot].From.Clear();
                _slots[slot].To.Clear();
                _places.Insert(at, (coord, slot));
            }
            (List<double> begins, List<double> ends) = _slots[_places[at].Slot];
            begins.Insert(Beyond(begins, from), from);
            ends.Insert(Beyond(ends, to), to);
        }

        /// <summary>
        /// The same for all <paramref name="lines"/> at once: adds to each line's place in <paramref name="change"/> by how many more
        /// runs reach it than the line before.
        /// </summary>
        internal void Count(double low, double high, ReadOnlySpan<(double Coord, int Line)> lines, Span<int> change) {
            int steps = 1;
            for (int at = Place(low); at < _places.Count && _places[at].Coord <= high; at++) {
                (List<double> begins, List<double> ends) = _slots[_places[at].Slot];
                int line = 0;
                foreach (double begin in begins) {
                    line = First(lines, line, begin - Epsilon, true);
                    change[line]++;
                }
                line = 0;
                foreach (double end in ends) {
                    line = First(lines, line, end + Epsilon, false);
                    change[line]--;
                }
                steps += begins.Count;
            }
            LaneWork.Spend(steps);

            // The first line at a place, or only beyond it.
            static int First(ReadOnlySpan<(double Coord, int Line)> lines, int low, double place, bool orAt) {
                int high = lines.Length;
                while (low < high) {
                    int middle = (low + high) >>> 1;
                    if (orAt ? place <= lines[middle].Coord : place < lines[middle].Coord)
                        high = middle;
                    else
                        low = middle + 1;
                }
                return low;
            }
        }

        /// <summary>How many runs that lie from <paramref name="low"/> to <paramref name="high"/> reach <paramref name="through"/>: those that begin by then, less those that end before.</summary>
        internal int Count(double low, double high, double through) {
            int count = 0, first = Place(low), at = first;
            for (; at < _places.Count && _places[at].Coord <= high; at++) {
                (List<double> begins, List<double> ends) = _slots[_places[at].Slot];
                int began = 0, stop = begins.Count, ended = 0, last = ends.Count;
                while (began < stop) {
                    int middle = (began + stop) >>> 1;
                    if (begins[middle] - Epsilon <= through)
                        began = middle + 1;
                    else
                        stop = middle;
                }
                while (ended < last) {
                    int middle = (ended + last) >>> 1;
                    if (ends[middle] + Epsilon < through)
                        ended = middle + 1;
                    else
                        last = middle;
                }
                count += began - ended;
            }
            LaneWork.Spend(at - first);
            return count;
        }

        private int Place(double coord) {
            int low = 0, high = _places.Count;
            while (low < high) {
                int middle = (low + high) >>> 1;
                if (_places[middle].Coord < coord)
                    low = middle + 1;
                else
                    high = middle;
            }
            return low;
        }

        private static int Beyond(List<double> sorted, double at) {
            int place = sorted.BinarySearch(at);
            return place < 0 ? ~place : place;
        }
    }

    /// <summary>Records a run the later searches count crossing.</summary>
    private void AddRouted(bool upright, double coord, double from, double to) => (upright ? _routedUpright : _routedLevel).Add(coord, from, to);

    /// <summary>How many routed runs a step along a line crosses, of one across a gap between two others; <see cref="Gaps.Blocked"/> where a closed box is in its way.</summary>
    private int StepCost(bool level, int gap, int line, ReadOnlySpan<(double Coord, int Line)> across, ReadOnlySpan<(double Coord, int Line)> along, LaneLink link) {
        Gaps gaps = level ? _sideways : _onward;
        if (gaps.TryGet(gap, line, out int cost))
            return cost;
        double low = across[gap].Coord, high = across[gap + 1].Coord;
        Span<int> costs = gaps.Note(gap, along.Length);
        (level ? _routedUpright : _routedLevel).Count(low - Epsilon, high + Epsilon, along, costs);
        for (int i = 1; i < costs.Length; i++)
            costs[i] += costs[i - 1];
        foreach (ref readonly (double Left, double Top, double Right, double Bottom, int Box) wall in CollectionsMarshal.AsSpan(_walls)) {
            if (!(level ? wall.Right > low && wall.Left < high : wall.Bottom > low && wall.Top < high) || wall.Box == link.From || wall.Box == link.To)
                continue;
            (double from, double to) = level ? (wall.Top, wall.Bottom) : (wall.Left, wall.Right);
            for (int i = FirstBeyond(along, from); i < along.Length && along[i].Coord < to; i++)
                costs[i] = Gaps.Blocked;
        }
        LaneWork.Spend(costs.Length + _walls.Count);
        return costs[line];

        static int FirstBeyond(ReadOnlySpan<(double Coord, int Line)> lines, double at) {
            int low = 0, high = lines.Length;
            while (low < high) {
                int middle = (low + high) >>> 1;
                if (lines[middle].Coord > at)
                    high = middle;
                else
                    low = middle + 1;
            }
            return low;
        }
    }

    /// <summary>The same for a step from an end of the edge that lies beside the lines.</summary>
    private int StepCost(bool level, LanePoint from, LanePoint to, LaneLink link) {
        double low = level ? Math.Min(from.X, to.X) : Math.Min(from.Y, to.Y), high = level ? Math.Max(from.X, to.X) : Math.Max(from.Y, to.Y), through = level ? from.Y : from.X;
        LaneWork.Spend(_walls.Count);
        foreach (ref readonly (double Left, double Top, double Right, double Bottom, int Box) wall in CollectionsMarshal.AsSpan(_walls)) {
            if ((level ? wall.Right > low && wall.Left < high && wall.Top < through && wall.Bottom > through : wall.Bottom > low && wall.Top < high && wall.Left < through && wall.Right > through)
                && wall.Box != link.From && wall.Box != link.To) {
                return Gaps.Blocked;
            }
        }

        return (level ? _routedUpright : _routedLevel).Count(low - Epsilon, high + Epsilon, through);
    }

    /// <summary>
    /// The path between two anchors, into <see cref="_path"/>: with one turn, across the flow first, else along it first;
    /// where boxes block both, by a search over the shared lines round the boxes; where that finds none, along the flow first
    /// through the boxes. The lines round every box near the edge join the shared ones whichever it is.
    /// </summary>
    private void FindPath(int index, LanePoint source, LanePoint target) {
        LaneLink link = _links[index];
        double pathLeft = Math.Min(source.X, target.X), pathRight = Math.Max(source.X, target.X), pathTop = Math.Min(source.Y, target.Y), pathBottom = Math.Max(source.Y, target.Y);
        double left = pathLeft - Around, right = pathRight + Around, top = pathTop - Around, bottom = pathBottom + Around;
        ReadOnlySpan<(double Left, double Top, double Right, double Bottom, int Box)> walls = CollectionsMarshal.AsSpan(_walls);
        LaneWork.Spend(walls.Length);
        foreach (ref readonly (double Left, double Top, double Right, double Bottom, int Box) wall in walls) {
            if (!(wall.Left < pathRight && wall.Right > pathLeft && wall.Top < pathBottom && wall.Bottom > pathTop))
                continue;
            (left, right) = (Math.Min(left, wall.Left - Detour), Math.Max(right, wall.Right + Detour));
            (top, bottom) = (Math.Min(top, wall.Top - Detour), Math.Max(bottom, wall.Bottom + Detour));
        }
        Span<bool> lined = CollectionsMarshal.AsSpan(_lined);
        for (int i = 0; i < walls.Length; i++) {
            ref readonly (double Left, double Top, double Right, double Bottom, int Box) wall = ref walls[i];
            if (lined[i] || wall.Right < left || wall.Left > right || wall.Bottom < top || wall.Top > bottom)
                continue;
            lined[i] = true;
            Line(false, wall.Top - Margin);
            Line(false, wall.Bottom + Margin);
            Line(true, wall.Left - Margin);
            Line(true, wall.Right + Margin);
        }
        Line(false, source.Y);
        Line(false, target.Y);

        _path.Clear();
        LanePoint acrossFirst = new(target.X, source.Y), alongFirst = new(source.X, target.Y);
        bool sameX = Math.Abs(source.X - target.X) < Epsilon, sameY = Math.Abs(source.Y - target.Y) < Epsilon;
        if (!Blocked(source, acrossFirst, link.From, link.To) && !Blocked(acrossFirst, target, link.From, link.To)) {
            _path.Add(source);
            if (!sameX && !sameY)
                _path.Add(acrossFirst);
            _path.Add(target);
        }
        else if (!Blocked(source, alongFirst, link.From, link.To) && !Blocked(alongFirst, target, link.From, link.To)) {
            _path.Add(source);
            if (!sameX)
                _path.Add(alongFirst);
            _path.Add(target);
        }
        else if (!Search(index, source, target, Within(_uprights, left, right), Within(_levels, top, bottom))) {
            _path.Add(source);
            _path.Add(alongFirst);
            _path.Add(target);
        }

        static ReadOnlySpan<(double Coord, int Line)> Within(List<(double Coord, int Line)> lines, double low, double high) {
            int first = FirstAtLeast(lines, low), end = first;
            while (end < lines.Count && lines[end].Coord <= high)
                end++;
            return CollectionsMarshal.AsSpan(lines)[first..end];
        }
    }

    /// <summary>
    /// The least costly path over the crossings of the given lines. Bounded by them: each point opens again only at a lower
    /// cost, and every step taken is charged to <see cref="LaneWork"/>.
    /// </summary>
    private bool Search(int index, LanePoint source, LanePoint target, ReadOnlySpan<(double Coord, int Line)> uprights, ReadOnlySpan<(double Coord, int Line)> levels) {
        if ((long)uprights.Length * levels.Length > MostCrossings || LaneWork.IsSpent) {
            LaneWork.NotePlain();
            return false;
        }
        LaneLink link = _links[index];
        int rows = levels.Length;
        _crossings = uprights.Length * rows;
        if (_states.Length < _crossings + 64)
            GrowStates(_crossings + 64, 0);
        if (++_search == int.MaxValue) {
            Array.Clear(_states);
            _search = 1;
        }
        _beside.Clear();
        _opened.Clear();
        _reached.Clear();
        _open.Clear();
        _turn = 0;
        _sideways.Begin(uprights.Length);
        _onward.Begin(rows);
        int start = Beside(source, uprights, levels), goal = Beside(target, uprights, levels);
        _states[start].Cost = 0;
        NoteOpened(start, source, uprights, levels);
        Push(start, 0);
        double destinationX = target.X - source.X, destinationY = target.Y - source.Y;
        Span<(int Column, int Row, bool Level)> steps = stackalloc (int, int, bool)[4];
        // Of the points a round reached: the open ones that got cheaper, then the ones newly opened.
        Span<(int State, double Total)> cheaper = stackalloc (int, double)[4], opened = stackalloc (int, double)[4];
        while (_open.Count > 0) {
            if (LaneWork.IsSpent) {
                LaneWork.NotePlain();
                return false;
            }
            WorkWatch.Check(_open.Count);
            int current = Pop();
            State here = _states[current];
            if (current == goal) {
                _path.Add(target);
                for (int back = current; _states[back].From >= 0; back = _states[back].From)
                    _path.Add(_states[back].ReachedBeside ? _reached[back] : Crossing(_states[back].From, uprights, levels));
                _path.Reverse();
                return true;
            }
            int column, row;
            LanePoint at;
            if (current < _crossings && !here.OpenedBeside) {
                (column, row) = Math.DivRem(current, rows);
                at = new(uprights[column].Coord, levels[row].Coord);
            }
            else {
                // An end of the edge may lie beside the lines: it steps from the nearest within 1, along its own row and column.
                at = current < _crossings ? _opened[current] : _beside[current - _crossings].At;
                (column, row) = (Near(uprights, at.X), Near(levels, at.Y));
            }
            bool onRow = row >= 0 && levels[row].Coord == at.Y, onColumn = column >= 0 && uprights[column].Coord == at.X;
            int count = 0;
            if (column > 0)
                steps[count++] = (column - 1, row, true);
            if (column >= 0 && column < uprights.Length - 1)
                steps[count++] = (column + 1, row, true);
            if (row > 0)
                steps[count++] = (column, row - 1, false);
            if (row >= 0 && row < rows - 1)
                steps[count++] = (column, row + 1, false);
            LaneWork.Spend(4 * (1 + count));
            int cheaperCount = 0, openedCount = 0;
            foreach ((int toColumn, int toRow, bool level) in steps[..count]) {
                LanePoint to = level ? at with { X = uprights[toColumn].Coord } : at with { Y = levels[toRow].Coord };
                int crossed = !(onRow && onColumn) ? StepCost(level, at, to, link)
                    : level ? StepCost(true, Math.Min(column, toColumn), row, uprights, levels, link) : StepCost(false, Math.Min(row, toRow), column, levels, uprights, link);
                if (crossed == Gaps.Blocked)
                    continue;
                double dx = to.X - at.X, dy = to.Y - at.Y, wrong = 0;
                if ((destinationY > 10 && dy < -5) || (destinationY < -10 && dy > 5))
                    wrong = Math.Abs(dy) * WrongAlong;
                if ((destinationX > 10 && dx < -5) || (destinationX < -10 && dx > 5))
                    wrong += Math.Abs(dx) * WrongAcross;
                bool upright = Math.Abs(dx) <= Epsilon;
                double cost = here.Cost + (Math.Abs(dx) + Math.Abs(dy) + (CrossingCost * crossed) + wrong + (here.Moved && here.Upright != upright ? BendCost : 0));
                bool onLines = level ? onRow : onColumn;
                int next = onLines ? StateAt((toColumn * rows) + toRow) : Beside(to, uprights, levels);
                ref State state = ref _states[next];
                if (!(cost < state.Cost))
                    continue;
                (state.Cost, state.From, state.Upright, state.Moved) = (cost, current, upright, true);
                if (current >= _crossings || here.OpenedBeside) {
                    state.ReachedBeside = true;
                    _reached[next] = at;
                }
                else {
                    state.ReachedBeside = false;
                }
                double total = cost + (Math.Abs(target.X - to.X) + Math.Abs(target.Y - to.Y));
                if (state.Heap >= 0) {
                    cheaper[cheaperCount++] = (next, total);
                    continue;
                }
                if (onLines)
                    state.OpenedBeside = false;
                else
                    NoteOpened(next, to, uprights, levels);
                opened[openedCount++] = (next, total);
            }
            // Mermaid sorts its list anew each round, stably: among equal totals the ones already there come first, then the
            // cheaper ones in the order they stood, then the new ones.
            for (int done = 0; done < cheaperCount; done++) {
                int least = done;
                for (int i = done + 1; i < cheaperCount; i++) {
                    if (Before(_open[_states[cheaper[i].State].Heap], _open[_states[cheaper[least].State].Heap]))
                        least = i;
                }

                (cheaper[done], cheaper[least]) = (cheaper[least], cheaper[done]);
            }
            foreach ((int state, double total) in cheaper[..cheaperCount]) {
                int place = _states[state].Heap;
                if (total != _open[place].Total)
                    Rise(place, (total, _turn++, state));
            }
            foreach ((int state, double total) in opened[..openedCount])
                Push(state, total);
        }
        return false;
    }

    private static LanePoint Crossing(int state, ReadOnlySpan<(double Coord, int Line)> uprights, ReadOnlySpan<(double Coord, int Line)> levels) =>
        new(uprights[state / levels.Length].Coord, levels[state % levels.Length].Coord);

    private int StateAt(int state) {
        if (_states[state].Search != _search)
            _states[state] = new() { Cost = double.PositiveInfinity, From = -1, Heap = -1, Search = _search };
        return state;
    }

    /// <summary>Keeps the point a state is opened at, where that is not the crossing of its lines.</summary>
    private void NoteOpened(int state, LanePoint point, ReadOnlySpan<(double Coord, int Line)> uprights, ReadOnlySpan<(double Coord, int Line)> levels) {
        if (state >= _crossings) {
            _beside[state - _crossings] = _beside[state - _crossings] with { At = point };
            return;
        }
        _states[state].OpenedBeside = point != Crossing(state, uprights, levels);
        if (_states[state].OpenedBeside)
            _opened[state] = point;
    }

    /// <summary>
    /// The state of a point that may lie beside the lines. Mermaid knows a point by its coordinates to a tenth, so it is the
    /// crossing of two lines that share them, or an earlier such point.
    /// </summary>
    private int Beside(LanePoint point, ReadOnlySpan<(double Coord, int Line)> uprights, ReadOnlySpan<(double Coord, int Line)> levels) {
        long x = LaneSort.Fixed(point.X, 10), y = LaneSort.Fixed(point.Y, 10);
        int column = Tenth(uprights, point.X, x), row = Tenth(levels, point.Y, y);
        if (column >= 0 && row >= 0)
            return StateAt((column * levels.Length) + row);
        LaneWork.Spend(_beside.Count);
        for (int i = 0; i < _beside.Count; i++) {
            if (_beside[i].X == x && _beside[i].Y == y)
                return _crossings + i;
        }

        _beside.Add((x, y, point));
        int state = _crossings + _beside.Count - 1;
        if (state == _states.Length)
            GrowStates(state + 1, state);
        return StateAt(state);

        static int Tenth(ReadOnlySpan<(double Coord, int Line)> lines, double at, long key) {
            int near = Near(lines, at);
            for (int i = near; near >= 0 && i < lines.Length && i <= near + 1; i++) {
                if (LaneSort.Fixed(lines[i].Coord, 10) == key)
                    return i;
            }

            return -1;
        }
    }

    private static bool Before(in (double Total, int Turn, int State) a, in (double Total, int Turn, int State) b) => a.Total < b.Total || (a.Total == b.Total && a.Turn < b.Turn);

    private void Push(int state, double total) {
        _open.Add(default);
        Rise(_open.Count - 1, (total, _turn++, state));
    }

    /// <summary>Puts an open state in at a place of the heap or above it.</summary>
    private void Rise(int at, (double Total, int Turn, int State) entry) {
        Span<(double Total, int Turn, int State)> open = CollectionsMarshal.AsSpan(_open);
        for (int parent = (at - 1) >> 1; at > 0 && Before(entry, open[parent]); at = parent, parent = (at - 1) >> 1) {
            open[at] = open[parent];
            _states[open[at].State].Heap = at;
        }
        open[at] = entry;
        _states[entry.State].Heap = at;
    }

    private int Pop() {
        int top = _open[0].State;
        (double Total, int Turn, int State) last = _open[^1];
        _open.RemoveAt(_open.Count - 1);
        Span<(double Total, int Turn, int State)> open = CollectionsMarshal.AsSpan(_open);
        _states[top].Heap = -1;
        if (open.IsEmpty)
            return top;
        int at = 0;
        for (int child = 1; child < open.Length; child = (2 * at) + 1) {
            if (child + 1 < open.Length && Before(open[child + 1], open[child]))
                child++;
            if (!Before(open[child], last))
                break;
            open[at] = open[child];
            _states[open[at].State].Heap = at;
            at = child;
        }
        open[at] = last;
        _states[last.State].Heap = at;
        return top;
    }
}
