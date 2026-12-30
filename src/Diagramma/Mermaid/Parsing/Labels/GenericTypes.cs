namespace Diagramma.Mermaid.Parsing.Labels;

/// <summary>
/// v12's <c>parseGenericTypes</c>, which Mermaid 13 runs over class members and er attribute types: in each comma-separated
/// set, the <c>~</c>s paired from both ends inwards become <c>&lt;</c> and <c>&gt;</c> (<c>List~List~int~~</c> is
/// <c>List&lt;List&lt;int&gt;&gt;</c>); an odd middle one stays, and so does the leading one of an odd count (<c>~a~b~</c> is
/// <c>~a&lt;b&gt;</c>); two sets with one <c>~</c> each on both sides of a comma pair as one (<c>a~b,c~d</c> is
/// <c>a&lt;b,c&gt;d</c>).
/// </summary>
internal static class GenericTypes {
    /// <summary>The text with its generics' brackets, as long as the text.</summary>
    internal static string Format(string source) {
        if (!source.Contains('~'))
            return source;
        return string.Create(source.Length, source, static (target, text) => {
            int written = 0;
            Write(text, target, ref written, decode: false);
        });
    }

    /// <summary>
    /// Writes <paramref name="source"/> with its generics to <paramref name="target"/>; with <paramref name="decode"/> the text
    /// between them has its character references and markup read.
    /// </summary>
    internal static void Write(ReadOnlySpan<char> source, Span<char> target, ref int written, bool decode) {
        int start = 0;
        while (start < source.Length) {
            int comma = source[start..].IndexOf(',');
            int end = comma < 0 ? source.Length : start + comma;
            int count = source[start..end].Count('~');
            if (count == 1 && end < source.Length) {
                int nextComma = source[(end + 1)..].IndexOf(',');
                int nextEnd = nextComma < 0 ? source.Length : end + 1 + nextComma;
                if (source[(end + 1)..nextEnd].Count('~') == 1) {
                    end = nextEnd;
                    count = 2;
                }
            }
            bool leading = count % 2 != 0 && source[start] == '~';
            int effective = count - (leading ? 1 : 0);
            int pairs = effective / 2;
            int ordinal = 0, literal = start;
            for (int at = start; at < end; at++) {
                if (source[at] != '~' || (leading && at == start))
                    continue;
                bool open = ordinal < pairs;
                bool close = ordinal >= effective - pairs;
                ordinal++;
                if (!open && !close)
                    continue;
                WriteLiteral(source[literal..at], target, ref written, decode);
                target[written++] = open ? '<' : '>';
                literal = at + 1;
            }
            WriteLiteral(source[literal..end], target, ref written, decode);
            if (end < source.Length)
                target[written++] = ',';
            start = end + 1;
        }
    }

    private static void WriteLiteral(ReadOnlySpan<char> source, Span<char> target, ref int written, bool decode) {
        if (decode && source.IndexOfAny("&#<\\") >= 0) {
            if (source.Contains('<'))
                source = SyntaxReader.WithoutMarkup(source, markdown: false, preserveWhitespace: true).AsSpan();
            source = MermaidText.Decode(source).AsSpan();
        }
        source.CopyTo(target[written..]);
        written += source.Length;
    }
}
