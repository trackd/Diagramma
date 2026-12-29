namespace Diagramma.Mermaid.Diagrams.Pie;

/// <summary>
/// Token parser for pie charts, following Mermaid 13's grammar (v12's <c>pie.langium</c>):
/// <c>pie showData? (title | accTitle | accDescr | "label" : value)*</c>, each text and slice ending its line. Statements may
/// follow the header on its line (<c>pie title Pets</c>), strings may span lines, and comments, directives and fenced YAML are
/// hidden. A malformed statement reports one diagnostic and parsing resumes on the next line. Allocation-free once the
/// document's tables are warm.
/// </summary>
internal ref struct PieSyntaxParser {
    private enum Kind : byte {
        End,
        Newline,
        ShowData,
        Pie,
        Colon,
        Number,
        Title,
        AccTitle,
        AccDescr,
        String,
        Unknown,
    }

    private readonly record struct Token(Kind Kind, int Start, int End);

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private int _diagram;
    private int _at;
    private int _unclosed; // the first `accDescr {` without a `}`
    private Token _last;
    private int _headerLineEnd;

    private PieSyntaxParser(MermaidDocument document) {
        _source = document.SourceText;
        _document = document;
        _diagram = -1;
    }

    internal static void Parse(MermaidDocument document) {
        var parser = new PieSyntaxParser(document);
        parser.Run();
    }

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
                case Kind.Title: {
                    int textStart = token.Start + 5;
                    SourceSpan text = SourceLines.Trim(_source, textStart, token.End);
                    if (LineEnds())
                        Add(SyntaxKind.Title, token.Start, Math.Max(textStart, text.End), _diagram, new PreambleData { Value = text });
                    break;
                }
                case Kind.AccTitle or Kind.AccDescr:
                    if (LineEnds())
                        LangiumTokens.AddAccessible(_document, token.Kind == Kind.AccTitle ? LangiumText.AccTitle : LangiumText.AccDescr, token.Start, token.End);
                    break;
                case Kind.String:
                    Slice(token);
                    break;
                case Kind.Pie or Kind.ShowData:
                    Fail(token.Start, token.End, DiagnosticCode.UnexpectedToken);
                    break;
                default:
                    // Where a statement starts, anything else is a slice gone wrong (`a: 1`), except on the header's line.
                    Fail(token.Start, token.End, token.Start < _headerLineEnd ? DiagnosticCode.UnexpectedToken : DiagnosticCode.InvalidSlice);
                    break;
            }
        }
    }

    /// <summary><c>pie</c>, then <c>showData</c> on its line, if any.</summary>
    private void Header() {
        int start = _at;
        if (!LangiumTokens.Keyword(_source, start, "pie")) {
            int word = start;
            while (word < _source.Length && !char.IsWhiteSpace(_source[word]))
                word++;
            _diagram = Add(SyntaxKind.PieDiagram, start, _source.Length, 0, new PieDiagramData { Keyword = SourceSpan.FromBounds(start, word) });
            _document.Error(SourceSpan.FromBounds(start, LangiumTokens.LineEnd(_source, start)), DiagnosticCode.ExpectedHeader);
            _at = LangiumTokens.LineEnd(_source, start);
            return;
        }

        _headerLineEnd = LangiumTokens.LineEnd(_source, start);
        _diagram = Add(SyntaxKind.PieDiagram, start, _source.Length, 0, new PieDiagramData { Keyword = new SourceSpan(start, 3) });
        _at = start + 3;
        int saved = _at;
        Token next = Lex();
        if (next.Kind == Kind.ShowData)
            _document.Table<PieDiagramData>().Items[_document.Row(_diagram).Payload].ShowData = SourceSpan.FromBounds(next.Start, next.End);
        else
            _at = saved;
    }

    /// <summary><c>"label" : value</c>, ending its line.</summary>
    private void Slice(Token label) {
        Token colon = Lex();
        if (colon.Kind != Kind.Colon) {
            Fail(colon.Start, colon.End, DiagnosticCode.InvalidSlice);
            return;
        }

        Token value = Lex();
        if (value.Kind != Kind.Number) {
            Fail(value.Start, value.End, DiagnosticCode.InvalidValue);
            return;
        }

        SourceSpan valueSpan = SourceSpan.FromBounds(value.Start, value.End);
        double number = double.Parse(_source[value.Start..value.End], NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        // A negative value is Mermaid's semantic error, before what follows it on the line; the statement goes on.
        if (number < 0) {
            _document.Error(valueSpan, DiagnosticCode.InvalidValue);
            LineEnds();
            return;
        }

        if (!LineEnds())
            return;

        var labelSpan = SourceSpan.FromBounds(label.Start + 1, label.End - 1);
        int row = Add(SyntaxKind.PieSlice, label.Start, value.End, _diagram, new PieSliceData { Label = labelSpan, Value = valueSpan, Number = number });
        if (!double.IsFinite(number)) {
            _document.Report(DiagnosticSeverity.Warning, valueSpan, DiagnosticCode.InvalidValue);
            return;
        }
        if (_document.FindId(_document.Text(labelSpan)) >= 0)
            _document.Report(DiagnosticSeverity.Warning, SourceSpan.FromBounds(label.Start, value.End), DiagnosticCode.DuplicateIdentifier);
        else
            _document.AddId(labelSpan, row);
    }

    /// <summary>Mermaid's <c>EOL</c>: a line break or the end must follow; reports the token that did otherwise.</summary>
    private bool LineEnds() {
        int saved = _at;
        Token token = Lex();
        _at = saved;
        if (token.Kind is Kind.Newline or Kind.End)
            return true;
        Lex();
        int start = token.Start;
        // TITLE, ACC_TITLE and ACC_DESCR start `[\t ]*`: they take the blanks before them.
        if (token.Kind is Kind.Title or Kind.AccTitle or Kind.AccDescr) {
            while (start > saved && _source[start - 1] is ' ' or '\t')
                start--;
        }
        Fail(start, token.End, DiagnosticCode.UnexpectedToken);
        return false;
    }

    /// <summary>Reports a malformed statement and resumes on the next line, from the token that did not fit.</summary>
    private void Fail(int start, int end, DiagnosticCode code) {
        end = Math.Clamp(end, start, _source.Length);
        _document.Error(SourceSpan.FromBounds(start, Math.Max(end, SourceLines.Trim(_source, start, LangiumTokens.LineEnd(_source, start)).End)), code);
        _at = LangiumTokens.LineEnd(_source, _last.Start);
    }

    // ----- lexer: showData, pie, `:`, NUMBER_PIE, ACC_DESCR, ACC_TITLE, TITLE, STRING, in Mermaid's order -----

    private Token Lex() {
        _at = LangiumTokens.Trivia(_document, _at);
        int p = _at;
        if (p >= _source.Length)
            return Take(Kind.End, p, p);
        if (LangiumTokens.Newline(_source, p) is var newline and > 0)
            return Take(Kind.Newline, p, p + newline);
        if (LangiumTokens.Keyword(_source, p, "showData"))
            return Take(Kind.ShowData, p, p + 8);
        if (LangiumTokens.Keyword(_source, p, "pie"))
            return Take(Kind.Pie, p, p + 3);
        char c = _source[p];
        if (c == ':')
            return Take(Kind.Colon, p, p + 1);
        if (c is '-' or (>= '0' and <= '9') && LangiumTokens.NumberEnd(_source, p, negative: true) is var number and > 0)
            return Take(Kind.Number, p, number);
        if (LangiumTokens.Accessibility(_source, p, out LangiumText text, ref _unclosed) is var accessible and >= 0)
            return Take(text switch { LangiumText.Title => Kind.Title, LangiumText.AccTitle => Kind.AccTitle, _ => Kind.AccDescr }, p, accessible);
        if (c is '"' or '\'' && LangiumTokens.StringEnd(_source, p) is var close and >= 0)
            return Take(Kind.String, p, close);
        return Take(Kind.Unknown, p, p + 1);
    }

    private Token Take(Kind kind, int start, int end) {
        _at = end;
        return _last = new(kind, start, end);
    }
}
