namespace Diagramma.Mermaid.Diagrams.Radar;

/// <summary>
/// Token parser for radar charts, following Mermaid 13's lexer and grammar (v12's <c>radar.langium</c>): line breaks are tokens,
/// so statements may share a line (<c>radar-beta title Hi</c>, <c>axis A curve c{1}</c>) and a curve's values may span lines. A
/// statement is checked whole before any of its rows is added, so a malformed one reports one diagnostic, leaves nothing behind
/// and parsing resumes on the next line (past the <c>}</c> of a curve it was in). Curve keys are resolved against the axes in
/// layout, because axes may come later. Allocation-free once the document's tables are warm.
/// </summary>
internal ref struct RadarSyntaxParser {
    private enum Kind : byte {
        End,
        Newline,
        ShowLegend,
        Graticule,
        Curve,
        Ticks,
        Axis,
        Max,
        Min,
        Colon,
        Comma,
        LBracket,
        RBracket,
        LBrace,
        RBrace,
        GraticuleValue,
        Boolean,
        AccDescr,
        AccTitle,
        Title,
        Number,
        String,
        Id,
        Unknown,
    }

    private readonly record struct Token(Kind Kind, int Start, int End);

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private int _diagram;
    private int _at;
    private int _unclosed; // the first `accDescr {` without a `}`
    private Token _last;
    private bool _inBraces;

    private RadarSyntaxParser(MermaidDocument document) {
        _source = document.SourceText;
        _document = document;
        _diagram = -1;
    }

    internal static void Parse(MermaidDocument document) {
        var parser = new RadarSyntaxParser(document);
        parser.Run();
        if (parser._diagram >= 0)
            parser.Entries();
    }

    /// <summary>
    /// Mermaid 13's model check for curves with keyed entries (<c>{A: 1}</c>): every axis, wherever it is declared, needs an entry
    /// that names it (<c>RADAR_MISSING_ENTRY</c>), and there must be axes at all (<c>RADAR_NO_AXES</c>). One error per curve.
    /// </summary>
    private readonly void Entries() {
        int axes = 0;
        for (int row = _document.Row(_diagram).FirstChild; row >= 0; row = _document.Row(row).NextSibling) {
            if (_document.Row(row).Kind == SyntaxKind.RadarAxis)
                axes++;
        }
        // Per curve, its keys in a hash table: linear in the entries and axes, whatever their number.
        var keys = new PooledBuffer<SourceSpan>();
        var table = new SpanIdTable();
        try {
            ReadOnlySpan<char> source = _document.SourceText;
            for (int curve = _document.Row(_diagram).FirstChild; curve >= 0; curve = _document.Row(curve).NextSibling) {
                if (_document.Row(curve).Kind != SyntaxKind.RadarCurve)
                    continue;
                keys.Clear();
                table.Clear();
                for (int value = _document.Row(curve).FirstChild; value >= 0; value = _document.Row(value).NextSibling) {
                    if (_document.Row(value).Kind != SyntaxKind.RadarValue || Data<RadarValueData>(value) is not { Keyed: true } entry)
                        continue;
                    if (table.Find(source, entry.Key.Of(source), keys.Span) < 0)
                        table.Add(source, keys.Add(entry.Key), keys.Span);
                }
                if (keys.Count == 0)
                    continue;
                if (axes == 0) {
                    _document.Error(_document.Row(curve).Span, DiagnosticCode.InvalidAxis);
                    continue;
                }
                for (int axis = _document.Row(_diagram).FirstChild; axis >= 0; axis = _document.Row(axis).NextSibling) {
                    if (_document.Row(axis).Kind != SyntaxKind.RadarAxis || table.Find(source, Data<RadarIdentityData>(axis).Id.Of(source), keys.Span) >= 0)
                        continue;
                    _document.Error(_document.Row(curve).Span, DiagnosticCode.InvalidPoint);
                    break;
                }
            }
        }
        finally {
            keys.Release();
            table.Release();
        }
    }

    private readonly ref T Data<T>(int row) where T : struct => ref _document.Table<T>().Items[_document.Row(row).Payload];

    private readonly int Add<T>(SyntaxKind kind, int start, int end, int parent, in T data) where T : struct {
        int payload = _document.Table<T>().Items.Add(data);
        return _document.AddRow(kind, SourceSpan.FromBounds(start, end), parent, payload);
    }

    private void Run() {
        _at = _document.BodyStart;
        if (_at >= _source.Length) {
            _document.Error(default, DiagnosticCode.ExpectedHeader);
            return;
        }

        Header();
        while (true) {
            Token token = Lex();
            switch (token.Kind) {
                case Kind.End:
                    return;
                case Kind.Newline:
                    continue;
                case Kind.Title:
                    Title(token);
                    break;
                case Kind.AccTitle or Kind.AccDescr:
                    Accessibility(token);
                    break;
                case Kind.Axis:
                    List(token, curves: false);
                    break;
                case Kind.Curve:
                    List(token, curves: true);
                    break;
                case Kind.ShowLegend or Kind.Graticule or Kind.Ticks or Kind.Max or Kind.Min:
                    Options(token);
                    break;
                default:
                    Fail(token.Start, token.End, DiagnosticCode.UnexpectedToken);
                    break;
            }
        }
    }

    // ----- header: radar-beta, radar-beta:, radar-beta :, or radar at the start -----

    private void Header() {
        int start = _at;
        ReadOnlySpan<char> rest = _source[start..];
        int keyword = rest.StartsWith("radar-beta") ? 10 : rest.StartsWith("radar") ? 5 : 0;
        int after = start + keyword;
        char next = after < _source.Length ? _source[after] : ' ';
        bool colon = keyword > 0 && next == ':';
        if (keyword == 0 || !(colon || char.IsWhiteSpace(next) || _source[after..].StartsWith("%%"))) {
            int word = start;
            while (word < _source.Length && !char.IsWhiteSpace(_source[word]))
                word++;
            _diagram = Add(SyntaxKind.RadarDiagram, start, _source.Length, 0, new RadarDiagramData { Keyword = SourceSpan.FromBounds(start, word) });
            _document.Error(SourceSpan.FromBounds(start, LangiumTokens.LineEnd(_source, start)), DiagnosticCode.ExpectedHeader);
            _at = word;
            return;
        }

        _diagram = Add(SyntaxKind.RadarDiagram, start, _source.Length, 0, new RadarDiagramData { Keyword = SourceSpan.FromBounds(start, after) });
        _at = colon ? after + 1 : after;
        if (!colon) {
            int saved = _at;
            if (Lex().Kind != Kind.Colon)
                _at = saved;
        }
    }

    // ----- title, accTitle, accDescr: each ends its line -----

    private void Title(Token token) {
        // `title` alone, or `title` and a blank, then the text to `%%` or the line end.
        int textStart = token.Start + 5;
        SourceSpan text = SourceLines.Trim(_source, textStart, token.End);
        Add(SyntaxKind.Title, token.Start, Math.Max(textStart, text.End), _diagram, new PreambleData { Value = text });
        LineEnds(token.Start);
    }

    private void Accessibility(Token token) {
        LangiumTokens.AddAccessible(_document, token.Kind == Kind.AccTitle ? LangiumText.AccTitle : LangiumText.AccDescr, token.Start, token.End);
        LineEnds(token.Start);
    }

    /// <summary>A statement that must end its line (Mermaid's <c>EOL</c>).</summary>
    private void LineEnds(int statementStart) {
        int saved = _at;
        Token token = Lex();
        if (token.Kind is Kind.Newline or Kind.End) {
            _at = saved;
            return;
        }

        Fail(statementStart, token.End, DiagnosticCode.UnexpectedToken);
    }

    // ----- axis a, b["B"], …  and  curve c{1, 2}, d["D"]{a: 1, b 2}, … -----

    private void List(Token keyword, bool curves) {
        int begin = _at;
        DiagnosticCode problem = curves ? CurveList(add: false) : AxisList(add: false);
        if (problem != DiagnosticCode.None) {
            Fail(keyword.Start, _at, problem);
            return;
        }

        _at = begin;
        _ = curves ? CurveList(add: true) : AxisList(add: true);
    }

    private DiagnosticCode AxisList(bool add) {
        while (true) {
            if (!Identity(out RadarIdentityData identity, out int itemStart))
                return DiagnosticCode.InvalidIdentifier;
            if (add) {
                int row = Add(SyntaxKind.RadarAxis, itemStart, _at, _diagram, identity);
                if (_document.FindId(_document.Text(identity.Id)) < 0)
                    _document.AddId(identity.Id, row);
            }

            if (!Comma())
                return DiagnosticCode.None;
        }
    }

    private DiagnosticCode CurveList(bool add) {
        while (true) {
            if (!Identity(out RadarIdentityData identity, out int itemStart))
                return DiagnosticCode.InvalidIdentifier;
            if (Lex().Kind != Kind.LBrace)
                return DiagnosticCode.InvalidCurve;
            int row = -1;
            if (add) {
                row = Add(SyntaxKind.RadarCurve, itemStart, itemStart, _diagram, identity);
            }

            _inBraces = true;
            DiagnosticCode values = Entries(row);
            if (values != DiagnosticCode.None)
                return values;
            _inBraces = false;
            if (add)
                _document.Row(row).Span = SourceSpan.FromBounds(itemStart, _at);
            if (!Comma())
                return DiagnosticCode.None;
        }
    }

    /// <summary>
    /// <c>Entries</c>: all bare numbers or all <c>key[:] number</c>, comma-separated, with line breaks after <c>{</c>, after a
    /// comma and before <c>}</c>; consumes the <c>}</c>. With <paramref name="parent"/> &lt; 0 it only validates.
    /// </summary>
    private DiagnosticCode Entries(int parent) {
        Token token = SkipNewlines();
        bool keyed = token.Kind == Kind.Id;
        if (!keyed && token.Kind != Kind.Number)
            return DiagnosticCode.InvalidCurve;
        while (true) {
            var data = new RadarValueData();
            int fieldStart = token.Start;
            if (keyed) {
                if (token.Kind != Kind.Id)
                    return DiagnosticCode.InvalidCurve;
                data.Keyed = true;
                data.Key = SourceSpan.FromBounds(token.Start, token.End);
                token = Lex();
                if (token.Kind == Kind.Colon)
                    token = Lex();
            }

            if (token.Kind != Kind.Number)
                return DiagnosticCode.InvalidValue;
            data.Value = SourceSpan.FromBounds(token.Start, token.End);
            data.Number = double.Parse(_source[token.Start..token.End], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            if (parent >= 0)
                Add(SyntaxKind.RadarValue, fieldStart, token.End, parent, data);

            token = Lex();
            if (token.Kind == Kind.Newline) {
                token = SkipNewlines();
            }
            else if (token.Kind == Kind.Comma) {
                token = SkipNewlines();
                continue;
            }

            return token.Kind == Kind.RBrace ? DiagnosticCode.None : DiagnosticCode.InvalidCurve;
        }
    }

    /// <summary><c>id</c> with an optional <c>["label"]</c>.</summary>
    private bool Identity(out RadarIdentityData identity, out int start) {
        identity = default;
        Token id = Lex();
        start = id.Start;
        if (id.Kind != Kind.Id)
            return false;
        identity.Id = SourceSpan.FromBounds(id.Start, id.End);
        int saved = _at;
        if (Lex().Kind != Kind.LBracket) {
            _at = saved;
            return true;
        }

        _at = LangiumTokens.Trivia(_document, _at);
        int end = _at < _source.Length && _source[_at] is '"' or '\'' ? LangiumTokens.StringEnd(_source, _at) : -1;
        if (end < 0) {
            Lex(); // the token that did not fit, for Fail
            return false;
        }

        int body = _at + 1;
        int close = end - 1;
        _at = end;
        if (Lex().Kind != Kind.RBracket)
            return false;
        identity.Label = SourceSpan.FromBounds(body, close);
        identity.HasLabel = true;
        return true;
    }

    // ----- options: showLegend true, ticks 5, max 10, min 0, graticule circle; comma-separated -----

    private void Options(Token first) {
        int begin = _at;
        DiagnosticCode problem = OptionList(first, add: false);
        if (problem != DiagnosticCode.None) {
            Fail(first.Start, _at, problem);
            return;
        }

        _at = begin;
        OptionList(first, add: true);
    }

    private DiagnosticCode OptionList(Token keyword, bool add) {
        while (true) {
            Token value = Lex();
            (RadarOptionKind kind, Kind want, DiagnosticCode wrong) = keyword.Kind switch {
                Kind.ShowLegend => (RadarOptionKind.ShowLegend, Kind.Boolean, DiagnosticCode.UnexpectedToken),
                Kind.Graticule => (RadarOptionKind.Graticule, Kind.GraticuleValue, DiagnosticCode.UnexpectedToken),
                Kind.Ticks => (RadarOptionKind.Ticks, Kind.Number, DiagnosticCode.InvalidValue),
                Kind.Max => (RadarOptionKind.Max, Kind.Number, DiagnosticCode.InvalidValue),
                _ => (RadarOptionKind.Min, Kind.Number, DiagnosticCode.InvalidValue),
            };
            if (value.Kind != want)
                return wrong;
            if (add) {
                var data = new RadarOptionData { Kind = kind, Value = SourceSpan.FromBounds(value.Start, value.End) };
                if (want == Kind.Number)
                    data.Number = double.Parse(_source[value.Start..value.End], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
                Add(SyntaxKind.RadarOption, keyword.Start, value.End, _diagram, data);
            }

            if (!Comma())
                return DiagnosticCode.None;
            keyword = Lex();
            if (keyword.Kind is not (Kind.ShowLegend or Kind.Graticule or Kind.Ticks or Kind.Max or Kind.Min))
                return DiagnosticCode.UnexpectedToken;
        }
    }

    // ----- shared -----

    /// <summary>Consumes a comma, or leaves the position as it was and returns false.</summary>
    private bool Comma() {
        int saved = _at;
        if (Lex().Kind == Kind.Comma)
            return true;
        _at = saved;
        return false;
    }

    private Token SkipNewlines() {
        Token token;
        do
            token = Lex();
        while (token.Kind == Kind.Newline);
        return token;
    }

    /// <summary>Reports a malformed statement and resumes on the next line, past the <c>}</c> of a curve it was in.</summary>
    private void Fail(int start, int end, DiagnosticCode code) {
        // Mermaid reports at the token that did not fit, on a later line too (inside a curve's braces, which line breaks
        // do not end).
        if (_last.Start > start)
            start = _last.Start;
        end = Math.Clamp(end, start, _source.Length);
        _document.Error(SourceSpan.FromBounds(start, Math.Max(end, SourceLines.Trim(_source, start, LangiumTokens.LineEnd(_source, start)).End)), code);
        // Resume from the token that did not fit: a line break it read is the next statement's.
        _at = _last.Start;
        bool braces = _inBraces;
        _inBraces = false;
        if (braces) {
            // A curve never closed: the statement that follows it is left alone.
            if (_last.Kind is Kind.Curve or Kind.Axis or Kind.Title or Kind.AccTitle or Kind.AccDescr or Kind.ShowLegend or Kind.Graticule or Kind.Ticks or Kind.Max or Kind.Min)
                return;
            int close = _source[_at..].IndexOf('}');
            if (close >= 0)
                _at += close + 1;
        }
        _at = LangiumTokens.LineEnd(_source, _at);
    }

    // ----- lexer: Mermaid's token rules in their order -----

    private Token Lex() {
        _at = LangiumTokens.Trivia(_document, _at);
        int p = _at;
        if (p >= _source.Length)
            return Take(Kind.End, p, p);
        char c = _source[p];
        if (LangiumTokens.Newline(_source, p) is var newline and > 0)
            return Take(Kind.Newline, p, p + newline);

        // Word keywords give way to a longer name (`maxi`, `axisB`).
        int id = LangiumTokens.IsWord(c) ? LangiumTokens.IdEnd(_source, p) : -1;
        if (id > 0) {
            Kind keyword = _source[p..id] switch {
                "showLegend" => Kind.ShowLegend,
                "graticule" => Kind.Graticule,
                "curve" => Kind.Curve,
                "ticks" => Kind.Ticks,
                "axis" => Kind.Axis,
                "max" => Kind.Max,
                "min" => Kind.Min,
                _ => Kind.Unknown,
            };
            if (keyword != Kind.Unknown)
                return Take(keyword, p, id);
        }

        Kind punctuation = c switch {
            ':' => Kind.Colon,
            ',' => Kind.Comma,
            '[' => Kind.LBracket,
            ']' => Kind.RBracket,
            '{' => Kind.LBrace,
            '}' => Kind.RBrace,
            _ => Kind.Unknown,
        };
        if (punctuation != Kind.Unknown)
            return Take(punctuation, p, p + 1);

        // GRATICULE and BOOLEAN have no boundary: `circles` is `circle`, then the name `s`.
        ReadOnlySpan<char> rest = _source[p..];
        if (rest.StartsWith("circle"))
            return Take(Kind.GraticuleValue, p, p + 6);
        if (rest.StartsWith("polygon"))
            return Take(Kind.GraticuleValue, p, p + 7);
        if (rest.StartsWith("true"))
            return Take(Kind.Boolean, p, p + 4);
        if (rest.StartsWith("false"))
            return Take(Kind.Boolean, p, p + 5);
        if (LangiumTokens.Accessibility(_source, p, out LangiumText text, ref _unclosed) is var accessible and >= 0)
            return Take(text switch { LangiumText.Title => Kind.Title, LangiumText.AccTitle => Kind.AccTitle, _ => Kind.AccDescr }, p, accessible);
        if (LangiumTokens.NumberEnd(_source, p, negative: false) is var number and > 0)
            return Take(Kind.Number, p, number);
        if (c is '"' or '\'' && LangiumTokens.StringEnd(_source, p) is var close and >= 0)
            return Take(Kind.String, p, close);
        if (id > 0)
            return Take(Kind.Id, p, id);
        return Take(Kind.Unknown, p, p + 1);
    }

    private Token Take(Kind kind, int start, int end) {
        _at = end;
        return _last = new(kind, start, end);
    }
}
