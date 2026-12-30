using System.Buffers;
using System.Collections;
using System.Runtime.CompilerServices;

namespace Diagramma.Rendering.Painting;

/// <summary>
/// A growing array of what a <see cref="PixelSceneBuilder"/> records, which a scene it builds can take as it is
/// (<see cref="Lend()"/>) instead of copying it. After a loan the array is the scene's: the next write starts a new one, and
/// clearing lets go of it without wiping it. A large one grows in arrays of the shared pool, so that a crowded drawing does not
/// leave every size it outgrew behind; what is lent then is a copy of the right size where it has much room left. For a scene that is
/// <paramref name="once"/> drawn and then given up, smaller arrays come from the pool too, and the scene gives them back. One whose owner
/// gives nothing back never <paramref name="rents"/>.
/// </summary>
internal sealed class RecordBuffer<T>(bool once = false, bool rents = true) : IReadOnlyList<T> {
    private T[] _items = [];
    private int _count;
    private bool _lent, _pooled;

    /// <summary>The size in bytes from which an array comes from the pool.</summary>
    private const int Large = 1 << 20, LargeOnce = 1 << 12;

    public int Count => _count;
    internal int Capacity => _items.Length;
    internal ReadOnlySpan<T> Span => new(_items, 0, _count);
    /// <summary>What was recorded at <paramref name="index"/>, where it is: reading one member copies no more than that.</summary>
    internal ref readonly T this[int index] {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get {
            if ((uint)index >= (uint)_count)
                ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)_count, nameof(index));
            return ref _items[index];
        }
    }
    T IReadOnlyList<T>.this[int index] => this[index];

    public ReadOnlySpan<T>.Enumerator GetEnumerator() => Span.GetEnumerator();

    // For LINQ over what was recorded (tests): a snapshot, as the array may grow under the enumerator.
    IEnumerator<T> IEnumerable<T>.GetEnumerator() => ((IEnumerable<T>)Span.ToArray()).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<T>)this).GetEnumerator();

    internal void Add(in T item) {
        if (_lent || _count == _items.Length)
            Grow(_count + 1);
        _items[_count++] = item;
    }

    internal void AddRange(scoped ReadOnlySpan<T> items) {
        if (_lent || _items.Length - _count < items.Length)
            Grow(checked(_count + items.Length), items);
        else
            items.CopyTo(_items.AsSpan(_count));
        _count += items.Length;
    }

    /// <summary>Adds <paramref name="count"/> items and returns them, to be written in place.</summary>
    internal Span<T> Append(int count) {
        if (_lent || _items.Length - _count < count)
            Grow(checked(_count + count));
        _count += count;
        return _items.AsSpan(_count - count, count);
    }

    /// <summary>The last <paramref name="count"/> items, to be written in place.</summary>
    internal Span<T> Tail(int count) => _items.AsSpan(_count - count, count);

    internal void Insert(int index, in T item) {
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)index, (uint)_count, nameof(index));
        if (_lent || _count == _items.Length)
            Grow(_count + 1);
        Array.Copy(_items, index, _items, index + 1, _count - index);
        _items[index] = item;
        _count++;
    }

    /// <summary>Room for <paramref name="additional"/> more without growing.</summary>
    internal void Reserve(int additional) {
        int needed = checked(_count + additional);
        if (_lent || _items.Length < needed)
            Grow(needed, exact: true);
    }

    internal void Clear() {
        if (_lent)
            (_items, _lent) = ([], false);
        else if (RuntimeHelpers.IsReferenceOrContainsReferences<T>())
            Array.Clear(_items, 0, _count);
        _count = 0;
    }

    /// <summary>The array itself, for a scene to keep: this buffer writes to a new one from now on.</summary>
    internal T[] Lend() {
        // A copy costs more than the room a nearly full array has left.
        if (_pooled && _count < _items.Length / 4 * 3)
            return Exact();
        (_lent, _pooled) = (true, false);
        return _items;
    }

    /// <summary>The array itself, of which only what was recorded counts. When it is <paramref name="pooled"/>, the scene returns it (<see cref="GiveBack"/>).</summary>
    internal T[] Lend(out bool pooled) {
        pooled = once && _pooled;
        if (!pooled)
            return Lend();
        (_lent, _pooled) = (true, false);
        return _items;
    }

    /// <summary>Returns an array that was lent with <c>pooled</c>.</summary>
    internal static void GiveBack(ref T[] items, int count) {
        T[] old = items;
        items = [];
        Return(old, count);
    }

    /// <summary><see cref="Lend(out bool)"/>, but a copy of just its size when the array is not <paramref name="pooled"/>.</summary>
    internal T[] LendExact(out bool pooled) {
        pooled = once && _pooled;
        return pooled ? Lend(out pooled) : Exact();
    }

    /// <summary>Forgets what was recorded, once nothing will read it: the pool gets its array back.</summary>
    internal void Release() {
        if (_pooled)
            Return(_items, _count);
        (_items, _count, _lent, _pooled) = ([], 0, false, false);
    }

    /// <summary>What was recorded in an array of just its size, for a scene to keep.</summary>
    internal T[] Exact() {
        T[] exact = Span.ToArray();
        if (_pooled) {
            Return(_items, _count);
            (_items, _lent, _pooled) = (exact, true, false);
        }
        return exact;
    }

    /// <summary>What was recorded, once no more of it is expected: the pool gets its array back.</summary>
    internal ReadOnlySpan<T> Settle() => _pooled ? Exact() : Span;

    /// <summary>All that was recorded, to be changed in place; never an array that was lent.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Span<T> Change() {
        if (_lent)
            Grow(_count, exact: true);
        return _items.AsSpan(0, _count);
    }

    /// <summary>Moves to an array with room for <paramref name="needed"/> and writes <paramref name="added"/>, which may be a part of the old one, after what there is.</summary>
    private void Grow(int needed, scoped ReadOnlySpan<T> added = default, bool exact = false) {
        int capacity = exact ? needed : Math.Max(needed, _items.Length == 0 ? 4 : (int)Math.Min(Array.MaxLength, 2L * _items.Length));
        if (_lent)
            capacity = Math.Max(capacity, _items.Length);
        bool pooled = rents && (long)capacity * Unsafe.SizeOf<T>() >= (once ? LargeOnce : Large);
        T[] old = _items, grown = pooled ? ArrayPool<T>.Shared.Rent(capacity) : new T[capacity];
        Array.Copy(old, grown, _count);
        added.CopyTo(grown.AsSpan(_count));
        bool back = _pooled;
        (_items, _lent, _pooled) = (grown, false, pooled);
        if (back)
            Return(old, _count);
    }

    /// <summary>Returns an array without the references in it; what was never written needs no wiping, and may be most of it.</summary>
    private static void Return(T[] items, int count) {
        if (RuntimeHelpers.IsReferenceOrContainsReferences<T>())
            Array.Clear(items, 0, count);
        ArrayPool<T>.Shared.Return(items);
    }
}
