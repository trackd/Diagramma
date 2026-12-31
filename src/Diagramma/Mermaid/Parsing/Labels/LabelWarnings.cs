using System.Collections.Frozen;

namespace Diagramma.Mermaid.Parsing.Labels;

/// <summary>
/// Mermaid 13's label warnings (core/src/text/markdown-warning.ts, <c>readLabel</c>): a render that draws a label holding an
/// HTML tag its SVG text does not draw warns <see cref="DiagnosticCode.HtmlNotRendered"/> once, and shows the tag as written; one
/// that reads a plain label holding markdown warns <see cref="DiagnosticCode.MarkdownNotRead"/> once, and draws the marks as
/// written. Each reader calls <see cref="Check"/> with the label as written, after its quotes and markdown backticks are taken off.
/// </summary>
internal static class LabelWarnings {
    /// <summary>Set while a document is arranged for text output, which shows tags as written without a warning (<c>inline.link.ascii</c>).</summary>
    [ThreadStatic] internal static bool t_text;
    /// <summary>Set while a document is arranged with <see cref="PixelLayoutOptions.ImageLabels"/> on.</summary>
    [ThreadStatic] internal static bool t_imageLabels;

    // Known HTML elements outside the SVG subset (`br`, `b`/`strong`, `i`/`em`, `u`/`ins`, `s`/`strike`/`del`, `sub`, `sup`,
    // `a`); `img` is checked on its own.
    // Built on the first tag a label holds, not with the class: a frozen set costs JIT time at a cold start.
    private static class HtmlOnly {
        internal static readonly FrozenSet<string>.AlternateLookup<ReadOnlySpan<char>> Names =
            ("blockquote button code dd div dl dt font form h1 h2 h3 h4 h5 h6 header hr iframe input kbd label li main mark nav ol p pre " +
            "script section small span style svg table tbody td th thead tr ul").Split(' ')
            .ToFrozenSet(StringComparer.OrdinalIgnoreCase).GetAlternateLookup<ReadOnlySpan<char>>();
    }
    private static readonly SearchValues<char> s_upper = SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZ");
    private static readonly SearchValues<char> s_lower = SearchValues.Create("abcdefghijklmnopqrstuvwxyz");

    /// <summary>
    /// The warnings for one label: <paramref name="text"/> as written without its delimiters, <paramref name="markdown"/> when it
    /// is read as markdown (a markdown string, or <c>markdownAlwaysOn</c>). Each warning is given once per document, at the first
    /// label that has it. An icon reference (<c>fa:fa-…</c>) is drawn as written everywhere; it warns where <paramref name="icons"/>
    /// is set, as in Mermaid 13, which looks for none in a plain tree view name, railroad text or a page's caption.
    /// </summary>
    internal static void Check(MermaidDocument document, SourceSpan span, ReadOnlySpan<char> text, bool markdown, bool icons = true) {
        if (icons)
            CheckIcon(document, span, text);
        if (!markdown && HasMarkdown(text, t_imageLabels))
            Warn(document, span, DiagnosticCode.MarkdownNotRead);
        // With ImageLabels on an `<img>` is drawn, and warns only when its URL is refused or in text output.
        if (!t_text && HasHtmlOnlyTag(text, markdown, images: t_imageLabels))
            Warn(document, span, DiagnosticCode.HtmlNotRendered);
        LabelImages.Check(document, span, text, markdown);
        LabelLinks.Check(document, span, text, markdown);
    }

    /// <summary>
    /// <see cref="Check"/> for a label of a type that reads it as written at <paramref name="span"/>: a quoted markdown string
    /// (<c>"`…`"</c>) is markdown, and so is every label under <c>markdownAlwaysOn</c>.
    /// </summary>
    internal static void CheckWritten(MermaidDocument document, SourceSpan span) => CheckWritten(document, span, document.Text(span), MermaidLabelText.IsQuoted(document, span));

    /// <summary><see cref="CheckWritten(MermaidDocument, SourceSpan)"/> for the label <paramref name="text"/>, read at <paramref name="span"/>; <paramref name="quoted"/> when its quotes are not in it.</summary>
    internal static void CheckWritten(MermaidDocument document, SourceSpan span, ReadOnlySpan<char> text, bool quoted = false, bool icons = true) {
        bool markdown = MermaidLabelText.TakeMarkdownString(ref text, unquote: true, quoted);
        markdown |= ThemeReader.MarkdownAlwaysOn(document);
        Check(document, span, text, markdown, icons || markdown);
    }

    /// <summary>The warning for an icon reference in <paramref name="text"/>, alone.</summary>
    internal static void CheckIcon(MermaidDocument document, SourceSpan span, ReadOnlySpan<char> text) {
        if (MermaidText.HasIcon(text))
            Warn(document, span, DiagnosticCode.IconNotRendered);
    }

    private static void Warn(MermaidDocument document, SourceSpan span, DiagnosticCode code) {
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Code == code)
                return;
        }

        document.Report(DiagnosticSeverity.Warning, span, code);
    }

    /// <summary>
    /// Whether the plain label <paramref name="text"/> holds markdown that is drawn as written (<c>hasMarkdown</c>): a pair of
    /// <c>**</c>, <c>__</c>, <c>*</c> or <c>_</c> around text in one line, or a link <c>[text](destination)</c> (with
    /// <paramref name="images"/>, an image <c>![alt](destination)</c> too) whose destination looks like a URL, a path, a file
    /// name or an anchor. A list item such as a class member's <c>- String id</c>, <c>snake_case</c>, <c>__init__.py</c>,
    /// <c>2*3*4</c> and <c>see [1](2)</c> are text.
    /// </summary>
    internal static bool HasMarkdown(ReadOnlySpan<char> text, bool images) => HasPair(text) || HasLink(text, images);

    // Math and code spans are passed over; a pair's opening mark is not after a letter, digit or `_`, its closing one not before
    // them or a file extension, and neither next to a blank or another mark: `\$\$[\s\S]*?\$\$|`[^`]*`|(?<![A-Za-z0-9_])
    // (\*\*?|__?)[^\s*_][^\n]*?(?<![\s*_])\1(?![.]?[A-Za-z0-9_])`, read in one pass: a label of unclosed marks would cost the
    // expression a scan to the line's end for each.
    private static bool HasPair(ReadOnlySpan<char> text) {
        if (!text.ContainsAny('*', '_'))
            return false;
        bool math = true, code = true; // whether a closing one may follow
        int lineEnd = -1;
        Closers closers = default;
        for (int at = 0; at < text.Length;) {
            char character = text[at];
            if (character == '$' && math && at + 1 < text.Length && text[at + 1] == '$') {
                int close = text[(at + 2)..].IndexOf("$$", StringComparison.Ordinal);
                if (math = close >= 0) {
                    at += close + 4;
                    continue;
                }
            }
            else if (character == '`' && code) {
                int close = text[(at + 1)..].IndexOf('`');
                if (code = close >= 0) {
                    at += close + 2;
                    continue;
                }
            }
            else if (character is '*' or '_' && (at == 0 || !Word(text[at - 1]))) {
                if (lineEnd < at)
                    lineEnd = text[at..].IndexOf('\n') is var next and >= 0 ? at + next : text.Length;
                for (int length = at + 1 < text.Length && text[at + 1] == character ? 2 : 1; length > 0; length--) {
                    int first = at + length;
                    if (first >= text.Length || Blank(text[first]))
                        continue;
                    ref int closer = ref closers[(character == '*' ? 0 : 2) + length - 1];
                    if (closer <= first)
                        closer = Closer(text, first + 1, character, length);
                    if (closer < lineEnd)
                        return true;
                }
            }
            at++;
        }
        return false;

        // The first closing mark at or after `from`, or past the end.
        static int Closer(ReadOnlySpan<char> text, int from, char mark, int length) {
            for (int at = from; at + length <= text.Length; at++) {
                int next = text[at..].IndexOf(mark);
                if (next < 0)
                    break;
                at += next;
                int end = at + length;
                if (end > text.Length || (length == 2 && text[at + 1] != mark) || Blank(text[at - 1]))
                    continue;
                if (end < text.Length && (Word(text[end]) || (text[end] == '.' && end + 1 < text.Length && Word(text[end + 1]))))
                    continue;
                return at;
            }
            return int.MaxValue;
        }
        static bool Word(char value) {
            return char.IsAsciiLetterOrDigit(value) || value == '_';
        }

        static bool Blank(char value) {
            return value is '*' or '_' || char.IsWhiteSpace(value);
        }
    }

    /// <summary>The next closing mark of each kind: <c>*</c>, <c>**</c>, <c>_</c> and <c>__</c>.</summary>
    [InlineArray(4)]
    private struct Closers {
        private int _first;
    }

    private static bool HasLink(ReadOnlySpan<char> text, bool images) {
        if (!text.Contains("](", StringComparison.Ordinal))
            return false;
        char[] prepared = ArrayPool<char>.Shared.Rent(text.Length);
        int[] scratch = ArrayPool<int>.Shared.Rent(3 * text.Length);
        try {
            ReadOnlySpan<char> lines = prepared.AsSpan(0, PrepareForLinks(text, prepared));
            foreach (Range range in lines.Split('\n')) {
                ReadOnlySpan<char> line = lines[range];
                if (line.Contains("](", StringComparison.Ordinal) && HasLinkInLine(line, images, scratch.AsSpan(0, 3 * line.Length)))
                    return true;
            }
            return false;
        }
        finally {
            ArrayPool<int>.Shared.Return(scratch);
            ArrayPool<char>.Shared.Return(prepared);
        }
    }

    /// <summary>
    /// The text with each math span one character (a line break when it spans lines), and each <c>&lt;br&gt;</c> and <c>\r</c> a
    /// line break, so that links inside math go and <c>&lt;br&gt;</c> breaks lines; escapes and code spans stay (<c>prepareForLinks</c>).
    /// </summary>
    private static int PrepareForLinks(ReadOnlySpan<char> text, Span<char> output) {
        int written = 0;
        for (int at = 0; at < text.Length;) {
            char character = text[at];
            int next = at + 1;
            if (character == '\\' && at + 1 < text.Length && Escapable(text[at + 1])) {
                next = at + 2;
            }
            else if (character == '`' && text[(at + 1)..].IndexOf('`') is var close and > 0 && !HasBreak(text.Slice(at + 1, close))) {
                next = at + close + 2;
            }
            else if (MathEnd(text, at) is var math and > 0) {
                output[written++] = text[at..math].ContainsAny('\r', '\n') ? '\n' : '.';
                at = math;
                continue;
            }
            else if (character == '\r' || (character == '<' && BreakEnd(text, at) > 0)) {
                output[written++] = '\n';
                at = character == '\r' ? at + 1 < text.Length && text[at + 1] == '\n' ? at + 2 : at + 1 : BreakEnd(text, at);
                continue;
            }
            text[at..next].CopyTo(output[written..]);
            written += next - at;
            at = next;
        }
        return written;

        static bool HasBreak(ReadOnlySpan<char> code) {
            if (code.ContainsAny('\r', '\n'))
                return true;
            for (int at = code.IndexOf('<'); at >= 0; at = code[(at + 1)..].IndexOf('<') is var next and >= 0 ? at + 1 + next : -1) {
                if (BreakEnd(code, at) > 0)
                    return true;
            }

            return false;
        }
    }

    /// <summary>The index after a <c>&lt;br&gt;</c>, <c>&lt;br/&gt;</c> or <c>&lt;br /&gt;</c> at <paramref name="at"/>, or -1.</summary>
    private static int BreakEnd(ReadOnlySpan<char> text, int at) {
        if (at + 3 >= text.Length || text[at] != '<' || (text[at + 1] | 0x20) != 'b' || (text[at + 2] | 0x20) != 'r')
            return -1;
        int end = at + 3;
        while (end < text.Length && char.IsWhiteSpace(text[end]))
            end++;
        if (end < text.Length && text[end] == '/')
            end++;
        return end < text.Length && text[end] == '>' ? end + 1 : -1;
    }

    /// <summary>Whether one line holds a link (or image) that warns (<c>hasLinkInLine</c>).</summary>
    private static bool HasLinkInLine(ReadOnlySpan<char> line, bool images, Span<int> scratch) {
        var links = new LinkMap(line, scratch);
        int escaped = -1;
        for (int at = 0; at < line.Length; at++) {
            char character = line[at];
            if (character == '\\' && at + 1 < line.Length && Escapable(line[at + 1])) {
                escaped = ++at;
            }
            else if (character == '`') {
                at = CodeSpanClose(line, at);
            }
            else if (character == '[' && links.At(at, out int close, out int next)) {
                bool image = at > 0 && line[at - 1] == '!' && escaped != at - 1;
                int before = image ? at - 2 : at - 1;
                bool afterWord = before >= 0 && IsWord(line[before]);
                bool active = image ? images : !line[(at + 1)..close].IsWhiteSpace();
                if (!afterWord && active && LinkMap.Tail(line, close + 2, out Range destination, out _) && LooksLikeUrl(line[destination]))
                    return true;
                at = next - 1;
            }
        }
        return false;
    }

    /// <summary>
    /// Whether a link's destination as written is a URL, path, file name or anchor (<c>mailto:</c>, <c>scheme://</c>, or any of
    /// <c>.</c>, <c>/</c> and <c>#</c>), so that prose such as <c>see [1](2)</c> or <c>[TODO](later)</c> stays quiet.
    /// </summary>
    private static bool LooksLikeUrl(ReadOnlySpan<char> written) {
        if (written.ContainsAny('\\', '&')) {
            var read = new StringBuilder(written.Length);
            for (int at = 0; at < written.Length; at++) {
                if (written[at] == '\\' && at + 1 < written.Length && Escapable(written[at + 1]))
                    at++;
                read.Append(written[at]);
            }
            string destination = read.ToString();
            return IsUrlLike(destination.Contains('&') ? MermaidText.DecodeReferences(destination, htmlBreaks: false) : destination);
        }
        return IsUrlLike(written);
    }

    private static bool IsUrlLike(ReadOnlySpan<char> destination) =>
        destination.ContainsAny('.', '/', '#')
            || (destination.Length > 7 && destination.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) && !char.IsWhiteSpace(destination[7]));

    /// <summary>
    /// Whether <paramref name="text"/> holds an HTML tag outside the SVG subset, or <c>&lt;img&gt;</c> without
    /// <paramref name="images"/> (<c>hasHtmlOnlyTag</c>). Math and code spans are passed over, and in markdown an escaped mark and
    /// a link's destination too. A bare mixed-case <c>&lt;Table&gt;</c> is a generic type, not HTML.
    /// </summary>
    internal static bool HasHtmlOnlyTag(ReadOnlySpan<char> text, bool markdown, bool images) {
        if (!text.Contains('<') || !text.Contains('>'))
            return false;
        if (!markdown || !text.Contains("](", StringComparison.Ordinal))
            return ScanTags(text, markdown, images);
        char[] stripped = ArrayPool<char>.Shared.Rent(text.Length);
        int[] links = ArrayPool<int>.Shared.Rent(3 * text.Length);
        try {
            int length = StripLinkMeta(text, stripped, links);
            return ScanTags(stripped.AsSpan(0, length), markdown, images);
        }
        finally {
            ArrayPool<int>.Shared.Return(links);
            ArrayPool<char>.Shared.Return(stripped);
        }
    }

    private static bool ScanTags(ReadOnlySpan<char> text, bool markdown, bool images) {
        for (int at = 0; at < text.Length;) {
            char character = text[at];
            if (markdown && character == '\\' && at + 1 < text.Length && Escapable(text[at + 1])) {
                at += 2;
                continue;
            }
            if (MathEnd(text, at) is var math and > 0) {
                at = math;
                continue;
            }
            if (character == '`') {
                int close = text[(at + 1)..].IndexOfAny('`', '\r', '\n');
                if (close >= 0 && text[at + 1 + close] == '`') {
                    at += close + 2;
                    continue;
                }
            }
            if (character == '<' && (at == 0 || text[at - 1] != '<') && Tag(text, at, out int end, out bool htmlOnly, images)) {
                if (htmlOnly)
                    return true;
                at = end;
                continue;
            }
            at++;
        }
        return false;
    }

    /// <summary>A tag <c>&lt;/?name …&gt;</c> at <paramref name="at"/>, and whether it is one the SVG text does not draw.</summary>
    private static bool Tag(ReadOnlySpan<char> text, int at, out int end, out bool htmlOnly, bool images) {
        end = 0;
        htmlOnly = false;
        int from = at + 1;
        bool closing = from < text.Length && text[from] == '/';
        if (closing)
            from++;
        int to = from;
        if (to >= text.Length || !char.IsAsciiLetter(text[to]))
            return false;
        while (to < text.Length && char.IsAsciiLetterOrDigit(text[to]))
            to++;
        if (to >= text.Length || !(char.IsWhiteSpace(text[to]) || text[to] is '/' or '>'))
            return false;
        int close = text[to..].IndexOfAny('<', '>');
        if (close < 0 || text[to + close] != '>')
            return false;
        end = to + close + 1;
        ReadOnlySpan<char> name = text[from..to];
        if (name.Equals("img", StringComparison.OrdinalIgnoreCase) ? images : !HtmlOnly.Names.Contains(name))
            return true;
        // A bare mixed-case `<Style>`, `<Script>` or `<Table>` is a generic type, not HTML.
        htmlOnly = closing || close > 0 || !name.ContainsAny(s_upper) || !name.ContainsAny(s_lower);
        return true;
    }

    /// <summary>The text with each markdown link's destination and title dropped, its text kept (<c>stripMdLinkMeta</c>).</summary>
    private static int StripLinkMeta(ReadOnlySpan<char> text, Span<char> output, Span<int> scratch) {
        int written = 0;
        bool first = true;
        foreach (Range range in text.Split('\n')) {
            if (!first)
                output[written++] = '\n';
            first = false;
            ReadOnlySpan<char> line = text[range];
            if (!line.Contains("](", StringComparison.Ordinal)) {
                line.CopyTo(output[written..]);
                written += line.Length;
                continue;
            }
            var links = new LinkMap(line, scratch[..(3 * line.Length)]);
            for (int at = 0; at < line.Length;) {
                char character = line[at];
                int next = at + 1;
                if (character == '\\' && at + 1 < line.Length && Escapable(line[at + 1])) {
                    next = at + 2;
                }
                else if (character == '`') {
                    next = CodeSpanClose(line, at) + 1;
                }
                else if (MathEnd(line, at) is var math and > 0) {
                    next = math;
                }
                else if (character == '[' && links.At(at, out int close, out int after)) {
                    ReadOnlySpan<char> label = line[(at + 1)..close];
                    label.CopyTo(output[written..]);
                    written += label.Length;
                    at = after;
                    continue;
                }
                line[at..next].CopyTo(output[written..]);
                written += next - at;
                at = next;
            }
        }
        return written;
    }

    /// <summary>The index after a <c>$$…$$</c> math span at <paramref name="at"/>, or -1.</summary>
    private static int MathEnd(ReadOnlySpan<char> text, int at) {
        if (text[at] != '$' || at + 1 >= text.Length || text[at + 1] != '$')
            return -1;
        int close = text[(at + 2)..].IndexOf("$$", StringComparison.Ordinal);
        return close < 0 ? -1 : at + 2 + close + 2;
    }

    /// <summary>The closing backtick of a code span at <paramref name="at"/>, or <paramref name="at"/> when it has none (<c>skipCodeSpan</c>).</summary>
    private static int CodeSpanClose(ReadOnlySpan<char> line, int at) {
        int close = line[(at + 1)..].IndexOf('`');
        return close > 0 ? at + 1 + close : at;
    }

    /// <summary>ASCII punctuation, which a backslash escapes in markdown.</summary>
    private static bool Escapable(char character) =>
        character is (>= '!' and <= '/') or (>= ':' and <= '@') or (>= '[' and <= '`') or (>= '{' and <= '~');

    private static bool IsWord(char character) => char.IsAsciiLetterOrDigit(character) || character == '_';

    /// <summary>
    /// The markdown links <c>[text](destination "title")</c> of one line, as Mermaid's <c>mdLinkAt</c> finds them: brackets nest,
    /// and an escape, a code span or a tag inside them is passed over. Built on the first lookup.
    /// </summary>
    private ref struct LinkMap {
        private const int MaxParens = 32;
        private readonly ReadOnlySpan<char> _line;
        private readonly Span<int> _close; // the index of the `]` that closes the link opened here, plus one; 0 for none
        private readonly Span<int> _next; // the index after the link's `)`
        private readonly Span<int> _stack;
        private readonly int _lastParen;
        private bool _built;

        internal LinkMap(ReadOnlySpan<char> line, Span<int> scratch) {
            _line = line;
            _close = scratch[..line.Length];
            _next = scratch.Slice(line.Length, line.Length);
            _stack = scratch.Slice(2 * line.Length, line.Length);
            _lastParen = line.LastIndexOf(')');
            _built = false;
        }

        /// <summary>The link whose <c>[</c> is at <paramref name="at"/>: its <c>]</c> and the index after its <c>)</c>.</summary>
        internal bool At(int at, out int close, out int next) {
            close = next = 0;
            if (at >= _lastParen)
                return false;
            if (!_built)
                Build();
            if (_close[at] == 0)
                return false;
            close = _close[at] - 1;
            next = _next[at];
            return true;
        }

        private void Build() {
            _built = true;
            _close.Clear();
            int depth = 0;
            ReadOnlySpan<char> line = _line;
            int lastAngle = line.LastIndexOf('>'); // once per line: a tag must close before it
            for (int at = 0; at < line.Length; at++) {
                char character = line[at];
                if (character == '[') {
                    _stack[depth++] = at;
                }
                else if (character == ']' && depth > 0) {
                    int open = _stack[--depth];
                    if (at < _lastParen && line[at + 1] == '(' && Tail(line, at + 2, out _, out int next)) {
                        _close[open] = at + 1;
                        _next[open] = next;
                        at = next - 1;
                    }
                }
                else if (character == '\\') {
                    at++;
                }
                else if (character == '`') {
                    at = CodeSpanClose(line, at);
                }
                else if (character == '<') {
                    at = TagInBracket(line, at, lastAngle);
                }
            }
        }

        // `<name` followed by a blank, `/` or `>`, closed by a `>` before any `<` or `]` outside quotes. The last `>` of the
        // line is found once per line: a search per tag made a line of unclosed tags quadratic. The scan itself is linear over
        // the line: a scan ends at a `<` outside quotes, so the scans still running at any index are each in a different
        // quote state (none, ' or "), and at most three cover it.
        private static int TagInBracket(ReadOnlySpan<char> line, int at, int lastAngle) {
            int to = at + 1;
            if (to >= line.Length || !char.IsAsciiLetter(line[to]))
                return at;
            while (to < line.Length && (IsWord(line[to]) || line[to] is ':' or '-'))
                to++;
            if (to >= line.Length || !(char.IsWhiteSpace(line[to]) || line[to] is '/' or '>'))
                return at;
            if (at >= lastAngle)
                return at;
            char quote = '\0';
            for (int index = to; index < line.Length; index++) {
                char character = line[index];
                if (quote != '\0') {
                    if (character == quote)
                        quote = '\0';
                }
                else if (character is '"' or '\'') {
                    quote = character;
                }
                else if (character == '>') {
                    return index;
                }
                else if (character is '<' or ']') {
                    return at;
                }
            }
            return at;
        }

        /// <summary>
        /// The <c>(destination "title")</c> of a link from <paramref name="from"/>, after its <c>(</c>: the destination as written
        /// (without its angle brackets) and the index after the <c>)</c> (<c>mdLinkTail</c>).
        /// </summary>
        internal static bool Tail(ReadOnlySpan<char> line, int from, out Range destination, out int next) {
            destination = default;
            next = 0;
            int start = SkipSpaces(line, from);
            int after;
            if (start < line.Length && line[start] == '<') {
                after = Delimited(line, start, '>', '<');
                destination = (start + 1)..Math.Max(start + 1, after - 1);
            }
            else {
                after = BareDestination(line, start);
                destination = start..Math.Max(start, after);
            }
            if (after < 0 || line[destination].IsWhiteSpace())
                return false;
            int end = SkipSpaces(line, after);
            if (end > after && end < line.Length && line[end] is '"' or '\'') {
                int title = Delimited(line, end, line[end], '\0');
                if (title < 0)
                    return false;
                end = SkipSpaces(line, title);
            }
            if (end >= line.Length || line[end] != ')')
                return false;
            next = end + 1;
            return true;
        }

        private static int SkipSpaces(ReadOnlySpan<char> line, int at) {
            while (at < line.Length && line[at] is ' ' or '\t')
                at++;
            return at;
        }

        private static int Delimited(ReadOnlySpan<char> line, int from, char end, char forbid) {
            for (int at = from + 1; at < line.Length; at++) {
                char character = line[at];
                if (character == end)
                    return at + 1;
                if (character is '\n' or '\r' || (forbid != '\0' && character == forbid))
                    return -1;
                if (character == '\\' && at + 1 < line.Length && Escapable(line[at + 1]))
                    at++;
            }
            return -1;
        }

        private static int BareDestination(ReadOnlySpan<char> line, int from) {
            int depth = 0, at = from;
            for (; at < line.Length; at++) {
                char character = line[at];
                if (char.IsWhiteSpace(character) || (character == ')' && depth == 0))
                    break;
                if (character == '\\' && at + 1 < line.Length && Escapable(line[at + 1])) {
                    at++;
                    continue;
                }
                depth += character == '(' ? 1 : character == ')' ? -1 : 0;
                if (depth > MaxParens)
                    return -1;
            }
            return depth == 0 ? at : -1;
        }
    }
}
