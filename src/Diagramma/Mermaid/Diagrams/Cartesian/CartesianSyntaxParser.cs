namespace Diagramma.Mermaid.Diagrams.Cartesian;

/// <summary>
/// Token parser for xy charts, following Mermaid 13, which runs v12's <c>xychart.jison</c> lexer rules as they are over the text
/// v12's lexer saw, then reads its LALR grammar:
/// <code>
/// start  := (eol | XYCHART ORIENTATION?)* (statement | eol)*
/// statement := 'title' text | ('x-axis' | 'y-axis') text? ('[' text (',' text)* ']' | NUMBER '-->' NUMBER)?
///            | ('bar' | 'line') text? '[' NUMBER STR? (',' NUMBER STR?)* ']' | accTitle | accDescr
/// </code>
/// Statements need no separator. The text is v12's view of the body (<see cref="JisonText"/>, directives cut as v12's regex cut
/// them; no rule outside quotes takes an entity placeholder), lexed by the first matching rule of the current start condition. A malformed statement reports one diagnostic and parsing resumes after the next line
/// break or <c>;</c>; a chart with no plot is an error. Allocation-free once the pools and the document's tables are warm.
/// </summary>
internal ref struct CartesianSyntaxParser {
    private enum Kind : byte {
        XyChart, Orientation, Title, XAxis, YAxis, Line, Bar, AccTitle, AccTitleValue, AccDescr, AccDescrValue, AccDescrMultiline,
        AccDescrMultilineValue, AccDescrMultilineEnd, Open, Close, Arrow, Number, DeadMdRule, StringStart, Str, StringEnd, Alpha,
        Colon, Plus, Comma, Equals, Mult, Brkt, Underscore, Dot, Amp, Minus, Num, Blanks, Semi, Eof, Newline, Comment, Error, End,
    }

    private enum State : byte { Initial, AccTitle, AccDescr, AccDescrMultiline, String, AxisData, AxisBandData, Data, DataInner }

    private enum Action : byte { None, Begin, Pop }

    private readonly record struct Token(Kind Kind, int Start, int End);

    /// <summary>One jison rule's token, action and the state it begins; index = the rule's number.</summary>
    private static ReadOnlySpan<byte> RuleKinds => [
        (byte)Kind.Comment, (byte)Kind.Comment, (byte)Kind.Newline, (byte)Kind.Newline, (byte)Kind.Newline, (byte)Kind.Comment, (byte)Kind.Title,
        (byte)Kind.AccTitle, (byte)Kind.AccTitleValue, (byte)Kind.AccDescr, (byte)Kind.AccDescrValue, (byte)Kind.AccDescrMultiline,
        (byte)Kind.AccDescrMultilineEnd, (byte)Kind.AccDescrMultilineValue, (byte)Kind.XyChart, (byte)Kind.XyChart, (byte)Kind.Orientation,
        (byte)Kind.XAxis, (byte)Kind.YAxis, (byte)Kind.Open, (byte)Kind.Arrow, (byte)Kind.Line, (byte)Kind.Bar, (byte)Kind.Open,
        (byte)Kind.Number, (byte)Kind.Close, (byte)Kind.DeadMdRule, (byte)Kind.StringStart, (byte)Kind.StringEnd, (byte)Kind.Str,
        (byte)Kind.Open, (byte)Kind.Close, (byte)Kind.Alpha, (byte)Kind.Colon, (byte)Kind.Plus, (byte)Kind.Comma, (byte)Kind.Equals,
        (byte)Kind.Mult, (byte)Kind.Brkt, (byte)Kind.Underscore, (byte)Kind.Dot, (byte)Kind.Amp, (byte)Kind.Minus, (byte)Kind.Num,
        (byte)Kind.Blanks, (byte)Kind.Semi, (byte)Kind.Eof,
    ];

    private static ReadOnlySpan<byte> RuleActions => [
        0, 0, 2, 2, 0, 0, 0, 1, 2, 1, 2, 1, 2, 0, 0, 0, 0, 1, 1, 1, 0, 1, 1, 1, 0, 2, 2, 1, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
    ];

    private static ReadOnlySpan<byte> RuleTargets => [
        0, 0, 0, 0, 0, 0, 0, (byte)State.AccTitle, 0, (byte)State.AccDescr, 0, (byte)State.AccDescrMultiline, 0, 0, 0, 0, 0,
        (byte)State.AxisData, (byte)State.AxisData, (byte)State.AxisBandData, 0, (byte)State.Data, (byte)State.Data, (byte)State.DataInner,
        0, 0, 0, (byte)State.String, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
    ];

    // The rules of each start condition, in the generated lexer's order.
    private static ReadOnlySpan<byte> InitialRules => [0, 1, 4, 5, 6, 7, 9, 11, 14, 15, 16, 17, 18, 21, 22, 26, 27, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46];
    private static ReadOnlySpan<byte> AxisDataRules => [0, 1, 2, 4, 5, 6, 7, 9, 11, 14, 15, 16, 17, 18, 19, 20, 21, 22, 24, 26, 27, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46];
    private static ReadOnlySpan<byte> AxisBandDataRules => [0, 1, 4, 5, 6, 7, 9, 11, 14, 15, 16, 17, 18, 21, 22, 25, 26, 27, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46];
    private static ReadOnlySpan<byte> DataRules => [0, 1, 3, 4, 5, 6, 7, 9, 11, 14, 15, 16, 17, 18, 21, 22, 23, 26, 27, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46];
    private static ReadOnlySpan<byte> DataInnerRules => [0, 1, 4, 5, 6, 7, 9, 11, 14, 15, 16, 17, 18, 21, 22, 24, 25, 26, 27, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46];

    /// <summary>
    /// The source text of <c>xychart.jison</c>'s three <c>md_string</c> rules from their opening backtick, which v12's generated
    /// lexer reads as one rule matching that text (case-insensitively).
    /// </summary>
    private const string DeadMarkdownRule = "`)                                    { this.pushstate(md_string); }\n<md_string>(?:(?!`\").)+                  { return md_str; }\n<md_string>(?:`";

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private readonly JisonText _view;
    private readonly char[] _text;
    private readonly int _length;
    private PooledBuffer<Token> _tokens;
    private PooledBuffer<State> _stack;
    private int _i, _diagram;
    private bool _plots;

    private CartesianSyntaxParser(MermaidDocument document) {
        _source = document.SourceText;
        _document = document;
        _view = JisonText.Build(document, v12Directives: true);
        (_text, _length) = (_view.Text, _view.Length);
        _diagram = -1;
    }

    internal static void Parse(MermaidDocument document) {
        var parser = new CartesianSyntaxParser(document);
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

    private static bool IsWord(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';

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
                        state = _stack.Count > 0 ? Pop() : State.Initial;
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
        State state = _stack[_stack.Count - 1];
        _stack.RemoveLast();
        return state;
    }

    private readonly int Step(State state, int p, out int end) {
        ReadOnlySpan<byte> rules = state switch {
            State.AccTitle => [8],
            State.AccDescr => [10],
            State.AccDescrMultiline => [12, 13],
            State.String => [28, 29],
            State.AxisData => AxisDataRules,
            State.AxisBandData => AxisBandDataRules,
            State.Data => DataRules,
            State.DataInner => DataInnerRules,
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
    private readonly int Match(int rule, int p) {
        int n = _length;
        char c = At(p);
        return rule switch {
            0 => c == '%' && At(p + 1) == '%' && At(p + 2) != '{' ? LineEnd(p + 2) : -1,
            1 => p < n && c != '}' && At(p + 1) == '%' && At(p + 2) == '%' ? LineEnd(p + 3) : -1,
            2 or 3 => p < n && c == '\n' ? p + 1 : -1,
            4 => While(p, Class.Newline),
            5 => c == '%' && At(p + 1) == '%' ? LineEnd(p + 2) : -1,
            6 => Keyword(p, "title"),
            7 => Then(p, "acctitle", ':'),
            8 or 10 => LineEnd(p),
            9 => Then(p, "accdescr", ':'),
            11 => Then(p, "accdescr", '{'),
            12 or 25 or 31 => p < n && c == (rule == 12 ? '}' : ']') ? p + 1 : -1,
            13 => Until(p, '}'),
            14 => Keyword(p, "xychart-beta"),
            15 => Keyword(p, "xychart"),
            16 => Literal(p, "vertical") is var vertical and >= 0 ? vertical : Literal(p, "horizontal"),
            17 => Keyword(p, "x-axis"),
            18 => Keyword(p, "y-axis"),
            19 or 23 or 30 => p < n && c == '[' ? p + 1 : -1,
            20 => c == '-' && At(p + 1) == '-' && At(p + 2) == '>' ? p + 3 : -1,
            21 => Keyword(p, "line"),
            22 => Keyword(p, "bar"),
            24 => Number(p),
            26 => Literal(p, DeadMarkdownRule),
            27 or 28 => p < n && c == '"' ? p + 1 : -1,
            29 => Until(p, '"'),
            32 => While(p, Class.Letter),
            43 => While(p, Class.Digit),
            44 => While(p, Class.Space),
            46 => p == n ? p : -1,
            _ => p < n && c == rule switch {
                33 => ':',
                34 => '+',
                35 => ',',
                36 => '=',
                37 => '*',
                38 => '#',
                39 => '_',
                40 => '.',
                41 => '&',
                42 => '-',
                _ => ';',
            } ? p + 1 : -1,
        };
    }

    private readonly int LineEnd(int p) => _text.AsSpan(p, _length - p).IndexOf('\n') is var e and >= 0 ? p + e : _length;

    private readonly int Until(int p, char c) => _text.AsSpan(p, _length - p).IndexOf(c) is var e and >= 0 ? p + e : _length;

    private enum Class : byte { Newline, Letter, Digit, Space }

    /// <summary>The end of a non-empty run of characters of <paramref name="kind"/> from <paramref name="p"/>, or -1.</summary>
    private readonly int While(int p, Class kind) {
        int e = p;
        while (e < _length && kind switch {
            Class.Newline => _text[e] is '\n' or '\r',
            Class.Letter => char.IsAsciiLetter(_text[e]),
            Class.Digit => char.IsAsciiDigit(_text[e]),
            _ => JavaScriptWhitespace.IsSpace(_text[e]),
        }) {
            e++;
        }

        return e > p ? e : -1;
    }

    /// <summary>A case-insensitive literal (ASCII letters fold).</summary>
    private readonly int Literal(int p, string word) =>
        p + word.Length <= _length && _text.AsSpan(p, word.Length).Equals(word, StringComparison.OrdinalIgnoreCase) ? p + word.Length : -1;

    /// <summary>A literal with jison's trailing <c>\b</c>.</summary>
    private readonly int Keyword(int p, string word) => Literal(p, word) is var e and >= 0 && !IsWord(At(e)) ? e : -1;

    /// <summary><c>word\s*c\s*</c>.</summary>
    private readonly int Then(int p, string word, char c) {
        int e = Literal(p, word);
        if (e < 0)
            return -1;
        while (e < _length && JavaScriptWhitespace.IsSpace(_text[e]))
            e++;
        if (At(e) != c || e >= _length)
            return -1;
        e++;
        while (e < _length && JavaScriptWhitespace.IsSpace(_text[e]))
            e++;
        return e;
    }

    /// <summary><c>[+-]?(\d+(\.\d+)?|\.\d+)</c>.</summary>
    private readonly int Number(int p) {
        int s = At(p) is '+' or '-' ? p + 1 : p, i = s;
        while (char.IsAsciiDigit(At(i)) && i < _length)
            i++;
        if (i > s) {
            if (At(i) != '.')
                return i;
            int f = i + 1;
            while (char.IsAsciiDigit(At(f)) && f < _length)
                f++;
            return f > i + 1 ? f : i;
        }
        if (At(s) != '.')
            return -1;
        int frac = s + 1;
        while (char.IsAsciiDigit(At(frac)) && frac < _length)
            frac++;
        return frac > s + 1 ? frac : -1;
    }

    // ---- parser ---------------------------------------------------------------------------------------------------------

    /// <summary>What jison matched without returning a token, and comments: the parser skips them.</summary>
    private static bool IsTrivia(Kind kind) => kind is Kind.Comment or Kind.StringStart or Kind.StringEnd or Kind.AccDescrMultiline
        or Kind.AccDescrMultilineEnd or Kind.DeadMdRule or Kind.Blanks;

    private static bool IsEol(Kind kind) => kind is Kind.Newline or Kind.Semi or Kind.Eof or Kind.End;

    private static bool IsStatementStart(Kind kind) => kind is Kind.Title or Kind.XAxis or Kind.YAxis or Kind.Line or Kind.Bar or Kind.AccTitle
        or Kind.AccDescr or Kind.AccDescrMultilineValue;

    /// <summary>jison's <c>alphaNumToken</c>: unquoted text.</summary>
    private static bool IsAlphaNum(Kind kind) => kind is Kind.Amp or Kind.Num or Kind.Alpha or Kind.Plus or Kind.Equals or Kind.Mult or Kind.Dot
        or Kind.Brkt or Kind.Minus or Kind.Underscore;

    /// <summary>The next token the grammar reads, from index <see cref="_i"/> on.</summary>
    private int Next() {
        while (_i < _tokens.Count && IsTrivia(_tokens[_i].Kind))
            _i++;
        return _i;
    }

    private Kind Peek() => Next() < _tokens.Count ? _tokens[_i].Kind : Kind.End;

    private Token Take() {
        Next();
        return _i < _tokens.Count ? _tokens[_i++] : new Token(Kind.End, _length, _length);
    }

    /// <summary>The source range of the view's characters <paramref name="start"/>..<paramref name="end"/>.</summary>
    private readonly SourceSpan Span(int start, int end) => _view.Span(start, end, _source.Length);

    private readonly SourceSpan Span(Token token) => Span(token.Start, token.End);

    private readonly int Add<T>(SyntaxKind kind, SourceSpan span, int parent, in T data) where T : struct =>
        _document.AddRow(kind, span, parent, _document.Table<T>().Items.Add(data));

    /// <summary>Reports the first error of a statement at <paramref name="at"/>, then skips to its end.</summary>
    private void Fail(Token at, DiagnosticCode code) {
        SourceSpan span = Span(at);
        _document.Error(span.IsEmpty && span.Start < _source.Length ? new SourceSpan(span.Start, 1) : span, code);
        while (_i < _tokens.Count && !IsEol(_tokens[_i].Kind))
            _i++;
    }

    private void Run() {
        // Line breaks and headers before the first statement; the pipeline has checked the first one.
        int headerEnd = -1; // the end of the first header, its orientation included
        while (true) {
            Kind kind = Peek();
            if (IsEol(kind) && kind != Kind.End) {
                _i++;
                continue;
            }
            if (kind != Kind.XyChart)
                break;
            Token header = Take();
            if (_diagram < 0)
                _diagram = Add(SyntaxKind.CartesianDiagram, SourceSpan.FromBounds(Span(header).Start, _source.Length), 0, new CartesianDiagramData { Keyword = Span(header) });
            if (headerEnd < 0)
                headerEnd = Span(header).End;
            if (Peek() == Kind.Orientation) {
                SourceSpan orientation = Span(Take());
                _document.Table<CartesianDiagramData>().Items[_document.Row(_diagram).Payload].Orientation = orientation;
                if (headerEnd == Span(header).End)
                    headerEnd = orientation.End;
            }
            else if (!AfterStatement(Peek()) && Peek() != Kind.XyChart) {
                Fail(_tokens[Next()], DiagnosticCode.UnexpectedToken);
            }
        }
        if (_diagram < 0) {
            _document.Error(default, DiagnosticCode.ExpectedHeader);
            return;
        }
        while (Peek() is var kind && kind != Kind.End) {
            if (IsEol(kind)) {
                _i++;
                continue;
            }
            Statement(kind);
        }
        // Mermaid reports no plot after the first header, where the plots would go.
        if (!_plots && !_document.HasErrors)
            _document.Error(new SourceSpan(headerEnd, 0), DiagnosticCode.EmptyDiagram);
    }

    private static bool AfterStatement(Kind kind) => IsEol(kind) || IsStatementStart(kind);

    /// <summary>The end of a statement: a line break, <c>;</c>, the end, or the next statement.</summary>
    private bool End(DiagnosticCode code) {
        if (AfterStatement(Peek()))
            return true;
        Fail(_tokens[_i], code);
        return false;
    }

    private void Statement(Kind kind) {
        int first = Next();
        switch (kind) {
            case Kind.Title: {
                Take();
                if (!Text(out SourceSpan text, DiagnosticCode.UnexpectedToken))
                    return;
                int last = _i - 1;
                if (End(DiagnosticCode.UnexpectedToken))
                    Add(SyntaxKind.Title, Span(_tokens[first].Start, _tokens[last].End), _diagram, new PreambleData { Value = text });
                return;
            }
            case Kind.XAxis or Kind.YAxis:
                Axis(first, kind == Kind.XAxis);
                return;
            case Kind.Line or Kind.Bar:
                Plot(first, kind == Kind.Bar);
                return;
            case Kind.AccTitle or Kind.AccDescr: {
                Take();
                Token value = Take();
                if (End(DiagnosticCode.UnexpectedToken))
                    Preamble.AddAccessible(_document, kind == Kind.AccTitle, Span(_tokens[first]).Start, Span(value).End, Trimmed(value), false);
                return;
            }
            case Kind.AccDescrMultilineValue: {
                Token value = Take();
                if (End(DiagnosticCode.UnexpectedToken))
                    Preamble.AddAccessible(_document, false, Span(value).Start, Span(value).End, Trimmed(value), true);
                return;
            }
            default:
                Fail(_tokens[first], DiagnosticCode.UnexpectedToken);
                return;
        }
    }

    private readonly SourceSpan Trimmed(Token token) => SourceLines.Trim(_source, Span(token).Start, Span(token).End);

    /// <summary>jison's <c>text</c>: a string, or a run of <c>alphaNumToken</c>s; its source range, inside the quotes.</summary>
    private bool Text(out SourceSpan text, DiagnosticCode code) {
        text = default;
        Kind kind = Peek();
        if (kind == Kind.Str) {
            if (!Closed())
                return false;
            text = Span(Take());
            return true;
        }
        if (!IsAlphaNum(kind)) {
            Fail(_i < _tokens.Count ? _tokens[_i] : new Token(Kind.End, _length - 1, _length - 1), code);
            return false;
        }
        int from = Next(), to = from;
        Token first = Take(), last = first;
        while (IsAlphaNum(Peek())) {
            to = _i;
            last = Take();
        }
        text = Span(first.Start, last.End);
        // What jison matched between two of the words without returning a token (a dead rule, `accDescr {}`) is not in the
        // label; blanks are the one space between them.
        for (int j = from + 1; j < to; j++) {
            if (_tokens[j].Kind != Kind.Blanks && IsTrivia(_tokens[j].Kind))
                TextGaps.Add(_document, text, Span(_tokens[j]));
        }

        return true;
    }

    /// <summary>Whether the string at the cursor has its closing quote; reports it when not.</summary>
    private bool Closed() {
        if (_i + 1 < _tokens.Count && _tokens[_i + 1].Kind == Kind.StringEnd)
            return true;
        Token quote = _i > 0 ? _tokens[_i - 1] : _tokens[_i];
        _document.Error(new SourceSpan(Span(quote).Start, 1), DiagnosticCode.UnterminatedString);
        while (_i < _tokens.Count && !IsEol(_tokens[_i].Kind))
            _i++;
        return false;
    }

    /// <summary>Takes a token of <paramref name="kind"/>, or reports what is there.</summary>
    private bool Expect(Kind kind, DiagnosticCode code, out Token token) {
        token = default;
        if (Peek() == kind) {
            token = Take();
            return true;
        }
        Fail(_i < _tokens.Count ? _tokens[_i] : new Token(Kind.End, _length - 1, _length - 1), code);
        return false;
    }

    /// <summary><c>x-axis text? ('[' text (',' text)* ']' | NUMBER '-->' NUMBER)?</c>, or <c>y-axis</c> with a range only.</summary>
    private void Axis(int first, bool x) {
        Take();
        var data = new CartesianAxisData { Axis = x ? CartesianAxisKind.X : CartesianAxisKind.Y };
        Kind kind = Peek();
        if (kind == Kind.Str || IsAlphaNum(kind)) {
            if (!Text(out data.Title, DiagnosticCode.InvalidAxis))
                return;
            data.HasTitle = true;
        }
        int categories = -1;
        if (x && Peek() == Kind.Open) {
            Take();
            categories = _i;
            do {
                if (!Text(out _, DiagnosticCode.InvalidAxis))
                    return;
            }
            while (Peek() == Kind.Comma && Take().Kind == Kind.Comma);
            if (!Expect(Kind.Close, DiagnosticCode.InvalidAxis, out _))
                return;
            data.Form = CartesianAxisForm.Categories;
        }
        else if (Peek() == Kind.Number) {
            Token min = Take();
            if (!Expect(Kind.Arrow, DiagnosticCode.InvalidAxis, out _) || !Expect(Kind.Number, DiagnosticCode.InvalidAxis, out Token max))
                return;
            (data.Minimum, data.Maximum, data.Form) = (Span(min), Span(max), CartesianAxisForm.Range);
            data.MinimumValue = Value(min);
            data.MaximumValue = Value(max);
        }
        else if (!data.HasTitle) {
            Fail(_i < _tokens.Count ? _tokens[_i] : _tokens[first], DiagnosticCode.InvalidAxis);
            return;
        }
        SourceSpan span = SourceLines.Trim(_source, Span(_tokens[first]).Start, Span(_tokens[_i - 1]).End);
        if (!End(DiagnosticCode.InvalidAxis))
            return;
        int row = Add(SyntaxKind.CartesianAxis, span, _diagram, data);
        if (categories < 0)
            return;
        // The categories again, now that the statement is known to be whole.
        int end = _i;
        _i = categories;
        do {
            Text(out SourceSpan category, DiagnosticCode.InvalidAxis);
            _document.AddRow(SyntaxKind.CartesianCategory, category, row);
        }
        while (Peek() == Kind.Comma && Take().Kind == Kind.Comma);
        _i = end;
    }

    /// <summary><c>('bar' | 'line') text? '[' NUMBER STR? (',' NUMBER STR?)* ']'</c>.</summary>
    private void Plot(int first, bool bar) {
        Take();
        var data = new CartesianSeriesData { Kind = bar ? CartesianSeriesKind.Bar : CartesianSeriesKind.Line };
        Kind kind = Peek();
        if (kind == Kind.Str || IsAlphaNum(kind)) {
            if (!Text(out data.Name, DiagnosticCode.InvalidSeries))
                return;
            data.HasName = true;
        }
        if (!Expect(Kind.Open, DiagnosticCode.InvalidSeries, out _))
            return;
        int points = _i;
        do {
            if (!Expect(Kind.Number, DiagnosticCode.InvalidValue, out _) || (Peek() == Kind.Str && !Closed()))
                return;
            if (Peek() == Kind.Str)
                Take();
        }
        while (Peek() == Kind.Comma && Take().Kind == Kind.Comma);
        if (!Expect(Kind.Close, DiagnosticCode.InvalidSeries, out Token close) || !End(DiagnosticCode.InvalidSeries))
            return;
        int end = _i;
        int row = Add(SyntaxKind.CartesianSeries, Span(_tokens[first].Start, close.End), _diagram, data);
        _plots = true;
        _i = points;
        do {
            Token number = Take();
            SourceSpan value = Span(number);
            if (Peek() == Kind.Str) {
                // The label row keeps its quotes, which the tokens on either side of it hold.
                Take();
                int point = Add(SyntaxKind.CartesianValue, SourceSpan.FromBounds(value.Start, Span(_tokens[_i]).End), row, new CartesianValueData { Number = Value(number) });
                _document.AddRow(SyntaxKind.CartesianValueLabel, SourceSpan.FromBounds(Span(_tokens[_i - 2]).Start, Span(_tokens[_i]).End), point);
            }
            else {
                Add(SyntaxKind.CartesianValue, value, row, new CartesianValueData { Number = Value(number) });
            }
        }
        while (Peek() == Kind.Comma && Take().Kind == Kind.Comma);
        _i = end;
    }

    /// <summary>
    /// A number as JavaScript's <c>Number</c> reads <c>[+-]?(\d+(\.\d+)?|\.\d+)</c>, from the lexed text: a directive inside the
    /// token (<c>-%%{x}%%2</c>) is not part of it, as Mermaid removes directives before it lexes.
    /// </summary>
    private readonly double Value(Token token) =>
        double.TryParse(_text.AsSpan(token.Start, token.End - token.Start), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double value)
            ? value : double.NaN;
}
