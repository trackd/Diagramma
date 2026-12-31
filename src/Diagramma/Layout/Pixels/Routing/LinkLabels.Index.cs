using System.Numerics;

namespace Diagramma.Layout.Pixels.Routing;

internal static partial class LinkLabels {
    /// <summary>The links' runs, the boxes and the labels by where they lie, so that a label's place is tried against those near it only.</summary>
    internal sealed class Index : IDisposable {
        // The upright runs apart from the others: those that cross a run are then found without the many that lie along it.
        private readonly RectTree _level, _upright, _boxes;
        private readonly RectTree? _labels;
        private readonly List<List<Vector2>> _routes;
        private readonly List<(Vector2 Min, Vector2 Max)> _rects;

        // By run, its link, and its place among the runs of its tree; by link, its first run; by place, the run: the level ones
        // from the front, the upright ones from the back.
        private readonly int[] _links, _places, _first, _byPlace;
        private readonly int _levels;

        /// <param name="routes">The routes, by edge; a route may move, but keeps its number of points.</param>
        /// <param name="sizes">Each edge's label, zero for none.</param>
        /// <param name="boxes">The boxes a label may not cover.</param>
        /// <param name="places">Each label's place, or one near where it will be; empty without labels.</param>
        /// <param name="placed">Whether the labels are in the way from the start on, or each only from its <see cref="SetLabel"/>.</param>
        internal Index(List<List<Vector2>> routes, ReadOnlySpan<Vector2> sizes, List<(Vector2 Min, Vector2 Max)> boxes, ReadOnlySpan<Vector2> places, bool placed) {
            (_routes, _rects) = (routes, boxes);
            _first = ArrayPool<int>.Shared.Rent(routes.Count + 1);
            int runs = 0;
            for (int e = 0; e < routes.Count; e++) {
                _first[e] = runs;
                runs += Math.Max(0, routes[e].Count - 1);
            }
            _links = ArrayPool<int>.Shared.Rent(Math.Max(1, runs));
            _places = ArrayPool<int>.Shared.Rent(Math.Max(1, runs));
            _byPlace = ArrayPool<int>.Shared.Rent(Math.Max(1, runs));
            int level = 0, upright = 0;
            int most = Math.Max(1, Math.Max(runs, Math.Max(boxes.Count, routes.Count)));
            Vector2[] middles = ArrayPool<Vector2>.Shared.Rent(most), labels = ArrayPool<Vector2>.Shared.Rent(most);
            (Vector2 Min, Vector2 Max)[] rects = ArrayPool<(Vector2, Vector2)>.Shared.Rent(most);
            for (int e = 0, run = 0; e < routes.Count; e++) {
                for (int i = 1; i < routes[e].Count; i++, run++) {
                    (Vector2 from, Vector2 to) = (routes[e][i - 1], routes[e][i]);
                    _links[run] = e;
                    _places[run] = IsUpright(from, to) ? runs - ++upright : level++;
                    int place = _places[run];
                    _byPlace[place] = run;
                    rects[place] = (Vector2.Min(from, to), Vector2.Max(from, to));
                    (middles[place], labels[place]) = ((from + to) / 2, Vector2.Max(sizes[e], new(Gap)));
                }
            }
            _level = new RectTree(middles.AsSpan(0, level), rects.AsSpan(0, level), labels.AsSpan(0, level));
            _upright = new RectTree(middles.AsSpan(level, upright), rects.AsSpan(level, upright), labels.AsSpan(level, upright));
            _levels = level;
            for (int i = 0; i < boxes.Count; i++)
                (rects[i], middles[i]) = (boxes[i], (boxes[i].Min + boxes[i].Max) / 2);
            _boxes = new RectTree(middles.AsSpan(0, boxes.Count), rects.AsSpan(0, boxes.Count), []);
            if (!places.IsEmpty) {
                for (int e = 0; e < places.Length; e++)
                    rects[e] = placed && sizes[e] != Vector2.Zero ? (places[e] - (sizes[e] / 2), places[e] + (sizes[e] / 2)) : (new(float.PositiveInfinity), new(float.NegativeInfinity));
                _labels = new RectTree(places, rects.AsSpan(0, places.Length), []);
            }
            ArrayPool<Vector2>.Shared.Return(middles);
            ArrayPool<Vector2>.Shared.Return(labels);
            ArrayPool<(Vector2, Vector2)>.Shared.Return(rects);
        }

        public void Dispose() {
            _level.Dispose();
            _upright.Dispose();
            _boxes.Dispose();
            _labels?.Dispose();
            ArrayPool<int>.Shared.Return(_links);
            ArrayPool<int>.Shared.Return(_places);
            ArrayPool<int>.Shared.Return(_byPlace);
            ArrayPool<int>.Shared.Return(_first);
        }

        internal void SetLabel(int e, Vector2 at, Vector2 size) => _labels!.Set(e, at - (size / 2), at + (size / 2));

        /// <summary>Takes up where a link's route now runs.</summary>
        internal void SetLink(int e, List<Vector2> route) {
            for (int i = 1; i < route.Count; i++) {
                int place = _places[_first[e] + i - 1];
                (Vector2 min, Vector2 max) = (Vector2.Min(route[i - 1], route[i]), Vector2.Max(route[i - 1], route[i]));
                if (place < _levels)
                    _level.Set(place, min, max);
                else
                    _upright.Set(place - _levels, min, max);
            }
        }

        private static bool IsUpright(Vector2 from, Vector2 to) => MathF.Abs(from.X - to.X) < 0.5f;

        private (Vector2 From, Vector2 To) Run(int run) {
            int e = _links[run], i = run - _first[e];
            return (_routes[e][i], _routes[e][i + 1]);
        }

        /// <summary>Whether a label keeps clear of every link but its own; if not, a run in its way, unless that slants.</summary>
        internal bool OffLinks(int e, Vector2 at, Vector2 size, ref int tests, out (Vector2 Min, Vector2 Max)? block) {
            Vector2 min = at - (size / 2), max = at + (size / 2);
            return !Hits(_level, 0, ref tests, out block) && !Hits(_upright, _levels, ref tests, out block);

            bool Hits(RectTree runs, int first, ref int tests, out (Vector2 Min, Vector2 Max)? hit) {
                hit = null;
                RectTree.Walk walk = runs.Near(min, max);
                for (int at = walk.Next(ref tests); at >= 0; at = walk.Next(ref tests)) {
                    int run = _byPlace[first + at];
                    if (_links[run] == e)
                        continue;
                    (Vector2 from, Vector2 to) = Run(run);
                    if (!PixelRoutes.Crosses(from, to, min, max))
                        continue;
                    if (from.X == to.X || from.Y == to.Y)
                        hit = (Vector2.Min(from, to), Vector2.Max(from, to));
                    return true;
                }
                return false;
            }
        }

        /// <summary>
        /// Whether a label keeps clear of the other links, <paramref name="room"/> to the boxes and, with
        /// <paramref name="labels"/>, clear of the other labels, those yet to move included; if not, what is in its way.
        /// </summary>
        internal bool IsClear(int e, Vector2 at, Vector2 size, float room, bool labels, ref int tests, out (Vector2 Min, Vector2 Max)? block) {
            if (!OffLinks(e, at, size, ref tests, out block))
                return false;
            Vector2 min = at - (size / 2), max = at + (size / 2);
            RectTree.Walk walk = _boxes.Near(min - new Vector2(room), max + new Vector2(room));
            for (int box = walk.Next(ref tests); box >= 0; box = walk.Next(ref tests)) {
                (Vector2 low, Vector2 high) = (_rects[box].Min - new Vector2(room), _rects[box].Max + new Vector2(room));
                if (!Overlap(low, high))
                    continue;
                block = (low, high);
                return false;
            }
            if (!labels)
                return true;
            walk = _labels!.Near(min, max);
            for (int other = walk.Next(ref tests); other >= 0; other = walk.Next(ref tests)) {
                (Vector2 low, Vector2 high) = _labels.Rect(other);
                if (other == e || !Overlap(low, high))
                    continue;
                block = (low, high);
                return false;
            }
            return true;

            bool Overlap(Vector2 low, Vector2 high) {
                return min.X < high.X && low.X < max.X && min.Y < high.Y && low.Y < max.Y;
            }
        }

        /// <summary>Whether a run goes through a box.</summary>
        internal bool Boxed(Vector2 from, Vector2 to, ref int tests) {
            RectTree.Walk walk = _boxes.Near(Vector2.Min(from, to), Vector2.Max(from, to));
            for (int box = walk.Next(ref tests); box >= 0; box = walk.Next(ref tests)) {
                if (PixelRoutes.Crosses(from, to, _rects[box].Min + Vector2.One, _rects[box].Max - Vector2.One))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Whether another link runs along a run of <paramref name="e"/>, nearer than <paramref name="near"/> and so under its
        /// label; <paramref name="widest"/> is then the breadth of the widest label among them, at least <paramref name="breadth"/>.
        /// </summary>
        internal bool Shared(int e, Vector2 from, Vector2 to, bool upright, float near, float breadth, ref int tests, out float widest) {
            Vector2 room = upright ? new(near, 0) : new(0, near), low = Vector2.Min(from, to), high = Vector2.Max(from, to);
            bool shared = false;
            widest = breadth;
            bool all = false;
            RectTree tree = _level;
            RectTree.Walk walk = tree.Near(low - room, high + room);
            while (true) {
                // Once one is found, only those with a wider label matter.
                Vector2 wider = !shared ? new(-1) : upright ? new(widest, float.PositiveInfinity) : new(float.PositiveInfinity, widest);
                int at = walk.Next(ref tests, wider);
                if (at < 0) {
                    if (all)
                        return shared;
                    (all, tree) = (true, _upright);
                    walk = tree.Near(low - room, high + room);
                    continue;
                }
                int run = _byPlace[all ? _levels + at : at];
                (Vector2 a, Vector2 b) = Run(run);
                if (_links[run] == e || !(upright ? MathF.Abs(a.X - from.X) < near && MathF.Abs(b.X - from.X) < near && MathF.Min(a.Y, b.Y) < high.Y && MathF.Max(a.Y, b.Y) > low.Y
                    : MathF.Abs(a.Y - from.Y) < near && MathF.Abs(b.Y - from.Y) < near && MathF.Min(a.X, b.X) < high.X && MathF.Max(a.X, b.X) > low.X)) {
                    continue;
                }

                shared = true;
                widest = MathF.Max(widest, upright ? tree.Size(at).X : tree.Size(at).Y);
            }
        }

        /// <summary>How many right-angled runs of other links cross a run within both; counts no further than <paramref name="most"/>.</summary>
        internal int Crossings(int e, Vector2 from, Vector2 to, int most, ref int tests) {
            int crossings = 0;
            bool level = !IsUpright(from, to);
            // Those at its ends do not cross it, and many links may start at one point.
            Vector2 inside = level ? new(0.5f, 0) : new(0, 0.5f);
            RectTree.Walk walk = (level ? _upright : _level).Near(Vector2.Min(from, to) + inside, Vector2.Max(from, to) - inside);
            for (int at = most > 0 ? walk.Next(ref tests) : -1; at >= 0 && crossings < most; at = walk.Next(ref tests)) {
                int run = _byPlace[level ? _levels + at : at];
                if (_links[run] == e)
                    continue;
                (Vector2 a, Vector2 b) = Run(run);
                crossings += (level ? Cut(a, b, from, to) : Cut(from, to, a, b)) ? 1 : 0;
            }
            return crossings;

            static bool Cut(Vector2 a, Vector2 b, Vector2 c, Vector2 d) {
                return a.X > MathF.Min(c.X, d.X) + 0.5f && a.X < MathF.Max(c.X, d.X) - 0.5f && c.Y > MathF.Min(a.Y, b.Y) + 0.5f && c.Y < MathF.Max(a.Y, b.Y) - 0.5f;
            }
        }
    }
}
