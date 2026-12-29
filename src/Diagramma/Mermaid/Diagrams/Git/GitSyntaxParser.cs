namespace Diagramma.Mermaid.Diagrams.Git;

/// <summary>
/// Token parser for git graphs, following Mermaid 13's grammar (v12's <c>gitGraph.langium</c>):
/// <c>gitGraph (":" | Direction ":")?</c>, then statements, each ending its line: <c>commit</c> with <c>id:</c>, <c>msg:</c> (or a
/// bare string), <c>tag:</c> and <c>type:</c>; <c>branch name order: n</c>; <c>checkout</c> or <c>switch name</c>; <c>merge name</c>
/// with <c>id:</c>, <c>tag:</c> and <c>type:</c>; <c>cherry-pick</c> with <c>id:</c>, <c>parent:</c> and <c>tag:</c>; and the text
/// statements. A name is a word (<c>\w([-./\w]*[-\w])?</c>) or a string; option values are strings. Once every statement is
/// read (and with it every directive), <see cref="GitBuilder"/> checks them in order as Mermaid's builder does. A malformed statement reports one diagnostic and parsing
/// resumes on the next line. Allocation-free once the document's tables and the pools are warm.
/// </summary>
internal ref struct GitSyntaxParser {
    private enum Kind : byte {
        End,
        Newline,
        CherryPick,
        GitGraphColon,
        Highlight,
        GitGraph,
        Checkout,
        Reverse,
        Parent,
        Commit,
        Normal,
        Branch,
        Order,
        Switch,
        Type,
        Merge,
        Msg,
        Tag,
        Id,
        LR,
        TB,
        BT,
        Colon,
        AccDescr,
        AccTitle,
        Title,
        Int,
        String,
        Reference,
        Unknown,
    }

    private readonly record struct Token(Kind Kind, int Start, int End) {
        public SourceSpan Span => SourceSpan.FromBounds(Start, End);

        /// <summary>A string's body, without its quotes.</summary>
        public SourceSpan Body => SourceSpan.FromBounds(Start + 1, End - 1);
    }

    /// <summary>The keyword rules in Chevrotain's order; a word keyword (<c>Longer</c>) yields to a longer name.</summary>
    private static readonly (string Word, Kind Kind, bool Longer)[] s_keywords = [
        ("cherry-pick", Kind.CherryPick, true),
        ("gitGraph:", Kind.GitGraphColon, false),
        ("HIGHLIGHT", Kind.Highlight, true),
        ("gitGraph", Kind.GitGraph, true),
        ("checkout", Kind.Checkout, true),
        ("REVERSE", Kind.Reverse, true),
        ("parent:", Kind.Parent, false),
        ("commit", Kind.Commit, true),
        ("NORMAL", Kind.Normal, true),
        ("branch", Kind.Branch, true),
        ("order:", Kind.Order, false),
        ("switch", Kind.Switch, true),
        ("type:", Kind.Type, false),
        ("merge", Kind.Merge, true),
        ("msg:", Kind.Msg, false),
        ("tag:", Kind.Tag, false),
        ("id:", Kind.Id, false),
        ("LR", Kind.LR, true),
        ("TB", Kind.TB, true),
        ("BT", Kind.BT, true),
    ];

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private readonly SideTable<Pending> _tags;
    private int _diagram;
    private int _at;
    private int _unclosed; // the first `accDescr {` without a `}`
    private Token _last;

    /// <summary>A tag after the first, read before its statement's row exists; pooled with the document.</summary>
    private struct Pending {
        public SourceSpan Span;
        public SourceSpan Text;
    }

    private GitSyntaxParser(MermaidDocument document) {
        _source = document.SourceText;
        _document = document;
        _diagram = -1;
        _tags = document.Table<Pending>();
    }

    internal static void Parse(MermaidDocument document) {
        var parser = new GitSyntaxParser(document);
        parser.Run();
        if (parser._diagram >= 0)
            GitBuilder.Check(document, parser._diagram);
    }

    /// <summary>Mermaid's detector: the diagram starts with <c>gitGraph</c>.</summary>
    internal static bool IsHeader(ReadOnlySpan<char> header) => header.StartsWith("gitGraph", StringComparison.Ordinal);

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
                case Kind.Commit:
                    Commit(token);
                    break;
                case Kind.Branch:
                    Branch(token);
                    break;
                case Kind.Checkout or Kind.Switch:
                    Checkout(token);
                    break;
                case Kind.Merge:
                    Merge(token);
                    break;
                case Kind.CherryPick:
                    CherryPick(token);
                    break;
                case Kind.Title or Kind.AccTitle or Kind.AccDescr:
                    Text(token);
                    break;
                default:
                    Fail(token.Start, token.End, Unmatched(token) ?? DiagnosticCode.UnexpectedToken);
                    break;
            }
        }
    }

    /// <summary><c>NEWLINE* ("gitGraph" | "gitGraph" ":" | "gitGraph:" | "gitGraph" Direction ":")</c>.</summary>
    private void Header() {
        Token token = Lex();
        while (token.Kind == Kind.Newline)
            token = Lex();
        if (token.Kind is not (Kind.GitGraph or Kind.GitGraphColon)) {
            int word = token.Start;
            while (word < _source.Length && !char.IsWhiteSpace(_source[word]))
                word++;
            _diagram = Add(SyntaxKind.GitDiagram, token.Start, _source.Length, 0, new GitDiagramData { Keyword = SourceSpan.FromBounds(token.Start, word) });
            Fail(token.Start, token.End, DiagnosticCode.ExpectedHeader);
            return;
        }

        var data = new GitDiagramData { Keyword = new SourceSpan(token.Start, 8), Direction = DiagramDirection.LeftToRight };
        _diagram = Add(SyntaxKind.GitDiagram, token.Start, _source.Length, 0, data);
        if (token.Kind == Kind.GitGraphColon)
            return;
        (int, Token) saved = Save();
        Token next = Lex();
        if (next.Kind == Kind.Colon)
            return;
        if (next.Kind is not (Kind.LR or Kind.TB or Kind.BT)) {
            Restore(saved);
            return;
        }

        Token colon = Lex();
        if (colon.Kind != Kind.Colon) {
            Fail(token.Start, colon.End, DiagnosticCode.InvalidDirection);
            return;
        }

        ref GitDiagramData stored = ref _document.Table<GitDiagramData>().Items[_document.Row(_diagram).Payload];
        stored.DirectionSpan = next.Span;
        stored.Direction = next.Kind switch {
            Kind.TB => DiagramDirection.TopToBottom,
            Kind.BT => DiagramDirection.BottomToTop,
            _ => DiagramDirection.LeftToRight,
        };
    }

    /// <summary><c>"commit" ("id:" STRING | "msg:"? STRING | "tag:" STRING | "type:" CommitType)* EOL</c>.</summary>
    private void Commit(Token keyword) {
        var data = new GitStatementData { Command = keyword.Span };
        _tags.Items.Clear();
        while (true) {
            (int, Token) saved = Save();
            Token option = Lex();
            switch (option.Kind) {
                case Kind.String:
                    data.Message = option.Body;
                    data.Quoted |= GitQuoted.Message;
                    continue;
                case Kind.Id or Kind.Msg or Kind.Tag when Value(option, out Token value):
                    Option(ref data, option.Kind, option, value);
                    continue;
                case Kind.Id or Kind.Msg or Kind.Tag:
                    return;
                case Kind.Type when CommitType(option, ref data):
                    continue;
                case Kind.Type:
                    return;
            }

            Restore(saved);
            break;
        }

        if (!LineEnds(DiagnosticCode.InvalidAttribute))
            return;
        Statement(SyntaxKind.GitCommit, keyword.Start, data);
    }

    /// <summary><c>"branch" (REFERENCE | STRING) ("order:" INT)? EOL</c>.</summary>
    private void Branch(Token keyword) {
        var data = new GitStatementData { Command = keyword.Span };
        _tags.Items.Clear();
        if (!Name(keyword, ref data))
            return;
        (int, Token) saved = Save();
        Token order = Lex();
        if (order.Kind == Kind.Order) {
            Token value = Lex();
            if (value.Kind != Kind.Int) {
                Fail(value.Start, value.End, Unmatched(value) ?? DiagnosticCode.InvalidValue);
                return;
            }

            data.OrderSpan = value.Span;
            data.Order = Integer(_source[value.Start..value.End]);
            data.HasOrder = true;
        }
        else {
            Restore(saved);
        }

        if (!LineEnds(DiagnosticCode.InvalidAttribute))
            return;
        Statement(SyntaxKind.GitBranch, keyword.Start, data);
    }

    /// <summary><c>("checkout" | "switch") (REFERENCE | STRING) EOL</c>.</summary>
    private void Checkout(Token keyword) {
        var data = new GitStatementData { Command = keyword.Span };
        _tags.Items.Clear();
        if (!Name(keyword, ref data) || !LineEnds(DiagnosticCode.UnexpectedToken))
            return;
        Statement(SyntaxKind.GitCheckout, keyword.Start, data);
    }

    /// <summary><c>"merge" (REFERENCE | STRING) ("id:" STRING | "tag:" STRING | "type:" CommitType)* EOL</c>.</summary>
    private void Merge(Token keyword) {
        var data = new GitStatementData { Command = keyword.Span };
        _tags.Items.Clear();
        if (!Name(keyword, ref data))
            return;
        while (true) {
            (int, Token) saved = Save();
            Token option = Lex();
            switch (option.Kind) {
                case Kind.Id or Kind.Tag when Value(option, out Token value):
                    Option(ref data, option.Kind, option, value);
                    continue;
                case Kind.Id or Kind.Tag:
                    return;
                case Kind.Type when CommitType(option, ref data):
                    continue;
                case Kind.Type:
                    return;
            }

            Restore(saved);
            break;
        }

        if (!LineEnds(DiagnosticCode.InvalidAttribute))
            return;
        Statement(SyntaxKind.GitMerge, keyword.Start, data);
    }

    /// <summary><c>"cherry-pick" ("id:" STRING | "tag:" STRING | "parent:" STRING)* EOL</c>.</summary>
    private void CherryPick(Token keyword) {
        var data = new GitStatementData { Command = keyword.Span };
        _tags.Items.Clear();
        while (true) {
            (int, Token) saved = Save();
            Token option = Lex();
            switch (option.Kind) {
                case Kind.Id or Kind.Tag or Kind.Parent when Value(option, out Token value):
                    Option(ref data, option.Kind, option, value);
                    continue;
                case Kind.Id or Kind.Tag or Kind.Parent:
                    return;
            }

            Restore(saved);
            break;
        }

        if (!LineEnds(DiagnosticCode.InvalidAttribute))
            return;
        Statement(SyntaxKind.GitCherryPick, keyword.Start, data);
    }

    /// <summary><c>(ACC_DESCR | ACC_TITLE | TITLE) EOL</c>.</summary>
    private void Text(Token token) {
        if (!LineEnds(DiagnosticCode.UnexpectedToken))
            return;
        if (token.Kind == Kind.Title) {
            SourceSpan text = SourceLines.Trim(_source, Math.Min(token.Start + 6, token.End), token.End);
            Add(SyntaxKind.Title, token.Start, token.End, _diagram, new PreambleData { Value = text });
            return;
        }

        LangiumTokens.AddAccessible(_document, token.Kind == Kind.AccTitle ? LangiumText.AccTitle : LangiumText.AccDescr, token.Start, token.End);
    }

    /// <summary>Adds a statement that parsed, from its keyword to its last token, with its later tags as children.</summary>
    private readonly void Statement(SyntaxKind kind, int start, in GitStatementData data) {
        int row = Add(kind, start, _last.End, _diagram, data);
        foreach (Pending tag in _tags.Items.Span)
            Add(SyntaxKind.GitTag, tag.Span.Start, tag.Span.End, row, new GitTagData { Text = tag.Text, Quoted = true });
    }

    /// <summary><c>REFERENCE | STRING</c> after <paramref name="keyword"/>: a branch name.</summary>
    private bool Name(Token keyword, ref GitStatementData data) {
        Token name = Lex();
        switch (name.Kind) {
            case Kind.Reference:
                data.Name = name.Span;
                return true;
            case Kind.String:
                data.Name = name.Body;
                data.Quoted |= GitQuoted.Name;
                return true;
            default:
                Fail(name.Start, name.End, Unmatched(name) ?? DiagnosticCode.InvalidArguments);
                return false;
        }
    }

    /// <summary>The STRING after an option keyword.</summary>
    private bool Value(Token key, out Token value) {
        value = Lex();
        if (value.Kind == Kind.String)
            return true;
        Fail(value.Start, value.End, Unmatched(value) ?? DiagnosticCode.InvalidValue);
        return false;
    }

    private readonly void Option(ref GitStatementData data, Kind key, Token keyToken, Token value) {
        switch (key) {
            case Kind.Id:
                data.Id = value.Body;
                data.Quoted |= GitQuoted.Id;
                break;
            case Kind.Msg:
                data.Message = value.Body;
                data.Quoted |= GitQuoted.Message;
                break;
            case Kind.Parent:
                data.Parent = value.Body;
                data.Quoted |= GitQuoted.Parent;
                break;
            case Kind.Tag when (data.Quoted & GitQuoted.Tag) == 0:
                data.Tag = value.Body;
                data.Quoted |= GitQuoted.Tag;
                break;
            default:
                _tags.Items.Add(new Pending { Span = SourceSpan.FromBounds(keyToken.Start, value.End), Text = value.Body });
                break;
        }
    }

    /// <summary><c>"type:" (NORMAL | REVERSE | HIGHLIGHT)</c>.</summary>
    private bool CommitType(Token key, ref GitStatementData data) {
        Token value = Lex();
        GitCommitType? type = value.Kind switch {
            Kind.Normal => GitCommitType.Normal,
            Kind.Reverse => GitCommitType.Reverse,
            Kind.Highlight => GitCommitType.Highlight,
            _ => null,
        };
        if (type is null) {
            Fail(value.Start, value.End, Unmatched(value) ?? DiagnosticCode.InvalidValue);
            return false;
        }

        data.TypeSpan = value.Span;
        data.Type = type.Value;
        return true;
    }

    /// <summary>An INT's value, saturated.</summary>
    private static int Integer(ReadOnlySpan<char> digits) {
        int value = 0;
        foreach (char c in digits) {
            if (value > (int.MaxValue - 9) / 10)
                return int.MaxValue;
            value = (value * 10) + (c - '0');
        }
        return value;
    }

    /// <summary>The code for text no token rule matched: an unclosed string; null for any other token.</summary>
    private readonly DiagnosticCode? Unmatched(Token token) =>
        token.Kind == Kind.Unknown && _source[token.Start] is '"' or '\'' ? DiagnosticCode.UnterminatedString : null;

    /// <summary>Mermaid's <c>EOL</c>: a line break or the end must follow; reports the token that did otherwise.</summary>
    private bool LineEnds(DiagnosticCode code) {
        (int, Token) saved = Save();
        Token token = Lex();
        if (token.Kind is Kind.Newline or Kind.End) {
            Restore(saved);
            return true;
        }

        Fail(token.Start, token.End, Unmatched(token) ?? code); // at the token that did not fit, as Mermaid
        return false;
    }

    /// <summary>Reports a malformed statement and resumes on the next line, from the token that did not fit.</summary>
    private void Fail(int start, int end, DiagnosticCode code) {
        end = Math.Clamp(end, start, _source.Length);
        _document.Error(SourceSpan.FromBounds(start, Math.Max(end, SourceLines.Trim(_source, start, LangiumTokens.LineEnd(_source, start)).End)), code);
        _at = LangiumTokens.LineEnd(_source, _last.Start);
    }

    // ----- lexer: the keywords, `:`, ACC_DESCR, ACC_TITLE, TITLE, INT, STRING, NEWLINE, REFERENCE, in Mermaid's order -----

    private Token Lex() {
        _at = LangiumTokens.Trivia(_document, _at);
        int p = _at;
        if (p >= _source.Length)
            return Take(Kind.End, p, p);
        if (LangiumTokens.Newline(_source, p) is var newline and > 0)
            return Take(Kind.Newline, p, p + newline);
        char c = _source[p];
        if (char.IsAsciiLetter(c) && KeywordEnd(p, out Kind kind) is var keyword and >= 0)
            return Take(kind, p, keyword);
        if (c == ':')
            return Take(Kind.Colon, p, p + 1);
        if (c is 'a' or 't' && LangiumTokens.Accessibility(_source, p, out LangiumText text, ref _unclosed) is var accessible and >= 0)
            return Take(text switch { LangiumText.Title => Kind.Title, LangiumText.AccTitle => Kind.AccTitle, _ => Kind.AccDescr }, p, accessible);
        if (char.IsAsciiDigit(c) && IntEnd(p) is var number and >= 0)
            return Take(Kind.Int, p, number);
        if (c is '"' or '\'' && LangiumTokens.StringEnd(_source, p) is var close and >= 0)
            return Take(Kind.String, p, close);
        if (LangiumTokens.IsWord(c))
            return Take(Kind.Reference, p, ReferenceEnd(p));
        return Take(Kind.Unknown, p, p + 1);
    }

    /// <summary>The first keyword rule that matches at <paramref name="p"/>: its end, or -1.</summary>
    private readonly int KeywordEnd(int p, out Kind kind) {
        ReadOnlySpan<char> rest = _source[p..];
        foreach ((string word, Kind candidate, bool longer) in s_keywords) {
            if (word[0] != rest[0] || !rest.StartsWith(word, StringComparison.Ordinal))
                continue;
            if (candidate == Kind.GitGraph && !LangiumTokens.Keyword(_source, p, word))
                continue;
            int end = p + word.Length;
            if (longer && ReferenceEnd(p) is var reference && reference > end) {
                kind = Kind.Reference;
                return reference;
            }

            kind = candidate;
            return end;
        }

        kind = Kind.Unknown;
        return -1;
    }

    /// <summary>INT: <c>0|[1-9][0-9]*(?!\.)</c>, giving up a digit before a <c>.</c> as the regex backtracks; the end, or -1.</summary>
    private readonly int IntEnd(int p) {
        if (_source[p] == '0')
            return p + 1;
        int digits = _source[p..].IndexOfAnyExcept(MermaidText.Digits);
        int end = digits < 0 ? _source.Length : p + digits;
        if (end >= _source.Length || _source[end] != '.')
            return end;
        return end - p >= 2 ? end - 1 : -1;
    }

    /// <summary>REFERENCE: <c>\w([-./\w]*[-\w])?</c> from a word character at <paramref name="p"/>.</summary>
    private readonly int ReferenceEnd(int p) {
        int end = p + 1;
        for (int i = end; i < _source.Length; i++) {
            char c = _source[i];
            if (LangiumTokens.IsWord(c) || c == '-')
                end = i + 1;
            else if (c is not ('.' or '/'))
                break;
        }
        return end;
    }

    private readonly (int At, Token Last) Save() => (_at, _last);

    private void Restore((int At, Token Last) saved) => (_at, _last) = saved;

    private Token Take(Kind kind, int start, int end) {
        _at = end;
        return _last = new(kind, start, end);
    }
}
