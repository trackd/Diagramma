namespace Diagramma.Mermaid.Diagrams.Cynefin;

/// <summary>
/// Token parser for Cynefin diagrams, following Mermaid 13's grammar:
/// <code>
/// Cynefin: NEWLINE* ("cynefin" | "cynefin-beta") ":"? (NEWLINE | Title | AccTitle | AccDescr | Block | Transition)*
/// Block: DOMAIN_NAME (NEWLINE* STRING)*          Transition: DOMAIN_NAME "-->" DOMAIN_NAME (":" STRING)? EOL
/// </code>
/// where a domain name is <c>complex</c>, <c>complicated</c>, <c>clear</c>, <c>chaotic</c> or <c>confusion</c>, with no word
/// boundary (<c>complexity</c> is <c>complex</c> then stray characters, as in Mermaid's lexer). A block needs no line break after
/// it: its items may follow on its line or on the lines after, and another statement may follow on its line. Any other text is an
/// error. A later block of the same domain replaces an earlier one, with a warning. A malformed statement reports one diagnostic
/// and parsing resumes on the next line. Allocation-free once the document's tables are warm.
/// </summary>
internal ref struct CynefinSyntaxParser {
    private enum Kind : byte {
        End,
        Newline,
        HeaderColon,
        Header,
        Arrow,
        Colon,
        DomainName,
        AccDescr,
        AccTitle,
        Title,
        String,
        Unknown,
    }

    private readonly record struct Token(Kind Kind, int Start, int End) {
        public SourceSpan Span => SourceSpan.FromBounds(Start, End);
    }

    /// <summary>The row of the last block of each domain, or 0.</summary>
    [InlineArray(5)]
    private struct DomainRows {
        private int _first;
    }

    private static readonly (string Name, CynefinDomainKind Kind)[] s_domains = [
        ("complex", CynefinDomainKind.Complex),
        ("complicated", CynefinDomainKind.Complicated),
        ("clear", CynefinDomainKind.Clear),
        ("chaotic", CynefinDomainKind.Chaotic),
        ("confusion", CynefinDomainKind.Confusion),
    ];

    private static readonly string[] s_headers = ["cynefin-beta", "cynefin"];

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private int _diagram;
    private int _at;
    private int _unclosed; // the first `accDescr {` without a `}`
    private Token _last;
    private LangiumTokens.TagEnd _tag;
    private DomainRows _blocks;

    private CynefinSyntaxParser(MermaidDocument document) {
        _document = document;
        _source = document.SourceText;
        _diagram = -1;
    }

    /// <summary>
    /// Mermaid's detector: <c>cynefin-beta</c> or <c>cynefin</c>, then the end, <c>:</c>, a blank or a <c>%%</c> comment.
    /// </summary>
    internal static bool IsHeader(ReadOnlySpan<char> header) {
        int length = header.StartsWith("cynefin-beta", StringComparison.Ordinal) ? 12 : header.StartsWith("cynefin", StringComparison.Ordinal) ? 7 : 0;
        return length > 0 && (header.Length == length || header[length] == ':' || JavaScriptWhitespace.IsSpace(header[length]) || header[length..].StartsWith("%%"));
    }

    internal static void Parse(MermaidDocument document) {
        // Mermaid 13's lexer reads the source view, every directive and comment line cut: `"ab%%{…}%%cd"` is `abcd`.
        bool cut = CutText.Cut(document);
        new CynefinSyntaxParser(document).Run();
        if (cut)
            CutText.Record(document);
    }

    private readonly int Add<T>(SyntaxKind kind, int start, int end, int parent, in T data) where T : struct =>
        _document.AddRow(kind, SourceSpan.FromBounds(start, end), parent, _document.Table<T>().Items.Add(data));

    private void Run() {
        _at = _document.BodyStart;
        Token token = Lex();
        while (token.Kind == Kind.Newline)
            token = Lex();
        _diagram = _document.AddRow(SyntaxKind.CynefinDiagram, SourceSpan.FromBounds(token.Start, _source.Length), 0, -1);
        if (token.Kind is not (Kind.Header or Kind.HeaderColon)) {
            _document.Error(SourceSpan.FromBounds(token.Start, Math.Max(token.End, Math.Min(token.Start + 1, _source.Length))), DiagnosticCode.ExpectedHeader);
            if (token.Kind == Kind.End)
                return;
            SkipLine();
        }

        while (true) {
            token = Lex();
            if (token.Kind == Kind.End)
                return;
            if (token.Kind != Kind.Newline)
                Statement(token);
        }
    }

    private void Statement(Token token) {
        switch (token.Kind) {
            case Kind.Title or Kind.AccTitle or Kind.AccDescr:
                Text(token);
                break;
            case Kind.DomainName when Peek().Kind == Kind.Arrow:
                Transition(token);
                break;
            case Kind.DomainName:
                Block(token);
                break;
            case Kind.String:
                Fail(token, token, DiagnosticCode.InvalidItem);
                break;
            default:
                Fail(token, token, Unmatched(token) ?? DiagnosticCode.UnexpectedToken);
                break;
        }
    }

    /// <summary><c>(TITLE | ACC_TITLE | ACC_DESCR) EOL</c>.</summary>
    private void Text(Token token) {
        if (!LineEnds(token))
            return;
        if (token.Kind == Kind.Title) {
            SourceSpan text = SourceLines.Trim(_source, Math.Min(token.Start + 6, token.End), token.End);
            Add(SyntaxKind.Title, token.Start, token.End, _diagram, new PreambleData { Value = text });
            return;
        }

        LangiumTokens.AddAccessible(_document, token.Kind == Kind.AccTitle ? LangiumText.AccTitle : LangiumText.AccDescr, token.Start, token.End);
    }

    /// <summary>A domain and its items, on its line or the lines after; a later block of a domain replaces an earlier one.</summary>
    private void Block(Token name) {
        CynefinDomainKind kind = Domain(name);
        if (_blocks[(int)kind] is var earlier and > 0) {
            _document.Table<CynefinDomainData>().Items[_document.Row(earlier).Payload].Superseded = true;
            _document.Report(DiagnosticSeverity.Warning, _document.Row(earlier).Span, DiagnosticCode.DuplicateIdentifier);
        }

        int domain = _blocks[(int)kind] = Add(SyntaxKind.CynefinDomain, name.Start, name.End, _diagram, new CynefinDomainData { Name = name.Span, Kind = kind });
        int end = name.End;
        while (true) {
            (int, Token) saved = Save();
            Token item = Lex();
            while (item.Kind == Kind.Newline)
                item = Lex();
            if (item.Kind != Kind.String) {
                Restore(saved);
                break;
            }

            Add(SyntaxKind.CynefinItem, item.Start, item.End, domain, new CynefinItemData {
                Label = SourceSpan.FromBounds(item.Start + 1, item.End - 1),
                Form = _source[item.Start] == '"' ? TextForm.Quoted : TextForm.SingleQuoted,
            });
            end = item.End;
        }

        _document.Row(domain).Span = SourceSpan.FromBounds(name.Start, end);
    }

    /// <summary><c>DOMAIN_NAME "-->" DOMAIN_NAME (":" STRING)? EOL</c>.</summary>
    private void Transition(Token from) {
        Lex(); // the arrow
        Token to = Lex();
        if (to.Kind != Kind.DomainName) {
            Fail(from, to, Unmatched(to) ?? DiagnosticCode.InvalidIdentifier);
            return;
        }

        var data = new CynefinTransitionData { From = from.Span, FromKind = Domain(from), To = to.Span, ToKind = Domain(to) };
        int end = to.End;
        if (Peek().Kind == Kind.Colon) {
            Lex();
            Token label = Lex();
            if (label.Kind != Kind.String) {
                Fail(from, label, Unmatched(label) ?? DiagnosticCode.InvalidEdgeLabel);
                return;
            }

            data.HasLabel = true;
            data.Label = SourceSpan.FromBounds(label.Start + 1, label.End - 1);
            data.Form = _source[label.Start] == '"' ? TextForm.Quoted : TextForm.SingleQuoted;
            end = label.End;
        }

        if (LineEnds(from))
            Add(SyntaxKind.CynefinTransition, from.Start, end, _diagram, data);
    }

    private readonly CynefinDomainKind Domain(Token token) {
        foreach ((string name, CynefinDomainKind kind) in s_domains) {
            if (name.Length == token.End - token.Start && _source[token.Start..token.End].SequenceEqual(name))
                return kind;
        }
        return default;
    }

    // ----- recovery -----

    /// <summary>Mermaid's <c>EOL</c>: a line break or the end must follow; reports the token that did otherwise.</summary>
    private bool LineEnds(Token start) {
        Token next = Peek();
        if (next.Kind is Kind.Newline or Kind.End)
            return true;
        Fail(start, Lex(), Unmatched(next) ?? DiagnosticCode.UnexpectedToken);
        return false;
    }

    /// <summary>The code for text no token rule matched: an unclosed string; null for any other token.</summary>
    private readonly DiagnosticCode? Unmatched(Token token) =>
        token.Kind == Kind.Unknown && _source[token.Start] is '"' or '\'' ? DiagnosticCode.UnterminatedString : null;

    /// <summary>
    /// Reports a malformed statement at the token that did not fit, as Mermaid does, and resumes at the line break after it.
    /// </summary>
    private void Fail(Token start, Token bad, DiagnosticCode code) {
        int end = Math.Clamp(bad.End, start.Start, _source.Length);
        int lineEnd = SourceLines.Trim(_source, start.Start, LangiumTokens.LineEnd(_source, start.Start)).End;
        int at = Math.Clamp(bad.Start, start.Start, Math.Max(end, lineEnd));
        _document.Error(SourceSpan.FromBounds(at, Math.Max(end, lineEnd)), code);
        SkipLine();
    }

    /// <summary>Skips to the line break that ends the current line (left for the caller).</summary>
    private void SkipLine() {
        if (_last.Kind is Kind.Newline or Kind.End) {
            _at = _last.Start;
            return;
        }

        while (true) {
            (int, Token) saved = Save();
            Token token = Lex();
            if (token.Kind is Kind.Newline or Kind.End) {
                Restore(saved);
                return;
            }
        }
    }

    // ----- lexer: in Mermaid's order -----

    private readonly (int At, Token Last) Save() => (_at, _last);

    private void Restore((int At, Token Last) saved) => (_at, _last) = saved;

    private Token Peek() {
        (int, Token) saved = Save();
        Token token = Lex();
        Restore(saved);
        return token;
    }

    private Token Lex() {
        _at = LangiumTokens.Trivia(_document, _at);
        int p = _at;
        if (p >= _source.Length)
            return Take(Kind.End, p, p);
        if (LangiumTokens.Newline(_source, p) is var newline and > 0)
            return Take(Kind.Newline, p, p + newline);
        ReadOnlySpan<char> rest = _source[p..];
        if (rest[0] == 'c' && HeaderEnd(p) is var header and >= 0)
            return Take(_source[header - 1] == ':' ? Kind.HeaderColon : Kind.Header, p, header);
        if (rest.StartsWith("-->"))
            return Take(Kind.Arrow, p, p + 3);
        if (rest[0] == ':')
            return Take(Kind.Colon, p, p + 1);
        if (rest[0] == 'c') {
            foreach ((string name, _) in s_domains) {
                if (rest.StartsWith(name, StringComparison.Ordinal))
                    return Take(Kind.DomainName, p, p + name.Length);
            }
        }

        if (rest[0] is 'a' or 't' && LangiumTokens.Accessibility(_source, p, out LangiumText text, ref _unclosed) is var accessible and >= 0)
            return Take(text switch { LangiumText.Title => Kind.Title, LangiumText.AccTitle => Kind.AccTitle, _ => Kind.AccDescr }, p, accessible);
        if (rest[0] is '"' or '\'' && LangiumTokens.StringEnd(_source, p, ref _tag) is var close and >= 0) {
            LangiumTokens.WarnMultiline(_document, p, close);
            return Take(Kind.String, p, close);
        }
        return Take(Kind.Unknown, p, p + 1);
    }

    /// <summary><c>cynefin-beta</c> or <c>cynefin</c>, then <c>:</c> (taken) or a blank, <c>%%</c> or the end; the end, or -1.</summary>
    private readonly int HeaderEnd(int p) {
        ReadOnlySpan<char> rest = _source[p..];
        foreach (string word in s_headers) {
            if (!rest.StartsWith(word, StringComparison.Ordinal))
                continue;
            int q = p + word.Length;
            if (q < _source.Length && _source[q] == ':')
                return q + 1;
            if (q >= _source.Length || JavaScriptWhitespace.IsSpace(_source[q]) || _source[q..].StartsWith("%%"))
                return q;
        }
        return -1;
    }

    private Token Take(Kind kind, int start, int end) {
        _at = end;
        return _last = new Token(kind, start, end);
    }
}
