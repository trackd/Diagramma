using Diagramma.Text;

namespace Diagramma.Mermaid.Parsing.Tokens;

/// <summary>
/// The tokens of the indentation-tree lexer, in the order of Mermaid 13's <c>TREE_BASE_KINDS</c>; the kinds jison
/// matched without returning a token (<c>:::</c>, <c>::icon(</c>, the quotes of a string, the <c>}</c> closing shape data)
/// are kinds of their own, which a parser skips.
/// </summary>
internal enum TreeKind : byte {
    /// <summary>The diagram's keyword (case-insensitive, word-bounded).</summary>
    Keyword,
    /// <summary><c>\s*%%.*</c>, or <c>[\s]+[\n]</c>: blanks up to the last line break of their run.</summary>
    SpaceLine,
    /// <summary><c>[\s]+</c> holding no line break: the indent before an item.</summary>
    SpaceList,
    /// <summary><c>[^\(\[\n\)\{\}]+</c> (with shape data, <c>@</c> stops it too).</summary>
    NodeId,
    /// <summary><c>-)</c>, <c>(-</c>, <c>))</c>, <c>)</c>, <c>((</c>, <c>{{</c>, <c>(</c> or <c>[</c>.</summary>
    NodeDStart,
    /// <summary>A shape's text, line breaks included, or the inside of a string.</summary>
    NodeDescr,
    /// <summary><c>))</c>, <c>)</c>, <c>]</c>, <c>}}</c>, <c>(-</c>, <c>-)</c>, <c>((</c> or <c>(</c>.</summary>
    NodeDEnd,
    IconStart,
    /// <summary><c>[^\)]+</c> after <c>::icon(</c>, line breaks included.</summary>
    Icon,
    IconEnd,
    ClassStart,
    /// <summary><c>.+</c> after <c>:::</c>.</summary>
    Class,
    /// <summary>The line break right after a bare <c>:::</c>.</summary>
    ClassEnd,
    StringStart,
    StringEnd,
    MdStringStart,
    MdStringEnd,
    /// <summary><c>@{</c>.</summary>
    ShapeDataStart,
    /// <summary><c>[^}^"]+</c> in shape data.</summary>
    ShapeData,
    /// <summary>A <c>"</c> in shape data.</summary>
    ShapeDataQuote,
    /// <summary><c>[^"]+</c> inside a quoted run of shape data.</summary>
    ShapeDataStr,
    ShapeDataEnd,
    /// <summary>jison's <c>&lt;&lt;EOF&gt;&gt;</c>: the text ended in INITIAL.</summary>
    Eof,
    /// <summary><c>accTitle: …</c> to the line end.</summary>
    AccTitle,
    /// <summary><c>accDescr: …</c> to the line end, or <c>accDescr { … }</c>.</summary>
    AccDescr,
    /// <summary><c>[\n]+</c>.</summary>
    Newline,
    /// <summary>No rule matches: one character.</summary>
    Error,
    /// <summary>jison's <c>$end</c>.</summary>
    EndOfInput,
}

/// <summary>One token: its kind and its range in the lexed text.</summary>
internal readonly record struct TreeToken(TreeKind Kind, int Start, int End);

/// <summary>
/// The indentation-tree lexer of Mermaid 13 (<c>shared/parser/tree-lexer.ts</c>): the start conditions and rule order of v12's
/// <c>mindmap.jison</c> and of its kanban fork, which adds <c>@{ … }</c> shape data. The first rule in order wins, letters
/// match without regard to case, a regex <c>.</c> stops at LF, U+2028 and U+2029, and a shape's text and an icon span line
/// breaks. Runs over a <see cref="JisonText"/>; offsets are into it.
/// </summary>
internal ref struct TreeLexer {
    private enum State : byte { Initial, Node, String, MdString, Icon, Class, ShapeData, ShapeDataString }

    private readonly ReadOnlySpan<char> _text;
    private readonly int _n;
    private readonly string _keyword;
    private readonly bool _data;
    private readonly bool _accessibility;
    private int _p;
    private State _state;
    private ulong _stack;
    private bool _ended;

    /// <param name="text">The lexed text, ending in the line break v12 appended.</param>
    /// <param name="keyword">The diagram's keyword, lower case.</param>
    /// <param name="shapeData">Whether <c>@{ … }</c> opens shape data.</param>
    /// <param name="accessibility">Whether <c>accTitle</c> and <c>accDescr</c> at a line start are statements.</param>
    internal TreeLexer(ReadOnlySpan<char> text, string keyword, bool shapeData, bool accessibility) {
        _text = text;
        _n = text.Length;
        _keyword = keyword;
        _data = shapeData;
        _accessibility = accessibility;
        while (_p < _n && JavaScriptWhitespace.IsSpace(_text[_p]))
            _p++;
    }

    /// <summary>Whether the lexer is in INITIAL, outside every shape, string, icon and shape data.</summary>
    internal readonly bool InInitial => _state == State.Initial;

    /// <summary>The next token; <see cref="TreeKind.EndOfInput"/> once the text is done.</summary>
    internal TreeToken Next() {
        if (_p >= _n) {
            if (_ended || _state != State.Initial)
                return new(TreeKind.EndOfInput, _n, _n);
            _ended = true;
            return new(TreeKind.Eof, _n - 1, _n - 1);
        }
        char c = _text[_p];
        return _state switch {
            State.Initial => Initial(c),
            State.Node => Node(c),
            State.String => c == '"' ? Pop(TreeKind.StringEnd, _p + 1) : Emit(TreeKind.NodeDescr, Until('"', _p)),
            State.MdString => MdString(c),
            State.Icon => c == ')' ? Pop(TreeKind.IconEnd, _p + 1) : Emit(TreeKind.Icon, Until(')', _p)),
            State.Class => Class(c),
            State.ShapeData => ShapeData(c),
            _ => c == '"' ? Pop(TreeKind.ShapeDataQuote, _p + 1) : Emit(TreeKind.ShapeDataStr, Until('"', _p)),
        };
    }

    // ----- scans -----------------------------------------------------------------------------------------------------------

    private readonly char At(int i) => i < _n ? _text[i] : '\0';

    private readonly int Until(char c, int i) => _text[i..].IndexOf(c) is var at and >= 0 ? i + at : _n;

    /// <summary>The end of <c>.*</c> from <paramref name="i"/>.</summary>
    private readonly int DotEnd(int i) => _text[i..].IndexOfAny('\n', '\u2028', '\u2029') is var at and >= 0 ? i + at : _n;

    private readonly int Spaces(int i) {
        while (i < _n && JavaScriptWhitespace.IsSpace(_text[i]))
            i++;
        return i;
    }

    private readonly int Blanks(int i) {
        while (i < _n && _text[i] is ' ' or '\t')
            i++;
        return i;
    }

    private static bool IsWord(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';

    /// <summary>Whether the lower-case <paramref name="word"/> is at <paramref name="i"/>, without regard to ASCII case.</summary>
    private readonly bool Literal(string word, int i) =>
        i + word.Length <= _n && _text.Slice(i, word.Length).Equals(word, StringComparison.OrdinalIgnoreCase);

    private TreeToken Emit(TreeKind kind, int end) {
        var token = new TreeToken(kind, _p, end);
        _p = end;
        return token;
    }

    private TreeToken Begin(TreeKind kind, int end, State state) {
        _stack = (_stack << 4) | (byte)_state;
        _state = state;
        return Emit(kind, end);
    }

    private TreeToken Pop(TreeKind kind, int end) {
        _state = (State)(_stack & 0xF);
        _stack >>= 4;
        return Emit(kind, end);
    }

    // ----- states ----------------------------------------------------------------------------------------------------------

    private TreeToken Initial(char c) {
        if (_data && c == '@' && At(_p + 1) == '{')
            return Begin(TreeKind.ShapeDataStart, _p + 2, State.ShapeData);
        int blanks = JavaScriptWhitespace.IsSpace(c) ? Spaces(_p) : _p;
        if (At(blanks) == '%' && At(blanks + 1) == '%')
            return Emit(TreeKind.SpaceLine, DotEnd(blanks + 2));
        if ((c | 0x20) == _keyword[0] && Literal(_keyword, _p) && !IsWord(At(_p + _keyword.Length)))
            return Emit(TreeKind.Keyword, _p + _keyword.Length);
        if (c == ':') {
            if (At(_p + 1) == ':' && At(_p + 2) == ':')
                return Begin(TreeKind.ClassStart, _p + 3, State.Class);
            if (Literal("::icon(", _p))
                return Begin(TreeKind.IconStart, _p + 7, State.Icon);
        }
        if (JavaScriptWhitespace.IsSpace(c))
            return BlankRun(c, blanks);
        if (Opener(c, At(_p + 1)) is var open and > 0)
            return Begin(TreeKind.NodeDStart, _p + open, State.Node);
        if (_accessibility && (c | 0x20) == 'a' && Accessibility() is { Kind: not TreeKind.Error } statement)
            return statement;
        int end = _p;
        while (end < _n && !IsIdStop(_text[end]))
            end++;
        // A `{` that starts no `{{`, a `}`, or (with shape data) an `@` that starts no `@{`: no rule matches.
        return Emit(end > _p ? TreeKind.NodeId : TreeKind.Error, end > _p ? end : _p + 1);
    }

    private readonly bool IsIdStop(char c) => c is '(' or '[' or '\n' or ')' or '{' or '}' || (_data && c == '@');

    /// <summary>The blank run from the cursor to <paramref name="blanks"/>, which no comment follows.</summary>
    private TreeToken BlankRun(char c, int blanks) {
        // `[\s]+[\n]`: back from the end of the run to its last line break.
        int last = blanks - 1;
        while (last > _p && _text[last] != '\n')
            last--;
        if (last > _p)
            return Emit(TreeKind.SpaceLine, last + 1);
        if (c == '\n') {
            int end = _p + 1;
            while (end < _n && _text[end] == '\n')
                end++;
            return Emit(TreeKind.Newline, end);
        }
        return Emit(TreeKind.SpaceList, blanks);
    }

    /// <summary><c>accTitle: …</c>, <c>accDescr: …</c> or <c>accDescr { … }</c> at a line start; <see cref="TreeKind.Error"/> when none.</summary>
    private TreeToken Accessibility() {
        bool title = Literal("acctitle", _p);
        if (!title && !Literal("accdescr", _p))
            return default(TreeToken) with { Kind = TreeKind.Error };
        int start = _p;
        while (start > 0 && _text[start - 1] is ' ' or '\t')
            start--;
        if (start > 0 && _text[start - 1] != '\n')
            return default(TreeToken) with { Kind = TreeKind.Error };
        int after = Blanks(_p + 8);
        if (At(after) == ':')
            return Emit(title ? TreeKind.AccTitle : TreeKind.AccDescr, DotEnd(after + 1));
        if (!title && At(after) == '{')
            return Emit(TreeKind.AccDescr, Until('}', after + 1) is var close && close < _n ? close + 1 : _n);
        return default(TreeToken) with { Kind = TreeKind.Error };
    }

    private TreeToken Node(char c) {
        if (c == '"')
            return At(_p + 1) == '`' ? Begin(TreeKind.MdStringStart, _p + 2, State.MdString) : Begin(TreeKind.StringStart, _p + 1, State.String);
        if (Closer(c, At(_p + 1)) is var close and > 0)
            return Pop(TreeKind.NodeDEnd, _p + close);
        if (c != '}') {
            int end = _text[(_p + 1).._n].IndexOfAny(")](}") is var at and >= 0 ? _p + 1 + at : _n;
            return Emit(TreeKind.NodeDescr, end);
        }
        // `.+(?!\(\()` at a lone `}`: the rest of the line.
        return Emit(TreeKind.NodeDescr, DotEnd(_p));
    }

    private TreeToken MdString(char c) {
        if (c is not ('`' or '"')) {
            int end = _text[(_p + 1).._n].IndexOfAny('`', '"') is var at and >= 0 ? _p + 1 + at : _n;
            return Emit(TreeKind.NodeDescr, end);
        }
        return c == '`' && At(_p + 1) == '"' ? Pop(TreeKind.MdStringEnd, _p + 2) : Emit(TreeKind.Error, _p + 1);
    }

    private TreeToken Class(char c) {
        if (c is not ('\n' or '\r' or '\u2028' or '\u2029'))
            return Pop(TreeKind.Class, DotEnd(_p));
        // U+2028 and U+2029: neither `.` nor `\n` matches them.
        return c == '\n' ? Pop(TreeKind.ClassEnd, _p + 1) : Emit(TreeKind.Error, _p + 1);
    }

    private TreeToken ShapeData(char c) {
        switch (c) {
            case '"':
                return Begin(TreeKind.ShapeDataQuote, _p + 1, State.ShapeDataString);
            case '}':
                return Pop(TreeKind.ShapeDataEnd, _p + 1);
            case '^':
                return Emit(TreeKind.Error, _p + 1);
            default: {
                int end = _text[(_p + 1).._n].IndexOfAny("}^\"") is var at and >= 0 ? _p + 1 + at : _n;
                return Emit(TreeKind.ShapeData, end);
            }
        }
    }

    /// <summary>The length of the shape opener at <paramref name="c"/> <paramref name="d"/>, or 0.</summary>
    private static int Opener(char c, char d) => c switch {
        '-' => d == ')' ? 2 : 0,
        '(' => d is '-' or '(' ? 2 : 1,
        ')' => d == ')' ? 2 : 1,
        '{' => d == '{' ? 2 : 0,
        '[' => 1,
        _ => 0,
    };

    /// <summary>The length of the shape closer at <paramref name="c"/> <paramref name="d"/>, or 0.</summary>
    private static int Closer(char c, char d) => c switch {
        ')' => d == ')' ? 2 : 1,
        ']' => 1,
        '}' => d == '}' ? 2 : 0,
        '(' => d is '-' or '(' ? 2 : 1,
        '-' => d == ')' ? 2 : 0,
        _ => 0,
    };
}
