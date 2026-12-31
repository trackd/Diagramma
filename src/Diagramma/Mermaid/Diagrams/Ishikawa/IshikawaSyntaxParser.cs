namespace Diagramma.Mermaid.Diagrams.Ishikawa;

/// <summary>
/// Token parser for fishbone diagrams, following v12's <c>ishikawa.jison</c> as Mermaid 13 ports it, over the
/// <see cref="JisonText"/> view. The first line of text is the effect, on the header's line or after it and however it is
/// indented; a later one is a cause of the nearest line above it that is less indented, or of the effect. A blank or comment line
/// is a statement where one may start, and ends one elsewhere, so they pair up: text right after a blank line that is a statement
/// is an error, but is still read. A line that starts with the keyword is one too. Allocation-free once the document's tables are warm.
/// </summary>
internal ref struct IshikawaSyntaxParser {
    private enum Kind : byte {
        /// <summary><c>\s*%%.*</c>: a comment the view did not cut, with the blanks and line breaks before it.</summary>
        Comment,
        Keyword,
        /// <summary><c>\s+\n</c>: blanks to the last line break of their run.</summary>
        BlankLine,
        Newline,
        Indent,
        /// <summary>The rest of a line.</summary>
        Text,
        End,
    }

    private readonly record struct Token(Kind Kind, int Start, int End);

    private readonly ReadOnlySpan<char> _source;
    private readonly ReadOnlySpan<char> _text;
    private readonly JisonText _view;
    private readonly MermaidDocument _document;
    private Token _token;
    private int _at, _diagram, _effect, _last;
    /// <summary>The first cause's indentation, or -1: a cause with less is one of the effect's.</summary>
    private int _baseline;

    private IshikawaSyntaxParser(MermaidDocument document, in JisonText view) {
        _document = document;
        _source = document.SourceText;
        _view = view;
        _text = view.Text.AsSpan(0, view.Length);
        _effect = _last = _baseline = -1;
    }

    internal static void Parse(MermaidDocument document) {
        var view = JisonText.Build(document, v12Directives: false);
        try {
            var parser = new IshikawaSyntaxParser(document, view);
            parser.Run();
        }
        finally {
            view.Release();
        }
    }

    /// <summary>The length of <c>ishikawa-beta\b</c> or <c>ishikawa\b</c> at the start of <paramref name="text"/>, in any case, or 0.</summary>
    internal static int Keyword(ReadOnlySpan<char> text) {
        if (!text.StartsWith("ishikawa", StringComparison.OrdinalIgnoreCase))
            return 0;
        if (text[8..].StartsWith("-beta", StringComparison.OrdinalIgnoreCase) && (text.Length == 13 || !LangiumTokens.IsWord(text[13])))
            return 13;
        return text.Length == 8 || !LangiumTokens.IsWord(text[8]) ? 8 : 0;
    }

    /// <summary>
    /// Whether <paramref name="text"/> starts with the header keyword (Mermaid 13's detector, <c>/^ishikawa(?:-beta)?\b/i</c>).
    /// What is glued to it (<c>ishikawa-betax</c>, <c>ishikawa:</c>) is the effect's text, as in Mermaid.
    /// </summary>
    internal static bool IsHeader(ReadOnlySpan<char> text) => Keyword(text) > 0;

    private void Run() {
        Advance();
        if (_token.Kind is Kind.BlankLine or Kind.Comment) {
            while (_token.Kind is Kind.BlankLine or Kind.Comment or Kind.Newline)
                Advance();
        }

        bool header = _token.Kind == Kind.Keyword && IsHeader(_text[_token.Start..]);
        SourceSpan keyword = header ? Span(_token.Start, _token.End) : Line();
        _diagram = _document.AddRow(SyntaxKind.IshikawaDiagram, SourceSpan.FromBounds(keyword.Start, _source.Length), 0,
            _document.Table<IshikawaDiagramData>().Items.Add(new IshikawaDiagramData { Keyword = keyword }));
        if (!header) {
            _document.Error(keyword, DiagnosticCode.ExpectedHeader);
            return;
        }

        Advance();
        if (_token.Kind == Kind.Newline)
            Advance();
        if (_token.Kind == Kind.End) {
            _document.Error(new(_source.Length, 0), DiagnosticCode.EmptyDiagram);
            return;
        }

        while (_token.Kind != Kind.End)
            Statement();
    }

    /// <summary><c>[INDENT] [TEXT] | BLANK</c>, then a line break, a blank or comment line, or the end, and line breaks.</summary>
    private void Statement() {
        bool blank = _token.Kind is Kind.BlankLine or Kind.Comment;
        if (blank) {
            Advance();
        }
        else {
            int indent = 0;
            if (_token.Kind == Kind.Indent) {
                indent = _token.End - _token.Start;
                Advance();
            }

            if (_token.Kind == Kind.Text) {
                Add(indent);
                Advance();
            }
        }

        if (_token.Kind is not (Kind.Newline or Kind.End or Kind.BlankLine or Kind.Comment)) {
            _document.Error(Line(), DiagnosticCode.UnexpectedToken);
            if (blank && !KeywordLine())
                // A line one blank line too early or late is still read.
                return;
            while (_token.Kind is not (Kind.Newline or Kind.End or Kind.BlankLine or Kind.Comment))
                Advance();
        }

        if (_token.Kind != Kind.End)
            Advance();
        while (_token.Kind == Kind.Newline)
            Advance();
    }

    /// <summary>The effect, or a cause.</summary>
    private void Add(int indent) {
        int parent = _diagram;
        if (_effect >= 0) {
            if (_baseline < 0)
                _baseline = indent;
            int level = Math.Max(indent, _baseline);
            for (parent = _last; parent != _effect && Math.Max(_document.Table<IshikawaNodeData>().Items[_document.Row(parent).Payload].Indent, _baseline) >= level;)
                parent = _document.Row(parent).Parent;
        }

        SourceSpan text = Line();
        _last = _document.AddRow(SyntaxKind.IshikawaNode, text, parent, _document.Table<IshikawaNodeData>().Items.Add(new IshikawaNodeData { Text = text, Indent = indent }));
        if (_effect < 0)
            _effect = _last;
    }

    // ----- tokens

    private readonly SourceSpan Span(int start, int end) => _view.Span(start, end, _source.Length);

    /// <summary>From the current token to the end of its line, without the blanks around it.</summary>
    private readonly SourceSpan Line() {
        int start = Spaces(_token.Start), end = LineEnd(start);
        while (end > start && JavaScriptWhitespace.IsSpace(_text[end - 1]))
            end--;
        return Span(start, end);
    }

    private readonly bool KeywordLine() => Keyword(_text[Spaces(_token.Start)..]) > 0;

    private readonly int Spaces(int at) => LangiumTokens.Spaces(_text, at);

    private readonly int LineEnd(int at) => at < _text.Length && _text[at..].IndexOf('\n') is var length and >= 0 ? at + length : _text.Length;

    /// <summary>The next token: the first rule that matches, in <c>ishikawa.jison</c>'s order.</summary>
    private void Advance() {
        int start = _at;
        if (start >= _text.Length) {
            _token = new(Kind.End, start, start);
            return;
        }

        int blanks = Spaces(start);
        Kind kind;
        if (_text[blanks..].StartsWith("%%")) {
            // JavaScript's `.` stops at a line or paragraph separator too.
            kind = Kind.Comment;
            _at = _text[blanks..].IndexOfAny('\n', '\u2028', '\u2029') is var length and >= 0 ? blanks + length : _text.Length;
        }
        else if (Keyword(_text[start..]) is var keyword and > 0) {
            (kind, _at) = (Kind.Keyword, start + keyword);
        }
        else if (blanks > start && _text[start..blanks].LastIndexOf('\n') is var last and >= 0) {
            (kind, _at) = (last == 0 ? Kind.Newline : Kind.BlankLine, start + last + 1);
        }
        else if (blanks > start) {
            (kind, _at) = (Kind.Indent, blanks);
        }
        else {
            (kind, _at) = (Kind.Text, LineEnd(start));
        }

        _token = new(kind, start, _at);
    }
}
