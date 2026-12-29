using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Syntax;

/// <summary>
/// Growable struct array rented from <see cref="ArrayPool{T}.Shared"/>. Mutable struct: only use it through a field or <c>ref</c>.
/// <see cref="Clear"/> keeps the rental for reuse; <see cref="Release"/> returns it to the pool.
/// </summary>
internal struct PooledBuffer<T> where T : struct {
    private T[]? _items;
    private int _count;

    public readonly int Count => _count;
    public readonly ReadOnlySpan<T> Span => _items is null ? [] : _items.AsSpan(0, _count);
    public readonly ref T this[int index] {
        get {
            if ((uint)index >= (uint)_count)
                ThrowIndex();
            return ref _items![index];
        }
    }

    public int Add(in T item) {
        if (_items is null || _count == _items.Length)
            Grow();
        _items![_count] = item;
        return _count++;
    }

    public void RemoveLast() {
        _count--;
        if (RuntimeHelpers.IsReferenceOrContainsReferences<T>())
            _items![_count] = default;
    }

    public void Clear() {
        if (RuntimeHelpers.IsReferenceOrContainsReferences<T>() && _items is not null)
            _items.AsSpan(0, _count).Clear();
        _count = 0;
    }

    public void Release() {
        if (_items is not null)
            ArrayPool<T>.Shared.Return(_items, RuntimeHelpers.IsReferenceOrContainsReferences<T>());
        _items = null;
        _count = 0;
    }

    private void Grow() {
        T[] next = ArrayPool<T>.Shared.Rent(_items is null ? 16 : _items.Length * 2);
        if (_items is not null) {
            _items.AsSpan(0, _count).CopyTo(next);
            ArrayPool<T>.Shared.Return(_items, RuntimeHelpers.IsReferenceOrContainsReferences<T>());
        }

        _items = next;
    }

    [DoesNotReturn]
    private static void ThrowIndex() => throw new ArgumentOutOfRangeException("index");
}
