namespace Diagramma.Mermaid.Diagrams.Block;

/// <summary>
/// Block parser: Mermaid 13's block lexer (the start conditions and rule order of v12's <c>block.jison</c>: case-sensitive, the
/// first rule in order wins, <c>[\s]+</c> takes line breaks) over the <see cref="JisonText"/> view, and its grammar. Statements
/// need no separator. A malformed statement reports one diagnostic; parsing resumes at the next statement on a later line.
/// Allocation-free once the document's tables are warm.
/// </summary>
internal ref struct BlockSyntaxParser {
    /// <summary>Mermaid 13's caps (<c>diagram-block/src/parser/builder.ts</c> <c>MAX_SPAN</c>, <c>MAX_SPACE_CELLS</c>): larger ones are cut.</summary>
    internal const int MaxSpan = 1000, MaxSpaceCells = 100_000;

    /// <summary>The lexer's tokens, in the order of Mermaid's <c>tokens.ts</c>; the quotes around strings are not returned.</summary>
    private enum Kind : byte {
        Block, IdBlock, Columns, SpaceBlock, Default, LinkStyle, Interpolate, ClassDef, DefaultClassDefId, ClassDefId,
        ClassDefStyleOpts, Class, ClassEntityIds, StyleClass, Style, StyleEntityIds, StyleDefinitionData, AccTitle, AccTitleValue,
        AccDescr, AccDescrValue, AccDescrMultilineValue, End, NodeDStart, NodeDEnd, BlockArrowStart, Dir, BlockArrowEnd, NodeId,
        /// <summary>jison's <c>EOF</c>: the text ended in INITIAL.</summary>
        Eof,
        Str, MdStr, Link, StartLink, LinkLabel, Size,
        /// <summary>No rule matches: one code point.</summary>
        Error,
        /// <summary>jison's <c>$end</c>.</summary>
        EndOfInput,
        /// <summary>Consumed without a token: blanks and the delimiters the parser skips.</summary>
        None,
    }

    private enum State : byte {
        Initial, String, MdString, Node, BlockArrow, ArrowDir, LinkLabel, ClassDef, ClassDefId, Class, ClassStyle, StyleStatement,
        StyleDefinition, AccTitle, AccDescr, AccDescrMultiline,
    }

    private readonly record struct Token(Kind Kind, int Start, int End);

    /// <summary>One open level: the diagram or a composite's body. A failed composite header still opens one (its <c>end</c> closes it).</summary>
    private struct Frame {
        public int Row;
        public int Statements;
        public bool Failed;
        public int OpenerStart;
        public int OpenerEnd;
    }

    /// <summary>One <c>node</c>: its id, then an optional shape or block arrow, in <see cref="_text"/> offsets.</summary>
    private struct NodePart {
        public int IdStart, IdEnd, End;
        public int Row;
    }

    /// <summary><c>[^\(\[\n\-\)\{\}\s\&lt;\&gt;:=]+</c>'s stops: JavaScript's <c>\s</c> and the listed characters.</summary>
    private static readonly SearchValues<char> s_idStops = SearchValues.Create(
        " \t\n\v\f\r([-){}<>:=\u00A0\u1680\u2000\u2001\u2002\u2003\u2004\u2005\u2006\u2007\u2008\u2009\u200A\u2028\u2029\u202F\u205F\u3000\uFEFF");

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private readonly JisonText _jison;
    private readonly ReadOnlySpan<char> _text;
    private readonly int _n;
    private int _p;
    private State _state;
    private ulong _stack;
    private bool _ended;
    private int _stringOpen; // where the last string opened
    private int _shapeOpen; // where the last shape, block arrow or edge label opened
    private Token _token;
    private int _diagram;
    private int _errorAt;
    private bool _sawEof;
    private int _headerEnd = -1;
    private PooledBuffer<Frame> _frames;

    private BlockSyntaxParser(MermaidDocument document, JisonText jison) {
        _source = document.SourceText;
        _document = document;
        _jison = jison;
        _n = jison.Length;
        _text = jison.Text.AsSpan(0, _n);
        _diagram = -1;
        _errorAt = -1;
    }

    internal static void Parse(MermaidDocument document) {
        var jison = JisonText.Build(document, v12Directives: false);
        var parser = new BlockSyntaxParser(document, jison);
        try {
            parser.Run();
        }
        finally {
            parser._frames.Release();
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

    private readonly int Spaces(int i) {
        while (i < _n && JavaScriptWhitespace.IsSpace(_text[i]))
            i++;
        return i;
    }

    private readonly int SpacesAfter(int i) => i < _n && JavaScriptWhitespace.IsSpace(_text[i]) ? Spaces(i) : i;

    private readonly int Digits(int i) {
        while (i < _n && char.IsAsciiDigit(_text[i]))
            i++;
        return i;
    }

    private readonly int Words(int i) {
        while (i < _n && IsWord(_text[i]))
            i++;
        return i;
    }

    private readonly int Until(char c, int i) => _text[i..].IndexOf(c) is var at and >= 0 ? i + at : _n;

    private static bool IsWord(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';

    /// <summary>Whether the case-sensitive <paramref name="word"/> is at <paramref name="i"/>.</summary>
    private readonly bool Exact(string word, int i) => _text[Math.Min(i, _n)..].StartsWith(word, StringComparison.Ordinal);

    /// <summary><see cref="Exact"/> followed by jison's <c>\b</c>.</summary>
    private readonly bool Keyword(string word, int i) => Exact(word, i) && !IsWord(At(i + word.Length));

    /// <summary>The end of <c>word\s+</c> at <see cref="_p"/>, or -1.</summary>
    private readonly int KeywordBlanks(string word) {
        if (!Exact(word, _p))
            return -1;
        int end = Spaces(_p + word.Length);
        return end > _p + word.Length ? end : -1;
    }

    private Token Emit(Kind kind, int end) {
        var token = new Token(kind, _p, end);
        _p = end;
        return token;
    }

    /// <summary>Emits <paramref name="kind"/> (<see cref="Kind.None"/> for a skipped delimiter) and enters <paramref name="state"/>.</summary>
    private Token Begin(Kind kind, int end, State state) {
        if (state is State.String or State.MdString)
            _stringOpen = _p;
        else if (state is State.Node or State.BlockArrow or State.LinkLabel)
            _shapeOpen = _p;
        _stack = (_stack << 4) | (byte)_state;
        _state = state;
        return Emit(kind, end);
    }

    private Token Pop(Kind kind, int end) {
        _state = (State)(_stack & 0xF);
        _stack >>= 4;
        return Emit(kind, end);
    }

    /// <summary>Emits <paramref name="kind"/> and swaps the current state for <paramref name="state"/>.</summary>
    private Token Swap(Kind kind, int end, State state) {
        _state = state;
        return Emit(kind, end);
    }

    private Token Error() => Emit(Kind.Error, char.IsHighSurrogate(_text[_p]) && _p + 1 < _n && char.IsLowSurrogate(_text[_p + 1]) ? _p + 2 : _p + 1);

    /// <summary>The next token the parser reads.</summary>
    private Token Lex() {
        while (true) {
            if (_p >= _n)
                return AtEnd();
            char c = _text[_p];
            Token token = _state switch {
                State.Initial => Initial(c),
                State.String => c == '"' ? Pop(Kind.None, _p + 1) : Emit(Kind.Str, Until('"', _p)),
                State.MdString => MdString(c),
                State.Node => Node(c),
                State.BlockArrow => BlockArrow(c),
                State.ArrowDir => ArrowDir(c),
                State.LinkLabel => Quote(c, Kind.LinkLabel) is { Kind: not Kind.Error } quote ? quote : Link(labelled: false) is { Kind: not Kind.Error } link ? link : Error(),
                State.ClassDef => ClassDefId(),
                State.Class => EntityIds(Kind.ClassEntityIds, State.ClassStyle),
                State.StyleStatement => EntityIds(Kind.StyleEntityIds, State.StyleDefinition),
                State.AccDescrMultiline => c == '}' ? Pop(Kind.None, _p + 1) : Emit(Kind.AccDescrMultilineValue, Until('}', _p)),
                _ => Pop(Rest(_state), Until('\n', _p)),
            };
            if (token.Kind != Kind.None)
                return token;
        }
    }

    /// <summary>The token of each <c>[^\n]*</c> state.</summary>
    private static Kind Rest(State state) => state switch {
        State.ClassDefId => Kind.ClassDefStyleOpts,
        State.ClassStyle => Kind.StyleClass,
        State.StyleDefinition => Kind.StyleDefinitionData,
        State.AccTitle => Kind.AccTitleValue,
        _ => Kind.AccDescrValue,
    };

    /// <summary>jison tries the rules once more on the empty input: INITIAL gives <c>EOF</c>, a <c>[^"]*</c> or rest state an empty token.</summary>
    private Token AtEnd() {
        if (_ended)
            return new(Kind.EndOfInput, _n, _n);
        _ended = true;
        return _state switch {
            State.Initial => new(Kind.Eof, _n, _n),
            State.String => new(Kind.Str, _n, _n),
            State.AccDescrMultiline => new(Kind.AccDescrMultilineValue, _n, _n),
            State.ClassDefId or State.ClassStyle or State.StyleDefinition or State.AccTitle or State.AccDescr => new(Rest(_state), _n, _n),
            _ => new(Kind.EndOfInput, _n, _n),
        };
    }

    private Token Initial(char c) {
        if (c == 'b' && Exact("block", _p)) {
            int after = _p + 5;
            if (Keyword("block-beta", _p))
                return Emit(Kind.Block, _p + 10);
            if (At(after) == ':')
                return Emit(Kind.IdBlock, after + 1);
            if (!IsWord(At(after)))
                return Emit(Kind.Block, after);
        }
        if (JavaScriptWhitespace.IsSpace(c)) {
            _p = Spaces(_p + 1);
            return new(Kind.None, _p, _p);
        }
        if (c == '"')
            return Quote(c, Kind.None);
        if (c is 'c' or 's' or 'd' or 'l' or 'i' or 'a' or 'e' && Statement(c) is { Kind: not Kind.Error } statement)
            return statement;
        if (c is '-' or '(' or ')' or '>' or '{' or '[' or '<' && Opener(c) is { Kind: not Kind.Error } opener)
            return opener;
        if (!s_idStops.Contains(c))
            return Emit(Kind.NodeId, _text[(_p + 1).._n].IndexOfAny(s_idStops) is var stop and >= 0 ? _p + 1 + stop : _n);
        if (Link(labelled: true) is { Kind: not Kind.Error } link)
            return link;
        if (c == ':' && Digits(_p + 1) is var digits && digits > _p + 1)
            return Emit(Kind.Size, digits);
        return Error();
    }

    private static readonly Token s_none = new(Kind.Error, 0, 0);

    /// <summary>The keyword rules in jison's order; <see cref="Kind.Error"/> when none matches.</summary>
    private Token Statement(char c) {
        switch (c) {
            case 'c': {
                int blanks = KeywordBlanks("columns");
                if (blanks >= 0) {
                    if (Keyword("auto", blanks))
                        return Emit(Kind.Columns, blanks + 4);
                    if (Digits(blanks) is var digits && digits > blanks)
                        return Emit(Kind.Columns, digits);
                }
                return Enter("classDef", Kind.ClassDef, State.ClassDef) is { Kind: not Kind.Error } classDef ? classDef : Enter("class", Kind.Class, State.Class);
            }
            case 's':
                if (Exact("space:", _p) && Digits(_p + 6) is var cells && cells > _p + 6)
                    return Emit(Kind.SpaceBlock, cells);
                if (Keyword("space", _p))
                    return Emit(Kind.SpaceBlock, _p + 5);
                return Enter("style", Kind.Style, State.StyleStatement);
            case 'd':
                return Keyword("default", _p) ? Emit(Kind.Default, _p + 7) : s_none;
            case 'l':
                return Keyword("linkStyle", _p) ? Emit(Kind.LinkStyle, _p + 9) : s_none;
            case 'i':
                return Keyword("interpolate", _p) ? Emit(Kind.Interpolate, _p + 11) : s_none;
            case 'a':
                return Accessibility();
            default:
                return Keyword("end", _p) ? Emit(Kind.End, Spaces(_p + 3)) : s_none;
        }
    }

    /// <summary><c>word\s+</c>, entering <paramref name="state"/>.</summary>
    private Token Enter(string word, Kind kind, State state) => KeywordBlanks(word) is var end and >= 0 ? Begin(kind, end, state) : s_none;

    /// <summary><c>accTitle\s*":"\s*</c>, <c>accDescr\s*":"\s*</c>, then <c>accDescr\s*"{"\s*</c>.</summary>
    private Token Accessibility() {
        bool title = Exact("accTitle", _p);
        if (!title && !Exact("accDescr", _p))
            return s_none;
        int at = Spaces(_p + 8);
        if (At(at) == ':')
            return Begin(title ? Kind.AccTitle : Kind.AccDescr, Spaces(at + 1), title ? State.AccTitle : State.AccDescr);
        if (title || At(at) != '{')
            return s_none;
        // jison returns no token for `accDescr {`: the first error is at the value after it.
        return Begin(Kind.None, Spaces(at + 1), State.AccDescrMultiline);
    }

    /// <summary>A shape opener (<c>NODE_DSTART</c>) or <c>&lt;[</c> (<c>BLOCK_ARROW_START</c>).</summary>
    private Token Opener(char c) {
        char d = At(_p + 1);
        if (c == '<')
            return d == '[' ? Begin(Kind.BlockArrowStart, _p + 2, State.BlockArrow) : s_none;
        // In rule order: `-)`, `(-`, `))`, `)`, `(((`, `((`, `{{`, `{`, `>`, `([`, `(`, `[[`, `[|`, `[(`, `[\`, `[/`, `[`.
        int length = c switch {
            '-' => d == ')' ? 2 : 0,
            '(' => d == '(' ? (At(_p + 2) == '(' ? 3 : 2) : d is '-' or '[' ? 2 : 1,
            ')' or '{' => d == c ? 2 : 1,
            '>' => 1,
            _ => d is '[' or '|' or '(' or '\\' or '/' ? 2 : 1,
        };
        return length == 0 ? s_none : Begin(Kind.NodeDStart, _p + length, State.Node);
    }

    /// <summary>
    /// The edge rules: <c>\s*[xo&lt;]?\-\-+[-xo&gt;]\s*</c>, its <c>=</c> and dotted forms, then (with <paramref name="labelled"/>, in
    /// INITIAL) <c>--</c>, <c>==</c> and <c>-.</c>, which enter the label. In the label a <c>LINK</c> leaves it.
    /// </summary>
    private Token Link(bool labelled) {
        int s = labelled ? _p : SpacesAfter(_p);
        int q = At(s) is 'x' or 'o' or '<' ? s + 1 : s;
        int end = LinkEnd(q);
        if (end > 0)
            return labelled ? Emit(Kind.Link, SpacesAfter(end)) : Pop(Kind.Link, SpacesAfter(end));
        if (!labelled)
            return s_none;
        char d = At(q), d2 = At(q + 1);
        return (d == '-' && d2 is '-' or '.') || (d == '=' && d2 == '=') ? Begin(Kind.StartLink, SpacesAfter(q + 2), State.LinkLabel) : s_none;
    }

    /// <summary>The end of <c>\-\-+[-xo&gt;]</c>, <c>\=\=+[=xo&gt;]</c> or <c>\-?\.+\-[xo&gt;]?</c> at <paramref name="q"/>, or -1.</summary>
    private readonly int LinkEnd(int q) {
        char c = At(q);
        if (c is '-' or '=') {
            int e = q + 1;
            while (At(e) == c)
                e++;
            if (e - q >= 2) {
                if (IsTip(At(e), c))
                    return e + 1;
                if (e - q >= 3)
                    return e;
            }
            if (c == '=')
                return -1;
        }
        int dots = c == '-' ? q + 1 : q;
        if (At(dots) != '.')
            return -1;
        while (At(dots) == '.')
            dots++;
        if (At(dots) != '-')
            return -1;
        return IsTip(At(dots + 1), '>') ? dots + 2 : dots + 1;

        static bool IsTip(char c, char mark) {
            return c == mark || c is 'x' or 'o' or '>';
        }
    }

    /// <summary>
    /// A quote then a backtick enters the markdown string; else a quote enters the string, as a <paramref name="kind"/> token
    /// (<see cref="Kind.None"/> but in a link's label). <see cref="Kind.Error"/> at any other character.
    /// </summary>
    private Token Quote(char c, Kind kind) {
        if (c != '"')
            return s_none;
        return At(_p + 1) == '`' ? Begin(Kind.None, _p + 2, State.MdString) : Begin(kind, _p + 1, State.String);
    }

    private Token MdString(char c) {
        if (c is not ('`' or '"')) {
            int end = _text[(_p + 1).._n].IndexOfAny('`', '"') is var at and >= 0 ? _p + 1 + at : _n;
            return Emit(Kind.MdStr, end);
        }
        return c == '`' && At(_p + 1) == '"' ? Pop(Kind.None, _p + 2) : Error();
    }

    /// <summary>The shape closers in rule order, then a markdown string or a string. Nothing else, blanks included.</summary>
    private Token Node(char c) {
        char d = At(_p + 1);
        // `(((`, `)))`, `))`, `}}`, `}`, `(-`, `-)`, `((`, `]]`, `(`, `])`, `\]`, `/]`, `)]`, `)`, `]>`, `]`.
        int length = c switch {
            '(' or ')' => d == c ? (At(_p + 2) == c ? 3 : 2) : (c == '(' ? d == '-' : d == ']') ? 2 : 1,
            '}' => d == '}' ? 2 : 1,
            '-' => d == ')' ? 2 : 0,
            ']' => d is ']' or ')' or '>' ? 2 : 1,
            '\\' or '/' => d == ']' ? 2 : 0,
            _ => 0,
        };
        if (length > 0)
            return Pop(Kind.NodeDEnd, _p + length);
        return Quote(c, Kind.None) is { Kind: not Kind.Error } quote ? quote : Error();
    }

    /// <summary>A markdown string or a string, then <c>"]&gt;"\s*"("</c>, entering the directions.</summary>
    private Token BlockArrow(char c) {
        if (Quote(c, Kind.None) is { Kind: not Kind.Error } quote)
            return quote;
        if (c == ']' && At(_p + 1) == '>' && Spaces(_p + 2) is var open && At(open) == '(')
            return Begin(Kind.None, open + 1, State.ArrowDir);
        return Error();
    }

    /// <summary><c>","?\s*direction\s*</c> for each direction, then <c>")"\s*</c>, which leaves the arrow too.</summary>
    private Token ArrowDir(char c) {
        int s = Spaces(c == ',' ? _p + 1 : _p);
        int length = At(s) switch {
            'r' => Exact("right", s) ? 5 : 0,
            'l' => Exact("left", s) ? 4 : 0,
            'x' or 'y' => 1,
            'u' => Exact("up", s) ? 2 : 0,
            'd' => Exact("down", s) ? 4 : 0,
            _ => 0,
        };
        if (length > 0)
            return Emit(Kind.Dir, Spaces(s + length));
        if (c != ')')
            return Error();
        Token token = Pop(Kind.BlockArrowEnd, Spaces(_p + 1));
        _state = (State)(_stack & 0xF);
        _stack >>= 4;
        return token;
    }

    /// <summary><c>DEFAULT\s+</c>, then <c>\w+\s+</c>, each entering the class definition's styles.</summary>
    private Token ClassDefId() {
        if (KeywordBlanks("DEFAULT") is var blanks and >= 0)
            return Swap(Kind.DefaultClassDefId, blanks, State.ClassDefId);
        int word = Words(_p);
        int end = word > _p ? Spaces(word) : word;
        return end > word ? Swap(Kind.ClassDefId, end, State.ClassDefId) : Error();
    }

    /// <summary><c>(\w+)+((","\s*\w+)*)</c>, entering <paramref name="next"/>.</summary>
    private Token EntityIds(Kind kind, State next) {
        int end = Words(_p);
        if (end == _p)
            return Error();
        while (At(end) == ',') {
            int s = Spaces(end + 1), word = Words(s);
            if (word == s)
                break;
            end = word;
        }
        return Swap(kind, end, next);
    }

    // ----- grammar ------------------------------------------------------------------------------------------------------------

    private void Advance() => _token = Lex();

    private void Run() {
        Advance();
        _diagram = Add(SyntaxKind.BlockDiagram, SourceSpan.FromBounds(Span(_token).Start, _source.Length), 0, new BlockDiagramData { Keyword = Span(_token) });
        _frames.Add(new Frame { Row = _diagram, OpenerStart = -1 });
        if (_token.Kind == Kind.Block) {
            _headerEnd = _token.End;
            Advance();
        }
        else {
            int from = _token.Start;
            Fail(DiagnosticCode.ExpectedHeader);
            Recover(from);
        }

        while (true) {
            switch (_token.Kind) {
                case Kind.EndOfInput:
                    // The text ended inside a string, a shape or another start condition: jison returned no `EOF`.
                    if (!_sawEof && !_document.HasErrors)
                        _document.Error(Span(_n, _n), _state == State.String ? DiagnosticCode.UnterminatedString : DiagnosticCode.UnexpectedToken);
                    return;
                case Kind.Eof:
                    _sawEof = true;
                    AtEnd(_token.Start);
                    Advance();
                    continue;
                case Kind.End:
                    Close();
                    continue;
                default: {
                    _frames[_frames.Count - 1].Statements++;
                    int from = _token.Start;
                    if (!Statement())
                        Recover(Math.Max(from, _errorAt));
                    continue;
                }
            }
        }
    }

    /// <summary>
    /// Reports at the current token, or, as Mermaid does when the text ends inside a shape, a string, a block arrow or an
    /// edge label from it on, at what was left open: an open string or shape (a block arrow included) is reported as one
    /// (parser-base.ts <c>endsOpen</c>), an open edge label with <paramref name="code"/>.
    /// </summary>
    private void Fail(DiagnosticCode code) {
        int at = _token.Start;
        if (EndsInside(out State left) is var open and >= 0) {
            at = open;
            code = left switch {
                State.String or State.MdString => DiagnosticCode.UnterminatedString,
                State.Node or State.BlockArrow or State.ArrowDir => DiagnosticCode.UnterminatedShape,
                _ => code,
            };
        }
        Fail(code, Span(at, Math.Max(_token.End, at)));
    }

    private static bool Inside(Kind kind) => kind is Kind.Error or Kind.Str or Kind.MdStr or Kind.Dir or Kind.LinkLabel;

    /// <summary>
    /// Where the innermost construct left open starts when nothing but what is read inside one follows the current token
    /// (jison returns no <c>EOF</c> there), or -1; <paramref name="left"/> is the lexer state the text ended in. The lexer is put
    /// back as it was.
    /// </summary>
    private int EndsInside(out State left) {
        left = State.Initial;
        if (!Inside(_token.Kind) && _token.Kind != Kind.EndOfInput)
            return -1;
        (int p, State state, ulong stack, bool ended, int stringOpen, int shapeOpen) = (_p, _state, _stack, _ended, _stringOpen, _shapeOpen);
        int open = -1;
        for (Token token = _token; ; token = Lex()) {
            if (token.Kind == Kind.EndOfInput) {
                left = _state;
                open = _state is State.String or State.MdString ? _stringOpen
                    : _state is State.Node or State.BlockArrow or State.ArrowDir or State.LinkLabel ? _shapeOpen : -1;
                break;
            }
            if (!Inside(token.Kind))
                break;
        }
        (_p, _state, _stack, _ended, _stringOpen, _shapeOpen) = (p, state, stack, ended, stringOpen, shapeOpen);
        return open;
    }

    private void Fail(DiagnosticCode code, SourceSpan span) {
        _document.Error(span, code);
        _errorAt = _token.Start;
    }

    /// <summary>Skips to the next token that starts a statement on a later line than <paramref name="from"/>, or to the end.</summary>
    private void Recover(int from) {
        int lineEnd = _text[Math.Min(from, _n)..].IndexOfAny('\n', '\u2028', '\u2029') is var at and >= 0 ? from + at : _n;
        while (_token.Kind != Kind.EndOfInput) {
            if (_token.Kind == Kind.Eof || (_token.Start > lineEnd && _token.Kind is Kind.NodeId or Kind.Columns or Kind.SpaceBlock or Kind.IdBlock
                    or Kind.Block or Kind.ClassDef or Kind.Class or Kind.Style or Kind.End)) {
                return;
            }

            Advance();
        }
    }

    /// <summary>The end of the text: an empty diagram is an error, and so is every composite left open.</summary>
    private void AtEnd(int at) {
        if (_frames.Count == 1 && _frames[0].Statements == 0) {
            // Mermaid 13 finds the end where the header's line ends (UNEXPECTED at 1:6 for `block\n`).
            at = _headerEnd >= 0 ? _headerEnd : at;
            Fail(DiagnosticCode.EmptyDiagram, Span(at, at));
            return;
        }
        while (_frames.Count > 1) {
            Frame frame = _frames[_frames.Count - 1];
            _frames.RemoveLast();
            _document.Error(Span(frame.OpenerStart, frame.OpenerEnd), DiagnosticCode.UnclosedBlock);
        }
    }

    /// <summary><c>end</c>: closes the innermost composite, which needs a statement.</summary>
    private void Close() {
        Token end = _token;
        Advance();
        Frame frame = _frames[_frames.Count - 1];
        SourceSpan word = Span(end.Start, Math.Min(end.End, end.Start + 3));
        if (_frames.Count == 1) {
            _document.Error(word, DiagnosticCode.UnmatchedEnd);
            return;
        }
        if (frame.Statements == 0)
            _document.Error(word, DiagnosticCode.UnexpectedToken);
        _frames.RemoveLast();
        if (frame.Failed)
            return;
        ref SyntaxRow row = ref _document.Row(frame.Row);
        row.Span = SourceSpan.FromBounds(row.Span.Start, word.End);
        _document.Table<BlockCompositeData>().Items[row.Payload].IsClosed = true;
    }

    private readonly int Group => _frames[_frames.Count - 1].Row;

    private bool Statement() {
        switch (_token.Kind) {
            case Kind.NodeId:
                return Chain(Group, -1);
            case Kind.Columns:
                Columns();
                return true;
            case Kind.SpaceBlock:
                Space();
                return true;
            case Kind.IdBlock or Kind.Block:
                return Composite();
            case Kind.ClassDef:
                return ClassDef();
            case Kind.Class or Kind.Style:
                return StyleStatement();
            default:
                Fail(DiagnosticCode.UnexpectedToken);
                return false;
        }
    }

    /// <summary>
    /// <c>node SIZE? (link node)*</c> in <paramref name="parent"/>. With a <paramref name="composite"/> row the first node is that
    /// composite's header, already read; the rest of the chain stands at <paramref name="parent"/>'s level.
    /// </summary>
    private bool Chain(int parent, int composite) {
        NodePart previous;
        int firstRow;
        if (composite < 0) {
            if (!NodeMention(parent, out previous))
                return false;
            firstRow = previous.Row;
            if (_token.Kind == Kind.Size) {
                ref BlockNodeData data = ref _document.Table<BlockNodeData>().Items[_document.Row(firstRow).Payload];
                (data.ColumnsValue, data.Columns) = Size();
                ref SyntaxRow row = ref _document.Row(firstRow);
                row.Span = SourceSpan.FromBounds(row.Span.Start, Span(_token).End);
                Advance();
            }
        }
        else {
            previous = _compositeHeader;
            firstRow = composite;
        }

        bool linked = false;
        while (_token.Kind is Kind.Link or Kind.StartLink) {
            var edge = new BlockEdgeData { From = Span(previous.IdStart, previous.IdEnd), Label = Span(_token.Start, _token.Start) };
            Token close = _token;
            if (_token.Kind == Kind.StartLink) {
                Advance();
                if (_token.Kind == Kind.MdStr) {
                    edge.Label = Quoted(_token, markdown: true);
                }
                else if (_token.Kind == Kind.LinkLabel) {
                    Advance();
                    if (_token.Kind != Kind.Str) {
                        Fail(DiagnosticCode.InvalidEdge);
                        return false;
                    }
                    edge.Label = Quoted(_token, markdown: false);
                }
                else {
                    Fail(DiagnosticCode.InvalidEdge);
                    return false;
                }
                Advance();
                if (_token.Kind != Kind.Link) {
                    Fail(DiagnosticCode.InvalidEdge);
                    return false;
                }
                close = _token;
            }
            Advance();
            if (_token.Kind != Kind.NodeId) {
                Fail(DiagnosticCode.InvalidEdge);
                return false;
            }
            Decode(close, ref edge);
            edge.To = Span(_token);
            Add(SyntaxKind.BlockEdge, SourceSpan.FromBounds(edge.From.Start, edge.To.End), parent, edge);
            if (!NodeMention(parent, out previous))
                return false;
            linked = true;
        }

        // As in v12, a span after the first node only counts when no link follows.
        if (linked && composite < 0) {
            ref BlockNodeData first = ref _document.Table<BlockNodeData>().Items[_document.Row(firstRow).Payload];
            (first.ColumnsValue, first.Columns) = (default, 1);
        }
        else if (linked) {
            ref BlockCompositeData header = ref _document.Table<BlockCompositeData>().Items[_document.Row(firstRow).Payload];
            (header.ColumnsValue, header.Columns) = (default, 1);
        }
        return true;
    }

    private NodePart _compositeHeader;

    /// <summary>A label's string with its quotes (and a markdown string's backticks), as layout decodes it.</summary>
    private readonly SourceSpan Quoted(Token token, bool markdown) {
        int open = markdown ? 2 : 1;
        int close = At(token.End) == (markdown ? '`' : '"') ? open : 0;
        return Span(Math.Max(0, token.Start - open), Math.Min(_n, token.End + close));
    }

    /// <summary>The line and arrowheads of the link that ends an edge, as Mermaid's <c>decodeLink</c> reads them.</summary>
    private readonly void Decode(Token link, ref BlockEdgeData edge) {
        ReadOnlySpan<char> text = _text[link.Start..link.End].Trim();
        edge.FromEnd = End(text[0], start: true);
        edge.ToEnd = End(text[^1], start: false);
        edge.Line = text.Contains("==", StringComparison.Ordinal) ? FlowchartEdgeStroke.Thick
            : text.Contains(".-", StringComparison.Ordinal) ? FlowchartEdgeStroke.Dotted : FlowchartEdgeStroke.Normal;

        static FlowchartArrowHead End(char c, bool start) {
            return c switch {
                '>' when !start => FlowchartArrowHead.Arrow,
                '<' when start => FlowchartArrowHead.Arrow,
                'x' => FlowchartArrowHead.Cross,
                'o' => FlowchartArrowHead.Circle,
                _ => FlowchartArrowHead.None,
            };
        }
    }

    /// <summary>A <c>node</c> mention at the current id: its row (a <see cref="SyntaxKind.BlockNode"/> at the first mention), then its shape.</summary>
    private bool NodeMention(int parent, out NodePart part) {
        part = new NodePart { IdStart = _token.Start, IdEnd = _token.End, End = _token.End };
        var data = new BlockNodeData { Id = Span(_token), Columns = 1 };
        Advance();
        bool read = Shape(ref part, ref data);
        int first = _document.FindId(_document.Text(data.Id));
        part.Row = Add(first < 0 ? SyntaxKind.BlockNode : SyntaxKind.BlockMention, Span(part.IdStart, part.End), parent, data);
        if (first < 0)
            _document.AddId(data.Id, part.Row);
        return read;
    }

    /// <summary>The optional <c>NODE_DSTART label NODE_DEND</c> or <c>BLOCK_ARROW_START label DIR+ BLOCK_ARROW_END</c>.</summary>
    private bool Shape(ref NodePart part, ref BlockNodeData data) {
        if (_token.Kind == Kind.NodeDStart) {
            Token open = _token;
            Advance();
            if (_token.Kind is not (Kind.Str or Kind.MdStr)) {
                Fail(DiagnosticCode.InvalidShapeLabel);
                return false;
            }
            SourceSpan label = Quoted(_token, _token.Kind == Kind.MdStr);
            Advance();
            if (_token.Kind != Kind.NodeDEnd) {
                Fail(DiagnosticCode.UnterminatedShape);
                return false;
            }
            data.Label = label;
            data.Shape = ShapeOf(_text[open.Start..open.End], _text[_token.Start.._token.End]);
            part.End = _token.End;
            Advance();
            return true;
        }
        if (_token.Kind != Kind.BlockArrowStart)
            return true;
        Advance();
        if (_token.Kind is not (Kind.Str or Kind.MdStr)) {
            Fail(DiagnosticCode.InvalidShapeLabel);
            return false;
        }
        SourceSpan arrowLabel = Quoted(_token, _token.Kind == Kind.MdStr);
        Advance();
        if (_token.Kind != Kind.Dir) {
            Fail(DiagnosticCode.InvalidDirection);
            return false;
        }
        int mask = 0, first = _token.Start, last = _token.End;
        while (_token.Kind == Kind.Dir) {
            int s = Spaces(At(_token.Start) == ',' ? _token.Start + 1 : _token.Start);
            mask |= At(s) switch { 'u' => 1, 'd' => 2, 'l' => 4, 'r' => 8, 'x' => 12, _ => 3 };
            last = _token.End;
            Advance();
        }
        if (_token.Kind != Kind.BlockArrowEnd) {
            Fail(DiagnosticCode.InvalidDirection);
            return false;
        }
        data.ArrowLabel = arrowLabel;
        data.ArrowDirections = Trimmed(first, last);
        data.Arrow = BlockArrows.FromMask(mask);
        part.End = _token.Start + 1;
        Advance();
        return true;
    }

    /// <summary>Mermaid's <c>typeStr2Type</c>: an opener and closer it does not pair are drawn as a rectangle.</summary>
    private static BlockShape ShapeOf(ReadOnlySpan<char> open, ReadOnlySpan<char> close) => open switch {
        "(" when close is ")" => BlockShape.Rounded,
        "((" when close is "))" => BlockShape.Circle,
        "(((" when close is ")))" => BlockShape.DoubleCircle,
        ">" when close is "]" => BlockShape.Asymmetric,
        "{" when close is "}" => BlockShape.Diamond,
        "{{" when close is "}}" => BlockShape.Hexagon,
        "([" when close is "])" => BlockShape.Stadium,
        "[[" when close is "]]" => BlockShape.Subroutine,
        "[(" when close is ")]" => BlockShape.Cylinder,
        "[/" when close is "/]" => BlockShape.LeanRight,
        "[/" when close is "\\]" => BlockShape.Trapezoid,
        "[\\" when close is "\\]" => BlockShape.LeanLeft,
        "[\\" when close is "/]" => BlockShape.TrapezoidAlternate,
        _ => BlockShape.Rectangle,
    };

    /// <summary>
    /// The <c>:n</c> span at the current token: <c>:0</c> is 1 with a warning, and past Mermaid 13's cap of 1,000 columns is the cap
    /// (<c>diagram-block/src/parser/builder.ts</c> <c>MAX_SPAN</c>), with its <see cref="DiagnosticCode.BlockTruncated"/> warning.
    /// </summary>
    private readonly (SourceSpan Value, int Columns) Size() {
        SourceSpan value = Span(_token.Start + 1, _token.End);
        int columns = Count(_text[(_token.Start + 1).._token.End], MaxSpan + 1);
        if (columns == 0) {
            _document.Report(DiagnosticSeverity.Warning, value, DiagnosticCode.InvalidValue);
            columns = 1;
        }
        else if (columns > MaxSpan) {
            Truncated(Span(_token));
            columns = MaxSpan;
        }
        return (value, columns);
    }

    /// <summary>
    /// One <see cref="DiagnosticCode.BlockTruncated"/> warning per diagram, at the first span or <c>space</c> cut, as Mermaid 13 reports
    /// its <c>BLOCK_TRUNCATED</c> once.
    /// </summary>
    private readonly void Truncated(SourceSpan at) {
        foreach (ref readonly Diagnostic diagnostic in _document.Diagnostics) {
            if (diagnostic.Code == DiagnosticCode.BlockTruncated)
                return;
        }

        _document.Report(DiagnosticSeverity.Warning, at, DiagnosticCode.BlockTruncated);
    }

    /// <summary>The value of a digit run, at most <paramref name="cap"/>.</summary>
    private static int Count(ReadOnlySpan<char> digits, int cap) {
        long value = 0;
        foreach (char c in digits) {
            value = (value * 10) + (c - '0');
            if (value >= cap)
                return cap;
        }
        return (int)value;
    }

    /// <summary><c>COLUMNS</c>: <c>columns n</c> or <c>columns auto</c>; the last one of a level wins and <c>columns 0</c> is auto.</summary>
    private void Columns() {
        Token token = _token;
        Advance();
        Frame frame = _frames[_frames.Count - 1];
        if (frame.Failed)
            return;
        int value = Spaces(token.Start + 7);
        ReadOnlySpan<char> text = _text[value..token.End];
        var data = new BlockColumnsData { Value = Span(value, token.End), Count = text is "auto" ? 0 : Count(text, int.MaxValue) };
        Add(SyntaxKind.BlockColumns, Span(token), frame.Row, data);
    }

    /// <summary><c>SPACE_BLOCK</c>: <c>space</c> or <c>space:n</c>, n cells, at most Mermaid 13's <see cref="MaxSpaceCells"/>.</summary>
    private void Space() {
        Token token = _token;
        Advance();
        var data = new BlockSpaceData { Columns = 1 };
        if (token.End > token.Start + 5) {
            data.ColumnsValue = Span(token.Start + 6, token.End);
            data.Columns = Count(_text[(token.Start + 6)..token.End], int.MaxValue);
            if (data.Columns > MaxSpaceCells) {
                Truncated(Span(token));
                data.Columns = MaxSpaceCells;
            }
        }
        Add(SyntaxKind.BlockSpace, Span(token), Group, data);
    }

    /// <summary>
    /// <c>"block:" nodeStatement statement+ "end"</c> or <c>BLOCK statement+ "end"</c>: opens the body. A header that fails still
    /// opens it, so its <c>end</c> closes it. A composite whose id names an earlier block turns that block into the composite.
    /// </summary>
    private bool Composite() {
        int parent = Group;
        Token opener = _token;
        Advance();
        if (opener.Kind == Kind.Block) {
            int anonymous = Add(SyntaxKind.BlockComposite, Span(opener), parent, new BlockCompositeData { Columns = 1, Id = Span(opener.End, opener.End) });
            _frames.Add(new Frame { Row = anonymous, OpenerStart = opener.Start, OpenerEnd = opener.End });
            return true;
        }
        if (_token.Kind != Kind.NodeId) {
            _frames.Add(new Frame { Row = parent, Statements = 1, Failed = true, OpenerStart = opener.Start, OpenerEnd = opener.End });
            Fail(DiagnosticCode.InvalidIdentifier);
            return false;
        }

        var part = new NodePart { IdStart = _token.Start, IdEnd = _token.End, End = _token.End };
        var node = new BlockNodeData { Id = Span(_token), Columns = 1 };
        Advance();
        bool read = Shape(ref part, ref node);
        var data = new BlockCompositeData { Id = node.Id, Label = node.Label, Shape = node.Shape, Columns = 1 };
        if (read && _token.Kind == Kind.Size) {
            (data.ColumnsValue, data.Columns) = Size();
            part.End = _token.End;
            Advance();
        }
        int row = Add(SyntaxKind.BlockComposite, Span(opener.Start, part.End), parent, data);
        if (_document.FindId(_document.Text(data.Id)) < 0)
            _document.AddId(data.Id, row);
        part.Row = row;
        _compositeHeader = part;
        bool chained = read && Chain(parent, row);
        _frames.Add(new Frame { Row = row, OpenerStart = opener.Start, OpenerEnd = opener.End });
        return chained;
    }

    /// <summary><c>classDef CLASSDEF_ID CLASSDEF_STYLEOPTS</c>; <c>classDef DEFAULT</c> is refused, as in Mermaid 13.</summary>
    private bool ClassDef() {
        Token keyword = _token;
        Advance();
        if (_token.Kind != Kind.ClassDefId) {
            Fail(DiagnosticCode.InvalidIdentifier);
            return false;
        }
        SourceSpan name = Trimmed(_token.Start, _token.End);
        Advance();
        if (_token.Kind != Kind.ClassDefStyleOpts) {
            Fail(DiagnosticCode.InvalidStyle);
            return false;
        }
        SourceSpan value = Trimmed(_token.Start, _token.End);
        if (!value.IsEmpty)
            StyleStatements.ClassDef(_document, Span(keyword).Start, value.End, name, value, Group);
        Advance();
        return true;
    }

    /// <summary><c>class CLASSENTITY_IDS STYLECLASS</c> or <c>style STYLE_ENTITY_IDS STYLE_DEFINITION_DATA</c>; an empty value does nothing.</summary>
    private bool StyleStatement() {
        Token keyword = _token;
        bool style = keyword.Kind == Kind.Style;
        Advance();
        if (_token.Kind != (style ? Kind.StyleEntityIds : Kind.ClassEntityIds)) {
            Fail(DiagnosticCode.InvalidStyle);
            return false;
        }
        SourceSpan targets = Span(_token);
        Advance();
        if (_token.Kind != (style ? Kind.StyleDefinitionData : Kind.StyleClass)) {
            Fail(DiagnosticCode.InvalidStyle);
            return false;
        }
        SourceSpan value = Trimmed(_token.Start, _token.End);
        if (!value.IsEmpty)
            StyleStatements.Statement(_document, style ? SyntaxKind.StyleStatement : SyntaxKind.StyleClassAssignment, Span(keyword).Start, value.End, targets, value, Group);
        Advance();
        return true;
    }
}
