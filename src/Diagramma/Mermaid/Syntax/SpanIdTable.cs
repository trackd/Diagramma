namespace Diagramma.Mermaid.Syntax;

/// <summary>
/// Open-addressing map from an identifier's source text to an element index. Keys are <see cref="SourceSpan"/>s into the
/// parsed source, so lookups never create strings. Buckets are pooled.
/// </summary>
internal struct SpanIdTable {
    private int[]? _buckets; // element index + 1; 0 marks an empty bucket
    private int _mask;
    private int _count;

    public void Clear() {
        if (_count == 0)
            return;
        _buckets.AsSpan(0, _mask + 1).Clear();
        _count = 0;
    }

    public void Release() {
        if (_buckets is not null)
            ArrayPool<int>.Shared.Return(_buckets);
        _buckets = null;
        _mask = 0;
        _count = 0;
    }

    /// <summary>Finds <paramref name="key"/>; <paramref name="keys"/> maps a stored index back to its key span.</summary>
    public readonly int Find(ReadOnlySpan<char> source, ReadOnlySpan<char> key, ReadOnlySpan<SourceSpan> keys) {
        if (_buckets is null)
            return -1;
        for (int slot = Hash(key) & _mask; ; slot = (slot + 1) & _mask) {
            int entry = _buckets[slot];
            if (entry == 0)
                return -1;
            if (keys[entry - 1].Of(source).SequenceEqual(key))
                return entry - 1;
        }
    }

    /// <summary>Adds an index whose key is known to be absent; <paramref name="keys"/> must already contain it.</summary>
    public void Add(ReadOnlySpan<char> source, int index, ReadOnlySpan<SourceSpan> keys) {
        if (_buckets is null || (_count + 1) * 2 > _mask + 1)
            Grow(source, keys);
        Insert(_buckets!, _mask, Hash(keys[index].Of(source)), index);
        _count++;
    }

    private void Grow(ReadOnlySpan<char> source, ReadOnlySpan<SourceSpan> keys) {
        int size = _buckets is null ? 64 : (_mask + 1) * 2;
        int[] next = ArrayPool<int>.Shared.Rent(size);
        int mask = size - 1;
        next.AsSpan(0, size).Clear();
        if (_buckets is not null) {
            foreach (int entry in _buckets.AsSpan(0, _mask + 1)) {
                if (entry != 0)
                    Insert(next, mask, Hash(keys[entry - 1].Of(source)), entry - 1);
            }

            ArrayPool<int>.Shared.Return(_buckets);
        }

        _buckets = next;
        _mask = mask;
    }

    private static void Insert(int[] buckets, int mask, int hash, int index) {
        int slot = hash & mask;
        while (buckets[slot] != 0)
            slot = (slot + 1) & mask;
        buckets[slot] = index + 1;
    }

    private static int Hash(ReadOnlySpan<char> key) => string.GetHashCode(key, StringComparison.Ordinal);
}
