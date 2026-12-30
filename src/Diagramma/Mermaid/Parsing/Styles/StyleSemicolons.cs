using System.Buffers;

namespace Diagramma.Mermaid.Parsing.Styles;

/// <summary>
/// The one rewrite of v12's <c>encodeEntities</c> that Mermaid 13 keeps for every diagram type but agentflow
/// (<c>core/parser-kit/source-view.ts</c>; event modeling applies it with the rest of that view itself): on a line that
/// matches <c>style.*:\S*#.*;</c>, and then <c>classDef.*:\S*#.*;</c>, the line's last <c>;</c> is dropped before the lexer
/// sees it, so <c>fill:#f00;</c> is never read as a <c>#f00;</c> code.
/// Whole-line <c>%%</c> comments and directives are removed before, so they drop nothing. In a flowchart, swimlane or agentflow a
/// <c>;</c> between two statements stays (<see cref="Separates"/>): Mermaid drops that one too and then refuses the line.
/// </summary>
internal static class StyleSemicolons {
    private static readonly SearchValues<char> s_lineEnds = SearchValues.Create("\r\n\u2028\u2029");

    /// <summary>
    /// The source as Mermaid's lexer reads it, with each dropped <c>;</c> written as a space so every offset stays that of the
    /// source; <see langword="null"/>, without allocating, when nothing is dropped.
    /// </summary>
    internal static char[]? View(ReadOnlySpan<char> source) {
        if (source.IndexOf('#') < 0 || source.IndexOf(';') < 0
            || (!source.Contains("style", StringComparison.Ordinal) && !source.Contains("classDef", StringComparison.Ordinal) && !SplitWord(source))
            || Agentflow(source) || Header(source, "eventmodeling"))
            return null;
        // Mermaid removes directives first, wherever they stand; here their text is blanked out of a scan copy.
        ReadOnlySpan<char> text = source.Contains("%%{", StringComparison.Ordinal) ? WithoutDirectives(source) : source;
        bool statements = Header(source, "flowchart") || Header(source, "graph") || Header(source, "swimlane");
        char[]? view = null;
        int start = 0;
        while (true) {
            int length = text[start..].IndexOfAny(s_lineEnds);
            int end = length < 0 ? text.Length : start + length;
            ReadOnlySpan<char> line = text[start..end];
            if (!line.TrimStart().StartsWith("%%", StringComparison.Ordinal)) {
                Drop(source, line, start, "style", statements, ref view);
                Drop(source, line, start, "classDef", statements, ref view);
            }
            if (end >= text.Length)
                return view;
            start = end + 1;
        }
    }

    /// <summary>Whether a directive stands right after a letter, so that it may split a <c>style</c> or <c>classDef</c>.</summary>
    private static bool SplitWord(ReadOnlySpan<char> source) {
        for (int at = 0; source[at..].IndexOf("%%{", StringComparison.Ordinal) is var open and >= 0; at += open + 3) {
            if (at + open > 0 && char.IsAsciiLetter(source[at + open - 1]))
                return true;
        }
        return false;
    }

    /// <summary>The end of the first <paramref name="word"/> in <paramref name="line"/>, read over a directive inside it (written as NUL), or -1.</summary>
    private static int WordEnd(ReadOnlySpan<char> line, string word) {
        if (line.IndexOf('\0') < 0)
            return line.IndexOf(word, StringComparison.Ordinal) is var at and >= 0 ? at + word.Length : -1;
        for (int start = 0; start < line.Length; start++) {
            int read = 0, i = start;
            for (; i < line.Length && read < word.Length && (line[i] == word[read] || (read > 0 && line[i] == '\0')); i++)
                read += line[i] == '\0' ? 0 : 1;
            if (read == word.Length)
                return i;
        }
        return -1;
    }

    /// <summary>A copy of <paramref name="source"/> with each <c>%%{…}%%</c> directive, line breaks included, written as NUL, which no rule here reads.</summary>
    private static char[] WithoutDirectives(ReadOnlySpan<char> source) {
        char[] copy = source.ToArray();
        int at = 0;
        while (at < copy.Length) {
            int open = copy.AsSpan(at).IndexOf("%%{", StringComparison.Ordinal);
            if (open < 0)
                break;
            open += at;
            int close = copy.AsSpan(open + 3).IndexOf("}%%", StringComparison.Ordinal);
            if (close < 0)
                break;
            int end = open + 3 + close + 3;
            copy.AsSpan(open, end - open).Clear();
            at = end;
        }
        return copy;
    }

    /// <summary>Drops the line's last <c>;</c> still there when <see cref="Hash"/> finds a <c>#</c> before it.</summary>
    private static void Drop(ReadOnlySpan<char> source, ReadOnlySpan<char> line, int offset, string word, bool statements, ref char[]? view) {
        if (Hash(line, word) is not (var hash and >= 0))
            return;
        for (int i = line.Length - 1; i > hash; i--) {
            if (line[i] != ';' || (view is not null && view[offset + i] != ';'))
                continue;
            if (statements && Separates(line, i))
                return;
            view ??= source.ToArray();
            view[offset + i] = ' ';
            return;
        }
    }

    /// <summary>Whether a statement read this far is at the values of a <c>style</c>, <c>classDef</c> or <c>linkStyle</c>.</summary>
    internal static bool InStyle(ReadOnlySpan<char> statement) {
        statement = statement.TrimStart();
        int word = statement.IndexOfAny(' ', '\t');
        return word > 0 && statement[..word] is "style" or "classDef" or "linkStyle" && statement[word..].Contains(':');
    }

    /// <summary>Whether the <c>;</c> at <paramref name="at"/> has another statement behind it: more text follows, and no quote or bracket is open.</summary>
    internal static bool Separates(ReadOnlySpan<char> line, int at) {
        if (line[(at + 1)..].IsWhiteSpace())
            return false;
        bool quoted = false;
        int depth = 0;
        foreach (char character in line[..at]) {
            if (character == '"')
                quoted = !quoted;
            else if (!quoted)
                depth += character switch { '[' or '(' or '{' => 1, ']' or ')' or '}' => -1, _ => 0 };
        }
        return !quoted && depth <= 0;
    }

    /// <summary>
    /// The first <c>#</c> of <paramref name="line"/> behind <paramref name="word"/>, a <c>:</c> and a run of non-blanks, in that order,
    /// or -1. Behind it, the line's last <c>;</c> is dropped.
    /// </summary>
    internal static int Hash(ReadOnlySpan<char> line, string word) {
        int at = WordEnd(line, word);
        if (at < 0)
            return -1;
        bool afterColon = false;
        for (int i = at; i < line.Length; i++) {
            switch (line[i]) {
                case ':':
                    afterColon = true;
                    break;
                case '#' when afterColon:
                    return i;
                case var blank when char.IsWhiteSpace(blank) || blank == '\uFEFF':
                    afterColon = false;
                    break;
            }
        }
        return -1;
    }

    /// <summary>Whether <c>agentflow</c> starts the header, also with directives inside the word (see <see cref="HeaderSplice"/>).</summary>
    private static bool Agentflow(ReadOnlySpan<char> source) {
        const string word = "agentflow";
        if (!source.Contains("%%{", StringComparison.Ordinal))
            return Header(source, word);
        int at = Preamble.HeaderStart(source), read = 0;
        var closes = new DirectiveCloses();
        while (at < source.Length && read < word.Length) {
            if (source[at] == word[read])
                (at, read) = (at + 1, read + 1);
            else if (read > 0 && Preamble.InlineDirectiveEnd(source, at, ref closes) is var end and >= 0)
                at = end;
            else if (read == 0 && source[at] is ' ' or '\t')
                at++;
            else
                return false;
        }
        return read == word.Length;
    }

    /// <summary>
    /// Whether <paramref name="keyword"/> starts the header: agentflow reads its source as written, and event
    /// modeling makes Mermaid's whole source view itself (<c>EventModelingPreprocessor</c>), so neither takes this one.
    /// </summary>
    private static bool Header(ReadOnlySpan<char> source, string keyword) {
        // The scan for the header is only needed when the word is there.
        return source.Contains(keyword, StringComparison.Ordinal) && source[Preamble.HeaderStart(source)..].StartsWith(keyword, StringComparison.Ordinal);
    }
}
