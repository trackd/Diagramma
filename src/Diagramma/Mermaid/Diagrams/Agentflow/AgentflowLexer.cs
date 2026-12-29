using System.Runtime.CompilerServices;

namespace Diagramma.Mermaid.Diagrams.Agentflow;

/// <summary>
/// Mermaid 13's agentflow lexer (<c>shared/parser/flow-lexer.ts</c> with <c>diagram-agentflow/parser/lexer.ts</c>): one token at a
/// time, each state with the rules of the jison start condition it is named after. Scans that several rules or places share keep
/// where they ended, so every character is read a bounded number of times.
/// </summary>
internal ref struct AgentflowLexer {
    private enum State : byte {
        Initial, String, Markdown, Title, Description, MultilineDescription, Direction, Text, Ellipse, Trapezoid, EdgeText, Click, Callback, Arguments, Data, DataString,
    }

    [InlineArray(5)]
    private struct DirectionStarts {
        private int _first;
    }

    private static readonly SearchValues<char> s_breaks = SearchValues.Create("\r\n");
    private static readonly SearchValues<char> s_lineEnds = SearchValues.Create("\r\n\u2028\u2029");
    private static readonly SearchValues<char> s_word = SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789!\"$%&'*+.`?\\_/");
    private static readonly SearchValues<char> s_textStop = SearchValues.Create("[](){}|%\"");
    private static readonly SearchValues<char> s_ellipseStop = SearchValues.Create("()[]{}-/%\"");
    private static readonly SearchValues<char> s_trapezoidStop = SearchValues.Create("\\[](){}/%");
    private static readonly SearchValues<char> s_markdownStop = SearchValues.Create("`\"");
    private static readonly SearchValues<char> s_dataStop = SearchValues.Create("}^\"");

    private readonly ReadOnlySpan<char> _text;
    private int _p;
    private State _state;
    private State[] _stack;
    private int _depth;
    private bool _header; // the keyword that opens the diagram is still to come
    private bool _emptyValue, _ended;
    private bool _emitted;

    // Where the scans ended last.
    private int _spacesFrom, _spacesTo;
    private int _tabsFrom, _tabsTo;
    private int _dashFrom, _dashTo;
    private int _linkFrom, _link, _startLink, _dotted;
    private int _nextDirection, _directionLine;
    private DirectionStarts _directions;
    private int _nextAt, _runEnd, _runAt;

    internal AgentflowToken Kind { get; private set; }
    internal int Start { get; private set; }
    internal int End { get; private set; }
    /// <summary>Where the last <c>click</c> or <c>accDescr {</c> stands, which have no token of their own.</summary>
    internal int KeywordStart { get; private set; }
    /// <summary>The direction a <see cref="AgentflowToken.DirectionStatement"/> sets, and where its keyword stands.</summary>
    internal DiagramDirection Direction { get; private set; }
    internal int DirectionStart { get; private set; }

    internal AgentflowLexer(ReadOnlySpan<char> text, int start) {
        _text = text;
        _stack = [];
        _header = true;
        Reset(start);
    }

    internal void Dispose() {
        if (_stack.Length > 0)
            ArrayPool<State>.Shared.Return(_stack);
        _stack = [];
    }

    /// <summary>Reads on from <paramref name="at"/> as at the start of a statement.</summary>
    internal void Restart(int at) {
        _header = false;
        Reset(at);
    }

    private void Reset(int at) {
        _p = at;
        (_state, _depth, _emptyValue, _ended) = (State.Initial, 0, false, false);
        (_spacesFrom, _spacesTo, _tabsFrom, _tabsTo) = (-1, -1, -1, -1);
        (_dashFrom, _dashTo, _linkFrom) = (-1, -1, -1);
        (_nextDirection, _directionLine) = (-1, -1);
        (_nextAt, _runEnd, _runAt) = (-1, 0, -1);
    }

    /// <summary>The character at <paramref name="at"/>; Mermaid reads a line break behind the text.</summary>
    private readonly char At(int at) => at < _text.Length ? _text[at] : at == _text.Length ? '\n' : '\0';

    internal void Next() {
        while (_p <= _text.Length) {
            int before = _p;
            _emitted = false;
            if (!Step(At(_p)) || _p == before) {
                _p = before;
                Emit(AgentflowToken.Error, char.IsHighSurrogate(At(_p)) && char.IsLowSurrogate(At(_p + 1)) ? 2 : 1);
                (_state, _depth) = (State.Initial, 0);
                return;
            }
            if (_emitted)
                return;
        }
        Start = End = _text.Length;
        if (!_emptyValue) {
            // jison's <<EOF>> matches the states whose rule takes an empty value.
            _emptyValue = true;
            Kind = _state switch {
                State.Title or State.Description => AgentflowToken.AccessibleValue,
                State.MultilineDescription => AgentflowToken.MultilineDescription,
                State.Click => AgentflowToken.ClickTarget,
                State.Callback => AgentflowToken.Callback,
                State.Arguments => AgentflowToken.Arguments,
                _ => AgentflowToken.End,
            };
            if (Kind != AgentflowToken.End)
                return;
        }
        Kind = !_ended && _state == State.Initial ? AgentflowToken.Eof : AgentflowToken.End;
        _ended = true;
    }

    private bool Emit(AgentflowToken kind, int length) => EmitTo(kind, _p + length);

    private bool EmitTo(AgentflowToken kind, int end) {
        Kind = kind;
        (Start, End) = (Math.Min(_p, _text.Length), Math.Min(end, _text.Length));
        _p = end;
        return _emitted = true;
    }

    private void Push(State state) {
        if (_depth == _stack.Length) {
            State[] next = ArrayPool<State>.Shared.Rent(Math.Max(16, 2 * _stack.Length));
            _stack.AsSpan(0, _depth).CopyTo(next);
            if (_stack.Length > 0)
                ArrayPool<State>.Shared.Return(_stack);
            _stack = next;
        }
        _stack[_depth++] = _state;
        _state = state;
    }

    private void Pop() => _state = _depth == 0 ? State.Initial : _stack[--_depth];

    // ----- scans -----

    private static bool IsSpace(char c) => JavaScriptWhitespace.IsSpace(c);

    private static bool IsWord(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';

    /// <summary>The next <paramref name="c"/>, or behind the line break Mermaid reads after the text.</summary>
    private readonly int Find(char c, int from) => from < _text.Length && _text[from..].IndexOf(c) is var at and >= 0 ? from + at : _text.Length + 1;

    private readonly int Find(SearchValues<char> stops, int from) =>
        from < _text.Length && _text[from..].IndexOfAny(stops) is var at and >= 0 ? from + at : _text.Length;

    private readonly int LineEnd(int at) => Find(s_breaks, at);

    /// <summary>The first character behind the white space at <paramref name="at"/>.</summary>
    private int Spaces(int at) {
        if (_spacesFrom >= 0 && at >= _spacesFrom && at <= _spacesTo)
            return _spacesTo;
        int end = at;
        while (end <= _text.Length && IsSpace(At(end)))
            end++;
        if (end > at)
            (_spacesFrom, _spacesTo) = (at, end);
        return end;
    }

    private int Tabs(int at) {
        if (_tabsFrom < 0 || at < _tabsFrom || at > _tabsTo) {
            int end = at;
            while (end < _text.Length && _text[end] is ' ' or '\t')
                end++;
            (_tabsFrom, _tabsTo) = (at, end);
        }
        return _tabsTo;
    }

    /// <summary>The ends of the links behind the white space at <paramref name="at"/>, each with the white space behind it: <c>--+[x&gt;]</c>, <c>--</c> and <c>-.+-</c>.</summary>
    private void Links(int at) {
        int from = Spaces(at);
        if (from == _linkFrom)
            return;
        _linkFrom = from;
        _link = _startLink = _dotted = -1;
        if (At(from) != '-')
            return;
        if (At(from + 1) == '-') {
            if (from < _dashFrom || from >= _dashTo) {
                int end = from;
                while (At(end) == '-')
                    end++;
                (_dashFrom, _dashTo) = (from, end);
            }
            _startLink = Spaces(from + 2);
            if (At(_dashTo) is 'x' or '>')
                _link = Spaces(_dashTo + 1);
        }
        else if (At(from + 1) == '.') {
            int end = from + 2;
            while (At(end) == '.')
                end++;
            if (At(end) == '-')
                _dotted = Spaces(end + 1);
        }
    }

    private readonly bool IsComment(int at) => At(at) == '%' && At(at + 1) == '%' && At(at + 2) != '{';

    /// <summary>Whether a <c>#name;</c> stands at <paramref name="at"/>, which no rule outside labels reads.</summary>
    private readonly bool IsEntity(int at) {
        int end = at + 1;
        while (IsWord(At(end)))
            end++;
        return end > at + 1 && At(end) == ';';
    }

    private readonly bool IsKeyword(ReadOnlySpan<char> word) => _text[_p..].StartsWith(word) && !IsWord(At(_p + word.Length));

    // ----- outside labels -----

    private bool Step(char c) => _state switch {
        State.Initial => Initial(c),
        State.String => String(c),
        State.Markdown => Markdown(c),
        State.Title or State.Description => Value(),
        State.MultilineDescription => MultilineValue(c),
        State.Direction => HeaderDirection(c),
        State.Text => Text(c),
        State.Ellipse => Ellipse(c),
        State.Trapezoid => Trapezoid(c),
        State.EdgeText => EdgeText(c),
        State.Click => Click(c),
        State.Callback => Callback(c),
        State.Arguments => Arguments(c),
        State.Data => Data(c),
        _ => DataString(c),
    };

    private bool Initial(char c) {
        if (_header) {
            // Only before the header does a comment win over what it holds.
            if (c is '%' or ' ' or '\t' && Comment())
                return true;
            if (_text[_p..].StartsWith("agentflow") && (At(_p + 9) == ';' || IsSpace(At(_p + 9))))
                return Header(9);
        }
        if (Keyword(c) || DirectionStatement() || LinkId(c) || Punctuation(c))
            return true;
        if (IsSpace(c))
            return Blank(c);
        if (c == '%' && Comment())
            return true;
        return char.IsAscii(c) ? Word() : AgentflowLetters.Contains(c) && Emit(AgentflowToken.Letter, 1);
    }

    private bool Header(int length) {
        if (_header) {
            _header = false;
            Push(State.Direction);
        }
        return Emit(AgentflowToken.Header, length);
    }

    private bool Keyword(char c) {
        switch (c) {
            case 'a':
                return Accessible() || IsKeyword("agentflow-beta") && Header(14);
            case '@' when At(_p + 1) == '{':
                Push(State.Data);
                return Emit(AgentflowToken.Data, 2);
            case '"':
                return Quote();
            case 'c':
                return Call() || Single("classDef", AgentflowToken.ClassDef) || Single("class", AgentflowToken.Class) || ClickKeyword() || Single("connector", AgentflowToken.Connector);
            case 'd':
                return Single("default", AgentflowToken.Default);
            case 'e':
                return Blanks("end", AgentflowToken.EndKeyword);
            case 'f':
                return Single("flow", AgentflowToken.Flow);
            case 'g':
                return Blanks("global", AgentflowToken.Global);
            case 'h':
                return _text[_p..].StartsWith("href") && IsSpace(At(_p + 4)) && Emit(AgentflowToken.Href, At(_p + 4) == '\r' && At(_p + 5) == '\n' ? 6 : 5);
            case 'i':
                return Single("interpolate", AgentflowToken.Interpolate);
            case 'l':
                return Single("linkStyle", AgentflowToken.LinkStyle);
            case 's':
                return Single("style", AgentflowToken.Style);
            case '_':
                return Single("_self", AgentflowToken.Window) || Single("_blank", AgentflowToken.Window) || Single("_parent", AgentflowToken.Window) || Single("_top", AgentflowToken.Window);
            default:
                return false;
        }
    }

    private bool Single(ReadOnlySpan<char> word, AgentflowToken kind) => IsKeyword(word) && Emit(kind, word.Length);

    private bool Blanks(ReadOnlySpan<char> word, AgentflowToken kind) => IsKeyword(word) && EmitTo(kind, Tabs(_p + word.Length));

    private bool Call() {
        if (!_text[_p..].StartsWith("call") || !IsSpace(At(_p + 4)))
            return false;
        Push(State.Callback);
        _p = Spaces(_p + 4);
        return true;
    }

    private bool ClickKeyword() {
        if (!_text[_p..].StartsWith("click") || !IsSpace(At(_p + 5)))
            return false;
        KeywordStart = _p;
        Push(State.Click);
        _p = Spaces(_p + 5);
        return true;
    }

    private bool Accessible() {
        ReadOnlySpan<char> rest = _text[_p..];
        bool title = rest.StartsWith("accTitle");
        if (!title && !rest.StartsWith("accDescr"))
            return false;
        int mark = Spaces(_p + 8);
        if (At(mark) == ':') {
            Push(title ? State.Title : State.Description);
            return EmitTo(title ? AgentflowToken.Title : AgentflowToken.Description, Spaces(mark + 1));
        }
        if (title || At(mark) != '{')
            return false;
        KeywordStart = _p;
        Push(State.MultilineDescription);
        _p = Spaces(mark + 1);
        return true;
    }

    private bool Comment() {
        int start = Tabs(_p);
        return IsComment(start) && EmitTo(AgentflowToken.Comment, LineEnd(start));
    }

    private bool Blank(char c) {
        if (Link() || c is ' ' or '\t' && Comment())
            return true;
        int end = _p;
        while (end <= _text.Length && At(end) is '\r' or '\n')
            end++;
        return end > _p ? EmitTo(AgentflowToken.Newline, end) : Emit(AgentflowToken.Space, 1);
    }

    private bool Link() {
        Links(_p);
        if (_link >= 0)
            return EmitTo(AgentflowToken.Link, _link);
        if (_startLink >= 0) {
            Push(State.EdgeText);
            return EmitTo(AgentflowToken.StartLink, _startLink);
        }
        return _dotted >= 0 && EmitTo(AgentflowToken.Link, _dotted);
    }

    /// <summary>
    /// <c>.*direction\s+(TB|BT|RL|LR|TD)[^\n]*</c>, with a rule for each direction in that order: a line that has one is a direction
    /// statement from wherever a token starts before it.
    /// </summary>
    private bool DirectionStatement() {
        if (_nextDirection < _p)
            _nextDirection = _text[_p..].IndexOf("direction", StringComparison.Ordinal) is var next and >= 0 ? _p + next : int.MaxValue;
        if (_nextDirection == int.MaxValue)
            return false;
        Span<int> starts = _directions;
        if (_directionLine < _p) {
            _directionLine = Find(s_lineEnds, _p);
            starts.Fill(-1);
            for (int at = _nextDirection; at < _directionLine;) {
                int name = Spaces(at + 9);
                int rule = name == at + 9 ? -1 : (At(name), At(name + 1)) switch {
                    ('T', 'B') => 0,
                    ('B', 'T') => 1,
                    ('R', 'L') => 2,
                    ('L', 'R') => 3,
                    ('T', 'D') => 4,
                    _ => -1,
                };
                if (rule >= 0)
                    starts[rule] = at;
                int more = _text[(at + 9).._directionLine].IndexOf("direction", StringComparison.Ordinal);
                at = more < 0 ? _directionLine : at + 9 + more;
            }
        }
        for (int rule = 0; rule < 5; rule++) {
            if (starts[rule] < _p)
                continue;
            Direction = rule switch {
                1 => DiagramDirection.BottomToTop,
                2 => DiagramDirection.RightToLeft,
                3 => DiagramDirection.LeftToRight,
                _ => DiagramDirection.TopToBottom,
            };
            DirectionStart = starts[rule];
            return EmitTo(AgentflowToken.DirectionStatement, LineEnd(Spaces(DirectionStart + 9)));
        }
        return false;
    }

    /// <summary>A run without blanks and quotes up to its last <c>@</c> that no <c>{</c> or <c>"</c> follows.</summary>
    private bool LinkId(char c) {
        if (_nextAt < _p)
            _nextAt = _text[_p..].IndexOf('@') is var next and >= 0 ? _p + next : int.MaxValue;
        if (_nextAt == int.MaxValue || c == '"' || IsSpace(c))
            return false;
        if (_p >= _runEnd) {
            int end = _p;
            while (end < _text.Length && _text[end] != '"' && !IsSpace(_text[end]))
                end++;
            (_runEnd, _runAt) = (end, -1);
            for (int at = end - 1; at >= _nextAt; at--) {
                if (_text[at] == '@' && At(at + 1) is not ('{' or '"')) {
                    _runAt = at;
                    break;
                }
            }
        }
        return _runAt > _p && EmitTo(AgentflowToken.LinkId, _runAt + 1);
    }

    private bool Punctuation(char c) {
        switch (c) {
            case >= '0' and <= '9':
                int end = _p + 1;
                while (char.IsAsciiDigit(At(end)))
                    end++;
                return EmitTo(AgentflowToken.Number, end);
            case '#':
                return !IsCode(_p) && Emit(AgentflowToken.Hash, 1);
            case ':':
                return At(_p + 1) == ':' && At(_p + 2) == ':' ? Emit(AgentflowToken.ClassMark, 3) : Emit(AgentflowToken.Colon, 1);
            case '&':
                return Emit(AgentflowToken.Ampersand, 1);
            case ';':
                return Emit(AgentflowToken.Semicolon, 1);
            case ',':
                return Emit(AgentflowToken.Comma, 1);
            case '*':
                return Emit(AgentflowToken.Star, 1);
            case '^':
                return Emit(AgentflowToken.Up, 1);
            case '<':
                return Emit(AgentflowToken.TagStart, 1);
            case '-':
                return Link() || Word() || Emit(AgentflowToken.Minus, 1);
            case '[' when At(_p + 1) == '|':
                return Emit(AgentflowToken.Properties, 2);
            case '[' or '(' or '|' or '{':
                return Opener(c);
            case '>':
                Push(State.Text);
                return Emit(AgentflowToken.TagEnd, 1);
            case '\\' when At(_p + 1) == '|':
                return Emit(AgentflowToken.Separator, 2);
            case 'v' when !IsWord(At(_p + 1)):
                return Emit(AgentflowToken.Down, 1);
            default:
                return false;
        }
    }

    /// <summary>Whether the <c>#</c> at <paramref name="at"/> starts a character code; in a style it is a colour, and its <c>;</c> the statement's end.</summary>
    private readonly bool IsCode(int at) =>
        IsEntity(at) && !StyleSemicolons.InStyle(_text[(_text[..at].LastIndexOfAny(";\r\n") + 1)..at]);

    private bool Word() {
        int end = _p;
        while (end < _text.Length) {
            int run = _text[end..].IndexOfAnyExcept(s_word);
            end = run < 0 ? _text.Length : end + run;
            if (At(end) == '#' && !IsCode(end) || At(end) == '-' && At(end + 1) is not ('>' or '-' or '.'))
                end++;
            else
                break;
        }
        return end > _p && EmitTo(AgentflowToken.Word, end);
    }

    /// <summary>The shape openers, also inside a label.</summary>
    private bool Opener(char c) {
        char next = At(_p + 1);
        (State state, AgentflowToken kind, int length) = (c, next) switch {
            ('(', '-') => (State.Ellipse, AgentflowToken.EllipseStart, 2),
            ('(', '[') => (State.Text, AgentflowToken.StadiumStart, 2),
            ('(', '(') when At(_p + 2) == '(' => (State.Text, AgentflowToken.DoubleCircleStart, 3),
            ('(', _) => (State.Text, AgentflowToken.RoundStart, 1),
            ('[', '[') => (State.Text, AgentflowToken.SubroutineStart, 2),
            ('[', '(') => (State.Text, AgentflowToken.CylinderStart, 2),
            ('[', '/') => (State.Trapezoid, AgentflowToken.TrapezoidStart, 2),
            ('[', '\\') => (State.Trapezoid, AgentflowToken.InvertedStart, 2),
            ('[', _) => (State.Text, AgentflowToken.SquareStart, 1),
            ('|', _) => (State.Text, AgentflowToken.Pipe, 1),
            ('{', _) => (State.Text, AgentflowToken.DiamondStart, 1),
            _ => (State.Initial, AgentflowToken.Error, 0),
        };
        if (length == 0)
            return false;
        Push(state);
        return Emit(kind, length);
    }

    // ----- strings and labels -----

    private bool Quote() {
        bool markdown = At(_p + 1) == '`';
        Push(markdown ? State.Markdown : State.String);
        _p += markdown ? 2 : 1;
        return true;
    }

    private bool Skip(int length) {
        Pop();
        _p += length;
        return true;
    }

    private bool Close(AgentflowToken kind, int length) {
        Pop();
        return Emit(kind, length);
    }

    private bool String(char c) => c != '"' ? EmitTo(AgentflowToken.String, Find('"', _p)) : At(_p + 1) == '`' ? Quote() : Skip(1);

    private bool Markdown(char c) {
        if (c == '"')
            return Quote();
        if (c == '`')
            return At(_p + 1) == '"' && Skip(2);
        return EmitTo(AgentflowToken.Markdown, Behind(Find(s_markdownStop, _p + 1)));
    }

    /// <summary>A run that reaches the end of the text takes the line break behind it.</summary>
    private readonly int Behind(int end) => end >= _text.Length ? _text.Length + 1 : end;

    private bool LabelComment() {
        if (At(_p + 2) == '{')
            return false;
        _p = LineEnd(_p);
        return true;
    }

    private bool Text(char c) {
        char next = At(_p + 1);
        switch (c) {
            case '(' or '[' or '{':
                return Opener(c);
            case ']':
                return next == ')' ? Close(AgentflowToken.StadiumEnd, 2) : next == ']' ? Close(AgentflowToken.SubroutineEnd, 2) : Close(AgentflowToken.SquareEnd, 1);
            case ')':
                return next == ']' ? Close(AgentflowToken.CylinderEnd, 2) :
                    next == ')' && At(_p + 2) == ')' ? Close(AgentflowToken.DoubleCircleEnd, 3) : Close(AgentflowToken.RoundEnd, 1);
            case '|':
                return Close(AgentflowToken.Pipe, 1);
            case '}':
                return Close(AgentflowToken.DiamondEnd, 1);
            case '"':
                return Quote();
            case '%' when next == '%':
                return LabelComment();
            default:
                return Run(s_textStop);
        }
    }

    /// <summary>Text up to one of <paramref name="stops"/>, of which a <c>%</c> counts only before another one.</summary>
    private bool Run(SearchValues<char> stops) {
        int end = Find(stops, _p + 1);
        while (end < _text.Length && _text[end] == '%' && At(end + 1) != '%')
            end = Find(stops, end + 1);
        return EmitTo(AgentflowToken.Text, Behind(end));
    }

    private bool Ellipse(char c) {
        switch (c) {
            case '"':
                return Quote();
            case '%' when IsComment(_p):
                return LabelComment();
            case '-' or '/' or ')' when At(_p + 1) == ')':
                return Close(AgentflowToken.EllipseEnd, 2);
            case '(' or '[' or '{':
                return Opener(c);
            case ')' or ']' or '}':
                return false;
        }
        int end = _p;
        do
            end = Find(s_ellipseStop, end + 1);
        while (end < _text.Length && (_text[end] is '-' or '/' && At(end + 1) != ')' || _text[end] == '%' && !IsComment(end)));
        return EmitTo(AgentflowToken.Text, Behind(end));
    }

    private bool Trapezoid(char c) {
        bool end = At(_p + 1) == ']';
        switch (c) {
            case '"':
                return Quote();
            case '%' when At(_p + 1) == '%':
                return LabelComment();
            case '(' or '\\' or ']' or ')' or '?' or '=' when end:
                return Close(AgentflowToken.TrapezoidEnd, 2);
            case '/' when end:
                return Close(AgentflowToken.InvertedEnd, 2);
            case '(' or '[' or '{':
                return Opener(c);
            case '\\' or '/':
                return Emit(AgentflowToken.Text, 1);
            case ']' or ')' or '}':
                return false;
            default:
                return Run(s_trapezoidStop);
        }
    }

    private bool EdgeText(char c) {
        if (c == '"')
            return Quote();
        Links(_p);
        if (_link >= 0)
            return Close(AgentflowToken.Link, _link - _p);
        if (c == '-' && At(_p + 1) == '-')
            return false;
        int end = _p + 1;
        for (; end <= _text.Length; end++) {
            char at = At(end);
            if (at == '"' || at == '-' && At(end + 1) == '-')
                break;
            if (!IsSpace(at))
                continue;
            Links(end);
            if (_link >= 0)
                break;
            end = Spaces(end) - 1;
        }
        return EmitTo(AgentflowToken.EdgeText, end);
    }

    // ----- values -----

    private bool Value() {
        Pop();
        return EmitTo(AgentflowToken.AccessibleValue, LineEnd(_p));
    }

    private bool MultilineValue(char c) => c == '}' ? Skip(1) : EmitTo(AgentflowToken.MultilineDescription, Find('}', _p));

    private bool HeaderDirection(char c) {
        if (c == '"')
            return Quote();
        int end = _p, line = -1;
        while (end <= _text.Length && IsSpace(At(end))) {
            if (At(end) is '\r' or '\n')
                line = end + 1;
            end++;
        }
        if (line >= 0)
            return Close(AgentflowToken.NoDirection, line - _p);
        int length = (At(end), At(end + 1)) switch {
            ('L', 'R') or ('R', 'L') or ('T', 'B') or ('B', 'T') or ('T', 'D') or ('B', 'R') when !IsWord(At(end + 2)) => 2,
            ('<' or '>' or '^', _) => 1,
            ('v', var next) when !IsWord(next) => 1,
            _ => 0,
        };
        return length == 0 ? Opener(c) : Close(AgentflowToken.Direction, end + length - _p);
    }

    private bool Click(char c) {
        if (c == '"')
            return Quote();
        if (IsSpace(c))
            return Skip(c == '\r' && At(_p + 1) == '\n' ? 2 : 1);
        int end = _p + 1;
        while (end <= _text.Length && !IsSpace(At(end)))
            end++;
        return EmitTo(AgentflowToken.ClickTarget, end);
    }

    private bool Callback(char c) {
        if (c != '(')
            return EmitTo(AgentflowToken.Callback, Find('(', _p));
        int end = Spaces(_p + 1);
        if (At(end) == ')')
            return Skip(end + 1 - _p);
        Pop();
        Push(State.Arguments);
        _p++;
        return true;
    }

    private bool Arguments(char c) => c == ')' ? Skip(1) : EmitTo(AgentflowToken.Arguments, Find(')', _p));

    private bool Data(char c) {
        switch (c) {
            case '"':
                Push(State.DataString);
                return Emit(AgentflowToken.Data, 1);
            case '}':
                return Close(AgentflowToken.DataEnd, 1);
            case '^':
                return false;
            default:
                return EmitTo(AgentflowToken.Data, Behind(Find(s_dataStop, _p + 1)));
        }
    }

    private bool DataString(char c) => c == '"' ? Close(AgentflowToken.Data, 1) : EmitTo(AgentflowToken.Data, Find('"', _p));
}
