using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Layered;

// The bends that a curved route leaves out: Mermaid 13.0.0's layered.ts `straighten` and `pastLabels`.
internal sealed partial class LayeredGraph {
    /// <summary>How near two edges' ends are when a bend each keeps them apart (Mermaid 13's <c>TWIN</c>).</summary>
    private const float Twin = 1;

    /// <summary>One bend in a rank of bends: the points its edge runs between, and where it is on the line between them.</summary>
    private readonly record struct Passing(int Vertex, float From, float To, float Line);

    private readonly struct ByEnds : IComparer<Passing> {
        public int Compare(Passing x, Passing y) {
            int order = x.From.CompareTo(y.From);
            if (order == 0)
                order = x.To.CompareTo(y.To);
            return order != 0 ? order : x.Vertex.CompareTo(y.Vertex);
        }
    }

    private readonly struct ByOrder(Vertex[] vertices) : IComparer<Passing> {
        public int Compare(Passing x, Passing y) => vertices[x.Vertex].Order.CompareTo(vertices[y.Vertex].Order);
    }

    /// <summary>
    /// Moves each bend in a rank that holds nothing else onto the line between the nearest points of its edge that are held in
    /// place, and leaves it out of the route. Bends of edges between the same two points stay, a little apart.
    /// </summary>
    private void LeaveOutBends(Workspace work, ReadOnlySpan<Segment> segments, int[] chains) {
        Steps scratch = Scratch;
        scratch.FindEmpty(work);
        bool[] empty = scratch.Empty;
        Vertex[] vertices = work.Vertices;
        List<Passing> passing = scratch.Passing;
        passing.Clear();
        for (int s = 0; s < segments.Length; s++) {
            int bends = Bends(segments[s]);
            for (int k = 0; k < bends; k++) {
                int first = chains[s] + k;
                if (!empty[vertices[first].Rank])
                    continue;
                int last = first;
                while (last + 1 < chains[s] + bends && empty[vertices[last + 1].Rank])
                    last++;
                (float from, float to) = EndsAround(work, first, last);
                for (int bend = first; bend <= last; bend++)
                    passing.Add(new(bend, from, to, from + ((to - from) * (bend - first + 1) / (last - first + 2))));
                k = last - chains[s];
            }
        }
        // All bends of a rank stand together, in the order of their ends.
        SortTotal(CollectionsMarshal.AsSpan(passing), new ByRankAndEnds(vertices));
        Span<Passing> all = CollectionsMarshal.AsSpan(passing);
        for (int i = 0, end; i < all.Length; i = end) {
            for (end = i + 1; end < all.Length && vertices[all[end].Vertex].Rank == vertices[all[i].Vertex].Rank
                && MathF.Abs(all[end].From - all[i].From) < Twin && MathF.Abs(all[end].To - all[i].To) < Twin;) {
                end++;
            }

            Span<Passing> twins = all[i..end];
            // Twins keep their order in the rank, so no two change sides on the way.
            SortTotal(twins, new ByOrder(vertices));
            for (int k = 0; k < twins.Length; k++) {
                ref Vertex bend = ref vertices[twins[k].Vertex];
                bend.Cross = twins[k].Line + ((k - ((twins.Length - 1) / 2f)) * _spacing.Edge);
                bend.OnLine = twins.Length == 1;
            }
        }
        PassLabels(work, segments, chains);
    }

    /// <summary>
    /// Leaves out a bend beside labels, in a rank without boxes, where its edge passes clear of every label anyway, so that it
    /// turns in the whole height between the ranks on either side.
    /// </summary>
    private void PassLabels(Workspace work, ReadOnlySpan<Segment> segments, int[] chains) {
        Vertex[] vertices = work.Vertices;
        for (int s = 0; s < segments.Length; s++) {
            int start = chains[s], stop = start + Bends(segments[s]);
            for (int bend = start; bend < stop; bend++) {
                if (vertices[bend].Label || vertices[bend].OnLine)
                    continue;
                int first = bend, last = bend;
                while (first > start && vertices[first - 1].OnLine)
                    first--;
                while (last + 1 < stop && vertices[last + 1].OnLine)
                    last++;
                (float from, float to) = EndsAround(work, first, last);
                float low = MathF.Min(from, to) - _spacing.Edge, high = MathF.Max(from, to) + _spacing.Edge;
                bool labels = false, free = true;
                foreach (int other in work.Layer(vertices[bend].Rank)) {
                    ref readonly Vertex vertex = ref vertices[other];
                    labels |= vertex.Label;
                    free &= vertex.Item < 0 && !(vertex.Label && vertex.High > low && vertex.Low < high);
                }
                if (!labels || !free)
                    continue;
                vertices[bend].OnLine = true;
                for (int k = first; k <= last; k++)
                    vertices[k].Cross = from + ((to - from) * (k - first + 1) / (last - first + 2));
            }
        }
    }

    private int Bends(in Segment segment) => Math.Abs(_items[segment.To].Rank - _items[segment.From].Rank) - 1;

    /// <summary>Where the edge of two of its bends, the first and the last of a run, comes from and goes on to.</summary>
    private static (float From, float To) EndsAround(Workspace work, int first, int last) {
        Link above = work.Links[work.LinksAbove(first)[0]], below = work.Links[work.LinksBelow(last)[0]];
        return (work.Vertices[above.Upper].Cross + above.UpperOffset, work.Vertices[below.Lower].Cross + below.LowerOffset);
    }

    private readonly struct ByRankAndEnds(Vertex[] vertices) : IComparer<Passing> {
        public int Compare(Passing x, Passing y) {
            int order = vertices[x.Vertex].Rank.CompareTo(vertices[y.Vertex].Rank);
            return order != 0 ? order : default(ByEnds).Compare(x, y);
        }
    }
}
