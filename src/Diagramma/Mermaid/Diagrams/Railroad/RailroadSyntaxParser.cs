namespace Diagramma.Mermaid.Diagrams.Railroad;

/// <summary>
/// Token parser for railroad diagrams in their four notations, into one tree, following Mermaid 13's lexers and grammars (v12's
/// <c>railroad.langium</c>, <c>railroad-ebnf.langium</c>, <c>railroad-abnf.langium</c> and <c>railroad-peg.langium</c>) over the
/// <see cref="JisonText"/> view: <c>header (title | accTitle | accDescr)* (NAME define definition ;)*</c>. Blanks are
/// <c>[\t \r\n]</c> only, and a name that starts with <c>title</c> is a title. A malformed rule reports one diagnostic, and
/// parsing resumes after its semicolon or at the next name with a define token. Allocation-free once the document's tables are warm.
/// </summary>
internal ref struct RailroadSyntaxParser {
    private enum Kind : byte {
        End, Header,
        /// <summary><c>=</c>, <c>::=</c> (EBNF) or <c>&lt;-</c> (PEG).</summary>
        Define,
        Semicolon,
        /// <summary><c>|</c> (EBNF) or <c>/</c> (ABNF, PEG).</summary>
        Separator,
        Comma, LeftParen, RightParen, LeftBracket, RightBracket, LeftBrace, RightBrace, Question, Star, Plus, Minus, And, Not, Dot,
        Title, AccTitle, AccDescr,
        // The function names of `railroad`, which no rule can have.
        NonTerminal, ZeroOrMore, OneOrMore, Sequence, Optional, Terminal, Description, Choice,
        Name, String,
        /// <summary><c>? text ?</c> (EBNF).</summary>
        Special,
        /// <summary><c>%x41-5A</c>, <c>%d13.10</c> and the like (ABNF).</summary>
        Number,
        /// <summary><c>2*5</c>, <c>*</c>, <c>1*</c>, <c>*5</c> or <c>3</c> (ABNF).</summary>
        Repeat,
        /// <summary>A character no token starts with.</summary>
        Error,
    }

    private readonly record struct Token(Kind Kind, int Start, int End);

    // Deeper than any grammar, and not so deep that reading it would run out of stack.
    private const int MaxDepth = 128;
    private static readonly SearchValues<char> s_blanks = SearchValues.Create("\t \r\n");
    private static readonly SearchValues<char> s_name = SearchValues.Create("-0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ_abcdefghijklmnopqrstuvwxyz");
    private static readonly SearchValues<char> s_abnfName = SearchValues.Create("-0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz");
    private static readonly SearchValues<char> s_digits = SearchValues.Create("0123456789");
    private static readonly SearchValues<char> s_hex = SearchValues.Create("0123456789ABCDEFabcdef");

    private readonly ReadOnlySpan<char> _source;
    private readonly ReadOnlySpan<char> _text;
    private readonly JisonText _view;
    private readonly MermaidDocument _document;
    private RailroadNotation _notation;
    private Token _token, _next;
    /// <summary>The end of the last token read.</summary>
    private int _end;
    private int _at, _diagram;
    private int _unclosed; // the first `accDescr {` without a `}`
    /// <summary>How many groups are in one another in the element last read.</summary>
    private int _levels;
    private bool _failed;
    // The rest of a line or rule searched last, from a token to its end.
    private int _ruleStart, _ruleEnd;

    private RailroadSyntaxParser(MermaidDocument document, in JisonText view) {
        _document = document;
        _source = document.SourceText;
        _view = view;
        _text = view.Text.AsSpan(0, view.Length);
        _diagram = -1;
    }

    internal static void Parse(MermaidDocument document) {
        // Mermaid 13's lexers read the source view, every directive and comment line cut: `r%%{…}%%ule` is the name `rule`.
        bool cut = CutText.Cut(document);
        var view = JisonText.Build(document, v12Directives: false);
        try {
            var parser = new RailroadSyntaxParser(document, view);
            parser.Run();
            if (cut)
                CutText.Record(document);
        }
        finally {
            view.Release();
        }
    }

    internal static bool IsHeader(ReadOnlySpan<char> header) => Header(header, out _) > 0;

    /// <summary>
    /// The length of the header keyword <paramref name="text"/> starts with, or 0: each notation's name with or without
    /// <c>-beta</c>, in lower case only, before a blank, <c>%%</c> or the end.
    /// </summary>
    private static int Header(ReadOnlySpan<char> text, out RailroadNotation syntax) {
        syntax = RailroadNotation.Functions;
        if (!text.StartsWith("railroad"))
            return 0;
        int length = 8;
        (syntax, int suffix) = text[length..] switch {
            ['-', 'e', 'b', 'n', 'f', ..] => (RailroadNotation.Ebnf, 5),
            ['-', 'a', 'b', 'n', 'f', ..] => (RailroadNotation.Abnf, 5),
            ['-', 'p', 'e', 'g', ..] => (RailroadNotation.Peg, 4),
            _ => (RailroadNotation.Functions, 0),
        };
        length += suffix;
        if (text[length..].StartsWith("-beta"))
            length += 5;
        return length == text.Length || JavaScriptWhitespace.IsSpace(text[length]) || text[length..].StartsWith("%%") ? length : 0;
    }

    private readonly SourceSpan Span(int start, int end) => _view.Span(start, end, _source.Length);

    private readonly int Add<T>(SyntaxKind kind, SourceSpan span, int parent, in T data) where T : struct =>
        _document.AddRow(kind, span, parent, _document.Table<T>().Items.Add(data));

    // ----- rules

    private void Run() {
        int header = Header(_text, out _notation);
        if (header == 0) {
            int word = 0;
            while (word < _text.Length - 1 && !JavaScriptWhitespace.IsSpace(_text[word]))
                word++;
            _document.Error(Span(0, word), DiagnosticCode.ExpectedHeader);
            return;
        }

        SourceSpan keyword = Span(0, header);
        _diagram = Add(SyntaxKind.RailroadDiagram, SourceSpan.FromBounds(keyword.Start, _source.Length), 0, new RailroadDiagramData { Keyword = keyword, Notation = _notation });
        _end = _at = header;
        _token = Lex();
        _next = Lex();
        for (; _token.Kind is Kind.Title or Kind.AccTitle or Kind.AccDescr; Advance())
            Text(_token);
        while (_token.Kind != Kind.End)
            Rule();
    }

    private void Advance() {
        _end = _token.End;
        _token = _next;
        _next = Lex();
    }

    private bool Eat(Kind kind) {
        if (_token.Kind != kind)
            return false;
        Advance();
        return true;
    }

    private bool Expect(Kind kind, DiagnosticCode code) => Eat(kind) || Fail(code);

    /// <summary>Whether a rule starts here: a name with a define token behind it ends the rule before it, even without a semicolon.</summary>
    private readonly bool StartsRule => _token.Kind == Kind.Name && _next.Kind == Kind.Define;

    /// <summary>A <c>title</c>, <c>accTitle</c> or <c>accDescr</c>.</summary>
    private readonly void Text(Token token) {
        SourceSpan span = Span(token.Start, token.End);
        if (token.Kind != Kind.Title) {
            ReadOnlySpan<char> text = _text[token.Start..token.End];
            int colon = text.IndexOf(':'), brace = text.IndexOf('{');
            bool multiline = token.Kind == Kind.AccDescr && (colon < 0 || (brace >= 0 && brace < colon));
            SourceSpan written = Trimmed(token.Start + (multiline ? brace : colon) + 1, multiline ? token.End - 1 : token.End);
            Preamble.AddAccessible(_document, token.Kind == Kind.AccTitle, span.Start, span.End, written, multiline);
            return;
        }

        SourceSpan value = Trimmed(token.Start + 5, token.End);
        int end = Math.Max(Span(token.Start, token.Start + 5).End, value.End);
        // Quotes around the whole title are not drawn.
        if (value.Length > 1 && _source[value.Start] is '"' or '\'' && _source[value.End - 1] == _source[value.Start])
            value = new(value.Start + 1, value.Length - 2);
        Add(SyntaxKind.Title, SourceSpan.FromBounds(span.Start, end), _diagram, new PreambleData { Value = value });
    }

    private readonly SourceSpan Trimmed(int start, int end) {
        while (start < end && JavaScriptWhitespace.IsSpace(_text[start]))
            start++;
        while (end > start && JavaScriptWhitespace.IsSpace(_text[end - 1]))
            end--;
        return Span(start, end);
    }

    /// <summary><c>NAME define definition ;</c>.</summary>
    private void Rule() {
        _failed = false;
        int start = _token.Start;
        SourceSpan name = _token.Kind == Kind.Name ? Span(start, _token.End) : Span(start, start);
        int row = Add(SyntaxKind.RailroadRule, name, _diagram, new RailroadRuleData { Name = name });
        if (!Expect(Kind.Name, DiagnosticCode.InvalidIdentifier) || !(Eat(Kind.Define) || Fail(DiagnosticCode.UnexpectedToken, atToken: true))
            || !Definition(row) || !Expect(Kind.Semicolon, DiagnosticCode.UnexpectedToken)) {
            // Past the next semicolon, or to the next rule.
            while (_token.Kind != Kind.End && !StartsRule && !Eat(Kind.Semicolon))
                Advance();
        }

        _document.Row(row).Span = Span(start, Math.Max(start, _end));
    }

    private bool Definition(int rule) {
        if (_notation != RailroadNotation.Functions)
            return Alternatives(rule, 0);
        int start = _token.Start;
        int alternative = _document.AddRow(SyntaxKind.RailroadAlternative, Span(start, start), rule, -1);
        return Function(alternative, 0) && End(alternative, start);
    }

    /// <summary>
    /// Reports <paramref name="code"/> from the current token to the end of its line or rule, once for each rule. False. Before
    /// a next rule something is missing, reported after the last token, unless <paramref name="atToken"/>: then the next rule's
    /// name is what Mermaid 13 found instead.
    /// </summary>
    private bool Fail(DiagnosticCode code, bool atToken = false, Cap cap = default) {
        if (_failed)
            return false;
        _failed = true;
        if (_token.Kind == Kind.Error && code != DiagnosticCode.NestingTooDeep) {
            code = _text[_token.Start] is '"' || (_text[_token.Start] is '\'' && _notation != RailroadNotation.Abnf) ? DiagnosticCode.UnterminatedString
                : code == DiagnosticCode.InvalidIdentifier ? code : DiagnosticCode.UnexpectedToken;
        }

        if (_token.Kind == Kind.End || (!atToken && StartsRule && _end > 0)) {
            // Something is missing after the last token.
            int at = Span(Math.Max(0, _end - 1), _end).End;
            _document.Error(new(at, 0), code, cap);
            return false;
        }

        // One line can hold a mistake every few characters: its end is searched once.
        if (_token.Start < _ruleStart || _token.Start >= _ruleEnd) {
            int length = _text[(_token.Start + 1)..].IndexOfAny('\n', ';') + 1;
            (_ruleStart, _ruleEnd) = (_token.Start, length == 0 ? _text.Length : _token.Start + length);
            LangiumTokens.TagEnd.t_searched += _ruleEnd - _ruleStart;
        }
        SourceSpan span = Trimmed(_token.Start, _ruleEnd);
        // A character no rule takes is reported at itself, a blank Mermaid does not skip (U+2028, U+00A0) included.
        if (_token.Kind == Kind.Error) {
            int start = Span(_token.Start, _token.End).Start;
            span = SourceSpan.FromBounds(start, Math.Max(start, span.End));
        }
        _document.Error(span, code, cap);
        return false;
    }

    /// <summary>A row that was added before what is in it ends with the last token. True.</summary>
    private readonly bool End(int row, int start) {
        _document.Row(row).Span = Span(start, Math.Max(start, _end));
        return true;
    }

    /// <summary><c>sequence ((| or /) sequence)*</c>, of one or more elements each.</summary>
    private bool Alternatives(int parent, int depth) {
        if (depth > MaxDepth)
            return Fail(DiagnosticCode.NestingTooDeep, cap: Cap.Depth(MaxDepth, "Expressions", host: false));
        int levels = 0;
        do {
            int start = _token.Start;
            int row = _document.AddRow(SyntaxKind.RailroadAlternative, Span(start, start), parent, -1);
            do {
                if (!Element(row, depth))
                    return false;
                levels = Math.Max(levels, _levels);
            }
            while (Eat(Kind.Comma) || StartsElement);
            End(row, start);
        }
        while (Eat(Kind.Separator));
        _levels = levels;
        return true;
    }

    private readonly bool StartsElement => _token.Kind is Kind.String or Kind.Special or Kind.Number or Kind.Dot or Kind.LeftParen or Kind.LeftBracket
        or Kind.LeftBrace or Kind.Repeat or Kind.And or Kind.Not || (_token.Kind == Kind.Name && !StartsRule);

    private static RailroadElementData New(RailroadElementKind kind, int minimum = 1, int maximum = 1) => new() { Kind = kind, Minimum = minimum, Maximum = maximum };

    private readonly ref RailroadElementData Data(int row) => ref _document.Table<RailroadElementData>().Items[_document.Row(row).Payload];

    private bool Element(int parent, int depth) {
        int start = _token.Start;
        (int minimum, int maximum) = (1, 1);
        RailroadLookahead lookahead = _token.Kind switch { Kind.And => RailroadLookahead.Positive, Kind.Not => RailroadLookahead.Negative, _ => RailroadLookahead.None };
        if (_token.Kind == Kind.Repeat) {
            (minimum, maximum) = Times(_text[start.._token.End]);
            Advance();
        }
        else if (lookahead != RailroadLookahead.None) {
            Advance();
        }

        if (!Primary(parent, depth, start, out int row))
            return false;
        Data(row).Lookahead = lookahead;
        if (_notation == RailroadNotation.Abnf) {
            ref RailroadElementData data = ref Data(row);
            // In brackets it may be missing too.
            (data.Minimum, data.Maximum) = (data.Minimum * minimum, data.Maximum == 0 || maximum == 0 ? 0 : maximum < 0 || data.Maximum < 0 ? -1 : maximum);
            return true;
        }

        // EBNF's postfixes stack; PEG has one. Each is about everything before it: `a - b?` is `(a - b)?`.
        int first = row;
        do {
            if (_token.Kind is Kind.Question or Kind.Star or Kind.Plus) {
                if (row != first) {
                    if (++_levels + depth > MaxDepth)
                        return Fail(DiagnosticCode.NestingTooDeep, cap: Cap.Depth(MaxDepth, "Expressions", host: false));
                    Enclose(row = first, start);
                }
                ref RailroadElementData data = ref Data(row);
                // The loop so far is the innermost of a stack; past 32 loops they are taken together again.
                ulong inner = data.Loops is not 0 and < 1UL << 62 ? data.Loops : (data.Minimum == 0 ? 1UL : 0) | (data.Maximum == 1 ? 0 : 2UL);
                if (inner != 0)
                    data.Loops = (inner << 2) | (_token.Kind == Kind.Question ? 1UL : _token.Kind == Kind.Plus ? 2UL : 3UL);
                data.Minimum = _token.Kind == Kind.Plus ? data.Minimum : 0;
                data.Maximum = _token.Kind == Kind.Question ? data.Maximum : -1;
                Advance();
                End(row, start);
            }
            else if (Eat(Kind.Minus)) {
                int levels = _levels;
                if (!Primary(parent, depth, _token.Start, out row))
                    return false;
                _levels = Math.Max(levels, _levels);
                Data(row).Exception = true;
            }
            else {
                return true;
            }
        }
        while (_notation == RailroadNotation.Ebnf);
        return true;
    }

    /// <summary>Makes the element at <paramref name="first"/> and those after it a group, which takes its place.</summary>
    private readonly void Enclose(int first, int start) {
        SourceSpan span = Span(start, _end);
        int element = _document.AddRow(SyntaxKind.RailroadElement, _document.Row(first).Span, -1, _document.Row(first).Payload);
        int alternative = _document.AddRow(SyntaxKind.RailroadAlternative, span, -1);
        int group = _document.Table<RailroadElementData>().Items.Add(New(RailroadElementKind.Group));
        ref SyntaxRow row = ref _document.Row(first), inner = ref _document.Row(element), around = ref _document.Row(alternative), parent = ref _document.Row(row.Parent);
        (inner.Parent, inner.FirstChild, inner.LastChild, inner.NextSibling) = (alternative, row.FirstChild, row.LastChild, row.NextSibling);
        for (int child = inner.FirstChild; child >= 0; child = _document.Row(child).NextSibling)
            _document.Row(child).Parent = element;
        for (int next = inner.NextSibling; next >= 0; next = _document.Row(next).NextSibling)
            _document.Row(next).Parent = alternative;
        (around.Parent, around.FirstChild, around.LastChild) = (first, element, parent.LastChild);
        (row.Span, row.Payload, row.FirstChild, row.LastChild, row.NextSibling) = (span, group, alternative, alternative, -1);
        parent.LastChild = first;
    }

    private bool Primary(int parent, int depth, int start, out int row) {
        Token token = _token;
        row = -1;
        _levels = 0;
        RailroadElementData data;
        switch (token.Kind) {
            case Kind.LeftParen or Kind.LeftBracket or Kind.LeftBrace: {
                row = Add(SyntaxKind.RailroadElement, Span(start, token.End), parent,
                    New(RailroadElementKind.Group, token.Kind == Kind.LeftParen ? 1 : 0, token.Kind == Kind.LeftBrace ? -1 : 1));
                Advance();
                // Each opening kind is followed by its closing one.
                if (!Alternatives(row, depth + 1) || !Expect(token.Kind + 1, DiagnosticCode.UnbalancedBracket))
                    return false;
                _levels++;
                return End(row, start);
            }
            case Kind.String:
                data = String(token, RailroadElementKind.Terminal);
                break;
            case Kind.Dot:
                data = New(RailroadElementKind.Special);
                data.Text = Span(token.Start, token.End);
                break;
            case Kind.Special:
                data = New(RailroadElementKind.Special);
                data.Text = Trimmed(token.Start + 1, token.End - 1);
                break;
            case Kind.Number:
                data = New(RailroadElementKind.Terminal);
                data.Text = Span(token.Start, token.End);
                break;
            case Kind.Name when !StartsRule:
                data = New(RailroadElementKind.NonTerminal);
                data.Text = Span(token.Start, token.End);
                break;
            default:
                return Fail(DiagnosticCode.UnexpectedToken);
        }

        Advance();
        row = Add(SyntaxKind.RailroadElement, Span(start, token.End), parent, data);
        return true;
    }

    private readonly RailroadElementData String(Token token, RailroadElementKind kind) {
        RailroadElementData data = New(kind);
        data.Text = Span(token.Start + 1, token.End - 1);
        data.Form = _text[token.Start] == '"' ? TextForm.Quoted : TextForm.SingleQuoted;
        return data;
    }

    /// <summary>One call: <c>terminal("text")</c>, <c>optional(call)</c>, <c>choice(call, call)</c> and the like.</summary>
    private bool Function(int parent, int depth) {
        if (depth > MaxDepth)
            return Fail(DiagnosticCode.NestingTooDeep, cap: Cap.Depth(MaxDepth, "Expressions", host: false));
        Token name = _token;
        RailroadElementData data;
        switch (name.Kind) {
            case Kind.Terminal or Kind.NonTerminal or Kind.Description: {
                Advance();
                if (!Expect(Kind.LeftParen, DiagnosticCode.UnexpectedToken))
                    return false;
                data = _token.Kind == Kind.String ? String(_token, name.Kind switch {
                    Kind.Terminal => RailroadElementKind.Terminal,
                    Kind.NonTerminal => RailroadElementKind.NonTerminal,
                    _ => RailroadElementKind.Special,
                }) : default;
                if (!Expect(Kind.String, DiagnosticCode.UnexpectedToken) || !Expect(Kind.RightParen, DiagnosticCode.UnbalancedBracket))
                    return false;
                Add(SyntaxKind.RailroadElement, Span(name.Start, _end), parent, data);
                return true;
            }
            case Kind.Sequence or Kind.Choice or Kind.Optional:
                data = New(RailroadElementKind.Group, name.Kind == Kind.Optional ? 0 : 1);
                break;
            case Kind.OneOrMore or Kind.ZeroOrMore:
                data = New(RailroadElementKind.Group, name.Kind == Kind.OneOrMore ? 1 : 0, -1);
                break;
            default:
                return Fail(DiagnosticCode.InvalidIdentifier);
        }

        Advance();
        if (!Expect(Kind.LeftParen, DiagnosticCode.UnexpectedToken))
            return false;
        int row = Add(SyntaxKind.RailroadElement, Span(name.Start, _end), parent, data);
        int alternative = -1, start = 0;
        do {
            if (alternative < 0 || name.Kind == Kind.Choice) {
                start = _token.Start;
                alternative = _document.AddRow(SyntaxKind.RailroadAlternative, Span(start, start), row, -1);
            }

            if (!Function(alternative, depth + 1))
                return false;
            End(alternative, start);
        }
        while (name.Kind is Kind.Sequence or Kind.Choice && Eat(Kind.Comma));
        return Expect(Kind.RightParen, DiagnosticCode.UnbalancedBracket) && End(row, name.Start);
    }

    /// <summary>ABNF's <c>n*m</c>, where neither number is needed, or <c>n</c> for exactly that often.</summary>
    private static (int Minimum, int Maximum) Times(ReadOnlySpan<char> text) {
        int star = text.IndexOf('*');
        if (star < 0)
            return (Integer(text), Integer(text));
        return (Integer(text[..star]), star + 1 < text.Length ? Integer(text[(star + 1)..]) : -1);

        static int Integer(ReadOnlySpan<char> digits) {
            return digits.IsEmpty ? 0 : int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int value) ? value : int.MaxValue;
        }
    }

    // ----- tokens

    private Token Lex() {
        Trivia();
        int start = _at;
        if (start >= _text.Length)
            return new(Kind.End, _text.Length, _text.Length);
        char c = _text[start];
        Kind kind;
        (kind, _at) = char.IsAsciiLetter(c) || (c == '_' && _notation != RailroadNotation.Abnf) ? Word(start) : Symbol(c, start);
        return new(kind, start, _at);
    }

    /// <summary>Blanks, comments and fenced YAML. ABNF's semicolon starts a comment unless its line ends behind it.</summary>
    private void Trivia() {
        while (_at < _text.Length) {
            ReadOnlySpan<char> rest = _text[_at..];
            int length = rest[0] switch {
                '\t' or ' ' or '\r' or '\n' => rest.IndexOfAnyExcept(s_blanks) is var end and >= 0 ? end : rest.Length,
                '%' when rest.StartsWith("%%") => rest.IndexOf('\n'),
                '#' when _notation == RailroadNotation.Peg => rest.IndexOf('\n'),
                ';' when _notation == RailroadNotation.Abnf && rest[1..].IndexOf('\n') > 0 => rest.IndexOf('\n'),
                '/' when _notation is RailroadNotation.Functions or RailroadNotation.Ebnf && rest.StartsWith("/*") => Closed(rest, "*/"),
                '(' when _notation == RailroadNotation.Ebnf && rest.StartsWith("(*") => Closed(rest, "*)"),
                '-' => LangiumTokens.Yaml(_text, _at) - _at,
                _ => 0,
            };
            if (length <= 0)
                return;
            _at += length;
        }

        static int Closed(ReadOnlySpan<char> rest, ReadOnlySpan<char> close) {
            return rest[2..].IndexOf(close) is var at and >= 0 ? at + 4 : 0;
        }
    }

    private (Kind, int) Word(int start) {
        ReadOnlySpan<char> rest = _text[start..];
        if (Header(rest, out RailroadNotation syntax) is var header and > 0 && syntax == _notation && rest[..header].EndsWith("-beta"))
            return (Kind.Header, start + header);
        int length = rest.IndexOfAnyExcept(_notation == RailroadNotation.Abnf ? s_abnfName : s_name);
        Kind function = _notation != RailroadNotation.Functions ? Kind.Name : rest[..length] switch {
            "nonterminal" => Kind.NonTerminal,
            "zeroOrMore" => Kind.ZeroOrMore,
            "oneOrMore" => Kind.OneOrMore,
            "sequence" => Kind.Sequence,
            "optional" => Kind.Optional,
            "terminal" => Kind.Terminal,
            "special" => Kind.Description,
            "choice" => Kind.Choice,
            _ => Kind.Name,
        };
        if (function != Kind.Name)
            return (function, start + length);
        return LangiumTokens.Accessibility(_text, start, out LangiumText text, ref _unclosed) is var end and >= 0
            ? (text switch { LangiumText.Title => Kind.Title, LangiumText.AccTitle => Kind.AccTitle, _ => Kind.AccDescr }, end)
            : (Kind.Name, start + length);
    }

    private readonly (Kind, int) Symbol(char c, int start) {
        int next = start + 1;
        char after = next < _text.Length ? _text[next] : '\0';
        switch (c) {
            case ';':
                return (Kind.Semicolon, next);
            case '(':
                return (Kind.LeftParen, next);
            case ')':
                return (Kind.RightParen, next);
            case '"' or '\'' when StringEnd(start) is var end and > 0:
                return (Kind.String, end);
        }

        Kind kind = (_notation, c) switch {
            (not RailroadNotation.Peg, '=') => Kind.Define,
            (RailroadNotation.Functions or RailroadNotation.Ebnf, ',') => Kind.Comma,
            (RailroadNotation.Ebnf, '|') or (RailroadNotation.Abnf or RailroadNotation.Peg, '/') => Kind.Separator,
            (RailroadNotation.Ebnf or RailroadNotation.Abnf, '[') => Kind.LeftBracket,
            (RailroadNotation.Ebnf or RailroadNotation.Abnf, ']') => Kind.RightBracket,
            (RailroadNotation.Ebnf, '{') => Kind.LeftBrace,
            (RailroadNotation.Ebnf, '}') => Kind.RightBrace,
            (RailroadNotation.Ebnf, '-') => Kind.Minus,
            (RailroadNotation.Ebnf or RailroadNotation.Peg, '?') => Kind.Question,
            (RailroadNotation.Ebnf or RailroadNotation.Peg, '*') => Kind.Star,
            (RailroadNotation.Ebnf or RailroadNotation.Peg, '+') => Kind.Plus,
            (RailroadNotation.Peg, '&') => Kind.And,
            (RailroadNotation.Peg, '!') => Kind.Not,
            (RailroadNotation.Peg, '.') => Kind.Dot,
            _ => Kind.Error,
        };
        return (_notation, c) switch {
            (RailroadNotation.Ebnf, ':') when _text[next..].StartsWith(":=") => (Kind.Define, next + 2),
            (RailroadNotation.Peg, '<') when after == '-' => (Kind.Define, next + 1),
            (RailroadNotation.Ebnf, '?') when SpecialEnd(start) is var end and > 0 => (Kind.Special, end),
            (RailroadNotation.Abnf, '%') when after is 'x' or 'X' or 'd' or 'D' or 'b' or 'B' && NumberEnd(next + 1) is var end and > 0 => (Kind.Number, end),
            (RailroadNotation.Abnf, '*') => (Kind.Repeat, Run(next, s_digits)),
            (RailroadNotation.Abnf, >= '0' and <= '9') => (Kind.Repeat, Run(next, s_digits) is var digits && _text[digits] == '*' ? Run(digits + 1, s_digits) : digits),
            _ => (kind, next),
        };
    }

    /// <summary>The end of the characters of <paramref name="values"/> from <paramref name="at"/>; the text's line break ends them.</summary>
    private readonly int Run(int at, SearchValues<char> values) => _text[at..].IndexOfAnyExcept(values) is var length and >= 0 ? at + length : _text.Length;

    /// <summary>
    /// The end of the string at <paramref name="start"/>, or 0 when it does not close. A backslash escapes, but not in ABNF (which
    /// has double quotes only) and not before a line break.
    /// </summary>
    private readonly int StringEnd(int start) {
        char quote = _text[start];
        if (_notation == RailroadNotation.Abnf)
            return quote == '"' && _text[(start + 1)..].IndexOf('"') is var close and >= 0 ? start + close + 2 : 0;
        for (int at = start + 1; _text[at..].IndexOfAny(quote, '\\') is var length and >= 0; at++) {
            at += length;
            if (_text[at] == quote)
                return at + 1;
            if (_text[++at] is '\n' or '\r' or '\u2028' or '\u2029')
                return 0;
        }
        return 0;
    }

    /// <summary><c>? text ?</c>, with something in it and no semicolon: its end, or 0.</summary>
    private readonly int SpecialEnd(int start) {
        int length = _text[(start + 1)..].IndexOfAny('?', ';');
        return length < 0 || _text[start + 1 + length] == ';' || JavaScriptWhitespace.TrimStart(_text.Slice(start + 1, length)).IsEmpty ? 0 : start + length + 2;
    }

    /// <summary>Hexadecimal digits in a list (<c>.</c>) or range (<c>-</c>): their end, or 0 without any.</summary>
    private readonly int NumberEnd(int start) {
        int end = Run(start, s_hex);
        if (end == start)
            return 0;
        while (_text[end] is '-' or '.' && Run(end + 1, s_hex) is var part && part > end + 1)
            end = part;
        return end;
    }
}
