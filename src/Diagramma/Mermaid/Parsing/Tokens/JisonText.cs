namespace Diagramma.Mermaid.Parsing.Tokens;

/// <summary>
/// The text a v12 jison lexer saw, as Mermaid 13 rebuilds it for the types that run jison's rules as they are
/// (<c>shared/parser/v12-text.ts</c>): the body with whole-line comments and directives cut, leading blanks trimmed, CR and
/// CRLF read as LF, tag attribute quotes as <c>'</c>, <c>#name;</c> and <c>#123;</c> as v12's placeholders
/// (<c>ﬂ°name¶ß</c>, <c>ﬂ°°123¶ß</c>), and a <c>\n</c> appended. Each character keeps the source range it stands for. The
/// arrays are pooled: call <see cref="Release"/>.
/// </summary>
internal struct JisonText {
    private const string Open = "\uFB02\u00B0", OpenDigits = "\uFB02\u00B0\u00B0", Close = "\u00B6\u00DF";

    /// <summary>The characters; <see cref="Length"/> of them are in use, the appended <c>\n</c> included.</summary>
    internal char[] Text;
    /// <summary>The source offsets where each character starts and ends. One array, not two of one size: the pool keeps a single array of a size for each thread, so the second would be allocated whenever other threads hold the shared ones.</summary>
    private (int From, int To)[] _ranges;
    /// <summary>The number of characters, the appended <c>\n</c> included.</summary>
    internal int Length;

    /// <summary>
    /// Builds the text for <paramref name="document"/>'s body. With <paramref name="v12Directives"/>, directives are cut as v12's
    /// own regex cut them (<c>%{2}{\s*(?:(\w+)\s*:|(\w+))\s*(?:(\w+)|((?:(?!}%{2}).|\r?\n)*))?\s*(?:}%{2})?</c>), else as core's
    /// preprocessing finds them; each is recorded as a directive row either way.
    /// </summary>
    internal static JisonText Build(MermaidDocument document, bool v12Directives) {
        JisonText text = Rent(document.SourceText.Length - document.BodyStart);
        text.Fill(document, document.SourceText, document.BodyStart, v12Directives, false);
        return text;
    }

    /// <summary>
    /// Builds the text with the directives cut and then the comment lines, in Mermaid's order, so that a line may be a comment once a
    /// directive is gone (<c>%%%{a}%%% c</c>). What was cut is blank in the document's own view; the rest stays in its place, so spans
    /// are those of the source. The directives are not recorded. A token that runs over a cut is moved together with <see cref="Join"/>.
    /// </summary>
    internal static JisonText BuildCut(MermaidDocument document) {
        ReadOnlySpan<char> source = document.SourceText;
        int start = document.BodyStart;
        if (!source[start..].Contains("%%", StringComparison.Ordinal)) {
            JisonText plain = Rent(source.Length - start);
            plain.Fill(document, source, start, false, true);
            return plain;
        }
        char[] kept = ArrayPool<char>.Shared.Rent(source.Length - start);
        int[] places = ArrayPool<int>.Shared.Rent(source.Length - start);
        int count = Keep(source, start, kept, places);
        Span<char> view = document.OwnView();
        int next = start;
        for (int k = 0; k < count; k++) {
            int place = places[k];
            if (place > next)
                view[next..place].Fill(' ');
            view[place] = kept[k];
            next = place + 1;
        }
        view[next..].Fill(' ');

        JisonText text = Rent(source.Length - start); // by the full length, so that it is never of the size of `kept`
        text.Fill(document, kept.AsSpan(0, count), 0, false, true);
        for (int k = 0; k < text.Length - 1; k++) {
            (int from, int to) = text._ranges[k];
            int end = to == 0 ? start : places[to - 1] + 1;
            text._ranges[k] = (from < to ? places[from] : end, end);
        }
        text._ranges[text.Length - 1] = (view.Length, view.Length);
        ArrayPool<char>.Shared.Return(kept);
        ArrayPool<int>.Shared.Return(places);
        return text;
    }

    /// <summary>Copies what Mermaid's preprocessing leaves of <paramref name="source"/> from <paramref name="start"/> on, and where each character stands; returns their number.</summary>
    private static int Keep(ReadOnlySpan<char> source, int start, Span<char> kept, Span<int> places) {
        int count = 0;
        var closes = new DirectiveCloses();
        for (int i = start; i < source.Length;) {
            int open = source[i..].IndexOf("%%{", StringComparison.Ordinal);
            int end = open < 0 ? source.Length : i + open, next = end;
            if (open >= 0 && Preamble.InlineDirectiveEnd(source, end, ref closes) is var close) {
                next = close;
                if (close < 0)
                    next = end += 3;
            }
            source[i..end].CopyTo(kept[count..]);
            for (; i < end; i++)
                places[count++] = i;
            i = next;
        }

        int length = 0, mark = -1;
        bool lineStart = true;
        for (int i = 0; i < count;) {
            if (lineStart && LangiumTokens.CommentLine(kept[..count], i, ref mark) is var comment and >= 0) {
                // Behind U+2028 or U+2029 a blank stays, for a lexer that reads those as text: the names around the comment stay two.
                if (length > 0 && kept[length - 1] is '\u2028' or '\u2029')
                    (kept[length], places[length++]) = (' ', places[comment - 1]);
                i = comment;
                continue;
            }
            char c = kept[i];
            lineStart = c is '\n' or '\u2028' or '\u2029' || (c == '\r' && !(i + 1 < count && kept[i + 1] == '\n'));
            (kept[length], places[length++]) = (c, places[i++]);
        }
        return length;
    }

    /// <summary>
    /// Moves the source of characters <paramref name="start"/>..<paramref name="end"/> together in <paramref name="view"/> where
    /// something was cut between them, so that their span holds their text and nothing else; blanks follow it.
    /// </summary>
    internal readonly void Join(Span<char> view, int start, int end) {
        int i = start + 1;
        while (i < end && _ranges[i].From == _ranges[i - 1].To)
            i++;
        if (i >= end)
            return;
        int write = _ranges[i - 1].To, limit = _ranges[end - 1].To;
        for (; i < end; i++) {
            (int from, int to) = _ranges[i];
            view[from..to].CopyTo(view[write..]);
            _ranges[i] = (write, write += to - from);
        }
        view[write..limit].Fill(' ');
    }

    private static JisonText Rent(int length) {
        int size = (3 * length) + 2;
        return new JisonText {
            Text = ArrayPool<char>.Shared.Rent(size),
            _ranges = ArrayPool<(int, int)>.Shared.Rent(size),
        };
    }

    internal readonly void Release() {
        ArrayPool<char>.Shared.Return(Text);
        ArrayPool<(int, int)>.Shared.Return(_ranges);
    }

    /// <summary>The source range of characters <paramref name="start"/>..<paramref name="end"/>.</summary>
    internal readonly SourceSpan Span(int start, int end, int sourceLength) {
        int from = start < Length ? _ranges[start].From : sourceLength;
        return end > start ? SourceSpan.FromBounds(from, Math.Max(from, _ranges[end - 1].To)) : new SourceSpan(from, 0);
    }

    private void Put(char c, int from, int to) {
        Text[Length] = c;
        _ranges[Length++] = (from, to);
    }

    /// <summary>A placeholder for the source character <paramref name="from"/>..<paramref name="to"/>: its first character takes that range, the rest are empty at its end.</summary>
    private void Put(string placeholder, int from, int to) {
        Put(placeholder[0], from, to);
        for (int k = 1; k < placeholder.Length; k++)
            Put(placeholder[k], to, to);
    }

    /// <param name="document">Takes the directives that are found.</param>
    /// <param name="source">The document's source, or what is left of it when <paramref name="cut"/> is set.</param>
    /// <param name="start">Where the body starts in <paramref name="source"/>.</param>
    /// <param name="v12Directives">See <see cref="Build"/>.</param>
    /// <param name="cut">Whether directives and comment lines are gone: what looks like one is text.</param>
    private void Fill(MermaidDocument document, ReadOnlySpan<char> source, int start, bool v12Directives, bool cut) {
        bool lineStart = true;
        int mark = -1;
        for (int i = start; i < source.Length;) {
            if (!cut && lineStart && LangiumTokens.CommentLine(source, i, ref mark) is var comment and >= 0) {
                i = CommentEnd(document, source, i, comment, v12Directives);
                continue;
            }
            char c = source[i];
            if (!cut && c == '%' && source[i..].StartsWith("%%{")) {
                int directive = v12Directives ? Directive(source, i) : Preamble.InlineDirective(document, i);
                if (directive > 0) {
                    if (v12Directives)
                        Preamble.InlineDirective(document, i);
                    (i, lineStart) = (directive, false);
                    continue;
                }
            }
            if (Length == 0 && JavaScriptWhitespace.IsSpace(c)) {
                // v12 trimmed the start of the text.
                (i, lineStart) = (i + 1, c is '\n' or '\r' or '\u2028' or '\u2029');
                continue;
            }
            if (c == '\r') {
                int width = i + 1 < source.Length && source[i + 1] == '\n' ? 2 : 1;
                Put('\n', i, i + width);
                (i, lineStart) = (i + width, true);
                continue;
            }
            if (c == '#' && Entity(document, source, i, v12Directives, cut, out bool digits) is var entity and > 0) {
                Put(digits ? OpenDigits : Open, i, i + 1);
                for (int k = i + 1; k < entity - 1;) {
                    if (source[k] == '%') {
                        int end = Preamble.InlineDirective(document, k);
                        k = v12Directives ? Directive(source, k) : end;
                        continue;
                    }
                    Put(source[k], k, k + 1);
                    k++;
                }
                Put(Close, entity - 1, entity);
                (i, lineStart) = (entity, false);
                continue;
            }
            Put(c, i, i + 1);
            lineStart = c is '\n' or '\u2028' or '\u2029';
            i++;
        }
        TagQuotes();
        Put('\n', source.Length, source.Length);
    }

    /// <summary>
    /// The end of the comment line <paramref name="start"/>..<paramref name="end"/>: v12 cut directives before comment lines, so a
    /// directive that opens on the line and closes on a later one joins the rest of that later line to the comment.
    /// </summary>
    private static int CommentEnd(MermaidDocument document, ReadOnlySpan<char> source, int start, int end, bool v12Directives) {
        int open = source[start..end].IndexOf("%%{");
        if (open < 0)
            return end;
        open += start;
        int directive = v12Directives ? Directive(source, open) : Preamble.InlineDirective(document, open);
        if (directive <= end)
            return end;
        if (v12Directives)
            Preamble.InlineDirective(document, open);
        int lineEnd = source[directive..].IndexOfAny('\n', '\r') is var at and >= 0 ? directive + at : source.Length;
        return lineEnd < source.Length && source[lineEnd] == '\r' && lineEnd + 1 < source.Length && source[lineEnd + 1] == '\n' ? lineEnd + 2
            : Math.Min(lineEnd + 1, source.Length);
    }

    /// <summary>v12's <c>cleanupText</c>: inside <c>&lt;tag …&gt;</c>, <c>="x"</c> becomes <c>='x'</c>.</summary>
    private readonly void TagQuotes() {
        Span<char> text = Text.AsSpan(0, Length);
        int gt = -1;
        int i = text.IndexOf('<');
        while (i >= 0 && i + 1 < text.Length) {
            if (!IsWord(text[i + 1])) {
                i = Next(text, '<', i + 1);
                continue;
            }
            if (gt < i && (gt = Next(text, '>', i)) < 0)
                return;
            for (int j = i + 1; j < gt;) {
                if (text[j] != '=' || text[j + 1] != '"') {
                    j++;
                    continue;
                }
                int close = j + 2;
                while (close < gt && text[close] != '"')
                    close++;
                if (close >= gt)
                    break;
                text[j + 1] = text[close] = '\'';
                j = close + 1;
            }
            i = Next(text, '<', gt + 1);
        }

        static int Next(ReadOnlySpan<char> text, char c, int from) {
            return from < text.Length && text[from..].IndexOf(c) is var at and >= 0 ? from + at : -1;
        }
    }

    /// <summary>
    /// <c>#\w+;</c> at <paramref name="at"/>, read over the directives in it, which are cut before codes are looked for: its end, or
    /// -1. <paramref name="digits"/> is whether it is a number.
    /// </summary>
    private static int Entity(MermaidDocument document, ReadOnlySpan<char> source, int at, bool v12Directives, bool cut, out bool digits) {
        digits = true;
        int i = at + 1;
        for (bool empty = true; i < source.Length;) {
            if (IsWord(source[i])) {
                digits &= char.IsAsciiDigit(source[i]);
                empty = false;
                i++;
            }
            else if (!cut && source[i] == '%' && Preamble.InlineDirectiveEnd(source, i, ref document.ViewCloses) is var end and > 0) {
                i = v12Directives ? Directive(source, i) : end;
            }
            else {
                return source[i] == ';' && !empty ? i + 1 : -1;
            }
        }
        return -1;
    }

    /// <summary>The end of what v12's directive regex removes at <paramref name="at"/>, or -1 when no name follows.</summary>
    private static int Directive(ReadOnlySpan<char> source, int at) {
        int name = Spaces(source, at + 3), nameEnd = Words(source, name);
        if (nameEnd == name)
            return -1;
        int colon = Spaces(source, nameEnd);
        int i = Spaces(source, colon < source.Length && source[colon] == ':' ? colon + 1 : nameEnd);
        int word = Words(source, i);
        if (word > i) {
            i = word;
        }
        else {
            while (i < source.Length && source[i] is not ('\u2028' or '\u2029') && !source[i..].StartsWith("}%%"))
                i++;
        }
        i = Spaces(source, i);
        return source[i..].StartsWith("}%%") ? i + 3 : i;
    }

    private static int Spaces(ReadOnlySpan<char> source, int at) {
        while (at < source.Length && JavaScriptWhitespace.IsSpace(source[at]))
            at++;
        return at;
    }

    private static int Words(ReadOnlySpan<char> source, int at) {
        while (at < source.Length && IsWord(source[at]))
            at++;
        return at;
    }

    private static bool IsWord(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';
}
