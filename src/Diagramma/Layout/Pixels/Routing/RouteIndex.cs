using System.Buffers;
using System.Numerics;

namespace Diagramma.Layout.Pixels.Routing;

/// <summary>
/// The pieces of a graph's routes by where they lie, for the titles of many groups: each looks only at the edges near it.
/// <see cref="Add"/> every route that is drawn, then <see cref="Near"/>. Only for a graph where <see cref="Pays"/>.
/// </summary>
internal sealed class RouteIndex(int edges) {
    /// <summary>Room for what a caller rounds, since the tree leaves out what only touches a place.</summary>
    private const float Room = 1;

    private readonly List<(Vector2 Min, Vector2 Max)> _pieces = new(edges * 4);
    private readonly List<int> _edges = new(edges * 4);
    private RectTree? _tree;

    /// <summary>Whether looking at every edge for every title costs more than the index.</summary>
    internal static bool Pays(int titles, int edges) => titles > 8 && edges > 64;

    /// <summary>Takes an edge's route.</summary>
    internal void Add(int edge, ReadOnlySpan<Vector2> route) {
        for (int i = 1; i < route.Length; i++) {
            _pieces.Add((Vector2.Min(route[i - 1], route[i]), Vector2.Max(route[i - 1], route[i])));
            _edges.Add(edge);
        }
    }

    /// <summary>Puts the edges with a piece near a place into <paramref name="found"/>, each once and in their order; a few more may be among them.</summary>
    internal Found Near(Vector2 min, Vector2 max, List<int> found) {
        found.Clear();
        RectTree.Walk walk = (_tree ??= Pack()).Near(min - new Vector2(Room), max + new Vector2(Room));
        int tests = 0;
        while (walk.Next(ref tests) is >= 0 and int piece)
            found.Add(_edges[piece]);
        found.Sort();
        int count = 0;
        for (int i = 0; i < found.Count; i++) {
            if (count == 0 || found[count - 1] != found[i])
                found[count++] = found[i];
        }
        return new(found, count);
    }

    private RectTree Pack() {
        int count = _pieces.Count;
        Vector2[] middles = ArrayPool<Vector2>.Shared.Rent(Math.Max(1, count));
        for (int i = 0; i < count; i++)
            middles[i] = (_pieces[i].Min + _pieces[i].Max) / 2;
        var tree = new RectTree(middles.AsSpan(0, count), System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_pieces), []);
        ArrayPool<Vector2>.Shared.Return(middles);
        return tree;
    }

    /// <summary>Gives the pooled arrays back; the index is not used after.</summary>
    internal void Return() => _tree?.Dispose();

    /// <summary>The edges to look at: those found, or without an index the first <paramref name="count"/>.</summary>
    internal readonly struct Found(List<int>? edges, int count) {
        internal int Count => count;
        internal int this[int i] => edges is null ? i : edges[i];
    }
}
