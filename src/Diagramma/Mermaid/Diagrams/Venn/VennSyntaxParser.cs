using Diagramma.Text;

namespace Diagramma.Mermaid.Diagrams.Venn;

/// <summary>
/// Venn parser: Mermaid 13's venn lexer (<c>diagram-venn/src/parser/lexer.ts</c>) over the <see cref="JisonText"/> view, and its
/// grammar (<c>venn.ebnf</c>):
/// <code>
/// diagram   = { NEWLINE } VENN { NEWLINE | statement } EOF
/// statement = TITLE | SET id tail | UNION ids tail | TEXT ids textId | INDENT_TEXT textId | STYLE ids field { COMMA field }
/// tail      = [ label ] [ COLON NUMERIC ]
/// textId    = NUMERIC | id [ label ]
/// field     = IDENTIFIER COLON ( STRING | valueToken { valueToken } )
/// </code>
/// Keywords match without regard to case. Statements need no separator; quoted ids and labels may span lines. A <c>union</c>
/// names two or more sets declared before it. A malformed statement reports one diagnostic, and parsing resumes at the next
/// statement keyword or line break.
/// </summary>
internal ref struct VennSyntaxParser {
    private enum Kind : byte {
        Title, Venn, Set, Union, Text, Style, IndentText, QuotedLabel, Label, Numeric, HexColor, RgbColor, RgbaColor, Identifier, String,
        Comma, Colon, Newline, Eof, Error,
    }

    private readonly record struct Token(Kind Kind, int Start, int End);

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private readonly JisonText _jison;
    private readonly ReadOnlySpan<char> _text;
    private readonly int _n;
    private int _p;
    /// <summary>At a line start (the lexer's <c>bol</c> state).</summary>
    private bool _bol;
    /// <summary>A <c>set</c> or <c>union</c> was lexed and no line has started unindented since.</summary>
    private bool _indent;
    /// <summary>A token other than a line break was lexed: a bare <c>venn</c> is then an id.</summary>
    private bool _started;
    private Token _token;
    /// <summary>Tokens consumed by the current statement.</summary>
    private int _consumed;
    /// <summary>The end of the last token consumed.</summary>
    private int _last;
    private int _diagram;
    /// <summary>The set or union an indented text belongs to, or -1.</summary>
    private int _area;
    private bool _headerSeen;
    /// <summary>The last searches for a <c>"</c> and for the end of a label, so that text without one is searched once.</summary>
    private (int From, int Found) _quote = (0, -1), _labelStop = (0, -1);

    private VennSyntaxParser(MermaidDocument document, JisonText jison) {
        _source = document.SourceText;
        _document = document;
        _jison = jison;
        _text = jison.Text.AsSpan(0, jison.Length);
        _n = jison.Length;
        _diagram = _area = -1;
    }

    internal static void Parse(MermaidDocument document) {
        JisonText jison = JisonText.Build(document, v12Directives: false);
        var parser = new VennSyntaxParser(document, jison);
        try {
            parser.Run();
        }
        finally {
            jison.Release();
        }
    }

    /// <summary>Mermaid 13's detector: <c>venn-beta</c>, or <c>venn</c> not followed by a word character or <c>-</c>.</summary>
    internal static bool IsHeader(ReadOnlySpan<char> header) =>
        header.StartsWith("venn-beta", StringComparison.Ordinal)
        || header.StartsWith("venn", StringComparison.Ordinal) && (header.Length == 4 || !IsWord(header[4]) && header[4] != '-');

    private readonly int Add<T>(SyntaxKind kind, SourceSpan span, int parent, in T data) where T : struct =>
        _document.AddRow(kind, span, parent, _document.Table<T>().Items.Add(data));

    private readonly SourceSpan Span(int start, int end) => _jison.Span(start, end, _source.Length);

    // ----- lexer ------------------------------------------------------------------------------------------------------------

    private static bool IsWord(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';

    private static bool IsBlank(char c) => c is ' ' or '\t';

    private static bool IsTitleStop(char c) => c is '#' or '\n' or ';';

    private static bool IsRgbDigit(char c) => char.IsAsciiDigit(c) || c == '.';

    private readonly char At(int i) => i < _n ? _text[i] : '\0';

    private readonly int Blanks(int i) {
        while (i < _n && IsBlank(_text[i]))
            i++;
        return i;
    }

    private readonly int Spaces(int i) {
        while (i < _n && JavaScriptWhitespace.IsSpace(_text[i]))
            i++;
        return i;
    }

    private readonly int Digits(int i) {
        while (i < _n && char.IsAsciiDigit(_text[i]))
            i++;
        return i;
    }

    private readonly int Fraction(int i) => At(i) == '.' && char.IsAsciiDigit(At(i + 1)) ? Digits(i + 2) : i;

    private readonly int LineEnd(int i) {
        int e = _text[i.._n].IndexOf('\n');
        return e < 0 ? _n : i + e;
    }

    private readonly bool Literal(ReadOnlySpan<char> word, int q) =>
        q + word.Length <= _n && _text.Slice(q, word.Length).Equals(word, StringComparison.OrdinalIgnoreCase);

    private readonly bool Keyword(ReadOnlySpan<char> word, int q) => Literal(word, q) && !IsWord(At(q + word.Length));

    private Token Lex() {
        while (true) {
            if (_p >= _n)
                return new(Kind.Eof, _n, _n);
            char c = _text[_p], d = At(_p + 1);
            // `%%(?!{)` and `[^}]%%`: a comment to the line end, the character before it included.
            if (c == '%' && d == '%' && At(_p + 2) != '{' || c != '}' && d == '%' && At(_p + 2) == '%') {
                _p = LineEnd(_p + 1);
                continue;
            }
            if (_bol) {
                if (IsBlank(c)) {
                    int b = Blanks(_p);
                    if (_indent && Keyword("text", b)) {
                        (_bol, _p) = (false, b + 4);
                        return new(Kind.IndentText, b, b + 4);
                    }
                    _p = b;
                    continue;
                }
                if (c != '\n') {
                    (_indent, _bol) = (false, false);
                    continue;
                }
            }
            if (c == '\n') {
                int e = _p + 1;
                while (At(e) == '\n')
                    e++;
                var line = new Token(Kind.Newline, _p, e);
                (_p, _bol) = (e, true);
                return line;
            }
            if (c == '%' && d == '%') {
                _p = LineEnd(_p + 2);
                continue;
            }
            if (IsBlank(c)) {
                _p = Blanks(_p);
                continue;
            }
            Token token = Word(c);
            if (token.End == token.Start)
                token = Punctuation(c);
            if (token.End == token.Start)
                token = new(Kind.Error, _p, _p + (char.IsHighSurrogate(c) && char.IsLowSurrogate(d) ? 2 : 1));
            (_p, _started) = (token.End, true);
            return token;
        }
    }

    private readonly Token At(Kind kind, int length) => new(kind, _p, _p + length);

    private Token Word(char c) {
        int p = _p;
        char lower = char.ToLowerInvariant(c);
        if (lower == 't' && Literal("title", p) && JavaScriptWhitespace.IsSpace(At(p + 5)) && p + 6 < _n && !IsTitleStop(_text[p + 6])) {
            int e = p + 7;
            while (e < _n && !IsTitleStop(_text[e]))
                e++;
            return new(Kind.Title, p, e);
        }
        if (lower == 'v') {
            if (Keyword("venn-beta", p))
                return At(Kind.Venn, 9);
            if (!_started && Keyword("venn", p) && At(p + 4) != '-')
                return At(Kind.Venn, 4);
        }
        if (lower == 's' && Keyword("set", p)) {
            _indent = true;
            return At(Kind.Set, 3);
        }
        if (lower == 'u' && Keyword("union", p)) {
            _indent = true;
            return At(Kind.Union, 5);
        }
        if (lower == 't' && Keyword("text", p))
            return At(Kind.Text, 4);
        if (lower == 's' && Keyword("style", p))
            return At(Kind.Style, 5);
        if (c == '[')
            return Label();
        int number = Numeric(c);
        if (number > p)
            return new(Kind.Numeric, p, number);
        if (c == '#')
            return Hex();
        if (lower == 'r' && Rgb() is var rgb && rgb.End > rgb.Start)
            return rgb;
        if (char.IsAsciiLetter(c) || c == '_') {
            int e = p + 1;
            while (e < _n && (IsWord(_text[e]) || _text[e] == '-'))
                e++;
            return new(Kind.Identifier, p, e);
        }
        return default;
    }

    /// <summary><c>["…"]</c> as written, or <c>[…]</c> up to the first <c>]</c> or <c>"</c>, over line breaks.</summary>
    private Token Label() {
        int p = _p;
        if (At(p + 1) == '"') {
            int q = Quote(p + 2);
            return q < _n && At(q + 1) == ']' ? new(Kind.QuotedLabel, p, q + 2) : default;
        }
        if (p + 1 < _labelStop.From || p + 1 > _labelStop.Found) {
            int stop = _text[(p + 1).._n].IndexOfAny(']', '"');
            _labelStop = (p + 1, stop < 0 ? _n : p + 1 + stop);
        }
        int e = _labelStop.Found;
        return e > p + 1 && At(e) == ']' ? new(Kind.Label, p, e + 1) : default;
    }

    /// <summary>The next <c>"</c> from <paramref name="at"/>, or the end of the text.</summary>
    private int Quote(int at) {
        if (at < _quote.From || at > _quote.Found) {
            int quote = _text[at.._n].IndexOf('"');
            _quote = (at, quote < 0 ? _n : at + quote);
        }
        return _quote.Found;
    }

    private readonly int Numeric(char c) {
        int start = c is '+' or '-' ? _p + 1 : _p;
        if (char.IsAsciiDigit(At(start)))
            return Fraction(Digits(start));
        int e = Fraction(start);
        return e > start ? e : _p;
    }

    private readonly Token Hex() {
        int e = _p + 1;
        while (e < _p + 9 && char.IsAsciiHexDigit(At(e)))
            e++;
        return e < _p + 4 ? default : new(Kind.HexColor, _p, e);
    }

    private readonly Token Rgb() {
        bool four = Literal("rgba(", _p);
        if (!four && !Literal("rgb(", _p))
            return default;
        int e = four ? Numbers(_p + 5, 4) : Numbers(_p + 4, 3);
        return e < 0 ? default : new(four ? Kind.RgbaColor : Kind.RgbColor, _p, e);
    }

    private readonly int Numbers(int q, int count) {
        for (int k = 0; k < count; k++) {
            q = Spaces(q);
            if (!IsRgbDigit(At(q)))
                return -1;
            while (IsRgbDigit(At(q)))
                q++;
            q = Spaces(q);
            if (At(q) != (k == count - 1 ? ')' : ','))
                return -1;
            q++;
        }
        return q;
    }

    private Token Punctuation(char c) {
        if (c == '"') {
            int q = Quote(_p + 1);
            return q == _n ? default : new(Kind.String, _p, q + 1);
        }
        return c switch {
            ',' => At(Kind.Comma, 1),
            ':' => At(Kind.Colon, 1),
            _ => default,
        };
    }

    private void Advance() {
        _last = _token.End;
        _token = Lex();
        _consumed++;
    }

    // ----- grammar ----------------------------------------------------------------------------------------------------------

    private readonly bool IsId => _token.Kind is Kind.Identifier or Kind.String;

    private readonly bool IsBoundary => _token.Kind is Kind.Title or Kind.Set or Kind.Union or Kind.Text or Kind.IndentText or Kind.Style or Kind.Newline or Kind.Eof;

    /// <summary>Reports the statement's error at the current token, and returns false.</summary>
    private readonly bool Fail(DiagnosticCode code) {
        if (_token.Kind == Kind.Error)
            code = _text[_token.Start] switch { '"' => DiagnosticCode.UnterminatedString, '[' => DiagnosticCode.UnbalancedBracket, _ => DiagnosticCode.UnexpectedToken };
        _document.Error(Span(_token.Start, _token.End), code);
        return false;
    }

    private void Run() {
        Advance();
        while (_token.Kind == Kind.Newline)
            Advance();
        _diagram = _document.AddRow(SyntaxKind.VennDiagram, SourceSpan.FromBounds(Span(_token.Start, _token.Start).Start, _source.Length), 0, -1);
        _consumed = 0;
        if (_token.Kind == Kind.Venn) {
            _headerSeen = true;
            Advance();
        }
        else if (!Fail(DiagnosticCode.ExpectedHeader))
            Recover();
        bool afterSet = false;
        while (_token.Kind != Kind.Eof) {
            Kind kind = _token.Kind;
            if (kind == Kind.Newline) {
                afterSet = false;
                Advance();
                continue;
            }
            if (kind == Kind.Venn && !_headerSeen) {
                _headerSeen = true;
                Advance();
                continue;
            }
            _consumed = 0;
            bool done = kind switch {
                Kind.Title => Title(),
                Kind.Set => Set(),
                Kind.Union => Union(),
                Kind.Text => Text(),
                Kind.IndentText => IndentedText(),
                Kind.Style => Style(),
                _ => Fail(afterSet && (kind == Kind.Comma || IsId) ? DiagnosticCode.InvalidIdentifier : DiagnosticCode.UnexpectedToken),
            };
            afterSet = done && kind == Kind.Set;
            if (!done)
                Recover();
        }
    }

    /// <summary>Skips to the next statement keyword or line break, past at least one token unless the statement consumed some.</summary>
    private void Recover() {
        if (_consumed == 0 || !IsBoundary)
            Advance();
        while (!IsBoundary)
            Advance();
    }

    private bool Title() {
        Add(SyntaxKind.Title, Span(_token.Start, _token.End), _diagram, new PreambleData { Value = Trimmed(_token.Start + 6, _token.End) });
        Advance();
        return true;
    }

    private readonly SourceSpan Trimmed(int start, int end) {
        SourceSpan span = Span(start, end);
        return SourceLines.Trim(_source, span.Start, span.End);
    }

    private bool Set() {
        int start = _token.Start;
        Advance();
        if (!IsId)
            return Fail(DiagnosticCode.InvalidIdentifier);
        int row = Add(SyntaxKind.VennArea, default, _diagram, new VennAreaData());
        SourceSpan name = Member(row);
        if (!Tail(row, start))
            return false;
        if (_document.FindId(_document.Text(name)) < 0)
            _document.AddId(name, row);
        _area = row;
        return true;
    }

    private bool Union() {
        int start = _token.Start;
        Advance();
        int row = Add(SyntaxKind.VennArea, default, _diagram, new VennAreaData { Union = true });
        if (!Ids(row, DiagnosticCode.InvalidIdentifier) || !Tail(row, start))
            return false;
        _area = -1;
        int count = 0, unknown = -1;
        for (int member = _document.Row(row).FirstChild; member >= 0; member = _document.Row(member).NextSibling, count++) {
            if (unknown < 0 && _document.FindId(_document.Text(_document.Row(member).Span)) < 0)
                unknown = member;
        }
        if (count < 2)
            _document.Error(_document.Row(row).Span, DiagnosticCode.InvalidIdentifier);
        else if (unknown >= 0)
            _document.Error(_document.Row(unknown).Span, DiagnosticCode.InvalidIdentifier);
        else
            _area = row;
        return true;
    }

    /// <summary><c>[ label ] [ COLON NUMERIC ]</c> of an area, which then spans from <paramref name="start"/>.</summary>
    private bool Tail(int row, int start) {
        int payload = _document.Row(row).Payload;
        if (Label(out SourceSpan label, out TextForm form, out bool hasLabel)) {
            ref VennAreaData data = ref _document.Table<VennAreaData>().Items[payload];
            (data.Label, data.LabelForm, data.HasLabel) = (label, form, hasLabel);
        }
        if (_token.Kind == Kind.Colon) {
            Advance();
            if (_token.Kind != Kind.Numeric)
                return Fail(DiagnosticCode.InvalidValue);
            ref VennAreaData data = ref _document.Table<VennAreaData>().Items[payload];
            // Read from the lexed text: a directive inside the number (`9%%{x}%%9`) is not part of it, as Mermaid removes
            // directives before it lexes. A number that still does not parse is NaN, laid out as 0 with a warning.
            (data.Size, data.HasSize) = (Span(_token.Start, _token.End), true);
            data.SizeValue = double.TryParse(_text[_token.Start.._token.End], NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : double.NaN;
            Advance();
        }
        _document.Row(row).Span = Span(start, _last);
        return true;
    }

    /// <summary>An optional label: its text without brackets and quotes, trimmed when unquoted.</summary>
    private bool Label(out SourceSpan label, out TextForm form, out bool hasLabel) {
        (label, form, hasLabel) = (default, TextForm.Plain, false);
        if (_token.Kind is not (Kind.QuotedLabel or Kind.Label))
            return false;
        if (_token.Kind == Kind.QuotedLabel)
            (label, form) = (Span(_token.Start + 2, _token.End - 2), TextForm.Quoted);
        else
            label = Trimmed(_token.Start + 1, _token.End - 1);
        hasLabel = !label.IsEmpty;
        Advance();
        return true;
    }

    private bool Text() {
        int start = _token.Start;
        Advance();
        int row = Add(SyntaxKind.VennText, default, _diagram, new VennTextData { Owner = -1 });
        return Ids(row, DiagnosticCode.InvalidItem) && TextTail(row, start);
    }

    private bool IndentedText() {
        int start = _token.Start;
        Advance();
        int row = Add(SyntaxKind.VennText, default, _diagram, new VennTextData { Owner = _area });
        return TextTail(row, start);
    }

    /// <summary><c>NUMERIC | id [ label ]</c>: the text's id and label.</summary>
    private bool TextTail(int row, int start) {
        var data = new VennTextData { Owner = _document.Table<VennTextData>().Items[_document.Row(row).Payload].Owner };
        if (_token.Kind == Kind.Numeric) {
            data.Id = Span(_token.Start, _token.End);
            Advance();
        }
        else if (IsId) {
            (data.Id, data.IdForm) = Name();
            Advance();
            Label(out data.Label, out data.LabelForm, out data.HasLabel);
        }
        else {
            return Fail(DiagnosticCode.InvalidItem);
        }
        _document.Table<VennTextData>().Items[_document.Row(row).Payload] = data;
        _document.Row(row).Span = Span(start, _last);
        return true;
    }

    private bool Style() {
        int start = _token.Start;
        Advance();
        int row = _document.AddRow(SyntaxKind.VennStyle, default, _diagram, -1);
        if (!Ids(row, DiagnosticCode.InvalidIdentifier))
            return false;
        while (true) {
            if (!Field(row))
                return false;
            if (_token.Kind != Kind.Comma)
                break;
            Advance();
        }
        _document.Row(row).Span = Span(start, _last);
        return true;
    }

    /// <summary><c>IDENTIFIER COLON ( STRING | valueToken { valueToken } )</c>: a declaration under <paramref name="row"/>.</summary>
    private bool Field(int row) {
        if (_token.Kind != Kind.Identifier)
            return Fail(DiagnosticCode.InvalidStyle);
        int start = _token.Start;
        Advance();
        if (_token.Kind != Kind.Colon)
            return Fail(DiagnosticCode.InvalidStyle);
        Advance();
        int end;
        if (_token.Kind == Kind.String) {
            end = _token.End;
            Advance();
        }
        else if (_token.Kind is Kind.Identifier or Kind.Numeric or Kind.HexColor or Kind.RgbColor or Kind.RgbaColor) {
            do {
                end = _token.End;
                Advance();
            } while (_token.Kind is Kind.Identifier or Kind.Numeric or Kind.HexColor or Kind.RgbColor or Kind.RgbaColor);
        }
        else {
            return Fail(DiagnosticCode.InvalidStyle);
        }
        StyleStatements.Declaration(_document, Span(start, end), row);
        return true;
    }

    /// <summary><c>id { COMMA id }</c>: member rows under <paramref name="row"/>.</summary>
    private bool Ids(int row, DiagnosticCode code) {
        while (true) {
            if (!IsId)
                return Fail(code);
            Member(row);
            if (_token.Kind != Kind.Comma)
                return true;
            Advance();
        }
    }

    /// <summary>The current id as a member row under <paramref name="row"/>; returns its name.</summary>
    private SourceSpan Member(int row) {
        (SourceSpan name, TextForm form) = Name();
        Add(SyntaxKind.VennMember, name, row, new VennMemberData { Name = name, Form = form });
        Advance();
        return name;
    }

    /// <summary>The current id's text: a quoted one without its quotes.</summary>
    private readonly (SourceSpan Name, TextForm Form) Name() => _token.Kind == Kind.String
        ? (Span(_token.Start + 1, _token.End - 1), TextForm.Quoted)
        : (Span(_token.Start, _token.End), TextForm.Plain);
}
