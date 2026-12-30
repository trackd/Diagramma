namespace Diagramma.Mermaid.Parsing.Tokens;

/// <summary>Bounds in source text: its end, a trimmed part, and where a comment starts.</summary>
internal static class SourceLines {
    /// <summary>
    /// Where Mermaid puts an error at the end of <paramref name="source"/>: the end of its last line that is not blank, or 0 when
    /// every line is.
    /// </summary>
    internal static int EndOfText(ReadOnlySpan<char> source) {
        int last = source.TrimEnd().Length;
        if (last == 0)
            return 0;
        int newline = source[last..].IndexOfAny('\r', '\n');
        return newline < 0 ? source.Length : last + newline;
    }

    /// <summary>
    /// In mindmap and kanban, where a <c>%%</c> comment cuts <paramref name="start"/>..<paramref name="end"/>: Mermaid's lexer takes one only where a token
    /// starts, after a shape's closer; its source cleanup removes a directive and a comment after a U+2028/U+2029 line start. In a bare
    /// id or a shape's text it is text.
    /// </summary>
    internal static int TreeCommentStart(ReadOnlySpan<char> source, int start, int end) {
        int at = source[start..end].IndexOf("%%");
        if (at < 0)
            return end;
        int before = start + at;
        if (before + 2 < end && source[before + 2] == '{')
            return Trim(source, start, before).End;
        while (before > start && char.IsWhiteSpace(source[before - 1]) && source[before - 1] is not ('\u2028' or '\u2029'))
            before--;
        return before == start || source[before - 1] is '\u2028' or '\u2029'
            || (source[before - 1] is ')' or ']' or '}' && source[start..before].IndexOfAny('(', '[', '{') >= 0)
            ? Trim(source, start, before).End : end;
    }

    /// <summary>Trims white space from both ends of <paramref name="start"/>..<paramref name="end"/>.</summary>
    internal static SourceSpan Trim(ReadOnlySpan<char> source, int start, int end) {
        while (start < end && char.IsWhiteSpace(source[start]))
            start++;
        while (end > start && char.IsWhiteSpace(source[end - 1]))
            end--;
        return SourceSpan.FromBounds(start, end);
    }
}
