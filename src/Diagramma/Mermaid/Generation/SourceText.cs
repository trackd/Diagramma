namespace Diagramma.Mermaid.Generation;

/// <summary>Growing text of a <see cref="MermaidSource"/>.</summary>
/// <remarks>
/// Its array never goes to the shared pool. A builder that is used by two threads at once, which is an error, can so spoil its own
/// diagram but never the memory of anyone else.
/// </remarks>
internal sealed class SourceText {
    private char[] _text = new char[256];

    internal int Length { get; private set; }
    internal int Capacity => _text.Length;
    internal ReadOnlySpan<char> Written => _text.AsSpan(0, Length);

    internal void Clear() => Length = 0;

    internal void Write(char value) {
        char[] text = _text;
        int length = Length;
        if ((uint)length >= (uint)text.Length)
            text = Grow(1);
        text[length] = value;
        Length = length + 1;
    }

    internal void Write(ReadOnlySpan<char> value) {
        char[] text = _text;
        if (value.Length > text.Length - Length)
            text = Grow(value.Length);
        value.CopyTo(text.AsSpan(Length));
        Length += value.Length;
    }

    internal void Write(string value) => Write(value.AsSpan());

    internal void Write(int value) {
        Span<char> digits = stackalloc char[11];
        _ = value.TryFormat(digits, out int written, provider: CultureInfo.InvariantCulture);
        Write(digits[..written]);
    }

    private char[] Grow(int additional) {
        int size = (int)Math.Min(Array.MaxLength, Math.Max(checked(Length + additional), _text.Length * 2L));
        Array.Resize(ref _text, size);
        return _text;
    }
}
