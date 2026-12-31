namespace Diagramma.Mermaid.Diagrams.Treemap;

/// <summary>
/// Token parser for treemaps, following Mermaid 13's grammar (v12's <c>treemap.langium</c>):
/// <c>treemap (title | accTitle | accDescr | Row)*</c>, where a row is <c>INDENTATION? (Item | CLASS_DEF)</c>, a section is
/// <c>"name" (:::class)?</c> and a leaf is <c>"name" INDENTATION? (: | ,) INDENTATION? value (:::class)?</c>. Line breaks end
/// nothing: rows may share a line and a leaf may run over lines. Every blank run is an INDENTATION token, so the blanks before a
/// name are its indent wherever they are, even at the end of the line before. Rows nest by indent; only sections take children,
/// so a row indented under a leaf joins the leaf's parent. A malformed statement reports one diagnostic and parsing resumes at
/// the next token that starts a line. The section stack is a pooled side table, so nothing allocates once the document's
/// tables are warm.
/// </summary>
internal ref struct TreemapSyntaxParser {
    private enum Kind : byte {
        End,
        Keyword,
        Title,
        AccTitle,
        AccDescr,
        ClassDef,
        StyleSeparator,
        Separator,
        Comma,
        Indentation,
        Id,
        Number,
        String,
        Unknown,
    }

    /// <summary>A token; <c>StartsLine</c> is whether a line break comes between the token before and this one.</summary>
    private readonly record struct Token(Kind Kind, int Start, int End, bool StartsLine) {
        public int Length => End - Start;
    }

    /// <summary>An open section on the indentation stack.</summary>
    private struct Level {
        public int Indent;
        public int Row;
    }

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private int _diagram;
    private int _items;
    private int _at;
    private int _unclosed; // the first `accDescr {` without a `}`
    /// <summary>The white space <see cref="Trivia"/> read last at a line start: where it was read from, and its end.</summary>
    private int _blankStart, _blankEnd = -1;

    private TreemapSyntaxParser(MermaidDocument document) {
        _source = document.SourceText;
        _document = document;
        _diagram = -1;
    }

    internal static void Parse(MermaidDocument document) {
        var parser = new TreemapSyntaxParser(document);
        parser.Run();
    }

    private readonly int Add<T>(SyntaxKind kind, int start, int end, int parent, in T data) where T : struct {
        int payload = _document.Table<T>().Items.Add(data);
        return _document.AddRow(kind, SourceSpan.FromBounds(start, end), parent, payload);
    }

    private void Run() {
        _document.Table<Level>().Items.Clear();
        _at = _document.BodyStart;
        if (_at >= _source.Length) {
            _document.Error(default, DiagnosticCode.ExpectedHeader);
            return;
        }

        Header();
        bool afterRow = false;
        while (Lex() is var token && token.Kind != Kind.End) {
            bool row = false;
            switch (token.Kind) {
                case Kind.Title: {
                    int textStart = _source[token.Start..token.End].IndexOf("title") + token.Start + 5;
                    SourceSpan text = SourceLines.Trim(_source, Math.Min(textStart + 1, token.End), token.End);
                    Add(SyntaxKind.Title, SourceLines.Trim(_source, token.Start, token.End).Start, token.End, _diagram, new PreambleData { Value = text });
                    break;
                }
                case Kind.AccTitle or Kind.AccDescr: {
                    int start = LangiumTokens.Blanks(_source, token.Start);
                    LangiumTokens.AddAccessible(_document, token.Kind == Kind.AccTitle ? LangiumText.AccTitle : LangiumText.AccDescr, start, token.End);
                    break;
                }
                default:
                    Row(token, afterRow);
                    row = true;
                    break;
            }

            afterRow = row;
        }
        _document.Table<Level>().Items.Clear();
    }

    /// <summary><c>treemap</c> or <c>treemap-beta</c>, a prefix: what follows it is the next token.</summary>
    private void Header() {
        int start = _at;
        ReadOnlySpan<char> rest = _source[start..];
        int length = rest.StartsWith("treemap-beta") ? 12 : rest.StartsWith("treemap") ? 7 : 0;
        if (length == 0) {
            int word = start;
            while (word < _source.Length && !char.IsWhiteSpace(_source[word]))
                word++;
            _diagram = Add(SyntaxKind.TreemapDiagram, start, _source.Length, 0, new TreemapDiagramData { Keyword = SourceSpan.FromBounds(start, word) });
            _document.Error(SourceSpan.FromBounds(start, LangiumTokens.LineEnd(_source, start)), DiagnosticCode.ExpectedHeader);
            _at = LangiumTokens.LineEnd(_source, start);
            return;
        }

        _diagram = Add(SyntaxKind.TreemapDiagram, start, _source.Length, 0, new TreemapDiagramData { Keyword = new SourceSpan(start, length) });
        _at = start + length;
    }

    /// <summary><c>INDENTATION? (Item | CLASS_DEF)</c>, from its first token.</summary>
    private void Row(Token first, bool afterRow) {
        int indent = 0;
        Token head = first;
        if (first.Kind == Kind.Indentation) {
            indent = first.Length;
            head = Lex();
        }

        // Line breaks end nothing, so a second row on a line is a row of its own: Mermaid warns of it once the row is read.
        bool sameLine = afterRow && !first.StartsLine;

        if (head.Kind == Kind.ClassDef) {
            SameLine(sameLine, head);
            ClassDef(head);
            return;
        }

        // A blank with no row after it on its line (at the end of a line, before a comment or alone): Mermaid's
        // STRAY_BLANK, at the blank rather than at the token on the next line.
        if (head.Kind != Kind.String && first.Kind == Kind.Indentation && (head.StartsLine || head.Kind == Kind.End)) {
            _document.Error(SourceSpan.FromBounds(first.Start, first.End), DiagnosticCode.InvalidItem);
            Resume(first, head);
            return;
        }

        if (head.Kind != Kind.String) {
            // A `classDef` read as a name (its class name did not fit) fails at the token after it.
            bool classDef = head.Kind == Kind.Id && _source[head.Start..head.End] is "classDef";
            Token bad = head;
            if (classDef && (bad = Lex()).Kind == Kind.Indentation)
                bad = Lex();
            Fail(first, bad, head.Kind switch {
                Kind.Keyword => DiagnosticCode.UnexpectedToken,
                _ when classDef => DiagnosticCode.InvalidStyle,
                _ => DiagnosticCode.InvalidItem,
            }, at: classDef && bad.StartsLine ? head.End : -1); // a line break did not fit: at the line's end
            return;
        }

        var data = new TreemapItemData { Label = SourceSpan.FromBounds(head.Start + 1, head.End - 1), Indent = indent };
        int end = head.End;
        int saved = _at;
        Token next = Lex();
        bool blank = next.Kind == Kind.Indentation;
        if (blank)
            next = Lex();
        if (next.Kind is Kind.Separator or Kind.Comma) {
            Token value = Lex();
            if (value.Kind == Kind.Indentation)
                value = Lex();
            if (value.Kind != Kind.Number) {
                Fail(first, value, DiagnosticCode.InvalidValue);
                return;
            }

            data.Value = SourceSpan.FromBounds(value.Start, value.End);
            data.Number = Value(_source[value.Start..value.End], out bool plain);
            data.HasValue = true;
            if (!plain)
                _document.Report(DiagnosticSeverity.Warning, data.Value, DiagnosticCode.InvalidValue);
            end = value.End;
            saved = _at;
            next = Lex();
            blank = next.Kind == Kind.Indentation;
            if (blank)
                next = Lex();
        }

        // Mermaid's grammar has no blank before `:::`: `"A" :::c` is an error, not a class.
        if (next.Kind == Kind.StyleSeparator && blank) {
            Fail(first, next, DiagnosticCode.UnexpectedToken);
            return;
        }

        if (next.Kind == Kind.StyleSeparator) {
            Token name = Lex();
            if (name.Kind != Kind.Id) {
                Fail(first, name, DiagnosticCode.InvalidIdentifier);
                return;
            }

            data.Class = SourceSpan.FromBounds(name.Start, name.End);
            end = name.End;
        }
        else {
            _at = saved;
        }

        SameLine(sameLine, head);
        AddItem(ref data, head.Start, end);
    }

    private readonly void SameLine(bool sameLine, Token head) {
        if (sameLine)
            _document.Report(DiagnosticSeverity.Warning, SourceSpan.FromBounds(head.Start, head.End), DiagnosticCode.StatementsOnOneLine);
    }

    /// <summary>Places an item under the nearest open section indented less than it (Mermaid's <c>buildHierarchy</c>).</summary>
    private void AddItem(ref TreemapItemData data, int start, int end) {
        ref PooledBuffer<Level> levels = ref _document.Table<Level>().Items;
        while (levels.Count > 0 && levels[levels.Count - 1].Indent >= data.Indent)
            levels.RemoveLast();
        int parent = levels.Count == 0 ? _diagram : levels[levels.Count - 1].Row;
        data.Ordinal = _items++;
        data.ParentOrdinal = parent == _diagram ? -1 : _document.Table<TreemapItemData>().Items[_document.Row(parent).Payload].Ordinal;
        int row = Add(SyntaxKind.TreemapItem, start, end, parent, data);
        if (!data.HasValue)
            levels.Add(new Level { Indent = data.Indent, Row = row });
        for (int ancestor = parent; ancestor != _diagram; ancestor = _document.Row(ancestor).Parent) {
            ref SyntaxRow item = ref _document.Row(ancestor);
            item.Span = SourceSpan.FromBounds(item.Span.Start, Math.Max(item.Span.End, end));
        }
    }

    /// <summary><c>classDef name styles;</c>, read from the token <see cref="ClassDefEnd"/> matched.</summary>
    private readonly void ClassDef(Token token) {
        int name = LangiumTokens.Spaces(_source, token.Start + 8);
        int nameEnd = name;
        while (nameEnd < token.End && LangiumTokens.IsWord(_source[nameEnd]))
            nameEnd++;
        int styles = LangiumTokens.Spaces(_source, nameEnd);
        int stylesEnd = token.End > styles && _source[token.End - 1] == ';' ? token.End - 1 : token.End;
        if (styles > stylesEnd)
            styles = stylesEnd;
        SourceSpan value = SourceLines.Trim(_source, styles, stylesEnd);
        StyleStatements.ClassDef(_document, token.Start, token.End, SourceSpan.FromBounds(name, nameEnd), value, _diagram);
        // With no styles on its line, Mermaid's lexer takes the next line as them.
        if (!value.IsEmpty && _source[nameEnd..value.Start].ContainsAny('\n', '\r'))
            _document.Report(DiagnosticSeverity.Warning, SourceSpan.FromBounds(token.Start, token.End), DiagnosticCode.InvalidStyle);
    }

    /// <summary>
    /// A value as Mermaid reads it: <c>parseFloat</c> with every comma removed (<c>1_000</c> is 1, <c>1.2.3</c> is 1.2, <c>.</c> is
    /// NaN). <paramref name="plain"/> is whether that reads it as written: digits, <c>,</c> only between groups of three or at the
    /// end, and at most one <c>.</c>.
    /// </summary>
    private static double Value(ReadOnlySpan<char> text, out bool plain) {
        plain = Plain(text);
        char[]? rented = null;
        Buffer256<char> digitBuffer = default;
        Span<char> digits = text.Length <= 256 ? digitBuffer : (rented = ArrayPool<char>.Shared.Rent(text.Length));
        int length = 0;
        bool dot = false;
        bool any = false;
        foreach (char c in text) {
            if (c == ',')
                continue;
            if (c == '.' && !dot) {
                dot = true;
            }
            else if (char.IsAsciiDigit(c)) {
                any = true;
            }
            else {
                break;
            }
            digits[length++] = c;
        }

        double number = any ? double.Parse(digits[..length], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture) : double.NaN;
        if (rented is not null)
            ArrayPool<char>.Shared.Return(rented);
        return number;
    }

    private static bool Plain(ReadOnlySpan<char> text) {
        int i = 0;
        int digits = 0;
        int group = -1;
        for (; i < text.Length; i++) {
            char c = text[i];
            if (char.IsAsciiDigit(c)) {
                digits++;
                if (group >= 0)
                    group++;
                continue;
            }
            if (c != ',')
                break;
            if (digits == 0 || (group < 0 ? digits > 3 : group != 3))
                return false;
            group = 0;
        }

        if (group == 0 && i == text.Length)
            return digits > 0;
        if (group is >= 0 and not 3)
            return false;
        if (i < text.Length && text[i] == '.') {
            int decimals = text[++i..].IndexOfAnyExcept(MermaidText.Digits);
            decimals = decimals < 0 ? text.Length - i : decimals;
            i += decimals;
            if (digits + decimals == 0)
                return false;
        }
        else if (digits == 0) {
            return false;
        }
        return i == text.Length;
    }

    /// <summary>
    /// Reports a malformed statement from the token that did not fit to the line's end, as Mermaid does, and resumes at the next
    /// token that starts a line: the line of the token that did not fit when only blanks come before it there and the statement
    /// began before that line. <paramref name="at"/>, when set, is where the error is reported instead.
    /// </summary>
    private void Fail(Token first, Token bad, DiagnosticCode code, int at = -1) {
        int start = at >= 0 ? at : bad.Start;
        if (first.Kind == Kind.Indentation && start == first.Start)
            start = Math.Min(first.End, bad.Start);
        int lineEnd = LangiumTokens.LineEnd(_source, start);
        _document.Error(SourceSpan.FromBounds(start, Math.Max(Math.Min(bad.End, _source.Length), SourceLines.Trim(_source, start, lineEnd).End)), code);
        Resume(first, bad);
    }

    /// <summary>Recovers after an error at <paramref name="bad"/>: at its line when it starts one, else after its line.</summary>
    private void Resume(Token first, Token bad) {
        int lineStart = bad.Start;
        while (lineStart > 0 && _source[lineStart - 1] is ' ' or '\t')
            lineStart--;
        bool ownLine = lineStart > first.Start && (lineStart == 0 || _source[lineStart - 1] is '\n' or '\r');
        _at = ownLine && bad.Kind != Kind.End ? lineStart : LangiumTokens.LineEnd(_source, Math.Max(bad.Start, bad.End - 1));
    }

    // ----- lexer: ACC_DESCR, ACC_TITLE, TITLE, TREEMAP_KEYWORD, CLASS_DEF, `:::`, `:`, `,`, INDENTATION, ID2, NUMBER2, STRING2 -----

    private Token Lex() {
        bool startsLine = Trivia();
        int p = _at;
        if (p >= _source.Length)
            return Take(Kind.End, p, p, startsLine);
        char c = _source[p];
        switch (c) {
            case '"' or '\'':
                return LangiumTokens.StringEnd(_source, p, escapes: false) is var close and >= 0
                    ? Take(Kind.String, p, close, startsLine)
                    : Take(Kind.Unknown, p, p + 1, startsLine);
            case ' ' or '\t': {
                int blanks = LangiumTokens.Blanks(_source, p);
                if (blanks < _source.Length && _source[blanks] is 'a' or 't' && LangiumTokens.Accessibility(_source, blanks, out LangiumText text, ref _unclosed) is var end and >= 0)
                    return Take(Text(text), p, end, startsLine);
                return Take(Kind.Indentation, p, blanks, startsLine);
            }
            case ':':
                return _source[p..].StartsWith(":::") ? Take(Kind.StyleSeparator, p, p + 3, startsLine) : Take(Kind.Separator, p, p + 1, startsLine);
            case ',':
                return Take(Kind.Comma, p, p + 1, startsLine);
            case '.' or (>= '0' and <= '9'): {
                int end = p + 1;
                while (end < _source.Length && _source[end] is '_' or '.' or ',' or (>= '0' and <= '9'))
                    end++;
                return Take(Kind.Number, p, end, startsLine);
            }
            case '_' or (>= 'a' and <= 'z') or (>= 'A' and <= 'Z'): {
                if (c is 'a' or 't' && LangiumTokens.Accessibility(_source, p, out LangiumText text, ref _unclosed) is var accessible and >= 0)
                    return Take(Text(text), p, accessible, startsLine);
                if (_source[p..].StartsWith("treemap"))
                    return Take(Kind.Keyword, p, p + (_source[p..].StartsWith("treemap-beta") ? 12 : 7), startsLine);
                if (_source[p..].StartsWith("classDef") && ClassDefEnd(p + 8) is var classDef and >= 0)
                    return Take(Kind.ClassDef, p, classDef, startsLine);
                int id = p + 1;
                while (id < _source.Length && LangiumTokens.IsWord(_source[id]))
                    id++;
                return Take(Kind.Id, p, id, startsLine);
            }
            default:
                return Take(Kind.Unknown, p, p + 1, startsLine);
        }

        static Kind Text(LangiumText text) {
            return text switch { LangiumText.Title => Kind.Title, LangiumText.AccTitle => Kind.AccTitle, _ => Kind.AccDescr };
        }
    }

    /// <summary>
    /// After <c>classDef</c>: <c>\s+([a-zA-Z_][a-zA-Z0-9_]+)(?:\s+([^;\r\n]*))?;?</c>. The name takes two characters or more, and
    /// the blanks after it may cross a line break, so a <c>classDef</c> with no styles on its line takes the next line. The end, or
    /// -1.
    /// </summary>
    private readonly int ClassDefEnd(int at) {
        int name = LangiumTokens.Spaces(_source, at);
        if (name == at || name + 1 >= _source.Length || _source[name] is not ('_' or (>= 'a' and <= 'z') or (>= 'A' and <= 'Z')) || !LangiumTokens.IsWord(_source[name + 1]))
            return -1;
        int end = name + 2;
        while (end < _source.Length && LangiumTokens.IsWord(_source[end]))
            end++;
        int styles = LangiumTokens.Spaces(_source, end);
        if (styles > end) {
            int stop = _source[styles..].IndexOfAny(';', '\n', '\r');
            end = stop < 0 ? _source.Length : styles + stop;
        }
        return end < _source.Length && _source[end] == ';' ? end + 1 : end;
    }

    /// <summary>
    /// Skips line breaks, <c>%%</c> comments and directives (recorded), and the comment lines Mermaid's preprocessing removes.
    /// Blanks are tokens. Returns whether a line break was crossed.
    /// </summary>
    private bool Trivia() {
        bool crossed = false;
        while (_at < _source.Length) {
            if (_at == 0 || _source[_at - 1] is '\n' or '\r') {
                if (_at < _blankStart || _at > _blankEnd)
                    (_blankStart, _blankEnd) = (_at, -1);
                if (LangiumTokens.CommentLine(_source, _at, ref _blankEnd) is var removed and >= 0) {
                    _at = removed;
                    crossed = true;
                    continue;
                }
            }

            char c = _source[_at];
            if (c is '\n' or '\r') {
                _at++;
                crossed = true;
                continue;
            }

            if (c == '%' && _at + 1 < _source.Length && _source[_at + 1] == '%') {
                int end = _at + 2 < _source.Length && _source[_at + 2] == '{' ? Preamble.InlineDirective(_document, _at) : -1;
                _at = end > _at ? end : LangiumTokens.LineEnd(_source, _at);
                continue;
            }

            break;
        }
        return crossed;
    }

    private Token Take(Kind kind, int start, int end, bool startsLine) {
        _at = end;
        return new(kind, start, end, startsLine);
    }
}
