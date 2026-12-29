using System.Buffers;

namespace Diagramma.Mermaid.Diagrams.Architecture;

/// <summary>
/// Token parser for architecture diagrams, following Mermaid 13's grammar:
/// <code>
/// Architecture: NEWLINE* ("architecture" | "architecture-beta") (NEWLINE | Title | AccTitle | AccDescr | Statement)*
/// Group: "group" ID ARCH_ICON? ARCH_TITLE? ("in" ID)?          Junction: "junction" ID ("in" ID)?
/// Service: "service" ID (STRING | ARCH_ICON)? ARCH_TITLE? ("in" ID)?
/// Edge: ID "{group}"? ":" SIDE ("&lt;" | "&gt;")? ("--" | "-" ARCH_TITLE "-") ("&lt;" | "&gt;")? SIDE ":" ID "{group}"?
/// Align: "align" ("row" | "column") ID ID ID*
/// </code>
/// each ending its line. Keywords and ids follow Mermaid's lexer: a keyword glued to more id characters is an id, a capital
/// <c>L</c>, <c>R</c>, <c>T</c> or <c>B</c> is always a side, and <c>title</c> needs no word boundary. After parsing, Mermaid's
/// registry checks are replayed in its order (groups, then services, then junctions, then edges and alignments): an id is
/// declared once, a parent is a group (a group's parent one declared before it), and an edge joins two declared services or
/// junctions. A malformed statement reports one diagnostic and parsing resumes on the next line. Allocation-free once the
/// document's tables are warm.
/// </summary>
internal ref struct ArchitectureSyntaxParser {
    private enum Kind : byte {
        End,
        Newline,
        ArchitectureBeta,
        Architecture,
        Junction,
        Service,
        Column,
        Group,
        Align,
        Row,
        In,
        DashDash,
        Dash,
        Colon,
        Direction,
        ArrowGroup,
        ArrowInto,
        AccDescr,
        AccTitle,
        Title,
        String,
        Id,
        Icon,
        Label,
        Unknown,
    }

    private readonly record struct Token(Kind Kind, int Start, int End) {
        public SourceSpan Span => SourceSpan.FromBounds(Start, End);
    }

    /// <summary>The keywords in Mermaid's order: the first that starts the text wins, and becomes an id when more id characters follow.</summary>
    private static readonly (string Word, Kind Kind)[] s_keywords = [
        ("architecture-beta", Kind.ArchitectureBeta),
        ("architecture", Kind.Architecture),
        ("junction", Kind.Junction),
        ("service", Kind.Service),
        ("column", Kind.Column),
        ("group", Kind.Group),
        ("align", Kind.Align),
        ("row", Kind.Row),
        ("in", Kind.In),
    ];

    private const TextForm LabelForms = TextForm.Quoted | TextForm.SingleQuoted | TextForm.Markdown;

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private int _diagram;
    private int _at;
    private LangiumTokens.TagEnd _tag;
    private int _unclosed; // the first `accDescr {` without a `}`
    private bool _started;
    private Token _last;
    private Token _previous;

    private ArchitectureSyntaxParser(MermaidDocument document) {
        _document = document;
        _source = document.SourceText;
        _diagram = -1;
    }

    /// <summary>Mermaid's detector: the text starts with <c>architecture</c>; the grammar then rejects any other first word.</summary>
    internal static bool IsHeader(ReadOnlySpan<char> header) => header.StartsWith("architecture", StringComparison.Ordinal);

    internal static void Parse(MermaidDocument document) {
        var parser = new ArchitectureSyntaxParser(document);
        parser.Run();
        if (parser._diagram >= 0)
            Validate(document, parser._diagram);
    }

    private readonly int Add<T>(SyntaxKind kind, int start, int end, int parent, in T data) where T : struct =>
        _document.AddRow(kind, SourceSpan.FromBounds(start, end), parent, _document.Table<T>().Items.Add(data));

    private void Run() {
        _at = _document.BodyStart;
        Token token = Lex();
        while (token.Kind == Kind.Newline)
            token = Lex();
        _started = true;
        _diagram = Add(SyntaxKind.ArchitectureDiagram, token.Start, _source.Length, 0, new ArchitectureDiagramData { Keyword = token.Span });
        if (token.Kind is not (Kind.Architecture or Kind.ArchitectureBeta)) {
            _document.Error(token.Kind == Kind.End ? token.Span : SourceSpan.FromBounds(token.Start, Math.Max(token.End, token.Start + 1)), DiagnosticCode.ExpectedHeader);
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
            case Kind.Group:
                Item(token, SyntaxKind.ArchitectureGroup);
                break;
            case Kind.Service:
                Item(token, SyntaxKind.ArchitectureService);
                break;
            case Kind.Junction:
                Item(token, SyntaxKind.ArchitectureJunction);
                break;
            case Kind.Align:
                Align(token);
                break;
            case Kind.Id:
                Edge(token);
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

    /// <summary>A group, service or junction: its id, a service's text icon or icon, a group's icon, a label, then <c>in</c> and a group.</summary>
    private void Item(Token keyword, SyntaxKind kind) {
        if (!Name(keyword, out Token name))
            return;
        var data = new ArchitectureItemData { Id = name.Span };
        Token next = Lex();
        if (kind == SyntaxKind.ArchitectureService && next.Kind == Kind.String) {
            data.Icon = TextForms.Inner(_document, next.Span, LabelForms, out data.IconForm);
            data.HasIcon = data.IconText = true;
            next = Lex();
        }
        else if (kind != SyntaxKind.ArchitectureJunction && next.Kind == Kind.Icon) {
            data.Icon = SourceSpan.FromBounds(next.Start + 1, next.End - 1);
            data.HasIcon = true;
            next = Lex();
        }

        if (kind != SyntaxKind.ArchitectureJunction && next.Kind == Kind.Label) {
            data.Title = TextForms.Inner(_document, SourceLines.Trim(_source, next.Start + 1, next.End - 1), LabelForms, out data.TitleForm);
            data.HasTitle = true;
            next = Lex();
        }

        if (next.Kind == Kind.In) {
            if (!Name(keyword, out Token parent))
                return;
            data.Parent = parent.Span;
            next = Lex();
        }

        if (next.Kind is not (Kind.Newline or Kind.End)) {
            Fail(keyword, next, Unmatched(next) ?? DiagnosticCode.UnexpectedToken);
            return;
        }

        Unlex(next);
        if (_document.FindId(_document.Text(name.Span)) >= 0) {
            _document.Error(name.Span, DiagnosticCode.DuplicateIdentifier);
            return;
        }

        int row = Add(kind, keyword.Start, _previous.End, _diagram, data);
        _document.AddId(data.Id, row);
    }

    /// <summary><c>ID "{group}"? ":" SIDE ARROW_INTO? ("--" | "-" ARCH_TITLE "-") ARROW_INTO? SIDE ":" ID "{group}"?</c>.</summary>
    private void Edge(Token from) {
        var data = new ArchitectureEdgeData { From = from.Span };
        Token next = Lex();
        if (next.Kind == Kind.ArrowGroup) {
            data.FromGroup = true;
            next = Lex();
        }

        // An id that no `:` or `{group}` follows starts no statement Mermaid knows: it fails at what follows the id, or at the
        // id when it is `accTitle` or `accDescr` (`accessibilityName`).
        if (!data.FromGroup && next.Kind != Kind.Colon && (next.Kind != Kind.Unknown || next.Start == _unclosed)) {
            ReadOnlySpan<char> word = _source[from.Start..from.End];
            Fail(from, word is "accTitle" or "accDescr" ? from : next, Unmatched(next) ?? DiagnosticCode.InvalidEdge);
            return;
        }
        if (!Is(from, next, Kind.Colon) || !Side(from, out data.FromPort))
            return;
        next = Lex();
        int operatorStart = next.Start;
        if (next.Kind == Kind.ArrowInto) {
            data.FromArrow = true;
            next = Lex();
        }

        if (next.Kind == Kind.Dash) {
            Token label = Lex();
            if (!Is(from, label, Kind.Label) || !Is(from, Lex(), Kind.Dash))
                return;
            data.Title = TextForms.Inner(_document, SourceLines.Trim(_source, label.Start + 1, label.End - 1), LabelForms, out data.TitleForm);
        }
        else if (!Is(from, next, Kind.DashDash))
            return;

        if (Peek().Kind == Kind.ArrowInto) {
            data.ToArrow = true;
            Lex();
        }

        data.Operator = SourceSpan.FromBounds(operatorStart, _last.End);
        if (!Side(from, out data.ToPort) || !Is(from, Lex(), Kind.Colon) || !Name(from, out Token to))
            return;
        data.To = to.Span;
        next = Lex();
        if (next.Kind == Kind.ArrowGroup) {
            data.ToGroup = true;
            next = Lex();
        }

        if (next.Kind is not (Kind.Newline or Kind.End)) {
            Fail(from, next, Unmatched(next) ?? DiagnosticCode.InvalidEdge);
            return;
        }

        Unlex(next);
        Add(SyntaxKind.ArchitectureEdge, from.Start, _previous.End, _diagram, data);
    }

    /// <summary><c>"align" ("row" | "column") ID ID ID*</c>, kept as a setting whose value is the direction and the members.</summary>
    private void Align(Token keyword) {
        Token axis = Lex();
        if (!(axis.Kind is Kind.Row or Kind.Column)) {
            Fail(keyword, axis, Unmatched(axis) ?? DiagnosticCode.UnexpectedToken);
            return;
        }

        if (!Name(keyword, out _) || !Name(keyword, out Token member))
            return;
        Token next = Lex();
        while (next.Kind == Kind.Id) {
            member = next;
            next = Lex();
        }

        if (next.Kind is not (Kind.Newline or Kind.End)) {
            Fail(keyword, next, Unmatched(next) ?? DiagnosticCode.InvalidIdentifier);
            return;
        }

        Unlex(next);
        Add(SyntaxKind.Setting, keyword.Start, member.End, _diagram, new PreambleData { Key = keyword.Span, Value = SourceSpan.FromBounds(axis.Start, member.End) });
    }

    // ----- Mermaid's registry checks -----

    /// <summary>
    /// Replays Mermaid's registry in its order: parents (a group's parent a group declared before it, a service's or junction's any
    /// group), then edges (two declared services or junctions; <c>{group}</c> only where the edge leaves a shared group), then
    /// alignments (services or junctions, each once). Valid parents nest their rows.
    /// </summary>
    private static void Validate(MermaidDocument document, int diagram) {
        ReadOnlySpan<char> source = document.SourceText;
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            if (current.Kind is not (SyntaxKind.ArchitectureGroup or SyntaxKind.ArchitectureService or SyntaxKind.ArchitectureJunction))
                continue;
            SourceSpan parentSpan = document.Table<ArchitectureItemData>().Items[current.Payload].Parent;
            if (parentSpan.IsEmpty)
                continue;
            int parent = document.FindId(document.Text(parentSpan));
            if (parent < 0 || parent == row || document.Row(parent).Kind != SyntaxKind.ArchitectureGroup
                || (current.Kind == SyntaxKind.ArchitectureGroup && parent > row)) {
                document.Error(parentSpan, DiagnosticCode.InvalidIdentifier);
                continue;
            }

            SourceSpan span = current.Span;
            document.Reparent(row, parent);
            for (int ancestor = parent; ancestor != diagram; ancestor = document.Row(ancestor).Parent) {
                ref SyntaxRow group = ref document.Row(ancestor);
                group.Span = SourceSpan.FromBounds(Math.Min(group.Span.Start, span.Start), Math.Max(group.Span.End, span.End));
            }
        }

        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            if (current.Kind == SyntaxKind.ArchitectureEdge)
                ValidateEdge(document, diagram, ref document.Table<ArchitectureEdgeData>().Items[current.Payload]);
            else if (current.Kind == SyntaxKind.Setting)
                ValidateAlignment(document, document.Table<PreambleData>().Items[current.Payload].Value);
        }
    }

    private static void ValidateEdge(MermaidDocument document, int diagram, ref ArchitectureEdgeData data) {
        ReadOnlySpan<char> source = document.SourceText;
        int from = document.FindId(document.Text(data.From));
        int to = document.FindId(document.Text(data.To));
        if (from < 0 || to < 0) {
            document.Error(from < 0 ? data.From : data.To, DiagnosticCode.InvalidEdge);
            return;
        }

        if (document.Row(from).Kind == SyntaxKind.ArchitectureGroup || document.Row(to).Kind == SyntaxKind.ArchitectureGroup) {
            document.Error(document.Row(from).Kind == SyntaxKind.ArchitectureGroup ? data.From : data.To, DiagnosticCode.InvalidEdge);
            return;
        }

        int parent = document.Row(from).Parent;
        if ((data.FromGroup || data.ToGroup) && parent != diagram && parent == document.Row(to).Parent)
            document.Error(data.FromGroup ? data.From : data.To, DiagnosticCode.InvalidEdge);
    }

    /// <summary>
    /// The members after <c>row</c> or <c>column</c>: each a declared service or junction, none twice. Reports the first member that
    /// is not, as Mermaid does; repeats are found with a bit per row, pooled for large documents.
    /// </summary>
    private static void ValidateAlignment(MermaidDocument document, SourceSpan value) {
        ReadOnlySpan<char> source = document.SourceText;
        int words = (document.NodeCount + 31) / 32;
        uint[]? rented = null;
        Span<uint> seen = words <= 64 ? stackalloc uint[words] : (rented = ArrayPool<uint>.Shared.Rent(words)).AsSpan(0, words);
        seen.Clear();
        try {
            int at = LangiumTokens.IdEnd(source, value.Start); // the direction
            while (at < value.End) {
                if (!LangiumTokens.IsWord(source[at])) {
                    at = source[at..].StartsWith("%%") ? LangiumTokens.LineEnd(source, at) : at + 1;
                    continue;
                }

                int word = at, stop = LangiumTokens.IdEnd(source, at);
                int item = document.FindId(source[word..stop]);
                at = stop;
                uint bit = 1u << (item & 31);
                if (item < 0 || document.Row(item).Kind == SyntaxKind.ArchitectureGroup || (seen[item >> 5] & bit) != 0) {
                    document.Error(SourceSpan.FromBounds(word, stop), DiagnosticCode.InvalidIdentifier);
                    return;
                }

                seen[item >> 5] |= bit;
            }
        }
        finally {
            if (rented is not null)
                ArrayPool<uint>.Shared.Return(rented);
        }
    }

    // ----- pieces -----

    private bool Name(Token start, out Token name) {
        name = Lex();
        if (name.Kind == Kind.Id)
            return true;
        Fail(start, name, Unmatched(name) ?? DiagnosticCode.InvalidIdentifier);
        return false;
    }

    private bool Side(Token start, out ArchitecturePort port) {
        Token token = Lex();
        port = token.Kind == Kind.Direction ? _source[token.Start] switch { 'L' => ArchitecturePort.Left, 'R' => ArchitecturePort.Right, 'T' => ArchitecturePort.Top, _ => ArchitecturePort.Bottom } : default;
        if (token.Kind == Kind.Direction)
            return true;
        Fail(start, token, Unmatched(token) ?? DiagnosticCode.InvalidEdge);
        return false;
    }

    private bool Is(Token start, Token token, Kind kind) {
        if (token.Kind == kind)
            return true;
        Fail(start, token, Unmatched(token) ?? DiagnosticCode.InvalidEdge);
        return false;
    }

    // ----- recovery -----

    /// <summary>Mermaid's <c>EOL</c>: a line break or the end must follow; reports the statement otherwise.</summary>
    private bool LineEnds(Token start) {
        Token next = Peek();
        if (next.Kind is Kind.Newline or Kind.End)
            return true;
        Fail(start, Lex(), Unmatched(next) ?? DiagnosticCode.UnexpectedToken);
        return false;
    }

    /// <summary>
    /// The code for text no token rule matched: an unclosed string, label or icon, or an icon closed on its line whose name is not
    /// <c>[\w:-]+</c>; null for any other token.
    /// </summary>
    private readonly DiagnosticCode? Unmatched(Token token) =>
        token.Kind != Kind.Unknown ? null
        : _source[token.Start] switch {
            '"' or '\'' => DiagnosticCode.UnterminatedString,
            '(' when _source[token.Start..LangiumTokens.LineEnd(_source, token.Start)].Contains(')') => DiagnosticCode.InvalidIdentifier,
            '(' or '[' => DiagnosticCode.UnterminatedShape,
            _ => null,
        };

    /// <summary>Reports a malformed statement at the token that did not fit, and resumes at the line break after that token.</summary>
    private void Fail(Token start, Token bad, DiagnosticCode code) {
        int end = Math.Clamp(bad.End, start.Start, _source.Length);
        int lineEnd = SourceLines.Trim(_source, start.Start, LangiumTokens.LineEnd(_source, start.Start)).End;
        int badStart = bad.Start;
        // Mermaid's TITLE, ACC_TITLE and ACC_DESCR start `[\t ]*`: they take the blanks before them.
        if (bad.Kind is Kind.Title or Kind.AccTitle or Kind.AccDescr) {
            while (badStart > start.End && _source[badStart - 1] is ' ' or '\t')
                badStart--;
        }
        int at = Math.Min(badStart, Math.Max(end, lineEnd));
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
            (int, Token, Token) saved = Save();
            Token token = Lex();
            if (token.Kind is Kind.Newline or Kind.End) {
                Restore(saved);
                return;
            }
        }
    }

    // ----- lexer: in Mermaid's order -----

    private readonly (int At, Token Last, Token Previous) Save() => (_at, _last, _previous);

    private void Restore((int At, Token Last, Token Previous) saved) => (_at, _last, _previous) = saved;

    /// <summary>Puts back a line break or the end just read, so the statement loop sees it.</summary>
    private void Unlex(Token token) => _at = token.Start;

    private Token Peek() {
        (int, Token, Token) saved = Save();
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
        char c = _source[p];
        switch (c) {
            case '-':
                return p + 1 < _source.Length && _source[p + 1] == '-' ? Take(Kind.DashDash, p, p + 2) : Take(Kind.Dash, p, p + 1);
            case ':':
                return Take(Kind.Colon, p, p + 1);
        }

        if (Keyword(p, out Kind kind) is var word and >= 0)
            return Take(kind, p, word);
        if (c is 'L' or 'R' or 'T' or 'B')
            return Take(Kind.Direction, p, p + 1);
        if (c == '{' && _source[p..].StartsWith("{group}"))
            return Take(Kind.ArrowGroup, p, p + 7);
        if (c is '<' or '>')
            return Take(Kind.ArrowInto, p, p + 1);
        if (c is 'a' or 't' && LangiumTokens.Accessibility(_source, p, out LangiumText text, ref _unclosed) is var accessible and >= 0)
            return Take(text switch { LangiumText.Title => Kind.Title, LangiumText.AccTitle => Kind.AccTitle, _ => Kind.AccDescr }, p, accessible);
        if (c is '"' or '\'' && LangiumTokens.StringEnd(_source, p, ref _tag) is var close and >= 0) {
            LangiumTokens.WarnMultiline(_document, p, close);
            return Take(Kind.String, p, close);
        }
        if (LangiumTokens.IsWord(c))
            return Take(Kind.Id, p, LangiumTokens.IdEnd(_source, p));
        if (c == '(' && IconEnd(p) is var icon and >= 0)
            return Take(Kind.Icon, p, icon);
        if (c == '[' && LabelEnd(p) is var label and >= 0)
            return Take(Kind.Label, p, label);
        return Take(Kind.Unknown, p, p + 1);
    }

    /// <summary>The first keyword that starts the text; an id when more id characters follow, as is <c>architecture</c> after the header.</summary>
    private readonly int Keyword(int p, out Kind kind) {
        ReadOnlySpan<char> rest = _source[p..];
        foreach ((string word, Kind candidate) in s_keywords) {
            if (!rest.StartsWith(word, StringComparison.Ordinal))
                continue;
            int end = LangiumTokens.IdEnd(_source, p);
            kind = end > p + word.Length || (candidate == Kind.Architecture && _started) ? Kind.Id : candidate;
            return Math.Max(end, p + word.Length);
        }

        kind = Kind.Unknown;
        return -1;
    }

    /// <summary>ARCH_ICON: <c>(</c>, one or more of <c>[\w:-]</c>, <c>)</c>; the end, or -1.</summary>
    private readonly int IconEnd(int p) {
        int at = p + 1;
        while (at < _source.Length && (LangiumTokens.IsWord(_source[at]) || _source[at] is '-' or ':'))
            at++;
        return at > p + 1 && at < _source.Length && _source[at] == ')' ? at + 1 : -1;
    }

    /// <summary>ARCH_TITLE: <c>[</c> and a string directly before <c>]</c>, or text with no bracket or line break; the end, or -1.</summary>
    private int LabelEnd(int p) {
        int q = p + 1;
        if (q < _source.Length && _source[q] is '"' or '\'' && LangiumTokens.StringEnd(_source, q, ref _tag) is var close and >= 0
            && close < _source.Length && _source[close] == ']') {
            LangiumTokens.WarnMultiline(_document, q, close);
            return close + 1;
        }
        int stop = _source[q..].IndexOfAny("[]\r\n");
        return stop > 0 && _source[q + stop] == ']' ? q + stop + 1 : -1;
    }

    private Token Take(Kind kind, int start, int end) {
        _at = end;
        _previous = _last;
        return _last = new Token(kind, start, end);
    }
}
