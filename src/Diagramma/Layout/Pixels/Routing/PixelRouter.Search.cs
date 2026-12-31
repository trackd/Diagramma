using System.Numerics;

namespace Diagramma.Layout.Pixels.Routing;

/// <summary>
/// What the grid search reads without building the grid: the lines beside every box, kept sorted per clearance and updated as
/// boxes are added; the boxes, groups and earlier routes indexed by where they are, so a step's cost is worked out when the
/// search first takes it; and the cost of each state reached, in a table that holds only those. A route touches the boxes near
/// the states it reaches rather than every cell of a grid over every box, with the same costs, in the same order, as before.
/// </summary>
internal sealed partial class PixelRouter {
    /// <summary>The most states one search reaches before it gives up, as when there is no way around.</summary>
    private const int MostStates = 1 << 21;
    private static int s_routers;
    private readonly int _id = Interlocked.Increment(ref s_routers);

    [ThreadStatic]
    private static SearchScratch? t_search;

    /// <summary>This thread's scratch, set up for this router.</summary>
    private SearchScratch Scratch() {
        SearchScratch scratch = t_search ??= new();
        if (scratch.Owner != _id || scratch.Boxes.Built > _boxes.Count || scratch.Areas.Built > _areas.Count || scratch.Used.Indexed > _used.Count) {
            scratch.Owner = _id;
            scratch.Boxes.Reset();
            scratch.Areas.Reset();
            scratch.Used.Reset();
            scratch.Sets.Clear();
        }
        scratch.Boxes.Sync(_boxes);
        scratch.Areas.Sync(_areas);
        scratch.Used.Sync(_used, distinct: _crossing == 0);
        return scratch;
    }

    private sealed class SearchScratch {
        internal int Owner;
        internal float[] Xs = new float[64], Ys = new float[64];
        internal readonly List<LineSet> Sets = [];
        internal readonly RectIndex Boxes = new(), Areas = new();
        internal readonly SegmentIndex Used = new();
        internal readonly List<int> Hits = [];
        /// <summary>The boxes and groups the last step was tested against, for <see cref="SearchWork"/>.</summary>
        internal int Looked;
        internal readonly RouteQueue Open = new();
        /// <summary>Each step's cost once worked out in this search, by its cell and axis: a step is reached from several states.</summary>
        internal readonly Dictionary<long, float> Steps = [];
    }

    /// <summary>
    /// The sorted lines beside boxes then groups at one clearance on both axes. Of equal lines the first added is kept, as the
    /// sorted set the grid was read from kept it.
    /// </summary>
    private sealed class LineSet {
        internal float Clearance;
        internal int Boxes, Areas;
        internal readonly Axis X = new(), Y = new();

        internal sealed class Axis {
            internal float[] Values = new float[64];
            internal int[] Order = new int[64];
            internal int Count;

            /// <summary>Adds a line; <paramref name="order"/> says which of equal lines came first.</summary>
            internal void Insert(float value, int order) {
                int at = Array.BinarySearch(Values, 0, Count, value);
                if (at >= 0) {
                    if (order < Order[at])
                        (Values[at], Order[at]) = (value, order);
                    return;
                }
                at = ~at;
                Grow(Count + 1);
                Array.Copy(Values, at, Values, at + 1, Count - at);
                Array.Copy(Order, at, Order, at + 1, Count - at);
                (Values[at], Order[at]) = (value, order);
                Count++;
            }

            internal void Grow(int size) {
                if (Values.Length >= size)
                    return;
                int length = Math.Max(size, Values.Length * 2);
                Array.Resize(ref Values, length);
                Array.Resize(ref Order, length);
            }

            /// <summary>Sorts lines appended past <see cref="Count"/> in with the rest and keeps one of each.</summary>
            internal void Settle(int appended) {
                int total = Count + appended;
                Array.Sort(Values, Order, 0, total);
                int kept = 0;
                for (int i = 0; i < total; i++) {
                    if (kept > 0 && Values[kept - 1].CompareTo(Values[i]) == 0) {
                        if (Order[i] < Order[kept - 1])
                            (Values[kept - 1], Order[kept - 1]) = (Values[i], Order[i]);
                        continue;
                    }
                    (Values[kept], Order[kept]) = (Values[i], Order[i]);
                    kept++;
                }
                Count = kept;
            }
        }
    }

    /// <summary>The lines at this clearance, brought up to date with the boxes and groups added since.</summary>
    private LineSet Lines(SearchScratch scratch, float clearance) {
        LineSet? set = null;
        foreach (LineSet candidate in scratch.Sets) {
            if (candidate.Clearance.Equals(clearance))
                set = candidate;
        }

        if (set is null) {
            set = new LineSet { Clearance = clearance };
            if (scratch.Sets.Count >= 8)
                scratch.Sets.RemoveAt(0);
            scratch.Sets.Add(set);
        }
        int boxes = _boxes.Count - set.Boxes, areas = _areas.Count - set.Areas;
        if (boxes + areas == 0)
            return set;
        // Box lines come before group lines, each in the order added.
        const int AreaOrder = 1 << 30;
        if (boxes + areas > 32) {
            foreach (LineSet.Axis axis in (ReadOnlySpan<LineSet.Axis>)[set.X, set.Y]) {
                bool x = axis == set.X;
                axis.Grow(axis.Count + ((boxes + areas) * 2));
                int added = 0;
                for (int i = set.Boxes; i < _boxes.Count; i++)
                    Append(axis, x, _boxes[i], i * 2, ref added);
                for (int i = set.Areas; i < _areas.Count; i++)
                    Append(axis, x, _areas[i], AreaOrder + (i * 2), ref added);
                axis.Settle(added);
            }
        }
        else {
            for (int i = set.Boxes; i < _boxes.Count; i++)
                Insert(set, _boxes[i], i * 2);
            for (int i = set.Areas; i < _areas.Count; i++)
                Insert(set, _areas[i], AreaOrder + (i * 2));
        }
        (set.Boxes, set.Areas) = (_boxes.Count, _areas.Count);
        return set;

        void Append(LineSet.Axis axis, bool x, (Vector2 Min, Vector2 Max) box, int order, ref int added) {
            int at = axis.Count + added;
            axis.Values[at] = (x ? box.Min.X : box.Min.Y) - clearance;
            axis.Order[at] = order;
            axis.Values[at + 1] = (x ? box.Max.X : box.Max.Y) + clearance;
            axis.Order[at + 1] = order + 1;
            added += 2;
        }

        void Insert(LineSet set, (Vector2 Min, Vector2 Max) box, int order) {
            set.X.Insert(box.Min.X - clearance, order);
            set.X.Insert(box.Max.X + clearance, order + 1);
            set.Y.Insert(box.Min.Y - clearance, order);
            set.Y.Insert(box.Max.Y + clearance, order + 1);
        }
    }

    /// <summary>
    /// One route's lines on an axis into <paramref name="lines"/>: its two ends, then the lines beside boxes and groups, and a
    /// line past an end that no box lies beyond.
    /// </summary>
    private static int Lines(LineSet.Axis axis, float from, float to, float clearance, ref float[] lines) {
        if (lines.Length < axis.Count + 4)
            lines = new float[Math.Max(axis.Count + 4, lines.Length * 2)];
        Array.Copy(axis.Values, lines, axis.Count);
        int count = axis.Count;
        Put(lines, from, ref count, true);
        if (to.CompareTo(from) != 0)
            Put(lines, to, ref count, true);
        // A point has no surrounding box to provide escape and approach lines.
        float low = MathF.Min(from, to), high = MathF.Max(from, to);
        if (lines[0] >= low)
            Put(lines, low - clearance, ref count, false);
        if (lines[count - 1] <= high)
            Put(lines, high + clearance, ref count, false);
        return count;

        // An end wins over an equal box line, being added first.
        static void Put(float[] lines, float value, ref int count, bool wins) {
            int at = Array.BinarySearch(lines, 0, count, value);
            if (at >= 0) {
                if (wins)
                    lines[at] = value;
                return;
            }
            at = ~at;
            Array.Copy(lines, at, lines, at + 1, count - at);
            lines[at] = value;
            count++;
        }
    }

    /// <summary>Rectangles by the square buckets they cover; those added since the last build are looked through one by one.</summary>
    private sealed class RectIndex {
        internal int Built;
        private float _left, _top, _size = 1;
        private int _columns, _rows;
        private int[] _start = new int[1], _items = [];

        internal void Reset() => Built = _columns = _rows = 0;

        internal void Sync(List<(Vector2 Min, Vector2 Max)> rects) {
            if (rects.Count - Built > Math.Max(16, Built / 4))
                Build(rects);
        }

        private void Build(List<(Vector2 Min, Vector2 Max)> rects) {
            Vector2 low = new(float.PositiveInfinity), high = new(float.NegativeInfinity), sizes = Vector2.Zero;
            foreach ((Vector2 min, Vector2 max) in rects) {
                (low, high) = (Vector2.Min(low, min), Vector2.Max(high, max));
                sizes += Vector2.Max(Vector2.Zero, max - min);
            }
            Vector2 span = Vector2.Max(high - low, Vector2.One), average = sizes / rects.Count;
            // About one rectangle a bucket, and no smaller than a rectangle.
            _size = MathF.Max(1, MathF.Max(MathF.Sqrt(span.X * span.Y / rects.Count), MathF.Max(average.X, average.Y)));
            while ((((long)(span.X / _size) + 1) * ((long)(span.Y / _size) + 1)) > (rects.Count * 4L) + 16)
                _size *= 2;
            (_left, _top) = (low.X, low.Y);
            _columns = (int)(span.X / _size) + 1;
            _rows = (int)(span.Y / _size) + 1;
            int buckets = _columns * _rows;
            if (_start.Length < buckets + 1)
                _start = new int[buckets + 1];
            Array.Clear(_start, 0, buckets + 1);
            for (int pass = 0; pass < 2; pass++) {
                for (int i = 0; i < rects.Count; i++) {
                    (int x0, int y0, int x1, int y1) = Cover(rects[i].Min, rects[i].Max);
                    for (int y = y0; y <= y1; y++) {
                        for (int x = x0; x <= x1; x++) {
                            int bucket = (y * _columns) + x;
                            if (pass == 0)
                                _start[bucket + 1]++;
                            else
                                _items[_start[bucket]++] = i;
                        }
                    }
                }
                if (pass == 0) {
                    for (int b = 0; b < buckets; b++)
                        _start[b + 1] += _start[b];
                    if (_items.Length < _start[buckets])
                        _items = new int[Math.Max(_start[buckets], _items.Length * 2)];
                }
            }
            // The second pass moved each bucket's start to its end.
            for (int b = buckets; b > 0; b--)
                _start[b] = _start[b - 1];
            _start[0] = 0;
            Built = rects.Count;
        }

        private (int X0, int Y0, int X1, int Y1) Cover(Vector2 min, Vector2 max) => (
            Math.Clamp((int)MathF.Floor((min.X - _left) / _size), 0, _columns - 1), Math.Clamp((int)MathF.Floor((min.Y - _top) / _size), 0, _rows - 1),
            Math.Clamp((int)MathF.Floor((max.X - _left) / _size), 0, _columns - 1), Math.Clamp((int)MathF.Floor((max.Y - _top) / _size), 0, _rows - 1));

        /// <summary>Every rectangle that may meet the area, some more than once, the rest not.</summary>
        internal void Near(int count, Vector2 min, Vector2 max, List<int> hits) {
            hits.Clear();
            if (Built > 0 && max.X >= _left && max.Y >= _top && min.X <= _left + (_columns * _size) && min.Y <= _top + (_rows * _size)) {
                (int x0, int y0, int x1, int y1) = Cover(min, max);
                for (int y = y0; y <= y1; y++) {
                    for (int x = x0; x <= x1; x++) {
                        for (int at = _start[(y * _columns) + x], last = _start[(y * _columns) + x + 1]; at < last; at++)
                            hits.Add(_items[at]);
                    }
                }
            }
            for (int i = Built; i < count; i++)
                hits.Add(i);
        }
    }

    /// <summary>Earlier routes' runs by the line they lie on: upright runs by their x, the others by their y, in 8 px buckets.</summary>
    private sealed class SegmentIndex {
        internal int Indexed;
        private readonly Dictionary<int, int> _heads = [];
        private int[] _next = new int[64];
        /// <summary>The runs that are looked at, by their place among those added.</summary>
        internal readonly List<int> Kept = [];

        internal void Reset() {
            Indexed = 0;
            _heads.Clear();
            Kept.Clear();
        }

        /// <summary>Takes in the runs added since; with <paramref name="distinct"/>, for costs that count one run along a step at most, not one that lies on another.</summary>
        internal void Sync(List<(Vector2 From, Vector2 To)> used, bool distinct) {
            for (; Indexed < used.Count; Indexed++) {
                (Vector2 from, Vector2 to) = used[Indexed];
                bool vertical = MathF.Abs(from.X - to.X) < 0.01f;
                int key = Key(Bucket(vertical ? MathF.Min(from.X, to.X) : MathF.Min(from.Y, to.Y)), vertical);
                if (_next.Length <= Indexed)
                    Array.Resize(ref _next, _next.Length * 2);
                int head = _heads.GetValueOrDefault(key, -1);
                if (distinct && Holds(used, head, vertical, Vector2.Min(from, to), Vector2.Max(from, to)))
                    continue;
                _next[Indexed] = head;
                _heads[key] = Indexed;
                Kept.Add(Indexed);
            }
        }

        private bool Holds(List<(Vector2 From, Vector2 To)> used, int at, bool vertical, Vector2 low, Vector2 high) {
            for (; at >= 0; at = _next[at]) {
                (Vector2 from, Vector2 to) = used[at];
                Vector2 lower = Vector2.Min(from, to), upper = Vector2.Max(from, to);
                if (vertical ? lower.X == low.X && lower.Y <= low.Y && upper.Y >= high.Y : lower.Y == low.Y && lower.X <= low.X && upper.X >= high.X)
                    return true;
            }
            return false;
        }

        // Far out all runs share the last bucket: no larger number than a loop over buckets can step past, nor one whose key overflows.
        private static int Bucket(float value) => (int)Math.Clamp(MathF.Floor(value / 8), -Farthest, Farthest);

        private const float Farthest = 1 << 29;

        private static int Key(int bucket, bool vertical) => (bucket * 2) + (vertical ? 1 : 0);

        /// <summary>
        /// Whether a run of the step's kind lies along the step from (<paramref name="x0"/>, <paramref name="y0"/>) to
        /// (<paramref name="x1"/>, <paramref name="y1"/>), as <see cref="StepCost"/> costs it.
        /// </summary>
        internal bool AnyAlong(List<(Vector2 From, Vector2 To)> used, bool down, float x0, float y0, float x1, float y1) {
            float line = down ? x0 : y0;
            for (int bucket = Bucket(line - 3), last = Bucket(line + 3); bucket <= last; bucket++) {
                if (!_heads.TryGetValue(Key(bucket, down), out int at))
                    continue;
                for (; at >= 0; at = _next[at]) {
                    (Vector2 from, Vector2 to) = used[at];
                    if ((MathF.Abs(from.X - to.X) < 0.01f) != down)
                        continue;
                    Vector2 low = Vector2.Min(from, to), high = Vector2.Max(from, to);
                    bool along = down
                        ? MathF.Min(high.Y, y1) - MathF.Max(low.Y, y0) > 0.5f && MathF.Abs(x0 - low.X) < 3
                        : MathF.Abs(y0 - low.Y) < 3 && MathF.Min(high.X, x1) - MathF.Max(low.X, x0) > 0.5f;
                    if (along)
                        return true;
                }
            }
            return false;
        }

        /// <summary>Adds the runs of one kind whose line lies between <paramref name="low"/> and <paramref name="high"/>, and more.</summary>
        internal void Near(bool vertical, float low, float high, List<int> hits) {
            int first = Bucket(low), last = Bucket(high);
            // The caller puts what it gets in order, so a long stretch may as well be looked up from the few buckets there are.
            if (last - first > _heads.Count) {
                foreach ((int key, int head) in _heads) {
                    if ((key & 1) == (vertical ? 1 : 0) && key >> 1 >= first && key >> 1 <= last) {
                        for (int at = head; at >= 0; at = _next[at])
                            hits.Add(at);
                    }
                }

                return;
            }
            for (int bucket = first; bucket <= last; bucket++) {
                if (_heads.TryGetValue(Key(bucket, vertical), out int at)) {
                    for (; at >= 0; at = _next[at])
                        hits.Add(at);
                }
            }
        }
    }

    /// <summary>
    /// What a step costs beyond its length: infinite through a box, 4 a pixel inside a group neither end is in, and for
    /// running along or (under <see cref="Apart"/>) across an earlier route, as the grid marked it, applied in the same order.
    /// </summary>
    private float StepCost(SearchScratch scratch, float[] xs, float[] ys, int x, int y, bool down, Vector2 start, Vector2 end, float clearance) {
        // The step: along row y from column x to x + 1, or down column x from row y to y + 1.
        float x0 = xs[x], y0 = ys[y], x1 = down ? x0 : xs[x + 1], y1 = down ? ys[y + 1] : y0;
        List<int> hits = scratch.Hits;
        Vector2 reach = new((clearance / 2) + 1);
        scratch.Boxes.Near(_boxes.Count, new Vector2(x0, y0) - reach, new Vector2(x1, y1) + reach, hits);
        scratch.Looked = hits.Count;
        foreach (int i in hits) {
            (Vector2 min, Vector2 max) = _boxes[i];
            // A box is in the way when a step comes closer than half the clearance.
            if (Enters(min - new Vector2(clearance / 2), max + new Vector2(clearance / 2)))
                return float.PositiveInfinity;
        }
        float cost = 0;
        scratch.Areas.Near(_areas.Count, new Vector2(x0, y0) - Vector2.One, new Vector2(x1, y1) + Vector2.One, hits);
        scratch.Looked += hits.Count;
        if (hits.Count > 0) {
            Ordered(hits);
            foreach (int i in hits) {
                (Vector2 min, Vector2 max) = _areas[i];
                if (!Holds(min, max, start) && !Holds(min, max, end) && Enters(min, max))
                    cost += 0 + (4 * (down ? y1 - y0 : x1 - x0));
            }
        }
        hits.Clear();
        // Where crossings cost nothing only whether some run lies along the step counts: the cost takes that at most once, in any order.
        if (_crossing == 0)
            return scratch.Used.AnyAlong(_used, down, x0, y0, x1, y1) ? MathF.Max(cost, _shared) : cost;
        // Runs along the step's line, and where crossings cost the runs across it.
        scratch.Used.Near(down, (down ? x0 : y0) - 3, (down ? x0 : y0) + 3, hits);
        if (_crossing > 0)
            scratch.Used.Near(!down, down ? y0 : x0, down ? y1 : x1, hits);
        if (hits.Count == 0)
            return cost;
        Ordered(hits);
        foreach (int i in hits) {
            (Vector2 from, Vector2 to) = _used[i];
            bool vertical = MathF.Abs(from.X - to.X) < 0.01f;
            Vector2 low = Vector2.Min(from, to), high = Vector2.Max(from, to);
            if (vertical == down) {
                bool along = down
                    ? MathF.Min(high.Y, y1) - MathF.Max(low.Y, y0) > 0.5f && MathF.Abs(x0 - low.X) < 3
                    : MathF.Abs(y0 - low.Y) < 3 && MathF.Min(high.X, x1) - MathF.Max(low.X, x0) > 0.5f;
                if (along)
                    cost = MathF.Max(cost, _shared);
            }
            // Mermaid's `crossingPenalty`: every step across the earlier route.
            else if (_crossing > 0 && (vertical
                ? y0 > low.Y + 0.01f && y0 < high.Y - 0.01f && x0 < low.X - 0.01f && x1 > low.X + 0.01f
                : x0 > low.X + 0.01f && x0 < high.X - 0.01f && y0 < low.Y - 0.01f && y1 > low.Y + 0.01f)) {
                cost += _crossing;
            }
        }
        return cost;

        // As the grid marked a rectangle: a step along a row inside it, or down a column inside it, that enters it.
        bool Enters(Vector2 min, Vector2 max) {
            return down
            ? y0 < max.Y && y1 > min.Y && x0 < max.X && x0 > min.X
            : y0 < max.Y && y0 > min.Y && x0 < max.X && x1 > min.X;
        }

        static bool Holds(Vector2 min, Vector2 max, Vector2 point) {
            return point.X >= min.X - 0.1f && point.X <= max.X + 0.1f && point.Y >= min.Y - 0.1f && point.Y <= max.Y + 0.1f;
        }

        // In the order added, each once.
        static void Ordered(List<int> hits) {
            hits.Sort();
            int kept = 0;
            for (int i = 0; i < hits.Count; i++) {
                if (kept == 0 || hits[kept - 1] != hits[i])
                    hits[kept++] = hits[i];
            }

            hits.RemoveRange(kept, hits.Count - kept);
        }
    }

    /// <summary>
    /// The cost and the state before of every state a search reaches: arrays over the whole grid, with the steps' costs after
    /// them, when it has at most <see cref="DenseStates"/> states, else a table that holds only those reached. The arrays are filled a
    /// page at a time as the search comes to it, so that a short search on a large grid costs no more than on a small one. Rented for one search.
    /// </summary>
    private struct StateTable {
        /// <summary>The most states searched over arrays; past that only the states reached are kept.</summary>
        internal static long DenseStates = 1 << 22;
        // Dense: each state's cost, then each cell's step right, then step down; each state's state before.
        private float[] _costs;
        private int[] _before;
        private int _offset;
        // Dense: which pages of the costs are filled, and whether the steps' costs are marked on the whole grid.
        private const int PageBits = 8;
        private bool[] _filled;
        internal bool Marked;
        // Hashed: each slot's state then the state before it; -1 marks a free slot.
        private long[] _slots;
        private int _mask;
        internal int Count;
        internal bool Dense;

        /// <summary>What a step costs, NaN when that is not worked out yet: by its cell, the steps down after those right.</summary>
        internal readonly ref float StepAt(int step) {
            int at = _offset + step;
            if (!_filled[at >> PageBits])
                Fill(at >> PageBits);
            return ref _costs[at];
        }

        /// <summary>The steps' costs, to be marked on the whole grid at once.</summary>
        internal Span<float> MarkSteps(int cells) {
            Marked = true;
            // The page the states end in holds steps too.
            if (!_filled[_offset >> PageBits])
                Fill(_offset >> PageBits);
            _filled.AsSpan(_offset >> PageBits, ((_offset + (cells * 2) - 1) >> PageBits) - (_offset >> PageBits) + 1).Fill(true);
            Span<float> steps = _costs.AsSpan(_offset, cells * 2);
            steps.Clear();
            return steps;
        }

        private readonly void Fill(int page) {
            _filled[page] = true;
            int from = page << PageBits, to = Math.Min(_costs.Length, from + (1 << PageBits)), states = Math.Clamp(_offset, from, to);
            _costs.AsSpan(from..states).Fill(float.PositiveInfinity);
            _costs.AsSpan(states..to).Fill(float.NaN);
        }

        internal static StateTable Rent(long states, int cells) {
            var table = new StateTable { Dense = states <= DenseStates, _slots = [], _before = [], _filled = [] };
            if (table.Dense) {
                int count = (int)states;
                table._offset = count;
                table._costs = ArrayPool<float>.Shared.Rent(count + (cells * 2));
                table._before = ArrayPool<int>.Shared.Rent(count);
                int pages = ((count + (cells * 2)) >> PageBits) + 1;
                table._filled = ArrayPool<bool>.Shared.Rent(pages);
                table._filled.AsSpan(0, pages).Clear();
                return table;
            }
            table._mask = 1023;
            table._slots = ArrayPool<long>.Shared.Rent(2048);
            table._costs = ArrayPool<float>.Shared.Rent(1024);
            Array.Fill(table._slots, -1, 0, 2048);
            return table;
        }

        private readonly int Find(long state) {
            int at = (int)(((ulong)state * 0x9E3779B97F4A7C15UL) >> 40) & _mask;
            while (_slots[at * 2] != -1 && _slots[at * 2] != state)
                at = (at + 1) & _mask;
            return at;
        }

        internal readonly float Cost(long state) {
            if (Dense)
                return _filled[state >> PageBits] ? _costs[state] : float.PositiveInfinity;
            int at = Find(state);
            return _slots[at * 2] == -1 ? float.PositiveInfinity : _costs[at];
        }

        /// <summary>The state before one that is set.</summary>
        internal readonly long Before(long state) {
            if (Dense)
                return _before[state];
            int at = Find(state);
            return _slots[at * 2] == -1 ? -1 : _slots[(at * 2) + 1];
        }

        internal void Set(long state, float cost, long before) {
            if (Dense) {
                if (!_filled[state >> PageBits])
                    Fill((int)(state >> PageBits));
                (_costs[state], _before[state]) = (cost, (int)before);
                return;
            }
            int at = Find(state);
            if (_slots[at * 2] == -1) {
                if ((Count + 1) * 2 > _mask + 1) {
                    Grow();
                    at = Find(state);
                }
                Count++;
                _slots[at * 2] = state;
            }
            _slots[(at * 2) + 1] = before;
            _costs[at] = cost;
        }

        private void Grow() {
            long[] slots = _slots;
            float[] costs = _costs;
            int size = (_mask + 1) * 2;
            _slots = ArrayPool<long>.Shared.Rent(size * 2);
            _costs = ArrayPool<float>.Shared.Rent(size);
            Array.Fill(_slots, -1, 0, size * 2);
            int old = _mask + 1;
            _mask = size - 1;
            for (int i = 0; i < old; i++) {
                if (slots[i * 2] == -1)
                    continue;
                int at = Find(slots[i * 2]);
                (_slots[at * 2], _slots[(at * 2) + 1], _costs[at]) = (slots[i * 2], slots[(i * 2) + 1], costs[i]);
            }
            ArrayPool<long>.Shared.Return(slots);
            ArrayPool<float>.Shared.Return(costs);
        }

        internal readonly void Return() {
            ArrayPool<float>.Shared.Return(_costs);
            if (Dense) {
                ArrayPool<int>.Shared.Return(_before);
                ArrayPool<bool>.Shared.Return(_filled);
            }
            else {
                ArrayPool<long>.Shared.Return(_slots);
            }
        }
    }

    /// <summary>
    /// Marks what every step right and every step down costs beyond its length, as <see cref="StepCost"/> works it out, on the
    /// whole grid: each box, group and earlier route only over the rows and columns it reaches, found by binary search, and
    /// in the order added, so each step adds up the same.
    /// </summary>
    private void Mark(float[] xs, float[] ys, int columns, int rows, Span<float> steps, int cells, Vector2 start, Vector2 end, float clearance) {
        Span<float> right = steps[..cells], down = steps[cells..(cells * 2)];
        // A box is in the way when a step comes closer than half the clearance.
        foreach ((Vector2 min, Vector2 max) in _boxes)
            Block(min - new Vector2(clearance / 2), max + new Vector2(clearance / 2), right, down, true);
        foreach ((Vector2 min, Vector2 max) in _areas) {
            if (!Holds(min, max, start) && !Holds(min, max, end))
                Block(min, max, right, down, false);
        }

        foreach (int run in Scratch().Used.Kept) {
            (Vector2 from, Vector2 to) = _used[run];
            bool vertical = MathF.Abs(from.X - to.X) < 0.01f;
            Vector2 low = Vector2.Min(from, to), high = Vector2.Max(from, to);
            if (vertical) {
                // Steps down along it, then (where crossings cost) steps right across it.
                int y0 = Math.Max(0, Above(ys, rows, low.Y - 1) - 1), y1 = Math.Min(rows - 2, Below(ys, rows, high.Y + 1) - 1);
                int x0 = Above(xs, columns, low.X - 4), x1 = Below(xs, columns, low.X + 4) - 1;
                for (int y = y0; y <= y1; y++) {
                    if (MathF.Min(high.Y, ys[y + 1]) - MathF.Max(low.Y, ys[y]) <= 0.5f)
                        continue;
                    for (int x = x0; x <= x1; x++) {
                        if (MathF.Abs(xs[x] - low.X) < 3)
                            down[(y * columns) + x] = MathF.Max(down[(y * columns) + x], _shared);
                    }
                }
                if (_crossing == 0)
                    continue;
                // Mermaid's `crossingPenalty`: every step across the earlier route.
                float before = low.X - 0.01f, after = low.X + 0.01f;
                int r0 = Above(ys, rows, low.Y + 0.01f), r1 = Below(ys, rows, high.Y - 0.01f) - 1;
                int c0 = Math.Max(0, Above(xs, columns, after) - 1), c1 = Math.Min(columns - 2, Below(xs, columns, before) - 1);
                for (int y = r0; y <= r1; y++) {
                    for (int x = c0; x <= c1; x++)
                        right[(y * columns) + x] += _crossing;
                }
            }
            else {
                int y0 = Above(ys, rows, low.Y - 4), y1 = Below(ys, rows, low.Y + 4) - 1;
                int x0 = Math.Max(0, Above(xs, columns, low.X - 1) - 1), x1 = Math.Min(columns - 2, Below(xs, columns, high.X + 1) - 1);
                for (int y = y0; y <= y1; y++) {
                    if (MathF.Abs(ys[y] - low.Y) >= 3)
                        continue;
                    for (int x = x0; x <= x1; x++) {
                        if (MathF.Min(high.X, xs[x + 1]) - MathF.Max(low.X, xs[x]) > 0.5f)
                            right[(y * columns) + x] = MathF.Max(right[(y * columns) + x], _shared);
                    }
                }
                if (_crossing == 0)
                    continue;
                float before = low.Y - 0.01f, after = low.Y + 0.01f;
                int c0 = Above(xs, columns, low.X + 0.01f), c1 = Below(xs, columns, high.X - 0.01f) - 1;
                int r0 = Math.Max(0, Above(ys, rows, after) - 1), r1 = Math.Min(rows - 2, Below(ys, rows, before) - 1);
                for (int x = c0; x <= c1; x++) {
                    for (int y = r0; y <= r1; y++)
                        down[(y * columns) + x] += _crossing;
                }
            }
        }

        // Every step that enters a rectangle: in the way, or 4 a pixel of the step.
        void Block(Vector2 min, Vector2 max, Span<float> right, Span<float> down, bool box) {
            int above = Above(ys, rows, min.Y), below = Below(ys, rows, max.Y);
            int left = Above(xs, columns, min.X), before = Below(xs, columns, max.X);
            // Steps right along the rows inside, from the column before the first inside.
            for (int y = above; y < below; y++) {
                for (int x = Math.Max(0, left - 1); x < before && x + 1 < columns; x++)
                    right[(y * columns) + x] += box ? float.PositiveInfinity : 0 + (4 * (xs[x + 1] - xs[x]));
            }
            // Steps down the columns inside, from the row before the first inside.
            for (int y = Math.Max(0, above - 1); y < below && y + 1 < rows; y++) {
                for (int x = left; x < before; x++)
                    down[(y * columns) + x] += box ? float.PositiveInfinity : 0 + (4 * (ys[y + 1] - ys[y]));
            }
        }

        static bool Holds(Vector2 min, Vector2 max, Vector2 point) {
            return point.X >= min.X - 0.1f && point.X <= max.X + 0.1f && point.Y >= min.Y - 0.1f && point.Y <= max.Y + 0.1f;
        }
    }

    /// <summary>The first line above <paramref name="value"/>.</summary>
    private static int Above(float[] lines, int count, float value) {
        int low = 0, high = count;
        while (low < high) {
            int middle = (low + high) >>> 1;
            if (lines[middle] > value)
                high = middle;
            else
                low = middle + 1;
        }
        return low;
    }

    /// <summary>The first line at or above <paramref name="value"/>: the lines before it are below.</summary>
    private static int Below(float[] lines, int count, float value) {
        int low = 0, high = count;
        while (low < high) {
            int middle = (low + high) >>> 1;
            if (lines[middle] >= value)
                high = middle;
            else
                low = middle + 1;
        }
        return low;
    }
}
