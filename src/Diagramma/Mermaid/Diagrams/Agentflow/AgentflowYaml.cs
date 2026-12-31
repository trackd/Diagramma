namespace Diagramma.Mermaid.Diagrams.Agentflow;

/// <summary>What a YAML value is under the JSON schema.</summary>
internal enum AgentflowYamlKind : byte { Null, False, True, Number, Text, List, Map }

/// <summary>A value read by <see cref="AgentflowYaml"/>. Its text stands in the YAML text, or in the reader's own buffer when it had to be decoded.</summary>
internal struct AgentflowYamlValue {
    internal AgentflowYamlKind Kind;
    internal bool Quoted;
    internal bool Decoded;
    /// <summary>Where the value is written, without its quotes.</summary>
    internal int Start, End;
    /// <summary>Its text; for a list its items joined by commas, as JavaScript writes one.</summary>
    internal int TextStart, TextEnd;
    internal double Number;

    /// <summary>JavaScript's truth of the value.</summary>
    internal readonly bool Truthy => Kind switch {
        AgentflowYamlKind.Null or AgentflowYamlKind.False => false,
        AgentflowYamlKind.Number => Number != 0 && !double.IsNaN(Number),
        AgentflowYamlKind.Text => TextEnd > TextStart,
        _ => true,
    };
}

/// <summary>An entry of the root mapping an <see cref="AgentflowYaml"/> read.</summary>
internal struct AgentflowYamlPair {
    internal AgentflowYamlValue Key, Value;
    /// <summary>A key Mermaid drops with a warning, as it could reach a prototype.</summary>
    internal bool Unsafe;
    /// <summary>Where the entry ends, closing quote or bracket included.</summary>
    internal int End;
}

/// <summary>
/// Mermaid 13's YAML reader (<c>core/preprocess/yaml.ts</c>) for <c>@{ … }</c>: block and flow collections, quoted, plain and
/// block scalars, and its errors. It keeps the entries of the root mapping; the collections inside one are read for their errors
/// and their text. Nothing is allocated for values that stand in the text as they read, and every step is linear.
/// </summary>
internal ref struct AgentflowYaml {
    private const int MaxDepth = 64;
    /// <summary>With more keys than this, a mapping finds repeated ones in a set.</summary>
    private const int ListedKeys = 16;

    private static readonly SearchValues<char> s_breaks = SearchValues.Create("\r\n");
    private static readonly SearchValues<char> s_notKeyStart = SearchValues.Create(" \t\n\r#:,[]{}&*!|>'\"%@`");
    private static readonly SearchValues<char> s_indentDigits = SearchValues.Create("123456789");

    /// <summary>What ends a plain value: nothing but the text given, or the marks of the flow collection it stands in.</summary>
    private enum Stops : byte { None, Item, Key, Value }

    private struct SeenKey {
        internal int Start, End;
        internal bool Decoded;
    }

    /// <summary>The keys of a mapping being read.</summary>
    private struct Keys {
        internal int First, Mark;
        internal bool Root;
        internal HashSet<string>? Set;
    }

    private readonly ReadOnlySpan<char> _s;
    private readonly int _start, _end;
    private readonly SideTable<AgentflowYamlPair> _pairs;
    private char[] _buffer; // decoded text, and the text of the keys of every open mapping
    private int _length;
    private SeenKey[] _keys;
    private int _keyCount;
    private int _line; // the start of the line to read next; behind _end when there is none
    private int _lineEndOf, _lineEnd;
    private int _blankLine, _blankTo; // a line whose start reads as blanks: the `- ` before a collection
    private int _last; // the end of the text consumed last
    private bool _inKey;

    /// <summary>Where the text is wrong, after a failed <see cref="Read"/>.</summary>
    internal int ErrorAt { get; private set; }

    internal AgentflowYaml(ReadOnlySpan<char> text, int start, int end, SideTable<AgentflowYamlPair> pairs) {
        _s = text;
        (_start, _end, _pairs) = (start, end, pairs);
        _pairs.Items.Clear();
        _buffer = [];
        _keys = [];
        _line = start;
        _lineEndOf = _blankLine = -1;
    }

    internal void Dispose() {
        if (_buffer.Length > 0)
            ArrayPool<char>.Shared.Return(_buffer);
        if (_keys.Length > 0)
            ArrayPool<SeenKey>.Shared.Return(_keys);
        (_buffer, _keys) = ([], []);
    }

    /// <summary>The text of a value; valid until <see cref="Dispose"/>.</summary>
    internal readonly ReadOnlySpan<char> Text(in AgentflowYamlValue value) =>
        value.Decoded ? _buffer.AsSpan(value.TextStart, value.TextEnd - value.TextStart) : _s[value.TextStart..value.TextEnd];

    /// <summary>Reads the text; false at the first error. A root that is no mapping leaves no entries.</summary>
    internal bool Read() {
        if (_s[_start.._end].IndexOf('\0') is var nul and >= 0)
            return Fail(_start + nul);
        int from = Skip(_start, _end);
        if (from < _end && _s[from..].StartsWith("---", StringComparison.Ordinal) && (from == _start || _s[from - 1] is '\n' or '\r') &&
            TrimEnd(from, LineEnd(from)) == from + 3) {
            from = Skip(from + 3, _end);
        }

        if (from < _end && _s[from] is '{' or '[') {
            if (!Flow(from, _end, Stops.None, 0, out _, out int end))
                return false;
            if (Skip(end, _end) >= _end)
                return true;
            _pairs.Items.Clear();
            (_length, _keyCount) = (0, 0);
        }
        if (!Block(0, 0, out _))
            return false;
        SkipBlank();
        if (_line > _end)
            return true;
        int first = Lead(_line);
        return _s[first..TrimEnd(first, LineEnd(_line))] is "..." || Fail(first);
    }

    private bool Fail(int at) {
        ErrorAt = Math.Clamp(at, _start, _end);
        return false;
    }

    // ----- lines -----

    private static bool Blank(char c) => c is ' ' or '\t' or '\n' or '\r';

    private static bool Indicator(char c) => c is ',' or '[' or ']' or '{' or '}';

    private int LineEnd(int line) {
        if (line != _lineEndOf) {
            _lineEndOf = line;
            int next = line >= _end ? -1 : _s[line.._end].IndexOfAny(s_breaks);
            _lineEnd = next < 0 ? _end : line + next;
        }
        return _lineEnd;
    }

    /// <summary>The start of the line after <paramref name="line"/>, behind the end when it is the last.</summary>
    private int After(int line) {
        int end = LineEnd(line);
        if (end >= _end)
            return _end + 1;
        return end + (_s[end] == '\r' && end + 1 < _end && _s[end + 1] == '\n' ? 2 : 1);
    }

    /// <summary>The first character of a line that is no blank, or its end.</summary>
    private int Lead(int line) {
        int end = LineEnd(line), at = line == _blankLine ? _blankTo : line;
        while (at < end && _s[at] is ' ' or '\t')
            at++;
        return at;
    }

    private readonly int TrimEnd(int from, int end) {
        while (end > from && Blank(_s[end - 1]))
            end--;
        return end;
    }

    /// <summary>Skips empty lines, comments and <c>---</c>.</summary>
    private void SkipBlank() {
        while (_line <= _end) {
            int lead = Lead(_line), end = LineEnd(_line);
            if (lead < end && !Hash(lead) && !(lead == _line && _s[lead..TrimEnd(lead, end)] is "---"))
                return;
            _line = After(_line);
        }
    }

    /// <summary>The indent of the current line; a tab in it is an error, except before a document that is one scalar.</summary>
    private bool Indent(out int indent, bool root = false) {
        int end = LineEnd(_line), at = _line == _blankLine ? _blankTo : _line;
        while (at < end && _s[at] == ' ')
            at++;
        indent = at - _line;
        if (at >= end || _s[at] != '\t')
            return true;
        int lead = Lead(_line);
        if (!root || IsItem(lead, end) || SplitKey(lead, end, out _, out _) || IsBlockHeader(lead, end))
            return Fail(at);
        indent = lead - _line;
        return true;
    }

    private readonly bool IsItem(int at, int end) => at < end && _s[at] == '-' && (at + 1 == end || _s[at + 1] == ' ');

    /// <summary>Whether <c>key:</c> stands at <paramref name="at"/>; where the key ends and what is behind it starts.</summary>
    private readonly bool SplitKey(int at, int end, out int keyEnd, out int value) {
        keyEnd = value = at;
        if (at >= end)
            return false;
        char first = _s[at];
        int colon;
        if (first is '"' or '\'') {
            keyEnd = QuotedEnd(at, end);
            if (keyEnd < 0)
                return false;
            colon = keyEnd;
            while (colon < end && Blank(_s[colon]))
                colon++;
            if (colon >= end || _s[colon] != ':')
                return false;
        }
        else {
            if (first is '-' or '?' or ':' ? at + 1 >= end || Blank(_s[at + 1]) || _s[at + 1] == ':' || Hash(at + 1) : s_notKeyStart.Contains(first))
                return false;
            for (colon = at + 1; colon < end; colon++) {
                if (_s[colon] == ':' && (colon + 1 >= end || Blank(_s[colon + 1])))
                    break;
                if (Blank(_s[colon - 1]) && Hash(colon))
                    return false;
            }
            if (colon >= end)
                return false;
            keyEnd = TrimEnd(at, colon);
        }
        value = colon + 1;
        if (value < end && !Blank(_s[value]))
            return false;
        while (value < end && Blank(_s[value]))
            value++;
        return true;
    }

    /// <summary>The end of a quoted value, its closing quote included, or -1.</summary>
    private readonly int QuotedEnd(int at, int limit) {
        char quote = _s[at];
        for (int i = at + 1; i < limit; i++) {
            if (quote == '"' && _s[i] == '\\') {
                i++;
            }
            else if (_s[i] == quote) {
                if (quote == '"' || i + 1 >= _s.Length || _s[i + 1] != quote)
                    return i + 1;
                i++;
            }
        }
        return -1;
    }

    /// <summary>Where a <c>#</c> comment starts in a line's text, else <paramref name="end"/>.</summary>
    private readonly int Comment(int start, int end) {
        char quote = '\0';
        for (int i = start; i < end; i++) {
            char c = _s[i];
            if (quote != '\0') {
                if (c == '\\' && quote == '"')
                    i++;
                else if (c == quote)
                    quote = '\0';
            }
            else if (c is '"' or '\'') {
                quote = c;
            }
            else if (c == '#' && (i == start || Blank(_s[i - 1])) && Hash(i)) {
                return i;
            }
        }
        return end;
    }

    /// <summary>A <c>:</c> before a blank or at the end of the text, where no mapping entry can stand; or -1.</summary>
    private readonly int EntryMark(int start, int end) {
        for (int i = start; i < end; i++) {
            if (_s[i] == ':' && (i + 1 == end || Blank(_s[i + 1])))
                return i;
        }
        return -1;
    }

    private readonly bool IsBlockHeader(int at, int end) {
        if (at >= end || _s[at] is not ('|' or '>'))
            return false;
        at++;
        while (at < end && _s[at] is '-' or '+' or (>= '0' and <= '9'))
            at++;
        while (at < end && _s[at] is ' ' or '\t')
            at++;
        return at == end || Hash(at);
    }

    /// <summary>Whether a <c>#</c> that can open a comment stands here: Mermaid has <c>#name;</c> as a character reference by now.</summary>
    private readonly bool Hash(int at) => _s[at] == '#' && !IsReference(_s[.._end], at);

    /// <summary>Whether a <c>#name;</c> stands at <paramref name="hash"/>.</summary>
    internal static bool IsReference(ReadOnlySpan<char> text, int hash) {
        if (text[hash] != '#')
            return false;
        int end = hash + 1;
        while (end < text.Length && (char.IsAsciiLetterOrDigit(text[end]) || text[end] == '_'))
            end++;
        return end > hash + 1 && end < text.Length && text[end] == ';';
    }

    /// <summary>Skips blanks, line breaks and comments.</summary>
    private readonly int Skip(int at, int limit) {
        while (at < limit) {
            if (Blank(_s[at])) {
                at++;
            }
            else if (Hash(at) && (at == _start || Blank(_s[at - 1]))) {
                int next = _s[at..limit].IndexOfAny(s_breaks);
                at = next < 0 ? limit : at + next;
            }
            else {
                break;
            }
        }
        return at;
    }

    /// <summary>Whether plain text is printable, as js-yaml asks.</summary>
    private bool Printable(int start, int end) {
        for (int i = start; i < end; i++) {
            char c = _s[i];
            if (c is (>= ' ' and <= '~') or '\t' or '\n' or '\r' or '\u0085' or (>= '\u00a0' and < '\ud800') or (>= '\ue000' and < '\ufffe'))
                continue;
            if (!char.IsHighSurrogate(c) || i + 1 >= end || !char.IsLowSurrogate(_s[i + 1]))
                return Fail(i);
            i++;
        }
        return true;
    }

    // ----- decoded text -----

    private void Append(scoped ReadOnlySpan<char> text) {
        Reserve(text.Length);
        text.CopyTo(_buffer.AsSpan(_length));
        _length += text.Length;
    }

    private void Append(char c, int count = 1) {
        Reserve(count);
        _buffer.AsSpan(_length, count).Fill(c);
        _length += count;
    }

    private void Reserve(int count) {
        if (_length + count <= _buffer.Length)
            return;
        char[] next = ArrayPool<char>.Shared.Rent(Math.Max(256, Math.Max(2 * _buffer.Length, _length + count)));
        _buffer.AsSpan(0, _length).CopyTo(next);
        if (_buffer.Length > 0)
            ArrayPool<char>.Shared.Return(_buffer);
        _buffer = next;
    }

    /// <summary>Appends source text with its line breaks as LF.</summary>
    private void AppendLines(int start, int end) {
        while (start < end) {
            int cr = _s[start..end].IndexOf('\r');
            Append(_s.Slice(start, cr < 0 ? end - start : cr));
            if (cr < 0)
                return;
            Append('\n');
            start += cr + 1;
            if (start < end && _s[start] == '\n')
                start++;
        }
    }

    /// <summary>Folds the line breaks of the buffer's text from <paramref name="mark"/> on: one is a blank, and each further one stays.</summary>
    private void Fold(int mark) {
        Span<char> text = _buffer.AsSpan(0, _length);
        int write = mark, read = mark;
        while (text[read..].IndexOf('\n') is var next and >= 0) {
            int lineAt = write;
            text.Slice(read, next).CopyTo(text[write..]);
            write += next;
            while (write > lineAt && text[write - 1] is ' ' or '\t')
                write--;
            read += next;
            int breaks = 0;
            while (read < text.Length && text[read] is '\n' or ' ' or '\t')
                breaks += text[read++] == '\n' ? 1 : 0;
            if (breaks == 1) {
                text[write++] = ' ';
            }
            else {
                text.Slice(write, breaks - 1).Fill('\n');
                write += breaks - 1;
            }
        }
        text[read..].CopyTo(text[write..]);
        _length = write + text.Length - read;
    }

    private readonly AgentflowYamlValue Buffered(int mark, int start, int end) =>
        new() { Kind = AgentflowYamlKind.Text, Decoded = true, TextStart = mark, TextEnd = _length, Start = start, End = end };

    private static AgentflowYamlValue Written(int start, int end) =>
        new() { Kind = AgentflowYamlKind.Text, Start = start, End = end, TextStart = start, TextEnd = end };

    private static AgentflowYamlValue Nothing(int at) => new() { Start = at, End = at, TextStart = at, TextEnd = at };

    /// <summary>The value of the quoted text at <paramref name="open"/>, which ends before <paramref name="end"/>.</summary>
    private bool Quoted(int open, int end, out AgentflowYamlValue value) {
        bool twice = _s[open] == '"', plain = true;
        int start = open + 1, stop = end - 1;
        value = Written(start, stop);
        value.Quoted = true;
        for (int i = start; i < stop; i++) {
            char c = _s[i];
            if (c is < ' ' and not ('\t' or '\n' or '\r'))
                return Fail(i);
            plain &= c is not ('\n' or '\r') && c != (twice ? '\\' : '\'');
        }
        if (plain)
            return true;
        int mark = _length;
        AppendLines(start, stop);
        if (twice) {
            if (!Unescape(mark, open))
                return false;
        }
        else {
            Fold(mark);
            int write = mark;
            for (int read = mark; read < _length; read++) {
                _buffer[write++] = _buffer[read];
                if (_buffer[read] == '\'' && read + 1 < _length && _buffer[read + 1] == '\'')
                    read++;
            }
            _length = write;
        }
        value = Buffered(mark, start, stop);
        value.Quoted = true;
        return true;
    }

    private bool Unescape(int mark, int at) {
        // A backslash before a line break joins the lines.
        int write = mark;
        for (int read = mark; read < _length; read++) {
            if (_buffer[read] != '\\' || read + 1 >= _length || _buffer[read + 1] != '\n') {
                _buffer[write++] = _buffer[read];
                continue;
            }
            read++;
            while (read + 1 < _length && _buffer[read + 1] is ' ' or '\t')
                read++;
        }
        _length = write;
        Fold(mark);
        write = mark;
        for (int read = mark; read < _length; read++) {
            char c = _buffer[read];
            if (c != '\\') {
                _buffer[write++] = c;
                continue;
            }
            // It is written no longer than it was read.
            if (!YamlQuoted.TryEscape(_buffer.AsSpan(read + 1, _length - read - 1), out char first, out char second, out int length))
                return Fail(at);
            _buffer[write++] = first;
            if (second != '\0')
                _buffer[write++] = second;
            read += length;
        }
        _length = write;
        return true;
    }

    /// <summary>Types a plain value that was read as text; its text has no blanks around it.</summary>
    private bool Scalar(ref AgentflowYamlValue value) {
        ReadOnlySpan<char> text = Text(value);
        switch (text) {
            case "" or "~" or "null" or "Null" or "NULL":
                value.Kind = AgentflowYamlKind.Null;
                return true;
            case "true" or "True" or "TRUE":
                value.Kind = AgentflowYamlKind.True;
                return true;
            case "false" or "False" or "FALSE":
                value.Kind = AgentflowYamlKind.False;
                return true;
        }
        if (text[0] is '!' or '&' or '*' or '@' or '`' || IsReference(text, 0)) // `#name;` stands for `&name;`
            return Fail(value.Start);
        if (text[0] is '-' or '+' or '.' or (>= '0' and <= '9') && TryNumber(text, out double number)) {
            value.Kind = AgentflowYamlKind.Number;
            value.Number = number;
        }
        return true;
    }

    /// <summary>The number a plain value spells in YAML's core schema.</summary>
    private static bool TryNumber(ReadOnlySpan<char> text, out double number) {
        number = 0;
        bool negative = text[0] == '-', sign = text[0] is '-' or '+';
        ReadOnlySpan<char> digits = sign ? text[1..] : text;
        if (digits is ".inf" or ".Inf" or ".INF") {
            number = negative ? double.NegativeInfinity : double.PositiveInfinity;
            return true;
        }
        if (!sign && digits is ".nan" or ".NaN" or ".NAN") {
            number = double.NaN;
            return true;
        }
        int radix = digits switch { ['0', 'x', _, ..] => 16, ['0', 'o', _, ..] => 8, ['0', 'b', _, ..] => 2, _ => 10 };
        if (radix != 10) {
            foreach (char c in digits[2..]) {
                int digit = char.IsAsciiDigit(c) ? c - '0' : char.IsAsciiHexDigit(c) ? (c | ' ') - 'a' + 10 : radix;
                if (digit >= radix)
                    return false;
                number = (number * radix) + digit;
            }
            number = negative ? -number : number;
            return true;
        }
        int whole = Digits(digits, 0), at = whole;
        if (at < digits.Length && digits[at] == '.') {
            at = Digits(digits, at + 1);
            if (whole == 0 && at == 1)
                return false;
        }
        else if (whole == 0) {
            return false;
        }

        if (at < digits.Length && digits[at] is 'e' or 'E') {
            int exponent = at + 1 < digits.Length && digits[at + 1] is '-' or '+' ? at + 2 : at + 1;
            at = Digits(digits, exponent);
            if (at == exponent)
                return false;
        }
        return at == digits.Length && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number);

        static int Digits(ReadOnlySpan<char> text, int at) {
            while (at < text.Length && char.IsAsciiDigit(text[at]))
                at++;
            return at;
        }
    }

    /// <summary>Leaves a value's text, as JavaScript's <c>String</c> writes it, in the buffer from <paramref name="mark"/> on.</summary>
    private void AppendText(in AgentflowYamlValue value, int mark, bool item) {
        if (value.Kind is AgentflowYamlKind.Text or AgentflowYamlKind.List) {
            // Decoded text stands there already.
            if (!value.Decoded)
                Append(_s[value.TextStart..value.TextEnd]);
            return;
        }
        _length = mark;
        switch (value.Kind) {
            case AgentflowYamlKind.Null when item:
                break;
            case AgentflowYamlKind.Null:
                Append("null");
                break;
            case AgentflowYamlKind.True:
                Append("true");
                break;
            case AgentflowYamlKind.False:
                Append("false");
                break;
            case AgentflowYamlKind.Number:
                Span<char> number = stackalloc char[64];
                Append(number[..WriteNumber(value.Number, number, _inKey)]);
                break;
            default:
                Append("[object Object]");
                break;
        }
    }

    /// <summary>A number as JavaScript writes it, or (not <paramref name="script"/>) as its JSON does, where one that is not finite is <c>null</c>.</summary>
    internal static int WriteNumber(double value, Span<char> target, bool script) {
        if (double.IsFinite(value))
            return JavaScriptNumber.Write(value, target);
        string text = !script ? "null" : double.IsNaN(value) ? "NaN" : value > 0 ? "Infinity" : "-Infinity";
        text.CopyTo(target);
        return text.Length;
    }

    // ----- collections -----

    private readonly ReadOnlySpan<char> Name(in SeenKey key) => key.Decoded ? _buffer.AsSpan(key.Start, key.End - key.Start) : _s[key.Start..key.End];

    /// <summary>Takes the key read last, whose decoded text starts at <paramref name="mark"/>; false when the mapping has it already.</summary>
    private bool AddKey(ref Keys keys, ref AgentflowYamlValue key, int mark, out bool dropped) {
        if (key.Kind != AgentflowYamlKind.Text) {
            AppendText(key, mark, item: false);
            (key.Decoded, key.TextStart, key.TextEnd) = (true, mark, _length);
        }
        ReadOnlySpan<char> name = Text(key);
        dropped = name is "__proto__" or "constructor" or "prototype";
        if (dropped)
            return true;
        if (keys.Set is null && _keyCount - keys.First == ListedKeys) {
            keys.Set = new(StringComparer.Ordinal);
            foreach (ref readonly SeenKey seen in _keys.AsSpan(keys.First, ListedKeys))
                keys.Set.Add(Name(seen).ToString());
        }
        // Mermaid reports a repeated key where it is written: a quoted one at its opening quote.
        int written = key.Quoted ? key.Start - 1 : key.Start;
        if (keys.Set is not null)
            return keys.Set.Add(name.ToString()) || Fail(written);
        foreach (ref readonly SeenKey seen in _keys.AsSpan(keys.First, _keyCount - keys.First)) {
            if (Name(seen).SequenceEqual(name))
                return Fail(written);
        }
        if (_keyCount == _keys.Length) {
            SeenKey[] next = ArrayPool<SeenKey>.Shared.Rent(Math.Max(32, 2 * _keys.Length));
            _keys.AsSpan(0, _keyCount).CopyTo(next);
            if (_keys.Length > 0)
                ArrayPool<SeenKey>.Shared.Return(_keys);
            _keys = next;
        }
        _keys[_keyCount++] = new() { Start = key.TextStart, End = key.TextEnd, Decoded = key.Decoded };
        return true;
    }

    /// <summary>Keeps an entry of the root mapping; the text of any other value is dropped.</summary>
    private void AddValue(in Keys keys, in AgentflowYamlValue key, in AgentflowYamlValue value, int mark, bool dropped) {
        if (keys.Root)
            _pairs.Items.Add(new() { Key = key, Value = value, Unsafe = dropped, End = Math.Max(_last, key.End) });
        else
            _length = mark;
    }

    private void Close(in Keys keys) {
        _keyCount = keys.First;
        if (!keys.Root)
            _length = keys.Mark;
    }

    /// <summary>Reads a flow value at <paramref name="at"/>; <paramref name="next"/> is the offset behind it.</summary>
    private bool Flow(int at, int limit, Stops stops, int depth, out AgentflowYamlValue value, out int next) {
        next = at = Skip(at, limit);
        value = Nothing(at);
        char first = at < limit ? _s[at] : '\0';
        if (first is '{' or '[')
            return depth < MaxDepth ? Collection(at, limit, depth, out value, out next) : Fail(at);
        if (first is '"' or '\'') {
            next = QuotedEnd(at, limit);
            if (next < 0)
                return Fail(at);
            _last = next;
            return Quoted(at, next, out value);
        }
        bool inside = stops != Stops.None;
        if (inside && (first is '>' or '|' or '%' ||
            (first is '-' or '?' && (at + 1 >= limit || Indicator(_s[at + 1]) || (first == '-' && Blank(_s[at + 1])))))) {
            return Fail(at);
        }

        int end = at;
        bool broken = false;
        next = -1;
        for (; end < limit; end++) {
            char c = _s[end];
            if (inside && (Indicator(c) || (c == ':' && stops != Stops.Item && (end + 1 >= limit || Blank(_s[end + 1]) || Indicator(_s[end + 1])))))
                break;
            if (c == '#' && end > at && Blank(_s[end - 1]) && Hash(end)) {
                int line = _s[end..limit].IndexOfAny(s_breaks);
                next = line < 0 ? limit : end + line;
                break;
            }
            broken |= c is '\n' or '\r';
        }
        if (next < 0)
            next = end;
        if (!Printable(at, end))
            return false;
        int stop = _last = TrimEnd(at, end);
        value = Written(at, stop);
        if (broken && _s[at..stop].IndexOfAny(s_breaks) >= 0) {
            int mark = _length;
            AppendLines(at, stop);
            Fold(mark);
            value = Buffered(mark, at, stop);
        }
        return Scalar(ref value);
    }

    private bool Collection(int open, int limit, int depth, out AgentflowYamlValue value, out int next) {
        bool map = _s[open] == '{', separated = true;
        int mark = _length, at = open + 1;
        var keys = new Keys { First = _keyCount, Mark = mark, Root = depth == 0 };
        value = default;
        for (int count = 0; ; count++) {
            next = at = Skip(at, limit);
            if (at >= limit)
                return Fail(open);
            if (_s[at] == (map ? '}' : ']')) {
                next = _last = at + 1;
                if (map)
                    Close(keys);
                value = Buffered(mark, open, next);
                value.Kind = map ? AgentflowYamlKind.Map : AgentflowYamlKind.List;
                return true;
            }
            if (!separated || _s[at] == ',')
                return Fail(at);
            if (!map) {
                if (count > 0)
                    Append(',');
                int item = _length;
                if (!Flow(at, limit, Stops.Item, depth + 1, out AgentflowYamlValue read, out at))
                    return false;
                AppendText(read, item, item: true);
            }
            else {
                int keyMark = _length;
                bool inKey = _inKey;
                _inKey = true;
                if (!Flow(at, limit, Stops.Key, depth + 1, out AgentflowYamlValue key, out at) || !AddKey(ref keys, ref key, keyMark, out bool dropped))
                    return false;
                _inKey = inKey;
                at = Skip(at, limit);
                AgentflowYamlValue read = Nothing(key.End);
                int valueMark = _length;
                if (at < limit && _s[at] == ':' && !Flow(at + 1, limit, Stops.Value, depth + 1, out read, out at))
                    return false;
                AddValue(keys, key, read, valueMark, dropped);
            }
            at = Skip(at, limit);
            separated = at < limit && _s[at] == ',';
            if (separated)
                at++;
        }
    }

    /// <summary>A <c>|</c> or <c>&gt;</c> value, whose header is at <paramref name="at"/> in the line before the current one.</summary>
    private bool BlockScalar(int at, int end, int parent, out AgentflowYamlValue value) {
        value = default;
        bool folded = _s[at] == '>';
        // Mermaid asks the whole header, its comment included.
        ReadOnlySpan<char> header = _s[at..end];
        bool strip = header.Contains('-'), keep = !strip && header.Contains('+');
        int indent = header.IndexOfAny(s_indentDigits) is var digit and >= 0 ? parent + header[digit] - '0' : -1;
        int mark = _length, last = TrimEnd(at, Comment(at, end));
        int blanks = 0; // empty lines not written yet
        bool any = false, deeper = false;
        while (_line <= _end) {
            int lineEnd = LineEnd(_line), lead = Lead(_line), width = lead - _line;
            if (lead == lineEnd) {
                blanks++;
                _line = After(_line);
                continue;
            }
            if (indent < 0) {
                if (width <= parent)
                    break;
                indent = width;
            }
            if (width < indent)
                break;
            if (!Printable(_line, lineEnd))
                return false;
            int text = _line + indent;
            bool blank = _s[text] is ' ' or '\t';
            if (!folded)
                Append('\n', any ? blanks + 1 : blanks);
            else if (!any)
                Append('\n', Math.Max(blanks - 1, 0));
            else if (blanks > 0)
                Append('\n', blanks);
            else
                Append(deeper || blank ? '\n' : ' ');
            (any, blanks, deeper) = (true, 0, blank);
            Append(_s[text..lineEnd]);
            last = TrimEnd(text, lineEnd);
            _line = After(_line);
        }
        Append('\n', strip ? 0 : (any ? 1 : 0) + (keep ? blanks : 0));
        _last = last;
        value = Buffered(mark, at, last);
        return true;
    }

    /// <summary>The value at <paramref name="at"/> in the line <paramref name="line"/>, the one before the current line.</summary>
    private bool Inline(int line, int at, int end, int indent, int depth, bool afterKey, out AgentflowYamlValue value) {
        char first = _s[at];
        if (IsBlockHeader(at, end))
            return BlockScalar(at, end, indent, out value);
        if (first is '{' or '[' or '"' or '\'') {
            if (!Flow(at, _end, Stops.None, depth, out value, out int next))
                return false;
            // The value may have taken more lines.
            while (After(line) is var after && after <= next && after <= _end)
                line = after;
            int rest = next, tail = LineEnd(line);
            while (rest < tail && Blank(_s[rest]))
                rest++;
            _line = After(line);
            return rest >= tail || Hash(rest) || Fail(rest);
        }
        value = default;
        int body = Comment(at, end), stop = TrimEnd(at, body);
        if (!Printable(at, stop))
            return false;
        if ((first is '&' or '#' && IsAnchorOfMapping(at, stop, indent)) || first is '|' or '>' or ']' or '{' or '}' or ',' or '%' ||
            (first is '-' or '?' && (stop - at > 1 ? Blank(_s[at + 1]) : first == '-' || afterKey))) {
            return Fail(at);
        }

        if (EntryMark(at, stop) is var entry and >= 0)
            return Fail(entry);
        bool commented = body < end, joined = false, tabs = indent < 0 && _s[line] != ' ';
        int mark = _length, textEnd = stop, blanks = 0;
        while (_line <= _end) {
            int lineEnd = LineEnd(_line), lead = Lead(_line);
            if (lead == lineEnd) {
                blanks++;
                _line = After(_line);
                continue;
            }
            if (lead - _line <= indent)
                break;
            if (Hash(lead)) {
                commented = true;
                _line = After(_line);
                continue;
            }
            if (commented || (!tabs && _s[_line] == '\t'))
                return Fail(lead);
            int lineBody = Comment(lead, lineEnd), more = TrimEnd(lead, lineBody);
            commented = lineBody < lineEnd;
            if (EntryMark(lead, more) >= 0)
                return Fail(lead);
            if (!Printable(lead, more))
                return false;
            if (!joined)
                Append(_s[at..stop]);
            joined = true;
            if (blanks == 0)
                Append(' ');
            else
                Append('\n', blanks);
            blanks = 0;
            Append(_s[lead..more]);
            textEnd = more;
            _line = After(_line);
        }
        _last = textEnd;
        value = joined ? Buffered(mark, at, textEnd) : Written(at, stop);
        return Scalar(ref value);
    }

    /// <summary>Whether an anchor alone on its line stands over a nested mapping.</summary>
    private bool IsAnchorOfMapping(int at, int stop, int indent) {
        if (stop - at < 2 || _s[at..stop].IndexOfAny(' ', '\t') >= 0)
            return false;
        int line = _line;
        while (line <= _end && Lead(line) == LineEnd(line))
            line = After(line);
        return line <= _end && Lead(line) is var lead && lead - line > indent && SplitKey(lead, TrimEnd(lead, LineEnd(line)), out _, out _);
    }

    /// <summary>The block value at the current line, or null when the line is indented less than <paramref name="least"/>.</summary>
    private bool Block(int least, int depth, out AgentflowYamlValue value) {
        value = Nothing(_last);
        SkipBlank();
        if (_line > _end)
            return true;
        if (!Indent(out int indent, root: depth == 0))
            return false;
        if (indent < least)
            return true;
        int line = _line, at = line + indent, end = LineEnd(line);
        if (depth >= MaxDepth)
            return Fail(at);
        if (IsItem(at, end))
            return BlockList(at, indent, depth, out value);
        if (SplitKey(at, end, out _, out _))
            return BlockMap(at, indent, depth, out value);
        _line = After(line);
        // Behind a tab in the indent, a later line continues the value only with as many blanks as stand before the tab.
        return Inline(line, at, TrimEnd(at, end), Math.Max(least, _s[line..at].IndexOf('\t')) - 1, depth, afterKey: false, out value);
    }

    private bool BlockList(int start, int indent, int depth, out AgentflowYamlValue value) {
        int mark = _length;
        value = default;
        for (int count = 0; _line <= _end; count++) {
            SkipBlank();
            if (_line > _end)
                break;
            if (!Indent(out int width))
                return false;
            int line = _line, at = line + indent, end = LineEnd(line);
            if (width != indent || !IsItem(at, end))
                break;
            if (count > 0)
                Append(',');
            int item = _length, rest = at + 1;
            while (rest < end && _s[rest] is ' ' or '\t')
                rest++;
            int body = TrimEnd(rest, Comment(at + 1, end));
            _last = at + 1;
            AgentflowYamlValue read;
            if (body <= rest) {
                _line = After(line);
                if (!Block(indent + 1, depth + 1, out read))
                    return false;
            }
            else if (SplitKey(rest, body, out _, out _) || IsItem(rest, body)) {
                // The collection starts at the column behind the `- `.
                (_blankLine, _blankTo) = (line, rest);
                if (!Block(rest - line, depth + 1, out read))
                    return false;
            }
            else {
                _line = After(line);
                if (!Inline(line, rest, TrimEnd(rest, end), indent, depth + 1, afterKey: false, out read))
                    return false;
            }
            AppendText(read, item, item: true);
        }
        value = Buffered(mark, start, _last);
        value.Kind = AgentflowYamlKind.List;
        return true;
    }

    private bool BlockMap(int start, int indent, int depth, out AgentflowYamlValue value) {
        value = default;
        var keys = new Keys { First = _keyCount, Mark = _length, Root = depth == 0 };
        while (_line <= _end) {
            SkipBlank();
            if (_line > _end)
                break;
            if (!Indent(out int width))
                return false;
            if (width < indent)
                break;
            int line = _line, at = line + indent, end = LineEnd(line);
            if (width > indent || !SplitKey(at, end, out int keyEnd, out int rest))
                return Fail(line + width);
            int keyMark = _length;
            if (!Flow(at, keyEnd, Stops.None, depth, out AgentflowYamlValue key, out _))
                return false;
            bool inKey = _inKey;
            _inKey = true;
            if (!AddKey(ref keys, ref key, keyMark, out bool dropped))
                return false;
            _inKey = inKey;
            int valueMark = _length;
            _line = After(line);
            AgentflowYamlValue read = Nothing(rest);
            if (TrimEnd(rest, Comment(rest, end)) == rest) {
                _last = keyEnd;
                SkipBlank();
                if (_line <= _end) {
                    if (!Indent(out int next))
                        return false;
                    bool item = IsItem(_line + next, LineEnd(_line));
                    if ((next > indent || (item && next == indent)) && !Block(item ? indent : indent + 1, depth + 1, out read))
                        return false;
                }
            }
            else if (!Inline(line, rest, TrimEnd(rest, end), indent, depth + 1, afterKey: true, out read)) {
                return false;
            }

            AddValue(keys, key, read, valueMark, dropped);
        }
        Close(keys);
        value = new() { Kind = AgentflowYamlKind.Map, Start = start, End = _last };
        return true;
    }
}
