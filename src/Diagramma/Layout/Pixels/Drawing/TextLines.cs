namespace Diagramma.Layout.Pixels.Drawing;

/// <summary>The lines of a <see cref="PixelText"/>, each with its width: a single one, as most labels have, is kept without a list.</summary>
internal readonly struct TextLines {
    // The one line's text, or the list of any other number of them; null for none.
    private readonly object? _lines;
    private readonly float _width;

    internal TextLines(string line, float width) {
        (_lines, _width) = (line, width);
    }

    internal TextLines(List<(string Text, float Width)> lines) {
        _lines = lines;
    }

    /// <summary>The list, unless there is one line or none.</summary>
    internal List<(string Text, float Width)>? Several => _lines as List<(string Text, float Width)>;

    internal int Count => _lines is string ? 1 : Several?.Count ?? 0;

    internal (string Text, float Width) this[int index] => _lines is string line
        ? index == 0 ? (line, _width) : throw new ArgumentOutOfRangeException(nameof(index))
        : (Several ?? throw new ArgumentOutOfRangeException(nameof(index)))[index];

    public Enumerator GetEnumerator() => new(this);

    internal (string Text, float Width)[] ToArray() {
        var all = new (string Text, float Width)[Count];
        for (int i = 0; i < all.Length; i++)
            all[i] = this[i];
        return all;
    }

    internal struct Enumerator(TextLines lines) {
        private int _index = -1;

        public readonly (string Text, float Width) Current => lines[_index];

        public bool MoveNext() => ++_index < lines.Count;
    }
}
