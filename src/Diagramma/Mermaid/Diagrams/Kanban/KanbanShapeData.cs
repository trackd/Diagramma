namespace Diagramma.Mermaid.Diagrams.Kanban;

/// <summary>One top-level pair of shape data: offsets into the data text; the value without the blanks around it, quotes kept.</summary>
internal readonly record struct ShapeDataPair(int KeyStart, int KeyEnd, int ValueStart, int ValueEnd);

/// <summary>How v12's <c>addNode</c> took an item's <c>@{ … }</c> data.</summary>
internal enum ShapeDataResult : byte {
    /// <summary>A mapping: its pairs were read.</summary>
    Map,
    /// <summary>A scalar or a list, which v12 ignored.</summary>
    Ignored,
    /// <summary>Empty or <c>null</c>: v12 threw.</summary>
    Empty,
    /// <summary>Not YAML.</summary>
    Invalid,
    /// <summary>Collections nested past <see cref="KanbanShapeData.MaxDepth"/>, or past what the thread's stack holds.</summary>
    TooDeep,
    /// <summary>A key given twice.</summary>
    DuplicateKey,
    /// <summary>A <c>shape</c> that is not a lower-case string without <c>_</c>.</summary>
    BadShape,
}

/// <summary>
/// The YAML read of kanban shape data, as v12 did it: data holding a line break as a block document, other data as the flow
/// mapping <c>{ … }</c>. Covers what that data holds (mappings, lists, scalars, quotes, comments) and refuses what YAML refuses
/// there: tabs as indentation, a mapping inside a plain scalar, an unclosed quote or collection, a duplicate key, an alias.
/// </summary>
internal ref struct KanbanShapeData {
    /// <summary>The deepest collections may nest, as in a json diagram. js-yaml has no limit but its stack.</summary>
    internal const int MaxDepth = Json.JsonSyntaxParser.MaxDepth;
    private static readonly System.Buffers.SearchValues<char> s_hex = System.Buffers.SearchValues.Create("0123456789abcdefABCDEF");
    /// <summary>Octal digits, as <see cref="System.Buffers.SearchValues{T}"/>: a char range search allocates before tier-up on Windows.</summary>
    private static readonly System.Buffers.SearchValues<char> s_octal = System.Buffers.SearchValues.Create("01234567");

    private readonly ReadOnlySpan<char> _d;
    private readonly ref PooledBuffer<ShapeDataPair> _pairs;
    private int _i;
    private int _errorAt;
    private int _depth;
    private bool _tooDeep;

    private KanbanShapeData(ReadOnlySpan<char> data, ref PooledBuffer<ShapeDataPair> pairs) {
        _d = data;
        _pairs = ref pairs;
    }

    /// <summary>
    /// Reads <paramref name="data"/>; a mapping's top-level pairs go to <paramref name="pairs"/>. <paramref name="errorAt"/> is where
    /// YAML puts an <see cref="ShapeDataResult.Invalid"/> it can place (where a flow mapping stops reading, a line indented with
    /// a tab) or a <see cref="ShapeDataResult.DuplicateKey"/> (the second key), else -1; it may be the data's length.
    /// </summary>
    internal static ShapeDataResult Read(ReadOnlySpan<char> data, bool block, ref PooledBuffer<ShapeDataPair> pairs, out int errorAt) {
        pairs.Clear();
        var reader = new KanbanShapeData(data, ref pairs) { _errorAt = -1 };
        ShapeDataResult result = block ? reader.Block() : reader.FlowMap(top: true, record: true) ? ShapeDataResult.Map : ShapeDataResult.Invalid;
        // A flow mapping fails where its reader stopped, as YAML's does.
        errorAt = result != ShapeDataResult.Invalid ? -1 : block ? reader._errorAt : reader._i;
        if (reader._tooDeep) {
            errorAt = reader._i;
            return ShapeDataResult.TooDeep;
        }
        if (result != ShapeDataResult.Map)
            return result;
        ReadOnlySpan<ShapeDataPair> read = pairs.Span;
        for (int k = 0; k < read.Length; k++) {
            ReadOnlySpan<char> key = Unquoted(data[read[k].KeyStart..read[k].KeyEnd]);
            for (int j = 0; j < k; j++) {
                if (key.SequenceEqual(Unquoted(data[read[j].KeyStart..read[j].KeyEnd]))) {
                    errorAt = read[k].KeyStart; // YAML names the second key
                    return ShapeDataResult.DuplicateKey;
                }
            }
            if (key is "shape" && !ShapeOk(data[read[k].ValueStart..read[k].ValueEnd]))
                return ShapeDataResult.BadShape;
        }
        return result;
    }

    private static ReadOnlySpan<char> Unquoted(ReadOnlySpan<char> text) =>
        text.Length >= 2 && text[0] is '"' or '\'' && text[^1] == text[0] ? text[1..^1] : text;

    /// <summary>v12's shape check: a truthy <c>shape</c> must be a lower-case string with no <c>_</c>.</summary>
    private static bool ShapeOk(ReadOnlySpan<char> value) {
        if (value.IsEmpty)
            return true;
        bool quoted = value[0] is '"' or '\'';
        if (!quoted && (value[0] is '[' or '{' || (value[0] == '-' && value.Length > 1 && value[1] is ' ' or '\t') || value.Contains(": ", StringComparison.Ordinal)))
            return false; // a collection: truthy, not a string
        ReadOnlySpan<char> text = Unquoted(value);
        if (!quoted) {
            switch (text) {
                case "~" or "null" or "Null" or "NULL" or "false" or "False" or "FALSE" or ".nan" or ".NaN" or ".NAN":
                    return true;
                case "true" or "True" or "TRUE":
                    return false;
            }
            if (IsNumber(text))
                return IsZero(text);
        }
        if (text.IsEmpty)
            return true;
        foreach (char c in text) {
            if (c == '_' || char.ToLowerInvariant(c) != c)
                return false;
        }
        return true;
    }

    /// <summary>A YAML 1.2 core-schema number: an integer, a float, an octal or hex integer, or an infinity.</summary>
    private static bool IsNumber(ReadOnlySpan<char> text) {
        if (text is ".inf" or ".Inf" or ".INF" or "+.inf" or "+.Inf" or "+.INF" or "-.inf" or "-.Inf" or "-.INF")
            return true;
        if (text.Length > 2 && text[0] == '0' && text[1] is 'x' or 'o')
            return text[1] == 'x' ? !text[2..].ContainsAnyExcept(s_hex) : !text[2..].ContainsAnyExcept(s_octal);
        int i = text.Length > 0 && text[0] is '+' or '-' ? 1 : 0;
        int digits = 0, dots = 0;
        for (; i < text.Length && (char.IsAsciiDigit(text[i]) || text[i] == '.'); i++) {
            if (text[i] == '.')
                dots++;
            else
                digits++;
        }
        if (digits == 0 || dots > 1)
            return false;
        if (i == text.Length)
            return true;
        if (text[i] is not ('e' or 'E'))
            return false;
        ReadOnlySpan<char> exponent = text[(i + 1)..];
        if (!exponent.IsEmpty && exponent[0] is '+' or '-')
            exponent = exponent[1..];
        return !exponent.IsEmpty && !exponent.ContainsAnyExcept(MermaidText.Digits);
    }

    private static bool IsZero(ReadOnlySpan<char> text) {
        if (text[0] is '+' or '-')
            text = text[1..];
        if (text.Length > 2 && text[0] == '0' && text[1] is 'x' or 'o')
            return !text[2..].ContainsAnyExcept('0');
        int exponent = text.IndexOfAny('e', 'E');
        return !(exponent < 0 ? text : text[..exponent]).ContainsAnyExcept("0.");
    }

    // ----- flow -------------------------------------------------------------------------------------------------------------

    private readonly char Peek => _i < _d.Length ? _d[_i] : '\0';

    private static bool IsBlank(char c) => c is ' ' or '\t' or '\n' or '\r';

    private static bool IsFlowIndicator(char c) => c is ',' or '[' or ']' or '{' or '}';

    /// <summary>Blanks, line breaks and <c>#</c> comments.</summary>
    private void FlowSpace() {
        while (_i < _d.Length) {
            char c = _d[_i];
            if (IsBlank(c))
                _i++;
            else if (c == '#' && (_i == 0 || IsBlank(_d[_i - 1])))
                _i = _d[_i..].IndexOf('\n') is var at and >= 0 ? _i + at : _d.Length;
            else
                return;
        }
    }

    /// <summary>
    /// A flow mapping's entries up to its <c>}</c> (the cursor is past the <c>{</c>), or with <paramref name="top"/> to the end
    /// of the data, which v12 wrapped in braces. With <paramref name="record"/> its pairs are kept.
    /// </summary>
    private bool FlowMap(bool top, bool record) {
        while (true) {
            FlowSpace();
            if (_i >= _d.Length)
                return top;
            if (!top && Peek == '}') {
                _i++;
                return true;
            }
            if (Peek == ',' || (top && Peek == '}'))
                return false;
            if (!FlowNode(out int keyStart, out int keyEnd))
                return false;
            FlowSpace();
            int valueStart = keyEnd, valueEnd = keyEnd;
            if (Peek == ':') {
                _i++;
                FlowSpace();
                valueStart = valueEnd = _i;
                if (_i < _d.Length && Peek is not (',' or '}') && !FlowNode(out valueStart, out valueEnd))
                    return false;
                FlowSpace();
            }
            if (record)
                _pairs.Add(new ShapeDataPair(keyStart, keyEnd, valueStart, valueEnd));
            if (Peek == ',')
                _i++;
            else if (_i < _d.Length && Peek != '}')
                return false;
        }
    }

    /// <summary>A flow node at the cursor: a quoted or plain scalar, or a flow collection; its range.</summary>
    private bool FlowNode(out int start, out int end) {
        if (_depth > MaxDepth || !System.Runtime.CompilerServices.RuntimeHelpers.TryEnsureSufficientExecutionStack()) {
            _tooDeep = true;
            start = end = _i;
            return false;
        }
        _depth++;
        bool read = ReadFlowNode(out start, out end);
        _depth--;
        return read;
    }

    private bool ReadFlowNode(out int start, out int end) {
        start = end = _i;
        if (_i >= _d.Length)
            return false;
        char c = _d[_i];
        switch (c) {
            case '"' or '\'':
                if (!Quoted(c))
                    return false;
                break;
            case '[':
                _i++;
                while (true) {
                    FlowSpace();
                    if (Peek == ']') {
                        _i++;
                        break;
                    }
                    if (_i >= _d.Length || Peek == ',' || !FlowNode(out _, out _))
                        return false;
                    FlowSpace();
                    if (Peek == ':') {
                        _i++;
                        FlowSpace();
                        if (Peek is not (',' or ']') && !FlowNode(out _, out _))
                            return false;
                        FlowSpace();
                    }
                    if (Peek == ',')
                        _i++;
                    else if (Peek != ']')
                        return false;
                }
                break;
            case '{':
                _i++;
                if (!FlowMap(top: false, record: false))
                    return false;
                break;
            case '*' or '@' or '`' or '|' or '>' or '%':
                return false; // an alias (never anchored here) or a reserved indicator
            case '&' or '!':
                // An anchor or a tag, then the node it names. An anchor needs a name (js-yaml: "name of an anchor node must
                // contain at least one character"); a bare `!` is the non-specific tag.
                int name = ++_i;
                while (_i < _d.Length && !IsBlank(_d[_i]) && !IsFlowIndicator(_d[_i]))
                    _i++;
                if (c == '&' && _i == name) {
                    _i = name - 1; // js-yaml places the error at the `&`
                    return false;
                }
                FlowSpace();
                start = _i;
                if (_i < _d.Length && !IsFlowIndicator(Peek) && Peek != ':')
                    return FlowNode(out start, out end);
                end = _i;
                return true;
            default:
                if (c is '-' or ':' or '?' && (_i + 1 >= _d.Length || IsBlank(_d[_i + 1]) || IsFlowIndicator(_d[_i + 1])))
                    return false;
                if (IsFlowIndicator(c) || c == '#')
                    return false;
                int last = _i;
                while (_i < _d.Length) {
                    char p = _d[_i];
                    if (IsFlowIndicator(p) || (p == ':' && (_i + 1 >= _d.Length || IsBlank(_d[_i + 1]) || IsFlowIndicator(_d[_i + 1])))
                        || (p == '#' && IsBlank(_d[_i - 1])))
                        break;
                    _i++;
                    if (!IsBlank(p))
                        last = _i;
                }
                end = last;
                _i = last;
                return true;
        }
        end = _i;
        return true;
    }

    /// <summary>A quoted scalar opening at the cursor with <paramref name="quote"/>: past its closing quote, or false.</summary>
    private bool Quoted(char quote) {
        for (int i = _i + 1; i < _d.Length; i++) {
            char c = _d[i];
            if (quote == '"' && c == '\\') {
                // An escape YAML does not know refuses the data, at the value (core/src/preprocess/yaml-scalar.ts unescapeDouble).
                int length = i + 1 < _d.Length ? EscapeLength(_d[(i + 1)..]) : 1;
                if (length == 0) {
                    _errorAt = _i;
                    return false;
                }
                i += length;
            }
            else if (c == quote) {
                if (quote == '\'' && i + 1 < _d.Length && _d[i + 1] == '\'') {
                    i++;
                    continue;
                }
                _i = i + 1;
                return true;
            }
        }
        return false;
    }

    /// <summary>The length of the escape after a backslash in a double-quoted scalar, or 0 when YAML has no such escape.</summary>
    private static int EscapeLength(ReadOnlySpan<char> text) {
        int digits = text[0] switch {
            'x' => 2,
            'u' => 4,
            'U' => 8,
            '0' or 'a' or 'b' or 't' or '\t' or 'n' or 'v' or 'f' or 'r' or 'e' or ' ' or '"' or '/' or '\\' or 'N' or '_' or 'L' or 'P' or '\n' or '\r' => 0,
            _ => -1,
        };
        if (digits <= 0)
            return digits + 1;
        return text.Length > digits && !text.Slice(1, digits).ContainsAnyExcept(HexDigits)
            && uint.Parse(text.Slice(1, digits), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture) <= 0x10ffff ? digits + 1 : 0;
    }

    private static readonly SearchValues<char> HexDigits = SearchValues.Create("0123456789abcdefABCDEF");

    // ----- block ------------------------------------------------------------------------------------------------------------

    /// <summary>One line: where it starts, its content without the comment and trailing blanks, and the next line.</summary>
    private readonly record struct Line(int Start, int Content, int End, int Next) {
        public int Indent => Content - Start;
        public bool IsEmpty => Content == End;
    }

    private readonly Line LineAt(int start) {
        int next = _d[start..].IndexOf('\n') is var at and >= 0 ? start + at + 1 : _d.Length;
        int lineEnd = next > start && next <= _d.Length && next - 1 < _d.Length && _d[next - 1] == '\n' ? next - 1 : next;
        int content = start;
        while (content < lineEnd && _d[content] is ' ' or '\t')
            content++;
        int end = content;
        char quote = '\0';
        for (int i = content; i < lineEnd; i++) {
            char c = _d[i];
            if (quote != '\0') {
                if (c == quote)
                    quote = '\0';
            }
            else if (c is '"' or '\'' && (i == content || _d[i - 1] is ' ' or '\t' or ':' or '[' or '{' or ','))
                quote = c;
            else if (c == '#' && (i == content || _d[i - 1] is ' ' or '\t'))
                break;
            if (!(c is ' ' or '\t') || quote != '\0')
                end = i + 1;
        }
        return new Line(start, content, end, next);
    }

    /// <summary>The next line from <paramref name="at"/> with content, or one at the end of the data.</summary>
    private readonly Line ContentLine(int at) {
        while (at < _d.Length) {
            Line line = LineAt(at);
            if (!line.IsEmpty)
                return line;
            at = line.Next;
        }
        return new Line(_d.Length, _d.Length, _d.Length, _d.Length);
    }

    private readonly bool TabIndent(Line line) => _d[line.Start..line.Content].Contains('\t');

    /// <summary>The <c>:</c> of a mapping key on the line part <paramref name="start"/>..<paramref name="end"/>, or -1.</summary>
    private readonly int KeyColon(int start, int end) {
        int i = start;
        if (i < end && _d[i] is '"' or '\'') {
            char quote = _d[i];
            int close = _d[(i + 1)..end].IndexOf(quote);
            if (close < 0)
                return -1;
            i += close + 2;
            while (i < end && _d[i] is ' ' or '\t')
                i++;
            return i < end && _d[i] == ':' && (i + 1 == end || _d[i + 1] is ' ' or '\t') ? i : -1;
        }
        if (i < end && _d[i] is '[' or '{' or '-' && (_d[i] != '-' || i + 1 == end || _d[i + 1] is ' ' or '\t'))
            return -1;
        for (; i < end; i++) {
            if (_d[i] == ':' && (i + 1 == end || _d[i + 1] is ' ' or '\t'))
                return i;
        }
        return -1;
    }

    private ShapeDataResult Block() {
        Line first = ContentLine(0);
        if (first.IsEmpty)
            return ShapeDataResult.Empty;
        if (TabIndent(first)) {
            _errorAt = first.Start;
            return ShapeDataResult.Invalid;
        }
        int indent = first.Indent;
        char head = _d[first.Content];
        if (head is '[' or '{') {
            _i = first.Content;
            bool map = head == '{';
            if (map ? !Brace() : !FlowNode(out _, out _))
                return ShapeDataResult.Invalid;
            return Rest(_i) ? map ? ShapeDataResult.Map : ShapeDataResult.Ignored : ShapeDataResult.Invalid;
        }
        if (head == '-' && (first.Content + 1 == first.End || _d[first.Content + 1] is ' ' or '\t'))
            return Deeper(first.Next, indent - 1) ? ShapeDataResult.Ignored : ShapeDataResult.Invalid;
        if (KeyColon(first.Content, first.End) < 0) {
            // A scalar: no line of it may hold a mapping.
            for (Line line = first; !line.IsEmpty; line = ContentLine(line.Next)) {
                if (KeyColon(line.Content, line.End) >= 0)
                    return ShapeDataResult.Invalid;
            }
            if (head is '"' or '\'')
                return Closed(first.Content) ? ShapeDataResult.Ignored : ShapeDataResult.Invalid;
            bool alone = ContentLine(first.Next).IsEmpty;
            return alone && _d[first.Content..first.End] is "~" or "null" or "Null" or "NULL" ? ShapeDataResult.Empty : ShapeDataResult.Ignored;
        }
        for (Line line = first; !line.IsEmpty;) {
            if (line.Indent != indent || TabIndent(line)) {
                _errorAt = TabIndent(line) ? line.Start : -1;
                return ShapeDataResult.Invalid;
            }
            int colon = KeyColon(line.Content, line.End);
            if (colon < 0)
                return ShapeDataResult.Invalid;
            int keyEnd = colon;
            while (keyEnd > line.Content && _d[keyEnd - 1] is ' ' or '\t')
                keyEnd--;
            int value = colon + 1;
            while (value < line.End && _d[value] is ' ' or '\t')
                value++;
            if (!Value(line, ref value, indent, out int valueEnd, out int next))
                return ShapeDataResult.Invalid;
            _pairs.Add(new ShapeDataPair(line.Content, keyEnd, value, valueEnd));
            line = ContentLine(next);
        }
        return ShapeDataResult.Map;
    }

    /// <summary>
    /// A block mapping's value from <paramref name="value"/> on <paramref name="line"/>: its range (moved to a nested block's
    /// lines when the line holds none), and where the next pair may start.
    /// </summary>
    private bool Value(Line line, ref int value, int indent, out int valueEnd, out int next) {
        valueEnd = line.End;
        next = line.Next;
        if (value >= line.End) {
            // Empty, or a nested block: lines deeper than the key, or a list at its depth.
            int start = -1, end = -1, at = line.Next;
            for (Line nested = ContentLine(at); !nested.IsEmpty; nested = ContentLine(at)) {
                bool item = nested.Indent == indent && _d[nested.Content] == '-' && (nested.Content + 1 == nested.End || _d[nested.Content + 1] is ' ' or '\t');
                if (nested.Indent <= indent && !item)
                    break;
                if (TabIndent(nested))
                    return false;
                if (start < 0)
                    start = nested.Content;
                (end, at) = (nested.End, nested.Next);
            }
            next = at;
            (value, valueEnd) = start < 0 ? (line.End, line.End) : (start, end);
            return true;
        }
        char head = _d[value];
        if (head is '[' or '{' or '"' or '\'') {
            _i = value;
            if (head is '"' or '\'' ? !Quoted(head) : !FlowNode(out _, out _))
                return false;
            valueEnd = _i;
            Line last = LineAt(_d[.._i].LastIndexOf('\n') + 1);
            next = last.Next;
            if (Rest(_i, last.End))
                return true;
            // YAML's "unexpected content after a value": at what follows the closed value on its line.
            int after = _i;
            while (after < last.End && _d[after] is ' ' or '\t')
                after++;
            _errorAt = after;
            return false;
        }
        if (head is '*' or '@' or '`' or '%')
            return false;
        if (head is '|' or '>') {
            next = Skip(line.Next, indent);
            valueEnd = next;
            while (valueEnd > value && IsBlank(_d[valueEnd - 1]))
                valueEnd--;
            return true;
        }
        // A plain scalar: a mapping may not start inside it, on its line or the deeper lines it runs on to.
        if (KeyColon(value, line.End) >= 0)
            return false;
        int at2 = line.Next;
        for (Line more = ContentLine(at2); !more.IsEmpty && more.Indent > indent; more = ContentLine(at2)) {
            if (KeyColon(more.Content, more.End) >= 0)
                return false;
            (valueEnd, at2) = (more.End, more.Next);
        }
        next = at2;
        return true;
    }

    /// <summary>Past the lines deeper than <paramref name="indent"/> (and blank ones) from <paramref name="at"/>.</summary>
    private readonly int Skip(int at, int indent) {
        while (at < _d.Length) {
            Line line = LineAt(at);
            if (!line.IsEmpty && line.Indent <= indent)
                return at;
            at = line.Next;
        }
        return at;
    }

    /// <summary>Whether every content line from <paramref name="at"/> is deeper than <paramref name="indent"/>, as a list's items and their content are.</summary>
    private readonly bool Deeper(int at, int indent) {
        for (Line line = ContentLine(at); !line.IsEmpty; line = ContentLine(line.Next)) {
            if (line.Indent <= indent || TabIndent(line))
                return false;
        }
        return true;
    }

    /// <summary>Whether the quote at <paramref name="at"/> closes.</summary>
    private bool Closed(int at) {
        _i = at;
        return Quoted(_d[at]);
    }

    /// <summary>A flow mapping at the cursor's <c>{</c>, its pairs kept.</summary>
    private bool Brace() {
        _i++;
        return FlowMap(top: false, record: true);
    }

    /// <summary>Whether only blanks and comments follow <paramref name="at"/>, to the end of the data.</summary>
    private bool Rest(int at) {
        _i = at;
        FlowSpace();
        return _i >= _d.Length;
    }

    /// <summary>Whether only blanks and a comment follow <paramref name="at"/> on its line (whose content ends at <paramref name="end"/>).</summary>
    private readonly bool Rest(int at, int end) => at >= end || _d[at..end].Trim(" \t").IsEmpty;
}
