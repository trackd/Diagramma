namespace Diagramma.Layout.Pixels.Swimlanes;

/// <summary>
/// The ranks of a swimlane layout (Mermaid 13's <c>swimlane</c> engine, core/src/layout/swimlane): the longest way to each node
/// from where it all starts, leaving out the edges that close circles, with every lane (topmost cluster) taking one node a rank
/// at a time, by name where Mermaid goes by it, or in source order. Shared by the flowchart's swimlanes and the <c>layout: swimlane</c> engine of other graph types.
/// </summary>
internal static class LaneRanks {
    /// <summary>
    /// Ranks the first <paramref name="count"/> items of <paramref name="graph"/> over its first <paramref name="edges"/>
    /// edges. Clusters get rank 0 and edges at clusters or loops are <paramref name="back"/>, as are those that close circles.
    /// A <paramref name="parentFirst"/> graph (a mindmap's) runs every edge
    /// from its earlier node, the parent. With <paramref name="crossLanes"/> (<c>ignoreCrossLaneEdges: false</c>) the ranks are <see cref="Gravity"/>'s.
    /// With <paramref name="names"/> a cluster an edge starts or ends at takes its place in the order as a node does, on no rank of its own,
    /// so that what comes after a lane is ranked after what leads to it, as Mermaid's phases have it.
    /// Nodes that are equal go by <paramref name="names"/>, which compares two items' names code unit by code unit (compare.ts: the
    /// same in every culture); without it, in source order.
    /// </summary>
    internal static int[] Compute(LayeredGraph graph, int count, int edges, out bool[] back, bool parentFirst = false, bool crossLanes = false, bool generations = false, Comparison<int>? names = null) {
        ReadOnlySpan<LayeredGraph.Item> items = graph.Items;
        ReadOnlySpan<LayeredGraph.Edge> links = graph.Edges;
        bool[] closing = new bool[edges];
        byte[] state = new byte[count];
        var leaving = new List<int>[count];
        for (int i = 0; i < count; i++)
            leaving[i] = [];
        for (int e = 0; e < edges; e++) {
            (int from, int to) = Ends(links[e], parentFirst);
            if (from == to || (names is null && (IsCluster(items, from) || IsCluster(items, to))))
                closing[e] = true;
            else
                leaving[from].Add(e);
        }
        int[] place = Places(count, names);
        // The search goes on along a node's edges in the order of where they lead, and begins where nothing leads to, then at the
        // nodes left, each in source order (phase1.cycles.ts).
        bool[] entered = new bool[count];
        for (int i = 0; i < count; i++) {
            foreach (int e in leaving[i])
                entered[Ends(links[e], parentFirst).To] = true;
            if (leaving[i].Count > 1)
                SortByEnd(graph, leaving[i], place, parentFirst);
        }
        var stack = new Stack<(int Node, int Next)>();
        int[] seeds = Seeds(items, count, names is not null);
        for (int seed = 0; seed < 2 * seeds.Length; seed++) {
            int i = seeds[seed % seeds.Length];
            if (state[i] != 0 || (seed < seeds.Length && entered[i]))
                continue;
            state[i] = 1;
            stack.Push((i, 0));
            while (stack.TryPop(out (int Node, int Next) here)) {
                if (here.Next == leaving[here.Node].Count) {
                    state[here.Node] = 2;
                    continue;
                }
                stack.Push((here.Node, here.Next + 1));
                int e = leaving[here.Node][here.Next], to = Ends(links[e], parentFirst).To;
                if (state[to] == 1) {
                    closing[e] = true;
                }
                else if (state[to] == 0) {
                    state[to] = 1;
                    stack.Push((to, 0));
                }
            }
        }
        int[] ranks = crossLanes ? Gravity(graph, count, edges, closing, place, parentFirst, names is not null) : Compact(graph, count, edges, closing, place, parentFirst, generations, names is not null);
        // Extra length is for looks: ranks with nothing on them would only be space, so they close up.
        int[] order = new int[count];
        int distinct = 0;
        for (int i = 0; i < count; i++) {
            if (!IsCluster(graph.Items, i))
                order[distinct++] = ranks[i];
        }

        Array.Sort(order, 0, distinct);
        int kept = 0;
        for (int i = 0; i < distinct; i++) {
            if (kept == 0 || order[kept - 1] != order[i])
                order[kept++] = order[i];
        }

        for (int i = 0; i < count; i++)
            ranks[i] = Math.Max(0, Array.BinarySearch(order, 0, kept, ranks[i]));
        for (int e = 0; e < edges; e++)
            closing[e] |= IsCluster(graph.Items, links[e].From) || IsCluster(graph.Items, links[e].To);
        back = closing;
        return ranks;
    }

    /// <summary>
    /// The nodes in the order the search for circles tries them (helpers.ts, phase1.cycles.ts): the clusters, where they count, from the
    /// innermost and last to the first, then the others in source order.
    /// </summary>
    private static int[] Seeds(ReadOnlySpan<LayeredGraph.Item> items, int count, bool clusters) {
        var seeds = new List<int>(count);
        if (clusters) {
            int[] depths = new int[count];
            for (int i = 0; i < count; i++) {
                if (!IsCluster(items, i))
                    continue;
                for (int p = items[i].Parent; p >= 0; p = items[p].Parent)
                    depths[i]++;
                seeds.Add(i);
            }
            LaneGeometry.Span(seeds).Sort((a, b) => depths[a] != depths[b] ? depths[b].CompareTo(depths[a]) : b.CompareTo(a));
        }
        for (int i = 0; i < count; i++) {
            if (!IsCluster(items, i))
                seeds.Add(i);
        }

        return [.. seeds];
    }

    /// <summary>Each item's place among all of them by name.</summary>
    private static int[] Places(int count, Comparison<int>? names) {
        int[] place = new int[count];
        for (int i = 0; i < count; i++)
            place[i] = i;
        if (names is null)
            return place;
        int[] sorted = (int[])place.Clone();
        sorted.AsSpan().Sort((a, b) => names(a, b) is var order && order != 0 ? order : a.CompareTo(b));
        for (int i = 0; i < count; i++)
            place[sorted[i]] = i;
        return place;
    }

    private static void SortByEnd(LayeredGraph graph, List<int> edges, int[] place, bool parentFirst) => LaneGeometry.Span(edges).Sort((a, b) => place[Ends(graph.Edges[a], parentFirst).To] is var x && place[Ends(graph.Edges[b], parentFirst).To] is var y && x != y ? x.CompareTo(y) : a.CompareTo(b));

    /// <summary>One node of a lane a rank, by <paramref name="place"/>; an edge between lanes only keeps its target from an earlier rank.</summary>
    private static int[] Compact(LayeredGraph graph, int count, int edges, bool[] closing, int[] place, bool parentFirst, bool generations, bool clusters) {
        ReadOnlySpan<LayeredGraph.Item> items = graph.Items;
        (int[] enteringStart, _) = Adjacent(graph, count, edges, closing, parentFirst, leaving: false, clusters);
        (int[] start, int[] leading) = Adjacent(graph, count, edges, closing, parentFirst, leaving: true, clusters);
        int[] ranks = new int[count];
        // By lane, the first for the nodes in none.
        int[] nextFree = new int[items.Length + 1];
        int[] entering = new int[count];
        // The nodes that are free, by name; those without any edge take their own places among them in source order.
        var ready = new List<int>();
        var single = new List<int>();
        for (int i = 0; i < count; i++) {
            entering[i] = enteringStart[i + 1] - enteringStart[i];
            bool leads = start[i + 1] > start[i];
            if (entering[i] != 0 || (IsCluster(items, i) && !(clusters && leads)))
                continue;
            ready.Add(i);
            if (!leads)
                single.Add(i);
        }
        LaneGeometry.Span(ready).Sort((a, b) => place[a].CompareTo(place[b]));
        for (int i = 0, next = 0; i < ready.Count; i++) {
            if (start[ready[i] + 1] == start[ready[i]])
                ready[i] = single[next++];
        }
        // A node that becomes free goes before the first with a later name; to the right, after all that were free already.
        var freed = new List<int>();
        for (int head = 0; head < ready.Count; head++) {
            int node = ready[head], lane = LaneOf(graph.Items, node);
            // A cluster stands on no rank and takes none.
            if (IsCluster(graph.Items, node)) {
                ranks[node] = 0;
            }
            else {
                ranks[node] = Math.Max(ranks[node], nextFree[lane + 1]);
                nextFree[lane + 1] = ranks[node] + 1;
            }
            foreach (int to in leading.AsSpan(start[node]..start[node + 1])) {
                ranks[to] = Math.Max(ranks[to], ranks[node] + (LaneOf(graph.Items, to) == lane ? 1 : 0));
                if (--entering[to] != 0)
                    continue;
                if (generations) {
                    freed.Add(to);
                    continue;
                }
                int at = head + 1;
                while (at < ready.Count && place[ready[at]] < place[to])
                    at++;
                LaneWork.Spend((ready.Count - head) / 4);
                ready.Insert(at, to);
            }
            if (generations && head == ready.Count - 1) {
                LaneGeometry.Span(freed).Sort((a, b) => place[a].CompareTo(place[b]));
                ready.AddRange(freed);
                freed.Clear();
            }
        }
        return ranks;
    }

    /// <summary>
    /// Mermaid 13's ranks for <c>ignoreCrossLaneEdges: false</c> (core/src/layout/swimlane phase2.gravity.ts over phase2.longestPath.ts):
    /// the longest way to each node over every edge, with an edge that closes a circle turned round, then each node drawn to the
    /// middle of its neighbours. A node alone after one in another lane starts beside it. <c>optimizeRanksByCrossings</c> changes
    /// nothing: it only lifts a node off its lowest rank, where the longest way already puts every node.
    /// </summary>
    private static int[] Gravity(LayeredGraph graph, int count, int edges, bool[] closing, int[] place, bool parentFirst, bool clusters) {
        const int Rounds = 8;
        (int[] beforeStart, int[] before) = Adjacent(graph, count, edges, closing, parentFirst, leaving: false, clusters);
        (int[] afterStart, int[] after) = Adjacent(graph, count, edges, closing, parentFirst, leaving: true, clusters);
        int[] lanes = new int[count];
        int[] waiting = new int[count];
        int[] ranks = new int[count];
        var order = new List<int>(count);
        var ready = new PriorityQueue<int, int>(count);
        for (int i = 0; i < count; i++) {
            // A lane is in no lane itself (lanes.ts laneIdOf), nor in the one of the loose nodes.
            lanes[i] = IsCluster(graph.Items, i) && graph.Items[i].Parent < 0 ? -2 : Lane(graph.Items, i);
            waiting[i] = beforeStart[i + 1] - beforeStart[i];
            if (waiting[i] == 0 && (!IsCluster(graph.Items, i) || (clusters && afterStart[i + 1] > afterStart[i])))
                ready.Enqueue(i, place[i]);
        }
        while (ready.TryDequeue(out int node, out _)) {
            order.Add(node);
            ReadOnlySpan<int> sources = before.AsSpan(beforeStart[node]..beforeStart[node + 1]);
            ranks[node] = sources is [int only] && lanes[only] != lanes[node] ? ranks[only] : Lowest(sources);
            foreach (int next in after.AsSpan(afterStart[node]..afterStart[node + 1])) {
                if (--waiting[next] == 0)
                    ready.Enqueue(next, place[next]);
            }
        }
        for (int round = 0; round < Rounds; round++) {
            bool changed = false;
            for (int i = 0; i < order.Count; i++)
                changed |= Relax(order[i]);
            for (int i = order.Count - 1; i >= 0; i--)
                changed |= Relax(order[i]);
            if (!changed)
                break;
        }
        foreach (int node in order)
            ranks[node] = Math.Max(ranks[node], Lowest(before.AsSpan(beforeStart[node]..beforeStart[node + 1])));
        for (int i = order.Count - 1; i >= 0; i--)
            ranks[order[i]] = Math.Min(ranks[order[i]], Highest(after.AsSpan(afterStart[order[i]]..afterStart[order[i] + 1])));
        return ranks;

        // Whether the node moves to the middle of where the nodes before and after it want it, within what they allow.
        bool Relax(int node) {
            ReadOnlySpan<int> sources = before.AsSpan(beforeStart[node]..beforeStart[node + 1]), targets = after.AsSpan(afterStart[node]..afterStart[node + 1]);
            if (sources.IsEmpty && targets.IsEmpty)
                return false;
            double wanted = (sources.IsEmpty ? ranks[node] : Mean(sources) + 1) + (targets.IsEmpty ? ranks[node] : Mean(targets) - 1);
            int rank = Math.Min(Math.Max((int)Math.Floor((wanted / 2) + 0.5), Lowest(sources)), Highest(targets));
            if (rank == ranks[node])
                return false;
            ranks[node] = rank;
            return true;
        }

        double Mean(ReadOnlySpan<int> nodes) {
            long sum = 0;
            foreach (int node in nodes)
                sum += ranks[node];
            return (double)sum / nodes.Length;
        }

        int Lowest(ReadOnlySpan<int> sources) {
            int lowest = 0;
            foreach (int source in sources)
                lowest = Math.Max(lowest, ranks[source] + 1);
            return lowest;
        }

        int Highest(ReadOnlySpan<int> targets) {
            int highest = int.MaxValue;
            foreach (int target in targets)
                highest = Math.Min(highest, ranks[target] - 1);
            return highest;
        }
    }

    /// <summary>The nodes each node's edges lead to, or come from, each node's in one run; an edge that closes a circle is turned round.</summary>
    private static (int[] Start, int[] Nodes) Adjacent(LayeredGraph graph, int count, int edges, bool[] closing, bool parentFirst, bool leaving, bool clusters) {
        int[] start = new int[count + 2];
        for (int e = 0; e < edges; e++) {
            if (Kept(e, out int node, out _))
                start[node + 2]++;
        }

        for (int i = 2; i < start.Length; i++)
            start[i] += start[i - 1];
        int[] nodes = new int[start[^1]];
        for (int e = 0; e < edges; e++) {
            if (Kept(e, out int node, out int other))
                nodes[start[node + 1]++] = other;
        }

        return (start, nodes);

        bool Kept(int e, out int node, out int other) {
            (int from, int to) = Ends(graph.Edges[e], parentFirst);
            (node, other) = closing[e] == leaving ? (to, from) : (from, to);
            return from != to && (clusters || (!IsCluster(graph.Items, from) && !IsCluster(graph.Items, to)));
        }
    }

    /// <summary>The lane of <paramref name="item"/>: the topmost cluster it is in, itself when it is that, or -1.</summary>
    internal static int LaneOf(ReadOnlySpan<LayeredGraph.Item> items, int item) => items[item].Parent < 0 && IsCluster(items, item) ? item : Lane(items, item);

    /// <summary>The topmost cluster <paramref name="node"/> is in, or -1.</summary>
    internal static int Lane(ReadOnlySpan<LayeredGraph.Item> items, int node) {
        int parent = items[node].Parent;
        if (parent < 0)
            return -1;
        while (items[parent].Parent >= 0)
            parent = items[parent].Parent;
        return parent;
    }

    /// <summary>An edge's ends, from the earlier node when <paramref name="parentFirst"/>.</summary>
    internal static (int From, int To) Ends(in LayeredGraph.Edge edge, bool parentFirst) =>
        parentFirst && edge.To < edge.From ? (edge.To, edge.From) : (edge.From, edge.To);

    private static bool IsCluster(ReadOnlySpan<LayeredGraph.Item> items, int i) => items[i].Kind == LayeredGraph.ItemKind.Cluster;
}
