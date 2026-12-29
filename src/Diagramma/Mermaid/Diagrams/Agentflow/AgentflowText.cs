using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Agentflow;

/// <summary>
/// The text Mermaid 13 lexes an agentflow from (<c>diagram-agentflow/parser/source.ts</c>): the source without its directives, the
/// last <c>;</c> of a style line with a <c>#</c>, and the blanks between a <c>}</c> and its line break. Unlike other types it keeps
/// the comments, unless the text is longer than 50,000 characters. Where nothing is cut it is the source itself.
/// </summary>
internal ref struct AgentflowText {
    /// <summary>Mermaid's <c>maxTextSize</c>: a longer text is read without its comment lines.</summary>
    private const int LongText = 50_000;

    private static readonly SearchValues<char> s_lineEnds = SearchValues.Create("\r\n\u2028\u2029");

    private readonly MermaidDocument _document;
    private Span<char> _view; // the document's own view, once something was written to it
    private char[]? _chars;
    private int[]? _from; // where each character stands in the source; null when the text is the source

    /// <summary>The characters, of which those before <see cref="Start"/> are not read.</summary>
    internal ReadOnlySpan<char> Chars { get; }
    internal int Start { get; }

    internal AgentflowText(MermaidDocument document) {
        _document = document;
        Start = document.BodyStart;
        TagQuotes();
        ReadOnlySpan<char> source = document.SourceText;
        Chars = source;
        var closes = new DirectiveCloses();
        int directive = NextDirective(source, Math.Max(Start, document.HeaderWordEnd), ref closes, out int directiveEnd);
        bool comments = source.Length > LongText && Length(source, directive, directiveEnd, closes) > LongText;
        if (directive < 0 && !comments && !Drops(source[Start..]))
            return;
        _chars = ArrayPool<char>.Shared.Rent(source.Length + 1);
        _from = ArrayPool<int>.Shared.Rent(source.Length + 1);
        int length = 0, copied = Start;
        while (directive >= 0) {
            Copy(source, copied, directive, ref length);
            copied = directiveEnd;
            directive = NextDirective(source, copied, ref closes, out directiveEnd);
        }
        Copy(source, copied, source.Length, ref length);
        if (comments)
            length = CutComments(length);
        length = DropSemicolons(length);
        length = DropBlanks(length);
        Start = 0;
        if (comments) {
            while (Start < length && JavaScriptWhitespace.IsSpace(_chars[Start]))
                Start++;
        }
        Chars = _chars.AsSpan(0, length);
    }

    internal void Dispose() {
        if (_chars is not null)
            ArrayPool<char>.Shared.Return(_chars);
        if (_from is not null)
            ArrayPool<int>.Shared.Return(_from);
        (_chars, _from) = (null, null);
    }

    // ----- offsets -----

    /// <summary>Where the character at <paramref name="at"/> stands in the source.</summary>
    internal readonly int Source(int at) => _from is null ? at : at < Chars.Length ? _from[at] : _document.SourceText.Length;

    /// <summary>The source range of <paramref name="start"/>..<paramref name="end"/>, with what was cut inside it.</summary>
    internal readonly SourceSpan Span(int start, int end) =>
        end <= start ? new(Source(start), 0) : SourceSpan.FromBounds(Source(start), Source(end - 1) + 1);

    /// <summary>
    /// The range of the document's view that reads <paramref name="start"/>..<paramref name="end"/>: where something was cut inside it,
    /// the view has the text moved together there.
    /// </summary>
    internal SourceSpan Read(int start, int end) {
        SourceSpan span = Span(start, end);
        if (end <= start || span.Length == end - start)
            return span;
        int at = span.Start;
        Write(ref at, start, end);
        _view[at..span.End].Fill(' ');
        return new(span.Start, end - start);
    }

    /// <summary>Writes a piece of the text into the document's view at <paramref name="at"/>.</summary>
    internal void Write(scoped ref int at, int start, int end) {
        View();
        Chars[start..end].CopyTo(_view[at..]);
        at += end - start;
    }

    internal void Write(int at, char c) {
        View();
        _view[at] = c;
    }

    internal readonly void Blank(int start, int end) => _view[start..end].Fill(' ');

    private void View() {
        if (_view.IsEmpty)
            _view = _document.OwnView();
    }

    // ----- what Mermaid cuts -----

    private static int NextDirective(ReadOnlySpan<char> source, int at, ref DirectiveCloses closes, out int end) {
        while (source[at..].IndexOf("%%{", StringComparison.Ordinal) is var open and >= 0) {
            at += open;
            end = Preamble.InlineDirectiveEnd(source, at, ref closes);
            if (end >= 0) {
                end = Math.Min(end, source.Length);
                return at;
            }
            at += 3;
        }
        end = -1;
        return -1;
    }

    /// <summary>The text's length as Mermaid measures it: behind the front matter, with CR LF as one character and without directives.</summary>
    private readonly int Length(ReadOnlySpan<char> source, int directive, int directiveEnd, DirectiveCloses closes) {
        int start = 0, cut = 0;
        for (int row = _document.Row(0).FirstChild; row > 0; row = _document.Row(row).NextSibling) {
            ref SyntaxRow preamble = ref _document.Row(row);
            if (preamble.Kind == SyntaxKind.FrontMatter)
                (start, cut) = (preamble.Span.End, 0);
            else if (preamble.Kind == SyntaxKind.Directive)
                cut += preamble.Span.Length;
        }
        int length = source.Length - start - cut;
        for (int at = start; source[at..].IndexOf("\r\n", StringComparison.Ordinal) is var pair and >= 0; at += 2) {
            at += pair;
            while (directive >= 0 && directiveEnd <= at) {
                length -= directiveEnd - directive;
                directive = NextDirective(source, directiveEnd, ref closes, out directiveEnd);
            }
            if (directive < 0 || directive > at)
                length--;
        }
        while (directive >= 0) {
            length -= directiveEnd - directive;
            directive = NextDirective(source, directiveEnd, ref closes, out directiveEnd);
        }
        return length;
    }

    /// <summary>Whether the text has a <c>;</c>, or blanks behind a <c>}</c>, that Mermaid drops.</summary>
    private static bool Drops(ReadOnlySpan<char> text) {
        if (text.Contains(';') && text.Contains('#') && (text.Contains("style", StringComparison.Ordinal) || text.Contains("classDef", StringComparison.Ordinal))) {
            for (int at = 0; at < text.Length;) {
                int end = LineEnd(text, at);
                ReadOnlySpan<char> line = text[at..end];
                if (Dropped(line, "style") >= 0 || Dropped(line, "classDef") >= 0)
                    return true;
                at = end + 1;
            }
        }
        for (int at = 0; text[at..].IndexOf('}') is var brace and >= 0;) {
            at += brace + 1;
            int end = BlanksEnd(text, at);
            if (end > at && Breaks(text, end))
                return true;
            at = end;
        }
        return false;
    }

    private static int LineEnd(ReadOnlySpan<char> text, int at) => text[at..].IndexOfAny(s_lineEnds) is var end and >= 0 ? at + end : text.Length;

    private static bool Breaks(ReadOnlySpan<char> text, int at) => at == text.Length || text[at] is '\r' or '\n';

    private static int BlanksEnd(ReadOnlySpan<char> text, int at) {
        while (at < text.Length && text[at] is not ('\r' or '\n') && JavaScriptWhitespace.IsSpace(text[at]))
            at++;
        return at;
    }

    private static int Dropped(ReadOnlySpan<char> line, string word) {
        int last = line.LastIndexOf(';');
        return last >= 0 && StyleSemicolons.Hash(line[..last], word) >= 0 && !StyleSemicolons.Separates(line, last) ? last : -1;
    }

    private readonly void Copy(ReadOnlySpan<char> source, int start, int end, ref int length) {
        source[start..end].CopyTo(_chars.AsSpan(length));
        for (int at = start; at < end; at++)
            _from![length++] = at;
    }

    /// <summary>Moves <paramref name="start"/>..<paramref name="end"/> down to <paramref name="length"/>.</summary>
    private readonly void Move(int start, int end, ref int length) {
        if (start != length) {
            _chars.AsSpan(start, end - start).CopyTo(_chars.AsSpan(length));
            _from.AsSpan(start, end - start).CopyTo(_from.AsSpan(length));
        }
        length += end - start;
    }

    private readonly int CutComments(int length) {
        ReadOnlySpan<char> text = _chars.AsSpan(0, length);
        int kept = 0, copied = 0, mark = -1;
        for (int at = 0; at < length;) {
            if (LangiumTokens.CommentLine(text, at, ref mark) is var comment and >= 0) {
                Move(copied, at, ref kept);
                copied = at = Math.Min(comment, length);
            }
            else {
                at = LineEnd(text, at) + 1;
            }
        }
        Move(copied, length, ref kept);
        return kept;
    }

    private readonly int DropSemicolons(int length) {
        Span<char> text = _chars.AsSpan(0, length);
        if (!text.Contains(';') || !text.Contains('#'))
            return length;
        int kept = 0, copied = 0;
        for (int at = 0; at < length;) {
            int end = LineEnd(text, at);
            // The second rule reads the line the first one left.
            int style = Dropped(text[at..end], "style");
            if (style >= 0)
                text[at + style] = ' ';
            int definition = Dropped(text[at..end], "classDef");
            if (definition >= 0) {
                Move(copied, at + definition, ref kept);
                copied = at + definition + 1;
            }
            if (style >= 0) {
                Move(copied, at + style, ref kept);
                copied = at + style + 1;
            }
            at = end + 1;
        }
        Move(copied, length, ref kept);
        return kept;
    }

    private readonly int DropBlanks(int length) {
        ReadOnlySpan<char> text = _chars.AsSpan(0, length);
        int kept = 0, copied = 0;
        for (int at = 0; text[at..].IndexOf('}') is var brace and >= 0;) {
            at += brace + 1;
            int end = BlanksEnd(text, at);
            if (end > at && Breaks(text, end)) {
                Move(copied, at, ref kept);
                copied = end;
            }
            at = end;
        }
        Move(copied, length, ref kept);
        return kept;
    }

    /// <summary>Writes the double quotes of attributes in <c>&lt;tag …&gt;</c> as single ones, as Mermaid does before it reads the text.</summary>
    private void TagQuotes() {
        ReadOnlySpan<char> source = _document.SourceText;
        int attributes = Start; // the next attribute, searched for again only behind it
        for (int at = Start; source[at..].IndexOf('<') is var open and >= 0;) {
            at += open + 1;
            if (attributes < at) {
                int next = source[at..].IndexOf("=\"", StringComparison.Ordinal);
                if (next < 0)
                    return;
                attributes = at + next;
            }
            if (at == source.Length || !char.IsAsciiLetterOrDigit(source[at]) && source[at] != '_')
                continue;
            int close = source[at..].IndexOf('>');
            if (close < 0)
                return;
            ReadOnlySpan<char> tag = source.Slice(at, close);
            for (int attribute = 0; tag[attribute..].IndexOf("=\"", StringComparison.Ordinal) is var quote and >= 0;) {
                attribute += quote + 2;
                int end = tag[attribute..].IndexOf('"');
                if (end < 0)
                    break;
                Write(at + attribute - 1, '\'');
                Write(at + attribute + end, '\'');
                attribute += end + 1;
            }
            at += close + 1;
        }
    }
}
