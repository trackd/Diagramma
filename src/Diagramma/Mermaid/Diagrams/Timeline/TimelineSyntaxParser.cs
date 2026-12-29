using System.Text;
using Diagramma.Text;

namespace Diagramma.Mermaid.Diagrams.Timeline;

/// <summary>
/// Timeline parser: Mermaid 13's timeline lexer (the start conditions and rule order of v12's <c>timeline.jison</c>) over the
/// <see cref="JisonText"/> view, and its statement grammar, in which statements need no separator. A malformed statement reports
/// one diagnostic and parsing resumes at the next line. Allocation-free once the document's tables are warm.
/// </summary>
internal ref struct TimelineSyntaxParser {
    private enum Kind : byte {
        Timeline, TimelineDirection, Title, AccTitle, AccDescr, AccValue, AccDescrMultiline, AccDescrMultilineValue, AccDescrMultilineEnd,
        Section, Period, Event, Invalid, Newline,
        /// <summary>jison's <c>EOF</c>: the text ended outside every start condition.</summary>
        Eof,
        /// <summary>The text ended inside a value (an open start condition): jison returned no <c>EOF</c>.</summary>
        End,
        /// <summary>Trivia: a comment or blanks.</summary>
        None,
    }

    private enum State : byte { Initial, AccValue, AccDescrMultiline }

    private readonly record struct Token(Kind Kind, int Start, int End);

    private static readonly Token s_none = new(Kind.None, 0, 0);
    /// <summary>Not in <c>[^#:\n]</c>.</summary>
    private static readonly SearchValues<char> s_periodStops = SearchValues.Create("#:\n");
    /// <summary>Not in <c>[^:\n]</c>.</summary>
    private static readonly SearchValues<char> s_sectionStops = SearchValues.Create(":\n");
    private static readonly SearchValues<char> s_lineStops = SearchValues.Create("\n");

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private readonly JisonText _jison;
    private readonly ReadOnlySpan<char> _text;
    private readonly int _n;
    private int _p;
    private State _state;
    private Token _token;
    private int _statement;
    private int _diagram;
    private int _section;
    private int _period; // the latest period, which the events after a later section still join

    private TimelineSyntaxParser(MermaidDocument document, JisonText jison) {
        _source = document.SourceText;
        _document = document;
        _jison = jison;
        _text = jison.Text.AsSpan(0, jison.Length);
        _n = jison.Length;
        _diagram = -1;
        _section = -1;
        _period = -1;
    }

    internal static void Parse(MermaidDocument document) {
        JisonText jison = JisonText.Build(document, v12Directives: false);
        try {
            var parser = new TimelineSyntaxParser(document, jison);
            parser.Run();
        }
        finally {
            jison.Release();
        }
    }

    private readonly int Add<T>(SyntaxKind kind, SourceSpan span, int parent, in T data) where T : struct {
        int payload = _document.Table<T>().Items.Add(data);
        return _document.AddRow(kind, span, parent, payload);
    }

    private readonly SourceSpan Span(int start, int end) => _jison.Span(start, end, _source.Length);

    private readonly SourceSpan Span(Token token) => Span(token.Start, token.End);

    /// <summary>The source of characters <paramref name="start"/>..<paramref name="end"/>, without the blanks around it.</summary>
    private readonly SourceSpan Trimmed(int start, int end) {
        SourceSpan span = Span(start, end);
        return SourceLines.Trim(_source, span.Start, span.End);
    }

    // ----- lexer --------------------------------------------------------------------------------------------------------------

    private readonly char At(int i) => i < _n ? _text[i] : '\0';

    private readonly int LineEnd(int i) => _text[i..].IndexOf('\n') is var at and >= 0 ? i + at : _n;

    private readonly int Until(SearchValues<char> stops, int i) => _text[i..].IndexOfAny(stops) is var at and >= 0 ? i + at : _n;

    private readonly int Spaces(int i) {
        while (i < _n && JavaScriptWhitespace.IsSpace(_text[i]))
            i++;
        return i;
    }

    /// <summary>Whether <paramref name="word"/> (lower case) is at <paramref name="i"/>, in any ASCII case.</summary>
    private readonly bool Literal(ReadOnlySpan<char> word, int i) => i + word.Length <= _n && Ascii.EqualsIgnoreCase(_text.Slice(i, word.Length), word);

    private static bool IsWord(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';

    private Token Emit(Kind kind, int start, int end, int next = -1) {
        _p = next < 0 ? end : next;
        return new(kind, start, end);
    }

    private Token Enter(State state, Kind kind, int start, int end, int next = -1) {
        _state = state;
        return Emit(kind, start, end, next);
    }

    /// <summary>The next significant token; comments and blanks are skipped.</summary>
    private Token Next() {
        while (true) {
            if (_p >= _n)
                return new(_state == State.Initial ? Kind.Eof : Kind.End, _n, _n);
            char c = _text[_p];
            Token token = _state switch {
                State.Initial => Initial(c),
                State.AccValue => Enter(State.Initial, Kind.AccValue, _p, LineEnd(_p)),
                _ when c == '}' => Enter(State.Initial, Kind.AccDescrMultilineEnd, _p, _p + 1),
                _ => Emit(Kind.AccDescrMultilineValue, _p, _text[_p..].IndexOf('}') is var close and >= 0 ? _p + close : _n),
            };
            if (token.Kind != Kind.None)
                return token;
        }
    }

    /// <summary>INITIAL: timeline.jison's rules in order.</summary>
    private Token Initial(char c) {
        int p = _p;
        // `%(?!\{)[^\n]*`, and `[^\}]%%[^\n]*`, which takes the character before the `%%`, a line break included.
        if (c == '%' && At(p + 1) != '{')
            return Emit(Kind.None, p, LineEnd(p));
        if (c != '}' && At(p + 1) == '%' && At(p + 2) == '%')
            return Emit(Kind.None, p, LineEnd(p + 1));
        if (c == '\n') {
            int end = p + 1;
            while (At(end) == '\n')
                end++;
            return Emit(Kind.Newline, p, end);
        }
        if (JavaScriptWhitespace.IsSpace(c))
            return Emit(Kind.None, p, Spaces(p));
        if (c == '#')
            return Emit(Kind.None, p, LineEnd(p));
        Token keyword = char.ToLowerInvariant(c) switch {
            't' => Header() is { Kind: not Kind.None } header ? header : Line("title", Kind.Title, s_lineStops),
            'a' => Acc(),
            's' => Line("section", Kind.Section, s_sectionStops),
            _ => s_none,
        };
        if (keyword.Kind != Kind.None)
            return keyword;
        if (c != ':')
            return Emit(Kind.Period, p, Until(s_periodStops, p));
        return JavaScriptWhitespace.IsSpace(At(p + 1)) && EventEnd(p + 2) is var stop && stop > p + 2 ? Emit(Kind.Event, p, stop) : Emit(Kind.Invalid, p, p + 1);
    }

    /// <summary>The end of an event's text: <c>(?:[^:\n]|:(?!\s))+</c>.</summary>
    private readonly int EventEnd(int i) {
        while (i < _n) {
            i = Until(s_sectionStops, i);
            if (i >= _n || _text[i] == '\n' || JavaScriptWhitespace.IsSpace(At(i + 1)))
                return i;
            i++;
        }
        return _n;
    }

    /// <summary><c>timeline[ \t]+LR\b</c>, <c>timeline[ \t]+TD\b</c> and <c>timeline\b</c>.</summary>
    private Token Header() {
        int p = _p, after = p + 8;
        if (!Literal("timeline", p))
            return s_none;
        int word = after;
        while (At(word) is ' ' or '\t')
            word++;
        if (word > after && (Literal("lr", word) || Literal("td", word)) && !IsWord(At(word + 2)))
            return Emit(Kind.TimelineDirection, p, word + 2);
        return IsWord(At(after)) ? s_none : Emit(Kind.Timeline, p, after);
    }

    /// <summary><c>title\s[^\n]+</c> and <c>section\s[^:\n]+</c>: one blank, which may be a line break, then the text.</summary>
    private Token Line(ReadOnlySpan<char> word, Kind kind, SearchValues<char> stops) {
        int p = _p, after = p + word.Length + 1;
        if (!Literal(word, p) || !JavaScriptWhitespace.IsSpace(At(after - 1)))
            return s_none;
        int end = Until(stops, after);
        return end > after ? Emit(kind, p, end) : s_none;
    }

    /// <summary><c>accTitle\s*:\s*</c>, <c>accDescr\s*:\s*</c> and <c>accDescr\s*\{\s*</c>.</summary>
    private Token Acc() {
        int p = _p;
        bool title = Literal("acctitle", p);
        if (!title && !Literal("accdescr", p))
            return s_none;
        int j = Spaces(p + 8);
        if (At(j) == ':')
            return Enter(State.AccValue, title ? Kind.AccTitle : Kind.AccDescr, p, j + 1, Spaces(j + 1));
        return title || At(j) != '{' ? s_none : Enter(State.AccDescrMultiline, Kind.AccDescrMultiline, p, j + 1, Spaces(j + 1));
    }

    // ----- grammar ------------------------------------------------------------------------------------------------------------

    private void Advance() => _token = Next();

    private void Run() {
        Advance();
        bool directed = _token.Kind == Kind.TimelineDirection;
        _diagram = Add(SyntaxKind.TimelineDiagram, SourceSpan.FromBounds(Span(_token).Start, _source.Length), 0, new TimelineDiagramData {
            Keyword = directed ? Span(_token.Start, _token.Start + 8) : Span(_token),
            Direction = directed ? Span(_token.End - 2, _token.End) : default,
        });
        SourceSpan glued = default;
        if (_token.Kind is Kind.Timeline or Kind.TimelineDirection) {
            int keyword = _token.End;
            Advance();
            if (_token.Start == keyword && _token.Kind is not (Kind.Newline or Kind.Eof or Kind.End))
                glued = Span(_token.Start, Math.Max(_token.End, _token.Start + 1));
        }
        else
            Fail(DiagnosticCode.ExpectedHeader);
        while (_token.Kind is not (Kind.Eof or Kind.End)) {
            if (_token.Kind == Kind.Newline)
                Advance();
            else
                Statement();
        }
        // Deliberate (deliberate-differences.json, "header with a glued suffix"): Mermaid 13 reads text glued to the keyword as
        // content. Where that content is valid, the header is refused instead, at the glued text; where it is not, the
        // content's own error stands, at Mermaid's position.
        if (glued.Length > 0 && !_document.HasErrors)
            _document.Error(glued, DiagnosticCode.ExpectedHeader);
    }

    /// <summary>Reports an error at the current token and skips to the next line.</summary>
    private void Fail(DiagnosticCode code) => Fail(code, Trimmed(_token.Start, _token.End));

    private void Fail(DiagnosticCode code, SourceSpan span) {
        _document.Error(span, code);
        // A token on a later line than its statement's first starts the next statement itself.
        if (_token.Kind is Kind.End or Kind.Eof or Kind.Newline || _text[_statement.._token.Start].Contains('\n'))
            return;
        _state = State.Initial;
        _p = LineEnd(_token.End);
        Advance();
    }

    /// <summary>jison's <c>statement</c>.</summary>
    private void Statement() {
        Token token = _token;
        _statement = token.Start;
        switch (token.Kind) {
            case Kind.Period:
                _period = Add(SyntaxKind.TimelinePeriod, Trimmed(token.Start, token.End), _section >= 0 ? _section : _diagram,
                    new TimelineTextData { Text = Trimmed(token.Start, token.End) });
                Extend(_section, Trimmed(token.Start, token.End).End);
                break;
            case Kind.Event: {
                SourceSpan text = Trimmed(token.Start + 2, token.End);
                if (_period < 0) {
                    Fail(DiagnosticCode.InvalidEvent);
                    return;
                }
                if (!text.IsEmpty)
                    _document.AddRow(SyntaxKind.TimelineEvent, text, _period);
                Extend(_period, text.End);
                Extend(_section, text.End);
                break;
            }
            case Kind.Title:
                Add(SyntaxKind.Title, Trimmed(token.Start, token.End), _diagram, new PreambleData { Value = Trimmed(token.Start + 6, token.End) });
                break;
            case Kind.Section:
                _section = Add(SyntaxKind.TimelineSection, Trimmed(token.Start, token.End), _diagram,
                    new TimelineTextData { Text = Trimmed(token.Start + 8, token.End) });
                break;
            case Kind.AccTitle or Kind.AccDescr:
                Advance();
                // Only at the end of the text: the blanks after the `:` take every line break.
                if (_token.Kind != Kind.AccValue) {
                    // Mermaid wants text at the end of the text, before the line breaks that end it.
                    Fail(DiagnosticCode.UnexpectedToken, new SourceSpan(_source.TrimEnd("\r\n").Length, 0));
                    return;
                }
                Preamble.AddAccessible(_document, token.Kind == Kind.AccTitle, Span(token).Start, Span(_token).End, Trimmed(_token.Start, _token.End), false);
                break;
            case Kind.AccDescrMultiline: {
                Advance();
                Token value = _token;
                if (value.Kind == Kind.AccDescrMultilineValue)
                    Advance();
                if (_token.Kind != Kind.AccDescrMultilineEnd) {
                    Fail(DiagnosticCode.UnclosedBlock, Span(token));
                    return;
                }
                if (value.Kind == Kind.AccDescrMultilineValue)
                    Preamble.AddAccessible(_document, false, Span(token).Start, Span(_token).End, Trimmed(value.Start, value.End), true);
                break;
            }
            default:
                Fail(token.Kind == Kind.Invalid ? DiagnosticCode.InvalidEvent : DiagnosticCode.UnexpectedToken);
                return;
        }
        Advance();
    }

    private readonly void Extend(int row, int end) {
        if (row < 0)
            return;
        ref SyntaxRow target = ref _document.Row(row);
        target.Span = SourceSpan.FromBounds(target.Span.Start, Math.Max(target.Span.End, end));
    }
}
