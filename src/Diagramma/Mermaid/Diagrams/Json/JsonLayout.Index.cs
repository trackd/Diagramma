using System.Numerics;

namespace Diagramma.Mermaid.Diagrams.Json;

internal sealed partial class JsonLayout {
    /// <summary>
    /// What lies near a line, for the engines whose links are routed after the boxes are placed. Spans on one axis, sorted by where they
    /// start, each with the furthest end among it and those before: those that reach a stretch follow each other from the first that ends late enough.
    /// </summary>
    private sealed class SpanIndex {
        private readonly List<(float Low, float High, int Id)> _spans = [];
        private float[] _reach = [];

        internal void Clear() => _spans.Clear();

        internal void Add(float low, float high, int id) => _spans.Add((low, high, id));

        internal void Sort() {
            _spans.Sort(static (a, b) => a.Low.CompareTo(b.Low));
            if (_reach.Length < _spans.Count)
                _reach = new float[_spans.Count];
            float reach = float.NegativeInfinity;
            for (int i = 0; i < _spans.Count; i++)
                _reach[i] = reach = MathF.Max(reach, _spans[i].High);
        }

        /// <summary>The first place whose spans may reach <paramref name="low"/>.</summary>
        internal int First(float low) {
            int from = 0, to = _spans.Count;
            while (from < to) {
                int middle = (from + to) / 2;
                if (_reach[middle] < low)
                    from = middle + 1;
                else
                    to = middle;
            }
            return from;
        }

        /// <summary>The next span from <paramref name="at"/> on that touches the stretch, or -1.</summary>
        internal int Next(ref int at, float low, float high) {
            while (at < _spans.Count && _spans[at].Low <= high) {
                (_, float end, int id) = _spans[at++];
                if (end >= low)
                    return id;
            }
            return -1;
        }
    }

    /// <summary>The boxes across and down, once they are placed for good; null while they may still move.</summary>
    private (SpanIndex Across, SpanIndex Down)? _placed;

    private void IndexBoxes() {
        (SpanIndex across, SpanIndex down) = (new(), new());
        for (int i = 0; i < _boxes.Count; i++) {
            LayeredGraph.Item item = _graph.Items[i];
            across.Add(item.Left - 2, item.Right + 2, i);
            down.Add(item.Top - 2, item.Bottom + 2, i);
        }
        across.Sort();
        down.Sort();
        _placed = (across, down);
    }

    /// <summary>Whether the line between two points keeps 2 px clear of every box but two.</summary>
    private bool Free(Vector2 a, Vector2 b, int from, int to) {
        if (_placed is not { } placed) {
            for (int i = 0; i < _boxes.Count; i++) {
                if (InTheWay(i))
                    return false;
            }

            return true;
        }
        // Few boxes stand across the short side of a line that runs along an axis.
        bool upright = MathF.Abs(a.X - b.X) < MathF.Abs(a.Y - b.Y);
        SpanIndex index = upright ? placed.Across : placed.Down;
        (float low, float high) = upright ? (MathF.Min(a.X, b.X), MathF.Max(a.X, b.X)) : (MathF.Min(a.Y, b.Y), MathF.Max(a.Y, b.Y));
        int at = index.First(low);
        while (index.Next(ref at, low, high) is >= 0 and int box) {
            if (InTheWay(box))
                return false;
        }

        return true;

        bool InTheWay(int box) {
            LayeredGraph.Item item = _graph.Items[box];
            return box != from && box != to && PixelRoutes.Crosses(a, b, new(item.Left - 2, item.Top - 2), new(item.Right + 2, item.Bottom + 2));
        }
    }

    /// <summary>
    /// The runs of the lines, across by their height and down by their place, to tell a line that meets no other without going through all
    /// of them. A line that has changed since is looked at by itself.
    /// </summary>
    private sealed class RunIndex {
        private const float Near = 0.01f;
        private readonly SpanIndex _across = new(), _down = new();
        private readonly List<(int Edge, Vector2 Low, Vector2 High)> _runs = [];
        private readonly HashSet<int> _changed = [];
        private readonly List<Vector2[]> _routes;

        internal RunIndex(List<Vector2[]> routes) {
            _routes = routes;
            for (int edge = 0; edge < routes.Count; edge++) {
                for (int i = 1; i < routes[edge].Length; i++) {
                    Vector2 low = Vector2.Min(routes[edge][i - 1], routes[edge][i]), high = Vector2.Max(routes[edge][i - 1], routes[edge][i]);
                    if (high.X - low.X > high.Y - low.Y)
                        _across.Add(low.Y, high.Y, _runs.Count);
                    else
                        _down.Add(low.X, high.X, _runs.Count);
                    _runs.Add((edge, low, high));
                }
            }

            _across.Sort();
            _down.Sort();
        }

        internal void Change(int edge) => _changed.Add(edge);

        internal bool MeetsAny(Vector2[] line, int edge) {
            for (int i = 1; i < line.Length; i++) {
                Vector2 low = Vector2.Min(line[i - 1], line[i]) - new Vector2(Near), high = Vector2.Max(line[i - 1], line[i]) + new Vector2(Near);
                if (Meets(_across, low.Y, high.Y, low, high, edge) || Meets(_down, low.X, high.X, low, high, edge))
                    return true;
                foreach (int other in _changed) {
                    if (other == edge)
                        continue;
                    Vector2[] route = _routes[other];
                    for (int j = 1; j < route.Length; j++) {
                        if (Touch(low, high, Vector2.Min(route[j - 1], route[j]), Vector2.Max(route[j - 1], route[j])))
                            return true;
                    }
                }
            }
            return false;
        }

        private bool Meets(SpanIndex index, float from, float to, Vector2 low, Vector2 high, int edge) {
            int at = index.First(from);
            while (index.Next(ref at, from, to) is >= 0 and int run) {
                if (_runs[run].Edge != edge && Touch(low, high, _runs[run].Low, _runs[run].High) && !_changed.Contains(_runs[run].Edge))
                    return true;
            }

            return false;
        }

        private static bool Touch(Vector2 low, Vector2 high, Vector2 otherLow, Vector2 otherHigh) =>
            low.X <= otherHigh.X && high.X >= otherLow.X && low.Y <= otherHigh.Y && high.Y >= otherLow.Y;
    }
}
