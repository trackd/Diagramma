namespace Diagramma.Mermaid.Parsing.Tokens;

/// <summary>What <see cref="LangiumTokens.Accessibility(ReadOnlySpan{char}, int, out LangiumText)"/> found.</summary>
internal enum LangiumText : byte {
    None,
    Title,
    AccTitle,
    AccDescr,
}

/// <summary>
/// The terminals Mermaid 13's Langium-derived grammars share (<c>common.langium</c>, read by its <c>RuleLexer</c>): line breaks,
/// blanks, <c>%%</c> comments and directives, fenced YAML, <c>title</c>, <c>accTitle</c>, <c>accDescr</c>, strings, numbers and
/// names. Radar, pie and the other token parsers compose their own keywords from these. Every scan is a span walk with no
/// allocation; positions are offsets into <see cref="MermaidDocument.SourceText"/>.
/// </summary>
internal static class LangiumTokens {
    private static readonly SearchValues<char> s_digits = SearchValues.Create("0123456789");

    /// <summary>The first line break at or after <paramref name="at"/> (<c>[^\n\r]</c> stops at LF and CR only), or the end.</summary>
    internal static int LineEnd(ReadOnlySpan<char> source, int at) {
        int end = source[at..].IndexOfAny('\n', '\r');
        return end < 0 ? source.Length : at + end;
    }

    /// <summary>The length of the line break at <paramref name="at"/>: <c>\r?\n</c> or a lone CR, else 0.</summary>
    internal static int Newline(ReadOnlySpan<char> source, int at) =>
        at >= source.Length ? 0
        : source[at] == '\n' ? 1
        : source[at] == '\r' ? at + 1 < source.Length && source[at + 1] == '\n' ? 2 : 1
        : 0;

    /// <summary>The end of the run of <c>[\t ]</c> from <paramref name="at"/>.</summary>
    internal static int Blanks(ReadOnlySpan<char> source, int at) {
        int end = source[at..].IndexOfAnyExcept(' ', '\t');
        return end < 0 ? source.Length : at + end;
    }

    /// <summary>The end of the run of JavaScript <c>\s</c> from <paramref name="at"/>.</summary>
    internal static int Spaces(ReadOnlySpan<char> source, int at) {
        while (at < source.Length && JavaScriptWhitespace.IsSpace(source[at]))
            at++;
        return at;
    }

    /// <summary><c>[^\n\r]*?(?=%%)|[^\n\r]*</c>: the first <c>%%</c> on the line, else its end.</summary>
    internal static int LineTail(ReadOnlySpan<char> source, int at) {
        int end = LineEnd(source, at);
        int comment = source[at..end].IndexOf("%%");
        return comment < 0 ? end : at + comment;
    }

    /// <summary>
    /// Skips what the lexer hides from <paramref name="at"/>: blanks, <c>%%</c> comments, directives (recorded, as Mermaid's
    /// preprocessing reads them) and fenced YAML. Stops at a line break or a token.
    /// </summary>
    internal static int Trivia(MermaidDocument document, int at) {
        ReadOnlySpan<char> source = document.SourceText;
        while (at < source.Length) {
            char c = source[at];
            if (c is ' ' or '\t') {
                at++;
                continue;
            }

            // Mermaid drops a `%%` comment line before lexing, a line or paragraph separator before it included.
            if (c is '\u2028' or '\u2029') {
                int end = document.SeparatorsEnd(at);
                if (source[end..] is not ['%', '%', not '{', ..])
                    return at;
                at = end;
                continue;
            }

            if (c == '%' && at + 1 < source.Length && source[at + 1] == '%') {
                int end = at + 2 < source.Length && source[at + 2] == '{' ? Preamble.InlineDirective(document, at) : -1;
                at = end > at ? end : LineEnd(source, at);
                continue;
            }

            if (c == '-' && Yaml(source, at) is var yaml and > 0) {
                at = yaml;
                continue;
            }

            return at;
        }
        return at;
    }

    /// <summary>
    /// A comment line Mermaid's preprocessing removes before lexing (<c>^\s*%%(?!{)[^\n]+\n?</c>, from the line start at
    /// <paramref name="at"/>, blank lines before it included): the end of what it removes, or -1.
    /// </summary>
    internal static int CommentLine(ReadOnlySpan<char> source, int at) {
        int mark = -1;
        return CommentLine(source, at, ref mark);
    }

    /// <summary>
    /// <see cref="CommentLine(ReadOnlySpan{char}, int)"/> for a scan that asks at one line start after the other: <paramref name="mark"/>
    /// (-1 at first) keeps where the white space read last ends, so a run of blank lines is read once and not again from each line.
    /// </summary>
    internal static int CommentLine(ReadOnlySpan<char> source, int at, ref int mark) {
        if (at > mark)
            mark = Spaces(source, at);
        if (!source[mark..].StartsWith("%%") || mark + 2 >= source.Length || source[mark + 2] is '{' or '\n' or '\r')
            return -1;
        int end = LineEnd(source, mark);
        return end + Newline(source, end);
    }

    /// <summary>
    /// YAML: <c>---[\t ]*\r?\n(?:[\S\s]*?\r?\n)?---(?:\r?\n|(?!\S))</c>. The first closing line after a line break in the body
    /// wins; only without one does a <c>---</c> at the body's start close it. The end, or -1.
    /// </summary>
    internal static int Yaml(ReadOnlySpan<char> source, int at) {
        if (!source[at..].StartsWith("---"))
            return -1;
        int blanks = Blanks(source, at + 3);
        int newline = Newline(source, blanks);
        if (newline == 0)
            return -1;
        int body = blanks + newline;
        for (int k = body + 1; k < source.Length; k++) {
            if (source[k - 1] is not ('\n' or '\r') || !source[k..].StartsWith("---"))
                continue;
            if (Closer(source, k + 3) is var end and >= 0)
                return end;
        }
        return source[body..].StartsWith("---") && Closer(source, body + 3) is var start and >= 0 ? start : -1;
    }

    /// <summary><c>(?:\r?\n|(?!\S))</c> at <paramref name="at"/>: its end, or -1.</summary>
    private static int Closer(ReadOnlySpan<char> source, int at) {
        int newline = Newline(source, at);
        if (newline > 0)
            return at + newline;
        return at >= source.Length || JavaScriptWhitespace.IsSpace(source[at]) ? at : -1;
    }

    /// <summary>
    /// ACC_DESCR (<c>accDescr[\t ]*:</c> and a line tail, or <c>accDescr\s*{[^}]*}</c>), ACC_TITLE (<c>accTitle[\t ]*:</c> and a
    /// line tail) or TITLE (<c>title</c>, then a blank and a line tail, or nothing) at <paramref name="at"/>; the end, or -1.
    /// </summary>
    internal static int Accessibility(ReadOnlySpan<char> source, int at, out LangiumText kind) {
        int unclosed = 0;
        return Accessibility(source, at, out kind, ref unclosed);
    }

    /// <summary>
    /// <see cref="Accessibility(ReadOnlySpan{char}, int, out LangiumText)"/> for a lexer: <paramref name="unclosed"/> (0 at first)
    /// keeps the first <c>{</c> found with no <c>}</c> behind it, as no later one has one either.
    /// </summary>
    internal static int Accessibility(ReadOnlySpan<char> source, int at, out LangiumText kind, ref int unclosed) {
        ReadOnlySpan<char> rest = source[at..];
        if (rest.StartsWith("accDescr")) {
            int colon = Blanks(source, at + 8);
            if (colon < source.Length && source[colon] == ':') {
                kind = LangiumText.AccDescr;
                return LineTail(source, colon + 1);
            }

            int brace = Spaces(source, at + 8);
            if (brace < source.Length && source[brace] == '{' && (unclosed == 0 || brace < unclosed)) {
                int close = source[(brace + 1)..].IndexOf('}');
                if (close >= 0) {
                    kind = LangiumText.AccDescr;
                    return brace + close + 2;
                }
                unclosed = brace;
            }
        }

        if (rest.StartsWith("accTitle")) {
            int colon = Blanks(source, at + 8);
            if (colon < source.Length && source[colon] == ':') {
                kind = LangiumText.AccTitle;
                return LineTail(source, colon + 1);
            }
        }

        if (rest.StartsWith("title")) {
            kind = LangiumText.Title;
            int after = at + 5;
            return after < source.Length && source[after] is ' ' or '\t' ? LineTail(source, after + 1) : after;
        }

        kind = LangiumText.None;
        return -1;
    }

    /// <summary>Records an <c>accTitle</c> or <c>accDescr</c> token <see cref="Accessibility(ReadOnlySpan{char}, int, out LangiumText)"/> read.</summary>
    internal static void AddAccessible(MermaidDocument document, LangiumText kind, int start, int end) {
        ReadOnlySpan<char> source = document.SourceText;
        int colon = source[start..end].IndexOf(':');
        int brace = source[start..end].IndexOf('{');
        bool multiline = kind == LangiumText.AccDescr && (colon < 0 || (brace >= 0 && brace < colon));
        SourceSpan value = multiline
            ? SourceLines.Trim(source, start + brace + 1, end - 1)
            : SourceLines.Trim(source, start + colon + 1, end);
        Preamble.AddAccessible(document, kind == LangiumText.AccTitle, start, end, value, multiline);
    }

    /// <summary><c>word(?:(?=%%)|(?!\S))</c>: whether <paramref name="word"/> stands at <paramref name="at"/> before a blank, <c>%%</c> or the end.</summary>
    internal static bool Keyword(ReadOnlySpan<char> source, int at, ReadOnlySpan<char> word) {
        if (!source[at..].StartsWith(word))
            return false;
        int after = at + word.Length;
        return after >= source.Length || JavaScriptWhitespace.IsSpace(source[after]) || source[after..].StartsWith("%%");
    }

    /// <summary>Warns once at the opening quote of the string <paramref name="start"/>..<paramref name="end"/> when it runs over a line break.</summary>
    internal static void WarnMultiline(MermaidDocument document, int start, int end) {
        if (document.SourceText[start..end].IndexOfAny('\n', '\r') >= 0)
            document.WarnOnce(new SourceSpan(start, 1), DiagnosticCode.MultilineString);
    }

    /// <summary>
    /// STRING: <c>"([^"\\]|\\.)*"</c> or the same with <c>'</c>, from the quote at <paramref name="at"/>; a <c>\</c> before a
    /// JavaScript line terminator (LF, CR, U+2028 or U+2029, which <c>.</c> does not match) fails it. Mermaid lexes a view where the
    /// quotes of a tag's <c>name="value"</c> attributes (in <c>&lt;word … &gt;</c>) are <c>'</c>, so they do not close a double-quoted
    /// string and do close a single-quoted one. Without <paramref name="escapes"/> it is <c>"[^"]*"</c> (treemap's STRING2). The end, or -1.
    /// </summary>
    internal static int StringEnd(ReadOnlySpan<char> source, int at, bool escapes = true) {
        TagEnd known = default;
        return StringEnd(source, at, ref known, escapes);
    }

    /// <summary>The next <c>&gt;</c> of a source from any place between the last search and what it found, or none.</summary>
    internal struct TagEnd {
        /// <summary>The characters searched on this thread, by this and by a railroad rule's end: a test counts them.</summary>
        [ThreadStatic] internal static long t_searched;

        private int _from, _at;
        private bool _searched;

        internal int After(ReadOnlySpan<char> source, int at) {
            if (!_searched || at < _from || (_at >= 0 && at > _at)) {
                int next = source[at..].IndexOf('>');
                t_searched += next < 0 ? source.Length - at : next;
                (_searched, _from, _at) = (true, at, next < 0 ? -1 : at + next);
            }
            return _at;
        }
    }

    /// <summary>The same for a lexer that may ask at each of many quotes on one line: <paramref name="tag"/> keeps the last search.</summary>
    internal static int StringEnd(ReadOnlySpan<char> source, int at, ref TagEnd tag, bool escapes = true) {
        char quote = source[at];
        int tagEnd = -1; // the `>` of the tag being read; attribute quotes before it are marked
        int closing = -1; // the marked quote that closes the current attribute value
        bool tags = true; // Mermaid marks nothing after a `<` with no `>` behind it
        for (int i = at + 1; i < source.Length; i++) {
            char c = source[i];
            bool marked = false;
            if (i == closing) {
                marked = true;
                closing = -1;
            }
            else if (i < tagEnd && c == '"' && source[i - 1] == '=') {
                int close = source[(i + 1)..tagEnd].IndexOf('"');
                if (close >= 0) {
                    marked = true;
                    closing = i + 1 + close;
                }
                else {
                    tagEnd = i; // an attribute that does not close ends the tag's marks
                }
            }
            else if (tags && i >= tagEnd && c == '<' && i + 1 < source.Length && IsWord(source[i + 1])) {
                int gt = tag.After(source, i);
                if (gt < 0)
                    tags = false;
                else
                    tagEnd = gt;
            }

            if ((marked ? '\'' : c) == quote)
                return i + 1;
            if (escapes && !marked && c == '\\') {
                if (i + 1 >= source.Length || source[i + 1] is '\n' or '\r' or '\u2028' or '\u2029')
                    return -1;
                i++;
            }
        }
        return -1;
    }

    /// <summary>ID: <c>\w([-\w]*\w)?</c>, ASCII, from a word character at <paramref name="at"/>.</summary>
    internal static int IdEnd(ReadOnlySpan<char> source, int at) {
        int end = at + 1;
        for (int i = end; i < source.Length; i++) {
            char c = source[i];
            if (char.IsAsciiLetterOrDigit(c) || c == '_')
                end = i + 1;
            else if (c != '-')
                break;
        }
        return end;
    }

    /// <summary>Whether <paramref name="c"/> is a JavaScript <c>\w</c>.</summary>
    internal static bool IsWord(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';

    /// <summary>
    /// NUMBER: <c>[0-9]+\.[0-9]+(?!\.)</c> or <c>0|[1-9][0-9]*(?!\.)</c> (radar), or with <paramref name="negative"/> pie's
    /// <c>-?</c> forms, whose <c>0</c> also refuses a <c>.</c> after it; with the regex's backtracking: <c>1.23.</c> is <c>1.2</c>,
    /// <c>12.</c> is <c>1</c>. The end, or -1.
    /// </summary>
    internal static int NumberEnd(ReadOnlySpan<char> source, int at, bool negative) {
        int s = negative && at < source.Length && source[at] == '-' ? at + 1 : at;
        if (s >= source.Length || !char.IsAsciiDigit(source[s]))
            return -1;
        int d = Digits(source, s);
        if (At(source, d, '.') && d + 1 < source.Length && char.IsAsciiDigit(source[d + 1])) {
            int f = Digits(source, d + 1);
            if (!At(source, f, '.'))
                return f;
            if (f - (d + 1) >= 2)
                return f - 1;
        }

        if (source[s] == '0')
            return negative && At(source, s + 1, '.') ? -1 : s + 1;
        if (!At(source, d, '.'))
            return d;
        return d - s >= 2 ? d - 1 : -1;

        static bool At(ReadOnlySpan<char> source, int at, char c) {
            return at < source.Length && source[at] == c;
        }

        static int Digits(ReadOnlySpan<char> source, int at) {
            int end = source[at..].IndexOfAnyExcept(s_digits);
            return end < 0 ? source.Length : at + end;
        }
    }
}
