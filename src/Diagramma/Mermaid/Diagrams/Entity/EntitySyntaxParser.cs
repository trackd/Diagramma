namespace Diagramma.Mermaid.Diagrams.Entity;

/// <summary>
/// Entity relationship parser: Mermaid 13's ER lexer (the start conditions and rule order of v12's <c>erDiagram.jison</c>) over the
/// <see cref="JisonText"/> view, and its statement grammar, in which statements need no separator. A malformed statement reports one
/// diagnostic and parsing resumes at the next line, or behind the <c>}</c> of its attributes. Allocation-free once the document's
/// tables are warm. Where copying Mermaid would change what the diagram says, this parser differs: each place says so.
/// </summary>
internal ref struct EntitySyntaxParser {
    private enum Kind : byte {
        Header, AccTitle, AccDescr, AccDescrMultiline, AccDescrUnclosed, Direction, EntityName, Word, BlockStart, BlockStop, Hash, Comma,
        StyleSeparator, Colon, AttributeKey, AttributeWord,
        /// <summary>An attribute word in backticks; the token is what stands between them.</summary>
        AttributeQuoted,
        AttributeComment, BracketOpen, BracketClose, Style, ClassDef, Class, Subgraph, End, ZeroOrOne, OneOrMore, ZeroOrMore, OnlyOne, Parent,
        NonIdentifying, Identifying, Number, StyleText, Semicolon, Text,
        /// <summary>A character no other rule takes.</summary>
        Char,
        Newline, Eof,
        /// <summary>Trivia: blanks.</summary>
        None,
    }

    private enum State : byte { Initial, Block, Style }

    /// <param name="Kind">The rule that matched.</param>
    /// <param name="Start">Its first character in the view.</param>
    /// <param name="End">Behind its last character.</param>
    /// <param name="Value">Where the value of an accessibility statement or direction starts.</param>
    private readonly record struct Token(Kind Kind, int Start, int End, int Value = 0);

    /// <summary>An open subgraph.</summary>
    private struct Frame {
        /// <summary>Its row, or -1 when its header failed: its <c>end</c> still closes it.</summary>
        public int Row;
        /// <summary>The row that takes its statements.</summary>
        public int Scope;
        /// <summary>The first of its <see cref="Member"/>s.</summary>
        public int Members;
        /// <summary>Where its name starts: Mermaid 13 reports a subgraph left open there (UNCLOSED_SUBGRAPH at its name).</summary>
        public int NameStart;
    }

    /// <summary>An entity or closed subgraph an open subgraph mentions.</summary>
    private struct Member {
        public int Row;
    }

    private const int MaxDepth = 100;

    // What to write instead, for errors whose code does not say it. Constants: an error allocates nothing.
    private const string RelationshipHint = "Expected a relationship such as 'A ||--o{ B : label', with a cardinality at each end and a label.";
    private const string LabelHint = "Expected a label. Put a number or a keyword such as 'to', 'one' or 'end' in quotes: 'A ||--o{ B : \"to\"'.";
    private const string LineHint = "This line has no cardinality before it. Write a relationship as 'A ||--o{ B : label'; a '1' touches its line: 'A 1--1 B : label'.";
    private const string CardinalityHint = "This cardinality has no entity before it. Put an entity that is named like one in quotes: '\"1\"'.";
    private const string ClassesHint = "Expected one ':::' for an entity. Separate several classes with commas: 'A:::c,d'.";
    private const string CommaHint = "Expected a style such as 'stroke:red' behind the comma. Remove a comma at the end.";
    private const string AttributeHint = "Expected an attribute such as 'type name PK \"comment\"'. Write 'int x, y' as 'int x' and 'int y', and put a name that starts like a key in backticks: 'int `fk-id`'.";

    private const string LabelEndHint = "This starts a statement, which ends the label before it. If the words belong to the label, put it in quotes: 'A ||--o{ B : \"front end\"'. Otherwise put the statement on its own line.";

    private static readonly Token s_none = new(Kind.None, 0, 0);

    private const string Controls = "\0\u0001\u0002\u0003\u0004\u0005\u0006\u0007\b\v\f\u000E\u000F\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001A\u001B\u001C\u001D\u001E\u001F";
    private const string NotInNames = "\n\r!\"#$%&'()+,/:;<=>?@[\\]^`{|}~\u007F" + Controls;

    /// <summary>The ASCII characters Mermaid's <c>UNICODE_TEXT</c>, <c>([^\x00-\x7F]|\w|-|\*|\.)+</c>, leaves out.</summary>
    private static readonly SearchValues<char> s_notInNames = SearchValues.Create(NotInNames + " \t");
    /// <summary>What ends an unquoted relationship label: the characters no name or blank has.</summary>
    private static readonly SearchValues<char> s_notInLabels = SearchValues.Create(NotInNames);
    /// <summary>The ASCII characters <c>STYLE_TEXT</c>, <c>([^\x00-\x7F]|\w|-|\*)+</c>, leaves out.</summary>
    private static readonly SearchValues<char> s_notInStyles = SearchValues.Create(NotInNames + " \t.");
    /// <summary>What ends a quoted entity name (<c>"[^"%\r\n\v\b\\]+"</c>).</summary>
    private static readonly SearchValues<char> s_quotedNameEnds = SearchValues.Create("\"%\r\n\v\b\\");
    private static readonly SearchValues<char> s_lineEnds = SearchValues.Create("\n\u2028\u2029");
    /// <summary>JavaScript's <c>\s</c>.</summary>
    private static readonly SearchValues<char> s_spaces = SearchValues.Create(
        "\t\n\v\f\r \u00A0\u1680\u2000\u2001\u2002\u2003\u2004\u2005\u2006\u2007\u2008\u2009\u200A\u2028\u2029\u202F\u205F\u3000\uFEFF");
    /// <summary>The control characters that are no blank or line break, which no label can draw.</summary>
    private static readonly SearchValues<char> s_controls = SearchValues.Create(Controls
        + "\u007F\u0080\u0081\u0082\u0083\u0084\u0086\u0087\u0088\u0089\u008A\u008B\u008C\u008D\u008E\u008F"
        + "\u0090\u0091\u0092\u0093\u0094\u0095\u0096\u0097\u0098\u0099\u009A\u009B\u009C\u009D\u009E\u009F");

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private readonly JisonText _jison;
    private readonly ReadOnlySpan<char> _text;
    private readonly int _n;
    private readonly bool _controls; // whether the text has a control character at all
    private readonly SideTable<Frame> _frames;
    private readonly SideTable<Member> _members;
    private int _p;
    private State _state;
    private Token _token;
    private int _statement; // where the statement starts
    private int _last; // where the token before _token ends
    private int _diagram;
    private int _body; // the declaration whose attributes are read, or -1
    private bool _unfinished; // the text ended where a value had to come
    private Span<char> _view; // the source, for moving a token together that something was cut from
    private bool _cut; // whether directives or comment lines were cut
    private int _directives; // where the next cut directive is looked for in the authored text; -1 when there is none left

    // What a search ahead found last, for lexer rules that look to the end of a line or to a closing mark.
    private int _quoteFrom, _quoteAt, _tildeFrom, _tildeAt, _spaceFrom, _spaceAt, _lineFrom, _lineAt, _lineTilde;
    private int _rowFrom, _rowAt, _wordFrom, _wordAt;
    // The part of a line that was read ahead for directions, up to a label or the line's end, and the direction there.
    private int _directionStart, _directionStop, _directionLast, _directionEnd, _directionValue;
    private int _label; // where the label starts that the search for directions stopped at, or -1
    private bool _probing; // whether a line is read ahead for its directions

    private EntitySyntaxParser(MermaidDocument document, JisonText jison) {
        _source = document.SourceText;
        _document = document;
        _jison = jison;
        _text = jison.Text.AsSpan(0, jison.Length);
        _n = jison.Length;
        _controls = _text.ContainsAny(s_controls);
        _frames = document.Table<Frame>();
        _members = document.Table<Member>();
        _diagram = _body = _directives = _label = -1;
        _quoteFrom = _tildeFrom = _spaceFrom = _lineFrom = _rowFrom = _wordFrom = _directionStart = int.MaxValue;
    }

    internal static void Parse(MermaidDocument document) {
        // U+0085 is a control character no label can draw; Mermaid draws nothing for it. A no-break space, also a name's character, shows the same.
        if (document.SourceText[document.BodyStart..].Contains('\u0085'))
            document.OwnView()[document.BodyStart..].Replace('\u0085', '\u00A0');
        bool cut = document.SourceText[document.BodyStart..].Contains("%%", StringComparison.Ordinal);
        var jison = JisonText.BuildCut(document);
        try {
            var parser = new EntitySyntaxParser(document, jison);
            if (cut) {
                parser._cut = true;
                parser._view = document.OwnView();
                parser._directives = Math.Max(document.BodyStart, document.HeaderWordEnd);
            }
            parser.Run();
            parser.Directives(document.SourceText.Length);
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

    /// <summary>The source from the statement's start to the last token read.</summary>
    private readonly SourceSpan Read => Span(_statement, Math.Max(_statement, _last));

    /// <summary>Records the directives cut before <paramref name="end"/>.</summary>
    private void Directives(int end) {
        ReadOnlySpan<char> written = _document.AuthoredText;
        while (_directives >= 0 && _directives < end) {
            int open = written[_directives..].IndexOf("%%{", StringComparison.Ordinal);
            if (open < 0) {
                _directives = -1;
                return;
            }
            _directives += open;
            if (_directives >= end)
                return;
            int next = Preamble.AuthoredDirective(_document, _directives);
            _directives = next < 0 ? _directives + 3 : next;
        }
    }

    // ----- lexer --------------------------------------------------------------------------------------------------------------

    private readonly char At(int i) => i < _n ? _text[i] : '\0';

    private readonly int LineEnd(int i) => _text[i..].IndexOf('\n') is var at and >= 0 ? i + at : _n;

    private readonly int Spaces(int i) => _text[i..].IndexOfAnyExcept(s_spaces) is var at and >= 0 ? i + at : _n;

    /// <summary>The end of the run from <paramref name="i"/> of characters not in <paramref name="stops"/>, without line separators or blanks past ASCII at its end.</summary>
    private readonly int Run(SearchValues<char> stops, int i) {
        int end = _text[i..].IndexOfAny(stops) is var at and >= 0 ? i + at : _n;
        while (end > i && IsWide(_text[end - 1]))
            end--;
        return end;
    }

    /// <summary>
    /// A blank past ASCII, a line or paragraph separator included. Mermaid reads it as part of a name, which then is another entity
    /// that looks the same: here it is a blank at either end of a name.
    /// </summary>
    private static bool IsWide(char c) => c > 127 && JavaScriptWhitespace.IsSpace(c);

    /// <summary>Whether <paramref name="word"/> (lower case) is at <paramref name="i"/>, in any ASCII case.</summary>
    private readonly bool Literal(ReadOnlySpan<char> word, int i) => i + word.Length <= _n && Ascii.EqualsIgnoreCase(_text.Slice(i, word.Length), word);

    private static bool IsWord(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';

    private Token Emit(Kind kind, int end) {
        var token = new Token(kind, _p, end);
        _p = end;
        return token;
    }

    /// <summary>A keyword, with no word character behind it.</summary>
    private Token Keyword(ReadOnlySpan<char> word, Kind kind) =>
        Literal(word, _p) && !IsWord(At(_p + word.Length)) ? Emit(kind, _p + word.Length) : s_none;

    /// <summary>The next token; blanks are skipped.</summary>
    private Token Next() {
        while (_p < _n) {
            Token token = _state switch {
                State.Initial => Initial(_text[_p]),
                State.Block => Block(_text[_p]),
                _ => Style(_text[_p]),
            };
            if (token.Kind != Kind.None)
                return token;
        }
        return new(Kind.Eof, _n, _n);
    }

    /// <summary>INITIAL: erDiagram.jison's rules in order.</summary>
    private Token Initial(char c) {
        int p = _p;
        if ((c | 0x20) == 'a' && Accessible() is { Kind: not Kind.None } accessible)
            return accessible;
        if (!_probing && p != _label && Direction(p))
            return new(Kind.Direction, p, _p = _directionEnd, _directionValue);
        if (c is ' ' or '\t' or '\r' || IsWide(c))
            return Emit(Kind.None, p + 1);
        if (c == '\n') {
            int end = _text[p..].IndexOfAnyExcept('\n');
            return Emit(Kind.Newline, end < 0 ? _n : p + end);
        }
        if (c == '"') {
            int end = p + 1 + Math.Max(0, _text[(p + 1)..].IndexOfAny(s_quotedNameEnds));
            if (end > p + 1 && _text[end] == '"')
                return Emit(Kind.EntityName, end + 1);
            return Quote(p) is var close and >= 0 ? Emit(Kind.Word, close) : Emit(Kind.Char, p + 1);
        }
        if (char.IsAsciiLetterOrDigit(c) && Keyword(char.ToLowerInvariant(c)) is { Kind: not Kind.None } keyword)
            return keyword;
        char next = At(p + 1);
        Token mark = (c, next) switch {
            ('o', '|') => Emit(Kind.ZeroOrOne, p + 2),
            ('o', '{') => Emit(Kind.ZeroOrMore, p + 2),
            ('|', 'o') when !IsWord(At(p + 2)) => Emit(Kind.ZeroOrOne, p + 2),
            ('}', 'o') when !IsWord(At(p + 2)) => Emit(Kind.ZeroOrMore, p + 2),
            ('}', '|') or ('|', '{') => Emit(Kind.OneOrMore, p + 2),
            ('|', '|') => Emit(Kind.OnlyOne, p + 2),
            ('.', '.' or '-') or ('-', '.') => Emit(Kind.NonIdentifying, p + 2),
            ('-', '-') => Emit(Kind.Identifying, p + 2),
            (':', ':') when At(p + 2) == ':' => Emit(Kind.StyleSeparator, p + 3),
            (':', _) => Emit(Kind.Colon, p + 1),
            ('#', _) => Emit(Kind.Hash, p + 1),
            (',', _) => Emit(Kind.Comma, p + 1),
            ('[', _) => Emit(Kind.BracketOpen, p + 1),
            (']', _) => Emit(Kind.BracketClose, p + 1),
            ('{', _) => Emit(Kind.BlockStart, p + 1),
            _ => s_none,
        };
        if (mark.Kind == Kind.BlockStart)
            _state = State.Block;
        if (mark.Kind != Kind.None)
            return mark;
        return Run(s_notInNames, p) is var name && name > p ? Emit(Kind.Text, name) : Emit(Kind.Char, p + 1);
    }

    /// <summary>The rules that start with a letter or digit, in order for each.</summary>
    private Token Keyword(char c) {
        Token token = s_none;
        switch (c) {
            case 'c':
                token = Keyword("classdef", Kind.ClassDef);
                if (token.Kind == Kind.None)
                    return Keyword("class", Kind.Class);
                _state = State.Style;
                return token;
            case 'e':
                token = Keyword("erdiagram", Kind.Header);
                return token.Kind != Kind.None ? token : Keyword("end", Kind.End);
            case 's':
                token = Keyword("style", Kind.Style);
                if (token.Kind == Kind.None)
                    return Keyword("subgraph", Kind.Subgraph);
                _state = State.Style;
                return token;
            case 'm':
                if (Literal("many(", _p) && At(_p + 5) is '0' or '1' && At(_p + 6) == ')')
                    return Emit(At(_p + 5) == '0' ? Kind.ZeroOrMore : Kind.OneOrMore, _p + 7);
                return Keyword("many", Kind.ZeroOrMore);
            case 'o' when Literal("one", _p):
                token = Keyword("one or zero", Kind.ZeroOrOne);
                if (token.Kind == Kind.None)
                    token = Keyword("one or more", Kind.OneOrMore);
                if (token.Kind == Kind.None)
                    token = Keyword("one or many", Kind.OneOrMore);
                return token.Kind != Kind.None ? token : Keyword("one", Kind.OnlyOne);
            case 'o':
                token = Keyword("only one", Kind.OnlyOne);
                return token.Kind != Kind.None ? token : Keyword("optionally to", Kind.NonIdentifying);
            case 't':
                return Keyword("to", Kind.Identifying);
            case 'u':
                return At(_p + 1) is '.' or '-' or '|' ? Emit(Kind.Parent, _p + 1) : token;
            case 'z':
                token = Keyword("zero or one", Kind.ZeroOrOne);
                if (token.Kind == Kind.None)
                    token = Keyword("zero or more", Kind.ZeroOrMore);
                return token.Kind != Kind.None ? token : Keyword("zero or many", Kind.ZeroOrMore);
            case >= '0' and <= '9':
                return Digits(c);
            default:
                return token;
        }
    }

    /// <summary><c>1+</c>, <c>0+</c>, a <c>1</c> that is a cardinality, and the numbers that are names.</summary>
    private Token Digits(char c) {
        int p = _p;
        if (c is '0' or '1' && At(p + 1) == '+')
            return Emit(c == '0' ? Kind.ZeroOrMore : Kind.OneOrMore, p + 2);
        int end = p + 1;
        while (char.IsAsciiDigit(At(end)))
            end++;
        if (At(end) == '.' && char.IsAsciiDigit(At(end + 1))) {
            end += 2;
            while (char.IsAsciiDigit(At(end)))
                end++;
            return Emit(Kind.Number, end);
        }
        if (c != '1' || end > p + 1)
            return Emit(Kind.Number, end);
        // `1(?=\s+[A-Za-z_"'0-9])` and `1(?=(--|\.\.|\.-|-\.))`.
        int word = Spaces(p + 1);
        bool cardinality = word > p + 1 ? IsWord(At(word)) || At(word) is '"' or '\'' : At(p + 1) is '-' or '.' && At(p + 2) is '-' or '.';
        return Emit(cardinality ? Kind.OnlyOne : Kind.Number, p + 1);
    }

    /// <summary><c>accTitle\s*:\s*</c>, <c>accDescr\s*:\s*</c> and <c>accDescr\s*\{\s*</c>, with the value behind them.</summary>
    private Token Accessible() {
        int p = _p;
        bool title = Literal("acctitle", p);
        if (!title && !Literal("accdescr", p))
            return s_none;
        int mark = Spaces(p + 8);
        if (At(mark) == ':') {
            int value = Spaces(mark + 1);
            _unfinished |= !_probing && value == _n;
            return new(title ? Kind.AccTitle : Kind.AccDescr, p, _p = LineEnd(value), value);
        }
        if (title || At(mark) != '{')
            return s_none;
        int text = Spaces(mark + 1), close = _text[text..].IndexOf('}');
        return close < 0 ? new(Kind.AccDescrUnclosed, p, _p = _n, text) : new(Kind.AccDescrMultiline, p, _p = text + close + 1, text);
    }

    /// <summary>The end of <c>"[^"]*"</c> at <paramref name="i"/>, or -1.</summary>
    private int Quote(int i) {
        if (_quoteFrom > i + 1 || i + 1 > _quoteAt) {
            _quoteFrom = i + 1;
            _quoteAt = _text[(i + 1)..].IndexOf('"') is var at and >= 0 ? i + 1 + at : _n;
        }
        return _quoteAt < _n ? _quoteAt + 1 : -1;
    }

    /// <summary>The attributes between <c>{</c> and <c>}</c>.</summary>
    private Token Block(char c) {
        int p = _p;
        if (s_spaces.Contains(c))
            return Emit(Kind.None, Spaces(p));
        if ((c | 0x20) is 'p' or 'f' or 'u' && (At(p + 1) | 0x20) == 'k' && !IsWord(At(p + 2)))
            return Emit(Kind.AttributeKey, p + 2);
        if (Generic(p) is var generic and >= 0)
            return Emit(Kind.AttributeWord, generic);
        if (char.IsAsciiLetter(c) || c is '*' or '_' or '\u00B5' or >= '\u00C0') {
            int end = p + 1;
            while (end < _n && IsAttribute(_text[end]))
                end++;
            while (IsWide(_text[end - 1]))
                end--;
            return Emit(Kind.AttributeWord, end);
        }
        if (c == '`') {
            int length = _text[(p + 1)..].IndexOf('`');
            if (length == 0)
                return Emit(Kind.None, p + 2);
            int end = length < 0 ? _n : p + 1 + length;
            _p = Math.Min(_n, end + 1);
            return new(Kind.AttributeQuoted, p + 1, end);
        }
        if (c == '"' && Quote(p) is var close and >= 0)
            return Emit(Kind.AttributeComment, close);
        if (c != '}')
            return Emit(Kind.Char, p + 1);
        _state = State.Initial;
        return Emit(Kind.BlockStop, p + 1);
    }

    /// <summary><c>[A-Za-z0-9\-\_\[\]\(\)\.,\u00C0-\uFFFF\*]</c>.</summary>
    private static bool IsAttribute(char c) => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '[' or ']' or '(' or ')' or '.' or ',' or '*' or '\u00B5' or >= '\u00C0';

    /// <summary>
    /// <c>([^\s]*)[~].*[~]([^\s]*)</c> at <paramref name="i"/> (a type such as <c>list~int~</c>): its end, or -1. The first <c>~</c> is
    /// in the run of non-blanks there, the second is the line's last.
    /// </summary>
    private int Generic(int i) {
        if (_tildeFrom > i || i > _tildeAt) {
            _tildeFrom = i;
            _tildeAt = _text[i..].IndexOf('~') is var at and >= 0 ? i + at : _n;
        }
        if (_tildeAt == _n || _tildeAt >= NextSpace(i))
            return -1;
        if (_lineFrom > i || i > _lineAt) {
            _lineFrom = i;
            _lineAt = _text[i..].IndexOfAny(s_lineEnds) is var at and >= 0 ? i + at : _n;
            _lineTilde = i + _text[i.._lineAt].LastIndexOf('~');
        }
        return _lineTilde > _tildeAt ? NextSpace(_lineTilde + 1) : -1;
    }

    private int NextSpace(int i) {
        if (_spaceFrom > i || i > _spaceAt) {
            _spaceFrom = i;
            _spaceAt = _text[i..].IndexOfAny(s_spaces) is var at and >= 0 ? i + at : _n;
        }
        return _spaceAt;
    }

    /// <summary>The rest of a <c>style</c> or <c>classDef</c> line.</summary>
    private Token Style(char c) {
        int p = _p;
        if (s_spaces.Contains(c)) {
            int end = Spaces(p), line = _text[p..end].IndexOf('\n');
            if (line < 0)
                return Emit(Kind.None, end);
            // Mermaid's `\s+` takes a line break behind a blank, and the next line then joins the style: a blank nobody sees loses a
            // statement. Here the line ends; a statement that is not complete yet goes on (see `Continue`).
            _state = State.Initial;
            _p += line;
            return Emit(Kind.Newline, line > 0 ? end : _text[p..].IndexOfAnyExcept('\n') is var other and >= 0 ? p + other : _n);
        }
        Kind kind = c switch {
            ':' => Kind.Colon,
            ',' => Kind.Comma,
            '#' => Kind.Hash,
            ';' => Kind.Semicolon,
            _ => Kind.Char,
        };
        if (kind != Kind.Char)
            return Emit(kind, p + 1);
        int text = Run(s_notInStyles, p);
        return text > p ? Emit(Kind.StyleText, text) : Emit(Kind.Char, p + 1);
    }

    // ----- directions ---------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Whether <c>.*direction\s+TB[^\n]*</c> (then BT, RL, LR; in any case) matches at <paramref name="i"/>. These rules stand before
    /// those of every other statement, so a direction takes all that is before it on its line. Each part of a line is searched once.
    /// </summary>
    private bool Direction(int i) {
        if (i < _directionStart || i >= _directionStop)
            FindDirection(i);
        return i <= _directionLast;
    }

    /// <summary>
    /// Finds what <see cref="Direction"/> matches on the line at <paramref name="i"/>. Mermaid also reads a direction inside quotes, an
    /// accessible text and a relationship's label, and the line's entities or relationship are lost; here those stay text. The search stops
    /// at a label: where that ends depends on the entities before it, so the parser says it, and the rest of the line is searched from there.
    /// </summary>
    private void FindDirection(int i) {
        if (_rowFrom > i || i >= _rowAt) {
            _rowFrom = i;
            _rowAt = _text[i..].IndexOfAny(s_lineEnds) is var line and >= 0 ? Math.Max(i + 1, i + line) : _n;
        }
        if (_wordFrom > i || i > _wordAt) {
            _wordFrom = i;
            _wordAt = _text[i..].IndexOf("direction", StringComparison.OrdinalIgnoreCase) is var next and >= 0 ? i + next : _n;
        }
        _directionStart = i;
        _directionStop = _rowAt;
        _directionLast = -1;
        if (_wordAt >= _rowAt)
            return;

        (int p, State state) = (_p, _state);
        _probing = true;
        int found = int.MaxValue;
        int part = 0; // how much of `cardinality line cardinality … :` was read
        for (Token token = Next(); token.Kind != Kind.Eof && token.Start < _rowAt; token = Next()) {
            if (part == 4 && token.Kind is Kind.EntityName or Kind.Word or Kind.Text) {
                // Behind a label another statement may stand, which takes only what is behind the label.
                if (found == int.MaxValue)
                    _directionStop = _label = token.Start;
                break;
            }
            part = token.Kind switch {
                >= Kind.ZeroOrOne and <= Kind.Parent => part == 2 ? 3 : 1,
                Kind.Identifying or Kind.NonIdentifying => part == 1 ? 2 : 0,
                Kind.Colon => part == 3 ? 4 : 0,
                _ => part == 3 ? 3 : 0,
            };
            if (token.Kind is Kind.EntityName or Kind.Word or Kind.AttributeComment or Kind.AttributeQuoted or Kind.AccTitle or Kind.AccDescr or Kind.AccDescrMultiline)
                continue;
            int end = Math.Min(token.End, _rowAt);
            for (int at = token.Start; at < end && _text[at..end].IndexOf("direction", StringComparison.OrdinalIgnoreCase) is var offset and >= 0; at += offset + 9) {
                int word = at + offset + 9, value = Spaces(word);
                int kind = value == word ? -1 : (At(value) | 0x20, At(value + 1) | 0x20) switch {
                    ('t', 'b') => 0,
                    ('b', 't') => 1,
                    ('r', 'l') => 2,
                    ('l', 'r') => 3,
                    _ => -1,
                };
                // The first rule that matches wins, with the last place on the line.
                if (kind < 0 || kind > found)
                    continue;
                (found, _directionLast, _directionValue) = (kind, word - 9, value);
            }
        }
        _probing = false;
        (_p, _state) = (p, state);
        if (_directionLast >= 0)
            _directionEnd = LineEnd(_directionValue + 2);
    }

    /// <summary>How many blank-separated words stand from <paramref name="i"/> to the next mark no label holds (up to two).</summary>
    private readonly int WordsBeforeMark(int i) {
        int stop = _text[i..].IndexOfAny(s_notInLabels) is var mark and >= 0 ? i + mark : _text.Length, words = 0;
        for (bool inWord = false; i < stop && words < 2; i++) {
            bool blank = JavaScriptWhitespace.IsSpace(_text[i]);
            if (!blank && !inWord)
                words++;
            inWord = !blank;
        }
        return words;
    }

    /// <summary>Whether only blanks follow on the line.</summary>
    private readonly bool EndsLine(int i) => _text[i..Spaces(i)].IndexOf('\n') >= 0;

    /// <summary>
    /// The end of an unquoted relationship label whose first word ends at <paramref name="word"/>, or -1 when that word is all of it.
    /// Mermaid reads the first word alone, and <c>: two words</c> draws an entity <c>words</c>: here words stay one label, up to the end
    /// of the line, a <c>%%</c> (an error, as in Mermaid) or a statement that would otherwise be lost (see <see cref="Starts"/>).
    /// Other marks end it behind the first word: the words before them may belong to another statement (<c>: x C ||--|| D : y</c>).
    /// </summary>
    private int LabelEnd(int word) {
        int stop = word + _text[word..].IndexOfAny(s_notInLabels);
        int end = word;
        for (int at = word; ; end = at) {
            while (at < stop && JavaScriptWhitespace.IsSpace(_text[at]))
                at++;
            if (at >= stop)
                return _text[stop] == '\n' || (_text[stop] == '%' && At(stop + 1) == '%') ? end : -1;
            if (Starts(at, ref stop))
                return end;
            while (at < stop && !JavaScriptWhitespace.IsSpace(_text[at]))
                at++;
        }
    }

    /// <summary>
    /// Whether the word at <paramref name="i"/> of a label starts a statement that does something: <c>direction TB</c>,
    /// <c>classDef c fill:</c>, <c>end</c> in a subgraph, or <c>class A c</c> or <c>style A fill:</c> for an entity or closed subgraph that
    /// exists. Mermaid applies those two to nothing that comes later, so <c>: first class travel ticket</c> stays text, and then
    /// <paramref name="stop"/>, the label's next mark, moves behind the marks of such a statement.
    /// </summary>
    private bool Starts(int i, ref int stop) {
        int end = i + 1;
        while (end < stop && !JavaScriptWhitespace.IsSpace(_text[end]))
            end++;
        ReadOnlySpan<char> word = _text[i..end];
        if (Ascii.EqualsIgnoreCase(word, "end"))
            return _frames.Items.Count > 0;
        if (Ascii.EqualsIgnoreCase(word, "direction"))
            return IsDirection(i);
        bool style = Ascii.EqualsIgnoreCase(word, "style");
        if (!style && !Ascii.EqualsIgnoreCase(word, "class")) {
            return Ascii.EqualsIgnoreCase(word, "classdef") && StyleNames(end, out _) is var value and >= 0 && _text[value] == ':';
        }
        int last = style ? StyleNames(end, out bool known) : ClassNames(end, out known);
        if (last < 0 || known)
            return last >= 0;
        // A style has its colon behind `stop`, unless an earlier one was read to its end already.
        if (style && last >= stop)
            last = StyleEnd(last);
        if (last > stop)
            stop = last + _text[last..].IndexOfAny(s_notInLabels);
        return false;
    }

    /// <summary>Whether <c>direction TB</c> or another direction is at <paramref name="i"/>.</summary>
    private readonly bool IsDirection(int i) => Literal("direction", i) && Blanks(i + 9) is var value && value > i + 9
        && (Literal("tb", value) || Literal("bt", value) || Literal("lr", value) || Literal("rl", value) || IsDown(value));

    /// <summary>Whether <c>TD</c> is at <paramref name="i"/>, at the end of the line.</summary>
    private readonly bool IsDown(int i) => _text[i..] is ['T', 'D', ..] && EndsLine(i + 2);

    /// <summary>The colon behind the names and the property at <paramref name="i"/>, or -1, and whether one of the names exists.</summary>
    private readonly int StyleNames(int i, out bool known) {
        known = false;
        do {
            i = Blanks(_text[i] == ',' ? i + 1 : i);
            if (Run(s_notInStyles, i) is var name && name == i)
                return -1;
            known = known || _document.FindId(_text[i..name]) >= 0;
            i = Blanks(name);
        }
        while (_text[i] == ',');
        return Run(s_notInStyles, i) is var property && property > i && Blanks(property) is var colon && _text[colon] == ':' ? colon : -1;
    }

    /// <summary>The end of the style whose first colon is at <paramref name="colon"/>, or <paramref name="colon"/> when it is not complete on its line.</summary>
    private int StyleEnd(int colon) {
        (int p, State state) = (_p, _state);
        (_p, _state) = (colon, State.Style);
        bool part = true; // whether something stands before a comma or the end
        Token token = Next();
        while (token.Kind is Kind.StyleText or Kind.Colon or Kind.Hash || (part && token.Kind == Kind.Comma)) {
            part = token.Kind != Kind.Comma;
            token = Next();
        }
        (_p, _state) = (p, state);
        return !part ? colon : token.Kind switch {
            Kind.Semicolon => token.End,
            Kind.Newline => token.Start,
            _ => colon,
        };
    }

    /// <summary>The end of the blanks at <paramref name="i"/> on its line.</summary>
    private readonly int Blanks(int i) {
        while (_text[i] != '\n' && JavaScriptWhitespace.IsSpace(_text[i]))
            i++;
        return i;
    }

    /// <summary>
    /// The end of the names and the classes at <paramref name="i"/>, or -1, and whether one of the names exists. Then one class is enough.
    /// </summary>
    private int ClassNames(int i, out bool known) {
        (int p, State state, bool probing) = (_p, _state, _probing);
        (_p, _probing) = (i, true);
        known = false;
        int end = -1;
        Token token = Next();
        while (token.Kind == Kind.Text) {
            known = known || _document.FindId(_text[token.Start..token.End]) >= 0;
            token = Next();
            if (token.Kind != Kind.Comma)
                break;
            token = Next();
        }
        // A direction takes its line, so it is no class.
        while (token.Kind == Kind.Text && !IsDirection(token.Start)) {
            end = token.End;
            if (known || Next().Kind != Kind.Comma)
                break;
            end = -1;
            token = Next();
        }
        (_p, _state, _probing) = (p, state, probing);
        return end;
    }

    // ----- grammar ------------------------------------------------------------------------------------------------------------

    private void Advance() {
        _last = _token.End;
        _token = Next();
        Join(_token.Start, _token.End);
        if (_controls && _token.Kind is not (Kind.Char or Kind.Newline or Kind.AccTitle or Kind.AccDescr or Kind.AccDescrMultiline or Kind.AccDescrUnclosed or Kind.Direction)
            && _text[_token.Start.._token.End].IndexOfAny(s_controls) is var control and >= 0) {
            // A quoted name or word is one token to Mermaid: it is reported at its quote.
            int at = _token.Kind is Kind.EntityName or Kind.Word && _text[_token.Start] == '"' ? _token.Start : _token.Start + control;
            _document.Error(Span(at, _token.Start + control + 1), DiagnosticCode.ControlCharacter);
        }
    }

    /// <summary>Moves what was cut apart in <paramref name="start"/>..<paramref name="end"/> together in the source view; before their span is taken.</summary>
    private readonly void Join(int start, int end) {
        if (_cut && end > start)
            _jison.Join(_view, start, end);
    }

    private bool Take(Kind kind) {
        if (_token.Kind != kind)
            return false;
        Advance();
        return true;
    }

    private void Run() {
        Advance();
        _diagram = Add(SyntaxKind.EntityDiagram, SourceSpan.FromBounds(Span(_token).Start, _source.Length), 0, new EntityDiagramData { Keyword = Span(_token) });
        SourceSpan glued = default;
        if (_token.Kind == Kind.Header) {
            int keyword = _token.End;
            Advance();
            if (_token.Start == keyword && _token.Kind is not (Kind.Newline or Kind.Eof))
                glued = Span(_token);
        }
        else {
            Fail(DiagnosticCode.ExpectedHeader);
            Recover();
        }
        while (_token.Kind != Kind.Eof) {
            if (_token.Kind == Kind.Newline) {
                Advance();
                continue;
            }
            _statement = _token.Start;
            Directives(Span(_token).Start);
            if (_token.Kind == Kind.End) {
                CloseSubgraph();
                Advance();
            }
            else if (!Statement()) {
                Recover();
            }
        }
        for (int i = _frames.Items.Count - 1; i >= 0; i--) {
            if (_frames.Items[i].Row is var row and >= 0)
                _document.Error(SourceSpan.FromBounds(_frames.Items[i].NameStart, _document.Row(row).Span.End), DiagnosticCode.UnclosedBlock);
        }

        if (_unfinished && !_document.HasErrors) {
            // Mermaid reports the end of the text, before the line breaks that end it.
            int end = _source.TrimEnd("\r\n").Length;
            _document.Error(new SourceSpan(end, 0), DiagnosticCode.UnexpectedToken);
        }
        // Deliberate (deliberate-differences.json, "header with a glued suffix"): Mermaid 13 reads text glued to the keyword as
        // content. Where that content is valid, the header is refused instead, at the glued text; where it is not, the
        // content's own error stands, at Mermaid's position.
        if (glued.Length > 0 && !_document.HasErrors)
            _document.Error(glued, DiagnosticCode.ExpectedHeader);
    }

    /// <summary>Reports an error at the current token, or at what the statement has when its line ends too early.</summary>
    /// <param name="code">What is wrong.</param>
    /// <param name="hint">What to write, when the code's own message does not say it.</param>
    private readonly bool Fail(DiagnosticCode code, string? hint = null) {
        // Mermaid reports a line break or the end where it stands.
        if (_token.Kind is Kind.Newline or Kind.Eof)
            return Fail(code, Span(_token.Start, Math.Min(_token.End, _token.Start + 1)), hint);
        int end = _token.End;
        if (_token.Kind == Kind.Char) {
            if (s_controls.Contains(_text[_token.Start]))
                return Fail(DiagnosticCode.ControlCharacter, Span(_token));
            // A run such as `???` is one mistake.
            while (At(end) == _text[_token.Start])
                end++;
        }
        return Fail(code, Span(Head(_token.Start), end), hint);
    }

    /// <summary>The start of the placeholder that <paramref name="at"/> is in, as an entity maps to its <c>#</c>; else itself.</summary>
    private readonly int Head(int at) {
        while (at > 0 && Span(at, at + 1) is { IsEmpty: true } here && Span(at - 1, at).End == here.Start)
            at--;
        return at;
    }

    private readonly bool Fail(DiagnosticCode code, SourceSpan span, string? hint = null) {
        if (hint is null)
            _document.Error(span, code);
        else
            _document.Report(DiagnosticSeverity.Error, span, code, hint, default);
        return false;
    }

    /// <summary>Skips to the end of the line or an <c>end</c>, or past the <c>}</c> of the attributes the error is in.</summary>
    private void Recover() {
        if (_body >= 0) {
            while (_token.Kind is not (Kind.BlockStop or Kind.Eof))
                Advance();
            CloseBody();
            Take(Kind.BlockStop);
            return;
        }
        while (_token.Kind is not (Kind.Newline or Kind.Eof or Kind.End))
            Advance();
    }

    private bool Statement() {
        Token token = _token;
        switch (token.Kind) {
            case Kind.AccTitle or Kind.AccDescr or Kind.AccDescrMultiline:
                bool multiline = token.Kind == Kind.AccDescrMultiline;
                SourceSpan value = Span(token.Value, multiline ? token.End - 1 : token.End);
                value = SourceLines.Trim(_source, value.Start, value.End);
                Preamble.AddAccessible(_document, token.Kind == Kind.AccTitle, Span(token).Start, multiline ? Span(token).End : Math.Max(Span(token.Start, token.Start + 8).End, value.End), value, multiline);
                Advance();
                return true;
            case Kind.AccDescrUnclosed:
                SourceSpan unclosed = Span(token.Start, LineEnd(token.Start));
                return Fail(DiagnosticCode.UnclosedDescription, SourceLines.Trim(_source, unclosed.Start, unclosed.End));
            case Kind.Direction:
                AddDirection(token.End, token.Value);
                Advance();
                return true;
            case Kind.Style or Kind.ClassDef:
                return StyleStatement();
            case Kind.Class:
                return ClassStatement();
            case Kind.Subgraph:
                return OpenSubgraph();
            // `direction TD`: Mermaid reads an entity `direction` and an entity `TD`.
            case Kind.Text when Literal("direction", token.Start) && token.End == token.Start + 9 && Spaces(token.End) is var down && down > token.End
                && _text[token.End..down].IndexOf('\n') < 0 && IsDown(down):
                _token = token with { End = _p = down + 2 };
                AddDirection(down + 2, down);
                Advance();
                return true;
            default:
                return IsName() ? Entity() : Fail(token.Kind switch {
                    >= Kind.ZeroOrOne and <= Kind.Identifying => DiagnosticCode.InvalidEdge,
                    Kind.BracketOpen or Kind.BracketClose => DiagnosticCode.UnbalancedBracket,
                    Kind.Header => DiagnosticCode.ReservedIdentifier,
                    Kind.StyleText or Kind.Semicolon => DiagnosticCode.InvalidStyle,
                    Kind.Char when _text[token.Start] == '}' => DiagnosticCode.UnmatchedEnd,
                    Kind.Char when _text[token.Start] == '%' => DiagnosticCode.UnexpectedToken,
                    _ => DiagnosticCode.InvalidIdentifier,
                }, token.Kind switch {
                    Kind.Identifying or Kind.NonIdentifying => LineHint,
                    >= Kind.ZeroOrOne and <= Kind.Parent => CardinalityHint,
                    Kind.StyleSeparator => ClassesHint,
                    _ => null,
                });
        }
    }

    private readonly void AddDirection(int end, int value) {
        // Nothing of a subgraph whose header failed is kept, and the scope around it has its own direction.
        if (_frames.Items.Count > 0 && _frames.Items[_frames.Items.Count - 1].Row < 0)
            return;
        SourceSpan statement = Span(_statement, end);
        Add(SyntaxKind.EntityDirection, SourceLines.Trim(_source, statement.Start, statement.End), Scope, new EntityDirectionData {
            Value = Span(value, value + 2),
            Direction = (_text[value] | 0x20) switch {
                't' => DiagramDirection.TopToBottom,
                'b' => DiagramDirection.BottomToTop,
                'r' => DiagramDirection.RightToLeft,
                _ => DiagramDirection.LeftToRight,
            },
        });
    }

    // ----- entities -----

    /// <summary>
    /// Whether the current token names an entity. Mermaid takes <c>one</c> and <c>many</c> as cardinalities only; where nothing but a
    /// name can stand they name an entity here.
    /// </summary>
    private bool IsName() {
        if (_token.Kind is Kind.OnlyOne or Kind.ZeroOrMore && _token.End - _token.Start is 3 or 4 && char.IsAsciiLetter(_text[_token.Start])) {
            _p = Run(s_notInNames, _token.Start);
            _token = new(Kind.Text, _token.Start, _p);
        }
        return _token.Kind is Kind.EntityName or Kind.Text or Kind.Number;
    }

    private bool Name(out SourceSpan name, DiagnosticCode code = DiagnosticCode.InvalidIdentifier) {
        name = default;
        if (!IsName())
            return Fail(code);
        name = Span(_token);
        Advance();
        return true;
    }

    /// <summary>An entity name with its <c>[alias]</c> and <c>:::classes</c>.</summary>
    private bool Reference(out EntityReference reference) {
        reference = default;
        if (!Name(out reference.Name))
            return false;
        if (Take(Kind.BracketOpen)) {
            if (!Name(out reference.Alias, DiagnosticCode.UnbalancedBracket))
                return false;
            if (_token.Kind != Kind.BracketClose)
                return Fail(DiagnosticCode.UnbalancedBracket);
            reference.HasAlias = true;
            Advance();
        }
        return !Take(Kind.StyleSeparator) || Names(Kind.Text, DiagnosticCode.InvalidIdentifier, out reference.Class);
    }

    /// <summary>jison's <c>idList</c>: names of one kind, split at commas.</summary>
    private bool Names(Kind kind, DiagnosticCode code, out SourceSpan names) {
        names = default;
        int start = _token.Start, end;
        do {
            if (_token.Kind != kind)
                return Fail(code);
            end = _token.End;
            Advance();
        }
        while (Take(Kind.Comma));
        Join(start, end);
        names = Span(start, end);
        return true;
    }

    private bool Entity() {
        int start = _token.Start;
        if (!Reference(out EntityReference entity))
            return false;
        // Mermaid takes no alias at a relationship's ends; here it is one, as in a declaration.
        if (_token.Kind is >= Kind.ZeroOrOne and <= Kind.Parent)
            return Relationship(start, entity);
        Mention(ref entity);
        bool body = _token.Kind == Kind.BlockStart;
        int row = Add(SyntaxKind.EntityDeclaration, Span(start, _last), Scope, new EntityDeclarationData { Entity = entity, Body = body });
        ClassRefs(entity, row);
        return !body || Attributes(row);
    }

    /// <summary>The entity or closed subgraph that <paramref name="reference"/> names, added when it is new.</summary>
    private readonly void Mention(ref EntityReference reference) {
        SourceSpan name = reference.Name;
        SourceSpan key = _source[name.Start] == '"' ? SourceSpan.FromBounds(name.Start + 1, name.End - 1) : name;
        int row = _document.FindId(key.Of(_source));
        if (row < 0) {
            row = Add(SyntaxKind.EntityNode, name, _diagram, new EntityNodeData { Name = name });
            _document.AddId(key, row);
        }
        else if (_document.Row(row).Kind == SyntaxKind.EntityNode && Node(row).Subgraph is var group and > 0) {
            row = group;
        }

        reference.Row = row;
        if (_frames.Items.Count > 0)
            _members.Items.Add(new Member { Row = row });
    }

    private readonly ref EntityNodeData Node(int row) => ref _document.Table<EntityNodeData>().Items[_document.Row(row).Payload];

    private readonly void ClassRefs(in EntityReference entity, int parent) {
        SourceSpan list = entity.Class;
        for (int at = list.Start; at < list.End;) {
            int comma = _source[at..list.End].IndexOf(',');
            int end = comma < 0 ? list.End : at + comma;
            StyleStatements.ClassRef(_document, SourceLines.Trim(_source, at, end), parent, entity.Row);
            at = end + 1;
        }
    }

    /// <summary><c>{ type name [PK, …] ["comment"] … }</c>.</summary>
    private bool Attributes(int row) {
        _body = row;
        int brace = Span(_token).Start;
        Advance();
        while (_token.Kind != Kind.BlockStop) {
            if (!Attribute(row)) {
                if (_token.Kind != Kind.Eof)
                    return Fail(DiagnosticCode.InvalidAttribute, AttributeHint);
                CloseBody();
                // Mermaid reports the body that is not closed at its `{`.
                return Fail(DiagnosticCode.UnclosedBlock, SourceSpan.FromBounds(brace, Math.Max(brace, _document.Row(row).Span.End)));
            }
        }
        CloseBody();
        Advance();
        return true;
    }

    /// <summary>Ends the body that is open at its <c>}</c>, or at the last token read.</summary>
    private void CloseBody() {
        if (_body < 0)
            return;
        ref SyntaxRow body = ref _document.Row(_body);
        body.Span = SourceSpan.FromBounds(body.Span.Start, Math.Max(body.Span.End, Span(_statement, _token.Kind == Kind.BlockStop ? _token.End : _last).End));
        _body = -1;
    }

    /// <summary>One attribute; false at the token that is none of it.</summary>
    private bool Attribute(int row) {
        int start = _token.Start - (_token.Kind == Kind.AttributeQuoted ? 1 : 0);
        var data = new EntityFieldData { Entity = _document.Table<EntityDeclarationData>().Items[_document.Row(row).Payload].Entity.Row };
        if (_token.Kind is not (Kind.AttributeWord or Kind.AttributeQuoted))
            return false;
        Token type = _token;
        int optional = -1;
        Advance();
        if (_token.Kind == Kind.Char && _text[_token.Start] == '?') {
            optional = _token.Start;
            Advance();
        }
        if (_token.Kind is not (Kind.AttributeWord or Kind.AttributeQuoted))
            return false;
        Token name = _token, comment = s_none;
        int end = _token.End + (_token.Kind == Kind.AttributeQuoted && _token.End < _n ? 1 : 0);
        Advance();
        int keys = -1, keysEnd = -1;
        while (_token.Kind == Kind.AttributeKey) {
            if (keys < 0)
                keys = _token.Start;
            data.KeyFlags |= (_text[_token.Start] | 0x20) switch {
                'p' => EntityKeys.Primary,
                'f' => EntityKeys.Foreign,
                _ => EntityKeys.Unique,
            };
            end = keysEnd = _token.End;
            Advance();
            if (_token.Kind == Kind.AttributeKey)
                return false;
            if (_token.Kind != Kind.Char || _text[_token.Start] != ',')
                break;
            Token next = Next();
            if (next.Kind != Kind.AttributeKey) {
                _token = next;
                return false;
            }
            _p = next.Start;
            Advance();
        }
        if (_token.Kind == Kind.AttributeComment) {
            comment = _token;
            end = _token.End;
            Advance();
        }
        Join(start, end);
        data.Type = Span(type);
        data.Name = Span(name);
        data.Keys = keys < 0 ? new(Span(start, end).End, 0) : Span(keys, keysEnd);
        if (comment.Kind != Kind.None)
            data.Comment = SourceSpan.FromBounds(Span(comment).Start + 1, Span(comment).End - 1);
        if (optional >= 0)
            data.Type = Optional(data.Type, Span(optional, optional + 1).Start);
        Add(SyntaxKind.EntityField, Span(start, end), row, data);
        return true;
    }

    /// <summary>
    /// The type with the <c>?</c> at <paramref name="mark"/>: <c>int ?</c> is the type <c>int?</c>, so the mark moves next to it in the
    /// source view, over the closing backtick of a quoted type.
    /// </summary>
    private SourceSpan Optional(SourceSpan type, int mark) {
        if (mark > type.End) {
            if (_view.IsEmpty)
                _view = _document.OwnView();
            _view[mark] = ' ';
            _view[type.End] = '?';
        }
        return SourceSpan.FromBounds(type.Start, type.End + 1);
    }

    // ----- relationships -----

    /// <summary><c>A card line card B : label</c>, from the first cardinality on.</summary>
    private bool Relationship(int start, EntityReference from) {
        var data = new EntityRelationshipData { FromCardinality = Cardinality(_token.Kind) };
        int operation = _token.Start;
        Advance();
        if (_token.Kind is not (Kind.Identifying or Kind.NonIdentifying))
            return Fail(DiagnosticCode.InvalidEdge, RelationshipHint);
        data.Identifying = _token.Kind == Kind.Identifying;
        Advance();
        if (_token.Kind is not (>= Kind.ZeroOrOne and <= Kind.Parent))
            return Fail(DiagnosticCode.InvalidEdge, RelationshipHint);
        data.ToCardinality = Cardinality(_token.Kind);
        Join(operation, _token.End);
        data.Operator = Span(operation, _token.End);
        Advance();
        if (!Reference(out EntityReference to))
            return false;
        if (!Take(Kind.Colon))
            return Fail(DiagnosticCode.InvalidEdgeLabel, RelationshipHint);
        if (_token.Kind is not (Kind.EntityName or Kind.Word or Kind.Text))
            return Fail(DiagnosticCode.InvalidEdgeLabel, LabelHint);
        // Before the label: it ends where a statement names one of them.
        Mention(ref from);
        Mention(ref to);
        bool words = _token.Kind == Kind.Text, firstWord = false;
        if (words && LabelEnd(_token.End) is var end) {
            if (end >= 0) {
                _token = _token with { End = _p = end };
                Join(_token.Start, end);
            }
            firstWord = end < 0;
        }
        data.Label = Span(_token);
        Advance();
        if (words)
            WarnLabelEnd(firstWord);
        (data.From, data.To) = (from, to);
        int row = Add(SyntaxKind.EntityRelationship, Span(start, _last), Scope, data);
        ClassRefs(from, row);
        ClassRefs(to, row);
        return true;
    }

    /// <summary>
    /// Reports the statement at the current token, right behind an unquoted label: its words may have been meant as the label's.
    /// After a label cut to its <paramref name="firstWord"/>, words that are not the start of the statement holding the next mark
    /// (<c>: x y class Q c C ||--|| D</c>: the entity <c>y</c> and a <c>class</c> for nothing yet) are such a statement too.
    /// </summary>
    private readonly void WarnLabelEnd(bool firstWord) {
        if (_token.Kind is not (Kind.Class or Kind.Style or Kind.ClassDef or Kind.Direction or Kind.Subgraph or Kind.AccTitle or Kind.AccDescr or Kind.AccDescrMultiline)
            && !(_token.Kind == Kind.End && _frames.Items.Count > 0)
            && !(_token.Kind == Kind.Text && _token.End == _token.Start + 9 && IsDirection(_token.Start))
            && !(firstWord && WordsBeforeMark(_token.Start) > 1)) {
            return;
        }

        int start = Blanks(_token.Start), end = start; // a direction starts with the blanks before it
        while (end < _token.End && !JavaScriptWhitespace.IsSpace(_text[end]) && _text[end] is not (':' or '{'))
            end++;
        _document.Report(DiagnosticSeverity.Warning, Span(start, end), DiagnosticCode.StatementsOnOneLine, LabelEndHint, default);
    }

    private static EntityCardinality Cardinality(Kind kind) => kind switch {
        Kind.ZeroOrOne => EntityCardinality.ZeroOrOne,
        Kind.ZeroOrMore => EntityCardinality.ZeroOrMore,
        Kind.OneOrMore => EntityCardinality.OneOrMore,
        Kind.Parent => EntityCardinality.Parent,
        _ => EntityCardinality.ExactlyOne,
    };

    // ----- styles -----

    /// <summary>Goes on behind a line break in a style statement that is not complete, where a blank stands before the break (Mermaid's <c>\s+</c>).</summary>
    private void Continue() {
        if (_token.Kind == Kind.Newline && JavaScriptWhitespace.IsSpace(_text[_token.Start - 1]) && _text[_token.Start - 1] != '\n') {
            _state = State.Style;
            int last = _last;
            Advance();
            _last = last;
        }
    }

    /// <summary><c>style names styles</c> and <c>classDef names styles</c>.</summary>
    private bool StyleStatement() {
        SyntaxKind kind = _token.Kind == Kind.Style ? SyntaxKind.StyleStatement : SyntaxKind.StyleClassDefinition;
        Advance();
        Continue();
        if (!Names(Kind.StyleText, DiagnosticCode.InvalidStyle, out SourceSpan names))
            return false;
        Continue();
        int start = _token.Start;
        do {
            Continue();
            if (_token.Kind is not (Kind.StyleText or Kind.Colon or Kind.Hash))
                return Fail(DiagnosticCode.InvalidStyle, _token.Start > start ? CommaHint : null);
            while (_token.Kind is Kind.StyleText or Kind.Colon or Kind.Hash)
                Advance();
        }
        while (Take(Kind.Comma));
        if (_token.Kind is not (Kind.Semicolon or Kind.Newline or Kind.Eof))
            return Fail(DiagnosticCode.InvalidStyle);
        Join(start, _last);
        StyleStatements.Statement(_document, kind, Read.Start, Read.End, names, Span(start, _last), _diagram);
        Take(Kind.Semicolon);
        return true;
    }

    /// <summary><c>class names classes</c>.</summary>
    private bool ClassStatement() {
        Advance();
        if (!Names(Kind.Text, DiagnosticCode.InvalidStyle, out SourceSpan names) || !Names(Kind.Text, DiagnosticCode.InvalidStyle, out SourceSpan classes))
            return false;
        StyleStatements.Statement(_document, SyntaxKind.StyleClassAssignment, Read.Start, Read.End, names, classes, _diagram);
        return true;
    }

    // ----- subgraphs -----

    private readonly int Scope => _frames.Items.Count > 0 ? _frames.Items[_frames.Items.Count - 1].Scope : _diagram;

    /// <summary><c>subgraph name [title]</c>.</summary>
    private bool OpenSubgraph() {
        int scope = Scope;
        int frame = _frames.Items.Add(new Frame { Row = -1, Scope = scope, Members = _members.Items.Count });
        if (frame >= MaxDepth)
            _document.Error(Span(_token), DiagnosticCode.NestingTooDeep, Cap.Depth(MaxDepth, "Subgraphs", host: false));
        Advance();
        if (!Name(out SourceSpan name))
            return false;
        _frames.Items[frame].NameStart = name.Start;
        var data = new EntitySubgraphData { Name = TextForms.Inner(_document, name, TextForm.Quoted) };
        if (SourceLines.Trim(_source, data.Name.Start, data.Name.End) is { IsEmpty: false } trimmed)
            data.Name = trimmed;
        data.Title = data.Name;
        if (Take(Kind.BracketOpen)) {
            int start = _token.Start;
            do {
                if (!Name(out _, DiagnosticCode.UnbalancedBracket))
                    return false;
                data.TitleNames++;
            }
            while (_token.Kind != Kind.BracketClose);
            Join(start, _last);
            data.Title = Span(start, _last);
            Advance();
        }
        if (_token.Kind is not (Kind.Newline or Kind.Eof))
            return Fail(DiagnosticCode.InvalidSubgraph);
        ref Frame open = ref _frames.Items[frame];
        open.Row = open.Scope = Add(SyntaxKind.EntitySubgraph, Read, scope, data);
        return true;
    }

    /// <summary><c>end</c>: the subgraph takes what it mentions and no other subgraph has.</summary>
    private readonly void CloseSubgraph() {
        ref PooledBuffer<Frame> frames = ref _frames.Items;
        if (frames.Count == 0) {
            _document.Error(Span(_token), DiagnosticCode.UnmatchedEnd);
            return;
        }
        Frame frame = frames[frames.Count - 1];
        frames.RemoveLast();
        ref PooledBuffer<Member> members = ref _members.Items;
        if (frame.Row >= 0) {
            ref SyntaxRow row = ref _document.Row(frame.Row);
            row.Span = SourceSpan.FromBounds(row.Span.Start, Span(_token).End);
            for (int i = frame.Members; i < members.Count; i++) {
                if (_document.Row(members[i].Row).Parent == _diagram)
                    _document.Reparent(members[i].Row, frame.Row);
            }
            // From here on the name is the subgraph, also where an entity had it.
            SourceSpan name = _document.Table<EntitySubgraphData>().Items[row.Payload].Name;
            if (_document.FindId(name.Of(_source)) is var named and >= 0 && _document.Row(named).Kind == SyntaxKind.EntityNode)
                Node(named).Subgraph = frame.Row;
            else
                _document.AddOrUpdateId(name, frame.Row);
        }
        while (members.Count > frame.Members)
            members.RemoveLast();
    }
}
