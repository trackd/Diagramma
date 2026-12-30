namespace Diagramma.Layout.Pixels.Routing;

/// <summary>
/// The router's open set: <see cref="PriorityQueue{TElement, TPriority}"/> of states by float cost, step for step (the same
/// quaternary heap, moves and comparisons, so equal costs come out in the same order), with the costs in an array of their own.
/// A search compares costs far more often than it moves states, and four children's costs then share a cache line. No cost is NaN.
/// </summary>
internal sealed class RouteQueue {
    private const int Arity = 4, Log2Arity = 2;
    private long[] _states = new long[16];
    private float[] _costs = new float[16];
    private int _size;

    internal int Count => _size;

    internal void Clear() => _size = 0;

    internal void Enqueue(long state, float cost) {
        int index = _size;
        if (_states.Length == index) {
            int grown = Math.Max(index * 2, index + Arity);
            Array.Resize(ref _states, grown);
            Array.Resize(ref _costs, grown);
        }
        _size = index + 1;
        long[] states = _states;
        float[] costs = _costs;
        while (index > 0) {
            int parent = (index - 1) >> Log2Arity;
            if (cost >= costs[parent])
                break;
            states[index] = states[parent];
            costs[index] = costs[parent];
            index = parent;
        }
        states[index] = state;
        costs[index] = cost;
    }

    internal bool TryDequeue(out long state, out float cost) {
        if (_size == 0) {
            (state, cost) = (0, 0);
            return false;
        }
        (state, cost) = (_states[0], _costs[0]);
        int last = --_size;
        if (last > 0)
            MoveDown(_states[last], _costs[last]);
        return true;
    }

    private void MoveDown(long state, float cost) {
        long[] states = _states;
        float[] costs = _costs;
        int size = _size, index = 0, child;
        while ((child = (index << Log2Arity) + 1) < size) {
            int least = child;
            float leastCost = costs[child];
            int bound = Math.Min(child + Arity, size);
            while (++child < bound) {
                if (costs[child] < leastCost)
                    (least, leastCost) = (child, costs[child]);
            }
            if (cost <= leastCost)
                break;
            states[index] = states[least];
            costs[index] = leastCost;
            index = least;
        }
        states[index] = state;
        costs[index] = cost;
    }
}
