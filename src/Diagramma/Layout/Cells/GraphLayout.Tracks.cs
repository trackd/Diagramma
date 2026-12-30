using System.Buffers;
using System.Runtime.InteropServices;
using Diagramma.Layout.Pixels;

namespace Diagramma.Layout.Cells;

// The room between two ranks and where each edge runs across it, as Mermaid 13's layered layout works them out on the cell grid
// (`gapUnder` and `assignTracks` in core/src/layout/layered/layered.ts, `trackRows` in grid-layout.ts).
internal static partial class GraphLayout {
    /// <summary>Mermaid 13's <c>trackMargin</c> on the cell grid: the cells a gap keeps clear each side of its tracks.</summary>
    private const int TrackMargin = 2;

    /// <summary>
    /// A gap between two ranks: the cells (rows down a TB graph, columns along an LR one) over its labels, the labels' own, and those
    /// below, each part with its number of tracks. A gap with no label is all <see cref="Above"/>.
    /// </summary>
    private struct RankGap {
        internal int Above, Label, Below, AboveTracks, BelowTracks;
        internal readonly int Total => Above + Label + Below;
    }

    /// <summary>
    /// Where an edge runs across its gaps, in its own direction: the gap (2 × gap, and 1 more for the part past the labels) and the
    /// track of its first run and of its last, and the gap its label is in, or the rank, or -1.
    /// </summary>
    private struct EdgeTurns {
        internal int FirstPart, FirstTrack, LastPart, LastTrack, LabelGap, LabelRank;
    }

    /// <summary>
    /// The rank whose boxes the label of an edge past at least one rank is beside: the one half way, or of two the one nearer its start,
    /// where Mermaid 13's layered layout places its label node (<c>labelRank</c> in layered.ts) and <see cref="Order"/> does.
    /// </summary>
    private static int LabelRank(int from, int to) => (from + to + ((from + to) & 1) * (from > to ? 1 : -1)) / 2;

    /// <summary>One run across a gap: the edge, the part of the gap, and where it leaves the rank above and reaches the one below.</summary>
    private readonly record struct Run(int Edge, int Part, int From, int To, bool First) : IComparable<Run> {
        public int CompareTo(Run other) => Part != other.Part ? Part.CompareTo(other.Part) : Edge != other.Edge ? Edge.CompareTo(other.Edge) : other.First.CompareTo(First);
    }

    /// <summary>
    /// Whether an edge runs against the flow, from a later rank to an earlier one. Mermaid 13 turns such an edge round for the layout
    /// (<c>orient</c> in layered.ts), so it leaves by the side that faces the rank it goes to.
    /// </summary>
    private static bool Against(List<Node> nodes, Edge edge) => nodes[edge.From].Rank > nodes[edge.To].Rank;

    /// <summary>
    /// Gives every edge its track in each gap it runs across, and each gap the room its tracks and labels need: <paramref name="least"/>
    /// cells with neither, <paramref name="half"/> each side of a label, and twice <see cref="TrackMargin"/> beyond the tracks, less one,
    /// plus <paramref name="ends"/> for longer end marks. <paramref name="routes"/> has the ports' places across the flow,
    /// <paramref name="near"/> and <paramref name="labelAt"/> where the edges pass the ranks between, as <see cref="ArrangeGrid"/> placed them.
    /// With <paramref name="stacked"/> no label has room across the flow, so labels that would meet each get a row of their own.
    /// </summary>
    private static void RankGaps(List<Node> nodes, List<Edge> edges, RoutedEdge[] routes, ReadOnlySpan<int> near, Span<int> labelAt, bool horizontal, int least, int half, int ends, bool stacked,
        Span<RankGap> gaps, Span<EdgeTurns> turns) {
        gaps.Clear();
        int most = 3 * edges.Count, count = 0;
        Run[] runs = ArrayPool<Run>.Shared.Rent(most);
        int[] places = ArrayPool<int>.Shared.Rent(3 * most);
        try {
            for (int index = 0; index < edges.Count; index++) {
                Edge edge = edges[index];
                turns[index] = new() { FirstPart = -1, LastPart = -1, LabelGap = -1, LabelRank = -1 };
                int low = Math.Min(nodes[edge.From].Rank, nodes[edge.To].Rank), high = Math.Max(nodes[edge.From].Rank, nodes[edge.To].Rank);
                if (edge.Label.Length == 0 || high == low)
                    continue;
                if (high - low > 1 && !edge.Deferred && !labelAt.IsEmpty && labelAt[index] != int.MinValue) {
                    turns[index].LabelRank = LabelRank(nodes[edge.From].Rank, nodes[edge.To].Rank);
                    continue;
                }
                // Mermaid 13 gives the label a rank of its own half way. An edge drawn once the boxes are placed, from inside a subgraph,
                // has its label there all the same.
                turns[index].LabelGap = low + ((high - low - 1) / 2);
                ref RankGap gap = ref gaps[turns[index].LabelGap];
                (int width, int rows) = EdgeLabelSize(edge.Label);
                gap.Label = Math.Max(gap.Label, horizontal ? width : rows);
            }
            for (int index = 0; index < edges.Count; index++) {
                Edge edge = edges[index];
                if (edge.Deferred || nodes[edge.From].Rank == nodes[edge.To].Rank)
                    continue;
                bool against = Against(nodes, edge);
                int above = Math.Min(nodes[edge.From].Rank, nodes[edge.To].Rank), last = Math.Max(nodes[edge.From].Rank, nodes[edge.To].Rank) - 1;
                int start = horizontal ? routes[index].Y1 : routes[index].X1, end = horizontal ? routes[index].Y2 : routes[index].X2;
                int nearStart = near[2 * index], nearEnd = near[(2 * index) + 1];
                if (against)
                    (start, end, nearStart, nearEnd) = (end, start, nearEnd, nearStart);
                nearStart = nearStart == int.MinValue ? end : nearStart;
                nearEnd = nearEnd == int.MinValue ? start : nearEnd;
                // An edge without a label passes the others' in its gap where the placement has it.
                if (edge.Label.Length == 0 && above == last && !labelAt.IsEmpty) {
                    if (gaps[above].Label > 0 && labelAt[index] != int.MinValue)
                        turns[index].LabelGap = above;
                    else
                        labelAt[index] = int.MinValue;
                }
                int label = turns[index].LabelGap, at = start;
                bool labelled = label >= 0 || turns[index].LabelRank >= 0;
                if (labelled) {
                    at = labelAt.IsEmpty || labelAt[index] == int.MinValue ? start : labelAt[index];
                    at = Math.Abs(at - start) <= (start == end ? 2 : 1) ? start : Math.Abs(at - end) <= 1 ? end : at;
                    if (stacked && edge.Label.Length > 0)
                        Stack(index, label, at, places.AsSpan(0, 2 * edges.Count), turns);
                }
                if (above == last) {
                    if (label < 0)
                        Add(index, 2 * above, start, end, true);
                    else {
                        Add(index, 2 * above, start, at, true);
                        Add(index, (2 * above) + 1, at, end, false);
                    }
                    continue;
                }
                // It passes the ranks between in line with its label, or with where the first of them has it, and the labels of the last gap too.
                int via = labelled ? at : nearStart;
                Add(index, 2 * above, start, via, true);
                Add(index, (2 * last) + (gaps[last].Label > 0 ? 1 : 0), via, end, false);
            }
            Span<Run> sorted = runs.AsSpan(0, count);
            sorted.Sort();
            for (int first = 0; first < count;) {
                int part = sorted[first].Part, next = first;
                while (next < count && sorted[next].Part == part)
                    next++;
                int size = next - first;
                Span<float> from = MemoryMarshal.Cast<int, float>(places.AsSpan(0, size)), to = MemoryMarshal.Cast<int, float>(places.AsSpan(most, size));
                Span<int> tracks = places.AsSpan(2 * most, size);
                for (int i = 0; i < size; i++)
                    (from[i], to[i]) = (sorted[first + i].From, sorted[first + i].To);
                int used = OrthogonalRoutes.Tracks(from, to, tracks);
                if ((part & 1) == 0)
                    gaps[part >> 1].AboveTracks = used;
                else
                    gaps[part >> 1].BelowTracks = used;
                for (int i = 0; i < size; i++) {
                    Run run = sorted[first + i];
                    ref EdgeTurns turn = ref turns[run.Edge];
                    if (run.First != Against(nodes, edges[run.Edge]))
                        (turn.FirstPart, turn.FirstTrack) = (part, tracks[i]);
                    else
                        (turn.LastPart, turn.LastTrack) = (part, tracks[i]);
                }
                first = next;
            }
        }
        finally {
            ArrayPool<Run>.Shared.Return(runs);
            ArrayPool<int>.Shared.Return(places);
        }
        foreach (ref RankGap gap in gaps) {
            int above = gap.AboveTracks > 0 ? gap.AboveTracks + (2 * TrackMargin) - 1 : 0, below = gap.BelowTracks > 0 ? gap.BelowTracks + (2 * TrackMargin) - 1 : 0;
            if (gap.Label > 0) {
                gap.Above = Math.Max(half, above);
                gap.Below = Math.Max(half, below);
            }
            else
                gap.Above = Math.Max(least, above == 0 ? 0 : above + ends);
        }

        // A label's row in its gap: under the ones before it that reach its columns.
        void Stack(int edge, int label, int at, Span<int> labels, Span<EdgeTurns> turns) {
            (int width, int rows) = EdgeLabelSize(edges[edge].Label);
            int row = 0;
            for (int other = 0; other < edge; other++) {
                if (turns[other].LabelGap != label || edges[other].Deferred || edges[other].Label.Length == 0)
                    continue;
                (int otherWidth, int otherRows) = EdgeLabelSize(edges[other].Label);
                if (Math.Abs(labels[2 * other] - at) * 2 < width + otherWidth + 2)
                    row = Math.Max(row, labels[(2 * other) + 1] + otherRows);
            }
            (labels[2 * edge], labels[(2 * edge) + 1]) = (at, row);
            t_rankGaps![label].Label = Math.Max(t_rankGaps[label].Label, row + rows);
        }

        // A run needs a track only where it goes across.
        void Add(int edge, int part, int from, int to, bool first) {
            if (from != to)
                runs[count++] = new(edge, part, from, to, first);
        }
    }

    /// <summary>How many cells <see cref="FitGaps"/> can take at most.</summary>
    private static int SharedTracks(ReadOnlySpan<RankGap> gaps) {
        int cells = 0;
        foreach (RankGap gap in gaps)
            cells += Math.Max(0, gap.AboveTracks - 1) + Math.Max(0, gap.BelowTracks - 1);
        return cells;
    }

    /// <summary>
    /// The cell along the flow a run goes across on: <see cref="TrackMargin"/> cells past the rank above, or one past the labels, then a
    /// cell for each track; -1 for no run. <paramref name="starts"/> has where each gap starts, along the flow from the first rank.
    /// </summary>
    private static int TrackCell(ReadOnlySpan<RankGap> gaps, ReadOnlySpan<int> starts, int part, int track) => part < 0 ? -1
        : (part & 1) == 0 ? starts[part >> 1] + TrackMargin + Math.Min(track, gaps[part >> 1].AboveTracks - 1)
        : starts[part >> 1] + gaps[part >> 1].Above + gaps[part >> 1].Label + 1 + Math.Min(track, gaps[part >> 1].BelowTracks - 1);

    /// <summary>
    /// When the gaps need more cells than <paramref name="room"/> along the flow, takes tracks from the
    /// most crowded first: the runs past a part's last track share it, and the router parts them. A drawing past the columns asked for or the size limit still draws so.
    /// </summary>
    private static void FitGaps(Span<RankGap> gaps, int least, int room) {
        int total = 0, most = 0;
        foreach (RankGap gap in gaps) {
            total += gap.Total;
            most = Math.Max(most, Math.Max(gap.AboveTracks, gap.BelowTracks));
        }
        int needed = most;
        for (; most > 1 && total > room; most--) {
            foreach (ref RankGap gap in gaps) {
                if (total <= room)
                    break;
                // A gap with no label may be wider than its tracks need.
                if (gap.AboveTracks == most && (gap.Label > 0 || gap.Above > least)) {
                    gap.AboveTracks--;
                    gap.Above--;
                    total--;
                }
                if (gap.BelowTracks == most) {
                    gap.BelowTracks--;
                    gap.Below--;
                    total--;
                }
            }
        }
        // With fewer than half of a crowded gap's tracks left most runs share the last, and the few that do not cost its whole width; of
        // very many the ones without a track of their own take more search steps than a drawing has. Either is then as narrow as one track
        // makes it, as on the uniform grid.
        if (most == needed || needed <= MostTracks || (2 * most >= needed && needed <= 4 * MostTracks))
            return;
        foreach (ref RankGap gap in gaps) {
            while (gap.AboveTracks > 1 && (gap.Label > 0 || gap.Above > least)) {
                gap.AboveTracks--;
                gap.Above--;
            }
            while (gap.BelowTracks > 1) {
                gap.BelowTracks--;
                gap.Below--;
            }
        }
    }
}
