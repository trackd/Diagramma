namespace Diagramma.Mermaid.Diagrams.Requirement;

/// <summary>
/// Requirement parser: Mermaid 13's requirement lexer (the start conditions and rule order of v12's
/// <c>requirementDiagram.jison</c>) over the <see cref="JisonText"/> view, and its grammar:
/// <code>
/// start     = RD NEWLINE statement*
/// statement = box | name ( STYLE_SEPARATOR idList | relation ) | accTitle | accDescr | direction | style | classDef | class
/// box       = kind name [ STYLE_SEPARATOR idList ] STRUCT_START NEWLINE ( field NEWLINE )* STRUCT_STOP
/// relation  = ( LINE rel END_ARROW_R | END_ARROW_L rel LINE ) name
/// name      = unqString | '"' qString '"'
/// </code>
/// <c>unqString</c> is <c>\w[^:,\r\n{&lt;&gt;\-=]*</c>, trimmed: an unquoted name or value ends at its first dash, and what follows
/// is an error. Keywords are case-insensitive and end at a word boundary, so a keyword is never a name or a value unless quoted. A line
/// break after trailing blanks counts only where the grammar needs one. A malformed statement reports one diagnostic and
/// parsing resumes at the next line break.
/// </summary>
internal ref struct RequirementSyntaxParser {
    private enum Kind : byte {
        Title, AccTitle, AccTitleValue, AccDescr, AccDescrValue, AccDescrOpen, AccDescrMultilineValue, AccDescrClose,
        DirectionTB, DirectionBT, DirectionRL, DirectionLR, NewlineAfterBlank, Eof, Rd, StructStart, StructStop, StyleSeparator,
        ColonSep, Id, Text, Risk, VerifyMethod, Requirement, FunctionalRequirement, InterfaceRequirement, PerformanceRequirement,
        PhysicalRequirement, DesignConstraint, LowRisk, MedRisk, HighRisk, VerifyAnalysis, VerifyDemonstration, VerifyInspection,
        VerifyTest, Element, Contains, Copies, Derives, Satisfies, Verifies, Refines, Traces, Type, DocRef, Style, ClassDef,
        Class, EndArrowL, EndArrowR, Line, Quote, QString, UnqString, Alpha, Comma, Colon, Semicolon, Percent, Minus, Brkt,
        StyleEnd, Newline, Error, EndOfInput,
    }

    private const string UnquotedMessage =
        "An unquoted name or value starts with a letter, a digit or '_', is not a keyword and has no ':', ',', '{', '<', '>', '-' or '='. Put it in quotes, such as \"renderer-help\".";

    private enum State : byte { Initial, String, Style, AccTitle, AccDescr, AccDescrMultiline }

    private readonly record struct Token(Kind Kind, int Start, int End);

    /// <summary>A name or text value: <see cref="Start"/>..<see cref="End"/> is its text, <see cref="OuterStart"/>..<see cref="OuterEnd"/> its quotes too.</summary>
    private readonly record struct Name(int Start, int End, int OuterStart, int OuterEnd, bool Quoted);

    /// <summary>The keyword rules in Mermaid's order, lower-case.</summary>
    private static readonly (string Word, Kind Kind)[] s_keywords = [
        ("requirementdiagram", Kind.Rd), ("id", Kind.Id), ("text", Kind.Text), ("risk", Kind.Risk), ("verifymethod", Kind.VerifyMethod),
        ("requirement", Kind.Requirement), ("functionalrequirement", Kind.FunctionalRequirement),
        ("interfacerequirement", Kind.InterfaceRequirement), ("performancerequirement", Kind.PerformanceRequirement),
        ("physicalrequirement", Kind.PhysicalRequirement), ("designconstraint", Kind.DesignConstraint), ("low", Kind.LowRisk),
        ("medium", Kind.MedRisk), ("high", Kind.HighRisk), ("analysis", Kind.VerifyAnalysis), ("demonstration", Kind.VerifyDemonstration),
        ("inspection", Kind.VerifyInspection), ("test", Kind.VerifyTest), ("element", Kind.Element), ("contains", Kind.Contains),
        ("copies", Kind.Copies), ("derives", Kind.Derives), ("satisfies", Kind.Satisfies), ("verifies", Kind.Verifies),
        ("refines", Kind.Refines), ("traces", Kind.Traces), ("type", Kind.Type), ("docref", Kind.DocRef), ("style", Kind.Style),
        ("classdef", Kind.ClassDef), ("class", Kind.Class),
    ];

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private readonly JisonText _jison;
    private readonly ReadOnlySpan<char> _text;
    /// <summary>The length of the text, the appended line break included.</summary>
    private readonly int _n;
    /// <summary>The length of the text without the appended line break.</summary>
    private readonly int _len;
    private PooledBuffer<Token> _tokens;

    // lexer
    private int _p;
    private State _state;
    /// <summary>The state stack, four bits a state.</summary>
    private int _stack;
    /// <summary>Whether only blanks precede <see cref="_p"/> on its line.</summary>
    private bool _clean;

    // grammar
    private int _pos;
    private int _mark;
    private int _last;
    private bool _ended;
    private bool _exhausted;
    private bool _failed;
    private int _diagram;
    private int _definition;
    private int _fields;
    /// <summary>The names a requirement and an element both have: the later definition's row and the earlier one's.</summary>
    private List<(int Row, int Other)>? _shared;

    private RequirementSyntaxParser(MermaidDocument document, JisonText jison) {
        _source = document.SourceText;
        _document = document;
        _jison = jison;
        _text = jison.Text.AsSpan(0, jison.Length);
        _n = jison.Length;
        _len = jison.Length - 1;
        _clean = true;
        _diagram = -1;
        _definition = -1;
    }

    internal static void Parse(MermaidDocument document) {
        var jison = JisonText.Build(document, v12Directives: false);
        var parser = new RequirementSyntaxParser(document, jison);
        try {
            parser.Lex();
            parser.Run();
        }
        finally {
            parser._tokens.Release();
            jison.Release();
        }
    }

    private readonly int Add<T>(SyntaxKind kind, SourceSpan span, int parent, in T data) where T : struct {
        int payload = _document.Table<T>().Items.Add(data);
        return _document.AddRow(kind, span, parent, payload);
    }

    private readonly SourceSpan Span(int start, int end) => _jison.Span(start, end, _source.Length);

    private readonly ref T Data<T>(int row) where T : struct => ref _document.Table<T>().Items[_document.Row(row).Payload];

    // ----- lexer ------------------------------------------------------------------------------------------------------------

    private static bool IsWord(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';

    private static bool IsSpace(char c) => JavaScriptWhitespace.IsSpace(c);

    private static bool IsLineEnd(char c) => c is '\n' or '\r' or '\u2028' or '\u2029';

    private static bool IsUnqStop(char c) => c is ':' or ',' or '\r' or '\n' or '{' or '<' or '>' or '-' or '=';

    private readonly char At(int i) => i < _n ? _text[i] : '\0';

    /// <summary>Whether <paramref name="word"/> (lower-case ASCII) is at <paramref name="q"/>, ASCII letters in any case.</summary>
    private readonly bool Literal(ReadOnlySpan<char> word, int q) {
        if (q + word.Length > _n)
            return false;
        for (int k = 0; k < word.Length; k++) {
            char c = _text[q + k];
            if ((char.IsAsciiLetterUpper(c) ? (char)(c | 0x20) : c) != word[k])
                return false;
        }
        return true;
    }

    private readonly int Spaces(int q) {
        while (q < _n && IsSpace(_text[q]))
            q++;
        return q;
    }

    private readonly int Until(char c, int q) => _text[q.._n].IndexOf(c) is var at and >= 0 ? q + at : _n;

    private readonly int Newlines(int q) {
        int e = q + 1;
        while (e < _n && _text[e] == '\n')
            e++;
        return e;
    }

    private void Push(State state) {
        _stack = (_stack << 4) | (int)_state;
        _state = state;
    }

    private void Pop() {
        _state = (State)(_stack & 0xF);
        _stack >>= 4;
    }

    /// <summary>Moves to <paramref name="to"/>, noting whether only blanks then precede it on its line.</summary>
    private void Advance(int to) {
        for (int i = to - 1; i >= _p; i--) {
            char c = _text[i];
            if (c == '\n') {
                _clean = true;
                break;
            }
            if (!IsSpace(c)) {
                _clean = false;
                break;
            }
        }
        _p = to;
    }

    private void Emit(Kind kind, int start, int end) => Emit(kind, start, end, end);

    private void Emit(Kind kind, int start, int end, int consumed) {
        _tokens.Add(new Token(kind, start, end));
        Advance(consumed);
    }

    private void Lex() {
        while (_p < _n) {
            char c = _text[_p];
            switch (_state) {
                case State.Initial:
                    Initial(c);
                    break;
                case State.String:
                    if (c == '"') {
                        Pop();
                        Emit(Kind.Quote, _p, _p + 1);
                    }
                    else {
                        Emit(Kind.QString, _p, Until('"', _p));
                    }

                    break;
                case State.Style:
                    Style(c);
                    break;
                case State.AccTitle or State.AccDescr: {
                    Kind kind = _state == State.AccTitle ? Kind.AccTitleValue : Kind.AccDescrValue;
                    Pop();
                    Emit(kind, _p, Until('\n', _p));
                    break;
                }
                default:
                    if (c == '}') {
                        Pop();
                        Emit(Kind.AccDescrClose, _p, _p + 1);
                    }
                    else {
                        Emit(Kind.AccDescrMultilineValue, _p, Until('}', _p));
                    }

                    break;
            }
        }
        Kind? final = _state switch {
            State.Initial => Kind.Eof,
            State.String => Kind.QString,
            State.AccTitle => Kind.AccTitleValue,
            State.AccDescr => Kind.AccDescrValue,
            State.AccDescrMultiline => Kind.AccDescrMultilineValue,
            _ => null,
        };
        if (final is { } end)
            _tokens.Add(new Token(end, _len, _len));
    }

    private void Initial(char c) {
        char lc = char.IsAsciiLetterUpper(c) ? (char)(c | 0x20) : c;
        if ((lc == 't' && Title()) || (lc == 'a' && Accessible()) || (_clean && lc == 'd' && Direction()))
            return;
        if (c == '\n') {
            Emit(Kind.Newline, _p, Newlines(_p));
            return;
        }
        if (IsSpace(c)) {
            BlankRun();
            return;
        }
        if (c is '#' or '%') {
            // A comment: trivia, not a token.
            Advance(Until('\n', _p));
            return;
        }
        if (Keyword(lc) || Punctuation(c))
            return;
        if (IsWord(c)) {
            int e = _p + 1;
            while (e < _n && !IsUnqStop(_text[e]))
                e++;
            int t = e;
            while (IsSpace(_text[t - 1]))
                t--;
            Emit(Kind.UnqString, _p, t, e);
            return;
        }
        Emit(Kind.Error, _p, CodePointEnd(_p));
    }

    private readonly int CodePointEnd(int q) => char.IsHighSurrogate(_text[q]) && q + 1 < _n && char.IsLowSurrogate(_text[q + 1]) ? q + 2 : q + 1;

    private bool Punctuation(char c) {
        switch (c) {
            case '{':
                Emit(Kind.StructStart, _p, _p + 1);
                return true;
            case '}':
                Emit(Kind.StructStop, _p, _p + 1);
                return true;
            case ':':
                if (At(_p + 1) == ':' && At(_p + 2) == ':')
                    Emit(Kind.StyleSeparator, _p, _p + 3);
                else
                    Emit(Kind.ColonSep, _p, _p + 1);
                return true;
            case '<' when At(_p + 1) == '-':
                Emit(Kind.EndArrowL, _p, _p + 2);
                return true;
            case '-':
                if (At(_p + 1) == '>')
                    Emit(Kind.EndArrowR, _p, _p + 2);
                else
                    Emit(Kind.Line, _p, _p + 1);
                return true;
            case '"':
                Push(State.String);
                Emit(Kind.Quote, _p, _p + 1);
                return true;
            case ',':
                Emit(Kind.Comma, _p, _p + 1);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Blanks: skipped at a line start, else up to a line break, which is then one of its own kind.</summary>
    private void BlankRun() {
        if (_clean) {
            Advance(Spaces(_p));
            return;
        }
        int e = _p + 1;
        while (e < _n && IsSpace(_text[e]) && _text[e] != '\n')
            e++;
        Advance(e);
        if (At(e) == '\n')
            Emit(Kind.NewlineAfterBlank, e, Newlines(e));
    }

    /// <summary><c>title</c>, one blank or line break, then <c>[^#\n;]+</c>: a token no rule takes.</summary>
    private bool Title() {
        if (!Literal("title", _p) || !IsSpace(At(_p + 5)))
            return false;
        int e = _p + 6;
        while (e < _n && _text[e] is not ('#' or '\n' or ';'))
            e++;
        if (e == _p + 6)
            return false;
        Emit(Kind.Title, _p, e);
        return true;
    }

    private bool Accessible() {
        bool title = Literal("acctitle", _p);
        if (!title && !Literal("accdescr", _p))
            return false;
        int j = Spaces(_p + 8);
        char mark = At(j);
        if (mark == ':') {
            Push(title ? State.AccTitle : State.AccDescr);
            Emit(title ? Kind.AccTitle : Kind.AccDescr, _p, Spaces(j + 1));
            return true;
        }
        if (mark == '{' && !title) {
            Push(State.AccDescrMultiline);
            Emit(Kind.AccDescrOpen, _p, Spaces(j + 1));
            return true;
        }
        return false;
    }

    /// <summary><c>direction</c>, blanks and <c>TB</c>, <c>BT</c>, <c>RL</c> or <c>LR</c> at a line start; the rest of the line lexes as usual.</summary>
    private bool Direction() {
        if (!Literal("direction", _p))
            return false;
        int w = _p + 9;
        while (w < _n && IsSpace(_text[w]) && !IsLineEnd(_text[w]))
            w++;
        if (w == _p + 9 || IsWord(At(w + 2)))
            return false;
        Kind kind = Literal("tb", w) ? Kind.DirectionTB : Literal("bt", w) ? Kind.DirectionBT : Literal("rl", w) ? Kind.DirectionRL
            : Literal("lr", w) ? Kind.DirectionLR : Kind.Error;
        if (kind == Kind.Error)
            return false;
        Emit(kind, _p, w + 2);
        return true;
    }

    private bool Keyword(char lc) {
        foreach ((string word, Kind kind) in s_keywords) {
            if (word[0] != lc || !Literal(word, _p) || IsWord(At(_p + word.Length)))
                continue;
            if (kind is Kind.Style or Kind.ClassDef or Kind.Class)
                Push(State.Style);
            Emit(kind, _p, _p + word.Length);
            return true;
        }
        return false;
    }

    private void Style(char c) {
        if (IsWord(c)) {
            int e = _p + 1;
            while (IsWord(At(e)))
                e++;
            Emit(Kind.Alpha, _p, e);
            return;
        }
        switch (c) {
            case ':':
                Emit(Kind.Colon, _p, _p + 1);
                return;
            case ';':
                Emit(Kind.Semicolon, _p, _p + 1);
                return;
            case '%':
                Emit(Kind.Percent, _p, _p + 1);
                return;
            case '-':
                Emit(Kind.Minus, _p, _p + 1);
                return;
            case '#':
                Emit(Kind.Brkt, _p, _p + 1);
                return;
            case ' ': {
                int e = _p + 1;
                while (At(e) == ' ')
                    e++;
                Advance(e);
                return;
            }
            case '"':
                Push(State.String);
                Emit(Kind.Quote, _p, _p + 1);
                return;
            case '\n':
                Pop();
                Emit(Kind.StyleEnd, _p, _p + 1);
                return;
            case ',':
                Emit(Kind.Comma, _p, _p + 1);
                return;
            default:
                Emit(Kind.Error, _p, CodePointEnd(_p));
                return;
        }
    }

    // ----- grammar ----------------------------------------------------------------------------------------------------------

    private readonly Token Current => _pos < _tokens.Count ? _tokens[_pos] : new Token(Kind.EndOfInput, _len, _len);

    private readonly Kind K => _pos < _tokens.Count ? _tokens[_pos].Kind : Kind.EndOfInput;

    private readonly Kind Peek => _pos + 1 < _tokens.Count ? _tokens[_pos + 1].Kind : Kind.EndOfInput;

    private static bool IsNewline(Kind kind) => kind is Kind.Newline or Kind.NewlineAfterBlank;

    private static bool IsBoundary(Kind kind) => kind is Kind.EndOfInput or Kind.Newline or Kind.NewlineAfterBlank or Kind.StyleEnd or Kind.Eof;

    private static bool IsRequirementKind(Kind kind) => kind is >= Kind.Requirement and <= Kind.DesignConstraint;

    private static bool IsDirection(Kind kind) => kind is >= Kind.DirectionTB and <= Kind.DirectionLR;

    private static bool IsStylePart(Kind kind) => kind is Kind.Alpha or Kind.Colon or Kind.Brkt or Kind.Minus or Kind.Semicolon;

    /// <summary>What ends a body left open: a statement keyword or the end of the text.</summary>
    private static bool EndsBody(Kind kind) => IsRequirementKind(kind) || IsDirection(kind) || kind is Kind.Element or Kind.Style or Kind.ClassDef
        or Kind.Class or Kind.AccTitle or Kind.AccDescr or Kind.AccDescrOpen or Kind.Eof or Kind.EndOfInput;

    /// <summary>Steps over a style statement's line end, an empty <c>accDescr {}</c> and, unless <paramref name="newlines"/>, a line break after blanks.</summary>
    private void SkipSoft(bool newlines) {
        while (true) {
            Kind kind = K;
            if (kind == Kind.StyleEnd || (kind == Kind.NewlineAfterBlank && !newlines))
                _pos++;
            else if (kind == Kind.AccDescrOpen && Peek == Kind.AccDescrClose)
                _pos += 2;
            else
                return;
        }
    }

    private bool In(Kind kind) {
        SkipSoft(false);
        return K == kind;
    }

    private Token Consume() {
        Token token = Current;
        _pos++;
        _mark = _pos;
        _last = token.End;
        return token;
    }

    /// <summary>Reports the token at the cursor, rewinding to a style statement's line end the statement crossed.</summary>
    private bool Fail(DiagnosticCode code, string? message = null) {
        Token token = Current;
        int end = IsNewline(token.Kind) || token.Kind is Kind.Eof or Kind.EndOfInput ? token.Start : token.End;
        if (message is null)
            _document.Error(Span(token.Start, end), code);
        else
            _document.Report(DiagnosticSeverity.Error, Span(token.Start, end), code, message, default);
        _failed = true;
        for (int j = _mark; j < _pos; j++) {
            if (_tokens[j].Kind == Kind.StyleEnd) {
                _pos = j;
                break;
            }
        }
        return false;
    }

    /// <summary>Reports text that an unquoted name or value cannot hold, and says to quote it; a name or value that is missing is only unexpected.</summary>
    private bool FailUnquoted(DiagnosticCode code) =>
        Fail(code, IsBoundary(K) || K is Kind.StructStart or Kind.StructStop ? null : UnquotedMessage);

    private bool Newline() {
        SkipSoft(true);
        if (!IsNewline(K))
            return Fail(DiagnosticCode.UnexpectedToken);
        _pos++;
        _mark = _pos;
        return true;
    }

    /// <summary>After a statement: on failure, skips to the boundary; always makes progress.</summary>
    private void Recover(int from, bool ok, bool body) {
        if (!ok) {
            while (!IsBoundary(K) && !(body && K == Kind.StructStop))
                _pos++;
        }
        if (_pos == from && !IsBoundary(K) && !(body && K == Kind.StructStop))
            _pos++;
    }

    private void Run() {
        Header();
        while (true) {
            Kind kind = K;
            if (kind == Kind.EndOfInput)
                break;
            if (kind is Kind.NewlineAfterBlank or Kind.StyleEnd or Kind.Newline) {
                _pos++;
                continue;
            }
            if (kind == Kind.Eof) {
                _ended = true;
                _pos++;
                continue;
            }
            int from = _mark = _pos;
            Recover(from, Statement(), body: false);
        }
        if (!_ended && !_exhausted && !_failed)
            _document.Error(new SourceSpan(_source.Length, 0), DiagnosticCode.UnexpectedToken);
        ReportShared();
    }

    /// <summary>Mermaid 13's one <c>REQUIREMENT_SHARED_NAME</c> warning, over the first later definition (parser/builder.ts sharedWarning).</summary>
    private readonly void ReportShared() {
        if (_shared is null)
            return;
        var related = new DiagnosticRelatedInformation[_shared.Count * 2];
        for (int i = 0; i < _shared.Count; i++) {
            (int row, int other) = _shared[i];
            string name = NameAt(row);
            related[i] = new(_document.Row(row).Span, Message(name));
            related[_shared.Count + i] = new(_document.Row(other).Span, $"Other definition of \"{name}\".");
        }
        string first = NameAt(_shared[0].Row);
        _document.Report(DiagnosticSeverity.Warning, related[0].Span, DiagnosticCode.DuplicateIdentifier, _shared.Count == 1 ? Message(first)
            : $"{_shared.Count} names are each used by a requirement and an element (the first: \"{first}\"): both boxes are drawn, and relations, `style` and `class` reach the requirement.", related);

        static string Message(string name) {
            return $"A requirement and an element are both named \"{name}\": both are drawn, and relations, `style` and `class` naming \"{name}\" reach the requirement.";
        }
    }

    private readonly string NameAt(int row) => _document.Text(Data<RequirementDefinitionData>(row).Name).ToString();

    private void Header() {
        Token first = Current;
        int keywordEnd = first.Kind == Kind.Rd ? first.End : first.Start;
        SourceSpan keyword = Span(first.Start, keywordEnd);
        _diagram = Add(SyntaxKind.RequirementDiagram, SourceSpan.FromBounds(keyword.Start, _source.Length), 0, new RequirementDiagramData { Keyword = keyword });
        if (!In(Kind.Rd)) {
            int from = _mark = _pos;
            Recover(from, Fail(DiagnosticCode.ExpectedHeader), body: false);
            return;
        }
        Consume();
        if (K == Kind.Newline) {
            _pos++;
            return;
        }
        Newline();
    }

    private bool Statement() {
        Kind kind = K;
        if (IsRequirementKind(kind) || kind == Kind.Element)
            return Box(kind);
        if (kind is Kind.UnqString or Kind.Quote)
            return NameStatement();
        if (kind is Kind.AccTitle or Kind.AccDescr)
            return AccessibleStatement(kind == Kind.AccTitle);
        if (kind == Kind.AccDescrOpen)
            return AccessibleBlock();
        if (IsDirection(kind))
            return DirectionStatement();
        if (kind is Kind.Style or Kind.ClassDef)
            return StyleStatement(kind == Kind.Style);
        if (kind == Kind.Class)
            return ClassStatement();
        // A name that ends a relation stops at its first dash too.
        return Fail(DiagnosticCode.UnexpectedToken, kind == Kind.Line && _pos > 0 && _tokens[_pos - 1].Kind == Kind.UnqString ? UnquotedMessage : null);
    }

    private bool ReadName(out Name name, DiagnosticCode code = DiagnosticCode.UnexpectedToken) {
        name = default;
        SkipSoft(false);
        if (K == Kind.UnqString) {
            Token token = Consume();
            name = new Name(token.Start, token.End, token.Start, token.End, false);
            return true;
        }
        if (K != Kind.Quote)
            return FailUnquoted(code);
        Token open = Consume();
        if (K == Kind.Quote)
            return Fail(DiagnosticCode.InvalidIdentifier);
        if (K != Kind.QString)
            return UnclosedString(open);
        Token value = Consume();
        if (K != Kind.Quote)
            return UnclosedString(open);
        Token close = Consume();
        name = new Name(value.Start, value.End, open.Start, close.End, true);
        return true;
    }

    private bool UnclosedString(Token open) {
        _document.Error(Span(open.Start, open.End), DiagnosticCode.UnterminatedString);
        _failed = true;
        _exhausted = true;
        return false;
    }

    /// <summary>An <c>idList</c>: items separated by commas; <paramref name="start"/>..<paramref name="end"/> spans them.</summary>
    private bool IdList(out int start, out int end, DiagnosticCode code) {
        start = end = 0;
        bool first = true;
        do {
            if (!first)
                Consume();
            SkipSoft(false);
            int item;
            if (K == Kind.Alpha) {
                Token token = Consume();
                (item, end) = (token.Start, token.End);
            }
            else if (ReadName(out Name name, code)) {
                (item, end) = (name.OuterStart, name.OuterEnd);
            }
            else {
                return false;
            }

            if (first)
                start = item;
            first = false;
        }
        while (In(Kind.Comma));
        return true;
    }

    private bool Box(Kind keywordKind) {
        bool element = keywordKind == Kind.Element;
        Token keyword = Consume();
        int header = BoxHeader(out Name name, out int classStart, out int classEnd);
        if (header < 0)
            return false;
        if (name.OuterEnd == 0) {
            // No name: the body is read for recovery only.
            Body(element);
            return false;
        }
        RequirementKind kind = keywordKind switch {
            Kind.FunctionalRequirement => RequirementKind.FunctionalRequirement,
            Kind.InterfaceRequirement => RequirementKind.InterfaceRequirement,
            Kind.PerformanceRequirement => RequirementKind.PerformanceRequirement,
            Kind.PhysicalRequirement => RequirementKind.PhysicalRequirement,
            Kind.DesignConstraint => RequirementKind.DesignConstraint,
            Kind.Element => RequirementKind.Element,
            _ => RequirementKind.Requirement,
        };
        SourceSpan nameSpan = Span(name.Start, name.End);
        bool duplicate = FindDefinition(_document, _document.Text(nameSpan), element) >= 0;
        if (duplicate)
            _document.Report(DiagnosticSeverity.Warning, nameSpan, DiagnosticCode.DuplicateIdentifier);
        Token open = Current;
        _definition = Add(SyntaxKind.RequirementDefinition, Span(keyword.Start, open.End), _diagram, new RequirementDefinitionData {
            Keyword = Span(keyword.Start, keyword.End),
            Name = nameSpan,
            Class = classStart < classEnd ? Span(classStart, classEnd) : default,
            Kind = kind,
            IsQuoted = name.Quoted,
            IsDuplicate = duplicate,
        });
        if (!duplicate) {
            int first = _document.FindId(_document.Text(nameSpan));
            if (first < 0) {
                _document.AddId(nameSpan, _definition);
            }
            else {
                _document.Table<RequirementDefinitionData>().Items[_document.Row(first).Payload].Other = _definition;
                (_shared ??= []).Add((_definition, first));
            }
        }
        _fields = 0;
        Body(element);
        _definition = -1;
        return header > 0;
    }

    /// <summary>
    /// <c>name [::: idList]</c> up to the <c>{</c>: 1 when read, 0 when malformed but its <c>{</c> follows on the line (or after
    /// line breaks), so the body is still read, -1 when there is no body.
    /// </summary>
    private int BoxHeader(out Name name, out int classStart, out int classEnd) {
        classStart = classEnd = 0;
        bool ok = ReadName(out name);
        bool unquoted = !name.Quoted;
        if (ok && In(Kind.StyleSeparator)) {
            unquoted = false;
            Consume();
            ok = IdList(out classStart, out classEnd, DiagnosticCode.InvalidIdentifier);
        }
        if (ok && In(Kind.StructStart))
            return 1;
        if (ok && unquoted)
            FailUnquoted(DiagnosticCode.UnexpectedToken);
        else if (ok)
            Fail(DiagnosticCode.UnexpectedToken);
        if (_exhausted)
            return -1;
        while (!IsBoundary(K) && K != Kind.StructStart)
            _pos++;
        if (K == Kind.StructStart)
            return 0;
        int back = _pos;
        while (IsNewline(K))
            _pos++;
        if (K == Kind.StructStart)
            return 0;
        _pos = back;
        return -1;
    }

    private void Body(bool element) {
        Token brace = Consume();
        int from = _mark = _pos;
        bool ok = K != Kind.StructStop ? Newline() : Fail(DiagnosticCode.UnexpectedToken);
        Recover(from, ok, body: true);
        while (true) {
            Kind kind = K;
            if (IsNewline(kind) || kind == Kind.StyleEnd) {
                _pos++;
                continue;
            }
            if (kind == Kind.AccDescrOpen && Peek == Kind.AccDescrClose) {
                SkipSoft(true);
                continue;
            }
            if (kind == Kind.StructStop) {
                Consume();
                if (_definition >= 0) {
                    ref SyntaxRow row = ref _document.Row(_definition);
                    row.Span = SourceSpan.FromBounds(row.Span.Start, Span(_last - 1, _last).End);
                    Data<RequirementDefinitionData>(_definition).IsClosed = true;
                }
                return;
            }
            if (EndsBody(kind)) {
                if (!_exhausted) {
                    _document.Error(Span(brace.Start, brace.End), DiagnosticCode.UnclosedBlock); // Mermaid's UNCLOSED_BLOCK is at the `{`
                    _failed = true;
                }
                if (_definition >= 0) {
                    ref SyntaxRow row = ref _document.Row(_definition);
                    row.Span = SourceSpan.FromBounds(row.Span.Start, Math.Max(row.Span.End, Span(_last - 1, _last).End));
                }
                return;
            }
            from = _mark = _pos;
            Recover(from, Field(element), body: true);
        }
    }

    private bool Field(bool element) {
        Kind key = K;
        bool own = element ? key is Kind.Type or Kind.DocRef : key is Kind.Id or Kind.Text or Kind.Risk or Kind.VerifyMethod;
        if (!own)
            return Fail(DiagnosticCode.InvalidAttribute);
        Token keyToken = Consume();
        if (!In(Kind.ColonSep))
            return Fail(DiagnosticCode.InvalidAttribute);
        Consume();
        int valueStart, valueEnd;
        bool unquoted = false;
        if (key is Kind.Risk or Kind.VerifyMethod) {
            SkipSoft(false);
            bool valid = key == Kind.Risk ? K is >= Kind.LowRisk and <= Kind.HighRisk : K is >= Kind.VerifyAnalysis and <= Kind.VerifyTest;
            if (!valid)
                return Fail(DiagnosticCode.InvalidValue);
            Token value = Consume();
            (valueStart, valueEnd) = (value.Start, value.End);
        }
        else if (ReadName(out Name value)) {
            (valueStart, valueEnd) = (value.OuterStart, value.OuterEnd);
            unquoted = !value.Quoted;
        }
        else {
            return false;
        }

        RequirementFieldKind kind = key switch {
            Kind.Id => RequirementFieldKind.Id,
            Kind.Text => RequirementFieldKind.Text,
            Kind.Risk => RequirementFieldKind.Risk,
            Kind.VerifyMethod => RequirementFieldKind.VerifyMethod,
            Kind.Type => RequirementFieldKind.Type,
            _ => RequirementFieldKind.DocRef,
        };
        bool duplicate = (_fields & (1 << (int)kind)) != 0;
        _fields |= 1 << (int)kind;
        if (_definition >= 0) {
            Add(SyntaxKind.RequirementField, Span(keyToken.Start, valueEnd), _definition, new RequirementFieldData {
                Key = Span(keyToken.Start, keyToken.End),
                Value = Span(valueStart, valueEnd),
                Kind = kind,
                IsDuplicate = duplicate,
            });
        }

        SkipSoft(true);
        return unquoted && !IsNewline(K) ? FailUnquoted(DiagnosticCode.UnexpectedToken) : Newline();
    }

    /// <summary><c>name ::: idList</c>, or a relationship <c>a - rel -&gt; b</c> / <c>b &lt;- rel - a</c>.</summary>
    private bool NameStatement() {
        int start = Current.Start;
        if (!ReadName(out Name a))
            return false;
        if (In(Kind.StyleSeparator)) {
            Consume();
            if (!IdList(out int classStart, out int classEnd, DiagnosticCode.InvalidIdentifier))
                return false;
            int payload = _document.Table<StyleStatementData>().Items.Add(new StyleStatementData {
                Targets = Span(a.Start, a.End),
                Value = Span(classStart, classEnd),
                Flags = StyleFlags.Shorthand,
            });
            _document.AddRow(SyntaxKind.StyleClassAssignment, Span(start, _last), _diagram, payload);
            return true;
        }
        SkipSoft(false);
        if (K is not (Kind.Line or Kind.EndArrowL))
            return Fail(DiagnosticCode.InvalidEdge);
        // A dash right after an unquoted name is more likely part of it than the start of an arrow.
        bool joined = !a.Quoted && K == Kind.Line && Current.Start == a.End;
        bool left = Consume().Kind == Kind.EndArrowL;
        SkipSoft(false);
        RequirementRelationKind? relation = K switch {
            Kind.Contains => RequirementRelationKind.Contains,
            Kind.Copies => RequirementRelationKind.Copies,
            Kind.Derives => RequirementRelationKind.Derives,
            Kind.Satisfies => RequirementRelationKind.Satisfies,
            Kind.Verifies => RequirementRelationKind.Verifies,
            Kind.Refines => RequirementRelationKind.Refines,
            Kind.Traces => RequirementRelationKind.Traces,
            _ => null,
        };
        if (relation is not { } kind)
            return joined ? FailUnquoted(DiagnosticCode.InvalidEdge) : Fail(DiagnosticCode.InvalidEdge);
        Token rel = Consume();
        if (!In(left ? Kind.Line : Kind.EndArrowR))
            return Fail(DiagnosticCode.InvalidEdge);
        Consume();
        if (!ReadName(out Name b, DiagnosticCode.InvalidEdge))
            return false;
        (Name from, Name to) = left ? (b, a) : (a, b);
        Add(SyntaxKind.RequirementRelationship, Span(start, b.OuterEnd), _diagram, new RequirementRelationshipData {
            Source = Span(from.Start, from.End),
            Target = Span(to.Start, to.End),
            Relation = Span(rel.Start, rel.End),
            Kind = kind,
            IsReversed = left,
        });
        return true;
    }

    private bool AccessibleStatement(bool title) {
        Token keyword = Consume();
        Token value = Current;
        if (value.Kind != (title ? Kind.AccTitleValue : Kind.AccDescrValue))
            return Fail(DiagnosticCode.UnexpectedToken);
        Consume();
        if (value.Start == value.End && value.End >= _len) {
            _document.Error(Span(keyword.Start, keyword.End), DiagnosticCode.UnexpectedToken);
            _failed = true;
            _exhausted = true;
            return false;
        }
        SourceSpan span = SourceLines.Trim(_source, Span(value.Start, value.End).Start, Span(value.Start, value.End).End);
        Preamble.AddAccessible(_document, title, Span(keyword.Start, keyword.End).Start, span.IsEmpty ? Span(keyword.Start, keyword.End).End : span.End, span, multiline: false);
        return true;
    }

    private bool AccessibleBlock() {
        Token open = Consume();
        Token value = default;
        bool has = K == Kind.AccDescrMultilineValue;
        if (has)
            value = Consume();
        if (K != Kind.AccDescrClose) {
            _document.Error(Span(open.Start, open.End), DiagnosticCode.UnclosedDescription);
            _failed = true;
            _exhausted = true;
            return false;
        }
        Token close = Consume();
        if (has) {
            SourceSpan raw = Span(value.Start, value.End);
            Preamble.AddAccessible(_document, false, Span(open.Start, open.End).Start, Span(close.Start, close.End).End, SourceLines.Trim(_source, raw.Start, raw.End), multiline: true);
        }
        return true;
    }

    private bool DirectionStatement() {
        Token direction = Consume();
        Add(SyntaxKind.RequirementDirection, Span(direction.Start, direction.End), _diagram, new RequirementDirectionData { Value = Span(direction.End - 2, direction.End) });
        if (IsBoundary(K))
            return true;
        return Fail(DiagnosticCode.InvalidDirection);
    }

    /// <summary>Style parts and commas: <paramref name="start"/>..<paramref name="end"/> spans them.</summary>
    private bool Styles(out int start, out int end) {
        start = end = 0;
        bool first = true;
        do {
            if (!first)
                Consume();
            SkipSoft(false);
            if (!IsStylePart(K))
                return Fail(DiagnosticCode.InvalidStyle);
            if (first)
                start = Current.Start;
            first = false;
            end = Consume().End;
            while (true) {
                SkipSoft(false);
                if (!IsStylePart(K))
                    break;
                end = Consume().End;
            }
        }
        while (In(Kind.Comma));
        return true;
    }

    private bool StyleStatement(bool style) {
        Token keyword = Consume();
        if (!IdList(out int idStart, out int idEnd, DiagnosticCode.InvalidStyle) || !Styles(out int styleStart, out int styleEnd))
            return false;
        SourceSpan span = Span(keyword.Start, _last);
        StyleStatements.Statement(_document, style ? SyntaxKind.StyleStatement : SyntaxKind.StyleClassDefinition, span.Start, span.End, Span(idStart, idEnd), Span(styleStart, styleEnd), _diagram);
        return true;
    }

    private bool ClassStatement() {
        Token keyword = Consume();
        if (!IdList(out int idStart, out int idEnd, DiagnosticCode.InvalidStyle) || !IdList(out int classStart, out int classEnd, DiagnosticCode.InvalidIdentifier))
            return false;
        SourceSpan span = Span(keyword.Start, _last);
        StyleStatements.Statement(_document, SyntaxKind.StyleClassAssignment, span.Start, span.End, Span(idStart, idEnd), Span(classStart, classEnd), _diagram);
        return true;
    }

    /// <summary>The first definition named <paramref name="name"/>, or -1: the requirement, else the element; only the one <paramref name="element"/> asks for when it is set.</summary>
    internal static int FindDefinition(MermaidDocument document, ReadOnlySpan<char> name, bool? element = null) {
        int row = document.FindId(name);
        if (row < 0)
            return -1;
        ref RequirementDefinitionData data = ref document.Table<RequirementDefinitionData>().Items[document.Row(row).Payload];
        if (data.Kind == RequirementKind.Element == (element ?? false))
            return row;
        return data.Other > 0 ? data.Other : element is null ? row : -1;
    }
}
