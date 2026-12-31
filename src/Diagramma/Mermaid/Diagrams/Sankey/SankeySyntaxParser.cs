namespace Diagramma.Mermaid.Diagrams.Sankey;

/// <summary>
/// Sankey parser: Mermaid 13's sankey lexer (the start conditions and rule order of v12's <c>sankey.jison</c>) over the
/// <see cref="JisonText"/> view, trimmed at both ends with each run of line breaks read as one, and its grammar:
/// <code>
/// start  = SANKEY NEWLINE record ( NEWLINE record )* [ EOF ]
/// record = field COMMA field COMMA field
/// field  = DQUOTE ESCAPED_TEXT DQUOTE | NON_ESCAPED_TEXT
/// </code>
/// Mermaid's fields are printable ASCII. A name also takes the letters, marks and symbols of every other script here, with a
/// warning at the first, as its meaning is plain; a tab, a control character or an entity is an error, as there. Names are their fields
/// trimmed; a value is JavaScript's <c>parseFloat</c> of its field, and one that is not a number, negative or infinite counts as
/// 0 with a warning. A cycle of links is an error. A malformed row reports one diagnostic; parsing resumes at the next line.
/// </summary>
internal ref struct SankeySyntaxParser {
    private enum Kind : byte { Sankey, Comma, OpenQuote, CloseQuote, Text, EscapedText, Eof, Newline, Error, EndOfInput }

    private enum State : byte { Initial, Csv, Escaped }

    private readonly record struct Token(Kind Kind, int Start, int End);

    private readonly record struct Field(int Start, int End, bool Quoted);

    /// <summary>What Mermaid 13's fields hold, and the line breaks of a quoted one.</summary>
    private static readonly SearchValues<char> s_ascii =
        SearchValues.Create("\n\r !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~");

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private readonly JisonText _jison;
    private readonly ReadOnlySpan<char> _text;
    /// <summary>The end of the text v12 lexed: <see cref="_text"/> trimmed at its end.</summary>
    private readonly int _n;
    private int _p;
    private State _state;
    private bool _ended;
    private Token _token;
    private int _diagram;
    private int _nodes;
    /// <summary>The warning that Mermaid 13 refuses a character of this source was given.</summary>
    private bool _foreign;

    private SankeySyntaxParser(MermaidDocument document, JisonText jison) {
        _source = document.SourceText;
        _document = document;
        _jison = jison;
        _text = jison.Text.AsSpan(0, jison.Length);
        int n = jison.Length;
        while (n > 0 && JavaScriptWhitespace.IsSpace(_text[n - 1]))
            n--;
        _n = n;
        _diagram = -1;
    }

    internal static void Parse(MermaidDocument document) {
        var jison = JisonText.Build(document, v12Directives: false);
        var parser = new SankeySyntaxParser(document, jison);
        try {
            parser.Run();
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

    // ----- lexer ------------------------------------------------------------------------------------------------------------

    /// <summary><c>{TEXTDATA}</c>, printable ASCII but <c>"</c> and <c>,</c>, or a character of another script.</summary>
    private readonly bool IsTextData(int i) => _text[i] switch {
        '"' or ',' => false,
        >= ' ' and <= '~' => true,
        > '~' => IsForeign(i),
        _ => false,
    };

    /// <summary>
    /// A letter, mark, sign or blank outside ASCII, written as itself: not a control character, a line separator, half a pair or a
    /// part of an entity, which the source writes with other characters.
    /// </summary>
    private readonly bool IsForeign(int i) {
        char c = _text[i];
        // What an entity at the end of the source becomes can have its place past the last character.
        int start = _jison.Span(i, i + 1, _source.Length).Start;
        if (start >= _source.Length || _source[start] != c)
            return false;
        if (char.IsSurrogate(c)) {
            return char.IsHighSurrogate(c)
                ? i + 1 < _n && char.IsLowSurrogate(_text[i + 1])
                : i > 0 && char.IsHighSurrogate(_text[i - 1]);
        }
        // The joiners shape Persian and Indic words and hold an emoji together.
        return c is '\u200C' or '\u200D' || char.GetUnicodeCategory(c) is not (UnicodeCategory.Control or UnicodeCategory.Format
            or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned);
    }

    /// <summary>A character no rule consumes: neither a field's nor a mark of the grammar.</summary>
    private readonly bool IsStall(int i) => _text[i] is not ('\n' or '"' or ',') && !IsTextData(i);

    private readonly int Scan(int i, bool text) {
        while (i < _n && (text ? IsTextData(i) : IsStall(i)))
            i++;
        return i;
    }

    private readonly bool Keyword(string word) =>
        _p + word.Length <= _n && _text.Slice(_p, word.Length).Equals(word, StringComparison.OrdinalIgnoreCase)
        && !(_p + word.Length < _n && (char.IsAsciiLetterOrDigit(_text[_p + word.Length]) || _text[_p + word.Length] == '_'));

    private Token Emit(Kind kind, int end) {
        var token = new Token(kind, _p, end);
        _p = end;
        return token;
    }

    private Token Lex() {
        if (_p >= _n) {
            if (_ended)
                return new(Kind.EndOfInput, _n, _n);
            _ended = true;
            return new(_state == State.Escaped ? Kind.EscapedText : Kind.Eof, _n, _n);
        }
        char c = _text[_p];
        if (_state == State.Escaped) {
            if (c == '"' && (_p + 1 >= _n || _text[_p + 1] != '"')) {
                _state = State.Csv;
                return Emit(Kind.CloseQuote, _p + 1);
            }
            int end = _p;
            while (end < _n) {
                char e = _text[end];
                if (e == '"') {
                    if (end + 1 >= _n || _text[end + 1] != '"')
                        break;
                    end += 2;
                }
                else if (e is ',' or '\n' || IsTextData(end)) {
                    end++;
                }
                else {
                    break;
                }
            }
            return end > _p ? Emit(Kind.EscapedText, end) : Emit(Kind.Error, Scan(_p, text: false));
        }
        if (_state == State.Initial) {
            int word = Keyword("sankey-beta") ? 11 : Keyword("sankey") ? 6 : 0;
            if (word > 0) {
                _state = State.Csv;
                return Emit(Kind.Sankey, _p + word);
            }
        }
        switch (c) {
            case '\n': {
                // v12 collapsed each run of line breaks into one.
                int end = _p + 1;
                while (end < _n && _text[end] == '\n')
                    end++;
                return Emit(Kind.Newline, end);
            }
            case ',':
                return Emit(Kind.Comma, _p + 1);
            case '"':
                _state = State.Escaped;
                return Emit(Kind.OpenQuote, _p + 1);
            default: {
                int end = Scan(_p, text: true);
                return end > _p ? Emit(Kind.Text, end) : Emit(Kind.Error, Scan(_p, text: false));
            }
        }
    }

    private void Advance() => _token = Lex();

    // ----- grammar ----------------------------------------------------------------------------------------------------------

    private readonly void Fail(DiagnosticCode code) {
        SourceSpan span = Span(_token.Start, Math.Max(_token.End, _token.Start));
        if (code == DiagnosticCode.InvalidLink && _token.Kind == Kind.Error)
            _document.Report(DiagnosticSeverity.Error, span, code, "A sankey name takes no tab, control character or entity code; write the character itself.", default);
        else
            _document.Error(span, code);
    }

    /// <summary>Warns once, at the first name with a character that Mermaid 13's sankey refuses.</summary>
    private void WarnForeign(SourceSpan name) {
        if (_foreign || !_document.Text(name).ContainsAnyExcept(s_ascii))
            return;
        _foreign = true;
        _document.Report(DiagnosticSeverity.Warning, name, DiagnosticCode.NotInMermaid,
            "Mermaid 13 refuses this name: its sankey takes only plain English letters, digits and signs. Other Mermaid tools will not draw this diagram.", default);
    }

    private void Run() {
        Advance();
        if (_token.Kind != Kind.Sankey) {
            Fail(DiagnosticCode.ExpectedHeader);
            return;
        }
        SourceSpan keyword = Span(_token.Start, _token.End);
        _diagram = Add(SyntaxKind.SankeyDiagram, SourceSpan.FromBounds(keyword.Start, _source.Length), 0, new SankeyDiagramData { Keyword = keyword });
        Advance();
        if (_token.Kind != Kind.Newline) {
            Fail(_token.Kind is Kind.Eof or Kind.EndOfInput ? DiagnosticCode.EmptyDiagram : DiagnosticCode.UnexpectedToken);
            return;
        }
        Advance();
        while (true) {
            if (!Record()) {
                // Skip to the next line break outside quotes.
                while (_token.Kind is not (Kind.Newline or Kind.Eof or Kind.EndOfInput))
                    Advance();
            }
            if (_token.Kind != Kind.Newline)
                break;
            Advance();
        }
        Cycles();
    }

    /// <summary><c>field COMMA field COMMA field</c>, then the record action: a link between the trimmed names.</summary>
    private bool Record() {
        int start = _token.Start;
        if (!Read(out Field from))
            return false;
        // A line of blanks between rows: Mermaid reports the line, at its start.
        if (!from.Quoted && _token.Kind is Kind.Newline or Kind.Eof or Kind.EndOfInput && _text[from.Start..from.End].IndexOfAnyExcept(' ') < 0) {
            _document.Error(Span(from.Start, from.End), DiagnosticCode.InvalidLink);
            return false;
        }
        if (!Comma() || !Read(out Field to) || !Comma() || !Read(out Field value))
            return false;
        if (_token.Kind is not (Kind.Newline or Kind.Eof or Kind.EndOfInput)) {
            Fail(DiagnosticCode.InvalidLink);
            return false;
        }
        int end = value.Quoted ? value.End + 1 : value.End;
        SourceSpan number = Trimmed(value.Start, value.End);
        int foreign = _text[value.Start..value.End].IndexOfAnyExcept(s_ascii);
        if (foreign >= 0 && _document.Text(number).ContainsAnyExcept(s_ascii)) {
            _document.Report(DiagnosticSeverity.Error, Span(value.Start + foreign, value.Start + foreign + 1), DiagnosticCode.InvalidLink,
                "A sankey value is a number in the digits 0 to 9.", default);
            return false;
        }
        double read = Number(_document.Text(number), out bool trailing);
        if (!(read >= 0) || double.IsPositiveInfinity(read)) {
            _document.Report(DiagnosticSeverity.Warning, number, DiagnosticCode.SankeyInvalidValue);
            read = 0;
        }
        else if (trailing) {
            _document.Report(DiagnosticSeverity.Warning, number, DiagnosticCode.SankeyValueTrailingText);
        }

        SourceSpan source = Trimmed(from.Start, from.End), target = Trimmed(to.Start, to.End);
        WarnForeign(source);
        WarnForeign(target);
        var data = new SankeyLinkData {
            Source = new() { Row = Mention(source, from.Quoted), Name = source },
            Target = new() { Row = Mention(target, to.Quoted), Name = target },
            Value = number,
            Number = read,
        };
        Add(SyntaxKind.SankeyLink, Span(start, end), _diagram, data);
        return true;
    }

    private readonly SourceSpan Trimmed(int start, int end) {
        SourceSpan span = Span(start, end);
        return SourceLines.Trim(_source, span.Start, span.End);
    }

    private bool Comma() {
        if (_token.Kind != Kind.Comma) {
            Fail(DiagnosticCode.InvalidLink);
            return false;
        }
        Advance();
        return true;
    }

    /// <summary><c>DQUOTE ESCAPED_TEXT DQUOTE</c> or <c>NON_ESCAPED_TEXT</c>: the field's text range.</summary>
    private bool Read(out Field field) {
        field = default;
        if (_token.Kind == Kind.Text) {
            field = new(_token.Start, _token.End, false);
            Advance();
            return true;
        }
        if (_token.Kind != Kind.OpenQuote) {
            Fail(DiagnosticCode.InvalidLink);
            return false;
        }
        int open = _token.Start; // Mermaid 13 reports an unclosed string at its opening quote (UNCLOSED_STRING)
        Advance();
        if (_token.Kind != Kind.EscapedText || _token.End == _token.Start) {
            if (_token.Kind is Kind.EscapedText or Kind.Eof or Kind.EndOfInput)
                _document.Error(Span(open, open + 1), DiagnosticCode.UnterminatedString);
            else
                Fail(DiagnosticCode.InvalidLink);
            return false;
        }
        field = new(_token.Start, _token.End, true);
        Advance();
        if (_token.Kind != Kind.CloseQuote) {
            if (_token.Kind == Kind.Error)
                Fail(DiagnosticCode.InvalidLink);
            else
                _document.Error(Span(open, open + 1), DiagnosticCode.UnterminatedString);
            return false;
        }
        Advance();
        return true;
    }

    private int Mention(SourceSpan name, bool quoted) {
        int row = _document.FindId(_document.Text(name));
        if (row >= 0)
            return row;
        row = Add(SyntaxKind.SankeyNode, name, _diagram, new SankeyNodeData { Name = name, Ordinal = _nodes++, Quoted = quoted });
        _document.AddId(name, row);
        return row;
    }

    /// <summary>JavaScript's <c>parseFloat</c>: the longest decimal prefix, or NaN; whether text follows it.</summary>
    private static double Number(ReadOnlySpan<char> text, out bool trailing) {
        int length = NumberEnd(text);
        trailing = length > 0 && length < text.Length;
        if (length == 0)
            return double.NaN;
        ReadOnlySpan<char> number = text[..length];
        int sign = number[0] is '+' or '-' ? 1 : 0;
        if (number[sign..] is "Infinity")
            return number[0] == '-' ? double.NegativeInfinity : double.PositiveInfinity;
        return double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) ? parsed : double.NaN;
    }

    private static int NumberEnd(ReadOnlySpan<char> text) {
        int at = !text.IsEmpty && text[0] is '+' or '-' ? 1 : 0;
        if (text[at..].StartsWith("Infinity", StringComparison.Ordinal))
            return at + 8;
        int start = at;
        while (at < text.Length && char.IsAsciiDigit(text[at]))
            at++;
        int digits = at - start;
        if (at < text.Length && text[at] == '.') {
            int fraction = at + 1;
            int after = fraction;
            while (after < text.Length && char.IsAsciiDigit(text[after]))
                after++;
            digits += after - fraction;
            if (digits > 0)
                at = after;
        }
        if (digits == 0)
            return 0;
        if (at < text.Length && text[at] is 'e' or 'E') {
            int exponent = at + 1 < text.Length && text[at + 1] is '+' or '-' ? at + 2 : at + 1;
            int end = exponent;
            while (end < text.Length && char.IsAsciiDigit(text[end]))
                end++;
            if (end > exponent)
                at = end;
        }
        return at;
    }

    /// <summary>
    /// Mermaid 13 refuses a cycle (a self-link included): one error per group of nodes that reach each other, at the first link
    /// on it. Tarjan's strongly connected components, iterative, over one pooled array cut in parts.
    /// </summary>
    private readonly void Cycles() {
        int nodes = _nodes;
        if (nodes == 0)
            return;
        SideTable<SankeyLinkData> table = _document.Table<SankeyLinkData>();
        PooledBuffer<(int From, int To, int Row)> links = default;
        int[] rented = [];
        bool[] onStack = ArrayPool<bool>.Shared.Rent(nodes);
        try {
            for (int row = _diagram + 1; row < _document.NodeCount; row++) {
                ref SyntaxRow current = ref _document.Row(row);
                if (current.Kind != SyntaxKind.SankeyLink)
                    continue;
                ref SankeyLinkData data = ref table.Items[current.Payload];
                links.Add((Ordinal(data.Source.Row), Ordinal(data.Target.Row), row));
            }
            ReadOnlySpan<(int From, int To, int Row)> all = links.Span;
            rented = ArrayPool<int>.Shared.Rent((7 * nodes) + all.Length);
            Span<int> first = rented.AsSpan(0, nodes), index = rented.AsSpan(nodes, nodes), low = rented.AsSpan(2 * nodes, nodes);
            Span<int> component = rented.AsSpan(3 * nodes, nodes), stack = rented.AsSpan(4 * nodes, nodes), call = rented.AsSpan(5 * nodes, nodes);
            Span<int> edge = rented.AsSpan(6 * nodes, nodes), next = rented.AsSpan(7 * nodes, all.Length);
            first.Fill(-1);
            for (int k = all.Length - 1; k >= 0; k--) {
                next[k] = first[all[k].From];
                first[all[k].From] = k;
            }
            index.Fill(-1);
            onStack.AsSpan(0, nodes).Clear();
            int counter = 0, top = 0, components = 0;
            for (int root = 0; root < nodes; root++) {
                if (index[root] >= 0)
                    continue;
                int depth = 0;
                call[0] = root;
                edge[0] = first[root];
                index[root] = low[root] = counter++;
                stack[top++] = root;
                onStack[root] = true;
                while (depth >= 0) {
                    int v = call[depth];
                    int e = edge[depth];
                    if (e >= 0) {
                        edge[depth] = next[e];
                        int w = all[e].To;
                        if (index[w] < 0) {
                            index[w] = low[w] = counter++;
                            stack[top++] = w;
                            onStack[w] = true;
                            call[++depth] = w;
                            edge[depth] = first[w];
                        }
                        else if (onStack[w]) {
                            low[v] = Math.Min(low[v], index[w]);
                        }

                        continue;
                    }
                    if (low[v] == index[v]) {
                        int w;
                        do {
                            w = stack[--top];
                            onStack[w] = false;
                            component[w] = components;
                        } while (w != v);
                        components++;
                    }
                    if (--depth >= 0)
                        low[call[depth]] = Math.Min(low[call[depth]], low[v]);
                }
            }
            // A link inside one component closes a cycle; report each component once, at its first such link.
            Buffer256<bool> reportedBuffer = default;
            Span<bool> reported = components <= 256 ? reportedBuffer[..components] : new bool[components];
            reported.Clear();
            foreach ((int from, int to, int row) in all) {
                if (component[from] != component[to] || reported[component[from]])
                    continue;
                reported[component[from]] = true;
                SourceSpan link = _document.Row(row).Span;
                _document.Error(SourceLines.Trim(_document.SourceText, link.Start, link.End), DiagnosticCode.InvalidLink); // from its first name
            }
        }
        finally {
            links.Release();
            if (rented.Length > 0)
                ArrayPool<int>.Shared.Return(rented);
            ArrayPool<bool>.Shared.Return(onStack);
        }
    }

    private readonly int Ordinal(int row) => _document.Table<SankeyNodeData>().Items[_document.Row(row).Payload].Ordinal;
}
