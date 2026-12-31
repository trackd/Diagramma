using System.Collections;

namespace Diagramma.Layout.Themes;

/// <summary>
/// A read-only copy of a <see cref="DiagramTheme"/> color list. A host cannot cast it back to a mutable collection, so a
/// shared theme such as <see cref="DiagramTheme.Default"/> cannot be changed through it. The copy is made once, when the
/// theme is created; a list that is already a <see cref="ThemeList{T}"/> is kept as is, so <c>with</c> and themes built
/// from another theme's lists keep their identity.
/// </summary>
internal sealed class ThemeList<T> : IReadOnlyList<T> {
    private readonly T[] _items;

    private ThemeList(T[] items) {
        _items = items;
    }

    public int Count => _items.Length;

    public T this[int index] => _items[index];

    internal ReadOnlySpan<T> Span => _items;

    [return: System.Diagnostics.CodeAnalysis.NotNullIfNotNull(nameof(list))]
    internal static IReadOnlyList<T>? From(IReadOnlyList<T>? list) => list switch {
        null => null,
        ThemeList<T> frozen => frozen,
        _ => new ThemeList<T>([.. list]),
    };

    /// <summary>By the colors, so that two themes made alike are equal.</summary>
    public override bool Equals(object? obj) => obj is ThemeList<T> other && (ReferenceEquals(this, other) || Span.SequenceEqual(other.Span));

    public override int GetHashCode() {
        var hash = new HashCode();
        foreach (T item in _items)
            hash.Add(item);
        return hash.ToHashCode();
    }

    public ReadOnlySpan<T>.Enumerator GetEnumerator() => Span.GetEnumerator();

    IEnumerator<T> IEnumerable<T>.GetEnumerator() => ((IEnumerable<T>)_items).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => _items.GetEnumerator();

    /// <summary>The colors, so that a printed theme shows them.</summary>
    public override string ToString() => $"[{string.Join(", ", _items)}]";
}
