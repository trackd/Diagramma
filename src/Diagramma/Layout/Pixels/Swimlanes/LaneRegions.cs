using System.Numerics;

namespace Diagramma.Layout.Pixels.Swimlanes;

/// <summary>
/// Keeps the concurrent regions of a state together in a lane, one after another as written, each with its states in the order they
/// have, and the groups in a lane where one would else have a box in its frame that is not in it: a step of our own after the ranks.
/// Mermaid 13 ranks a lane's boxes without regard to regions and groups, so that they run into each other.
/// </summary>
internal static class LaneRegions {
    /// <summary>Where a drawing's dividers run: midway between two regions of a group, over all of it, as the state diagram draws them.</summary>
    internal static List<(Vector2 From, Vector2 To)> Dividers(LayeredGraph graph, LaneDrawing lanes) {
        List<(Vector2 From, Vector2 To)> dividers = [];
        if (graph.LaneFacts.Length != graph.Items.Length)
            return dividers;
        // A group's regions in the order written, which is the order they stand in along the flow, or against it.
        var last = new Dictionary<int, int>();
        for (int i = 0; i < graph.Items.Length; i++) {
            if (!graph.LaneFacts[i].Region || graph.Items[i].Parent is not (>= 0 and int group))
                continue;
            if (last.TryGetValue(group, out int before)) {
                (Vector2 a, Vector2 b) = (lanes.At[before], lanes.At[i]);
                (Vector2 low, Vector2 high) = (lanes.At[group] - (lanes.Sizes[group] / 2), lanes.At[group] + (lanes.Sizes[group] / 2));
                Vector2 apart = Vector2.Abs(b - a) - ((lanes.Sizes[before] + lanes.Sizes[i]) / 2);
                // From the border of the one that faces the other, and back.
                Vector2 way = new(MathF.Sign(b.X - a.X), MathF.Sign(b.Y - a.Y));
                Vector2 middle = (a + (way * lanes.Sizes[before] / 2) + b - (way * lanes.Sizes[i] / 2)) / 2;
                if (apart.Y >= -0.01f)
                    dividers.Add((new(low.X, middle.Y), new(high.X, middle.Y)));
                else if (apart.X >= -0.01f)
                    dividers.Add((new(middle.X, low.Y), new(middle.X, high.Y)));
            }
            last[group] = i;
        }
        return dividers;
    }

    /// <summary>Per group the links between two of the items directly in it, each for the item or for something in it.</summary>
    private static Dictionary<int, List<(int From, int To)>> Between(LayeredGraph graph) {
        var links = new Dictionary<int, List<(int From, int To)>>();
        var above = new Dictionary<int, int>();
        ReadOnlySpan<LayeredGraph.Item> items = graph.Items;
        foreach (LayeredGraph.Edge edge in graph.Edges) {
            // The items over the start, each with the one below it on the way there.
            above.Clear();
            for (int item = edge.From; items[item].Parent is >= 0 and int parent; item = parent)
                above[parent] = item;
            for (int item = edge.To; items[item].Parent is >= 0 and int parent; item = parent) {
                LaneWork.Spend(1);
                if (!above.TryGetValue(parent, out int start))
                    continue;
                if (start != item) {
                    if (!links.TryGetValue(parent, out List<(int From, int To)>? those))
                        links.Add(parent, those = []);
                    those.Add((start, item));
                }
                break;
            }
        }
        return links;
    }

    /// <summary>
    /// Parts in the order of the links between them: the next is the first by rank that nothing left leads to; in a circle, one
    /// that something placed leads to. A group's own start would else bring it before what leads to it.
    /// </summary>
    private static List<(int Rank, int Place, List<int> Boxes)> Following(List<(int Rank, int Place, List<int> Boxes)> units, List<(int From, int To)> links) {
        var at = new Dictionary<int, int>();
        for (int i = 0; i < units.Count; i++)
            at[units[i].Place] = i;
        int[] waits = new int[units.Count];
        bool[] reached = new bool[units.Count];
        var after = new List<int>?[units.Count];
        foreach ((int from, int to) in links) {
            if (at.TryGetValue(from, out int a) && at.TryGetValue(to, out int b)) {
                (after[a] ??= []).Add(b);
                waits[b]++;
            }
        }

        var order = new List<(int Rank, int Place, List<int> Boxes)>(units.Count);
        bool[] placed = new bool[units.Count];
        while (order.Count < units.Count) {
            LaneWork.Spend(units.Count);
            int next = -1;
            for (int i = 0; i < placed.Length; i++) {
                if (!placed[i] && (next < 0 || Before(i, next)))
                    next = i;
            }

            placed[next] = true;
            order.Add(units[next]);
            foreach (int to in after[next] ?? [])
                (reached[to], waits[to]) = (true, waits[to] - 1);
        }
        return order;

        // They come by rank, so the first of equals stays.
        bool Before(int a, int b) {
            return waits[a] == 0 != (waits[b] == 0) ? waits[a] == 0 : waits[a] > 0 && reached[a] && !reached[b];
        }
    }

    /// <summary>
    /// Ranks the boxes anew in the lanes with a split group and in those of <paramref name="whole"/>, whose groups all stay together,
    /// and tells which edges run against the flow then.
    /// </summary>
    internal static void Stack(LayeredGraph graph, ReadOnlySpan<LaneItem> facts, int[] ranks, bool[] closing, SortedSet<int>? whole) {
        int count = ranks.Length;
        bool[] region = new bool[count];
        bool[] split = new bool[count];
        for (int i = 0; i < count; i++) {
            if (facts[i].Region && graph.Items[i].Parent is >= 0 and int parent)
                region[i] = split[parent] = true;
        }

        SortedSet<int> lanes = whole is null ? [] : [.. whole];
        for (int i = 0; i < count; i++) {
            if (split[i])
                lanes.Add(LaneRanks.LaneOf(graph.Items, i));
        }

        if (lanes.Count == 0)
            return;
        // The links between the parts of each group, a group in it being one part.
        Dictionary<int, List<(int From, int To)>>? between = whole is not null ? Between(graph) : null;
        bool follow = false;
        var children = new List<int>?[count];
        for (int i = 0; i < count; i++) {
            if (graph.Items[i].Parent is >= 0 and int parent)
                (children[parent] ??= []).Add(i);
        }

        bool[] moved = new bool[count];
        foreach (int lane in lanes) {
            follow = whole?.Contains(lane) == true;
            List<int> order = split[lane] ? Parted(lane) : Flowing(lane);
            LaneWork.Spend(order.Count);
            int[] free = new int[order.Count];
            for (int i = 0; i < free.Length; i++)
                free[i] = ranks[order[i]];
            int[] old = (int[])free.Clone();
            Array.Sort(free);
            for (int i = 0; i < free.Length; i++) {
                // Two that shared a rank still do, but not across the end of a region or a whole group.
                int before = i > 0 ? ranks[order[i - 1]] : -1;
                ranks[order[i]] = i > 0 && old[i] == old[i - 1] && Home(order[i]) == Home(order[i - 1])
                    && (!follow || graph.Items[order[i]].Parent == graph.Items[order[i - 1]].Parent) ? before : Math.Max(before + 1, free[i]);
                moved[order[i]] = true;
            }
        }
        for (int e = 0; e < closing.Length; e++) {
            (int from, int to) = (graph.Edges[e].From, graph.Edges[e].To);
            if (from != to && (moved[from] || moved[to]) && !IsCluster(from) && !IsCluster(to))
                closing[e] = ranks[from] > ranks[to];
        }

        bool IsCluster(int item) {
            return graph.Items[item].Kind == LayeredGraph.ItemKind.Cluster;
        }

        int Home(int item) {
            while (item >= 0 && !region[item])
                item = graph.Items[item].Parent;
            return item;
        }

        // The boxes of a group in the order of their ranks, those of a split group in it all at the place of the first.
        List<int> Flowing(int group) {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            var units = new List<(int Rank, int Place, List<int> Boxes)>();
            Collect(group, units);
            units.Sort();
            return Joined(follow && between!.TryGetValue(group, out List<(int From, int To)>? links) && units.Exists(static unit => unit.Boxes.Count > 1) ? Following(units, links) : units);
        }

        // A split group's: its regions as written, and before or after them what else is in it.
        List<int> Parted(int group) {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            (List<(int Rank, int Place, List<int> Boxes)>? parts, List<(int Rank, int Place, List<int> Boxes)>? others) = (new List<(int Rank, int Place, List<int> Boxes)>(), new List<(int Rank, int Place, List<int> Boxes)>());
            int first = int.MaxValue;
            foreach (int child in children[group] ?? []) {
                if (region[child]) {
                    List<int> boxes = IsCluster(child) ? split[child] ? Parted(child) : Flowing(child) : [child];
                    parts.Add((0, child, boxes));
                    first = Math.Min(first, Rank(boxes));
                }
                else {
                    Add(child, others);
                }
            }

            others.Sort();
            List<int> order = [];
            foreach ((int rank, _, List<int> boxes) in others) {
                if (rank < first)
                    order.AddRange(boxes);
            }

            order.AddRange(Joined(parts));
            foreach ((int rank, _, List<int> boxes) in others) {
                if (rank >= first)
                    order.AddRange(boxes);
            }

            return order;
        }

        void Collect(int group, List<(int Rank, int Place, List<int> Boxes)> units) {
            foreach (int child in children[group] ?? [])
                Add(child, units);
        }

        void Add(int item, List<(int Rank, int Place, List<int> Boxes)> units) {
            if (!IsCluster(item)) {
                units.Add((ranks[item], item, [item]));
            }
            else if (split[item]) {
                List<int> boxes = Parted(item);
                units.Add((Rank(boxes), item, boxes));
            }
            else if (Flowing(item) is { Count: > 0 } whole) {
                units.Add((Rank(whole), item, whole));
            }
        }

        int Rank(List<int> boxes) {
            int least = int.MaxValue;
            foreach (int box in boxes)
                least = Math.Min(least, ranks[box]);
            return least;
        }

        static List<int> Joined(List<(int Rank, int Place, List<int> Boxes)> units) {
            List<int> order = [];
            foreach ((_, _, List<int> boxes) in units)
                order.AddRange(boxes);
            return order;
        }
    }
}
