namespace Diagramma.Mermaid.Diagrams.Info;

/// <summary>
/// Token parser for the info diagram, following Mermaid 13's grammar:
/// <code>
/// Info: NEWLINE* "info" NEWLINE* "showInfo"? (NEWLINE | (TITLE | ACC_TITLE | ACC_DESCR) EOL)*
/// </code>
/// where <c>info</c> and <c>showInfo</c> end at a blank, a <c>%%</c> or the end, and any other text is an error. A malformed
/// statement reports one diagnostic and parsing resumes on the next line. Allocation-free once the document's tables are warm.
/// </summary>
internal ref struct InfoSyntaxParser {
    private enum Kind : byte {
        End,
        Newline,
        ShowInfo,
        Info,
        AccDescr,
        AccTitle,
        Title,
        Unknown,
    }

    private readonly record struct Token(Kind Kind, int Start, int End);

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private int _diagram;
    private int _at;
    private int _unclosed; // the first `accDescr {` without a `}`
    private Token _last;

    private InfoSyntaxParser(MermaidDocument document) {
        _document = document;
        _source = document.SourceText;
    }

    internal static void Parse(MermaidDocument document) => new InfoSyntaxParser(document).Run();

    private void Run() {
        _at = _document.BodyStart;
        Token token = SkipNewlines();
        int slot = _document.Table<InfoData>().Items.Add(default);
        _diagram = _document.AddRow(SyntaxKind.InfoDiagram, SourceSpan.FromBounds(token.Start, _source.Length), 0, slot);
        if (token.Kind != Kind.Info) {
            _document.Error(SourceSpan.FromBounds(token.Start, Math.Max(token.End, Math.Min(token.Start + 1, _source.Length))), DiagnosticCode.ExpectedHeader);
            if (token.Kind != Kind.End)
                Fail(token, token);
        }
        else {
            (int, Token) saved = Save();
            if (SkipNewlines().Kind == Kind.ShowInfo)
                _document.Table<InfoData>().Items[slot].ShowInfo = true;
            else
                Restore(saved);
        }

        while (true) {
            token = Lex();
            switch (token.Kind) {
                case Kind.End:
                    return;
                case Kind.Newline:
                    break;
                case Kind.Title or Kind.AccTitle or Kind.AccDescr:
                    Text(token);
                    break;
                default:
                    Fail(token, token);
                    break;
            }
        }
    }

    /// <summary><c>(TITLE | ACC_TITLE | ACC_DESCR) EOL</c>.</summary>
    private void Text(Token token) {
        (int, Token) saved = Save();
        Token next = Lex();
        Restore(saved);
        if (next.Kind is not (Kind.Newline or Kind.End)) {
            Fail(token, Lex());
            return;
        }

        if (token.Kind == Kind.Title) {
            SourceSpan text = SourceLines.Trim(_source, Math.Min(token.Start + 6, token.End), token.End);
            int slot = _document.Table<PreambleData>().Items.Add(new PreambleData { Value = text });
            _document.AddRow(SyntaxKind.Title, SourceSpan.FromBounds(token.Start, token.End), _diagram, slot);
            return;
        }

        LangiumTokens.AddAccessible(_document, token.Kind == Kind.AccTitle ? LangiumText.AccTitle : LangiumText.AccDescr, token.Start, token.End);
    }

    /// <summary>Reports a malformed statement at the token that does not fit, and resumes at the line break after it.</summary>
    private void Fail(Token start, Token bad) {
        int lineEnd = SourceLines.Trim(_source, start.Start, LangiumTokens.LineEnd(_source, start.Start)).End;
        int at = bad.Start;
        // TITLE, ACC_TITLE and ACC_DESCR start `[\t ]*`: they take the blanks before them.
        if (bad.Kind is Kind.Title or Kind.AccTitle or Kind.AccDescr) {
            while (at > start.End && _source[at - 1] is ' ' or '\t')
                at--;
        }
        _document.Error(SourceSpan.FromBounds(at, Math.Max(Math.Max(bad.End, at), lineEnd)), DiagnosticCode.UnexpectedToken);
        if (_last.Kind is Kind.Newline or Kind.End) {
            _at = _last.Start;
            return;
        }

        while (true) {
            (int, Token) saved = Save();
            if (Lex().Kind is Kind.Newline or Kind.End) {
                Restore(saved);
                return;
            }
        }
    }

    private Token SkipNewlines() {
        Token token = Lex();
        while (token.Kind == Kind.Newline)
            token = Lex();
        return token;
    }

    // ----- lexer: in Mermaid's order -----

    private readonly (int At, Token Last) Save() => (_at, _last);

    private void Restore((int At, Token Last) saved) => (_at, _last) = saved;

    private Token Lex() {
        _at = LangiumTokens.Trivia(_document, _at);
        int p = _at;
        if (p >= _source.Length)
            return Take(Kind.End, p, p);
        if (LangiumTokens.Newline(_source, p) is var newline and > 0)
            return Take(Kind.Newline, p, p + newline);
        if (LangiumTokens.Keyword(_source, p, "showInfo"))
            return Take(Kind.ShowInfo, p, p + 8);
        if (LangiumTokens.Keyword(_source, p, "info"))
            return Take(Kind.Info, p, p + 4);
        if (_source[p] is 'a' or 't' && LangiumTokens.Accessibility(_source, p, out LangiumText text, ref _unclosed) is var accessible and >= 0)
            return Take(text switch { LangiumText.Title => Kind.Title, LangiumText.AccTitle => Kind.AccTitle, _ => Kind.AccDescr }, p, accessible);
        return Take(Kind.Unknown, p, p + 1);
    }

    private Token Take(Kind kind, int start, int end) {
        _at = end;
        return _last = new Token(kind, start, end);
    }
}
