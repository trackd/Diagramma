namespace Diagramma.Mermaid.Diagrams.Quadrant;

/// <summary>
/// Token parser for quadrant charts, following Mermaid 13, which runs v12's <c>quadrant.jison</c> lexer rules as they are over the
/// text v12's lexer saw (<see cref="JisonText"/>), then reads its LALR grammar:
/// <code>
/// start := { eol | SPACE } QUADRANT { { SPACE } [ statement ] eol }
/// statement := 'title' rest | accTitle | accDescr | ('x-axis' | 'y-axis') text [ '-->' [ text ] ] | 'quadrant-N' text
///            | 'classDef' SPACE name SPACE styles | text [ ':::' class ] ': [' x ',' y ']' [ styles ]
/// text := (word | string | md-string) { word | SPACE | '-' }      styles := style { ',' style }
/// </code>
/// Keywords are case-insensitive, and a coordinate is <c>1</c> or <c>0</c> with an optional fraction. Styles are checked as v12's
/// <c>parseStyles</c> checked them. A malformed statement reports one diagnostic and parsing resumes at the next line break or
/// <c>;</c>. Allocation-free once the pools and the document's tables are warm.
/// </summary>
internal ref struct QuadrantSyntaxParser {
    private enum Kind : byte {
        Comment, Newline, Title, TitleValue, AccTitle, AccTitleValue, AccDescr, AccDescrValue, AccDescrMultiline, AccDescrMultilineEnd,
        AccDescrMultilineValue, XAxis, YAxis, Delimiter, Quadrant1, Quadrant2, Quadrant3, Quadrant4, ClassDef, MdStringStart, MdStr,
        MdStringEnd, StringStart, StringEnd, Str, ClassMarker, ClassName, PointStart, PointX, PointEnd, PointComma, PointY, Quadrant,
        Alpha, UnicodeText, Colon, Plus, Comma, Equals, Mult, Brkt, Underscore, Dot, Amp, Minus, Num, Space, Semi, Punctuation, Eof,
        Error, End,
    }

    private enum State : byte { Initial, Title, AccTitle, AccDescr, AccDescrMultiline, MdString, String, ClassName, PointStart, PointX, PointY }

    private enum Action : byte { None, Begin, Pop, PopBegin }

    private readonly record struct Token(Kind Kind, int Start, int End);

    /// <summary>One jison rule's token, action and the state it begins; index = the rule's number.</summary>
    private static ReadOnlySpan<byte> RuleKinds => [
        (byte)Kind.Comment, (byte)Kind.Comment, (byte)Kind.Newline, (byte)Kind.Comment, (byte)Kind.Title, (byte)Kind.TitleValue,
        (byte)Kind.AccTitle, (byte)Kind.AccTitleValue, (byte)Kind.AccDescr, (byte)Kind.AccDescrValue, (byte)Kind.AccDescrMultiline,
        (byte)Kind.AccDescrMultilineEnd, (byte)Kind.AccDescrMultilineValue, (byte)Kind.XAxis, (byte)Kind.YAxis, (byte)Kind.Delimiter,
        (byte)Kind.Quadrant1, (byte)Kind.Quadrant2, (byte)Kind.Quadrant3, (byte)Kind.Quadrant4, (byte)Kind.ClassDef, (byte)Kind.MdStringStart,
        (byte)Kind.MdStr, (byte)Kind.MdStringEnd, (byte)Kind.StringStart, (byte)Kind.StringEnd, (byte)Kind.Str, (byte)Kind.ClassMarker,
        (byte)Kind.ClassName, (byte)Kind.PointStart, (byte)Kind.PointX, (byte)Kind.PointEnd, (byte)Kind.PointComma, (byte)Kind.PointY,
        (byte)Kind.Quadrant, (byte)Kind.Alpha, (byte)Kind.UnicodeText, (byte)Kind.Colon, (byte)Kind.Plus, (byte)Kind.Comma, (byte)Kind.Equals,
        (byte)Kind.Equals, (byte)Kind.Mult, (byte)Kind.Brkt, (byte)Kind.Underscore, (byte)Kind.Dot, (byte)Kind.Amp, (byte)Kind.Minus,
        (byte)Kind.Num, (byte)Kind.Space, (byte)Kind.Semi, (byte)Kind.Punctuation, (byte)Kind.Eof,
    ];

    private static ReadOnlySpan<byte> RuleActions => [
        0, 0, 0, 0, 1, 2, 1, 2, 1, 2, 1, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 2, 1, 2, 0, 1, 2, 1, 1, 2, 3, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0,
    ];

    private static ReadOnlySpan<byte> RuleTargets => [
        0, 0, 0, 0, (byte)State.Title, 0, (byte)State.AccTitle, 0, (byte)State.AccDescr, 0, (byte)State.AccDescrMultiline, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, (byte)State.MdString, 0, 0, (byte)State.String, 0, 0, (byte)State.ClassName, 0, (byte)State.PointStart, (byte)State.PointX,
        0, (byte)State.PointY, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
    ];

    private static ReadOnlySpan<byte> InitialRules => [
        0, 1, 2, 3, 4, 6, 8, 10, 13, 14, 15, 16, 17, 18, 19, 20, 21, 24, 27, 29, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46, 47, 48, 49,
        50, 51, 52,
    ];

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private readonly JisonText _view;
    private readonly char[] _text;
    private readonly int _length;
    private PooledBuffer<Token> _tokens;
    private PooledBuffer<State> _stack;
    private int _i, _last, _diagram;
    // The last run of blanks, spaces and dashes measured, so a rule that starts with one fails at once inside it.
    private int _blanksFrom = -1, _blanksTo = -1, _spacesFrom = -1, _spacesTo = -1, _dashesFrom = -1, _dashesTo = -1;

    private QuadrantSyntaxParser(MermaidDocument document) {
        _source = document.SourceText;
        _document = document;
        _view = JisonText.Build(document, v12Directives: false);
        (_text, _length) = (_view.Text, _view.Length);
        _diagram = -1;
    }

    internal static void Parse(MermaidDocument document) {
        var parser = new QuadrantSyntaxParser(document);
        try {
            parser.Lex();
            parser.Run();
        }
        finally {
            parser.Release();
        }
    }

    private void Release() {
        _view.Release();
        _tokens.Release();
        _stack.Release();
    }

    // ---- lexer ----------------------------------------------------------------------------------------------------------

    /// <summary>Every token, as v12's jison lexer took them: the first rule of the current start condition that matches wins.</summary>
    private void Lex() {
        int n = _length;
        State state = State.Initial;
        for (int p = 0, done = 0; done == 0;) {
            if (p >= n)
                done = 1;
            int rule = Step(state, p, out int end);
            if (rule >= 0) {
                switch ((Action)RuleActions[rule]) {
                    case Action.Begin:
                        _stack.Add(state);
                        state = (State)RuleTargets[rule];
                        break;
                    case Action.Pop:
                        state = Pop();
                        break;
                    case Action.PopBegin:
                        _stack.Add(Pop());
                        state = (State)RuleTargets[rule];
                        break;
                }
                _tokens.Add(new Token((Kind)RuleKinds[rule], p, end));
                p = end;
            }
            else if (p < n) {
                // Where jison throws: one error token (zero-width before a line break), then the initial state.
                end = _text[p] == '\n' ? p : p + (char.IsHighSurrogate(_text[p]) && p + 1 < n ? 2 : 1);
                _tokens.Add(new Token(Kind.Error, p, end));
                _stack.Clear();
                state = State.Initial;
                p = end;
            }
        }
    }

    private State Pop() {
        if (_stack.Count == 0)
            return State.Initial;
        State state = _stack[_stack.Count - 1];
        _stack.RemoveLast();
        return state;
    }

    private int Step(State state, int p, out int end) {
        ReadOnlySpan<byte> rules = state switch {
            State.Title => [5],
            State.AccTitle => [7],
            State.AccDescr => [9],
            State.AccDescrMultiline => [11, 12],
            State.MdString => [22, 23],
            State.String => [25, 26],
            State.ClassName => [28],
            State.PointStart => [30, 31],
            State.PointX => [32],
            State.PointY => [33],
            _ => InitialRules,
        };
        foreach (byte rule in rules) {
            end = Match(rule, p);
            if (end >= 0)
                return rule;
        }
        end = -1;
        return -1;
    }

    private readonly char At(int p) => p < _length ? _text[p] : '\0';

    /// <summary>Where rule <paramref name="rule"/> matching at <paramref name="p"/> ends, or -1.</summary>
    private int Match(int rule, int p) {
        int n = _length;
        char c = At(p);
        return rule switch {
            0 => c == '%' && At(p + 1) == '%' && At(p + 2) != '{' ? LineEnd(p + 2) : -1,
            1 => p < n && c != '}' && At(p + 1) == '%' && At(p + 2) == '%' ? LineEnd(p + 3) : -1,
            2 => While(p, Class.Newline),
            3 => c == '%' && At(p + 1) == '%' ? LineEnd(p + 2) : -1,
            4 => Keyword(p, "title"),
            5 or 7 or 9 => LineEnd(p),
            6 => Then(p, "acctitle", ':'),
            8 => Then(p, "accdescr", ':'),
            10 => Then(p, "accdescr", '{'),
            11 => p < n && c == '}' ? p + 1 : -1,
            12 => Until(p, '}'),
            13 => Padded(p, "x-axis"),
            14 => Padded(p, "y-axis"),
            15 => Delimiter(p),
            16 => Padded(p, "quadrant-1"),
            17 => Padded(p, "quadrant-2"),
            18 => Padded(p, "quadrant-3"),
            19 => Padded(p, "quadrant-4"),
            20 => Keyword(p, "classdef"),
            21 => c == '"' && At(p + 1) == '`' ? p + 2 : -1,
            22 => While(p, Class.MdText),
            23 => c == '`' && At(p + 1) == '"' ? p + 2 : -1,
            24 or 25 => p < n && c == '"' ? p + 1 : -1,
            26 => Until(p, '"'),
            27 => c == ':' && At(p + 1) == ':' && At(p + 2) == ':' ? p + 3 : -1,
            28 => While(p, Class.Word),
            29 => PointStart(p),
            30 or 33 => Coordinate(p),
            31 => At(Blanks(p)) == ']' && Blanks(p) < n ? Spaces(Blanks(p) + 1) : -1,
            32 => At(Blanks(p)) == ',' && Blanks(p) < n ? Blanks(Blanks(p) + 1) : -1,
            34 => Padded(p, "quadrantchart"),
            35 => While(p, Class.Letter),
            36 => While(p, Class.NonAscii),
            48 => While(p, Class.Digit),
            49 => p < n && JavaScriptWhitespace.IsSpace(c) ? p + 1 : -1,
            51 => p < n && c is '!' or '"' or '#' or '$' or '%' or '&' or '\'' or '*' or '+' or ',' or '-' or '.' or '`' or '?' or '\\' or '_' or '/'
                ? p + 1 : -1,
            52 => p == n ? p : -1,
            _ => p < n && c == rule switch {
                37 => ':',
                38 => '+',
                39 => ',',
                40 or 41 => '=',
                42 => '*',
                43 => '#',
                44 => '_',
                45 => '.',
                46 => '&',
                47 => '-',
                _ => ';',
            } ? p + 1 : -1,
        };
    }

    private readonly int LineEnd(int p) => _text.AsSpan(p, _length - p).IndexOf('\n') is var e and >= 0 ? p + e : _length;

    private readonly int Until(int p, char c) => _text.AsSpan(p, _length - p).IndexOf(c) is var e and >= 0 ? p + e : _length;

    private enum Class : byte { Newline, Letter, Digit, Word, NonAscii, MdText }

    /// <summary>The end of a non-empty run of characters of <paramref name="kind"/> from <paramref name="p"/>, or -1.</summary>
    private readonly int While(int p, Class kind) {
        int e = p;
        while (e < _length && kind switch {
            Class.Newline => _text[e] is '\n' or '\r',
            Class.Letter => char.IsAsciiLetter(_text[e]),
            Class.Digit => char.IsAsciiDigit(_text[e]),
            Class.Word => char.IsAsciiLetterOrDigit(_text[e]) || _text[e] == '_',
            Class.NonAscii => _text[e] > '\x7f',
            _ => _text[e] is not ('`' or '"'),
        }) {
            e++;
        }

        return e > p ? e : -1;
    }

    /// <summary>The end of the run of <c>\s</c> from <paramref name="p"/>.</summary>
    private int Blanks(int p) {
        if (p < _blanksFrom || p > _blanksTo) {
            int e = p;
            while (e < _length && JavaScriptWhitespace.IsSpace(_text[e]))
                e++;
            (_blanksFrom, _blanksTo) = (p, e);
        }
        return _blanksTo;
    }

    /// <summary>The end of the run of U+0020 from <paramref name="p"/>.</summary>
    private int Spaces(int p) {
        if (p < _spacesFrom || p > _spacesTo) {
            int e = p;
            while (e < _length && _text[e] == ' ')
                e++;
            (_spacesFrom, _spacesTo) = (p, e);
        }
        return _spacesTo;
    }

    /// <summary>A case-insensitive literal (ASCII letters fold).</summary>
    private readonly int Literal(int p, string word) =>
        p + word.Length <= _length && _text.AsSpan(p, word.Length).Equals(word, StringComparison.OrdinalIgnoreCase) ? p + word.Length : -1;

    /// <summary>A literal with jison's trailing <c>\b</c>.</summary>
    private readonly int Keyword(int p, string word) =>
        Literal(p, word) is var e and >= 0 && !(char.IsAsciiLetterOrDigit(At(e)) || At(e) == '_') ? e : -1;

    /// <summary><c>" "*word" "*</c>.</summary>
    private int Padded(int p, string word) => Literal(Spaces(p), word) is var e and >= 0 ? Spaces(e) : -1;

    /// <summary><c>word\s*c\s*</c>.</summary>
    private int Then(int p, string word, char c) {
        int e = Literal(p, word);
        if (e < 0)
            return -1;
        e = Blanks(e);
        return e < _length && _text[e] == c ? Blanks(e + 1) : -1;
    }

    /// <summary><c>" "*\-\-+\>" "*</c>.</summary>
    private int Delimiter(int p) {
        int s = Spaces(p);
        if (s < _dashesFrom || s > _dashesTo) {
            int e = s;
            while (e < _length && _text[e] == '-')
                e++;
            (_dashesFrom, _dashesTo) = (s, e);
        }
        int dashes = _dashesTo;
        return dashes - s >= 2 && At(dashes) == '>' && dashes < _length ? Spaces(dashes + 1) : -1;
    }

    /// <summary><c>\s*\:\s*\[\s*</c>.</summary>
    private int PointStart(int p) {
        int colon = Blanks(p);
        if (colon >= _length || _text[colon] != ':')
            return -1;
        int open = Blanks(colon + 1);
        return open < _length && _text[open] == '[' ? Blanks(open + 1) : -1;
    }

    /// <summary><c>(1)|(0(.\d+)?)</c>, where <c>.</c> is any character but a line terminator.</summary>
    private readonly int Coordinate(int p) {
        char c = At(p);
        if (p >= _length || c is not ('0' or '1'))
            return -1;
        if (c == '1' || p + 2 >= _length || At(p + 1) is '\n' or '\r' or '\u2028' or '\u2029' || !char.IsAsciiDigit(At(p + 2)))
            return p + 1;
        int e = p + 3;
        while (e < _length && char.IsAsciiDigit(_text[e]))
            e++;
        return e;
    }

    // ---- parser ---------------------------------------------------------------------------------------------------------

    /// <summary>What jison matched without returning a token, and comments: the parser skips them.</summary>
    private static bool IsTrivia(Kind kind) => kind is Kind.Comment or Kind.StringStart or Kind.StringEnd or Kind.MdStringStart
        or Kind.MdStringEnd or Kind.AccDescrMultiline or Kind.AccDescrMultilineEnd or Kind.ClassMarker or Kind.PointComma or Kind.PointEnd;

    private static bool IsEol(Kind kind) => kind is Kind.Newline or Kind.Semi or Kind.Eof or Kind.End;

    /// <summary>jison's <c>alphaNumToken</c>: what unquoted text starts with.</summary>
    private static bool IsTextStart(Kind kind) => kind is Kind.Punctuation or Kind.Amp or Kind.Num or Kind.Alpha or Kind.Comma or Kind.Plus
        or Kind.Equals or Kind.Mult or Kind.Dot or Kind.Brkt or Kind.Underscore or Kind.UnicodeText;

    private static bool IsLabelStart(Kind kind) => IsTextStart(kind) || kind is Kind.Str or Kind.MdStr;

    /// <summary>jison's <c>textNoTagsToken</c>: what text goes on with.</summary>
    private static bool IsTextMore(Kind kind) => IsTextStart(kind) || kind is Kind.Space or Kind.Minus;

    /// <summary>jison's <c>idStringToken</c>, less its dead terminals: a <c>classDef</c> name.</summary>
    private static bool IsClassName(Kind kind) => kind is Kind.Alpha or Kind.Num or Kind.Minus or Kind.Comma or Kind.Colon or Kind.Amp
        or Kind.Brkt or Kind.Mult or Kind.UnicodeText;

    /// <summary>jison's <c>styleComponent</c>, less its dead terminals.</summary>
    private static bool IsStylePart(Kind kind) => kind is Kind.Alpha or Kind.Num or Kind.Colon or Kind.Space or Kind.Brkt or Kind.Minus;

    /// <summary>The next token the grammar reads, from index <see cref="_i"/> on.</summary>
    private int Next() {
        while (_i < _tokens.Count && IsTrivia(_tokens[_i].Kind))
            _i++;
        return _i;
    }

    private Kind Peek() => Next() < _tokens.Count ? _tokens[_i].Kind : Kind.End;

    private Token Take() {
        Next();
        if (_i >= _tokens.Count)
            return new Token(Kind.End, _length, _length);
        _last = _i;
        return _tokens[_i++];
    }

    /// <summary>The token at the cursor, or the end.</summary>
    private Token Current() => Next() < _tokens.Count ? _tokens[_i] : new Token(Kind.End, _length - 1, _length - 1);

    /// <summary>The kind of the token after raw index <paramref name="at"/>, comments skipped.</summary>
    private readonly Kind KindAfter(int at) {
        int j = at + 1;
        while (j < _tokens.Count && _tokens[j].Kind == Kind.Comment)
            j++;
        return j < _tokens.Count ? _tokens[j].Kind : Kind.End;
    }

    private readonly SourceSpan Span(int start, int end) => _view.Span(start, end, _source.Length);

    private readonly SourceSpan Span(Token token) => Span(token.Start, token.End);

    private readonly SourceSpan Trimmed(int start, int end) {
        SourceSpan span = Span(start, end);
        return SourceLines.Trim(_source, span.Start, span.End);
    }

    /// <summary>
    /// The source range of raw tokens <paramref name="first"/>..<paramref name="last"/>, with the opening quote before the first and
    /// the closing quote or <c>]</c> after the last, blanks trimmed.
    /// </summary>
    private readonly SourceSpan Outer(int first, int last) {
        if (first > 0 && _tokens[first - 1].Kind is Kind.StringStart or Kind.MdStringStart or Kind.AccDescrMultiline)
            first--;
        if (last + 1 < _tokens.Count && _tokens[last + 1].Kind is Kind.StringEnd or Kind.MdStringEnd or Kind.AccDescrMultilineEnd or Kind.PointEnd)
            last++;
        return Trimmed(_tokens[first].Start, _tokens[last].End);
    }

    private readonly int Add<T>(SyntaxKind kind, SourceSpan span, int parent, in T data) where T : struct =>
        _document.AddRow(kind, span, parent, _document.Table<T>().Items.Add(data));

    /// <summary>Reports the first error of a statement at <paramref name="at"/>, then skips to its end.</summary>
    private void Fail(Token at, DiagnosticCode code) {
        SourceSpan span = Span(at);
        // Mermaid's token starts after the blanks a token here takes before it (` --> `, ` x-axis`), unless it is all blanks.
        SourceSpan trimmed = SourceLines.Trim(_source, span.Start, span.End);
        if (!trimmed.IsEmpty)
            span = SourceSpan.FromBounds(trimmed.Start, span.End);
        _document.Error(span.IsEmpty && span.Start < _source.Length ? new SourceSpan(span.Start, 1) : span, code);
        Skip();
    }

    /// <summary>Skips to the end of the statement.</summary>
    private void Skip() {
        while (_i < _tokens.Count && !IsEol(_tokens[_i].Kind))
            _i++;
    }

    private void Run() {
        // `{ eol | SPACE } QUADRANT`: the pipeline has found the header; text before it is one error.
        while (Peek() is var kind && (kind == Kind.Space || (IsEol(kind) && kind != Kind.End)))
            _i++;
        if (Peek() != Kind.Quadrant) {
            Token at = Current();
            while (_i < _tokens.Count && _tokens[_i].Kind != Kind.Quadrant)
                _i++;
            if (_i == _tokens.Count) {
                _document.Error(default, DiagnosticCode.ExpectedHeader);
                return;
            }
            _document.Error(Span(at), DiagnosticCode.UnexpectedToken);
        }
        Token header = Take();
        SourceSpan keyword = Trimmed(header.Start, header.End);
        _diagram = Add(SyntaxKind.QuadrantDiagram, SourceSpan.FromBounds(keyword.Start, _source.Length), 0, new QuadrantDiagramData { Keyword = keyword });
        while (Peek() is var kind && kind != Kind.End) {
            if (kind == Kind.Space || IsEol(kind)) {
                _i++;
                continue;
            }
            Statement(kind);
        }
    }

    /// <summary>The end of a statement: a line break, <c>;</c> or the end-of-text token (the lexer's last step may write none).</summary>
    private bool End(DiagnosticCode code) {
        if (Peek() is var kind && kind != Kind.End && IsEol(kind))
            return true;
        Fail(Current(), code);
        return false;
    }

    /// <summary>Takes a token of <paramref name="kind"/>, or reports what is there.</summary>
    private bool Expect(Kind kind, DiagnosticCode code, out Token token) {
        token = default;
        if (Peek() == kind) {
            token = Take();
            return true;
        }
        Fail(Current(), code);
        return false;
    }

    private void Statement(Kind kind) {
        int first = Next();
        switch (kind) {
            case Kind.Title or Kind.AccTitle or Kind.AccDescr: {
                Take();
                Token value = Take();
                SourceSpan text = Trimmed(value.Start, value.End);
                if (!End(DiagnosticCode.UnexpectedToken))
                    return;
                if (kind == Kind.Title)
                    Add(SyntaxKind.Title, Outer(first, _last), _diagram, new PreambleData { Value = text });
                else
                    Preamble.AddAccessible(_document, kind == Kind.AccTitle, Span(_tokens[first]).Start, Span(value).End, text, false);
                return;
            }
            case Kind.AccDescrMultilineValue: {
                Token value = Take();
                if (KindAfter(first) != Kind.AccDescrMultilineEnd) {
                    _document.Error(Outer(first, first), DiagnosticCode.UnclosedBlock);
                    Skip();
                    return;
                }
                if (End(DiagnosticCode.UnexpectedToken))
                    Preamble.AddAccessible(_document, false, Span(value).Start, Span(value).End, Trimmed(value.Start, value.End), true);
                return;
            }
            case Kind.XAxis or Kind.YAxis:
                Axis(first, kind == Kind.XAxis);
                return;
            case Kind.Quadrant1 or Kind.Quadrant2 or Kind.Quadrant3 or Kind.Quadrant4: {
                Take();
                if (!Text(out SourceSpan text, DiagnosticCode.UnexpectedToken) || !End(DiagnosticCode.UnexpectedToken))
                    return;
                Add(SyntaxKind.QuadrantLabel, Outer(first, _last), _diagram, new QuadrantLabelData { Index = (byte)(kind - Kind.Quadrant1 + 1), Text = text });
                return;
            }
            case Kind.ClassDef:
                ClassDef(first);
                return;
            default:
                if (IsLabelStart(kind))
                    Point(first);
                else
                    Fail(_tokens[first], DiagnosticCode.UnexpectedToken);
                return;
        }
    }

    /// <summary>jison's <c>text</c>: a word, a string or a markdown string, then words, blanks and <c>-</c>; its range with its quotes.</summary>
    private bool Text(out SourceSpan text, DiagnosticCode code) {
        text = default;
        Kind kind = Peek();
        if (!IsLabelStart(kind)) {
            Fail(Current(), code);
            return false;
        }
        int first = _i;
        if (kind is Kind.Str or Kind.MdStr && KindAfter(first) != (kind == Kind.Str ? Kind.StringEnd : Kind.MdStringEnd)) {
            Token quote = first > 0 ? _tokens[first - 1] : _tokens[first];
            _document.Error(Span(quote), DiagnosticCode.UnterminatedString);
            Skip();
            return false;
        }
        Take();
        while (IsTextMore(Peek()))
            Take();
        text = Outer(first, _last);
        // What jison matched between two of the text's tokens without returning one (`a accDescr {} b`) is not in the label.
        for (int j = first + 1; j < _last; j++) {
            if (IsTrivia(_tokens[j].Kind))
                TextGaps.Add(_document, text, Span(_tokens[j]));
        }

        return true;
    }

    /// <summary><c>x-axis text [--> [text]]</c>.</summary>
    private void Axis(int first, bool x) {
        Take();
        var data = new QuadrantAxisData { Axis = x ? QuadrantAxisKind.X : QuadrantAxisKind.Y };
        if (!Text(out data.Low, DiagnosticCode.InvalidAxis))
            return;
        if (Peek() == Kind.Delimiter) {
            Token arrow = Take();
            data.Arrow = Trimmed(arrow.Start, arrow.End);
            if (IsLabelStart(Peek()) && !Text(out data.High, DiagnosticCode.InvalidAxis))
                return;
        }
        if (End(DiagnosticCode.InvalidAxis))
            Add(SyntaxKind.QuadrantAxis, Outer(first, _last), _diagram, data);
    }

    /// <summary><c>text [:::class] : [x, y] [styles]</c>.</summary>
    private void Point(int first) {
        var data = new QuadrantPointData();
        if (!Text(out data.Name, DiagnosticCode.InvalidPoint))
            return;
        if (Peek() == Kind.ClassName) {
            Token name = Take();
            data.Class = Trimmed(name.Start, name.End);
        }
        if (!Expect(Kind.PointStart, DiagnosticCode.InvalidPoint, out _) || !Expect(Kind.PointX, DiagnosticCode.InvalidValue, out Token x))
            return;
        // A coordinate cut short (`1.5`) is a bad value; anything else between the two is a bad point.
        bool value = KindAfter(_last) == Kind.PointComma || (Current() is { Kind: Kind.Error } error && (char.IsAsciiDigit(_text[error.Start]) || _text[error.Start] == '.'));
        if (!Expect(Kind.PointY, value ? DiagnosticCode.InvalidValue : DiagnosticCode.InvalidPoint, out Token y))
            return;
        (data.XText, data.YText) = (Span(x), Span(y));
        // The values as Mermaid reads them: `0x5` is 5 and `0a5` NaN; layout leaves out a point outside the chart.
        (data.X, data.Y) = (Coordinate(x), Coordinate(y));
        int styles = -1;
        if (IsStylePart(Peek())) {
            styles = _i;
            if (!Styles())
                return;
        }
        if (!End(DiagnosticCode.InvalidPoint))
            return;
        int row = Add(SyntaxKind.QuadrantPoint, Outer(first, _last), _diagram, data);
        if (!data.Class.IsEmpty)
            StyleStatements.ClassRef(_document, data.Class, row);
        if (styles >= 0)
            StyleStatements.Declarations(_document, Span(_tokens[styles]).Start, Span(_tokens[_last]).End, row, css: false);
    }

    /// <summary>
    /// A coordinate's value as JavaScript's <c>Number</c> reads it: <c>0.25</c>, but the lexer's <c>.</c> takes any character, so
    /// <c>0x5</c>, <c>0b1</c>, <c>0o7</c> and <c>0e5</c> are numbers too, and anything else is NaN.
    /// </summary>
    private readonly double Coordinate(Token token) {
        ReadOnlySpan<char> text = _text.AsSpan(token.Start, token.End - token.Start);
        if (text.Length < 3)
            return text[0] - '0';
        if (text[1] == '.')
            return double.Parse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        ReadOnlySpan<char> digits = text[2..];
        return (text[1] | 0x20) switch {
            'x' => Radix(digits, 16),
            'b' => Radix(digits, 2),
            'o' => Radix(digits, 8),
            'e' => 0,
            _ => double.NaN,
        };

        static double Radix(ReadOnlySpan<char> digits, int radix) {
            double value = 0;
            foreach (char c in digits) {
                if (c - '0' >= radix)
                    return double.NaN;
                value = (value * radix) + (c - '0');
            }
            return value;
        }
    }

    /// <summary><c>classDef SPACE name SPACE styles</c>.</summary>
    private void ClassDef(int first) {
        Take();
        if (Peek() != Kind.Space || Take().Kind != Kind.Space || !IsClassName(Peek())) {
            Unfinished();
            return;
        }
        int name = _i;
        while (IsClassName(Peek()))
            Take();
        SourceSpan names = Trimmed(_tokens[name].Start, _tokens[_last].End);
        if (Peek() != Kind.Space || Take().Kind != Kind.Space || !IsStylePart(Peek())) {
            Unfinished();
            return;
        }
        int styles = Next();
        if (!Styles() || !End(DiagnosticCode.InvalidStyle))
            return;
        SourceSpan statement = Outer(first, _last);
        StyleStatements.ClassDef(_document, statement.Start, statement.End, names, Trimmed(_tokens[styles].Start, _tokens[_last].End), _diagram, css: false);
    }

    /// <summary>Reports a <c>classDef</c> cut short at the token where it stops, as Mermaid does, then skips to its end.</summary>
    private void Unfinished() => Fail(Current(), DiagnosticCode.InvalidStyle);

    /// <summary><c>style { ',' style }</c>, each checked as v12's <c>parseStyles</c>; false, at the statement's end, when one is not.</summary>
    private bool Styles() {
        bool valid = true;
        while (true) {
            if (!IsStylePart(Peek())) {
                Fail(Current(), DiagnosticCode.InvalidStyle);
                return false;
            }
            int first = _i;
            while (IsStylePart(Peek()))
                Take();
            Kind next = Peek();
            if (valid && (next == Kind.Comma || IsEol(next)) && !Style(_text.AsSpan(_tokens[first].Start, _tokens[_last].End - _tokens[first].Start))) {
                // A style of blanks alone is reported over them.
                SourceSpan style = Trimmed(_tokens[first].Start, _tokens[_last].End);
                _document.Error(style.IsEmpty ? Span(_tokens[first].Start, _tokens[_last].End) : style, DiagnosticCode.InvalidStyle);
                valid = false;
            }
            if (next != Kind.Comma) {
                if (!valid)
                    Skip();
                return valid;
            }
            Take();
        }
    }

    /// <summary>
    /// Whether v12 took a style: split at <c>\s*:\s*</c>, the key one of <c>radius</c> (digits), <c>color</c> and
    /// <c>stroke-color</c> (a 3 or 6 digit hex colour, <c>#</c> optional) or <c>stroke-width</c> (digits and <c>px</c>).
    /// </summary>
    private static bool Style(ReadOnlySpan<char> style) {
        style = style.Trim();
        int colon = style.IndexOf(':');
        ReadOnlySpan<char> key = colon < 0 ? style : style[..colon].TrimEnd(), value = default;
        if (colon >= 0) {
            value = style[(colon + 1)..].TrimStart();
            if (value.IndexOf(':') is var next and >= 0)
                value = value[..next].TrimEnd();
        }
        return key switch {
            "radius" => Digits(value),
            "color" or "stroke-color" => (value.StartsWith('#') ? value[1..] : value) is { Length: 3 or 6 } hex && !hex.ContainsAnyExcept(Hex),
            "stroke-width" => value.EndsWith("px") && Digits(value[..^2]),
            _ => false,
        };

        static bool Digits(ReadOnlySpan<char> text) {
            return !text.IsEmpty && !text.ContainsAnyExcept(MermaidText.Digits);
        }
    }

    private static readonly SearchValues<char> Hex = SearchValues.Create("0123456789abcdefABCDEF");
}
