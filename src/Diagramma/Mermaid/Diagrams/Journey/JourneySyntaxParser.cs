using System.Text;
using Diagramma.Text;

namespace Diagramma.Mermaid.Diagrams.Journey;

/// <summary>
/// User journey parser: Mermaid 13's journey lexer (the start conditions and rule order of v12's <c>journey.jison</c>) over the
/// <see cref="JisonText"/> view, and its statement grammar, in which statements need no separator. A malformed statement reports
/// one diagnostic and parsing resumes at the next line. Allocation-free once the document's tables are warm.
/// </summary>
internal ref struct JourneySyntaxParser {
    private enum Kind : byte {
        Journey, Title, AccTitle, AccDescr, AccValue, AccDescrMultiline, AccDescrMultilineValue, AccDescrMultilineEnd, Section, TaskName,
        TaskData, Colon, Invalid, Newline,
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
    /// <summary>Not in <c>[^#\n;]</c>.</summary>
    private static readonly SearchValues<char> s_lineStops = SearchValues.Create("#\n;");
    /// <summary>Not in <c>[^#:\n;]</c>.</summary>
    private static readonly SearchValues<char> s_nameStops = SearchValues.Create("#:\n;");
    private static readonly SearchValues<char> s_decimal = SearchValues.Create("0123456789+-.eE");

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

    private JourneySyntaxParser(MermaidDocument document, JisonText jison) {
        _source = document.SourceText;
        _document = document;
        _jison = jison;
        _text = jison.Text.AsSpan(0, jison.Length);
        _n = jison.Length;
        _diagram = -1;
        _section = -1;
    }

    internal static void Parse(MermaidDocument document) {
        JisonText jison = JisonText.Build(document, v12Directives: false);
        try {
            var parser = new JourneySyntaxParser(document, jison);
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

    /// <summary>INITIAL: journey.jison's rules in order.</summary>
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
            'j' when Literal("journey", p) && !IsWord(At(p + 7)) => Emit(Kind.Journey, p, p + 7),
            't' => Line("title", Kind.Title, s_lineStops),
            'a' => Acc(),
            's' => Line("section", Kind.Section, s_nameStops),
            _ => s_none,
        };
        if (keyword.Kind != Kind.None)
            return keyword;
        if (c == ':') {
            int end = Until(s_lineStops, p + 1);
            return end > p + 1 ? Emit(Kind.TaskData, p, end) : Emit(Kind.Colon, p, p + 1);
        }
        return c == ';' ? Emit(Kind.Invalid, p, p + 1) : Emit(Kind.TaskName, p, Until(s_nameStops, p));
    }

    /// <summary><c>title\s[^#\n;]+</c> and <c>section\s[^#:\n;]+</c>: one blank, which may be a line break, then the text.</summary>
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
        _diagram = Add(SyntaxKind.JourneyDiagram, SourceSpan.FromBounds(Span(_token).Start, _source.Length), 0, new JourneyDiagramData { Keyword = Span(_token) });
        SourceSpan glued = default;
        if (_token.Kind == Kind.Journey) {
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
            case Kind.TaskName:
                Task();
                return;
            case Kind.Title:
                Add(SyntaxKind.Title, Trimmed(token.Start, token.End), _diagram,
                    new PreambleData { Value = Trimmed(token.Start + 6, token.End) });
                break;
            case Kind.Section:
                _section = Add(SyntaxKind.JourneySection, Trimmed(token.Start, token.End), _diagram,
                    new JourneyTextData { Keyword = Span(token.Start, token.Start + 7), Text = Trimmed(token.Start + 8, token.End) });
                Advance();
                // A section name cannot hold `:`.
                if (_token.Kind is Kind.TaskData or Kind.Colon)
                    Fail(DiagnosticCode.InvalidSection);
                return;
            case Kind.AccTitle or Kind.AccDescr:
                Advance();
                // Only at the end of the text: the blanks after the `:` take every line break.
                if (_token.Kind != Kind.AccValue) {
                    Fail(DiagnosticCode.UnexpectedToken, Span(token));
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
                Fail(token.Kind is Kind.TaskData or Kind.Colon ? DiagnosticCode.InvalidTask : DiagnosticCode.UnexpectedToken);
                return;
        }
        Advance();
    }

    /// <summary><c>taskName taskData</c>: the score, then the people up to the next colon; the rest of the line is dropped.</summary>
    private void Task() {
        Token name = _token;
        Advance();
        if (_token.Kind != Kind.TaskData) {
            // Mermaid reports at the token that did not fit: a colon with no score, or what ends the line.
            SourceSpan written = Trimmed(name.Start, _token.Kind == Kind.Colon ? _token.End : name.End);
            int failAt = Math.Max(Span(_token).Start, written.Start);
            Fail(_token.Kind == Kind.Colon ? DiagnosticCode.InvalidValue : DiagnosticCode.InvalidTask, SourceSpan.FromBounds(failAt, Math.Max(failAt, written.End)));
            return;
        }
        int at = _token.Start + 1, end = _token.End;
        int colon = _text[at..end].IndexOf(':') is var first and >= 0 ? at + first : end;
        // Mermaid reads a score with `%%` after it as NaN; Diagramma keeps the score and drops the comment. In the people's part a
        // `%%` is text, as Mermaid reads it.
        int scoreEnd = _text[at..colon].IndexOf("%%") is var comment and >= 0 ? at + comment : colon;
        SourceSpan score = Trimmed(at, scoreEnd);
        SourceSpan actors = default;
        int people = colon + 1, peopleEnd = end;
        if (people < end) {
            if (_text[people..end].IndexOf(':') is var second and >= 0)
                peopleEnd = people + second;
            actors = Trimmed(people, peopleEnd);
        }
        double value = Number(_text[at..scoreEnd]);
        // Mermaid 13's JOURNEY_SCORE (layout.ts badScore), at each task.
        if (double.IsNaN(value))
            _document.Report(DiagnosticSeverity.Warning, score, DiagnosticCode.InvalidValue);
        else if (value is < 0 or > 5)
            _document.Report(DiagnosticSeverity.Warning, score, DiagnosticCode.InvalidValue, "A journey score is drawn from 0 to 5; this one is drawn at the nearest end.", default);
        SourceSpan span = SourceLines.Trim(_source, Span(name).Start, Span(at - 1, end).End);
        int task = Add(SyntaxKind.JourneyTask, span, _section >= 0 ? _section : _diagram, new JourneyTaskData {
            Name = Trimmed(name.Start, name.End),
            Score = score,
            Actors = actors,
            Value = value,
        });
        if (_section >= 0) {
            ref SyntaxRow section = ref _document.Row(_section);
            section.Span = SourceSpan.FromBounds(section.Span.Start, span.End);
        }
        while (people < peopleEnd) {
            int stop = _text[people..peopleEnd].IndexOf(',') is var comma and >= 0 ? people + comma : peopleEnd;
            SourceSpan actor = Trimmed(people, stop);
            if (!actor.IsEmpty)
                _document.AddRow(SyntaxKind.JourneyActor, actor, task);
            people = stop + 1;
        }
        Advance();
    }

    /// <summary>JavaScript's <c>Number(text)</c>: blank text is 0, and anything that is no number is NaN.</summary>
    private static double Number(ReadOnlySpan<char> text) {
        while (!text.IsEmpty && JavaScriptWhitespace.IsSpace(text[0]))
            text = text[1..];
        while (!text.IsEmpty && JavaScriptWhitespace.IsSpace(text[^1]))
            text = text[..^1];
        return text switch {
            [] => 0,
            ['0', 'x' or 'X', _, ..] => Digits(text[2..], 16),
            ['0', 'o' or 'O', _, ..] => Digits(text[2..], 8),
            ['0', 'b' or 'B', _, ..] => Digits(text[2..], 2),
            "Infinity" or "+Infinity" => double.PositiveInfinity,
            "-Infinity" => double.NegativeInfinity,
            _ when !text.ContainsAnyExcept(s_decimal) && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) => value,
            _ => double.NaN,
        };

        static double Digits(ReadOnlySpan<char> digits, int radix) {
            double value = 0;
            foreach (char c in digits) {
                if (!char.IsAsciiHexDigit(c) || (char.IsAsciiDigit(c) ? c - '0' : (c | 0x20) - 'a' + 10) is var digit && digit >= radix)
                    return double.NaN;
                value = (value * radix) + digit;
            }
            return value;
        }
    }
}
