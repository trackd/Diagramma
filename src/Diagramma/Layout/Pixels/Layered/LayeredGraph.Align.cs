using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Layered;

internal sealed partial class LayeredGraph {
    /// <summary>
    /// Lines the boxes of each rank of a flat, arranged graph up on the side their links come in by, and moves the ends of the
    /// routes with them, as Mermaid 13 does with JSON tables (packages/diagram-json/src/layout/align.ts <c>alignRanks</c>). A
    /// box's rank is the longest way to it over the links that run along the flow. Nothing moves where two ranks overlap.
    /// </summary>
    internal void AlignRanks(FlowDirection direction) {
        int count = _items.Count;
        if (count < 2)
            return;
        bool vertical = direction is FlowDirection.Down or FlowDirection.Up;
        // Places along the flow, so that a later rank always has the higher one.
        float sign = direction is FlowDirection.Down or FlowDirection.Right ? 1 : -1;
        int[] numbers = ArrayPool<int>.Shared.Rent((count * 3) + _edges.Count);
        float[] places = ArrayPool<float>.Shared.Rent(count * 4);
        try {
            Span<int> order = numbers.AsSpan(0, count), rank = numbers.AsSpan(count, count), first = numbers.AsSpan(count * 2, count), next = numbers.AsSpan(count * 3, _edges.Count);
            Span<float> place = places.AsSpan(0, count), low = places.AsSpan(count, count), high = places.AsSpan(count * 2, count), shift = places.AsSpan(count * 3, count);
            for (int i = 0; i < count; i++) {
                order[i] = i;
                place[i] = sign * Along(_items[i].Center, vertical);
            }
            rank.Clear();
            first.Fill(-1);
            low.Fill(float.PositiveInfinity);
            high.Fill(float.NegativeInfinity);
            ReadOnlySpan<Edge> edges = CollectionsMarshal.AsSpan(_edges);
            for (int e = 0; e < edges.Length; e++) {
                next[e] = first[edges[e].From];
                first[edges[e].From] = e;
            }
            order.Sort(new ByPlace(places));
            int ranks = 1;
            foreach (int box in order) {
                for (int e = first[box]; e >= 0; e = next[e]) {
                    int to = edges[e].To;
                    if (place[to] > place[box] + 0.01f && rank[to] <= rank[box])
                        ranks = Math.Max(ranks, (rank[to] = rank[box] + 1) + 1);
                }
            }

            for (int i = 0; i < count; i++) {
                float half = Half(i);
                low[rank[i]] = MathF.Min(low[rank[i]], place[i] - half);
                high[rank[i]] = MathF.Max(high[rank[i]], place[i] + half);
            }
            for (int r = 1; r < ranks; r++) {
                if (low[r] < high[r - 1] - 0.01f)
                    return;
            }

            for (int i = 0; i < count; i++) {
                shift[i] = low[rank[i]] - (place[i] - Half(i));
                ref Item item = ref At(i);
                if (vertical)
                    item.Y += sign * shift[i];
                else
                    item.X += sign * shift[i];
            }
            foreach (ref readonly Edge edge in edges) {
                Span<Vector2> route = CollectionsMarshal.AsSpan(_routes).Slice(edge.RouteStart, edge.RouteCount);
                int from = rank[edge.From], to = rank[edge.To], left = 0;
                if (edge.IsLoop) {
                    foreach (ref Vector2 point in route)
                        Move(ref point, shift[edge.From]);
                    continue;
                }
                if (from == to)
                    continue;
                for (; left < route.Length && Inside(route[left], from, low, high); left++)
                    Move(ref route[left], shift[edge.From]);
                for (int p = route.Length - 1; p >= left && Inside(route[p], to, low, high); p--)
                    Move(ref route[p], shift[edge.To]);
            }
        }
        finally {
            ArrayPool<int>.Shared.Return(numbers);
            ArrayPool<float>.Shared.Return(places);
        }

        float Half(int item) {
            return (vertical ? _items[item].Height : _items[item].Width) / 2;
        }

        bool Inside(Vector2 point, int rank, ReadOnlySpan<float> low, ReadOnlySpan<float> high) {
            float at = sign * Along(point, vertical);
            return at >= low[rank] - 0.01f && at <= high[rank] + 0.01f;
        }

        void Move(ref Vector2 point, float by) {
            point += vertical ? new Vector2(0, sign * by) : new Vector2(sign * by, 0);
        }
    }

    private readonly struct ByPlace(float[] place) : IComparer<int> {
        public int Compare(int x, int y) => place[x] != place[y] ? place[x].CompareTo(place[y]) : x.CompareTo(y);
    }
}
