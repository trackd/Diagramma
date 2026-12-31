namespace Diagramma.Layout.Cells;

// Boxes beside a subgraph stand by the boxes inside it that they are linked to, as in Mermaid 13, whose layered layout places the
// content of every subgraph and the boxes round it in one graph (`compoundLayout` in core/src/layout/layered/compound.ts).
internal static partial class GraphLayout {
    /// <summary>
    /// Moves the boxes of the outermost scope that have links only across a subgraph's frame along their rank, to the middle of the
    /// boxes inside that they are linked to, in the order of those, <paramref name="apart"/> cells from each other, so that the links
    /// cross the frame straight. A rank with any other box in it stays as it is. <paramref name="place"/> has every node's cell across the
    /// flow, <paramref name="near"/> and <paramref name="labelAt"/> the edges', <paramref name="widest"/> the cells they span.
    /// </summary>
    private static void Face(List<Node> nodes, List<Edge> edges, List<BoundaryEdge> boundaryEdges, int ranks, ReadOnlySpan<int> boxes, bool horizontal, int apart,
        Span<int> place, Span<int> near, Span<int> labelAt, ref int widest) {
        int n = nodes.Count;
        if (n > 256)
            return;
        // The doubled middles of the boxes each is linked to, summed, and how many; -1 for a box that has other links, or content.
        Buffer256<int> sumRoom = default, linkRoom = default, orderRoom = default, blockRoom = default;
        Span<int> sum = sumRoom, links = linkRoom, order = orderRoom, block = blockRoom;
        sum[..n].Clear();
        links[..n].Clear();
        foreach (BoundaryEdge edge in boundaryEdges) {
            for (int end = 0; end < 2; end++) {
                int outside = Index(end == 0 ? edge.From : edge.To);
                if (outside < 0 || nodes[outside].Content is not null || !Inside(end == 0 ? edge.To : edge.From, boxes, place, out int middle))
                    continue;
                sum[outside] += middle;
                links[outside]++;
            }
        }
        foreach (Edge edge in edges) {
            if (!edge.Deferred)
                links[edge.From] = links[edge.To] = 0;
        }
        bool moved = false;
        for (int r = 0; r < ranks; r++) {
            int count = 0;
            bool all = true;
            for (int index = 0; index < n; index++) {
                if (nodes[index].Rank != r)
                    continue;
                all &= links[index] > 0;
                // In the order of the places they want, which is their left (or top) cell, doubled.
                if (links[index] > 0)
                    sum[index] = (sum[index] / links[index]) - Size(index, boxes);
                int at = count++;
                for (; at > 0 && sum[order[at - 1]] > sum[index]; at--)
                    order[at] = order[at - 1];
                order[at] = index;
            }
            if (!all || count == 0)
                continue;
            // Each at its place, or where they would meet, side by side round the mean of their places: blocks that meet are joined.
            int blocks = 0;
            for (int i = 0; i < count; i++) {
                block[blocks++] = i;
                while (blocks > 1 && Start(block[blocks - 2], block[blocks - 1], boxes, sum, order) + Length(block[blocks - 2], block[blocks - 1], boxes, order) > Start(block[blocks - 1], i + 1, boxes, sum, order))
                    blocks--;
            }
            for (int b = 0; b < blocks; b++) {
                int end = b + 1 < blocks ? block[b + 1] : count, at = Start(block[b], end, boxes, sum, order);
                for (int i = block[b]; i < end; i++) {
                    place[order[i]] = at;
                    at += Size(order[i], boxes) + apart;
                }
            }
            moved = true;
        }
        if (!moved)
            return;
        int lowest = 0, highest = widest - 1;
        for (int index = 0; index < n; index++) {
            lowest = Math.Min(lowest, place[index]);
            highest = Math.Max(highest, place[index] + Size(index, boxes) - 1);
        }
        widest = highest - lowest + 1;
        if (lowest == 0)
            return;
        foreach (ref int cell in place)
            cell -= lowest;
        foreach (ref int cell in near)
            cell = cell == int.MinValue ? cell : cell - lowest;
        foreach (ref int cell in labelAt)
            cell = cell == int.MinValue ? cell : cell - lowest;

        int Size(int index, ReadOnlySpan<int> boxes) {
            return boxes[(2 * index) + (horizontal ? 1 : 0)];
        }

        // Where a run of boxes, side by side, starts so that they are off their places by as much either way.
        int Start(int first, int end, ReadOnlySpan<int> boxes, ReadOnlySpan<int> sum, ReadOnlySpan<int> order) {
            int total = 0, offset = 0;
            for (int i = first; i < end; i++) {
                total += sum[order[i]] - (2 * offset);
                offset += Size(order[i], boxes) + apart;
            }
            return (int)Math.Floor(total / (2.0 * (end - first)));
        }

        // The cells it takes, with the gap past it.
        int Length(int first, int end, ReadOnlySpan<int> boxes, ReadOnlySpan<int> order) {
            int cells = 0;
            for (int i = first; i < end; i++)
                cells += Size(order[i], boxes) + apart;
            return cells;
        }

        int Index(string id) {
            for (int index = 0; index < nodes.Count; index++) {
                if (nodes[index].Id == id)
                    return index;
            }
            return -1;
        }

        // The doubled middle across the flow of a box inside a subgraph of this scope, which is drawn in the middle of its frame, under its title.
        bool Inside(string id, ReadOnlySpan<int> boxes, ReadOnlySpan<int> place, out int middle) {
            for (int index = 0; index < nodes.Count; index++) {
                if (nodes[index].Content is not { } child)
                    continue;
                foreach (SceneShape shape in child.Shapes.Span) {
                    if (shape.Id != id)
                        continue;
                    middle = horizontal ? (2 * (place[index] + ContentTop(nodes[index]) + shape.Y)) + shape.Height
                        : (2 * (place[index] + ((boxes[2 * index] - child.Width) / 2) + shape.X)) + shape.Width;
                    return true;
                }
            }
            middle = 0;
            return false;
        }
    }

    /// <summary>The rows from a box's top to its content's, past its title.</summary>
    private static int ContentTop(Node node) => TitleRows(node) + 1 + (node.Split ? 0 : 1);
}
