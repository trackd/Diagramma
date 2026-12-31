namespace Diagramma.Mermaid.Diagrams.C4;

/// <summary>
/// C4 parser: Mermaid 13's C4 lexer (the start conditions and rule order of v12's <c>c4Diagram.jison</c>, with v13's changes)
/// over the <see cref="JisonText"/> view, and its statement grammar. A malformed statement reports one diagnostic and parsing
/// resumes at the next line; relationship ends are looked up once the whole diagram is read, as in Mermaid. Allocation-free
/// once the document's tables are warm.
/// <para>
/// Two readings differ from Mermaid's, which lose meaning: <c>\"</c> inside a quoted argument is a quote (Mermaid ends the
/// argument there), and blanks between a closing quote and the next comma are no argument (Mermaid reads an empty one, which
/// shifts the rest).
/// </para>
/// </summary>
internal ref struct C4SyntaxParser {
    private enum Kind : byte {
        Direction, Title, AccDescription, AccTitle, AccDescr, AccValue, AccBlockStart, AccBlockValue, AccBlockEnd, Comment, Newline,
        Header, Macro, LeftBrace, RightBrace,
        /// <summary><c>(</c>.</summary>
        ArgumentsOpen,
        /// <summary><c>(</c>, blanks and <c>,</c> before the first argument; <c>,,</c>; or <c>""</c>.</summary>
        EmptyArgument,
        ArgumentsClose, Comma, QuoteOpen, Text, QuoteClose, KeyStart, Key, KeyEquals, KeyValue, ValueClose,
        /// <summary>A character no rule of the current start condition takes.</summary>
        Error,
        /// <summary>jison's <c>EOF</c>: the text ended outside every start condition.</summary>
        Eof,
        /// <summary>The text ended inside a value or a macro: jison returned no <c>EOF</c>.</summary>
        End,
        /// <summary>Trivia: blanks.</summary>
        None,
    }

    private enum State : byte { Initial, Macro, Arguments, String, Key, KeyEquals, KeyValue, AccValue, AccBlock }

    private readonly record struct Token(Kind Kind, int Start, int End);

    /// <summary>What failed in a call's arguments, and where.</summary>
    private readonly record struct Problem(DiagnosticCode Code, SourceSpan Span);

    private static readonly Token s_none = new(Kind.None, 0, 0);
    private static readonly SearchValues<char> s_quoteOrLine = SearchValues.Create("\"\n");
    private static readonly SearchValues<char> s_argumentEnd = SearchValues.Create(",)\n");
    private static readonly SearchValues<char> s_titleEnd = SearchValues.Create(";\n");

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private readonly JisonText _jison;
    private readonly ReadOnlySpan<char> _text;
    private readonly int _n;
    private int _p;
    private State _state;
    private Token _token;
    /// <summary>Where the <c>accDescr {</c> before the current block value starts.</summary>
    private int _blockStart;
    /// <summary>Whether a comment lies between the previous token and this one.</summary>
    private bool _comment;
    /// <summary>Whether an empty <c>accDescr {}</c> lies between the previous token and this one.</summary>
    private bool _emptyBlock;
    private int _statement;
    private int _diagram;
    private int _parent;
    /// <summary>Braces opened by statements that failed: each takes one <c>}</c>.</summary>
    private int _strayBraces;
    /// <summary>Whether a named argument moves a relationship's end.</summary>
    private bool _namedEnds;
    /// <summary>Whether a style update names an end, so that it can lead a relationship elsewhere.</summary>
    private bool _movedEnds;

    private C4SyntaxParser(MermaidDocument document, JisonText jison) {
        _source = document.SourceText;
        _document = document;
        _jison = jison;
        _text = jison.Text.AsSpan(0, jison.Length);
        _n = jison.Length;
        _diagram = -1;
        _parent = -1;
    }

    internal static void Parse(MermaidDocument document) {
        var jison = JisonText.Build(document, v12Directives: false);
        try {
            var parser = new C4SyntaxParser(document, jison);
            parser.Run();
        }
        finally {
            jison.Release();
        }
    }

    /// <summary>Whether <paramref name="header"/> starts with one of the five headers, as a word.</summary>
    internal static bool IsHeader(ReadOnlySpan<char> header) => HeaderKind(header[..WordEnd(header, 0)]) is not null;

    private static C4DiagramKind? HeaderKind(ReadOnlySpan<char> word) => word switch {
        "C4Context" => C4DiagramKind.Context,
        "C4Container" => C4DiagramKind.Container,
        "C4Component" => C4DiagramKind.Component,
        "C4Dynamic" => C4DiagramKind.Dynamic,
        "C4Deployment" => C4DiagramKind.Deployment,
        _ => null,
    };

    private readonly int Add<T>(SyntaxKind kind, SourceSpan span, int parent, in T data) where T : struct {
        int payload = _document.Table<T>().Items.Add(data);
        return _document.AddRow(kind, span, parent, payload);
    }

    private readonly SourceSpan Span(int start, int end) => _jison.Span(start, end, _source.Length);

    private readonly SourceSpan Span(Token token) => Span(token.Start, token.End);

    /// <summary>The source of characters <paramref name="start"/>..<paramref name="end"/>, without the blanks around it.</summary>
    private readonly SourceSpan Trimmed(int start, int end) {
        SourceSpan span = Span(start, end);
        return C4Arguments.Trim(_source, span.Start, span.End);
    }

    private readonly ref C4DiagramData Diagram => ref _document.Table<C4DiagramData>().Items[_document.Row(_diagram).Payload];

    private readonly ref C4CallData Call(int row) => ref _document.Table<C4CallData>().Items[_document.Row(row).Payload];

    // ----- lexer --------------------------------------------------------------------------------------------------------------

    private readonly char At(int i) => i < _n ? _text[i] : '\0';

    private readonly int LineEnd(int i) => Until('\n', i);

    private readonly int Until(char c, int i) => _text[i..].IndexOf(c) is var at and >= 0 ? i + at : _n;

    private readonly int Until(SearchValues<char> values, int i) => _text[i..].IndexOfAny(values) is var at and >= 0 ? i + at : _n;

    private readonly int Spaces(int i) {
        while (i < _n && JavaScriptWhitespace.IsSpace(_text[i]))
            i++;
        return i;
    }

    /// <summary>The end of the run of <c>[ \t]</c> from <paramref name="i"/>.</summary>
    private readonly int Blanks(int i) {
        while (i < _n && _text[i] is ' ' or '\t')
            i++;
        return i;
    }

    /// <summary>The end of the run of <c>[ ]</c> from <paramref name="i"/>.</summary>
    private readonly int SpaceRun(int i) {
        while (i < _n && _text[i] == ' ')
            i++;
        return i;
    }

    private static int WordEnd(ReadOnlySpan<char> text, int i) {
        while (i < text.Length && (char.IsAsciiLetterOrDigit(text[i]) || text[i] == '_'))
            i++;
        return i;
    }

    private Token Emit(Kind kind, int end) {
        int start = _p;
        _p = end;
        return new(kind, start, end);
    }

    private Token Begin(State state, Kind kind, int end) {
        _state = state;
        return Emit(kind, end);
    }

    /// <summary>Moves to the next significant token. Commas, comments and an empty <c>accDescr {}</c> are no tokens of the grammar.</summary>
    private void Advance() {
        _comment = _emptyBlock = false;
        while (true) {
            _token = Next();
            switch (_token.Kind) {
                case Kind.Comment:
                    _comment = true;
                    continue;
                case Kind.AccBlockStart:
                    _blockStart = _token.Start;
                    _token = Next();
                    if (_token.Kind != Kind.AccBlockEnd)
                        return;
                    _emptyBlock = true;
                    continue;
                case Kind.None or Kind.Comma or Kind.AccBlockEnd:
                    continue;
                default:
                    return;
            }
        }
    }

    private Token Next() {
        if (_p >= _n)
            return new(_state == State.Initial ? Kind.Eof : Kind.End, _n, _n);
        char c = _text[_p];
        return _state switch {
            State.Initial => Initial(c),
            State.Macro => Open(c),
            State.Arguments => Argument(c),
            State.String => Quoted(c, Kind.Text, Kind.QuoteClose),
            State.Key => Begin(State.KeyEquals, Kind.Key, Until('=', _p)),
            State.KeyEquals => Equal(c),
            State.KeyValue => Quoted(c, Kind.KeyValue, Kind.ValueClose),
            State.AccValue => Begin(State.Initial, Kind.AccValue, LineEnd(_p)),
            _ => c == '}' ? Begin(State.Initial, Kind.AccBlockEnd, _p + 1) : Emit(Kind.AccBlockValue, Until('}', _p)),
        };
    }

    /// <summary>INITIAL: the rules in order.</summary>
    private Token Initial(char c) {
        int p = _p;
        if (c == 'd' && Direction() is { Kind: not Kind.None } direction)
            return direction;
        if (c is 't' or 'a' && Line() is { Kind: not Kind.None } line)
            return line;
        if (c == '%' && At(p + 1) == '%')
            return Emit(Kind.Comment, LineEnd(p + 2));
        if (JavaScriptWhitespace.IsSpace(c)) {
            // `\s*\n+`: the blanks up to the last line break of their run.
            int blanks = Spaces(p);
            int last = _text[p..blanks].LastIndexOf('\n');
            return last < 0 ? Emit(Kind.None, blanks) : Emit(Kind.Newline, p + last + 1);
        }
        int end = WordEnd(_text, p);
        if (end > p) {
            ReadOnlySpan<char> word = _text[p..end];
            if (HeaderKind(word) is not null)
                return Emit(Kind.Header, end);
            if (Classify(word, out _, out _))
                return Begin(State.Macro, Kind.Macro, end);
        }
        return Emit(c == '{' ? Kind.LeftBrace : c == '}' ? Kind.RightBrace : Kind.Error, p + 1);
    }

    /// <summary><c>direction[ \t]+(TB|BT|RL|LR)\b</c>.</summary>
    private Token Direction() {
        if (!_text[_p..].StartsWith("direction"))
            return s_none;
        int word = _p + 9, value = Blanks(word);
        return value > word && _text[value..WordEnd(_text, value)] is "TB" or "BT" or "RL" or "LR" ? Emit(Kind.Direction, value + 2) : s_none;
    }

    /// <summary>
    /// <c>title(?=\n)</c>, <c>title\s[^\n;]+</c>, <c>accDescription\s[^\n;]+</c>, <c>accTitle\s*:\s*</c>, <c>accDescr\s*:\s*</c> and
    /// <c>accDescr\s*\{\s*</c>.
    /// </summary>
    private Token Line() {
        int p = _p;
        ReadOnlySpan<char> text = _text[p..];
        if (text.StartsWith("title"))
            return At(p + 5) == '\n' ? Emit(Kind.Title, p + 5) : Value(Kind.Title, p + 5);
        if (text.StartsWith("accDescription") && Value(Kind.AccDescription, p + 14) is { Kind: not Kind.None } description)
            return description;
        bool title = text.StartsWith("accTitle");
        if (!title && !text.StartsWith("accDescr"))
            return s_none;
        int at = Spaces(p + 8);
        if (At(at) == ':')
            return Begin(State.AccValue, title ? Kind.AccTitle : Kind.AccDescr, Spaces(at + 1));
        return title || At(at) != '{' ? s_none : Begin(State.AccBlock, Kind.AccBlockStart, Spaces(at + 1));
    }

    /// <summary>A keyword that ends at <paramref name="after"/>, one blank and <c>[^\n;]+</c>.</summary>
    private Token Value(Kind kind, int after) {
        if (!JavaScriptWhitespace.IsSpace(At(after)))
            return s_none;
        int end = Until(s_titleEnd, after + 1);
        return end > after + 1 ? Emit(kind, end) : s_none;
    }

    /// <summary>After a macro's name: <c>\([ ]*,</c> (an empty first argument) or <c>(</c>.</summary>
    private Token Open(char c) {
        if (c != '(')
            return Emit(Kind.Error, _p + 1);
        int end = SpaceRun(_p + 1);
        return At(end) == ',' ? Begin(State.Arguments, Kind.EmptyArgument, end + 1) : Begin(State.Arguments, Kind.ArgumentsOpen, _p + 1);
    }

    private Token Argument(char c) {
        int p = _p;
        switch (c) {
            case ')':
                return Begin(State.Initial, Kind.ArgumentsClose, p + 1);
            case ',':
                return At(p + 1) == ',' ? Emit(Kind.EmptyArgument, p + 2) : Emit(Kind.Comma, p + 1);
            case '\n':
                // A line break leaves the arguments open; it is read outside them.
                _state = State.Initial;
                return s_none;
        }
        int at = Blanks(p), dollar = SpaceRun(p);
        if (At(at) == '"')
            return At(at + 1) == '"' ? Emit(Kind.EmptyArgument, at + 2) : Begin(State.String, Kind.QuoteOpen, at + 1);
        if (At(dollar) == '$')
            return Begin(State.Key, Kind.KeyStart, dollar + 1);
        int end = Until(s_argumentEnd, p);
        // Mermaid reads the blanks between a closing quote and a comma as one more, empty, argument.
        return Emit(at >= end && _text[p - 1] == '"' ? Kind.None : Kind.Text, end);
    }

    /// <summary>
    /// The text of a quoted argument, line breaks included. One that is not closed stops at the line break before a line that
    /// starts a macro call, which then ends the arguments.
    /// </summary>
    private Token Quoted(char c, Kind text, Kind close) {
        if (c == '"')
            return Begin(State.Arguments, close, _p + 1);
        int end = QuotedEnd(_p);
        if (At(end) != '"')
            _state = State.Initial;
        return end > _p ? Emit(text, end) : s_none;
    }

    /// <summary>
    /// The closing quote of the text at <paramref name="start"/>, or where an unclosed one stops. A <c>\"</c> is a quote inside the
    /// text, unless the argument ends right after it and it closes no inner pair (<c>"C:\"</c>), or nothing else closes the text.
    /// </summary>
    private readonly int QuotedEnd(int start) {
        int firstEscape = -1;
        bool paired = true;
        for (int i = start; ; i++) {
            i = Until(s_quoteOrLine, i);
            if (i >= _n || (_text[i] == '\n' && StartsCall(i + 1)))
                return firstEscape < 0 ? i : firstEscape;
            if (_text[i] == '\n')
                continue;
            if (i == start || _text[i - 1] != '\\' || (paired && At(Blanks(i + 1)) is ',' or ')' or '\n'))
                return i;
            if (firstEscape < 0)
                firstEscape = i;
            paired = !paired;
        }
    }

    /// <summary>Whether a macro's name and its <c>(</c> follow the blanks at <paramref name="i"/>.</summary>
    private readonly bool StartsCall(int i) {
        int start = Blanks(i), end = WordEnd(_text, start);
        return At(end) == '(' && Classify(_text[start..end], out _, out _);
    }

    /// <summary><c>=[ ]*"</c>.</summary>
    private Token Equal(char c) {
        int quote = c == '=' ? SpaceRun(_p + 1) : _p;
        return c == '=' && At(quote) == '"' ? Begin(State.KeyValue, Kind.KeyEquals, quote + 1) : Emit(Kind.Error, _p + 1);
    }

    // ----- grammar ------------------------------------------------------------------------------------------------------------

    private void Run() {
        Advance();
        while (_token.Kind == Kind.Newline)
            Advance();
        Token header = _token;
        SourceSpan keyword = Span(header);
        _statement = header.Start;
        _diagram = _parent = Add(SyntaxKind.C4Diagram, SourceSpan.FromBounds(keyword.Start, _source.Length), 0,
            new C4DiagramData { Keyword = keyword, Kind = HeaderKind(_text[header.Start..header.End]) ?? C4DiagramKind.Context });
        if (header.Kind != Kind.Header) {
            Fail(DiagnosticCode.ExpectedHeader);
        }
        else {
            Advance();
            if (!LineBreaks())
                Fail(DiagnosticCode.UnexpectedToken);
        }
        if (_token.Kind is Kind.Eof or Kind.End && !_document.HasErrors)
            _document.Error(new(keyword.End, 0), DiagnosticCode.EmptyDiagram); // Mermaid: where a statement should follow
        while (_token.Kind is not (Kind.Eof or Kind.End))
            Statement();
        if (_token.Kind == Kind.End && !_document.HasErrors)
            _document.Error(Span(_n, _n), DiagnosticCode.UnexpectedToken);
        for (int open = _parent; open != _diagram; open = _document.Row(open).Parent)
            _document.Error(Call(open).Brace > 0 ? new(Call(open).Brace, 1) : Call(open).Macro, DiagnosticCode.UnclosedBlock);
        if (!_document.HasErrors)
            CheckEnds();
    }

    /// <summary>Reports an error at the current token and skips to the next line. Returns whether the statement's text ends in <c>{</c>.</summary>
    private bool Fail(DiagnosticCode code) => Fail(code, Span(_token));

    private bool Fail(DiagnosticCode code, SourceSpan span) {
        _document.Error(span, code);
        int end = _token.Start;
        if (_token.Kind is not (Kind.Eof or Kind.End or Kind.Newline)) {
            end = _p = LineEnd(end);
            _state = State.Initial;
            Advance();
        }
        while (end > _statement && JavaScriptWhitespace.IsSpace(_text[end - 1]))
            end--;
        LineBreaks();
        if (end <= _statement)
            return false;
        if (_text[end - 1] == '}' && end - 1 > _statement)
            CloseBrace(end);
        return _text[end - 1] == '{';
    }

    /// <summary>A line break, and those after a <c>%%</c> comment right behind it.</summary>
    private bool LineBreaks() {
        if (_token.Kind != Kind.Newline)
            return false;
        do
            Advance();
        while (_token.Kind == Kind.Newline && _comment && !_emptyBlock);
        return true;
    }

    /// <summary>
    /// After a statement: a line break, a <c>}</c> that closes the boundary, the end, or after a title or accessibility line a macro
    /// on the same line.
    /// </summary>
    private void Separator(bool line = false) {
        if (LineBreaks() || _token.Kind == Kind.Eof || (_token.Kind == Kind.RightBrace && (_parent != _diagram || _strayBraces > 0))
            || (line && _token.Kind == Kind.Macro)) {
            return;
        }

        if (Fail(DiagnosticCode.UnexpectedToken))
            _strayBraces++;
    }

    /// <summary>Closes the innermost open brace with the <c>}</c> that ends at <paramref name="end"/>, when one is open.</summary>
    private void CloseBrace(int end) {
        if (_strayBraces > 0) {
            _strayBraces--;
            return;
        }
        if (_parent == _diagram)
            return;
        ref SyntaxRow closing = ref _document.Row(_parent);
        closing.Span = SourceSpan.FromBounds(closing.Span.Start, Span(end - 1, end).End);
        Call(_parent).IsClosed = true;
        _parent = closing.Parent;
    }

    private void Statement() {
        Token token = _token;
        _statement = token.Start;
        switch (token.Kind) {
            case Kind.RightBrace when _strayBraces > 0 || _parent != _diagram:
                // A boundary holds at least one element, relationship, style or boundary.
                if (_strayBraces == 0 && _document.Row(_parent).Kind == SyntaxKind.C4Boundary && !Call(_parent).HasStatements)
                    _document.Error(Span(token), DiagnosticCode.UnexpectedToken);
                CloseBrace(token.End);
                Advance();
                Separator();
                return;
            case Kind.Direction: {
                SourceSpan span = Span(token);
                Setting.Add(_document, span.Start, span.End, _parent, notRendered: false);
                Diagram.HasDirections = true;
                Advance();
                Separator();
                return;
            }
            case Kind.Title or Kind.AccDescription or Kind.AccTitle or Kind.AccDescr or Kind.AccBlockValue:
                if (!Member())
                    _document.Error(Span(token), DiagnosticCode.UnexpectedToken);
                if (TextLine(token))
                    Separator(line: true);
                return;
            case Kind.Macro:
                Member();
                Macro(token);
                return;
            default:
                Member();
                if (Fail(token.Kind == Kind.RightBrace ? DiagnosticCode.UnmatchedEnd : DiagnosticCode.UnexpectedToken))
                    _strayBraces++;
                return;
        }
    }

    /// <summary>Counts a statement of the open boundary; false for its first one, which no title or accessibility line may be.</summary>
    private readonly bool Member() {
        if (_parent == _diagram)
            return true;
        ref C4CallData block = ref Call(_parent);
        bool later = block.HasStatements;
        block.HasStatements = true;
        return later;
    }

    /// <summary><c>title</c>, <c>accDescription</c>, <c>accTitle:</c>, <c>accDescr:</c> or <c>accDescr { … }</c>.</summary>
    private bool TextLine(Token token) {
        SourceSpan span = Span(token);
        switch (token.Kind) {
            case Kind.Title:
                Add(SyntaxKind.Title, span, _parent, new PreambleData { Value = Trimmed(token.Start + 5, token.End) });
                break;
            case Kind.AccDescription:
                Preamble.AddAccessible(_document, false, span.Start, span.End, Trimmed(token.Start + 14, token.End), false);
                break;
            case Kind.AccBlockValue:
                if (At(_p) != '}') {
                    _token = Next();
                    Fail(DiagnosticCode.UnclosedDescription, Span(_blockStart, _blockStart + 8));
                    return false;
                }
                Preamble.AddAccessible(_document, false, Span(_blockStart, _blockStart + 1).Start, Span(_p, _p + 1).End, Trimmed(token.Start, token.End), true);
                break;
            default:
                Advance();
                if (_token.Kind != Kind.AccValue) {
                    Fail(DiagnosticCode.UnexpectedToken, _token.Kind is Kind.Eof or Kind.End ? Span(_token) : span);
                    return false;
                }
                Preamble.AddAccessible(_document, token.Kind == Kind.AccTitle, span.Start, Span(_token).End, Trimmed(_token.Start, _token.End), false);
                break;
        }
        Advance();
        return true;
    }

    /// <summary>An element, relationship, style or boundary: its name, its arguments, and for a boundary its braces.</summary>
    private void Macro(Token name) {
        Classify(_text[name.Start..name.End], out SyntaxKind kind, out byte value);
        bool boundary = kind == SyntaxKind.C4Boundary;
        SourceSpan macro = Span(name);
        int row = Add(kind, macro, _parent, new C4CallData { Macro = macro, Kind = value });
        Advance();
        if (Arguments(row, out int end) is { } problem) {
            bool brace = Fail(problem.Code, problem.Span);
            if (!brace && boundary && _token.Kind == Kind.LeftBrace) {
                brace = true;
                Call(row).Brace = Span(_token).Start;
                Advance();
                LineBreaks();
            }
            // The braces of a call that failed still hold statements, so the `}` matches.
            if (brace) {
                Call(row).HasStatements = true;
                _parent = row;
            }
            return;
        }
        _document.Row(row).Span = SourceSpan.FromBounds(macro.Start, Span(end - 1, end).End);
        if (kind is SyntaxKind.C4Element or SyntaxKind.C4Boundary)
            Declare(row, kind);

        bool nextLine = false;
        if (boundary && _token.Kind == Kind.Newline) {
            // The brace may start the next line.
            (int p, Token token, bool comment, bool emptyBlock) = (_p, _token, _comment, _emptyBlock);
            Advance();
            nextLine = _token.Kind == Kind.LeftBrace;
            if (!nextLine)
                (_p, _state, _token, _comment, _emptyBlock) = (p, State.Initial, token, comment, emptyBlock);
        }
        if (_token.Kind != Kind.LeftBrace) {
            if (!boundary) {
                Separator();
                return;
            }
            Call(row).IsClosed = true;
            if (Fail(DiagnosticCode.UnexpectedToken, _document.Row(row).Span))
                _strayBraces++;
            return;
        }

        // A brace after an element, relationship or style is reported, but it still opens a block so the closing brace matches.
        if (!boundary)
            _document.Error(Span(_token), DiagnosticCode.UnexpectedToken);
        Call(row).Brace = Span(_token).Start;
        _parent = row;
        Advance();
        if (LineBreaks() || nextLine)
            return;
        Call(row).HasStatements = true;
        if (Fail(DiagnosticCode.UnexpectedToken))
            _strayBraces++;
    }

    /// <summary><c>( argument { argument } )</c>: at least one. Returns what failed, with the cursor where it did.</summary>
    private Problem? Arguments(int row, out int end) {
        Token open = _token;
        end = open.End;
        if (open.Kind == Kind.EmptyArgument) {
            SourceSpan empty = Span(open.End - 1, open.End - 1);
            AddArgument(row, default, empty, empty);
        }
        else if (open.Kind != Kind.ArgumentsOpen) {
            return new(DiagnosticCode.UnexpectedToken, Span(open));
        }

        Advance();
        while (true) {
            Token token = _token;
            switch (token.Kind) {
                case Kind.ArgumentsClose:
                    if (_document.Row(row).FirstChild < 0)
                        return new(_document.Row(row).Kind == SyntaxKind.C4Element ? DiagnosticCode.InvalidIdentifier : DiagnosticCode.InvalidArguments, Span(token.Start, token.End));
                    end = token.End;
                    Advance();
                    return null;
                case Kind.Text or Kind.EmptyArgument: {
                    SourceSpan written = _text[token.End - 1] == ',' ? Span(token.End - 1, token.End - 1) : Trimmed(token.Start, token.End);
                    AddArgument(row, default, written, written);
                    break;
                }
                case Kind.QuoteOpen: {
                    Advance();
                    if (_token.Kind == Kind.Text)
                        Advance();
                    if (_token.Kind != Kind.QuoteClose)
                        return new(DiagnosticCode.UnterminatedString, Span(token.Start, _token.Start)); // Mermaid: the blanks before the quote too
                    SourceSpan written = Span(token.End - 1, _token.End);
                    AddArgument(row, default, written, written);
                    break;
                }
                case Kind.KeyStart: {
                    int start = token.End - 1;
                    Advance();
                    Token key = _token;
                    Advance();
                    if (_token.Kind != Kind.KeyEquals) {
                        // The name runs to the next `=`, over line breaks: recover where it starts.
                        _token = key;
                        // With a `=` behind it, what fails is the value: it needs quotes.
                        ReadOnlySpan<char> line = _text[start..LineEnd(start)];
                        // With none, Mermaid's lexer reads the name to the end of the text, and fails there.
                        if (key.End >= _n) {
                            int eof = SourceLines.EndOfText(_document.SourceText);
                            return new(DiagnosticCode.InvalidArguments, new SourceSpan(eof, 0));
                        }
                        if (key.End >= start + line.Length)
                            return new(DiagnosticCode.InvalidArguments, Trimmed(start, start + line.Length));
                        int value = key.End + 1;
                        int length = line[(value - start)..].IndexOfAny(',', ')');
                        // Mermaid fails at the `=` that no quote follows.
                        return new(DiagnosticCode.InvalidArguments, SourceSpan.FromBounds(Span(key.End, key.End).Start, Trimmed(value, length < 0 ? start + line.Length : value + length).End));
                    }
                    int quote = _token.End - 1;
                    Advance();
                    bool written = _token.Kind == Kind.KeyValue;
                    if (written)
                        Advance();
                    if (_token.Kind != Kind.ValueClose)
                        return new(DiagnosticCode.UnterminatedString, Span(token.Start, _token.Start));
                    if (!written)
                        return new(DiagnosticCode.InvalidArguments, Span(_token.Start, _token.End)); // at the closing quote
                    AddArgument(row, Trimmed(start, key.End), Span(start, _token.End), Span(quote, _token.End));
                    break;
                }
                default:
                    return new(DiagnosticCode.UnexpectedToken, Span(open.Start, Math.Max(open.End, token.Start)));
            }
            Advance();
        }
    }

    private void AddArgument(int row, SourceSpan name, SourceSpan raw, SourceSpan value) {
        Add(SyntaxKind.C4Argument, raw, row, new C4ArgumentData { Raw = raw, Name = name, Value = value });
        if (name.IsEmpty)
            return;
        ReadOnlySpan<char> key = C4Arguments.Key(_document, name);
        if (key is "from" or "to") {
            _namedEnds = true;
            _movedEnds |= _document.Row(row).Kind == SyntaxKind.C4Style;
            return;
        }
        SyntaxKind kind = _document.Row(row).Kind;
        bool style = kind == SyntaxKind.C4Style && (C4StyleKind)Call(row).Kind == C4StyleKind.UpdateElementStyle;
        if ((style && key is "alias" or "parentBoundary") || (kind is SyntaxKind.C4Element or SyntaxKind.C4Boundary && key is "alias"))
            Diagram.StructuralUpdates = true;
    }

    /// <summary>The alias of an element or boundary: its first argument, any text.</summary>
    private readonly void Declare(int row, SyntaxKind kind) {
        ref C4ArgumentData first = ref _document.Table<C4ArgumentData>().Items[_document.Row(_document.Row(row).FirstChild).Payload];
        ref C4CallData data = ref Call(row);
        if (first.Name.IsEmpty)
            data.Id = C4Arguments.InnerValue(_document, first.Value);
        if (data.Id.IsEmpty) {
            // A named first slot creates an unaliased identity before its named fields run; an empty one is an alias without
            // text. The structural pass tells them apart.
            Diagram.StructuralUpdates = true;
            return;
        }

        ReadOnlySpan<char> alias = _document.Text(data.Id);
        int existing = _document.FindId(alias);
        if (existing >= 0 && (kind == SyntaxKind.C4Boundary || _document.Row(existing).Kind == SyntaxKind.C4Boundary)) {
            Diagram.SharedDeclarations = true;
            existing = LastDefinition(_document, alias, kind);
        }
        if (kind == SyntaxKind.C4Element && existing >= 0)
            data.PreviousDefinition = existing + 1;
        _document.AddOrUpdateId(data.Id, row);
    }

    /// <summary>Mermaid rejects a relationship whose end names no element or boundary, wherever that one is declared.</summary>
    private readonly void CheckEnds() {
        // Every relationship would read every update; past the limit the layout refuses the diagram, or checks the ends itself.
        if (_movedEnds && C4Arguments.Styles(_document, MermaidLimits.MaxStyleEntries).Over >= 0)
            return;
        using var structure = C4Structure.Create(_document, Diagram.SharedDeclarations || Diagram.StructuralUpdates, int.MaxValue, out _);
        Buffer32<SourceSpan> fieldsBuffer = default;
        Span<SourceSpan> fields = fieldsBuffer[..(int)C4Arguments.Role.Count];
        int rows = _document.NodeCount;
        for (int row = _diagram + 1; row < rows; row++) {
            if (_document.Row(row).Kind != SyntaxKind.C4Relationship || !C4Arguments.Ends(_document, row, out fields[(int)C4Arguments.Role.From], out fields[(int)C4Arguments.Role.To]))
                continue;
            if (_namedEnds && !C4Arguments.Read(_document, row, fields, out _, out _, includeStyles: _movedEnds))
                return;
            SourceSpan from = fields[(int)C4Arguments.Role.From], to = fields[(int)C4Arguments.Role.To], call = _document.Row(row).Span;
            SourceSpan? unknown = !Known(structure, from) ? from : !Known(structure, to) ? to : null;
            if (unknown is { } end)
                // An end that a later UpdateRelStyle set is reported where it is written.
                _document.Error(end.Start > call.End ? C4Arguments.InnerValue(_document, end) : call, DiagnosticCode.InvalidEdge);
        }
    }

    private readonly bool Known(in C4Structure structure, SourceSpan end) =>
        (structure.Enabled ? structure.Endpoint(_document, end) : _document.FindId(C4Arguments.RawValue(_document, end))) >= 0;

    private static bool Classify(ReadOnlySpan<char> macro, out SyntaxKind kind, out byte value) {
        kind = SyntaxKind.C4Element;
        int element = macro switch {
            "Person" => (int)C4ElementKind.Person,
            "Person_Ext" => (int)C4ElementKind.PersonExt,
            "System" => (int)C4ElementKind.System,
            "System_Ext" => (int)C4ElementKind.SystemExt,
            "SystemDb" => (int)C4ElementKind.SystemDb,
            "SystemDb_Ext" => (int)C4ElementKind.SystemDbExt,
            "SystemQueue" => (int)C4ElementKind.SystemQueue,
            "SystemQueue_Ext" => (int)C4ElementKind.SystemQueueExt,
            "Container" => (int)C4ElementKind.Container,
            "Container_Ext" => (int)C4ElementKind.ContainerExt,
            "ContainerDb" => (int)C4ElementKind.ContainerDb,
            "ContainerDb_Ext" => (int)C4ElementKind.ContainerDbExt,
            "ContainerQueue" => (int)C4ElementKind.ContainerQueue,
            "ContainerQueue_Ext" => (int)C4ElementKind.ContainerQueueExt,
            "Component" => (int)C4ElementKind.Component,
            "Component_Ext" => (int)C4ElementKind.ComponentExt,
            "ComponentDb" => (int)C4ElementKind.ComponentDb,
            "ComponentDb_Ext" => (int)C4ElementKind.ComponentDbExt,
            "ComponentQueue" => (int)C4ElementKind.ComponentQueue,
            "ComponentQueue_Ext" => (int)C4ElementKind.ComponentQueueExt,
            _ => -1,
        };
        if (element >= 0) {
            value = (byte)element;
            return true;
        }

        kind = SyntaxKind.C4Boundary;
        int boundary = macro switch {
            "Boundary" => (int)C4BoundaryKind.Boundary,
            "Enterprise_Boundary" => (int)C4BoundaryKind.EnterpriseBoundary,
            "System_Boundary" => (int)C4BoundaryKind.SystemBoundary,
            "Container_Boundary" => (int)C4BoundaryKind.ContainerBoundary,
            "Deployment_Node" => (int)C4BoundaryKind.DeploymentNode,
            "Node" => (int)C4BoundaryKind.Node,
            "Node_L" => (int)C4BoundaryKind.NodeLeft,
            "Node_R" => (int)C4BoundaryKind.NodeRight,
            _ => -1,
        };
        if (boundary >= 0) {
            value = (byte)boundary;
            return true;
        }

        kind = SyntaxKind.C4Relationship;
        int relation = macro switch {
            "Rel" => (int)C4RelationKind.OneWay,
            "BiRel" => (int)C4RelationKind.TwoWay,
            "Rel_Back" => (int)C4RelationKind.Back,
            "Rel_U" or "Rel_Up" => (int)C4RelationKind.Up,
            "Rel_D" or "Rel_Down" => (int)C4RelationKind.Down,
            "Rel_L" or "Rel_Left" => (int)C4RelationKind.Left,
            "Rel_R" or "Rel_Right" => (int)C4RelationKind.Right,
            "RelIndex" => (int)C4Arguments.IndexedRelation,
            _ => -1,
        };
        if (relation >= 0) {
            value = (byte)relation;
            return true;
        }

        kind = SyntaxKind.C4Style;
        int style = macro switch {
            "UpdateElementStyle" => (int)C4StyleKind.UpdateElementStyle,
            "UpdateRelStyle" => (int)C4StyleKind.UpdateRelStyle,
            "UpdateLayoutConfig" => (int)C4StyleKind.UpdateLayoutConfig,
            _ => -1,
        };
        value = (byte)Math.Max(style, 0);
        return style >= 0;
    }

    /// <summary>Raw declaration namespaces remain separate from mutable pixel aliases.</summary>
    internal static int LastDefinition(MermaidDocument document, ReadOnlySpan<char> alias, SyntaxKind kind) {
        int last = document.FindId(alias);
        if (last < 0 || document.Row(last).Kind == kind)
            return last;
        for (int row = last - 1; row > 0; row--) {
            if (document.Row(row).Kind == kind && document.Text(document.Table<C4CallData>().Items[document.Row(row).Payload].Id).SequenceEqual(alias))
                return row;
        }

        return -1;
    }
}
