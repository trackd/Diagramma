using System.Buffers;
using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Layered;

// A graph past its vertex limit is laid out as Mermaid 13 lays out a large one: fewer border ports, then fewer bends.
internal sealed partial class LayeredGraph {
    /// <summary>The bends a level keeps once the graph is past its limit (Mermaid 13's <c>MAX_DUMMIES</c>, layered.ts).</summary>
    private const int MostBends = 20_000;

    /// <summary>The border ports a graph past its limit keeps (Mermaid 13's <c>MAX_PORTS</c>, compound-levels.ts).</summary>
    private const int MostPorts = 40_000;

    /// <summary>How many edges are drawn straight, or only between the clusters around their ends, to keep within the vertex limit.</summary>
    internal int Simplified { get; private set; }

    /// <summary>
    /// Mermaid 13's <c>budgetPorts</c> (compound-levels.ts), used only where boxes and ports pass the vertex limit: each
    /// cluster border an edge crosses costs a port, and an edge past the budget, in written order, runs between the clusters
    /// around its ends in the level both share. An edge between a cluster and its own content keeps one port.
    /// </summary>
    private void FitPorts(ReadOnlySpan<int> depth) {
        long ports = 0;
        Span<Edge> edges = CollectionsMarshal.AsSpan(_edges);
        foreach (ref readonly Edge edge in edges)
            ports += Shared(edge, depth).Ports;
        if (_items.Count + ports <= _spacing.MaxVertices)
            return;
        long most = Math.Min(MostPorts, (_spacing.MaxVertices - _items.Count) / 2), used = 0;
        foreach (ref Edge edge in edges) {
            (int from, int to, int crossed) = Shared(edge, depth);
            if (used + crossed <= most)
                used += crossed;
            else if (from != edge.From || to != edge.To) {
                (edge.From, edge.To) = (from, to);
                edge.Simplified = true;
                Simplified++;
            }
        }
    }

    /// <summary>The items around an edge's ends in the level both share, and the ports it takes to its own ends from there.</summary>
    private (int From, int To, int Ports) Shared(in Edge edge, ReadOnlySpan<int> depth) {
        int from = edge.From, to = edge.To, ports = 0;
        if (edge.IsLoop)
            return (from, to, 0);
        for (; depth[from] > depth[to] + 1 || (depth[from] > depth[to] && _items[from].Parent != to); ports++)
            from = _items[from].Parent;
        for (; depth[to] > depth[from] + 1 || (depth[to] > depth[from] && _items[to].Parent != from); ports++)
            to = _items[to].Parent;
        // One end is the other's own cluster: the border between them is the last port.
        if (_items[from].Parent == to || _items[to].Parent == from)
            return (from, to, RoutesOwnEdges ? ports + 1 : 0);
        for (; _items[from].Parent != _items[to].Parent; ports += 2)
            (from, to) = (_items[from].Parent, _items[to].Parent);
        return (from, to, ports);
    }

    /// <summary>
    /// Every rank an edge passes costs a bend. Where that passes the vertex limit, the longest edges go without any and are
    /// drawn straight (Mermaid 13's <c>direct</c>, layered.ts), of equally long ones the first written first, until each level
    /// keeps <see cref="MostBends"/> and the graph is within its limit. False when boxes and ports alone are past it.
    /// </summary>
    private bool FitBends() {
        long total = 0;
        foreach (Level level in _levels) {
            foreach (ref readonly Segment segment in CollectionsMarshal.AsSpan(level.Segments))
                total += Bends(segment);
        }
        if (_items.Count + total <= _spacing.MaxVertices)
            return true;
        long room = Math.Min(_spacing.MaxVertices - _items.Count, _spacing.MaxVertices / 2);
        if (!LayoutBudget.Fits(_items.Count, _spacing.MaxVertices))
            return false;
        total = 0;
        var longest = new List<(int Bends, int Edge, int Level)>();
        for (int l = 0; l < _levels.Count; l++) {
            int first = longest.Count;
            long bends = 0;
            foreach (ref readonly Segment segment in CollectionsMarshal.AsSpan(_levels[l].Segments)) {
                if (Bends(segment) > 0) {
                    longest.Add((Bends(segment), segment.Edge, l));
                    bends += Bends(segment);
                }
            }
            longest.Sort(first, longest.Count - first, LongestFirst.Instance);
            int kept = first;
            for (; bends > MostBends; kept++) {
                bends -= longest[kept].Bends;
                Straighten(longest[kept].Edge, l);
            }
            longest.RemoveRange(first, kept - first);
            total += bends;
        }
        longest.Sort(LongestFirst.Instance);
        for (int i = 0; total > room; i++) {
            total -= longest[i].Bends;
            Straighten(longest[i].Edge, longest[i].Level);
        }
        PutStraightLast();
        return true;

        void Straighten(int edge, int level) {
            _straight.Add((edge, level));
            ref Edge straight = ref EdgeAt(edge);
            Simplified += straight.Simplified ? 0 : 1;
            straight.Simplified = true;
        }
    }

    private readonly HashSet<(int Edge, int Level)> _straight = [];

    /// <summary>Moves each level's straight segments behind the others, both in their order.</summary>
    private void PutStraightLast() {
        for (int l = 0; l < _levels.Count; l++) {
            Span<Segment> segments = CollectionsMarshal.AsSpan(_levels[l].Segments);
            Segment[] last = ArrayPool<Segment>.Shared.Rent(segments.Length);
            int kept = 0, straight = 0;
            foreach (Segment segment in segments) {
                if (_straight.Contains((segment.Edge, l)))
                    last[straight++] = segment;
                else
                    segments[kept++] = segment;
            }
            last.AsSpan(0, straight).CopyTo(segments[kept..]);
            _levels[l].Straight = straight;
            ArrayPool<Segment>.Shared.Return(last);
        }
    }

    private sealed class LongestFirst : IComparer<(int Bends, int Edge, int Level)> {
        internal static readonly LongestFirst Instance = new();

        public int Compare((int Bends, int Edge, int Level) x, (int Bends, int Edge, int Level) y) =>
            x.Bends != y.Bends ? y.Bends.CompareTo(x.Bends) : x.Edge != y.Edge ? x.Edge.CompareTo(y.Edge) : x.Level.CompareTo(y.Level);
    }
}
