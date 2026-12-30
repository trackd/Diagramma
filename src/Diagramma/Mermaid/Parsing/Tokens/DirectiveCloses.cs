namespace Diagramma.Mermaid.Parsing.Tokens;

/// <summary>
/// Finds the <c>}%%</c> that closes a directive. It keeps the last result, as Mermaid's own scan does: openers before that close share
/// it, and when there is none, no later opener has one, so a text full of unclosed <c>%%{</c> is searched once. One per text; the
/// text must not change behind the place asked about.
/// </summary>
internal struct DirectiveCloses {
    private int _from;
    private int _close; // the offset + 1, or -1 for none; 0 before the first search

    /// <summary>The offset of the first <c>}%%</c> at or after <paramref name="at"/>, or -1.</summary>
    internal int Next(ReadOnlySpan<char> source, int at) {
        if (_close == 0 || at < _from || (_close > 0 && at >= _close)) {
            _from = at;
            int close = source[at..].IndexOf("}%%", StringComparison.Ordinal);
            _close = close < 0 ? -1 : at + close + 1;
        }
        return _close < 0 ? -1 : _close - 1;
    }
}
