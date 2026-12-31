namespace Diagramma.Layout.Pixels.Swimlanes;

/// <summary>What a source's <c>swimlane</c> section changes about the lanes engine; nothing by default.</summary>
[Flags]
internal enum LaneTuning : byte {
    None,
    /// <summary><c>ignoreCrossLaneEdges: false</c>: an edge between lanes takes its nodes to different ranks too.</summary>
    CrossLaneRanks = 1,
    /// <summary><c>automaticLaneOrdering: true</c>: the lanes stand in the order that keeps their edges short (<see cref="LaneOrdering"/>).</summary>
    AutomaticOrder = 2,
}

/// <summary>
/// Mermaid 13's <c>automaticLaneOrdering</c> (core/src/layout/swimlane/laneOrdering.ts): the order of the lanes across the
/// flow with the least sum of lanes its edges span. Neighbours swap while that shortens it, from the source order and from
/// eight shuffles of it, whose seeds come from the lanes' names and edges; of equally short orders the nearest to the source's wins.
/// </summary>
internal static class LaneOrdering {
    private const int Restarts = 8;
    /// <summary>The name Mermaid 13 gives the lane of the nodes in none, which the shuffles' seeds read.</summary>
    internal const string DefaultLane = "__swimlane_default__";

    private readonly record struct Weight(int A, int B, int Count);

    /// <summary>The edges between the lanes, each lane's in one run: the lanes they lead to and how many there are.</summary>
    private readonly record struct Links(int[] Start, int[] Other, int[] Count);

    /// <summary>
    /// The lanes in the order to draw them, as places in <paramref name="lanes"/>: their clusters' items in source order, -1 for
    /// the default lane. An <paramref name="empty"/> lane keeps to the lane written before it. Null to leave the source's order.
    /// </summary>
    internal static int[]? Order(LayeredGraph graph, int edges, ReadOnlySpan<int> lanes, ReadOnlySpan<bool> empty, ReadOnlySpan<string> names) {
        if (lanes.Length < 2)
            return null;
        List<Weight> weights = Weights(graph, edges, lanes);
        if (weights.Count == 0)
            return null;
        Links links = Link(weights, lanes.Length);
        uint seed = Seed(weights, names);
        int[] best = new int[lanes.Length];
        for (int i = 0; i < best.Length; i++)
            best[i] = i;
        int[] order = new int[lanes.Length];
        int[] place = new int[lanes.Length];
        Switch(best, place, links, weights.Count);
        (long cost, long moved) = Measure(place, weights);
        for (int restart = 0; restart < Restarts; restart++) {
            // Restarts is one digit.
            Shuffle(order, Hash(Hash(seed, '#'), (char)('0' + restart)));
            Switch(order, place, links, weights.Count);
            (long nextCost, long nextMoved) = Measure(place, weights);
            if (nextCost < cost || (nextCost == cost && nextMoved < moved)) {
                (cost, moved) = (nextCost, nextMoved);
                (best, order) = (order, best);
            }
        }
        return empty.Contains(true) ? BesideNeighbours(best, empty) : best;
    }

    private static List<Weight> Weights(LayeredGraph graph, int edges, ReadOnlySpan<int> lanes) {
        ReadOnlySpan<LayeredGraph.Item> items = graph.Items;
        int[] laneAt = new int[items.Length + 1];
        Array.Fill(laneAt, -1);
        for (int i = 0; i < lanes.Length; i++)
            laneAt[lanes[i] + 1] = i;
        List<Weight> weights = [];
        Dictionary<(int, int), int> found = [];
        for (int e = 0; e < edges; e++) {
            ref readonly LayeredGraph.Edge edge = ref graph.Edges[e];
            int a = laneAt[Top(items, edge.From) + 1], b = laneAt[Top(items, edge.To) + 1];
            if (a < 0 || b < 0 || a == b)
                continue;
            (int, int) pair = (Math.Min(a, b), Math.Max(a, b));
            if (found.TryGetValue(pair, out int at)) {
                weights[at] = weights[at] with { Count = weights[at].Count + 1 };
            }
            else {
                found[pair] = weights.Count;
                weights.Add(new(pair.Item1, pair.Item2, 1));
            }
        }
        return weights;

        // An edge at a lane itself is that lane's.
        static int Top(ReadOnlySpan<LayeredGraph.Item> items, int item) {
            return LaneRanks.Lane(items, item) is >= 0 and int lane ? lane : items[item].Kind == LayeredGraph.ItemKind.Cluster ? item : -1;
        }
    }

    private static Links Link(List<Weight> weights, int lanes) {
        int[] start = new int[lanes + 1];
        foreach (Weight weight in weights) {
            start[weight.A]++;
            start[weight.B]++;
        }
        for (int i = 1; i <= lanes; i++)
            start[i] += start[i - 1];
        int[] other = new int[weights.Count * 2];
        int[] count = new int[weights.Count * 2];
        foreach (Weight weight in weights) {
            int a = --start[weight.A], b = --start[weight.B];
            (other[a], count[a]) = (weight.B, weight.Count);
            (other[b], count[b]) = (weight.A, weight.Count);
        }
        return new(start, other, count);
    }

    /// <summary>Swaps neighbours in <paramref name="order"/> while a sweep finds a swap that shortens the edges.</summary>
    private static void Switch(int[] order, int[] place, Links links, int weights) {
        for (int i = 0; i < order.Length; i++)
            place[order[i]] = i;
        bool changed = true;
        for (int sweep = 0; changed && sweep < order.Length; sweep++) {
            changed = false;
            LaneWork.Spend(order.Length + (4L * weights));
            for (int i = 0; i + 1 < order.Length; i++) {
                int left = order[i], right = order[i + 1];
                // What the swap adds: the left lane goes one place right, the right one one place left; an edge between them keeps its length.
                if (Pull(left, right, i) - Pull(right, left, i) >= 0)
                    continue;
                (order[i], order[i + 1]) = (right, left);
                (place[right], place[left]) = (i, i + 1);
                changed = true;
            }
        }

        // What a lane's edges, but those to its neighbour, grow by when it goes one place right.
        long Pull(int lane, int neighbour, int at) {
            long pull = 0;
            for (int k = links.Start[lane]; k < links.Start[lane + 1]; k++) {
                if (links.Other[k] != neighbour)
                    pull += place[links.Other[k]] <= at ? links.Count[k] : -links.Count[k];
            }

            return pull;
        }
    }

    /// <summary>The lanes the edges span, and how far the lanes are from their places in the source.</summary>
    private static (long Cost, long Moved) Measure(int[] place, List<Weight> weights) {
        long cost = 0, moved = 0;
        foreach (Weight weight in weights)
            cost += (long)weight.Count * Math.Abs(place[weight.A] - place[weight.B]);
        for (int i = 0; i < place.Length; i++)
            moved += Math.Abs(place[i] - i);
        return (cost, moved);
    }

    /// <summary>The hash of the lanes' names and the edges between them, <c>a|b|c#a:b:1|b:c:2</c>, edges by their lanes' names.</summary>
    private static uint Seed(List<Weight> weights, ReadOnlySpan<string> names) {
        uint hash = 2166136261;
        for (int i = 0; i < names.Length; i++)
            hash = Hash(i == 0 ? hash : Hash(hash, '|'), names[i]);
        hash = Hash(hash, '#');
        // Ordinal ranks of the names, so the edges sort by numbers.
        string[] sorted = names.ToArray();
        int[] byName = new int[names.Length];
        for (int i = 0; i < byName.Length; i++)
            byName[i] = i;
        Array.Sort(sorted, byName, StringComparer.Ordinal);
        int[] rank = new int[names.Length];
        for (int i = 0; i < byName.Length; i++)
            rank[byName[i]] = i;
        long[] keys = new long[weights.Count];
        for (int i = 0; i < keys.Length; i++)
            keys[i] = ((long)rank[weights[i].A] << 32) | (uint)rank[weights[i].B];
        Weight[] ordered = [.. weights];
        Array.Sort(keys, ordered);
        for (int i = 0; i < ordered.Length; i++) {
            hash = Hash(Hash(i == 0 ? hash : Hash(hash, '|'), names[ordered[i].A]), ':');
            hash = Hash(Hash(Hash(hash, names[ordered[i].B]), ':'), ordered[i].Count);
        }
        return hash;
    }

    /// <summary>The digits of a number.</summary>
    private static uint Hash(uint hash, int number) => Hash(number >= 10 ? Hash(hash, number / 10) : hash, (char)('0' + (number % 10)));

    private static uint Hash(uint hash, ReadOnlySpan<char> text) {
        foreach (char c in text)
            hash = Hash(hash, c);
        return hash;
    }

    private static uint Hash(uint hash, char c) => unchecked((hash ^ c) * 16777619);

    /// <summary>The source order shuffled by Mermaid 13's generator (<c>mulberry32</c>).</summary>
    private static void Shuffle(int[] order, uint state) {
        for (int i = 0; i < order.Length; i++)
            order[i] = i;
        unchecked {
            for (int i = order.Length - 1; i > 0; i--) {
                state += 0x6d2b79f5;
                uint t = (state ^ (state >> 15)) * (state | 1);
                t ^= t + ((t ^ (t >> 7)) * (t | 61));
                int j = (int)Math.Floor((t ^ (t >> 14)) / 4294967296.0 * (i + 1));
                (order[i], order[j]) = (order[j], order[i]);
            }
        }
    }

    /// <summary>The order with each empty lane after the lane written before it, the first lane before the next one with nodes.</summary>
    private static int[]? BesideNeighbours(int[] order, ReadOnlySpan<bool> empty) {
        // The empty lanes written after a lane with nodes follow it in turn; those before the first one go before it.
        int first = empty.IndexOf(false), at = 0;
        if (first < 0)
            return null;
        int[] placed = new int[order.Length];
        foreach (int lane in order) {
            if (empty[lane])
                continue;
            if (lane == first) {
                for (int before = 0; before < first; before++)
                    placed[at++] = before;
            }

            placed[at++] = lane;
            for (int next = lane + 1; next < empty.Length && empty[next]; next++)
                placed[at++] = next;
        }
        return placed;
    }
}
