using System.Runtime.InteropServices;

namespace Diagramma.Layout.Cells;

/// <summary>A directed connection between zero-based node indices.</summary>
internal readonly record struct GraphConnection(int From, int To);

/// <summary>Retained, renderer-independent layers and strongly connected components.</summary>
internal sealed class LayerRanking {
    /// <summary>Layer for each node; connected cycles occupy the same layer.</summary>
    public ReadOnlyMemory<int> Ranks { get; }
    /// <summary>Component for each node. Component numbers have no ordering contract.</summary>
    public ReadOnlyMemory<int> Components { get; }

    internal LayerRanking(int[] ranks, int[] components) {
        Ranks = ranks;
        Components = components;
    }
}

/// <summary>Dependency-free graph ranking shared by Markdown and direct diagram consumers.</summary>
internal static class LayeredLayout {
    // SCC condensation adapted from fullscreen Charts/Rendering/ChartDiagram.cs.
    // Same copyright holder and MIT terms as this project; covered by LICENSE (see SOURCES.md).
    /// <summary>Groups cycles, then ranks the resulting acyclic component graph.</summary>
    /// <remarks>Accepts up to 1,024 nodes and 16,384 connections. Input is never retained or modified.</remarks>
    public static LayerRanking Rank(int nodeCount, ReadOnlySpan<GraphConnection> connections) {
        if (nodeCount is < 0 or > 1024)
            throw new ArgumentOutOfRangeException(nameof(nodeCount));
        if (connections.Length > 16384)
            throw new ArgumentOutOfRangeException(nameof(connections));
        foreach (GraphConnection connection in connections) {
            if ((uint)connection.From >= nodeCount || (uint)connection.To >= nodeCount)
                throw new ArgumentOutOfRangeException(nameof(connections), "Connection endpoints must name existing nodes.");
        }
        int[] offsets = new int[nodeCount + 1];
        foreach (GraphConnection connection in connections)
            offsets[connection.From + 1]++;
        for (int node = 1; node <= nodeCount; node++)
            offsets[node] += offsets[node - 1];
        int[] cursors = (int[])offsets.Clone();
        int[] children = new int[connections.Length];
        foreach (GraphConnection connection in connections)
            children[cursors[connection.From]++] = connection.To;
        int[] indices = new int[nodeCount];
        Array.Fill(indices, -1);
        int[] low = new int[nodeCount];
        int[] components = new int[nodeCount];
        int[] stack = new int[nodeCount];
        bool[] active = new bool[nodeCount];
        int next = 0;
        int componentCount = 0;
        int stackCount = 0;
        for (int node = 0; node < nodeCount; node++) {
            if (indices[node] < 0)
                Visit(node);
        }

        int[] componentOffsets = new int[componentCount + 1];
        int[] incoming = new int[componentCount];
        foreach (GraphConnection connection in connections) {
            int from = components[connection.From];
            int to = components[connection.To];
            if (from == to)
                continue;
            componentOffsets[from + 1]++;
            incoming[to]++;
        }
        for (int index = 1; index <= componentCount; index++)
            componentOffsets[index] += componentOffsets[index - 1];
        Array.Copy(componentOffsets, cursors, componentOffsets.Length);
        int[] targets = new int[componentOffsets[componentCount]];
        foreach (GraphConnection connection in connections) {
            int from = components[connection.From];
            int to = components[connection.To];
            if (from != to)
                targets[cursors[from]++] = to;
        }
        int[] ranks = new int[componentCount];
        // Reuse the DFS stack as a topological queue.
        int head = 0;
        int tail = 0;
        for (int component = 0; component < componentCount; component++) {
            if (incoming[component] == 0)
                stack[tail++] = component;
        }

        while (head < tail) {
            int component = stack[head++];
            for (int index = componentOffsets[component]; index < componentOffsets[component + 1]; index++) {
                int target = targets[index];
                ranks[target] = Math.Max(ranks[target], ranks[component] + 1);
                if (--incoming[target] == 0)
                    stack[tail++] = target;
            }
        }
        int[] nodeRanks = new int[nodeCount];
        for (int node = 0; node < nodeCount; node++)
            nodeRanks[node] = ranks[components[node]];
        return new(nodeRanks, components);


        void Visit(int node) {
            indices[node] = low[node] = next++;
            stack[stackCount++] = node;
            active[node] = true;
            for (int index = offsets[node]; index < offsets[node + 1]; index++) {
                int child = children[index];
                if (indices[child] < 0) {
                    Visit(child);
                    low[node] = Math.Min(low[node], low[child]);
                }
                else if (active[child]) {
                    low[node] = Math.Min(low[node], indices[child]);
                }
            }
            if (low[node] != indices[node])
                return;
            int member;
            do {
                member = stack[--stackCount];
                active[member] = false;
                components[member] = componentCount;
            } while (member != node);
            componentCount++;
        }
    }

    /// <summary>
    /// Ranks along the flow the way Mermaid does: a cycle is broken by turning around the connections found by
    /// <see cref="FindBackEdges"/>, so its nodes follow each other instead of sharing a rank. A self-loop has no rank.
    /// </summary>
    internal static LayerRanking RankAcyclic(int nodeCount, ReadOnlySpan<GraphConnection> connections, Span<bool> reversed) {
        FindBackEdges(nodeCount, connections, reversed, []);
        GraphConnection[] turned = ArrayPool<GraphConnection>.Shared.Rent(connections.Length);
        try {
            for (int i = 0; i < connections.Length; i++)
                turned[i] = reversed[i] ? new(connections[i].To, connections[i].From) : connections[i];
            return Rank(nodeCount, turned.AsSpan(0, connections.Length));
        }
        finally {
            ArrayPool<GraphConnection>.Shared.Return(turned);
        }
    }

    /// <summary>
    /// Walks depth-first from every node in order, following connections in order, and marks in
    /// <paramref name="reversed"/> each connection that leads back into the open path (self-loops included); turned
    /// around, they leave the graph acyclic. <paramref name="finished"/>, when not empty, receives the nodes in
    /// finishing order: read backwards it is topological once the marked connections are turned. With
    /// <paramref name="sourcesFirst"/> the walk starts from the nodes nothing leads into, in the order of their first
    /// connection, and only then from the nodes not yet reached, in order (Mermaid 13's <c>orient</c>, layered.ts, #1215
    /// D717): a node written before the connection into it no longer becomes the top of its cycle.
    /// </summary>
    internal static void FindBackEdges(int nodeCount, ReadOnlySpan<GraphConnection> connections, Span<bool> reversed, Span<int> finished,
        bool sourcesFirst = false) {
        reversed[..connections.Length].Clear();
        int size = (nodeCount * (sourcesFirst ? 5 : 4)) + 1 + connections.Length;
        // Connections are two ints each. The pool keeps one array of a type and size for each thread, and the layouts hold theirs
        // of int while they lay out.
        GraphConnection[] rented = ArrayPool<GraphConnection>.Shared.Rent((size + 1) / 2);
        try {
            Span<int> scratch = MemoryMarshal.Cast<GraphConnection, int>(rented.AsSpan())[..size];
            scratch.Clear();
            Span<int> offsets = scratch[..(nodeCount + 1)];
            Span<int> cursor = scratch.Slice(nodeCount + 1, nodeCount);
            Span<int> state = scratch.Slice((nodeCount * 2) + 1, nodeCount);
            Span<int> path = scratch.Slice((nodeCount * 3) + 1, nodeCount);
            Span<int> order = scratch.Slice((nodeCount * 4) + 1, connections.Length);
            // With sourcesFirst: per node, whether a connection leads into it.
            Span<int> fed = sourcesFirst ? scratch.Slice((nodeCount * 4) + 1 + connections.Length, nodeCount) : [];
            foreach (GraphConnection connection in connections)
                offsets[connection.From + 1]++;
            for (int node = 0; node < nodeCount; node++)
                offsets[node + 1] += offsets[node];
            for (int i = 0; i < connections.Length; i++) {
                int from = connections[i].From;
                order[offsets[from] + cursor[from]++] = i;
            }
            cursor.Clear();
            if (sourcesFirst) {
                foreach (GraphConnection connection in connections)
                    fed[connection.To] = 1;
            }
            int done = 0;
            int roots = sourcesFirst ? connections.Length + nodeCount : nodeCount;
            for (int k = 0; k < roots; k++) {
                int root = !sourcesFirst ? k : k < connections.Length ? connections[k].From : k - connections.Length;
                if (state[root] != 0 || (sourcesFirst && k < connections.Length && fed[root] != 0))
                    continue;
                int top = 0;
                path[top++] = root;
                state[root] = 1;
                while (top > 0) {
                    int node = path[top - 1];
                    if (cursor[node] == offsets[node + 1] - offsets[node]) {
                        state[node] = 2;
                        top--;
                        if (!finished.IsEmpty)
                            finished[done++] = node;
                        continue;
                    }
                    int connection = order[offsets[node] + cursor[node]++];
                    int to = connections[connection].To;
                    if (state[to] == 1) {
                        reversed[connection] = true;
                    }
                    else if (state[to] == 0) {
                        state[to] = 1;
                        path[top++] = to;
                    }
                }
            }
        }
        finally {
            ArrayPool<GraphConnection>.Shared.Return(rented);
        }
    }
}
