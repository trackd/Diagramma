namespace Diagramma.Mermaid.Syntax;

/// <summary>A place in a Mermaid source: where it starts and how long it is, counted in characters as <see cref="string.Length"/> does.</summary>
/// <param name="Start">The offset of the first character, from 0.</param>
/// <param name="Length">The number of characters.</param>
public readonly record struct SourceSpan(int Start, int Length) {
    /// <summary>The empty span at offset 0.</summary>
    public static SourceSpan Empty => default;
    /// <summary>The offset just past the span.</summary>
    public int End => Start + Length;
    /// <summary>True when it is empty.</summary>
    public bool IsEmpty => Length == 0;

    /// <summary>The span from <paramref name="start"/> up to, not including, <paramref name="end"/>.</summary>
    public static SourceSpan FromBounds(int start, int end) => new(start, end - start);

    /// <summary>The text this span covers in <paramref name="source"/>.</summary>
    public ReadOnlySpan<char> Of(ReadOnlySpan<char> source) => source.Slice(Start, Length);

    /// <summary>A one-line description for logs.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"[{Start}..{End})");
}
